"""Diffuse sky transfer and distant shadows on Blender-exported circuits.

Run after surroundings.py. The meshes already use Unity metres (Y is up).
Occlusion is estimated with cosine-weighted hemisphere integration at three
heights above each actual ground hit. The second texture carries the first
horizontal moment of the visible sky and two distant sunlight visibilities.
No stored day/night colours. Re-light both moving and static objects in-game.
Python 3.11, NumPy, scipy, Pillow and embreex. Uses a temporary work cache.
"""
import os, struct, sys
import numpy as np
from pathlib import Path
import time, concurrent.futures, multiprocessing
from uuid import uuid4
from PIL import Image
from scipy.ndimage import gaussian_filter
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

root=Path(__file__).resolve().parents[2]
dst=root/'Assets/Resources/Radiance'
work=root/'.work/skyTransfer';work.mkdir(parents=True,exist_ok=True)
# name, lower corner, horizontal size, resolution, altitude range
sites={'TC':('Tsukuba',(-172,-274),655.36,2048,(-8,50)),
       'LS':('Laguna',(-653,-696),1228.8,3072,(-15,112)),
       'SZ':('Suzuka',(-1245,-1094),2293.76,4096,(-20,90)),
       'FJ':('Fuji',(-880,-873),1760.,3072,(-74,170)),
       'BH':('Brands',(-1300,-779),1344.,3072,(-33,87)),
       'MN':('Monza',(-905,-1060),2400.,4096,(-20,80)),
       'IM':('Imola',(-954,-899),2280.,3072,(-24,117)),
       'RB':('Spielberg',(-1045,-868),2048.,3072,(-42,155)),
       'DY':('Speedway',(-970,-1070),2048.,3072,(-5,79)),
       'PI':('Island',(-930,-1296),2112.,3072,(-8,84)),
       'TK':('Shiodome',(-1360,-1296),2560.,3072,(-12,80)),
       'YM':('Marina',(-858,-1150),2192.,3072,(-14,88)),
       'SP':('Spa',(-1270,-1090),2460.,4096,(-38,198))}
# One surveyed coordinate frame and one transfer atlas for the GP, the
# Nordschleife and the endurance link. Keep per-route keys for camera and
# acoustic bakes, canonicalise only the physical illumination packages.
eifel_codes=('NG','NN','NE')
for _route in eifel_codes:
    sites[_route]=('Eifel',(-2208,-1664),6912.,4096,(-144,272))

def site_meshes(code):
    return sites[code][0], ('Eifel' if code in eifel_codes else code)+'Surrounds'

def physical_course(code):
    return 'NG' if code in eifel_codes else code

def light_sites(codes):
    return tuple(dict.fromkeys(physical_course(c) for c in codes))

def eifel_paths():
    """Survey all layouts and both service roads without instantiating cameras."""
    paths=[]
    for key in eifel_codes:
        path=root/'Assets/Resources/Courses'/(key+'.bytes')
        fmt,n,_,entry,exit,*_=np.fromfile(path,'<i4',count=8)
        course=np.fromfile(path,dtype='<f4',offset=32,count=n*15).reshape(n,15)
        paths.append(course[:,:2])
        lane=course[np.arange(entry,exit+1)%n]
        paths.append(lane[:,:2]+lane[:,[4,3]]*lane[:,11:12]*np.float32([1,-1]))
        if fmt==0x33544753:
            _,num=np.fromfile(path,'<i4',count=2,offset=32+60*n)
            if num:paths.append(np.fromfile(path,'<f4',count=4*num,offset=40+60*n).reshape(-1,4)[:,:2])
    return np.concatenate(paths)

def light_chunks(code,with_colours=False,with_uv=False,*,include_surrounds=True):
    """One static lighting scene for the physical survey, including its infield."""
    primary,surrounds=site_meshes(code)
    yield from chunks(primary,with_colours,with_uv)
    if code in eifel_codes and include_surrounds:
        for part in chunks(surrounds,with_colours,with_uv):
            if part[1] not in ('Ranges','CanopyAO','Mark','Crowd','Mesh','Flag','Uniform'):
                yield part

def eifel_ground(xz):
    # DGM1 also covers empty atlas corners and the shoulders between mesh
    # tiles. Never encode an Embree miss as a skyscraper or black crater.
    art=str(root/'SourceArt')
    if art not in sys.path:sys.path.insert(0,art)
    from eifel import dem
    return dem(xz)

def chunks(obj,with_colours=False,with_uv=False):
    with open(root/'Assets/Resources/Models'/(obj+'.sgmesh'),'rb') as f:
        def take(fmt):return struct.unpack('<'+fmt,f.read(struct.calcsize('<'+fmt)))
        def text():return f.read(take('H')[0]).decode()
        assert f.read(4)==b'SGM3'
        for j in range(take('i')[0]):
            label,surf=text(),text()
            x,y,z,n,m=take('fffii')
            attr=np.frombuffer(f.read(n*36),dtype='<f4').reshape(n,9)
            p=attr[:,:3]+np.array([x,y,z],np.float32)
            face=np.frombuffer(f.read(m*12),np.uint32).reshape(-1,3)
            if with_colours:
                rgb=attr[:,6:7].copy().view('u1')[:,:3].astype('f')/255.
                rgb=np.where(rgb>.04045,((rgb+.055)/1.055)**2.4,rgb/12.92)
                if with_uv:yield label,surf,p,face,rgb,attr[:,7:9]
                else:yield label,surf,p,face,rgb
            else:yield label,surf,p,face

def initialise(code,include_surrounds=True):
    global base,scene,triangles,canopy,mm
    base=rtcore_scene.EmbreeScene()
    scene=rtcore_scene.EmbreeScene()
    ground=[];architecture=[];leaves=[]
    for name,kind,p,face in light_chunks(code,include_surrounds=include_surrounds):
        if kind in ('Uniform','Mesh','Ranges','Strait','Crowd','Mark','CanopyAO','Flag','Light','LampGlass'):continue
        tris=p[face]
        if kind in ('Paddock','Gravel','Field','Asphalt','Kerb','Water'):ground.append(tris)
        elif kind in ('Grove','Branch','Sugi','Spray'):leaves.append(tris)
        else:architecture.append(tris)
    triangles=np.concatenate(ground)
    mm=[TriangleMesh(base,triangles)]
    triangles=np.concatenate([triangles,*architecture])
    canopy=len(triangles)
    triangles=np.concatenate([triangles,*leaves])
    mm.append(TriangleMesh(scene,triangles))

def unit(n,phase=0):
    j=np.arange(n,dtype=np.float32)+.5
    r=np.sqrt(j/n)
    phi=j*2.3999632+phase
    return np.column_stack((r*np.cos(phi),np.sqrt(1-r*r),r*np.sin(phi)))

def integrate(pos,h,n,seed):
    # Rotate the Fibonacci points independently in 16 groups, preserving the
    # coherent ray batches needed by the CPU acceleration structure.
    accum=np.zeros((len(pos),3),np.float32)
    pos=pos.copy()
    pos[:,1]+=h
    for vec in unit(n,seed):
        d=np.empty_like(pos);d[:]=vec
        hit=scene.run(pos,d,np.full(len(pos),48,dtype=np.float32),output=1)
        dist,idx=hit['tfar'],hit['primID']
        vis=np.where(idx<0,0.,np.where(idx<canopy,1.,.51)).astype(np.float32)
        vis*=np.maximum(0,1-(dist/48)**2)**2
        accum[:,0]+=vis
        accum[:,1]+=vis*vec[0]
        accum[:,2]+=vis*vec[2]
    return accum/n

def sunlight(pos,code,sun):
    ref=np.fromfile(dst/'Light.bytes',dtype='<f4',count=201).reshape(3,67)
    k=5+31*(code=='LS')
    light=ref[sun,k:k+3]
    result=np.zeros(len(pos),np.float32)
    # Close to the car real-time cascades are used. At long distance, integrate
    # the solar disk with a slightly wider footprint to cover subpixel poles.
    u=np.cross(light,np.array([0,1,0],np.float32))
    u/=np.linalg.norm(u)
    v=np.cross(u,light)
    pos=pos.copy();pos[:,1]+=.064
    for k in range(5):
        d=np.empty_like(pos)
        d[:]=light+.006*np.sqrt((k+.5)/5)*(u*np.cos(2.4*k)+v*np.sin(2.4*k))
        hit=scene.run(pos,d,np.full(len(pos),800,np.float32))
        result+=np.where(hit<0,1.,np.where(hit<canopy,0.,.32))
    return result*.2

def tile(args):
    code,k,n,m=args
    name,corner,span,_,heights=sites[code]
    j,i=np.mgrid[k:k+m,0:n]
    w=span/n
    pos=np.column_stack((corner[0]+(i.ravel()+.5)*w,np.full(i.size,512.),corner[1]+(j.ravel()+.5)*w)).astype(np.float32)
    eifel=code in eifel_codes
    dist=base.run(pos,np.broadcast_to(np.float32([0,-1,0]),pos.shape).copy(),np.full(len(pos),768 if eifel else 600,np.float32),query='DISTANCE')
    pos[:,1]-=dist
    if eifel:
        missing=~np.isfinite(dist)|(dist<230)|(dist>656)
        if np.any(missing):pos[missing,1]=eifel_ground(pos[missing][:,[0,2]])
    y=(pos[:,1]-heights[0])/(heights[1]-heights[0])
    low=integrate(pos,.094,48,.319)
    mid=integrate(pos,1.4,32,1.304)
    high=integrate(pos,4.2,20,.15)
    product=np.column_stack((low[:,0],mid[:,0],high[:,0],y,
                             .5-1.47*low[:,1],.5-1.47*low[:,2],
                             sunlight(pos,code,0),sunlight(pos,code,1))).reshape(m,n,8)
    return k,np.uint8(np.clip(product*255+.5,0,255))

def lower_deck(grid):
    # A downward first-hit query sees only the 130R approach. Recast from
    # beneath the deck for Degner exit. Put this 89.6 m square in the unused
    # corner of the existing atlas, so the lighting pass still uses two taps.
    code='SZ'
    initialise(code)
    height=sites[code][-1]
    start=160
    j,i=np.mgrid[-80:80,-80:80]
    x=-301.1312+(i+.5)*.56
    z=-159.1025+(j+.5)*.56
    p=np.column_stack([x.ravel(),np.full(j.size,32.53),z.ravel()]).astype(np.float32)
    d=base.run(p,np.broadcast_to(np.float32([0,-1,0]),p.shape).copy(),np.full(len(p),48,np.float32),query='DISTANCE')
    p[:,1]-=np.minimum(24,d)
    low=integrate(p,.094,72,.319)
    mid=integrate(p,1.4,48,1.304)
    high=integrate(p,4.2,32,.15)
    data=np.column_stack([low[:,0],mid[:,0],high[:,0],(p[:,1]-height[0])/(height[1]-height[0]),
        .5-1.47*low[:,1],.5-1.47*low[:,2],sunlight(p,code,0),sunlight(p,code,1)])
    block=data.reshape(160,160,8)
    print('Lower bridge sky occlusion',block[80,80].round(3),flush=True)
    grid[start:start+160,start:start+160]=np.uint8(np.clip(block*255+.5,0,255))

def build(code,workers=4,preview=False):
    code=physical_course(code)
    t=time.time()
    name,corner,span,n,heights=sites[code]
    if preview:n=256
    grid=np.zeros((n,n,8),dtype=np.uint8)
    m=32
    dest=work if preview else dst
    if '--bridge' in sys.argv:
        if code!='SZ' or preview:raise ValueError('Use SZ --bridge')
        for off,title in [(0,'Vault'),(4,'Horizon')]:
            grid[:,:,off:off+4]=np.asarray(Image.open(dst/(code+title+'.png')))[::-1]
    else:
        with concurrent.futures.ProcessPoolExecutor(max_workers=workers,initializer=initialise,initargs=[code]) as exe:
            for k,row in exe.map(tile,[(code,k,n,m) for k in range(0,n,m)]):
                grid[k:k+m]=row
                if k%256==0:print(code,k+m,'/',n,'%.2f s'%(time.time()-t),flush=True)
    if code=='SZ' and not preview:lower_deck(grid)
    region=grid[160:320,160:320] if '--bridge' in sys.argv else grid
    for ch,sigma in enumerate([.74,1.27,1.51,0,1.13,1.13,.81,1.072]):
        if sigma:
            region[:,:,ch]=np.clip(gaussian_filter(region[:,:,ch].astype(np.float32),sigma)+.5,0,255).astype(np.uint8)
    for off,title in [(0,'Vault'),(4,'Horizon')]:
        file=work/(code+title+'.png')
        Image.fromarray(grid[::-1,:,off:off+4]).save(file,compress_level=5)
        if not preview:
            path=dest/file.name
            meta=path.with_suffix('.png.meta')
            if code in eifel_codes and not meta.exists():
                # Use the existing 4096-square linear HDR-transfer import
                # profile. Assign a fresh Unity asset id on the first bake.
                profile=(dst/('SP'+title+'.png.meta')).read_text().splitlines()
                meta.write_text('\n'.join('guid: '+uuid4().hex if line.startswith('guid: ') else line for line in profile)+'\n')
            file.replace(path)
    print('Integrated',name,'%.2f s'%(time.time()-t),'range',grid.mean((0,1)).round(2),flush=True)
if __name__=='__main__':
    for code in light_sites([a for a in sys.argv[1:] if a in sites] or sites):
        build(code,4,'--preview' in sys.argv)
