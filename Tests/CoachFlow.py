"""Summarise the two-axis 205 km/h sweep and 8-car 60 Hz replay."""
from argparse import ArgumentParser
from Rolling import records,write,fleet
from pathlib import Path


def validate(rows):
    models={r['model'] for r in rows}
    assert models==set(fleet()) and len(rows)==len(models)*2
    assert {(r['model'],r['axis']) for r in rows}=={(m,a) for m in models for a in ('side','rear')}
    for r in rows:
        assert r['pass']=='True' and float(r['bounds_mm'])<.05,r
        assert int(r['frames'])==101 and int(r['switches'])==24 and int(r['boundaries'])==12,r
        assert int(r['mirror_overrides'])>0,r
        assert int(r['full'])>=int(r['close'])>=int(r['tour'])>=int(r['field']),r


def replay(rows):
    assert len(rows)==3*8*192
    for camera in ('Chase','Cockpit','Trackside'):
        group=[r for r in rows if r['view']==camera]
        assert len(group)==8*192
        for i in range(8):
            samples=[r for r in group if int(r['slot'])==i]
            assert len(samples)==192
            assert {int(r['frame']) for r in samples}==set(range(192))
            assert len({r['model'] for r in samples})==len({r['subject'] for r in samples})==1
            for r in samples:
                code=sum(int(r[k])<<(2*j) for j,k in enumerate(('shell','trim','wheels','cabin')))
                assert r['restored']=='True' and int(r['applied'])==int(r['primary'])==code,r
            for a,b in zip(samples,samples[1:]):
                assert abs(float(b['time'])-float(a['time'])-1/60)<.00005,(a,b)
            switches=sum(a['applied']!=b['applied'] for a,b in zip(samples,samples[1:]))
            mirrors=sum(r['mirror']=='True' for r in samples)
            if camera!='Trackside':assert mirrors>180
            def values(key):return [float(r[key]) for r in samples]
            yield dict(view=camera,slot=i,model=samples[0]['model'],subject=samples[0]['subject'],
                       poses=len(samples),top_kmh=max(values('speed_kmh')),camera_min_m=min(values('metres')),
                       camera_max_m=max(values('metres')),min_px_m=min(values('px_per_m')),
                       max_px_m=max(values('px_per_m')),switches=switches,mirror_frames=mirrors,wrong_bindings=0)


if __name__=='__main__':
    ap=ArgumentParser(description=__doc__)
    ap.add_argument('folder',type=Path)
    ap.add_argument('--out',type=Path)
    args=ap.parse_args()
    sweep=records(args.folder,'sweep.csv')
    validate(sweep)
    summary=list(replay(records(args.folder,'replay.csv')))
    assert sum(r['switches'] for r in summary)>0
    for key in ('poses','switches','mirror_frames','wrong_bindings'):
        print(key,sum(r[key] for r in summary))
    print('peak_kmh',max(r['top_kmh'] for r in summary))
    write(args.out,summary)
