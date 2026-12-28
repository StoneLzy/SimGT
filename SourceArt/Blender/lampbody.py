"""Bake floodlight shadow volumes directly from the metre-scale Blender exports.

Run .work/py SourceArt/Blender/lampbody.py after changing cars. Axle space
is shared with the game. Keep the factory body plus two swappable rear ends
and a second slot for the retractable hard top. The large render model never
goes through the reflection proxy or the distance decimator here.
"""
from pathlib import Path
import struct
from uuid import uuid4
import zlib
import numpy as np
from scipy import ndimage as nd
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from circuitlight import chunks, dst, root

W,H,D=48,36,96
TAIL=36
STEP=.06
PACK=(8,4,2)  # Reserve the tile after the last model for the 458 roof. See BodyFields.cginc.
SHIFT=np.array([W/2,3,D/2])
SHAPE=np.array([W,H,D])
PATH=dst/'BodyFields.bytes'


def garage():
    from reflections import settings
    names=[name for name in settings if (root/'Assets/Resources/Models'/(name+'.sgmesh')).is_file()]
    assert len(names)<np.prod(PACK) and names[3]=='Ferrari'
    return names+['Ferrari']


def meshes(name,roof):
    groups=[[],[],[],[]]
    for label,kind,p,ix in chunks(name):
        k=kind.split('@')[0]
        if k in ('Telemetry','Dials','Number','SweepA','SweepB') or label=='Splitter':continue
        if label.startswith('Hardtop ') and not roof:continue
        group={'Spoiler':2,'Blade':3}.get(label,1 if k in ('Factory','FactoryBase','StopBar') else 0)
        if group and p[:,2].max()>-1.1:raise ValueError((name,label,p[:,2].max()))
        groups[group].append(p[ix])
    for label,kind,p,f in chunks('Wheelhouses'):
        if label==name:groups[0].append(p[f])
    return [np.concatenate(g) if g else np.empty((0,3,3),'f') for g in groups]


def hits(tri):
    # Trace from six sides. Two quarter-cell offsets per axis retain thin
    # spoilers and curved mirrors even when no vertex falls in that cell.
    shell=np.zeros(SHAPE,bool)
    if not len(tri):return shell
    scene=rtcore_scene.EmbreeScene()
    model=TriangleMesh(scene,tri)
    for ax in range(3):
        u,v=[a for a in range(3) if a!=ax]
        grid=np.mgrid[:2*SHAPE[u],:2*SHAPE[v]].reshape(2,-1).T
        x=np.zeros((len(grid),3),'f')
        x[:,[u,v]]=(.5*grid+.25-SHIFT[[u,v]])*STEP
        for sign in (1,-1):
            x[:,ax]=-sign*4.
            d=np.zeros_like(x)
            d[:,ax]=sign
            t=scene.run(x,d,np.full(len(x),9.,dtype='f'),query='DISTANCE')
            good=t<8
            idx=np.floor((x[good]+d[good]*t[good,None])/STEP+SHIFT).astype(int)
            if (idx<1).any() or (idx>=SHAPE-1).any():raise ValueError((idx.min(0),idx.max(0)))
            shell[tuple(idx.T)]=True
    return shell


def sdf(shell):
    # Preserve wheel arches and wing gap. Repair one-voxel cracks in the
    # interior only. The measured outer surface is not dilated.
    closed=nd.binary_fill_holes(nd.binary_closing(shell,border_value=0))
    body=shell|nd.binary_erosion(closed)
    metric=nd.distance_transform_edt(~body)
    metric[body]=.24-nd.distance_transform_edt(body)[body]
    # Crossing near the centre of boundary voxels avoids thick silhouettes.
    signed=STEP*metric
    return np.clip(np.rint((signed+.16)*255),0,255).astype('u1')


def tile(i):
    x,y,_=PACK
    return (i%x,i//x%y,i//(x*y))


def build():
    mw,mh,md=np.array(PACK)*[W,H,D+2*TAIL]
    atlas=np.full((mw,mh,md),255,'u1')
    names=garage()
    for i,name in enumerate(names):
        shell,original,lip,wing=map(hits,meshes(name,i==len(names)-1))
        full=sdf(shell|original)
        rears=[sdf(shell|a)[:,:,:TAIL] for a in (lip,wing)]
        x,y,z=np.array(tile(i))*[W,H,D+2*TAIL]
        atlas[x:x+W,y:y+H,z:z+D+2*TAIL]=np.concatenate([full,*rears],axis=2)
        print(i,name,shell.sum(),original.sum(),lip.sum(),wing.sum(),flush=True)
    pack=zlib.compressobj(8,wbits=-15)
    data=pack.compress(atlas.T.tobytes())+pack.flush()
    PATH.write_bytes(struct.pack('<4sIIIIf',b'SGS1',mw,mh,md,len(names)-1,STEP)+data)
    meta=PATH.with_suffix('.bytes.meta')
    if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid4().hex+'\n')
    print(PATH,len(data),flush=True)


if __name__=='__main__':build()
