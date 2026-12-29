"""Build continuous course-space wear and drainage maps from the same
metre stations as the vehicle simulation. No photographic skid decals.

The 512-pixel bands cover 32 m around the estimated racing line. Each
strip has a 32-row overlap beyond both ends for mip and anisotropic reads.
R carbon/rubber, G water-retention potential, B patches, A grit and cracks.
"""
from pathlib import Path
import numpy as np
from scipy import ndimage as nd
from scipy.signal import find_peaks
from PIL import Image
root=Path(__file__).resolve().parents[1]
data=root/'Assets/Resources'
W,H,margin=512,4096,32
step=H-margin*2

def sat(a):return np.clip(a,0,1)
def curve(a):return sat(a)**2*(3-2*sat(a))
def norm(a):return (a-a.mean())/max(a.std(),.00001)
def sample(a,axis):
    k=np.floor(axis).astype(int)
    w=axis-k
    return (a[k%len(a)]*(1-w)+a[(k+1)%len(a)]*w).astype('f')
def f2(rng,shape,cells):
    z=rng.standard_normal(cells,dtype=np.float32)
    q=np.ogrid[0:shape[0],0:shape[1]]
    grids=np.broadcast_arrays(*(np.float32(x*(n/m)) for x,n,m in zip(q,cells,shape)))
    return norm(nd.map_coordinates(z,grids,mode='grid-wrap',order=3))
def f1(rng,n,period):
    a=rng.standard_normal(max(4,round(n/period)),dtype='f')
    return norm(nd.map_coordinates(a,[np.arange(n,dtype='f')*(len(a)/n)],mode='grid-wrap',order=3))
def basin(t,rng,code):
    n=len(t);shape=(n*2,64)
    s=np.arange(n*2,dtype='f')*.5
    u=(np.arange(64,dtype='f')-31.5)[None,:]*.5
    bank=sample(t[:,7],s)[:,None]
    width=sample(t[:,6],s)[:,None]
    offset=u+sample(t[:,13],s)[:,None]
    shoulder=abs(offset)/width
    tyre=np.exp(-.91*((abs(u)-.801)/.598)**2)
    channel=curve((shoulder-.69)*3.2)*sat(.57+np.sign(offset)*bank*5.)
    crown=1.-np.exp(-.29*u*u)
    patch=f2(rng,shape,(n//15,7))*.056+f2(rng,shape,(n//5,13))*.082+f2(rng,shape,(n//2,24))*.053
    patch+=f2(rng,shape,(n,45))*.037
    potential=.443+patch+.092*channel+.063*crown-.048*tyre-.032*np.exp(-.125*u*u)
    potential-=np.minimum(abs(bank)*1.3,.132)
    potential-=np.minimum(abs(sample(t[:,8],s)[:,None])*.47,.053)
    b=np.uint8(sat(potential)*255+.5)
    (data/'Courses'/(code+'Drain.bytes')).write_bytes(b.tobytes())
    return b.astype('f')/255
def tyre_paths(t,rng,rows,code):
    n=len(t)
    idx=np.arange(rows,dtype='f')*(n/rows)
    roll=nd.gaussian_filter1d(abs(t[:,14]),9,mode='wrap')
    curves=find_peaks(roll,distance=68,prominence=.0029)[0]
    out=np.zeros((rows,W),'f')
    def path(begin,end,a,b,arc,intensity,spread,both=True,bend=0.):
        l,r=int(np.ceil(begin*rows/n)),int(np.floor(end*rows/n))
        if r-l<3:return
        x=np.arange(l,r,dtype='i4')%rows
        v=np.linspace(0,1.,len(x),dtype='f')
        q=a+(b-a)*curve(v)+4.*arc*v*(1.-v)+bend*v*(1.-v)*(v-.54)
        q+=.032*f1(rng,len(x),34)
        envelope=curve(v*rng.uniform(4,20))*curve((1-v)*rng.uniform(2,18))
        envelope*=np.maximum(.4,.814+.138*f1(rng,len(x),12)+.041*rng.standard_normal(len(x)))
        for off in (-.763,.763) if both else (rng.uniform(-.794,.794),):
            cols=(q+off)*16+W*.5-.5
            k=np.rint(cols).astype('i4')[:,None]+np.arange(-7,8)
            u=(k-cols[:,None])/16.
            shape=curve((spread+.053-abs(u))/.084)
            tread=1-.19*np.cos(u*116.5)-.093*np.sin(2.1+u*57.)
            st=shape*tread*envelope[:,None]*intensity*rng.uniform(.46,1.08)
            k=np.clip(k,0,W-1)
            out[x[:,None],k]=1-(1-out[x[:,None],k])*(1-sat(st))
    for corner in curves:
        turn=np.sign(t[corner,14])
        severity=sat(roll[corner]*61.)
        for _ in range(rng.integers(5,11)):
            finish=corner+rng.uniform(-14,19)
            begin=finish-rng.uniform(18,99)
            off=rng.normal(0,.627)
            path(begin,finish,off+rng.normal(0,.54),off*.57,rng.normal(0,.42),rng.uniform(.12,.42)*(.52+severity*.48),rng.uniform(.083,.201))
        for _ in range(rng.integers(3,6)):
            finish=corner+rng.uniform(-22,7)
            path(finish-rng.uniform(6,33),finish,rng.normal(0,1.12),rng.normal(0,1.14),rng.normal(0,.126),rng.uniform(.396,.896),.116,rng.random()>.24)
        for _ in range(3):
            path(corner-rng.uniform(1,21),corner+rng.uniform(16,65),rng.normal(0,.65),rng.normal(0,1.41),-turn*rng.uniform(.34,1.43),rng.uniform(.17,.441),.123)
        if rng.random()<.41:
            path(corner-rng.uniform(15,38),corner+rng.uniform(3,29),rng.normal(0,1.5),-turn*rng.uniform(4,9),turn*rng.uniform(.88,2.363),.569,.158,True,bend=rng.uniform(-4,4))
    for k in range(19):
        a=2.25 if k%2 else -2.25;s={'MN':309,'SP':124,'RB':121,'IM':218,'YM':115,'TK':82,'PI':88,'SZ':300,'FJ':307}.get(code,0)-7.-(8. if code in ('MN','SP','SZ','RB','IM','YM','TK','PI') else 8.05 if code=='FJ' else 8.7)*k
        d=a-t[round(s)%n,13]
        for _ in range(3):
            path(s-1.75+rng.normal(0,.292),s+rng.uniform(4,26),d+rng.normal(0,.246),d+rng.normal(0,.538),rng.normal(0,.22),rng.uniform(.316,.654),.152)
    return out
def build(code):
    path=data/'Courses'/(code+'.bytes')
    count=int(np.fromfile(path,dtype='<i4',count=2)[1])
    t=np.fromfile(path,dtype='<f4',offset=32,count=count*15).reshape(-1,15)
    rng=np.random.default_rng({'TC':85007,'LS':39725,'SZ':34732,'FJ':10943,'SP':64452,'MN':24563,'BH':88227,'RB':34516,'IM':91818,'YM':17991,'TK':63219,'PI':72944,'DY':28561,'NN':63807,'NG':63808,'NE':63809}[code])
    n=len(t)
    columns=4 if code=='TC' else 8
    rows=columns*step
    drains=basin(t,rng,code)
    stripes=tyre_paths(t,rng,rows,code)
    atlas=np.empty((H,columns*W,4),np.uint8)
    # A few paving joints across the width and long repaved lane sections.
    batches=np.zeros(n,'f')
    for j in range(n//105):
        start=rng.integers(n)
        batches[(np.arange(rng.integers(17,95))+start)%n]=rng.uniform(-.221,.149)
    low=f1(rng,n,29);wind=f1(rng,n,15);run=f1(rng,n,87)
    pavement=f2(rng,(n*2,64),(n//11,9))
    scrape=f2(rng,(n*2,64),(n//3,39))
    for j in range(columns):
        ii=(np.arange(H)+j*step-margin)%rows
        x=(np.arange(W,dtype='f')[None,:]-(W-1)*.5)/16.
        s=((.5+ii)*(n/rows)).astype('f')
        off=sample(t[:,13],s)[:,None]
        sign=sample(t[:,14],s)[:,None]
        width=sample(t[:,6],s)[:,None]
        load=sat(abs(sign)*49)
        d=x+off
        edge=sat(abs(d)/width)
        out=curve(.18-sign*x*12)
        y=np.broadcast_to((s*2)[:,None],(H,W))
        lin=np.broadcast_to(x*2+31.5,y.shape)
        def gather(field):return nd.map_coordinates(field,[y,lin],mode='grid-wrap',order=1)
        grain=gather(scrape)
        area=gather(pavement)
        wander=.126*sample(wind,s)[:,None]
        band=x-wander+grain*.063
        tire=np.exp(-((abs(band)-.798)/(.43+.21*load))**2)
        dark=np.exp(-.236*band**2)*(.188+.32*load)+.178*tire
        dark*=np.maximum(.228,.817+.14*sample(low,s)[:,None]+.093*area+.12*grain)
        rubber=1-(1-sat(dark))*(1-.956*stripes[ii])
        # Rough patches use road coordinates, so they stay straight along a bend.
        strip=3.77+.037*sample(run,s)[:,None]
        p=d/strip+.573+grain*.0017
        seam=np.abs(p-np.rint(p))
        joint=np.exp(-np.square(seam/.0093))*sat(.613+area*.29)
        lane=((np.floor(p)%3)-1)*.043
        old=.51+.054*area+.034*grain+lane
        old+=sample(batches,s)[:,None]*np.where(p>1.,.58,1)
        repair=sat((area+grain*.51-1.52)*5.6)
        old-=.111*repair
        # Loose rubber on the outside of braking/cornering lines, laid down
        # as small dark points and short irregularly grouped streaks.
        shoulder=sat((abs(x)-1.516)*.428)*(.5+.493*out)
        grit=sat(.008+load*.123*shoulder+edge**8*.047)*sat(.668+.33*grain)
        concentration=curve((grit-.002)*7.37)
        fault=curve((.175-abs(grain+area*.517))/.156)*curve((area-.81)*3.36)
        dust=sat(.119*shoulder*load+.37*joint+.23*fault+.547*concentration)
        pack=np.stack([sat(rubber),gather(drains),sat(old),dust],axis=-1)
        atlas[:,j*W:(j+1)*W]=np.uint8(sat(pack[::-1])*255+.5)
    dest=data/'Radiance'/(code+'Wear.png')
    Image.fromarray(atlas).save(dest,compress_level=4)
    print(code,'m',n,'dimensions',atlas.shape,'bytes',dest.stat().st_size,'pool coverage above .61',np.mean(drains[:,22:42]>.61),flush=True)
if __name__=='__main__':
    import sys
    for course in (sys.argv[1:] or ['TC','LS','SZ','FJ','BH','MN','SP','RB','IM','YM']):build(course)
