"""Bake local night lighting from the actual Blender-exported luminaires.
Reads the same metre-space .sgmesh and terrain as circuitlight.py. Only two
irradiance channels and a short cluster lookup are retained in the player.
SGN4 stores exterior light warmth or interior elevation, with an explicit
roof mask. The two quantities use disjoint parts of the same fetch.
SGN5 adds a direction of incidence for aimed banks and a lower-deck tile
in the unlit corner of the same texture at Yas Marina.
No extra geometry, duplicate scenery or temporary ray caches.
"""
import struct
from pathlib import Path
import sys
import zlib
from uuid import uuid4
import numpy as np
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter
import circuitlight as sky

def roadway_optics(vertices,axis):
    # Recover the actual aperture from Blender's packed bottom faces.
    # Coordinates along the arm and along the road are kept independent.
    planar=vertices.reshape(len(axis),-1,3)[:,:,[0,2]]
    lateral=np.sum(planar*axis[:,None],axis=2)
    longitudinal=planar[:,:,0]*axis[:,1:2]-planar[:,:,1]*axis[:,0:1]
    return np.c_[axis,.5*np.ptp(lateral,axis=1),.5*np.ptp(longitudinal,axis=1)]


def distribution(vector,rect,bank):
    # Local horizontal angles measured from the nadir. The outer visor
    # shields homes behind the pole. Additional intensity in both travel
    # directions, with a hard limit towards the horizon, fills the lane.
    across=-np.sum(vector[:,[0,2]]*rect[:,:2],axis=1)
    along=vector[:,0]*rect[:,1]-vector[:,2]*rect[:,0]
    height=np.maximum(.81,vector[:,1])
    tube=bank==35.
    u=across/height-np.where(tube,0.,.437)
    v=along/height
    beam=np.exp2(-(u*u)*np.where(tube,.642,1.236))
    cutoff=1/(1+.021*(v*v)**3)
    batwing=1+1.68*v*v/(1.294+v*v)
    return (.032+beam*cutoff*batwing)*np.where(tube,.86,1.073)


def fixtures(code):
    flood=[];strips=[];axes=[];bars=[]
    for name,material,points,_ in sky.chunks(sky.sites[code][0]):
        if material=='LampGlass':
            # Light emitting boxes have 24 face vertices. One two- or
            # three-lens bank subtends a single soft source from the road.
            twin='lenses' in name.lower()
            count=2 if twin else 3
            cells=points.reshape(-1,count,24,3).mean(axis=2)
            axis=cells[:,-1,[0,2]]-cells[:,0,[0,2]]
            axis/=np.linalg.norm(axis,axis=1)[:,None]
            if code=='TK':
                axes.extend(roadway_optics(points,axis))
            else:
                axes.extend(np.c_[axis,np.tile((.912,.455) if twin else (1.149,.42),(len(axis),1))])
            q=cells.mean(axis=1)
            q[:,1]-=.017 if code=='TK' else .18
            strength=(35. if twin else 42.) if code=='TK' else (73. if twin else 176.)
            # The pit straight has lamps at 31 m, rather than the much
            # longer spacing on the other outdoor circuits. Keep the
            # platform lit, without matching the daylight of a lit oval.
            if code in sky.eifel_codes:strength=61. if twin else 113.
            flood.extend(np.c_[q,np.full(len(q),strength)])
        elif code=='TK' and material=='Light' and 'Guide markers' in name:
            # Individual roadway arms between the large three-cell banks.
            cells=points.reshape(-1,24,3)
            q=cells.mean(axis=1)
            q[:,1]-=.017
            axis=cells[:,2][:,[0,2]]-cells[:,1][:,[0,2]]
            axis/=np.linalg.norm(axis,axis=1)[:,None]
            axes.extend(roadway_optics(cells,axis))
            flood.extend(np.c_[q,np.full(len(q),16.5)])
        elif material=='Light' and ('Workbench' in name or 'Balcony' in name):
            q=points.reshape(-1,24,3).mean(axis=1)
            # Preserve the actual garage alignment. The front strip is
            # visible from the track. We also bake the rear two for light
            # received by the ground in each service box.
            deck='Balcony' in name
            visible=q if deck else q[::3]
            for row in np.array_split(visible,max(1,(len(visible)+6)//7)):
                if len(row)<2:continue
                stride=(row[-1]-row[0])/(len(row)-1)
                pitch=np.linalg.norm(stride)
                axis=stride/pitch
                bars.append([*(row[0]-.5*stride),pitch,*axis,len(row)*pitch*(1 if deck else -1)])
            q[:,1]-=.136
            strength=8.3 if deck else 5.1
            if code in sky.eifel_codes:strength=6.2 if deck else 4.6
            strips.extend(np.c_[q,np.full(len(q),strength)])
    if code=='TK':
        # Orient every visor into the road, including right-hand poles.
        stations=np.fromfile(sky.root/'Assets/Resources/Courses/TK.bytes','<f4',
                             offset=32,count=15*6784).reshape(-1,15)
        pos=np.asarray(flood)[:,[0,2]]
        ii=cKDTree(stations[:,:2]).query(pos)[1]
        inward=stations[ii,:2]-pos
        axes=np.float32(axes)
        axes[np.sum(inward*axes[:,:2],axis=1)<0,:2]*=-1
    return (np.float32(flood).reshape(-1,4),np.float32(strips).reshape(-1,4),
            np.float32(axes).reshape(-1,4),np.float32(bars).reshape(-1,8))

def bake(code,destination=None,*,include_surrounds=True):
    code=sky.physical_course(code)
    eifel=code in sky.eifel_codes
    name,corner,span,res,bounds=sky.sites[code]
    flood,pit,axes,bars=fixtures(code)
    if not len(flood): raise ValueError('Circuit has no lamp banks: '+code)
    if len(flood)>(384 if code=='TK' else 128):raise ValueError('Fixture array must be split')
    # Warm and neutral runs follow the same row of lamps. The tunnel
    # has an independent white strip. Linear tint is applied to emitted
    # radiance, the vehicle glint and the baked diffuse transfer.
    x,y,z,w=flood.T
    amber=np.where((z< -295)|((x>410)&(z>170))|((x< -537)&(z>677)),.88,.065)
    amber=np.where(w==35.,.29,amber*np.where(w<20,1.,.72)).astype(np.float32)
    tint=np.array([.836,.973,1.161],np.float32)+(np.array([1.516,.782,.255],np.float32)-np.array([.836,.973,1.161],np.float32))*amber[:,None]
    spectra=np.c_[tint,amber].astype('<f4')
    print(code,len(flood),'poles',len(pit),'garage and hospitality lamps',flush=True)
    sky.initialise(code,include_surrounds=include_surrounds)
    aimed=None
    if code in ('YM','DY'):
        from floodaim import Banks
        aimed=Banks(sky,code,flood)
    reach=aimed.radius if aimed else 61.
    sources=aimed.banks if aimed else 3
    n=res//2
    # Preserve the garage and neighbouring banks across the 6.9-km map.
    # The 512-square table only indexes lights; it adds no shader samples.
    k=512 if code=='TK' or eifel else 192
    field=np.zeros((n,n,2),np.float32)
    halo=np.zeros((n,n),np.float32)
    if aimed:moment=np.zeros_like(field)
    def raster(n,x0,x1):
        z,x=np.mgrid[x0:x1,0:n]
        return np.column_stack((corner[0]+(x.ravel()+.5)*span/n,corner[1]+(z.ravel()+.5)*span/n)).astype(np.float32)
    trees=[cKDTree(a[:,[0,2]]) for a in (flood,pit)]
    # Two candidates to prevent a highlight popping at the bisector.
    points=raster(k,0,k)
    near=trees[0].query(points,k=2)[1]
    assert len(bars)<48 and len(flood)==len(axes)
    sheds=np.zeros((len(points),2),dtype='u1')
    if len(bars):
        # Candidate spans, not individual lamp positions, hold the two
        # nearest reflected strips continuously across service boxes.
        def dist(bar):
            off=points-bar[[0,2]]
            u=bar[[4,6]]
            travel=np.clip(off@u,0,abs(bar[7]))
            return np.linalg.norm(off-travel[:,None]*u,axis=1)
        d=np.array([dist(b) for b in bars]).T
        order=np.argsort(d,axis=1)[:,:2]
        selected=np.take_along_axis(d,order,axis=1)
        sheds[:,:order.shape[1]]=np.where(selected<68.,order+1,0)
    if code=='TK':
        # Low eight bits of each source in RG. Store a ninth bit
        # separately above the six-bit service indices in BA.
        sheds|=((near>>8)<<7).astype('u1')
    near=np.c_[near&255,sheds]
    assert len(flood)>1
    # Distance-tested soft shadows retain pits, bridges and the tree line.
    rays=0
    for z in range(0,n,64):
        g=raster(n,z,z+64)
        inside=np.flatnonzero((trees[0].query(g,k=1,distance_upper_bound=reach)[0]<reach)|
                              (trees[1].query(g,k=1,distance_upper_bound=18)[0]<18))
        if len(inside)==0:continue
        c=g[inside]
        origin=np.column_stack((c[:,0],np.full(len(c),512,np.float32),c[:,1]))
        up=np.zeros_like(origin);up[:,1]=-1
        alt=sky.base.run(origin,up,np.full(len(origin),700,np.float32),query='DISTANCE')
        origin[:,1]=512.106-alt
        if eifel:
            missed=~np.isfinite(alt)|(alt<230)|(alt>656)
            if np.any(missed):origin[missed,1]=sky.eifel_ground(c[missed])+.106
        pixels=field[z:z+64].reshape(-1,2)
        for ch,(points,tree,count,radius) in enumerate(zip((flood,pit),trees,(sources,6),(reach,18.))):
            if not len(points):continue
            d,idx=tree.query(c,k=count,distance_upper_bound=radius)
            for j in range(count):
                mark=np.flatnonzero(d[:,j]<radius)
                if not len(mark):continue
                a=origin[mark]
                lens=points[idx[mark,j]]
                vec=lens[:,:3]-a
                valid=(vec[:,1]>.14)&(vec[:,1]<39)
                if not valid.any():continue
                a=a[valid];lens=lens[valid];vec=vec[valid];mark=mark[valid]
                dist=np.linalg.norm(vec,axis=1)
                vis=np.zeros(len(a),np.float32)
                for side in (-1,1):
                    path=vec.copy()
                    if ch==0 and code=='TK':
                        rect=axes[idx[mark,j]]
                        axis=rect[:,:2]*rect[:,2:3]
                        path[:,[0,2]]+=side*.67*axis
                    else:
                        path[:,0]+=side*(.445 if ch==0 else .132)
                        path[:,2]-=side*(.24 if ch==0 else .102)
                    length=np.linalg.norm(path,axis=1)
                    hit=sky.scene.run(a.copy(),path/length[:,None],length-.11)
                    vis+=np.where(hit<0,1.,np.where(hit>=sky.canopy,.33,.036))*.5
                    rays+=len(hit)
                energy=lens[:,3]*vis/(dist*dist+1.8)
                cosine=np.clip(vec[:,1]/dist,0,1)
                shape=np.clip(1-(dist/radius)**3,0,1)**2
                if ch==0:
                    energy*=shape*(.115+.885*cosine**.73)
                    if aimed:
                        energy=vis*aimed.receive(vec,idx[mark,j])
                        moment[z:z+64].reshape(-1,2)[inside[mark]]+=vec[:,[0,2]]*(energy/dist)[:,None]
                    elif code=='TK':energy*=distribution(vec,rect,lens[:,3])
                else:
                    energy*=shape*(.21+.79*cosine)
                pixels[inside[mark],ch]+=energy
                if code=='TK' and ch==0:
                    halo[z:z+64].reshape(-1)[inside[mark]]+=energy*amber[idx[mark,j]]
    for j in range(2):
        # At Eifel scale a service stall spans just over two flux texels.
        # Limit filtering across its wall and the apron, in physical metres.
        radius=(.51 if j==0 else .56) if eifel else (.73 if j==0 else 1.31)
        field[:,:,j]=gaussian_filter(field[:,:,j],sigma=radius)
    flux=np.uint8(np.clip(np.sqrt(field/1.82)*255.+.5,0,255))
    if code=='TK':
        # Artificial light inside Shiba Park remains on at noon. The roof
        # projection is kept separate from wetness at both tunnel mouths.
        path=sky.root/'Assets/Resources/Courses/TK.bytes'
        samples=np.fromfile(path,'<f4',offset=32,count=15*5220).reshape(-1,15)[4460:]
        coords=raster(n,0,n)
        x,z=coords.T
        relevant=(x>-875)&(x<-565)&(z>-167)&(z<532)
        dist,i=cKDTree(samples[:,:2]).query(coords[relevant])
        def soft(a):
            a=np.clip(a,0,1);return a*a*(3-2*a)
        alpha=soft((14-dist)/5)*soft((i-21)/25)*soft((736-i)/25)
        field2=np.zeros((n*n,2),dtype='u1')
        field2[relevant,0]=np.rint(alpha*255)
        field2[relevant,1]=np.uint8(np.clip((samples[i,2]+12)*7.9,0,255))
        outdoor=field2[:,0]==0
        warmth=gaussian_filter(halo,sigma=.73)/np.maximum(.00001,field[:,:,0])
        field2[outdoor,1]=np.uint8(np.clip(warmth.reshape(-1)[outdoor]*255+.5,0,255))
        flux=np.concatenate([flux,field2.reshape(n,n,2)],axis=-1)
    if aimed:
        from floodaim import pack_moments
        flux=pack_moments(sky,code,flux,field,moment)
    compressor=zlib.compressobj(8,zlib.DEFLATED,-15)
    blob=compressor.compress(flux.tobytes())+compressor.flush()
    out=(Path(destination) if destination else sky.root/'Assets/Resources/Courses')/(code+'Night.bytes')
    tmp=out.with_suffix('.partial')
    with tmp.open('wb') as f:
        f.write(struct.pack('<4s3i3f',b'SGN4' if code=='TK' else b'SGN5' if aimed else b'SGN2',n,k,len(flood),*corner,1/span))
        f.write(flood.astype('<f4').tobytes())
        f.write(axes.astype('<f4').tobytes())
        if code=='TK':f.write(spectra.tobytes())
        f.write(struct.pack('<i',len(bars)))
        f.write(bars.astype('<f4').tobytes())
        f.write(near.astype('u1').tobytes())
        f.write(blob)
    tmp.replace(out)
    meta=out.with_suffix('.bytes.meta')
    if destination is None and not meta.exists():
        meta.write_text('fileFormatVersion: 2\nguid: '+uuid4().hex+'\n')
    print(' ',name,rays,'shadow rays',out.stat().st_size//1024,'KiB',np.round(np.max(field,axis=(0,1)),2),flush=True)
if __name__=='__main__':
    for code in sky.light_sites(sys.argv[1:] or sky.sites):
        bake(code)
