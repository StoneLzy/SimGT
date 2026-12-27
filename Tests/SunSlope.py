"""Check the sun caster against visible Blender hills at low and high sun.

The standard lane coverage test checks the track itself. A steep grassy
slope several hundred metres away can still shadow itself if its simplified
caster overhangs the original surface. Weight samples by surface area.
"""
from pathlib import Path
import csv
import argparse
import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

import SunCoverage as sun


def probes(code):
    for label,kind,p,f in sun.chunks(sun.sites[code][0]):
        if kind!='Field' or not label.endswith('Surrounding landscape'):continue
        triangles=p[f]
        center=triangles.mean(axis=1)
        q=triangles[np.linalg.norm(center[:,[0,2]],axis=1)<1900.]
        area=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0])
        weights=np.linalg.norm(area,axis=1).astype('d')
        rng=np.random.default_rng(8223)
        j=rng.choice(len(q),150000,p=weights/weights.sum())
        a,b,c=np.moveaxis(q[j],1,0)
        uv=rng.random((len(j),2),dtype=np.float32)
        uv=np.where(uv.sum(axis=1)[:,None]>1,1.-uv,uv)
        x=a+(b-a)*uv[:,:1]+(c-a)*uv[:,1:]
        n=(area[j]/weights[j,None]).astype('f')
        n=np.where(n[:,1:2]<0,-n,n)
        return x,n


def hits(triangles,samples):
    scene=rtcore_scene.EmbreeScene()
    model=TriangleMesh(scene,np.ascontiguousarray(triangles,'f'))
    return np.concatenate([scene.run(x,v,np.full(len(x),2500.,dtype='f'),query='DISTANCE') for x,v in samples])


def evaluate(code,field):
    x,n=field
    raw=np.fromfile(sun.dst/'Light.bytes','<f4',count=67)
    i=5+31*(code=='LS')
    samples=[]
    for elevation,azimuth in ((47.87,0.),(23.45,1.093),(6.66,0.)):
        a=np.deg2rad(elevation)
        theta=np.arctan2(raw[i+2],raw[i])+azimuth
        d=np.float32([np.cos(theta)*np.cos(a),np.sin(a),np.sin(theta)*np.cos(a)])
        cosine=np.einsum('ij,j->i',n,d)
        use=cosine>.135
        y=x[use]+d*(.349+.109/cosine[use,None])
        samples.append((y,np.broadcast_to(d,y.shape).copy()))
    full=hits(sun.reference(code),samples)
    current=hits(sun.reduced(code),samples)
    clear=full>=2499.
    false=clear&(current<12.)
    ratio=lambda v:round(100*np.mean(v),4)
    return [code,len(current),ratio(clear),ratio(false),ratio(false[:len(samples[0][0])]),
            ratio((full<2499.)&(current>=2499.)),ratio(clear==(current>=2499.))]


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('sites',nargs='*')
    p.add_argument('--out',type=Path)
    p.add_argument('--check',action='store_true')
    args=p.parse_args()
    rows=[]
    for code in args.sites or sun.sites:
        field=probes(code)
        if field is None:continue
        result=evaluate(code,field)
        print(*result,flush=True)
        rows.append(result)
    if args.out:
        with args.out.open('w',newline='') as f:
            csv.writer(f).writerows([['site','sun_samples','unblocked_pct','near_false_block_pct',
                                      'noon_false_block_pct','miss_pct','agreement_pct'],*rows])
    if args.check:
        assert rows
        assert max(x[3] for x in rows)<.35
        assert min(x[-1] for x in rows)>97.5
