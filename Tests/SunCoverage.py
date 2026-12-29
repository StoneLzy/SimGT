"""Compare static sun occlusion against Blender geometry along racing lanes.

The transparent part of distant tree cards is represented by the same
crown envelope in both queries. This isolates silhouette simplification.
"""
import argparse
import csv
from pathlib import Path
import struct
import sys
import zlib

import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"SourceArt/Blender"))
from solar import IGNORE, chunks, dst, sites, sunlight_sources
from circuitlight import physical_course
from broadcast import folder


def reduced(code):
    raw=(dst/(physical_course(code)+'Solar.bytes')).read_bytes()
    tag,v,n,*box=struct.unpack_from("<4sii6f",raw)
    assert tag==b'SGS1' and 500<v<900000 and 2000<n<2030000 and n%3==0
    b=zlib.decompress(raw[36:],-15)
    assert len(b)==v*6+n*4
    q=np.frombuffer(b,'<u2',count=v*3).reshape(-1,3)
    points=np.float32(box[:3])+q*np.float32(box[3:])
    f=np.frombuffer(b,'<u4',offset=v*6).reshape(-1,3)
    assert f.max()<v
    return points[f]


def reference(code):
    triangles=[]
    for name,kind,p,f in sunlight_sources(code):
        if kind in IGNORE:continue
        if kind=='Grove' and len(p)%4==0 and len(f)*2==len(p):
            q=p.reshape(-1,4,3)
            centre=q.mean(axis=1,keepdims=True)
            crown=np.ptp(q[:,:,1],axis=1)
            q[:]=centre+(q-centre)*np.float32([.536,.674,.536])
            q[:,:,1]+=crown[:,None]*.117
        triangles.append(p[f])
    return np.concatenate(triangles)


def lanes(code,offset=1.18):
    raw=folder/(code+'.bytes')
    n=int(np.fromfile(raw,'<i4',count=2)[1])
    samples=np.fromfile(raw,'<f4',count=n*15,offset=32).reshape(-1,15)[::5]
    pos=[]
    for d in (-3.75,0.,3.75):
        pos.append(np.column_stack((samples[:,0]+d*samples[:,4],
            samples[:,2]-d*samples[:,7]+offset,samples[:,1]-d*samples[:,3])))
    return np.concatenate(pos).astype('f')


def energy(tris,positions,directions):
    scene=rtcore_scene.EmbreeScene()
    mesh=TriangleMesh(scene,np.ascontiguousarray(tris,'f'))
    limit=np.full(len(positions),2912.,dtype='f')
    values=[]
    for direction in directions:
        hit=scene.run(positions,np.tile(np.float32(direction),(len(positions),1)),limit.copy(),query="DISTANCE")
        values.append(hit<2911.)
    return np.array(values)


def compare(code):
    h=np.linspace(5.55,18.45,17)
    a=np.deg2rad(2.07+49.7*np.maximum(0,np.cos((h-12)*np.pi/13.35)))
    light=np.fromfile(dst/'Light.bytes','<f4',count=67)
    i=5+31*(code=='LS')
    theta=np.arctan2(light[i+2],light[i])+(12-h)*np.pi/12.
    directions=np.stack((np.cos(theta)*np.cos(a),np.sin(a),np.sin(theta)*np.cos(a)),axis=1)
    pos=lanes(code)
    ground=reference(code)
    proxy=reduced(code)
    a=energy(ground,pos,directions)
    b=energy(proxy,pos,directions)
    ratio=lambda mask: round(float(mask.mean()*100),3)
    return [code,len(ground),len(proxy),a.size,ratio(a),ratio(b),ratio(a & ~b),ratio(~a & b),ratio(a==b)]


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('tracks',nargs='*')
    cli.add_argument('--out',type=Path)
    cli.add_argument('--check',action='store_true')
    args=cli.parse_args()
    rows=[]
    for name in args.tracks or list(sites):
        result=compare(name)
        rows.append(result)
        print(*result,flush=True)
    if args.out:
        with args.out.open("w",newline="") as f:
            csv.writer(f).writerows([["venue","source_faces","cache_faces","rays","blocked_pct",
                                      "approx_pct","miss_pct","extra_pct","agree_pct"],*rows])
    if args.check:assert min(r[-1] for r in rows)>98.0

