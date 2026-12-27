"""Independent dense line-of-sight audit for the installed TV tables.

Compares the original sector rule and exported cameras against identical
track geometry. No Unity editor required. Run with the SourceArt venv.
"""
import sys
import numpy as np
from pathlib import Path
from collections import defaultdict
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'SourceArt/Blender'))
from broadcast import Director,sites,folder,norm
from startgrid import schedule
def audit(code):
    d=Director(code)
    table=np.fromfile(folder/(code+'TV.bytes'),'<f4').reshape(3,d.n,4)
    ramps=np.fromfile(folder/(code+'Grid.bytes'),'<f4').reshape(384,4)
    origin,cuts,stations,sides=schedule[code]
    results=[]
    for case in ('sector72','road','cover','pit','start'):
        count=0;bad=0;missed=0;short=1e4;occ=defaultdict(int)
        shots=set()
        stations=np.arange(0,d.n,.4) if case!='pit' else np.arange(d.entry,d.exit,.4)
        if case=='start':
            stations=origin+np.arange(cuts[0]*5,cuts[-1]*5)/5
        for k in range(0,len(stations),420):
            s=stations[k:k+420];w=d.node(s)
            if case=='sector72':
                section=np.floor(s/72.)
                j=section*72+56.7
                a=d.node(j);width=np.where(a[:,5]>=0,-a[:,9]+.873,a[:,10]-.873)
                eye=d.point(j,width,2.2+1.9*abs(np.sin(section*5.78)))
            elif case=='start':
                i=np.floor(s-origin).astype(int)+80
                assert (ramps[i,3]>2.).all()
                eye=ramps[i,:3]
                assert np.isfinite(eye).all()
            else:
                eye=table[2 if case=='cover' else int(case=='pit'),s.astype(int)%d.n,:3].copy()
                if case=='pit':eye=table[1,np.floor(s).astype(int)%d.n,:3].copy()
                if not np.isfinite(eye).all() or np.any(norm(eye)<1.):raise ValueError(code,case)
            shots.update(map(tuple,eye))
            target=[]
            if case=='pit':deltas=[d.lane(s)+offset for offset in (-1.21,-.62,0,.62,1.21)]
            else:deltas=[w[:,13]]+[w[:,6]*fraction for fraction in np.linspace(-1.,1.,9)]
            for delta in deltas:
                for h in (.24,.46,.72,1.07,1.32):target.append(d.point(s,delta,h))
            # One-to-one origins instead of reusing the camera solver.
            pos=np.tile(eye,(len(target),1)).astype('f')
            v=np.vstack(target).astype('f')-pos
            dist=norm(v);short=min(short,dist.min())
            hit=d.scene.run(pos,v/dist[:,None],dist-.02,output=1)
            blocked=(hit['primID']>=0).reshape(-1,len(s))
            count+=blocked.size;bad+=blocked.sum()
            missed+=np.sum(blocked[2])
            for j in np.nonzero(blocked.any(0))[0]:
                occ[int(s[j])]+=int(blocked[:,j].sum())
        print(code,case,'shots',len(shots),'min dist %.2f m'%short,'blocked %d / %d'%(bad,count),
              'ideal .72m',missed,'impacted stations',len(occ),sorted(occ,key=occ.get,reverse=True)[:12],flush=True)
        results.append([len(shots),int(bad),count])
    return np.array(results)
if __name__=='__main__':
    data=np.sum([audit(code) for code in sys.argv[1:] or sites],axis=0)
    print('totals',data)
    if data[1:,1].sum()!=0:raise SystemExit(1)
