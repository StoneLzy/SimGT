"""Check the SGR2 reflection hierarchy and compare to original Blender panels.

This checks the bounding volumes used by the software traversal and the
source triangles consumed by the Metal intersector. Include the wheels,
liners, fitted body and each option in the nearest-surface test.
"""
import argparse
from pathlib import Path
import csv
import struct
import sys
import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from CoachOutline import views,sample
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'SourceArt/Blender'))
from reflections import settings
from circuitlight import chunks
from mathutils.bvhtree import BVHTree

out=root/'Assets/Resources/Radiance/VehicleRays.bytes'
headers='model nodes faces vertex_mm centroid_p99_mm centroid_max_mm bounds_mm outline_pct depth_p90_mm depth_100mm_pct'.split()


def decode(path):
    with path.open('rb') as f:
        magic,n=struct.unpack('<4sI',f.read(8))
        assert magic==b'SGR2' and n==len(settings)
        start=np.fromfile(f,'<i4',count=n)
        count,nf=struct.unpack('<ii',f.read(8))
        box=np.fromfile(f,'<f4',count=count*8).reshape(-1,8)
        env=box.view('<i4')
        tri=np.fromfile(f,'<f4',count=nf*12).reshape(-1,12)
        assert not f.read(1)
        assert np.isfinite(tri).all()
        assert np.all(np.isin(tri[:,3],np.arange(1,13)))
        assert np.all(np.isin(tri[:,7],np.arange(12)))
        assert (tri[:,-1]==0).all()
        assert start[0]==0 and np.all(np.diff(start)>0)
    p=np.stack([tri[:,:3],tri[:,:3]+tri[:,4:7],tri[:,:3]+tri[:,8:11]],axis=1)
    end=np.append(start[1:],len(box))
    assert (env[start,3]==end).all()
    internal=np.flatnonzero(env[:,7]<0)
    left=internal+1
    right=env[left,3]
    assert (env[right,3]==env[internal,3]).all() and (env[internal,3]>right).all()
    for child in (left,right):
        assert (box[child,:3]>=box[internal,:3]).all()
        assert (box[child,4:7]<=box[internal,4:7]).all()
    leaves=np.flatnonzero(env[:,7]>=0)
    assert (env[leaves,3]==leaves+1).all()
    lengths=env[leaves,7]%8
    assert np.all((lengths>0)&(lengths<=6))
    assert lengths.sum()==len(tri)
    assert np.array_equal(env[leaves,7]//8,np.cumsum(lengths)-lengths)
    leaf=np.repeat(leaves,lengths)
    assert (p>=box[leaf,None,:3]).all() and (p<=box[leaf,None,4:7]).all()
    for name,i,j in zip(settings,start,end):
        sl=slice(*np.searchsorted(leaf,[i,j]))
        yield name,j-i,p[sl],tri[sl,3],tri[sl,7]


def source(name):
    # Compare to visible, unmodified Blender geometry. Omit optional parts
    # from the silhouette, but include them in the nearest-surface check.
    v=[];idx=[];ref=[];offset=0
    for obj in (name,'Wheelhouses','RoadKits'):
        for label,s,p,ix in chunks(obj):
            if obj=='Wheelhouses' and label!=name:continue
            if obj=='RoadKits' and not label.startswith(name+'-'):continue
            if label=='Roundel' or s in ('Dials','SweepA','SweepB','Telemetry'):continue
            static=obj!='RoadKits' and not(label in ('Spoiler','Blade','Splitter') or label.startswith('Hardtop '))
            if static:ref.append(p[ix])
            if label.startswith(('Steer','Cabin','Mirror','Dial')):continue
            v.append(p);idx.append(ix+offset)
            offset+=len(p)
    bvh=BVHTree.FromPolygons(np.concatenate(v).tolist(),np.concatenate(idx).tolist(),all_triangles=True)
    return bvh,np.concatenate(ref)


def evaluate(name,nodes,p,tag,condition):
    bvh,ref=source(name)
    points=p
    def nearest(pts):
        return np.asarray([bvh.find_nearest(v)[-1] for v in pts.tolist()])*1000
    err=nearest(np.unique(points.reshape(-1,3),axis=0))
    centre=nearest(points.mean(axis=1))
    del bvh
    body=p[condition<=1]
    over=max(0,np.max(body.max(axis=(0,1))-ref.max(axis=(0,1))),
             np.max(ref.min(axis=(0,1))-body.min(axis=(0,1))))
    def rays(geo):
        scene=rtcore_scene.EmbreeScene()
        shape=TriangleMesh(scene,np.ascontiguousarray(geo,'f'))
        def run(x,d):
            return scene.run(x,d,query="DISTANCE")
        return shape,run
    a,r1=rays(ref);b,r2=rays(body)
    depth=[];outline=0;hits=0
    scale=52
    grid=(np.indices((int(6.2*scale),int(3.8*scale)),dtype='f').reshape(2,-1).T+np.float32([.17,.37]))/scale-np.float32([3.1,1.9])
    for az,el in views:
        x,d=sample(grid,az,el)
        first=r1(x,d);second=r2(x,d)
        h=first<100;k=second<100
        outline+=np.sum(h!=k);hits+=np.sum(h|k)
        depth.append(np.abs(first[h&k]-second[h&k]))
    depth=np.concatenate(depth)*1000.
    return [name,nodes,len(p),*[round(float(v),4) for v in (
        err.max(),np.percentile(centre,99),centre.max(),over*1000,
        100*outline/hits,np.percentile(depth,90),100*np.mean(depth>100))]]


def main():
    ap=argparse.ArgumentParser()
    ap.add_argument('package',type=Path,nargs='?',default=out)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--compare',type=Path,help='Simple CSV from an earlier run on the baseline SGR2')
    ap.add_argument('--only',nargs='+')
    ap.add_argument('--check',action='store_true')
    args=ap.parse_args()
    result=[]
    for values in decode(args.package):
        if args.only and values[0] not in args.only:continue
        row=evaluate(*values)
        print(*row,flush=True)
        result.append(row)
    if args.check:
        assert len(result)==(len(args.only) if args.only else len(settings))
        for row in result:
            assert row[3]<.002 and row[6]<.002,row
            assert row[4]<30 and row[5]<46.1,row
            assert row[7]<1. and row[8]<30 and row[9]<6,row
    if args.out:
        headings=headers
        if args.compare:
            with args.compare.open() as f:
                rows=csv.reader(f)
                assert next(rows)==headers
                base={row[0]:row[1:] for row in rows}
            headings=['model',*('before_'+h for h in headers[1:]),*('after_'+h for h in headers[1:])]
            result=[[r[0],*base[r[0]],*r[1:]] for r in result]
        with args.out.open('w',newline='') as f:csv.writer(f).writerows([headings,*result])


if __name__=='__main__':main()
