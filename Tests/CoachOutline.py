"""Project the Blender packages exactly as fitted for a parked factory car.

Subpixel orthographic rays at front, rear, oblique, side and broadcast angles
measure independently of postprocessing. Compare distance, coverage, surface
changes and the interpolated original split normal. Wheel pivots in SGM3
already contain the metric unsteered hub locations. Clear lenses are included
as physical surfaces; see CoachMesh.py for the actual transmission test.
"""
import argparse
import csv
from pathlib import Path
import sys
import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"SourceArt"))
import detail

source=detail.folder
views=((178,4),(137,7),(-159,9),(-126,13),(5,6),(-29,6),(75,4),(-92,9),(122,24))
levels=("", "Close","Tour","Field")
headers="model stage triangles budget_pct rays union outline_pct surface_pct shifted_20mm_pct normal_15deg_pct normal_p90_deg depth_p90_mm max_bounds_mm".split()


def load(model,level,override=None):
    return list(detail.load(model+level,override))


def scene(model,original,level,override=None):
    parts=load(model,level,override) if level else original
    assert len(parts)==len(original)
    geometry=[]
    normals=[]
    labels=[]
    bounds=0.
    for index,((ob,mat,org,v,f),(o,m,h,v0,f0)) in enumerate(zip(parts,original)):
        assert (ob,mat,org)==(o,m,h)
        assert len(f)>0 and len(f)%3==0 and f.max()<len(v)
        assert np.isfinite(v["p"]).all() and np.isfinite(v["n"]).all() and np.isfinite(v["uv"]).all()
        # Only the installed factory wing and wheels. Dashboard faces, needles,
        # wipers and sub-85-vertex parts keep their source mesh in RoadCar.
        if ob in (b"Roundel",b"Blade",b"Spoiler",b"Splitter") or ob.startswith(b"Hardtop "):continue
        if mat in (b"Dials",b"Telemetry",b"SweepA",b"SweepB") or ob.endswith(b"Needle"):continue
        if len(v0)<85:v,f=v0,f0
        for op in (np.min,np.max):
            bounds=max(bounds,float(np.abs(op(v["p"],axis=0)-op(v0["p"],axis=0)).max()))
        triangles=f.reshape(-1,3)
        geometry.append(v["p"][triangles]+np.float32(org))
        normals.append(v["n"][triangles])
        labels.append(np.full(len(triangles),index,dtype=np.uint16))
    p=np.concatenate(geometry)
    s=rtcore_scene.EmbreeScene()
    mesh=TriangleMesh(s,np.ascontiguousarray(p,'f'))
    return s,mesh,np.concatenate(normals),np.concatenate(labels),bounds


def shoot(g,x,d):
    s,mesh,n,k,_=g
    q=s.run(x,d,output=1)
    use=q["primID"]>=0
    i=q["primID"][use]
    u=q["u"][use,None];v=q["v"][use,None]
    norm=n[i,0]*(1-u-v)+n[i,1]*u+n[i,2]*v
    full=np.zeros_like(x)
    full[use]=norm/np.maximum(1e-8,np.linalg.norm(norm,axis=1,keepdims=True))
    return use,q["tfar"],k[q["primID"]],full


def sample(grid,angle,height):
    h,a=np.deg2rad([angle,height])
    x=np.float32([np.cos(h),0.,-np.sin(h)])
    z=np.float32([np.sin(h)*np.cos(a),np.sin(a),np.cos(h)*np.cos(a)])
    y=np.cross(z,x)
    eye=np.float32([0,.79,0])+7*z
    w=1.3*abs(np.cos(h))+2.67*abs(np.sin(h))
    h=1.03+.46*abs(np.sin(a))*4.
    clip=grid[(np.abs(grid[:,0])<w)&(np.abs(grid[:,1])<h)]
    start=eye+clip[:,0:1]*x+clip[:,1:2]*y
    return start,np.tile(-z,(len(start),1))


def test(model,options):
    original=load(model,'',options.package)
    groups=[scene(model,original,t,options.package) for t in levels]
    p=options.ppm
    rows=np.zeros((3,6),np.int64)
    normal=[[] for _ in range(3)]
    depth=[[] for _ in range(3)]
    grid=(np.indices((int(6.2*p),int(3.8*p)),dtype='f').reshape(2,-1).T+np.float32([.17,.37]))/p-np.float32([3.1,1.9])
    for angle,height in views:
        x,d=sample(grid,angle,height)
        a,z,k,n=shoot(groups[0],x,d)
        for j,g in enumerate(groups[1:]):
            b,w,l,m=shoot(g,x,d)
            shared=a&b
            error=np.abs(z[shared]-w[shared])
            same=np.clip(np.abs(np.sum(n[shared]*m[shared],axis=1)),0,1)
            dn=np.rad2deg(np.arccos(same))
            rows[j]+=len(a),(a|b).sum(),(a^b).sum(),(shared&(l!=k)).sum(),(error>.020).sum(),(dn>15.).sum()
            normal[j].append(dn);depth[j].append(error)
    for j,g in enumerate(groups[1:]):
        rays,total,*diff=rows[j]
        pct=100.*len(g[3])/len(groups[0][3])
        errors=[round(100.*v/total,4) for v in diff]
        nd=round(float(np.quantile(np.concatenate(normal[j]),.9)),3)
        dd=round(1000.*float(np.quantile(np.concatenate(depth[j]),.9)),3)
        yield [model,levels[j+1],len(g[3]),round(pct,2),rays,total,*errors,nd,dd,round(1000*g[4],3)]


def main():
    ap=argparse.ArgumentParser()
    ap.add_argument("models",nargs="*")
    ap.add_argument("--out",type=Path)
    ap.add_argument("--package",type=Path)
    ap.add_argument("--ppm",type=int,default=96)
    ap.add_argument("--check",action="store_true")
    args=ap.parse_args()
    data=[]
    for car in args.models or [f.stem[:-5] for f in sorted(source.glob("*Field.sgmesh"))]:
        for row in test(car,args):
            data.append(row)
            print(*row,flush=True)
    if args.out:
        with args.out.open("w",newline="") as f:csv.writer(f).writerows([headers,*data])
    if args.check:
        assert data and len(data)%3==0
        for fine,mid,far in zip(*[iter(data)]*3):
            assert fine[0]==mid[0]==far[0] and fine[2]>=mid[2]>=far[2]
            for row,limits in zip((fine,mid,far),((.15,.4,1.5),(.35,1.45,3.4),(.65,3.0,8.0))):
                outline,displaced,p90=limits
                assert row[6]<outline and row[8]<displaced and row[11]<p90,row
                assert row[12]<.03,row
        # One budget for the entire registered grid. Never count an
        # omitted car as free headroom or accept stale unregistered assets.
        if not args.models:
            from Dimensions import references
            measured={r[0] for r in data}
            assert measured==set(references),sorted(measured^set(references))
            assert len(data)==3*len(references)
            for tier,budget in enumerate((123000,58500,33500)):
                assert np.mean([r[2] for r in data[tier::3]])<budget


if __name__=="__main__":main()
