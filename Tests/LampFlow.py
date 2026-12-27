"""Validate moving lamps with the standard high-quality temporal resolve
and motion blur (-simSuite frontflow and -simSuite tailflow).

Each 48-frame pan is repeated with the lamps turned on. Screen luminance
is SDR. Divide by squared pixels per metre to account for closing distance.
The resulting signal includes light on the car and the road. It is neither
linear radiometry nor a claim about the output of a production vehicle.
"""
import argparse
from pathlib import Path
import numpy as np
from LensFleet import measure
from Rolling import records,write


def series(path):
    rows=records(path,'lenses.csv')
    front=rows[0]['face']=='Head'
    label='Head' if front else 'Tail'
    models={'Ferrari','R35','City'} if front else {'R35','FD','Roadster','Savanna','SVJ'}
    lamps=['Head'] if front else ['Tail','Stop']
    runs={}
    for r in rows:
        assert r['sky']=='Day' and r['face']==label and r['role']=='Other'
        assert r['metres']=='78' and r['part_tier']=='3'
        case=runs.setdefault(r['model'],{}).setdefault(int(r['phase']),{})
        state=int(r['state'])
        assert state not in case and int(float(r['beam']))==int(state>0)
        assert int(float(r['brake']))==int(state==2)
        case[state]=r
    assert len(rows)==48*len(models)*(len(lamps)+1) and set(runs)==models
    for model,sequence in runs.items():
        assert set(sequence)==set(range(48))
        for n,lamp in enumerate(lamps):
            yield from pair(path,model,sequence,n,lamp)


def pair(path,model,sequence,n,lamp):
    for i in range(48):
        off,on=sequence[i][n],sequence[i][n+1]
        assert float(on['source_gain'])>0 and float(on['speed'])>3
        for field in ('time','ppm','range','speed','water','dx','dy','age'):
            assert abs(float(off[field])-float(on[field]))<.0001,(model,i,field,off[field],on[field])
        assert int(on['age'])>1 and float(on['dx'])**2+float(on['dy'])**2>0
        peak,energy,pixels=measure(path,on,off,lamp,split=True)
        span=float(on['ppm'])
        yield dict(model=model,lamp=lamp,phase=i,age=int(on['age']),time=on['time'],metres=on['range'],
                   kmh=round(3.6*float(on['speed']),2),ppm=span,
                   dx=on['dx'],dy=on['dy'],x0=on['x0'],x1=on['x1'],
                   left=round(peak[0],3),right=round(peak[1],3),
                   weaker_pixels=int(pixels.min()),
                   signal_per_m2=round(float(energy.sum())/span**2,5))


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('folder',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--check',action='store_true')
    args=ap.parse_args()
    table=list(series(args.folder))
    write(args.out,table)
    for name,lamp in dict.fromkeys((r['model'],r['lamp']) for r in table):
        data=[r for r in table if r['model']==name and r['lamp']==lamp]
        field=lambda key:np.array([float(r[key]) for r in data])
        peak=np.minimum(field('left'),field('right'))
        energy=field('signal_per_m2')
        deviation=energy[1:-1]-.5*(energy[:-2]+energy[2:])
        p=(field('x0')+field('x1'))*.5
        print(name,lamp,'both >=12',int((peak>=12).sum()),'of',len(peak),
              'min/median/max',peak.min(),np.median(peak),peak.max(),
              'signal CV',round(energy.std()/energy.mean(),4),
              'mid error',round(np.sqrt(np.mean(deviation**2))/energy.mean(),4),
              'pan range',round(np.ptp(p),2),'px',
              'km/h',field('kmh').min(),field('kmh').max())
        if args.check:
            assert np.ptp(p)>12 and np.max(abs(np.diff(field('time'))-1/60))<.0001
            assert np.min(peak)>=12 and np.min(field('weaker_pixels'))>=1,(name,lamp)
            assert np.all(np.diff(field('age'))==1)
