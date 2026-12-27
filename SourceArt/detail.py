"""View-dependent meshes from our Blender packages. The finest representation
is never rewritten. Preserve material and wheel/animation object boundaries.
Run after Blender/production.py. Uses meshoptimizer by Arseny Kapoulkine.
    .work/py SourceArt/detail.py [model ...] [--out folder]
"""
import argparse
import numpy as np, meshoptimizer as opt
from pathlib import Path
import struct,sys
from meshoptimizer.simplifier import lib
from ctypes import c_size_t as sz,c_void_p as ptr,c_float,c_uint
# Wheels for 0.2.30a0 omit this C signature on macOS ARM64.
lib.meshopt_simplifyWithAttributes.argtypes=[ptr,ptr,sz,ptr,sz,sz,ptr,sz,ptr,sz,ptr,sz,c_float,c_uint,ptr]
lib.meshopt_simplifyWithAttributes.restype=sz
root=Path(__file__).resolve().parents[1]
folder=root/'Assets'/'Resources'/'Models'
vertex=np.dtype([('p','<f4',3),('n','<f4',3),('rgba','u1',4),('uv','<f4',2)])
lod_vertex=tuple(np.dtype([('p','<f4',3),('n','<i2',4),('rgba','u1',4),('uv',uv,2)])
                 for uv in ('<f4','<u2'))
levels=('Close','Tour','Field')

def load(name,package=None):
    path=(package or folder)/(name+'.sgmesh')
    if package and not path.is_file():path=folder/(name+'.sgmesh')
    with path.open('rb') as f:
        def get(fmt):
            return struct.unpack('<'+fmt,f.read(struct.calcsize('<'+fmt)))
        def label():return f.read(get('H')[0])
        magic=f.read(4)
        assert magic in (b'SGM3',b'SGD1')
        inherited=None
        for j in range(get('i')[0]):
            ob=label()
            mat=label()
            x,y,z,n,m=get('fffii')
            if magic==b'SGM3':
                v=np.frombuffer(f.read(n*36),vertex)
                ix=np.frombuffer(f.read(m*12),np.uint32)
            elif n==0 and m==0:
                # No redundant vertices or draw-state change for pieces
                # already optimal at the preceding level.
                if inherited is None:
                    suffix=next(t for t in levels if name.endswith(t))
                    previous=('',*levels)[levels.index(suffix)]
                    inherited=list(load(name[:-len(suffix)]+previous,package))
                old,surface,origin,v,ix=inherited[j]
                assert (old,surface,origin)==(ob,mat,(x,y,z))
            else:
                uv_code=get('I')[0]
                dtype=lod_vertex[uv_code]
                raw=np.frombuffer(f.read(n*dtype.itemsize),dtype)
                v=np.empty(n,vertex)
                v['p']=raw['p'];v['n']=raw['n'][:,:3].astype('f')/32767.
                v['rgba']=raw['rgba']
                v['uv']=raw['uv'].astype('f')/65535. if uv_code else raw['uv']
                if n<=65535:ix=np.frombuffer(f.read(m*6),'<u2').astype('<u4')
                else:ix=np.frombuffer(f.read(m*12),'<u4')
            yield ob,mat,(x,y,z),v,ix
        assert f.read(1)==b''
def reduce(v,ix,mat,mid,close=False,model=None,blender=False):
    kind=mat.split(b'@')[0]
    clear=kind in (b'Paint',b'Wrap',b'Factory',b'Glass',b'RoundStop',b'Tail',b'SideMirror')
    seat=kind in (b'Interior',b'Dials',b'Trim',b'WheelSkin',b'Metal',b'Rubber')
    frac=(.234 if clear else .105 if seat else .164) if mid else (.064 if clear else .021 if seat else .046)
    if close:frac=.374 if clear else .094 if kind==b'Interior' else .207
    budget=round(max(46 if close else 26,len(ix)/3*frac))
    if len(ix)<=budget*3:return v,ix
    valid=np.ascontiguousarray(v['p'],np.float32)
    norm=np.ascontiguousarray(v['n'],np.float32)
    if b'@' in mat:
        attrs=np.ascontiguousarray(np.hstack([norm,v['uv']]),np.float32)
        w=np.float32([.031]*3+[.167]*2)
    else:
        attrs=norm
        w=np.float32([.026]*3)
    if close:w[:3]=.017
    lock=None
    if model=='Trueno' and kind==b'Contrast':
        # In the donor mesh a 2 mm rolled edge shares vertices with the
        # black door skin. Collapsing that edge interpolates its inward
        # normal across the entire panel. Constrain only the outward ring.
        w[:3]=.086
        faces=ix.reshape((-1,3))
        spread=np.linalg.norm(norm[faces]-norm[faces[:,[1,2,0]]],axis=2)
        lock=np.zeros(len(v),np.uint8)
        lock[faces[spread.max(axis=1)>.24].ravel()]=1
        x,y,z=valid.T
        if not blender:y,z=z,y
        lock[(abs(x)<.71)|(z>.516)|(abs(y)>.75)|(abs(norm[:,0])<.78)]=0
    out=np.empty(len(ix),np.uint32)
    # Collapse small disconnected bolts and intersecting trim pieces on the
    # cheaper levels. Retain normals and UVs around visible painted panels.
    tol=(.015 if clear else .031) if mid else (.051 if clear else .09)
    if close:
        # The simplifier measures error in units of the bounding box.
        # At roughly 400 px/m aim for a fraction of a pixel at the panel
        # silhouette. Retain hard edges and UV seams in this mesh.
        goal=.000852 if clear else .0024 if kind==b'Interior' else .00134
        tol=goal/max(.1,float(np.ptp(valid,axis=0).max()))
    num=opt.simplify_with_attributes(out,ix,valid,attrs,w,vertex_lock=lock,target_index_count=budget*3,target_error=tol,options=opt.SIMPLIFY_PRUNE)
    if not close and lock is None and num>budget*5:
        # Some licensed parts arrive with hard seams at every
        # triangle. Weld only coincident positions, keeping UV discontinuities.
        k=np.rint(valid/(.00019 if mid else .00077)).astype('i4')
        if b'@' in mat:k=np.column_stack((k,np.rint(v['uv']*2048).astype('i4')))
        keys=k.view('V'+str(k.shape[1]*4)).ravel()
        take,rev=np.unique(keys,return_index=True,return_inverse=True)[1:]
        ids=np.ascontiguousarray(rev.ravel()[ix],np.uint32)
        new=np.empty_like(out)
        count=opt.simplify_with_attributes(new,ids,valid[take],attrs[take],w,target_index_count=budget*3,target_error=tol,options=opt.SIMPLIFY_PRUNE)
        if count>0 and count<num:
            out[:count]=take[new[:count]];num=count
    if not num:return v,ix
    result=np.empty(num,dtype=np.uint32)
    opt.optimize_vertex_cache(result,out[:num],vertex_count=len(v))
    unique,first,rev=np.unique(result,return_index=True,return_inverse=True)
    if close:
        # Store vertices in order of first access to improve locality.
        order=np.argsort(first)
        return v[unique[order]],np.uint32(np.argsort(order)[rev.ravel()])
    return v[unique],np.uint32(rev.ravel())
def bake(name,package=folder):
    from coach_layers import bake as write
    write(name,list(load(name)),package)


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('models',nargs='*')
    cli.add_argument('--out',type=Path,default=folder)
    args=cli.parse_args()
    for car in args.models or [f.stem[:-5] for f in sorted(folder.glob('*Field.sgmesh'))]:
        bake(car,args.out)
