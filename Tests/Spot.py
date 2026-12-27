"""Report isolated long frames in context. No filtering of benchmark results."""
from argparse import ArgumentParser
from pathlib import Path
from FrameReport import read,percentile,take

def window(rows,k,n):
    return rows[max(0,k-n):k+n+1]

def report(folder,interval,start=None,end=None,limit=25):
    source=folder/(interval+'.csv')
    rows=read(source)
    load=read(folder/'load.csv')
    if start!=None and end!=None:
        rows=[r for r in rows if start<=float(r['station_m'])<=end]
    if not rows:
        print(folder.stem,interval,'empty');return
    idx=[i for i,x in enumerate(take(rows,'frame_ms')) if x>limit]
    print(folder.stem,interval,len(rows),'frames','median',percentile(rows,'frame_ms',.5),
          'p95',percentile(rows,'frame_ms',.95),'max',percentile(rows,'frame_ms',1),'late',len(idx))
    for i in idx[:18]:
        q=rows[i]
        r=window(rows,i,5)
        sample=min(load,key=lambda x:abs(float(q['unix_ms'])-float(x['unix'])*1000))
        print(' ',q['time_s'],'s',q['station_m'],'m',q['frame_ms'],'ms',
              'Unity CPU/GPU peak ±5 frames',max(take(r,'main_ms')),max(take(r,'gpu_ms')),
              'nearest CPU/GPU %',sample['cpu_pct'],sample['device_pct'],'thermal state',sample['thermals'])
        if sample.get('player_cpu_pct'):
            print('    game CPU / inferred non-game CPU %', sample['player_cpu_pct'], sample['external_cpu_estimate'])
        if 'pacing_ms' in q:
            gc=int(q['gc_count'])-int(rows[max(i-1,0)]['gc_count'])
            phases=[q[name] for name in ['pacing_ms','engine_start_ms','input_sim_ms','view_ms']]
            total=sum(float(v) for v in phases)
            print('    wait / engine / simulation incl. input / view / rest ms',*phases,round(float(q['frame_ms'])-total,3),'GC',gc)
if __name__=='__main__':
    p=ArgumentParser()
    p.add_argument('interval')
    p.add_argument('folders',nargs='+',type=Path)
    p.add_argument('--station',nargs=2,type=float,default=[None,None])
    p.add_argument('--limit',type=float,default=25)
    opts=p.parse_args()
    for folder in opts.folders:report(folder,opts.interval,*opts.station,opts.limit)
