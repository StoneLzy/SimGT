"""Check all SGR2 options and replay grazing splitter rays in software.

The Unity fallback stores subtree skip offsets and material flags in the
fourth float lane. Test that encoding, the exact material gates, and the
384-node budget independently against the same surfaces in Embree.
"""
import argparse
from pathlib import Path
import numpy as np
import struct
from CoachRays import out,settings,decode,rtcore_scene,TriangleMesh
from Rolling import write


def read(path):
    with path.open('rb') as f:
        magic,n=struct.unpack('<4sI',f.read(8))
        assert magic==b'SGR2' and len(settings)==n
        start=np.fromfile(f,'<i4',count=n)
        count,nf=struct.unpack('<ii',f.read(8))
        box=np.fromfile(f,'<f4',count=count*8).reshape(-1,8)
        tri=np.fromfile(f,'<f4',count=nf*12).reshape(-1,12)
    return start,box,tri


def intersection(o,inv,lo,hi,limit):
    u=(lo-o)*inv;v=(hi-o)*inv
    a=np.maximum(0,np.minimum(u,v).max(axis=-1))
    b=np.minimum(limit,np.maximum(u,v).min(axis=-1))
    return b>=a


def sweep(roots,box,tri,o,d,enabled,limit=384,counters=None,near=.008):
    # Corresponds to VehicleRays.cginc. Count the pre-tested internal
    # root once. A single-leaf root still executes its triangle loop.
    inv=np.sign(d+1e-8)/np.maximum(abs(d),2e-7)
    ids=box.view('<i4')
    close=np.full(len(o),26.,'f')
    index=np.full(len(o),roots,'i4')
    end=ids[roots,3]
    exposed=intersection(o,inv,box[roots,:3],box[roots,4:7],close)
    index[~exposed]=end
    initial=int(ids[roots,7]<0)
    index[exposed]+=initial
    peak=initial
    tests=len(o)
    triangles=0
    for step in range(initial,limit):
        active=np.flatnonzero(index<end)
        if not len(active):break
        tests+=len(active)
        peak=step+1
        nodes=index[active]
        hit=intersection(o[active],inv[active],box[nodes,:3],box[nodes,4:7],close[active])
        index[active]=np.where(hit,nodes+1,ids[nodes,3])
        leaf=ids[nodes,7]
        yes=hit&(leaf>=0)
        if not yes.any():continue
        leaf=leaf[yes]
        span=np.arange(6)[None,:]
        row,col=np.nonzero(span<(leaf[:,None]&7))
        part=(leaf[row]>>3)+col
        keep=enabled[part]
        rays=active[yes][row[keep]]
        triangles+=len(rays)
        face=tri[part[keep]]
        a,b,c=face[:,:3],face[:,4:7],face[:,8:11]
        q=np.cross(d[rays],c)
        dot=lambda x,y:np.sum(x*y,axis=1)
        det=dot(b,q)
        ok=abs(det)>=.00000016
        det[~ok]=1
        s=o[rays]-a
        u=dot(s,q)/det
        p=np.cross(s,b)
        v=dot(d[rays],p)/det
        t=dot(c,p)/det
        take=ok&(u>=0)&(u<=1)&(v>=0)&(u+v<=1)&(t>near)
        np.minimum.at(close,rays[take],t[take])
    if counters is not None:
        counters.update(nodes=tests,triangles=triangles,unfinished=int((index<end).sum()))
    return close,peak


def results(path):
    roots,box,tri=read(path)
    flags=tri[:,7].astype(int)
    old_lo=np.float32([-1.22,-.1,-2.61])
    old_hi=np.float32([1.22,1.86,2.62])
    for j,(name,nodes,faces,tags,option) in enumerate(decode(path)):
        lo=box[roots[j],:3];hi=box[roots[j],4:7]
        count=prior=after=hits=lost=peak=0
        # Include every rear wing, both splitter choices, and both
        # positions of the retractable hardtop on the Spider.
        for kit in range(12 if name=='Ferrari' else 6):
            def keep(slot):
                return ((slot==0)|(slot==1+kit%3)|((slot==4)&(kit%6>=3))|((slot==5)&(kit>=6)))
            parts=faces[keep(option)]
            assert len(parts)>0
            def outside(a,b):return np.any((parts<a)|(parts>b),axis=(1,2))
            prior+=int(outside(old_lo,old_hi).sum())
            after+=int(outside(lo,hi).sum())
            count+=1
            if name!='SVJ':continue
            # The end plate occupies y=.0725..112 and z=2.62..2.6817.
            # Rays run across the car, entirely in front of the former box.
            zz,yy=np.mgrid[0:31,0:19]
            o=np.asarray([np.full(zz.size,-2.),.0725+(yy.ravel()+.33)*.002,
                          2.62+(zz.ravel()+.21)*.002],dtype='f').T.copy()
            d=np.zeros_like(o);d[:,0]=1.
            scene=rtcore_scene.EmbreeScene()
            shape=TriangleMesh(scene,np.ascontiguousarray(parts,'f'))
            reference=scene.run(o,d,query='DISTANCE')
            hit=reference<20
            seen,visits=sweep(roots[j],box,tri,o,d,keep(flags))
            assert np.array_equal(hit,seen<20),(name,kit)
            assert np.max(np.abs(seen[hit]-reference[hit]),initial=0)<.0001
            assert hit.any()==(kit%6>=3)
            inv=np.sign(d+1e-8)/np.maximum(abs(d),2e-7)
            lost+=int((hit&~intersection(o,inv,old_lo,old_hi,20.)).sum())
            hits+=int(hit.sum());peak=max(peak,visits)
        assert after==0
        if name=='SVJ':assert hits>0 and lost==hits
        yield dict(model=name,configurations=count,prior_outside_faces=prior,current_outside_faces=after,
                   splitter_hits=hits,prior_missed=lost,peak_nodes=peak)


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('package',type=Path,nargs='?',default=out)
    ap.add_argument('--out',type=Path)
    args=ap.parse_args()
    table=list(results(args.package))
    for key in list(table[0])[1:]:
        values=[r[key] for r in table]
        print(key,max(values) if key=='peak_nodes' else sum(values))
    write(args.out,table)
