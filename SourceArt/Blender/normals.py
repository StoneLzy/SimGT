"""Preserve authored normals. Repair only missing vectors, in double precision.

Blender's angle weighted vertex normals can cancel at very thin triangles
along an excavated tunnel or a beveled building. One zero vector poisons
an HDR reflection and all the mip levels that reuse it.
"""
from pathlib import Path
import struct,sys
import numpy as np

def restore(p,n,idx,up=2):
    missing=~(np.sum(n*n,axis=1)>1.e-7)
    if not missing.any():return 0
    # Use the largest incident face at a crease, in the winding of the
    # interchange. Leave the artist's normal on every other vertex alone.
    use=idx[missing[idx].any(axis=1)]
    tri=p[use].astype(np.float64)
    normal=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    area=np.linalg.norm(normal,axis=1)
    order=np.argsort(-area)
    unique,occ=np.unique(use[order].reshape(-1),return_index=True)
    winner=order[occ//3]
    ok=missing[unique]&(area[winner]>1.e-14)
    n[missing]=np.eye(3)[up]
    n[unique[ok]]=normal[winner[ok]]/area[winner[ok],None]
    return int(np.count_nonzero(missing))

def check(name,fix=False):
    places=Path(__file__).resolve().parents[2]/'Assets/Resources/Models'
    path=places/(name+'.sgmesh')
    if not path.exists():return 0
    repaired=0
    with path.open('rb+' if fix else 'rb') as f:
        def read(fmt):return struct.unpack('<'+fmt,f.read(struct.calcsize('<'+fmt)))
        def label():return f.read(read('H')[0]).decode()
        assert f.read(4)==b'SGM3'
        for _ in range(read('i')[0]):
            part,kind=label(),label()
            a,b,c,count,faces=read('fffii')
            pos=f.tell()
            attrib=np.frombuffer(bytearray(f.read(count*36)),dtype='<f4').reshape(-1,9)
            idx=np.frombuffer(f.read(faces*12),dtype='<u4').reshape(-1,3)
            changed=restore(attrib[:,:3],attrib[:,3:6],idx,1)
            if changed and fix:
                end=f.tell()
                f.seek(pos)
                f.write(attrib.tobytes())
                f.seek(end)
            repaired+=changed
        assert f.read(1)==b''
    print(name, 'fixed' if fix else 'missing',repaired)
    return repaired

if __name__=='__main__':
    from circuitlight import sites
    fix='--fix' in sys.argv
    errors=sum(check(name,fix) for name,*_ in sites.values())
    if not fix and errors:raise SystemExit(1)
