"""Check real replay eyes on the Yas pit exit, independent of the free lens."""
from pathlib import Path
import argparse
import csv

from LandSurvey import levels


def smooth(x):
    u=min(1.,max(.0,x))
    return u*u*(3.-2.*u)


def measure(folder,strict):
    with (folder/'landexit.csv').open() as stream:
        reader=csv.DictReader(stream)
        shots=list(reader)
        fields=reader.fieldnames
    if strict:
        log=(folder/'player.log').read_text()
        assert 'CHECK DRAINED 0' in log and 'CHECK FAIL' not in log,folder
        wanted={('Clear',392),('Clear',460),('Rain',329),('Rain',392),('Rain',460),
                ('Rain',508),('Night',392),('Night',460),('Night',479)}
        assert len(shots)==len(wanted)
    out=[]
    for record in shots:
        key=record['label']
        code,mode,target,view=key.split('-')
        values={name:float(x) for name,x in record.items() if name not in ('label','inside')}
        s=values['station']
        eye=values['eye_y']-values['body_y']
        cover=smooth((s-352)/12)*smooth((490-s)/12)
        film=values['global_water']*(1.-.942*cover)
        image=levels(folder/(key+'.png'))
        if strict:
            wanted.remove((mode,int(target)))
            assert code=='YM' and (view=='Cockpit')==(target=='460'),key
            assert abs(s-float(target))<1.65 and record['inside']=='True',key
            assert .17<eye<3.73 and abs(cover-values['roof'])<.003,key
            assert abs(film-values['local_film'])<.003,key
            wet=mode!='Clear'
            assert wet==(values['precipitation']>.05) and wet==(values['global_water']>.17),key
            if cover>.999:
                assert values['falling']<.025,key
                assert values['wheel_water']<.071 and values['wheel_film']<.065,key
            if cover<.01 and wet:
                assert values['falling']>.025 and values['wheel_film']>.15,key
            assert image[0]>=960 and image[1]>=540 and image[4]-image[2]>4,key
            assert image[5]<96 and image[6]<96,key
        out.append([*record.values(),round(eye,4),*image])
    if strict:
        assert not wanted and len({tuple(row[-10:]) for row in out})==len(out)
    print(folder,len(out),'service exit views')
    return [[*fields,'eye_height_m','width','height','code_p05','code_p50','code_p95',
             'black_pct','white_pct','flanks_p15','flanks_p50','flanks_p85'],*out]


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('directory',type=Path)
    cli.add_argument('--check',action='store_true')
    cli.add_argument('--out',type=Path)
    args=cli.parse_args()
    rows=measure(args.directory,args.check)
    if args.out:
        with args.out.open('w',newline='') as stream:csv.writer(stream).writerows(rows)
