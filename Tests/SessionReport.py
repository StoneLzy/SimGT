"""Keep only synchronised test intervals from the current performance run.
Usage: python3 Tests/SessionReport.py v1.8 1080=report.csv 1440=other.csv
Use resolution lines from the companion player logs and FrameReport.py --csv.
"""
from pathlib import Path
import csv,sys
if __name__=='__main__':
    output=Path(__file__).resolve().parents[1]/'Docs'/'Tests'/'FrameTimes.csv'
    rows={}
    for a in sys.argv[2:]:
        resolution,path=a.split('=',1)
        new=0
        with open(path) as f:
            for item in csv.DictReader(f):
                if item['cpu_pct']=='-' or item['device_pct']=='-':continue
                name=item['section']
                r=dict(version=sys.argv[1],resolution=resolution,interval=name)
                for key in ('frames','fps','p95','p99','peak','over_18ms','over_25ms','cpu_pct','device_pct','external_cpu_estimate','max_heat','low_power','focus','visible'):
                    r[key]=item[key]
                rows[resolution,name]=r
                new+=1
        assert new, f'No synchronized intervals from {a}'
    with output.open('w') as f:
        out=csv.DictWriter(f,fieldnames=next(iter(rows.values())).keys())
        out.writeheader()
        out.writerows(r for k,r in sorted(rows.items()))
    for size in sorted({k[0] for k in rows}):
        group=[r for (res,_),r in rows.items() if res==size]
        print(size,len(group),'runs',sum(int(r['frames']) for r in group),'frames',min(float(r['fps']) for r in group),'lowest avg',max(float(r['p95']) for r in group),'max p95',sum(int(r['over_25ms']) for r in group),'over 25 ms')
