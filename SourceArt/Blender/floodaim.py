"""Aim the multi-head stadium lighting at the racing surface.

The light stands are the actual Blender luminaires. The individual head
gains are fitted once during baking (in relative, linear units, not lux).
Sample the scanned track across both its length and its width. Each head
has a finite angular aperture, real falloff and terrain visibility. At
runtime the whole field still needs just the single SGN5 texture. The second pair of channels stores the
flux-weighted horizontal moment, or a small, separate lower-deck tile.
"""
from pathlib import Path
import numpy as np
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.optimize import minimize


def direction(p):
    return p/np.maximum(.0001,np.linalg.norm(p,axis=-1,keepdims=True))


def ground(engine,xz):
    probe=np.column_stack((xz[:,0],np.full(len(xz),512.),xz[:,1])).astype('f')
    down=np.zeros_like(probe)
    down[:,1]=-1
    high=engine.base.run(probe.copy(),down,np.full(len(probe),720,'f'),query='DISTANCE')
    probe[:,1]=512.106-high
    return probe


def attenuation(delta,radius):
    dist=np.maximum(.1,np.linalg.norm(delta,axis=-1))
    strength=np.maximum(0.,1.-(dist/radius)**3)**2
    return strength*(.123+.877*np.clip(delta[...,1]/dist,0,1)**.78)/(dist*dist+1.8)


class Banks:
    def __init__(self,engine,code,flood):
        self.code=code
        marina=code=='YM'
        self.radius=121. if marina else 97.
        self.banks=4 if marina else 5
        self.lamp=flood[:,:3]
        self.broad=flood[:,3]*(.278 if marina else .583)
        # Far projectors have a tighter beam. The two short throws overlap
        # at the foot of the tower. Aim along the nearest lane, not at a
        # planar cross-section: the oval can be banked by over 30 degrees.
        offset=np.array([-53,-31,-9,9,31,53] if marina else [-29,-16,0,16,29])
        spread=np.array([8.9,13.,23.,23.,13.,8.9] if marina else [13.,19.,29.,19.,13.])
        self.exponent=np.float32(1./(1.-np.cos(np.deg2rad(spread))))
        path=engine.root/'Assets/Resources/Courses'/(code+'.bytes')
        n=int(np.fromfile(path,'<i4',count=2)[1])
        course=np.fromfile(path,'<f4',offset=32,count=n*15).reshape(n,15)
        road=course[:,:2]
        distance,nearest=cKDTree(road).query(flood[:,[0,2]])
        s=(nearest[:,None]+offset[None,:])%n
        goals=ground(engine,road[s].reshape(-1,2)).reshape(len(flood),len(offset),3)
        self.axes=direction(goals-self.lamp[:,None,:])
        # Banks at the pit apron or behind the grandstand retain their
        # local task. They must not try to shine through the spectator wall.
        self.race=distance<(50 if marina else 21)
        self.broad[~self.race]=flood[~self.race,3]
        self.solve(engine,road)

    def basis(self,delta,ids):
        cos=np.einsum('ni,nki->nk',-direction(delta),self.axes[ids])
        return np.exp2(np.minimum(0.,cos-1.)*self.exponent)*self.race[ids,None]

    def solve(self,engine,road):
        tangent=direction(np.roll(road,-2,axis=0)-np.roll(road,2,axis=0))
        side=tangent[:,::-1]*[1,-1]
        marina=self.code=='YM'
        width=5.75 if marina else 7.35
        xz=road[::3,None,:]+side[::3,None,:]*(width*np.array([-1.,-.51,0.,.51,1.]))[None,:,None]
        samples=ground(engine,xz.reshape(-1,2))
        dist,idx=cKDTree(self.lamp[:,[0,2]]).query(samples[:,[0,2]],k=self.banks)
        rows,j=np.nonzero(dist<self.radius)
        ids=idx[rows,j]
        q=samples[rows]
        delta=self.lamp[ids]-q
        scale=np.linalg.norm(delta,axis=1)
        hit=engine.scene.run(q.copy(),np.float32(direction(delta)),np.float32(scale-.11))
        transmission=np.where(hit<0,1.,np.where(hit>=engine.canopy,.33,.036))
        energy=attenuation(delta,self.radius)*transmission
        energy*=np.where((delta[:,1]>.14)&(delta[:,1]<39),1.,0.)
        matrix=self.basis(delta,ids)*energy[:,None]*1000.
        base=np.bincount(rows,weights=energy*self.broad[ids],minlength=len(samples))
        size=len(self.exponent)
        col=ids[:,None]*size+np.arange(size)
        A=coo_matrix((matrix.ravel(),(np.repeat(rows,size),col.ravel())),
                     shape=(len(samples),len(self.lamp)*size)).tocsr()
        A.eliminate_zeros()
        # Smooth, positive and bounded fits keep landing areas overlapping.
        # The surrounding scenery receives the *same* beam, without a
        # road mask or a distance-to-track brightness floor.
        target=.534 if marina else .571
        goal=np.tile(target*np.array([.928,1.,1.032,1.,.928]),len(samples)//5)
        def objective(w):
            e=A@w+base-goal
            reg=.014 if marina else .046
            return .5*(e@e+reg*(w@w)),A.T@e+reg*w
        result=minimize(objective,np.full(A.shape[1],.12),method='L-BFGS-B',
                        jac=True,bounds=[(0.,2.92 if marina else .84)]*A.shape[1],
                        options={'maxiter':420,'ftol':1e-10,'gtol':1e-6})
        response=A@result.x+base
        self.weights=(result.x.reshape(len(self.lamp),size)*1000.).astype('f')
        assert np.isfinite(response).all() and np.isfinite(self.weights).all()
        print(self.code,'aimed beams',self.weights.size,'samples',len(samples),
              'P01/P10/P50/P90/P99',np.round(np.percentile(response,[1,10,50,90,99]),3),
              'iterations',result.nit,flush=True)

    def receive(self,delta,ids):
        gain=self.broad[ids]+(self.weights[ids]*self.basis(delta,ids)).sum(axis=1)
        return gain*attenuation(delta,self.radius)


def pack_moments(engine,code,flux,field,moment):
    """Filter energy before division to keep penumbra directions continuous."""
    from scipy.ndimage import gaussian_filter
    for k in range(2):
        moment[:,:,k]=gaussian_filter(moment[:,:,k],.73)
    v=moment/np.maximum(.0025,field[:,:,0:1])
    v[flux[:,:,0]<2]=0.
    extra=np.uint8(np.clip((v+1.)*127.5+.5,0,255))
    if code=='YM':
        # Reserve only BA of two empty atlas tiles. RG, including the deck
        # directly over the service exit, remains the normal outdoor field.
        assert extra.shape==(1536,1536,2) and not flux[:640,:320].any()
        extra[:320,:320],extra[320:640,:320]=service_tiles(engine)
    return np.concatenate([flux,extra],axis=2)


def service_section(branch,pos):
    """Project light and bounce samples onto the same sheltered lane."""
    part=branch[56:203,:3]
    nearest=cKDTree(part[:,:2]).query(pos)[1]
    j=np.clip(nearest[:,None]+[-1,0],0,len(part)-2)
    ray=part[j+1]-part[j]
    proj=pos[:,None,:]-part[j,:2]
    u=np.clip(np.sum(proj*ray[:,:,:2],axis=-1)/np.sum(ray[:,:,:2]**2,axis=-1),0.,1.)
    centre=part[j]+u[:,:,None]*ray
    offset=np.linalg.norm(centre[:,:,:2]-pos[:,None,:],axis=-1)
    pick=np.arange(len(pos)),offset.argmin(axis=1)
    along=(j+u)[pick]+56
    level=centre[pick][:,2]
    def fade(x):
        t=np.clip(x,0.,1.)
        return t*t*(3.-2.*t)
    # All lane pixels have full coverage under the slab. Give both portals
    # an entrance penumbra and continue behind the concrete kick plates.
    cover=fade((along-63.)*.5)*fade((195.-along)*.5)*fade((4.28-offset[pick])/.69)
    axis=centre[pick][:,:2]
    floor=axis+(pos-axis)*np.minimum(1.,2.82/np.maximum(.001,offset[pick]))[:,None]
    return along,offset[pick],level,cover,floor


def service_tiles(engine):
    """Reconstruct the curved service exit and its two rows of luminaires.

    A flat projection cannot tell the floor from the main circuit above it.
    The first 320-square tile stores the local elevation and roof coverage,
    the second one the visible contribution of the interior fixtures.
    """
    path=engine.root/'Assets/Resources/Courses/YM.bytes'
    n=int(np.fromfile(path,'<i4',count=2)[1])
    start,count=np.fromfile(path,'<i4',count=2,offset=32+60*n)
    assert start==292 and count>200
    branch=np.fromfile(path,'<f4',count=4*count,offset=40+60*n).reshape(-1,4)
    z,x=np.mgrid[:320,:320]
    pos=(np.column_stack([x.ravel(),z.ravel()])+.5)*.3+[424.,-202.]
    along,gap,level,cover,floor=service_section(branch,pos)
    mask=np.column_stack([np.clip((level+8.)*.125,0.,1.),cover])
    mask[(along<62.)|(along>196.)|(gap>5.)]=0.
    fixtures=[]
    for name,material,points,_ in engine.chunks(engine.sites['YM'][0]):
        if material=='Light' and 'recessed fluorescents' in name:
            fixtures.extend(points.reshape(-1,24,3).mean(axis=1))
    assert len(fixtures)==48
    lights=np.float32(fixtures)
    lights[:,1]-=.051
    keys=np.where(cover>0)[0]
    # Only ray trace from the wet side of the kerbed kick plate. For the
    # outer cells extend the last valid irradiance to the wall, otherwise
    # creeping across the foot of the wall produces full-height black bars.
    origin=np.column_stack([floor[keys,0],level[keys]+.058,floor[keys,1]]).astype('f')
    dist,idx=cKDTree(lights[:,[0,2]]).query(pos[keys],k=10)
    delta=lights[idx]-origin[:,None,:]
    lens=np.linalg.norm(delta,axis=-1)
    normal=delta/lens[:,:,None]
    hit=engine.scene.run(np.repeat(origin,len(idx[0]),axis=0),normal.reshape(-1,3),
                         np.float32(lens.ravel()-.052)).reshape(idx.shape)
    # Cosine of the downward diffuser and upward receiver. Sources are a
    # little over two metres long, so include their positional variance.
    weights=normal[:,:,1]**2*np.where(hit<0,1.,.035)/(lens**2+.365)
    energy=3.08*np.sum(weights,axis=1)
    aux=np.zeros_like(mask)
    aux[keys,0]=np.sqrt(energy/1.82)
    aux[keys,1]=(level[keys]+4.12+.03*np.cos(along[keys]*.064)+2.)/3.
    print('YM lower deck',len(lights),'strips, local power',
          np.round(np.percentile(energy[gap[keys]<2.8],[1,10,50,90,99]),3),flush=True)
    return tuple(np.uint8(np.clip(q*255.+.5,0.,255.)).reshape(320,320,2) for q in (mask,aux))

