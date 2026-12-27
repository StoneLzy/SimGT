"""Summarise captured gameplay intervals without dropping slow frames.
Usage: python3 Tests/FrameReport.py .work/Limit24 [.work/Other ...] [--csv]
"""
import sys, csv
from pathlib import Path
from statistics import mean
def read(f):
    with f.open() as file:
        return list(csv.DictReader(file))
def take(data,key):
    return [float(q[key]) for q in data if q.get(key)]
def avg(data,key):
    q=take(data,key)
    return round(mean(q),2) if q else '-'
def percentile(data,key,p):
    q=sorted(take(data,key))
    return round(q[min(int(len(q)*p),len(q)-1)],2) if q else '-'
def analyse(folder):
    load=read(folder/'load.csv') if (folder/'load.csv').exists() else []
    for f in sorted(folder.glob('*.csv')):
        if f.stem=='load':continue
        d=read(f)
        t=take(d,'unix_ms')
        if not t: continue
        period=[v for v in load if t[0]-250<=float(v['unix'])*1000<=t[-1]+250]
        samples=take(d,'frame_ms')
        count=len(samples)
        # Unity timings can be delayed or repeated. Count unique valid
        # completions. Wall-clock rate and its percentiles always use all rows.
        uniq={x['timing_id']:x for x in d if x.get('timing_id','0')!='0'}
        done=list(uniq.values())
        yield dict(run=folder.name,section=f.stem,frames=count,fps=round(1000/mean(samples),2),
            p95=percentile(d,'frame_ms',.95),p99=percentile(d,'frame_ms',.99),peak=round(max(samples),1),
            over_18ms=sum(x>18.333333 for x in samples),over_25ms=sum(x>25 for x in samples),
            gpu=avg(done,'gpu_ms'),gpu95=percentile(done,'gpu_ms',.95),main=avg(done,'main_ms'),
            render=avg(done,'render_ms'),present=avg(done,'present_wait_ms'),unique=len(done),
            cpu_pct=avg(period,'cpu_pct'),device_pct=avg(period,'device_pct'),
            max_heat=int(max(take(period,'thermals'),default=-1)),low_power=avg(period,'low_power'),
            focus=avg(d,'focus'),active=avg(d,'active'),visible=avg(d,'visible'),asleep=avg(period,'asleep'),
            player_cpu_pct=avg(period,'player_cpu_pct'),external_cpu_estimate=avg(period,'external_cpu_estimate'),
            max_external=round(max(take(period,'external_cpu_estimate')),2) if take(period,'external_cpu_estimate') else '-')
if __name__=='__main__':
    rows=[r for arg in sys.argv[1:] if not arg.startswith('--') for r in analyse(Path(arg))]
    if not rows:sys.exit('No interval data')
    if '--csv' in sys.argv:
        out=csv.DictWriter(sys.stdout,fieldnames=rows[0])
        out.writeheader()
        out.writerows(rows)
    else:
        keys=list(rows[0])
        widths={k:max([len(k)]+[len(str(x[k])) for x in rows]) for k in keys}
        print(' '.join(k.rjust(widths[k]) for k in keys))
        for row in rows:print(' '.join(str(row[k]).rjust(widths[k]) for k in keys))
