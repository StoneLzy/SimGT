"""Check the installed third TV mounts, sampled off the exporter's grid.

Run .work/py -B Tests/BroadcastOptics.py [optional course codes].
All data are local to the project. No Unity process or save file is used.
"""
import sys
from pathlib import Path
import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'SourceArt/Blender'))
from longlens import Director, include_surroundings, folder, sites, intervals


def verify(code,rows):
    track=Director(code)
    include_surroundings(track)
    base=np.fromfile(folder/(code+'TV.bytes'),'<f4').reshape(3,track.n,4)
    takes=set(intervals(base[0]))
    assert len(rows)>0 and np.isfinite(rows).all(), code
    assert len(np.unique(rows[:,2]))==len(rows)
    strikes=0
    count=0
    for row in rows:
        n,a,b=map(int,row[1:4])
        assert n==track.n and (a,b) in takes, (code,'take changed',a,b)
        assert np.array_equal(base[0,a],row[4:8]), (code,'lens changed',a,b)
        origin=row[8:11]
        assert row[11]>0 and np.linalg.norm(base[0,a,:3]-origin)>26
        # Intermediate lateral offsets, low and high body details, and a
        # different longitudinal stride from the lens generator.
        stations=np.arange(a-.24,b+.39,.373)
        nodes=track.node(stations)
        # Keep four distinct profiles on either side of the centre.
        samples=[]
        for d in [-.991,-.857,-.55,-.19,.11,.427,.675,.907,.996,None]:
            off=nodes[:,13] if d is None else nodes[:,6]*d
            p=track.point(stations,off,0.)
            for level in (.239,.59,.87,1.34,1.597):
                samples.append(p+[0.,level,0.])
        vectors=np.asarray(np.vstack(samples)-origin,'f')
        distance=np.linalg.norm(vectors,axis=1)
        assert min(distance)>19.,(code,a,b,min(distance))
        hit=track.scene.run(np.broadcast_to(origin,vectors.shape).copy(),vectors/distance[:,None],
                            distance-.026,output=1)['primID']>=0
        if hit.any():
            print(code,'obstruction',a,b,int(hit.sum()),stations[np.flatnonzero(hit)[:5]%len(stations)],flush=True)
        strikes+=int(hit.sum())
        count+=len(hit)
    print(code,len(rows),'of',len(takes),'mounts, blocked',strikes,'/',count,flush=True)
    return len(rows),len(takes),strikes,count


if __name__=='__main__':
    source=folder/'TVLong.bytes'
    records=np.fromfile(source,'<f4').reshape(-1,12)
    results=[]
    for name in sys.argv[1:] or list(sites):
        key=ord(name[0])*256+ord(name[1])
        results.append(verify(name,records[records[:,0]==key]))
    total=np.sum(results,axis=0)
    print('Total',*total)
    if not sys.argv[1:] and total[0]!=len(records):raise SystemExit('Unrecognised circuit code')
    if total[2]:raise SystemExit('One or more mounts are obstructed')
