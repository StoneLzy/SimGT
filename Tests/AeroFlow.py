"""Validate the upper motion envelope on all stock and modified vehicles.
The last 96 scanlines of each capture are the actual lower road sample.
Compare the moving wing to an otherwise identical short-shutter rendering.
"""
import argparse
from pathlib import Path
import numpy as np
from PIL import Image
from Rolling import records,write,fleet


def envelopes(rows):
    names=set(r['model'] for r in rows)
    assert names==set(fleet()) and len(rows)==len(names)*3
    assert {(r['model'],int(r['wing'])) for r in rows}=={(name,i) for name in names for i in range(3)}
    for r in rows:
        assert float(r['clearance_mm'])>17.9 and float(r['lower_or_width_change_mm'])<.001,r
        assert float(r['surface_m'])<=float(r['current_m']),r
    return sum(float(r['surface_m'])>float(r['previous_m']) for r in rows)


def panels(folder,rows):
    cases={(r['model'],r['frame']) for r in rows}
    assert len(rows)==54 and len(cases)==9
    for model,frame in sorted(cases):
        captures={r['pass']:r for r in rows if r['model']==model and r['frame']==frame}
        result={'model':model,'frame':frame,'kmh':captures['Before']['speed_kmh']}
        for key in ('reel_time','x','y','w','h','centre_x','centre_y'):
            values=[float(r[key]) for r in captures.values()]
            assert np.ptp(values)<.015,(model,frame,key,values)
        def image(tag):
            with Image.open(folder/f'{model}-{frame}-{tag}.png') as f:
                a=np.asarray(f,dtype=np.int16)
            assert a.shape[:2]==(int(captures[tag]['h'])+96,int(captures[tag]['w']))
            return a[:,:,:3]
        def delta(a,b):return np.abs(a-b).max(axis=2)
        sharp=image('Sharp')
        before=image('Before')
        after=image('After')
        drift=delta(before,image('Repeat'))
        effect=delta(before,after)
        temporal=delta(image('TemporalOld'),image('TemporalNew'))
        # Ignore changes smaller than the old/old control difference.
        # Use the same mask and same moment for both shutter comparisons.
        changed=(effect>=12)&(drift<=2)
        changed[-96:]=False
        def mean(x):return round(float(x.mean()),4) if len(x) else 0
        result.update(repeat_mae=mean(drift),repeat_max=int(drift.max()),changed=int(changed.sum()),
                      prior_mae=mean(delta(before,sharp)[changed]),new_mae=mean(delta(after,sharp)[changed]),
                      road_mae=mean(effect[-96:]),road_max=int(effect[-96:].max()),
                      temporal_changed=int((temporal[:-96]>=12).sum()),temporal_road_mae=mean(temporal[-96:]))
        yield result


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('folder',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--check',action='store_true')
    args=ap.parse_args()
    limits=records(args.folder,'aero.csv')
    print('Initial protrusions',envelopes(limits),'of',len(limits))
    results=list(panels(args.folder,records(args.folder,'motion.csv')))
    print(*results[0])
    for row in results:print(*row.values())
    if args.out:
        write(args.out/'AeroBodies.csv',limits)
        write(args.out/'AeroFlow.csv',results)
    if args.check:
        assert all(r['road_mae']<.25+r['repeat_mae'] for r in results)
        assert all(r['temporal_road_mae']<.5+r['repeat_mae'] for r in results)
        for model in ('Civic','Uno'):
            sample=[r for r in results if r['model']==model]
            assert sum(r['changed'] for r in sample)>100
            assert sum(r['prior_mae']*r['changed'] for r in sample)>sum(r['new_mae']*r['changed'] for r in sample)
