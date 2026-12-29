"""Measure the sightlines above each circuit, from a representative driver's eye.

Plan the landscape against the entire lap instead of comparing only the grid.
Percentages are counts of rays, not percentages of screen pixels. Road-relative
elevations and camera bank are approximations. Trees are fitted solids derived
from the alpha mask; signs, foliage and fence mesh are not rendered here.
Usage: .work/py Tests/DriverHorizon.py [SP RB ...] --out Docs/Tests/Horizon.csv
"""
from pathlib import Path
import argparse
import csv
import struct
from PIL import Image
import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

from MixedForest import species,root
from circuitlight import sites,site_meshes
from broadcast import folder

NAMES=['sky','canopy','terrain','ranges','bank','stand','city','other','water']
HEIGHTS=np.array([-.75,1,3,5,7,10,14,19])
AZIMUTH=np.arange(-48,49,2)
STEP=10


def envelope():
    # Area-equivalent width every 1/8 crown, fitted on the rendered alpha.
    with Image.open(root/'Assets/Resources/Surface/CanopyGrove.png') as im:
        alpha=np.asarray(im)[::-1,:,3].reshape(4,512,8,512).transpose(0,2,1,3)
    width=(alpha.reshape(32,8,64,512)>115).mean(axis=(2,3))
    width=.25*np.c_[width[:,:1],width[:,:-1]+width[:,1:],width[:,-1:]]
    # A hexagonal outline whose average projected width matches the tile.
    t=np.arange(6)*np.pi/3
    return (width[:,:,None,None]*np.stack([np.sin(t),np.zeros_like(t),np.cos(t)],axis=-1)*1.017+
            np.linspace(-.5,.5,9)[None,:,None,None]*np.array([0.,1.,0.])).astype('f')


def trunks(p,coord,tint,code,crowns,label):
    pos=p.reshape(-1,4,3)
    centre=.5*(pos[:,0]+pos[:,2])
    mask=np.r_[True,np.linalg.norm(np.diff(centre,axis=0),axis=1)>=.01]
    size=pos[mask,3,1]-pos[mask,0,1]
    tree=species(coord[::4][mask],tint[::4][mask],code,label)
    verts=centre[mask,None,None]+size[:,None,None,None]*crowns[tree]
    a=verts[:,:-1];b=np.roll(a,1,axis=2)
    c=verts[:,1:];d=np.roll(c,1,axis=2)
    first=np.stack([a,b,c],axis=-2);second=np.stack([b,c,d],axis=-2)
    return np.concatenate([first,second]).reshape(-1,3,3)


def kind(label,surface,eifel=False):
    s=label.lower()
    if surface in ('Mark','Mesh','CanopyAO','Light','LampGlass','Uniform','Flag','Lattice','Crowd','MetroPanel'):return None
    if surface in ('Strait','Water'):return 'water'
    if surface=='Ranges':return 'ranges'
    if surface in ('Field','Paddock','Asphalt','Gravel','Escarpment','SafetySurface','Kerb'):return 'terrain'
    if surface in ('Branch','Wood','Grove') or 'palms' in s:return 'canopy'
    if eifel:
        if 'steel upright' in s:return 'bank'
        if 'country lanes' in s:return 'terrain'
        if any(t in s for t in ('tribuene','tribüne','terrasse ','boxengasse','fahrerlager',
            'rennleitung','zeitnahme','pressehaus','observation deck','open back straight stand')):return 'stand'
        if any(t in s for t in ('villages •','nürburg •','boulevard','hillside bridge','eifel crossing')):return 'city'
    if surface in ('CityWall','CurtainWall','Landmark') or any(t in s for t in (
        'hotel','ward ','apartment','residential','office','tunnel','interchange','rail corridor','viaduct')):return 'city'
    if any(t in s for t in ('stadium','stands','stand ','grandstand','pavilion','suite','roof','canopy','terrace',
        'balcony','spectator','garage','service bays','paddock','pit wall','pit building','tribune','bleacher',
        'race control','concourse','gallery',' • seating','pit complex','sky boxes')):return 'stand'
    if surface in ('Safety','Concrete') or any(t in s for t in ('armco','fence','guardrail','barrier','ring wall')):return 'bank'
    return 'other'


def geometry(code,crowns,surrounds):
    groups=[];limits=[];ids=[]
    # The layout order follows Tracks.Code and Scenery's mask bits, not
    # circuitlight's ordering of physical sites.
    route={'NN':1,'NG':2,'NE':4}.get(code)
    dtype=np.dtype([('position','<f4',3),('normal','<f4',3),('tint','u1',4),('uv','<f4',2)])
    models=site_meshes(code)
    if not surrounds:models=models[:1]
    for model in models:
        with (root/'Assets/Resources/Models'/(model+'.sgmesh')).open('rb') as f:
            def read(fmt):return struct.unpack('<'+fmt,f.read(struct.calcsize('<'+fmt)))
            def word():return f.read(read('H')[0]).decode()
            assert f.read(4)==b'SGM3'
            for _ in range(read('i')[0]):
                label,surface=word(),word()
                x,y,z,n,m=read('fffii')
                category=kind(label,surface,route is not None)
                if route and label.startswith('@'):
                    mask=int(label[1])
                    assert 1<=mask<=7,label
                    if not mask & route:category=None
                if category is None:
                    f.seek(n*36+m*12,1)
                    continue
                data=np.frombuffer(f.read(n*36),dtype=dtype)
                faces=np.frombuffer(f.read(m*12),dtype='<u4').reshape(-1,3)
                pos=data['position']+np.array([x,y,z],'f')
                if surface=='Grove':
                    triangles=trunks(pos,data['uv'],data['tint'][:,:3],code,crowns,label)
                else:
                    if surface=='Branch' and n%9==0:
                        a=pos.reshape(-1,9,3)
                        a[:]=a[:,4:5]+.78*(a-a[:,4:5])
                    triangles=pos[faces]
                limits.append(len(triangles));ids.append(NAMES.index(category));groups.append(triangles)
    return np.concatenate(groups),np.cumsum(limits),np.asarray([*ids,0],np.uint8)


def direction(code):
    path=folder/(code+'.bytes')
    n=int(np.fromfile(path,'<i4',count=2)[1])
    road=np.fromfile(path,'<f4',count=n*15,offset=32).reshape(-1,15)[::STEP]
    eye=road[:,[0,2,1]]+np.float32([0,1.18,0])
    front=np.roll(eye,-1,axis=0)-np.roll(eye,1,axis=0)
    front/=np.linalg.norm(front,axis=1,keepdims=True)
    right=np.stack([front[:,2],-road[:,7]*(.747 if code=='DY' else .382),-front[:,0]],axis=-1)
    up=np.cross(front,right)
    up/=np.linalg.norm(up,axis=1,keepdims=True)
    right=np.cross(up,front)
    h=np.deg2rad(HEIGHTS)[:,None]
    a=np.deg2rad(AZIMUTH)[None,:]
    coords=np.stack([np.cos(a)*np.cos(h),np.sin(a)*np.cos(h),np.sin(h)+0*a],axis=-1)
    vectors=coords.reshape(-1,3)@np.stack([front,right,up],axis=1)
    return eye.astype('f'),vectors.astype('f')


def sweep(code,crowns,surrounds=False):
    geometry_data,limits,ids=geometry(code,crowns,surrounds)
    eye,vectors=direction(code)
    scene=rtcore_scene.EmbreeScene()
    mesh=TriangleMesh(scene,geometry_data)
    hit=scene.run(np.repeat(eye,vectors.shape[1],axis=0),vectors.reshape(-1,3),output=1)
    group=np.searchsorted(limits,hit['primID'],side='right')
    cover=np.where(hit['primID']<0,0,ids[group]).reshape(len(eye),len(HEIGHTS),len(AZIMUTH))
    distance=np.where(hit['primID']<0,100000,hit['tfar']).reshape(cover.shape)
    return cover,distance


def measure(code,cover,distance):
    def profile(mask):return mask.mean(axis=(1,2))
    rays=cover[:,1:]
    arrays=[profile(rays==idx) for idx in range(len(NAMES))]
    arrays.append(profile((rays==1)&(distance[:,1:]<52)))
    arrays.append(profile((rays==1)&(distance[:,1:]>135)))
    arrays.append(profile((rays!=0)&(distance[:,1:]<27)))
    arrays.append(profile((rays[:,0:3]==0)|(distance[:,1:4]>350)))
    arrays.append(profile(cover[:,:4]==8))
    # Retain the clearest and densest 150 m windows for art review.
    window=15
    values=np.array(arrays).T
    assert abs(values[:,:len(NAMES)].sum(1)-1).max()<1.e-5
    half=window//2
    smoothed=sum(np.roll(values,k,axis=0) for k in range(-half,half+1))/window
    out=[code,len(cover),cover.size,*np.round(values.mean(axis=0)*100,2)]
    for idx in [0,1,3,5,6,7,-1]:
        i=smoothed[:,idx].argmax()
        high=smoothed[i,idx]*100
        out.extend([i*STEP if high>.01 else '',round(high,2)])
    return out,values


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('venues',nargs='*')
    p.add_argument('--out',type=Path)
    p.add_argument('--detail',type=Path)
    p.add_argument('--surrounds',action='store_true')
    opt=p.parse_args()
    crowns=envelope()
    keys=NAMES+['near_trees','far_trees','near_all','open_horizon','water_low']
    head=['site','eye_positions','rays',*keys]
    for key in ('sky','canopy','ranges','stand','city','other','water'):
        head.extend([key+'_station_m',key+'_peak_pct'])
    rows=[];detail=[]
    for code in opt.venues or list(sites):
        cover,distance=sweep(code,crowns,opt.surrounds)
        row,series=measure(code,cover,distance)
        rows.append(row)
        print(*row,flush=True)
        if opt.detail:
            detail.extend([code,k*STEP,*np.round(v*100,2)] for k,v in enumerate(series))
    if opt.out:
        with opt.out.open('w',newline='') as f:csv.writer(f).writerows([head,*rows])
    if opt.detail:
        with opt.detail.open('w',newline='') as f:csv.writer(f).writerows([['site','station_m',*keys],*detail])

