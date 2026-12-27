"""Compare real Unity shadows and distant sunlight at the same receiver.

Run the grandlight standalone suite and pass its directory. Road samples use
the actual asphalt/mark normal. The structural check excludes light guides,
crowd cards, vegetation and fences from the reference. This is deliberate:
only large stationary occluders should be attributed to a grandstand.
"""
import argparse
import csv
from itertools import groupby
from pathlib import Path
import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from scipy.spatial import cKDTree
from SunCoverage import reduced,folder
from circuitlight import chunks,sites

names={1:"road",2:"stands",3:"buildings",4:"barrier"}
terrain={"Floor","Asphalt","Kerb","Paddock","Field","Turf","Gravel"}
skip=terrain|{"SafetySurface","Mark","Water","Ranges",
      "Strait","Grove","Branch","Safety","Crowd","CanopyAO","Mesh",
      "Light","LampGlass","Uniform","Flag","Lattice","Wood","MetroPanel"}
# Central strips inside the projected roofs, kept clear of their penumbrae.
lanes={"FJ":(-154,291,-3.75,-.42),"DY":(-181,271,.33,3.75),
       "MN":(94,260,-2.75,2.75),"SZ":(-15,288,.28,3.36)}
bands=[0,.56,.72,.79,.852,.91,.95,.987,1.04,1.42,4.5,12.]
headers=("venue quality surface scope band samples distance_m blocked_pct "
         "geometry_miss_pct realtime cache composite erroneous_lit_pct "
         "engine_fade base_y field_y incident_y").split()


def cast(geometry,p,d):
    scene=rtcore_scene.EmbreeScene()
    shape=TriangleMesh(scene,np.ascontiguousarray(geometry,dtype='f'))
    return scene.run(np.ascontiguousarray(p,'f'),np.ascontiguousarray(d,'f'),query="DISTANCE")


def locate(code,p):
    path=folder/(code+".bytes")
    n=np.fromfile(path,"<i4",count=2)[1]
    r=np.fromfile(path,"<f4",count=n*15,offset=32).reshape(-1,15)
    xy=p[:,[0,2]]
    _,where=cKDTree(r[:,:2]).query(xy)
    dx,dy=(xy-r[where,:2]).T
    offset=dx*r[where,4]-dy*r[where,3]
    return np.where(where>n/2,where-n,where),offset


def eye(q):
    # In the receiver pass the omitted turf is not in the new depth
    # buffer. Triangulate the actual camera centre from its recorded
    # distances, then discard any foundations hidden behind a grass bank.
    p=q[:,:3].astype('d')
    d=q[:,7].astype('d')
    rhs=np.sum(p*p,axis=1)-d*d
    origin=np.linalg.lstsq(np.c_[2*p,np.ones(len(p))],rhs,rcond=None)[0][:3]
    assert np.max(np.abs(np.linalg.norm(p-origin,axis=1)-d))<.005
    return np.broadcast_to(origin,p.shape)


def evaluate(path,code,entries):
    data=[];grades=[];directions=[];extent=[]
    for row in entries:
        q=np.fromfile(path/(row["frame"]+".bin"),"<f4").reshape(-1,16)
        assert len(q)==int(row["samples"]) and np.isfinite(q).all(),row
        assert np.allclose(np.linalg.norm(q[:,4:7],axis=1),1,atol=.001),row
        data.append(q)
        directions.append(np.tile(np.float32([row[k] for k in "xyz"]),(len(q),1)))
        grades.append(np.full(len(q),int(row["quality"])))
        extent.append(np.full(len(q),float(row["range"])))
    q=np.concatenate(data);grades=np.concatenate(grades)
    light=np.concatenate(directions);r=np.concatenate(extent)
    point=q[:,:3];n=q[:,4:7];d=q[:,7]
    pixels=q[:,3].astype(np.int32)
    rt,cache,combined,fade,sky,field,incident,shelter=q[:,8:].T
    visible=np.sum(n*light,axis=1)>.03
    terrain_geometry=np.concatenate([p[f] for _,kind,p,f in chunks(sites[code][0]) if kind in terrain])
    candidate=visible&(pixels>1)
    if candidate.any():
        origins=np.concatenate([eye(frame) for frame in data])[candidate]
        ray=(point[candidate]-origins)/d[candidate,None]
        visible[candidate]=cast(terrain_geometry,origins,ray)>d[candidate]-.15
    del terrain_geometry
    probes=point+n*.036+light*.09
    structural=np.concatenate([p[f] for _,kind,p,f in chunks(sites[code][0]) if kind not in skip])
    t=cast(structural,probes,light)
    del structural
    proxy=cast(reduced(code),probes,light)
    # Keep clear of the sub-metre contact bias on sharply pitched roofs.
    shadow=(t<2300)&(t>1.1)
    inside=np.zeros(len(q),bool)
    if code in lanes:
        station,offset=locate(code,point)
        a,b,c,e=lanes[code]
        inside=(station>=a)&(station<=b)&(offset>=c)&(offset<=e)
    idx=np.digitize(d/r,bands)
    def avg(values):
        if not len(values):return ""
        return round(float(np.mean(values)),5)
    def percent(values):return avg(values.astype('f')*100)
    for quality in sorted(np.unique(grades),reverse=True):
        for typ,name in names.items():
            for scope in ("overall","roof") if typ==1 and code in lanes else ("overall",):
                target=(grades==quality)&(pixels==typ)&visible
                if scope=="roof":target&=inside
                if not np.any(target):continue
                for j in [-1,*np.unique(idx[target])]:
                    selected=target if j<0 else target&(idx==j)
                    test=selected&shadow
                    if not np.any(test):continue
                    yield [code,quality,name,scope,"all" if j<0 else f"{bands[j-1]:.3f}-{bands[j]:.3f}",
                        int(test.sum()),avg(d[test]),percent(shadow[selected]),percent(proxy[test]>2300),
                        avg(rt[test]),avg(cache[test]),avg(combined[test]),percent(combined[test]>.35),
                        avg(fade[test]),avg(sky[test]),avg(field[test]),avg(incident[test])]


def main():
    ap=argparse.ArgumentParser()
    ap.add_argument("folder",type=Path)
    ap.add_argument("--out",type=Path)
    ap.add_argument("--only",nargs="+")
    ap.add_argument("--check",action="store_true")
    args=ap.parse_args()
    with (args.folder/"receivers.csv").open() as f:rows=list(csv.DictReader(f))
    data=[]
    for code,group in groupby(rows,key=lambda r:r["venue"]):
        if args.only and code not in args.only:continue
        for r in evaluate(args.folder,code,list(group)):
            if r[4]=="all" and (r[1]==3 or r[3]=="roof"):print(*r,flush=True)
            data.append(r)
    if args.out:
        with args.out.open("w",newline="") as f:csv.writer(f).writerows([headers,*data])
    if args.check:
        assert "CHECK DRAINED 0" in (args.folder/"player.log").read_text(errors="replace")
        expected={(r["venue"],int(r["quality"])) for r in rows if r["venue"] in lanes
                  and (not args.only or r["venue"] in args.only)}
        roof=[r for r in data if r[3]=="roof" and r[4]=="all"]
        assert {(r[0],r[1]) for r in roof}==expected
        for r in roof:
            assert r[5]>=10 and r[8]<1 and r[11]<.09 and r[12]<.25,r
        for r in data:
            # When the multi-bounce field has confidence, it should
            # remain attached to the venue at every viewing distance.
            assert abs(r[15]-r[16])<.003,r


if __name__=="__main__":main()
