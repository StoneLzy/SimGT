"""Summarise matched Full / Base / Base2 / Full2 moving replay passes.
No dropped frames are removed from the percentiles. The GPU clock can be
asynchronous: only report valid device timings where every pass has them.
"""
from pathlib import Path
import argparse
import csv
import numpy as np

def measure(directory,check):
    rows=[]
    for src in sorted(directory.glob('??-Full.csv')):
        code=src.name[:2]
        passes=[]
        for label in ('Full','Base','Base2','Full2'):
            file=directory/(code+'-'+label+'.csv')
            data=np.genfromtxt(file,delimiter=',',names=True)
            if check:
                assert len(data)==88 and np.all(data['frame_ms']>0),(file,len(data))
                assert np.isfinite(data['frame_ms']).all()
                assert np.ptp(data['station_m'])>10.,(file,'car not moving')
                if passes:
                    assert np.max(np.abs(data['station_m']-passes[0]['station_m']))<.06,(file,'different station')
            passes.append(data)
        def merged(a,b):return np.concatenate([passes[a],passes[b]])
        def gpu(d):
            raw=d['gpu_ms'];good=raw[np.isfinite(raw)&(raw>0)]
            return round(float(np.median(good)),3) if len(good)>.9*len(d) else ''
        def stats(data):
            ms=data['frame_ms']
            return [round(float(k),3) for k in (*np.percentile(ms,(50,95,99)),1000/np.mean(ms))]
        on=merged(0,3);off=merged(1,2)
        drift=np.median(passes[3]['frame_ms'])-np.median(passes[0]['frame_ms'])
        row=[code,len(on),on['station_m'][0],on['station_m'][-1],*stats(off),*stats(on),gpu(off),gpu(on),round(float(drift),3)]
        rows.append(row);print(*row)
    if check:assert rows and 'CHECK DRAINED 0' in (directory/'player.log').read_text()
    return rows

if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('directories',type=Path,nargs='+')
    cli.add_argument('--out',type=Path)
    cli.add_argument('--check',action='store_true')
    arg=cli.parse_args()
    data=sum([measure(d,arg.check) for d in arg.directories],[])
    if arg.out:
        with arg.out.open('w',newline='') as f:
            csv.writer(f).writerows([['site','samples_per_mode','start_m','end_m','base_p50','base_p95','base_p99','base_fps',
               'full_p50','full_p95','full_p99','full_fps','base_gpu','full_gpu','first_to_last_ms'],*data])

