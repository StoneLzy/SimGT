"""Gauge the OEM rolling centres across all variants with the Unity probe.

Run before regenerating any models to record the original curves, using
--legacy to exercise the previous detail.reduce() on the same source, then
compare the rebuilt package. Measurements are peak-to-peak millimetres.
A protruding tyre valve, fasteners or asymmetric lip can contribute to a
harmonic in the silhouette test. Verify borderline cases against the fitted
bead planes in Blender before deciding to move a physical component.
"""
from collections import defaultdict
from pathlib import Path
import numpy as np
import argparse
import csv
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"SourceArt"))
import detail
angles=np.arange(72)*(np.pi/36)
basis=np.c_[np.cos(angles),np.sin(angles)]
oval=np.c_[np.cos(angles*2),np.sin(angles*2)]
fields=("car level index tire_radial_mm tire_side_mm tire_oval_mm "
        "rim_radial_mm rim_side_mm rim_oval_mm rotor_radial_mm").split()


def gauge(p):
    # Same contact gauge as AxleChecks.cs, including both diagonal feelers.
    x=p[:,:1]
    h=p[:,1:]@basis.T
    top=h.max(0)
    side=((.59*h+x).max(0)-(.59*h-x).max(0))*.5
    return [np.linalg.norm(top@basis)/18,np.linalg.norm(side@basis)/18,np.linalg.norm(top@oval)/18]


def measure(model,level,folder=None,old=False):
    cloud=defaultdict(list)
    for ob,mat,pivot,v,f in detail.load(model+('' if old else level),folder):
        if not ob.startswith(b'OEM'):continue
        label=mat.split(b'@')[0]
        if model=='Ferrari' and label==b'Metal':label=b'Disc'
        if label not in (b'Rubber',b'Rim',b'Disc',b'Rotor') and not ob.endswith(b' Rotor'):continue
        k=0 if label==b'Rubber' else 1 if label==b'Rim' else 2
        i=int(ob[3:4])
        if old and level and len(v)>=85:
            v,f=detail.reduce(v,f,mat,level=='Tour',level=='Close',model)
        assert len(f)>0 and f.max()<len(v) and np.isfinite(v['p']).all(),(model,ob)
        cloud[i,k].append(v['p'].astype(float)*1000)
    for i in range(4):
        row=[model,level or 'Full',i]
        for k in range(3):
            if k==2 and not cloud[i,k]:row.append('');continue
            p=np.vstack(cloud[i,k])
            if k==2 and np.ptp(p[:,1])<172:row.append('');continue
            row.extend(round(float(v),5) for v in gauge(p)[:1 if k==2 else 3])
        yield row


def main():
    ap=argparse.ArgumentParser()
    ap.add_argument('models',nargs='*')
    ap.add_argument('--package',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--check',action='store_true')
    ap.add_argument('--legacy',action='store_true')
    args=ap.parse_args()
    names=args.models or sorted(p.stem[:-5] for p in detail.folder.glob('*Close.sgmesh'))
    data=[]
    for name in names:
        for tier in ('',*detail.levels):data.extend(measure(name,tier,args.package,args.legacy))
    if args.out:
        with args.out.open('w',newline='') as f:csv.writer(f).writerows([fields,*data])
    for tier in ('Full',*detail.levels):
        rows=[r for r in data if r[1]==tier]
        print(tier,'wheels',len(rows))
        for col in range(3,10):
            values=[r for r in rows if r[col]!='']
            if not values:continue
            item=max(values,key=lambda r:r[col])
            p=np.array([r[col] for r in values])
            print(f'  {fields[col]:16} mean={p.mean():.3f} p95={np.percentile(p,95):.3f} peak={p.max():.3f} {item[0]}-{item[2]}')
        if args.check:
            assert len(rows)==len(names)*4
            budget={'Full':(1.,1.3,2.1),'Close':(1.35,1.35,2.2),
                    'Tour':(1.6,1.8,2.5),'Field':(2.9,3.2,3.2)}[tier]
            for row in rows:
                assert max(row[3:6])<budget[0],row
                assert max(row[6:9])<budget[1],row
                if row[9]!='':assert row[9]<budget[2],row


if __name__=='__main__':main()
