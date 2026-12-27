"""Analyse unbroken 60 Hz runs into the Shiodome underpass and back out.
Run .work/py Tests/Exposure.py .work/QA265/eyes1280
"""
import csv, sys
from pathlib import Path
from collections import defaultdict
import numpy as np

def analyse(path):
    data=defaultdict(list)
    for row in csv.DictReader(open(path/'exposure.csv')):
        data[(row.pop('period'),row.pop('camera'))].append([float(x) for x in row.values()])
    assert set(data)=={(p,c) for p in ('Noon','Night') for c in ('Chase','Cockpit')}
    print('period camera    frames max dt   EV range     peak EV step  WB step   outside / inside EV')
    for (period,camera),samples in data.items():
        vals=np.array(samples)
        assert len(vals)>480 and np.isfinite(vals).all()
        t,s,roof,r,g,b,slow,red,blue,scene,probe,exposure=vals.T
        assert np.min([r,g,b,exposure])>0 and np.max([r,g,b,exposure])<8
        dt=np.diff(t)
        assert dt.min()>.014 and dt.max()<.019 and s[-1]-s[0]>990
        ev=np.log2(g*exposure)
        wb=np.log2(np.array([r,b])/g)
        step=np.abs(np.diff(ev)).max()
        drift=np.abs(np.diff(wb,axis=1)).max()
        assert step<.05 and drift<.012 and np.max(np.abs(wb))<.17
        inside=np.median(ev[roof>.96])
        outside=np.median(ev[roof<.04])
        assert np.isfinite([inside,outside]).all()
        if period=='Noon':assert inside-outside>.15
        print('%-6s %-8s %4d   %.4f   %+.3f %+.3f     %.4f      %.4f    %+.3f / %+.3f'%
              (period,camera,len(vals),dt.max(),ev.min(),ev.max(),step,drift,outside,inside))

for folder in sys.argv[1:]:analyse(Path(folder))
