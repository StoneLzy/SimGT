"""Bake road-car LODs from the measured Blender export. See detail.py.

The Python meshoptimizer wheel bundled for Blender lacks the selective seam
locks. Build just the simplifier of upstream v1.3 on first use and cache it
outside Assets. It is an offline dependency only. Original meshoptimizer
code and MIT license remain with the tool in .work.
"""
import ctypes
from functools import lru_cache
from hashlib import sha256
from pathlib import Path
import struct
import subprocess
import sys
from tempfile import TemporaryDirectory
from urllib.request import urlopen
import numpy as np
from detail import root,lib,opt,lod_vertex,levels

release="v1.3"
pinned={
    "LICENSE.md":"f03037ca7bad1e3eb7f4a63fa6084a8baabd5ba30d3c239a9a7f35705d873e26",
    "src/meshoptimizer.h":"e3688ef553f603391747895a5c221ef1528574cc7f8173782417a96cb531f61b",
    "src/simplifier.cpp":"719303b6970398631e30724e8eebc6cd2e7e08b67fe8ab7cbf7eecafdaa08616",
    "src/allocator.cpp":"d2cc48691fe2f4c6d097bf7a766389cfb7f83ca14a5f747e3944332656d02254",
}


@lru_cache(maxsize=1)
def simplifier():
    cache=root/'.work'/('meshoptimizer-'+release)
    cache.mkdir(exist_ok=True,parents=True)
    mac=sys.platform=="darwin"
    binary=cache/("simplifier.dylib" if mac else "simplifier.so")
    if not binary.exists():
        for item,digest in pinned.items():
            local=cache/Path(item).name
            if local.is_file() and sha256(local.read_bytes()).hexdigest()==digest:continue
            address="https://raw.githubusercontent.com/zeux/meshoptimizer/"+release+"/"+item
            with urlopen(address,timeout=40) as request:payload=request.read()
            if sha256(payload).hexdigest()!=digest:raise ValueError("Unexpected meshoptimizer source "+item)
            local.write_bytes(payload)
        with TemporaryDirectory(dir=cache) as work:
            output=Path(work)/binary.name
            subprocess.run(["c++","-dynamiclib" if mac else "-shared","-fPIC","-O3","-std=c++17",
                            "-DNDEBUG","-o",str(output),"simplifier.cpp","allocator.cpp"],cwd=cache,check=True)
            output.replace(binary)
    fn=ctypes.CDLL(str(binary)).meshopt_simplifyWithAttributes
    fn.argtypes=lib.meshopt_simplifyWithAttributes.argtypes
    fn.restype=ctypes.c_size_t
    return fn


# Explicit metre errors. Bound the actual output in object space as well:
# a tiny isolated lens or piece of trim can disappear even at low RMS error.
ABSOLUTE=4
PRUNE=8
PERMISSIVE=32
FIX=1
PROTECT_SEAM=2
PANELS={b'Paint',b'Wrap',b'Glass',b'Roof',b'DarkRoof',b'Factory',b'SideMirror',
        b'Contrast',b'Clear',b'ClearRed',b'Carbon'}
TRIM={b'Insignia',b'Decals',b'Badges',b'Weatherstrip'}
INSTRUMENTS={b'Dials',b'Telemetry',b'SweepA',b'SweepB'}

# Thin lamp surfaces can disappear behind a neighbouring cup even when
# both pieces meet the normal error budget. Only tighten apertures that
# failed the bilateral tests in Tests/LensGeometry.py.
LENS_PARTS={
    'Abarth':(b'Cluster',), 'City':(b'Low',b'Cluster'),
    'FD':(b'PopLamp',b'LensMap'), 'Ferrari':(b'LED',b'Lamp'),
    'GT1':(b'Cluster',), 'Kenmeri':(b'Low',b'Cluster'),
    'LMP':(b'Cluster',), 'MR2':(b'Low',), 'R35':(b'Lamp',b'Brake'),
    'R8':(b'Low',), 'Stingray':(b'Low',), 'SVJ':(b'Low',),
    # The 930 has two near-coincident atlas layers. If the outer layer
    # collapses, the exposed inner UVs light the wrong part of the atlas.
    'Turbo':(b'LensMap',)
}
BEZELS={
    # Occluding material keys, search radius and anchor spacing in metres.
    'City':((b'Contrast',),.011,.006),
    'Ferrari':((b'Interior',b'Metal'),.011,.004),
    'R35':((b'Metal',),.023,.009),
    'R8':((b'Cup',b'Metal'),.011,.006),
    'Stingray':((b'Trim',b'Metal'),.023,.006),
    'SVJ':((b'Metal',b'Carbon'),.011,.004)
}


def aperture_edges(name,pieces):
    if name not in BEZELS:return {}
    from scipy.spatial import cKDTree
    targets,radius,spacing=BEZELS[name]
    lamps=[]
    for ob,mat,pivot,v,ix in pieces:
        key=mat.split(b'@')[0]
        if key not in LENS_PARTS[name] or ob.startswith(b'Lift'):continue
        # The R35's tail has a separate emissive cover. Its rear bracket
        # does not need the constraints of a recessed front projector.
        if name=='R35' and key==b'Brake':continue
        xyz=v['p']+pivot
        lamps.extend((xyz,xyz[ix].reshape(-1,3,3).mean(axis=1)))
    tree=cKDTree(np.concatenate(lamps))
    locks={}
    for i,(ob,mat,pivot,v,ix) in enumerate(pieces):
        if mat.split(b'@')[0] not in targets or ob.startswith(b'OEM'):continue
        xyz=v['p']+pivot
        d=tree.query(xyz,distance_upper_bound=radius)[0]
        near=np.flatnonzero(d<radius)
        if not len(near):continue
        # Keep just one original corner per cell, not the whole assembly.
        cells=np.rint(xyz[near]/spacing).astype('i4')
        take=np.unique(cells,axis=0,return_index=True)[1]
        locks[i]=near[take]
    return locks


def decimate(dest,ix,p,a,weights,lock,error,prune):
    options=ABSOLUTE|PERMISSIVE|(PRUNE if prune else 0)
    return simplifier()(dest.ctypes.data,ix.ctypes.data,len(ix),p.ctypes.data,len(p),12,
        a.ctypes.data,a.strides[0],weights.ctypes.data,len(weights),lock.ctypes.data,
        3*30,error,options,None)


def packed(v,indices):
    # Cache-local triangles and first-use vertex order. Keep every selected
    # corner's own point, colour, UV island and split normal as a unit.
    order=np.empty(len(indices),'u4')
    opt.optimize_vertex_cache(order,indices,vertex_count=len(v))
    ids,first,rev=np.unique(order,return_index=True,return_inverse=True)
    remap=np.argsort(first)
    return v[ids[remap]],np.uint32(np.argsort(remap)[rev.ravel()])


def reduce_part(v,original,mat,ob,tier,name,bezel=None):
    key=mat.split(b'@')[0]
    if key in INSTRUMENTS or ob.endswith(b'Needle') or len(v)<85 or len(original)<3*50:
        return v,original
    wheel=ob.startswith(b'OEM')
    panel=key in PANELS
    cabin=key in (b'Interior',b'Hand',b'Suit') or ob.startswith((b'Steering',b'Cabin'))
    rubber=wheel and key in (b'Rubber',b'WheelSkin')
    decals=key in TRIM or ob.startswith(b'Plate')
    # The small numbers are physical displacement targets in metres. Coated
    # surfaces receive a stronger normal term so a highlight cannot spread
    # from a small turned edge across an entire door or rear deck.
    if panel or decals:
        error=(.00039,.00108,.00243)[tier];normal=(.214,.187,.166)[tier]
    elif cabin and not (name=='Ferrari' and not wheel):
        error=(.0038,.0091,.018)[tier];normal=(.014,.011,.008)[tier]
    elif rubber:
        error=(.0019,.0037,.007)[tier];normal=(.008,.006,.004)[tier]
    elif wheel:
        error=(.0017,.0037,.0075)[tier];normal=(.024,.022,.013)[tier]
    else:
        error=(.00107,.00232,.00495)[tier];normal=(.082,.071,.049)[tier]
    if key in (b'Trim',b'Metal',b'Disc') and not wheel and len(original)>3*30000:normal*=.52
    optic=key in LENS_PARTS.get(name,())
    if optic:
        if len(original)<=3*500:return v,original
        error=min(error,(.00027,.00049,.00078)[tier])
        normal=max(normal,.079)
    p=np.ascontiguousarray(v['p'],'f')
    ix=original
    # The 458 export carries both windings of opaque panels. The shader
    # shades both sides already. Keep the first matching triangle.
    if name=='Ferrari' and key not in (b'Glass',b'Clear',b'ClearRed'):
        error*=.72
        ids=np.unique(p.view('V12').ravel(),return_inverse=True)[1]
        tri=np.sort(ids[ix].reshape(-1,3),axis=1).astype('u4')
        keep=np.unique(tri.view('V12').ravel(),return_index=True)[1]
        ix=ix.reshape(-1,3)[np.sort(keep)].ravel()
    lock=np.zeros(len(v),'u1')
    if b'@' in mat:
        a=np.ascontiguousarray(np.hstack([v['n'],v['uv']]),'f')
        w=np.float32([normal]*3+[.114 if panel else .042]*2)
        _,where,keys=np.unique(p.view('V12').ravel(),return_index=True,return_inverse=True)
        lock[(v['uv']!=v['uv'][where[keys]]).any(axis=1)]=PROTECT_SEAM
    else:
        a=np.ascontiguousarray(v['n'],'f')
        w=np.float32([normal]*3)
    extremes=np.r_[p.argmin(axis=0),p.argmax(axis=0)]
    lock[extremes]=FIX
    if bezel is not None:lock[bezel]=FIX
    faces=ix.reshape(-1,3)
    if panel or key==b'Trim' and not wheel:
        other=faces[:,[1,2,0]]
        spread=np.max(np.sum((v['n'][faces]-v['n'][other])**2,axis=2),axis=1)
        span=np.max(np.sum((p[faces]-p[other])**2,axis=2),axis=1)
        limit=(.032,.067,.118)[tier]*(1 if panel else 1.55)
        lock[faces[spread*span>limit**2].ravel()]=FIX
    dest=np.empty(len(ix),'u4')
    n=decimate(dest,ix,p,a,w,lock,error,not (panel or optic))
    def lost_edge():
        if not n:return True
        q=p[dest[:n]]
        return any(np.max(np.abs(fn(p,axis=0)-fn(q,axis=0)))>.000028 for fn in (np.max,np.min))
    if lost_edge():
        # At isolated pieces even a locked tip can lose all its triangles.
        # Keep its incident faces and switch off disconnected-part pruning.
        lock[faces[np.isin(faces,extremes).any(axis=1)].ravel()]=FIX
        n=decimate(dest,ix,p,a,w,lock,error,False)
        if lost_edge():return v,original
    if not n or n>=len(original)*(.785 if panel else .935):return v,original
    return packed(v,dest[:n])


def write_part(f,v,indices):
    assert len(indices)>0 and not len(indices)%3 and indices.max()<len(v)
    # SNorm16 preserves reflection normals. UNorm16 keeps a UV within
    # 1/32 texel at 4096 pixels. Repeating atlases retain full float UVs.
    compact=bool(v['uv'].min()>=0 and v['uv'].max()<=1)
    raw=np.zeros(len(v),lod_vertex[compact])
    raw['p']=v['p']
    raw['n'][:,:3]=np.rint(np.clip(v['n'],-1,1)*32767.)
    raw['rgba']=v['rgba']
    raw['uv']=np.rint(v['uv']*65535.) if compact else v['uv']
    f.write(struct.pack('<iiI',len(v),len(indices)//3,compact))
    f.write(raw.tobytes())
    f.write(indices.astype('<u2' if len(v)<=65535 else '<u4',copy=False).tobytes())


def bake(name,pieces,package):
    bezels=aperture_edges(name,pieces)
    stats=[sum(len(t[-1])//3 for t in pieces)]
    previous=[len(p[-1]) for p in pieces]
    package.mkdir(exist_ok=True,parents=True)
    for tier,label in enumerate(levels):
        total=0
        path=package/(name+label+'.sgmesh')
        with path.open('wb') as f:
            f.write(b'SGD1'+struct.pack('<i',len(pieces)))
            for i,(ob,mat,org,v,ix) in enumerate(pieces):
                a,b=reduce_part(v,ix,mat,ob,tier,name,bezels.get(i))
                for title in (ob,mat):f.write(struct.pack('<H',len(title))+title)
                f.write(struct.pack('<fff',*org))
                if len(b)>=previous[i]*.91:
                    f.write(struct.pack('<ii',0,0))
                else:
                    write_part(f,a,b)
                    previous[i]=len(b)
                total+=previous[i]//3
        stats.append(total)
    print(name,*stats,flush=True)
