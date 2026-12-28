"""Finish both Yaris window sets after the production and coach-layer exports.

Run .work/py SourceArt/Blender/yaris_glass.py --out .work/windows on an
unmodified export. Review before copying the corresponding blend and mesh
files. The GR vehicle is a local adaptation, CC BY-NC-SA 4.0, and is skipped
by --public. All attribution is retained on the Blender master and in
SourceArt/Vehicles/Credits.json. No external image or replacement car needed.
"""
import argparse
import io
from pathlib import Path
import struct
import sys
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
import bpy
from mathutils.bvhtree import BVHTree
from mathutils import Vector

ROOT=Path.cwd()
sys.path.insert(0,str(ROOT/'SourceArt'))
import detail
from coach_layers import write_part,decimate,packed

def unit(x):
    return x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),1.e-15)

def boundary(f):
    pairs=np.stack((f,f[:,[1,2,0]]),axis=2).reshape(-1,2)
    _,take,n=np.unique(np.sort(pairs,axis=1),axis=0,return_index=True,return_counts=True)
    assert n.max()<=2
    return pairs[take[n==1]]

def contour(f):
    edges=boundary(f)
    links=dict(edges.tolist())
    assert len(links)==len(edges)>12
    at=edges[0,0]
    ids=[]
    while at in links:
        ids.append(at)
        at=links.pop(at)
    assert not links and ids[0]==at
    return np.array(ids)

def envelope(v,f):
    # Source geometry contains two transparent sheets joined by a steep
    # return. Both game cameras already draw each pane two-sided. Use just
    # the outward-facing sheet, keeping the exact wetkit contact surface.
    _,indices,weld=np.unique(v['p'].astype(float).round(6),axis=0,
                             return_inverse=True,return_index=True)
    t=weld.ravel()[f]
    assert len(boundary(t))==0,'Apply once after the original body export.'
    a,b,c=t.T
    graph=coo_matrix((np.ones(len(t)*2),(np.r_[a,b],np.r_[b,c])),shape=(len(indices),)*2)
    count,group=connected_components(graph,directed=False)
    assert count in (6,8)
    for k in range(count):
        triangles=f[group[a]==k]
        xyz=v['p'][triangles].astype(float)
        centre=.5*(xyz.max((0,1))+xyz.min((0,1)))
        side=abs(centre[0])>.4
        front=not side and centre[2]>0
        axis=unit(np.array([np.sign(centre[0]),.43,0] if side else [0,.86,.51] if front else [0,.885,-.465]))
        normals=unit(np.cross(xyz[:,1]-xyz[:,0],xyz[:,2]-xyz[:,0]))
        # The GR hatch and screen have rolled perimeter faces. Stop the
        # optical surface at the tangency with the moulding, not halfway
        # around the painted edge.
        exterior=triangles[normals@axis>(.85 if side else .75 if front else .60)]
        _,take,tri=np.unique(weld.ravel()[exterior],return_index=True,return_inverse=True)
        pane=v[exterior.ravel()[take]].copy()
        tri=tri.reshape(-1,3)
        ids=contour(tri)
        fit_normals(pane,tri,axis,side)
        yield pane,tri,ids,side,front

def fit_normals(v,f,axis,side):
    # On the donor's razor-thin returns a vertex can have a near-tangential
    # averaged normal. Estimate the crown only on the broad outer shell.
    p=v['p'].astype(float)
    u=unit(np.cross([0.,1.,0.],axis));w=np.cross(axis,u)
    q=p-p.mean(0)
    x=q@u;y=q@w;h=q@axis
    terms=[(a,b) for i in range(5) for a in range(i+1) for b in [i-a]]
    A=np.stack([x**a*y**b for a,b in terms],axis=1)
    weight=np.ones_like(x)
    for _ in range(3):
        coef=np.linalg.lstsq(A*weight[:,None],h*weight,rcond=None)[0]
        weight=np.minimum(1.,.00065/np.maximum(1e-8,np.abs(h-A@coef)))
    dx=sum(z*a*x**(a-1)*y**b for (a,b),z in zip(terms,coef) if a)
    dy=sum(z*b*x**a*y**(b-1) for (a,b),z in zip(terms,coef) if b)
    form=unit(axis-dx[:,None]*u-dy[:,None]*w)
    a,b,c=p[f].transpose(1,0,2)
    work=np.zeros_like(p)
    np.add.at(work,f,np.cross(b-a,c-a)[:,None,:])
    work=unit(work)
    v['n']=unit(.06*work+.94*form)
    assert (v['n']@axis).min()>.55
    # XP150 was a solid black material without authored UVs. Retain all
    # authored UVs on the GR. The analytic rain map uses car position.
    if not np.any(v['uv']):
        uv=np.c_[x,y]
        v['uv']=(uv-uv.min(0))/np.ptp(uv,axis=0)

def gasket(v,ids,frame,side,front):
    # A small black frit on the back of the glass, then a flexible return
    # to the nearest original pinch weld. No rectangular patch across a
    # curved pillar and no second transparent draw.
    loop=v[ids]
    p=loop['p'].astype(float);n=loop['n'].astype(float)
    step=np.roll(p,-1,0)-p
    d=unit(np.cross(unit(step),n))
    outside=unit(d+np.roll(d,1,0))
    length=np.linalg.norm(step,axis=1)
    limit=np.minimum(length,np.roll(length,1))*.38
    width=.0045 if side else .022 if front else .017
    inward=np.minimum(width,limit/np.maximum(.025,np.linalg.norm(d-np.roll(d,1,0),axis=1)))
    inner=p-outside*inward[:,None]-n*.00085
    seat=p-n*.00023
    anchor=np.array([frame.find_nearest(Vector(q))[0][:] for q in p])
    delta=anchor-p
    assert np.linalg.norm(delta,axis=1).max()<.024
    # Follow the original rubber or paint undercut. A sub-millimetre bite
    # carries each joint through, not just up to, the receiving surface.
    landing=anchor+unit(delta)*.00078
    a=np.vstack((inner,seat,landing))
    r=np.arange(len(p));s=np.roll(r,-1)
    face=np.vstack((np.c_[r,r+len(p),s],np.c_[s,r+len(p),s+len(p)]))
    face=np.vstack((face,face+len(p)))
    a0,b0,c0=a[face].transpose(1,0,2)
    face=face[np.linalg.norm(np.cross(b0-a0,c0-a0),axis=1)>1e-10]
    rubber=np.zeros(len(a),detail.vertex)
    rubber['p']=a
    rubber['n']=np.vstack((n,n,unit(.45*n+outside)))
    rubber['rgba']=np.repeat([(14,16,19,255),(24,26,29,255),(19,20,22,255)],len(p),axis=0)
    rubber['uv']=np.tile(loop['uv'],(3,1))
    return rubber,face

def join(parts):
    offset=0;v=[];ix=[]
    for data,faces in parts:
        v.append(data);ix.append(faces.reshape(-1)+offset);offset+=len(data)
    return np.concatenate(v),np.concatenate(ix).astype('<u4')

def light(v,ix,lock,error):
    if not error:return v,ix
    # The door frame is a separate draw with independent LOD timing.
    # Pin every rim position to the identical edge in every tier.
    dest=np.empty_like(ix)
    p=np.ascontiguousarray(v['p'])
    a=np.ascontiguousarray(v['n'])
    # Reject a collapse that turns a sliver under a rolled return. Pin
    # only the one-ring neighbourhood of such triangles and try again.
    lock=lock.copy()
    rim=lock.copy()
    for _ in range(7):
        n=decimate(dest,ix,p,a,np.full(3,.019,'f4'),lock,error,False)
        assert n
        f=dest[:n].reshape(-1,3)
        x,y,z=p[f].transpose(1,0,2)
        norm=unit(np.cross(y-x,z-x))
        bad=np.min(np.sum(norm[:,None,:]*a[f],axis=2),axis=1)<.68
        if not bad.any():break
        near=np.isin(ix,f[bad]).reshape(-1,3).any(1)
        lock[ix.reshape(-1,3)[near].ravel()]=1
    else:raise AssertionError('Glass fold on a reduced mesh')
    result=packed(v,dest[:n])
    expected=v['p'][rim>0]
    x,y=result
    seen=x['p'][boundary(y.reshape(-1,3))[:,0]]
    assert np.array_equal(np.unique(expected,axis=0),np.unique(seen,axis=0))
    return result

def adapt(key):
    glass=[];seals=[];lock=[]
    pp=[];ff=[]
    for name,material,origin,v,ix in detail.load(key):
        if name==b'Shell Glass':stock=v,ix.reshape(-1,3)
        if name in (b'Shell Paint',b'Shell Trim',b'Shell Metal',b'Shell DarkRoof'):
            idx=ix.reshape(-1,3)
            idx=idx[v['p'][idx,1].max(1)>.85]
            ff.append(idx+sum(map(len,pp)));pp.append(v['p'])
    frame=BVHTree.FromPolygons(np.vstack(pp).tolist(),np.vstack(ff).tolist(),all_triangles=True)
    for v,f,ids,side,front in envelope(*stock):
        glass.append((v,f));seals.append(gasket(v,ids,frame,side,front))
        mask=np.zeros(len(v),np.uint8);mask[ids]=1;lock.append(mask)
    pane=join(glass);gasket_mesh=join(seals)
    assert len(glass)==(8 if key=='Yaris' else 6)
    for suffix,error in zip(('',*detail.levels),(0,.00046,.0014,.0027)):
        name=key+suffix
        original=next((v,ix) for ob,_,_,v,ix in detail.load(name) if ob==b'Shell Trim')
        window=light(*pane,np.concatenate(lock),error)
        yield name,{b'Shell Glass':window,b'Shell Trim':join((original,gasket_mesh))}

def rewrite(name,dest,changes):
    # Preserve every unmodified record including compact UVs, index order,
    # inherited lamp LODs, the plates and the independently corrected wheels.
    src=(detail.folder/(name+'.sgmesh')).read_bytes()
    data=io.BytesIO(src)
    def read(fmt):return struct.unpack('<'+fmt,data.read(struct.calcsize('<'+fmt)))
    def label():return data.read(read('H')[0])
    compact=data.read(4)==b'SGD1'
    count=read('i')[0]
    target=io.BytesIO()
    target.write(src[:8]);seen=set()
    for _ in range(count):
        start=data.tell();tag=label();label();read('fff');end=data.tell()
        n,m=read('ii')
        if compact:
            if n:
                stride=detail.lod_vertex[read('I')[0]].itemsize
                data.seek(n*stride+m*(6 if n<=65535 else 12),1)
        else:data.seek(n*36+m*12,1)
        if tag not in changes:
            target.write(src[start:data.tell()]);continue
        seen.add(tag)
        target.write(src[start:end])
        v,ix=changes[tag]
        if compact:write_part(target,v,ix)
        else:
            target.write(struct.pack('<ii',len(v),len(ix)//3))
            target.write(v.tobytes());target.write(ix.tobytes())
    assert data.tell()==len(src) and seen==changes.keys()
    (dest/(name+'.sgmesh')).write_bytes(target.getvalue())

def master(key,dest,changes):
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/'SourceArt/Blender'/(key+'.blend')))
    bpy.context.preferences.filepaths.save_version=0
    for name,(v,ix) in changes.items():
        obj=bpy.data.objects[name.decode()]
        old=obj.data
        me=bpy.data.meshes.new('Bonded pane')
        p=v['p'][:,[0,2,1]].copy();n=v['n'][:,[0,2,1]].copy()
        faces=ix.reshape(-1,3)[:,[0,2,1]].copy()
        me.from_pydata(p.tolist(),[],faces.tolist(),shade_flat=False)
        me.update()
        assert len(me.vertices)==len(v)
        color=me.color_attributes.new(name='Tint',type='FLOAT_COLOR',domain='POINT')
        color.data.foreach_set('color_srgb',(v['rgba'].astype('f4')/255).ravel())
        uvlayer=me.uv_layers.new(name='Surface')
        uvlayer.data.foreach_set('uv',v['uv'][faces].ravel())
        normals=me.attributes.new(name='Shading',type='FLOAT_VECTOR',domain='POINT')
        normals.data.foreach_set('vector',n.ravel())
        me.normals_split_custom_set_from_vertices(n.tolist())
        for m in old.materials:me.materials.append(m)
        obj.data=me;bpy.data.meshes.remove(old);me.name=obj.name
    bpy.ops.wm.save_as_mainfile(filepath=str(dest/(key+'.blend')),copy=True,relative_remap=False,
                               compress=True,check_existing=False)

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out',type=Path,required=True)
    parser.add_argument('--public',action='store_true')
    args=parser.parse_args()
    dest=args.out.resolve()
    assert dest not in (detail.folder,ROOT/'SourceArt/Blender')
    dest.mkdir(exist_ok=True,parents=True)
    for car in ('Yaris',) if args.public else ('Yaris','GRYaris'):
        for name,parts in adapt(car):
            rewrite(name,dest,parts)
            print(name,len(parts[b'Shell Glass'][1])//3,'optical triangles')
            if name==car:master(car,dest,parts)
