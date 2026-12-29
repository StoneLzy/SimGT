"""Recover the glass on models where it shared the carbon, paint or cabin atlas.

The figures below identify the *existing* glass, never a rectangular replacement.
Centres and spans are millimetres in SimGT chassis space (+Z forward). Components
are matched after scale, axle and donor corrections, before baking the LODs.
Run this script with --out to also migrate an older exported fleet.
"""
import sys
import struct
from pathlib import Path
from io import BytesIO
import numpy as np
from roadparts import islands

# Material, lens centre, face width and height. The two GT1 mirrors really are
# staggered on their wheel arches. The port one is 156 mm farther forward.
CENTRE={
    'Trueno':   ('Interior',   0,1186,125,185,56),
    'Roadster': ('Trim',       0,1104, 81,251,60),
    'Fit':      ('Wrap',       0,1321,496,225,52),
    'Swift':    ('Interior',   0,1290,475,216,62),
    'Hako':     ('Interior',   0,1267,141,187,50),
    'GRYaris':  ('Interior',  -2,1251,509,228,39),
    'Altezza':  ('Interior',   5,1241,259,268,75),
    'AMGGT':    ('Metal',    -14,1076,-32,189,54),
}
DOORS={
    'SVJ':     ('Metal',1026,826,739,205,109),
    'LeMans':  ('Wrap',  913,701,790,161,78),
    'Quattro': ('Trim',  838,969,532,222,119),
    'GT1':     ('Wrap',  949,846,1414,178,92),
}
REMAP={'Carrera':('Mirror',), 'Yaris':('Mirror',), 'LC500':('Mirror',),
       'GRSupra':('Mirror','SideMirror'), 'AMGGT':('SideMirror',)}
MODELS=tuple(sorted(set(CENTRE)|set(DOORS)|set(REMAP)|{'Elise','AMGGT16'}))

def cut(part,mask):
    ob,mat,org,v,ix=part
    used,rev=np.unique(ix.reshape(-1,3)[mask],return_inverse=True)
    return ob,mat,org,v[used],rev.ravel().astype('<u4')

def face(part,spec):
    _,_,org,v,ix=part
    typ,x,y,z,w,h=spec
    expect=np.array([x,y,z])*.001
    p=v['p']+org
    t=ix.reshape(-1,3)
    # Work in the vicinity of the specified glass only. The frame often
    # belongs to the very same material, joined to the lens at its bevel.
    near=(np.abs(p-expect)<[w*.0005+.02,h*.0005+.018,.117]).all(1)
    candidates=np.flatnonzero(near[t].all(1))
    if not len(candidates):return
    tri=p[t[candidates]]
    n=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    n/=np.maximum(1e-10,np.linalg.norm(n,axis=1,keepdims=True))
    ids=candidates[(n[:,2]<-.68)&(abs(n[:,1])<.39)]
    if not len(ids):return
    group,lo,hi=islands(p,t[ids])
    error=np.linalg.norm((lo+hi)*.5-expect,axis=1)
    error+=np.linalg.norm((hi-lo)[:,:2]-np.array([w,h])*.001,axis=1)
    j=error.argmin()
    if error[j]>.009:return
    # Reject thin rings of trim (particularly the separate AE86 bezel).
    a,b,c=p[t[ids[group==j]]].transpose(1,0,2)
    projected=np.abs(np.cross(b-a,c-a)[:,2]).sum()*.5
    if projected<w*h*.48e-6:return
    mask=np.zeros(len(t),bool)
    mask[ids[group==j]]=True
    return mask

def extract(parts,spec,name):
    result=[]
    for j,part in enumerate(parts):
        ob,mat,org,v,i=part
        if mat.split(b'@')[0]!=spec[0].encode() or not ob.startswith(b'Shell'):continue
        mask=face(part,spec)
        if mask is not None:result.append((j,mask))
    if len(result)!=1:raise ValueError((name,'check OEM mirror aperture',spec,len(result)))
    j,mask=result[0]
    lens=cut(parts[j],mask)
    if mask.all():parts.pop(j)
    else:parts[j]=cut(parts[j],~mask)
    return lens

def assign(part,surface):
    ob,_,org,v,ix=part
    v=v.copy()
    p=v['p']+org
    for s in ([0] if surface=='Mirror' else [-1,1]):
        mask=(s*p[:,0]>=0)
        if not mask.any():continue
        # Use the signed horizontal direction of the real lens, including
        # the fore/aft component of the rake. The shader flips U once.
        x,y,z=(p[mask]-p[mask].mean(axis=0)).T
        u=x+z*np.dot(x,z)/max(1e-10,np.dot(x,x))
        xy=np.stack([u,y],axis=1)
        span=np.ptp(xy,axis=0)
        if span[0]<.05 or span[1]<.025:raise ValueError(('not a mirror',ob,span))
        v['uv'][mask]=.024+.952*(xy-xy.min(0))/span
    return ('Shell '+surface).encode(),surface.encode(),org,v,ix

def correct(name,parts,folder):
    existing={mat for _,mat,*_ in parts}
    if name in CENTRE and b'Mirror' not in existing:
        parts.append(assign(extract(parts,CENTRE[name],name),'Mirror'))
    if name in DOORS and b'SideMirror' not in existing:
        mat,x,y,z,w,h=DOORS[name]
        left=(mat,-833,836,1570,186,96) if name=='GT1' else (mat,-x,y,z,w,h)
        a,b=[extract(parts,info,name) for info in (left,DOORS[name])]
        assert a[2]==b[2]
        if name=='GT1':
            for m in [a,b]:parts.append(assign(m,'SideMirror'))
        else:
            both=(*a[:3],np.concatenate([a[3],b[3]]),np.r_[a[4],b[4]+len(a[3])])
            parts.append(assign(both,'SideMirror'))
    if name=='Elise' and b'Mirror' not in existing:
        j=next(j for j,p in enumerate(parts) if p[1]==b'SideMirror')
        p=parts[j]
        centre=np.abs(p[3]['p'][p[4].reshape(-1,3),0]).max(1)<.20
        parts[j]=assign(cut(p,~centre),'SideMirror')
        parts.append(assign(cut(p,centre),'Mirror'))
    if name=='AMGGT16' and b'Mirror' not in existing:
        # Same donor and mount as the GT R. Its lens was the sole cabin
        # component exported with the exterior chrome on the original.
        import detail
        donor=list(detail.load('AMGGT',folder))
        pane=next((p for p in donor if p[1]==b'Mirror'),None)
        if pane is None:pane=extract(donor,CENTRE['AMGGT'],'AMGGT')
        pane=assign(pane,'Mirror')
        pane[3]['p'][:,1]+=.0011
        parts.append(pane)
    for j,p in enumerate(parts):
        if p[1].decode() in REMAP.get(name,()):parts[j]=assign(p,p[1].decode())
    return parts

def migrate(name,source,dest):
    sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
    import detail
    parts=list(detail.load(name,source))
    before=sum(len(p[4]) for p in parts)
    correct(name,parts,source)
    delta=sum(len(p[4]) for p in parts)-before
    assert delta==0 or (name=='AMGGT16' and delta==26*3),(name,delta)
    path=dest/(name+'.sgmesh')
    temp=path.with_suffix('.sgmesh.tmp')
    with temp.open('wb') as f:
        f.write(b'SGM3'+struct.pack('<i',len(parts)))
        for ob,mat,org,v,i in parts:
            for s in (ob,mat):f.write(struct.pack('<H',len(s))+s)
            f.write(struct.pack('<fffii',*org,len(v),len(i)//3))
            f.write(v.tobytes());f.write(i.astype('<u4',copy=False).tobytes())
    temp.replace(path)

def blocks(src):
    """Yield complete encoded SGD1 records including inheritance markers."""
    stream=BytesIO(src)
    def read(fmt):
        return struct.unpack('<'+fmt,stream.read(struct.calcsize('<'+fmt)))
    assert stream.read(4)==b'SGD1'
    for _ in range(read('i')[0]):
        start=stream.tell()
        for _ in range(2):stream.seek(read('H')[0],1)
        stream.seek(12,1)
        n,m=read('ii')
        if n:
            stride=(32,28)[read('I')[0]]
            stream.seek(n*stride+m*(6 if n<=65535 else 12),1)
        yield src[start:stream.tell()]
    assert stream.tell()==len(src)

def retrofit(name,dest):
    # Preserve post-bake edits like the Yaris window seals byte for byte.
    # Only a part whose vertices, material or topology changed needs new LODs.
    import detail,coach_layers
    old=list(detail.load(name))
    migrate(name,detail.folder,dest)
    new=list(detail.load(name,dest))
    coach_layers.bake(name,new,dest)
    keep=[j<len(old) and a[:3]==old[j][:3] and np.array_equal(a[3],old[j][3])
          and np.array_equal(a[4],old[j][4]) for j,a in enumerate(new)]
    for level in detail.levels:
        file=name+level+'.sgmesh'
        raw=(dest/file).read_bytes()
        original=list(blocks((detail.folder/file).read_bytes()))
        (dest/file).write_bytes(raw[:8]+b''.join(original[j] if keep[j] else part
                                              for j,part in enumerate(blocks(raw))))

if __name__=='__main__':
    import argparse
    sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
    import detail
    args=argparse.ArgumentParser(description=__doc__)
    args.add_argument('--out',required=True,type=Path)
    args.add_argument('names',nargs='*')
    options=args.parse_args()
    if options.out.resolve()==detail.folder:raise ValueError('Use a staging directory')
    options.out.mkdir(exist_ok=True,parents=True)
    for name in options.names or MODELS:
        if name not in MODELS:raise ValueError(name)
        retrofit(name,options.out)
