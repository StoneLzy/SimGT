"""Inspect paired player frames from -simSuite roadreturn.

Only the diffuse return of mobile emitters changes. Fixed lens, time, film
meter, direct lights, weather, geometry and a second full render allow
a null test at each station. Image units are SDR display codes.
"""
from pathlib import Path
import argparse, csv, re
from PIL import Image
import numpy as np


def capture(p):
    with Image.open(p) as im:
        return np.asarray(im.convert('RGB'), np.int16)


def measure(root, output, strict=False):
    report=(root/'player.log').read_text(errors='replace')
    energy={}
    for key, name, n, bad, total, peak in re.findall(
            r'RETURN (\S+)-(source|field) n=(\d+) invalid=(\d+) sum=([\d.]+) peak=([\d.]+)', report):
        assert not int(bad), (key, name, bad)
        energy.setdefault(key, {})[name]=(int(n),float(total),float(peak))
    rows=[]
    for shot in sorted(root.glob('*-Full.png')):
        key=shot.stem[:-5]
        full=capture(shot)
        repeat=capture(root/(key+'-Repeat.png'))
        off=capture(root/(key+'-Off.png'))
        light=(full-off)
        delta=np.max(np.abs(light),axis=-1)
        control=np.max(np.abs(full-repeat),axis=-1)
        h,w=delta.shape
        sky=delta[:int(h*.16)]
        deck=delta[round(h*.85):,round(w*.18):round(w*.82)]
        # Exclude the broad surroundings of the car from the asphalt check.
        tail=delta[round(h*.49):round(h*.76),round(w*.38):round(w*.62)]
        lower=np.mean(light[...,0]*.2126+light[...,1]*.7152+light[...,2]*.0722)
        def energy_at(name):
            return energy.get(key,{}).get(name,(0,0.,0.))
        source,field=energy_at('source'),energy_at('field')
        row={'sample':key,'samples':source[0],'sum_source':source[1],'max_source':source[2],
             'sum_field':field[1],'max_field':field[2],
             'repeat_abs':round(float(control.mean()),6),'max_abs':int(delta.max()),
             'pixels_gt1':int((delta>1).sum()),'pixels_gt5':int((delta>5).sum()),
             'mean_signed':round(float(lower),6),'mean_abs':round(float(delta.mean()),6),
             'car_mean_abs':round(float(tail.mean()),5),'sky_mean_abs':round(float(sky.mean()),5),
             'road_mean_abs':round(float(deck.mean()),5)}
        rows.append(row)
        print(key,'peak %.6f'%field[2],'control %.5f'%control.mean(),
              'mean %.5f'%delta.mean(),'px>1',row['pixels_gt1'],'max',row['max_abs'])
        if strict:
            assert control.mean()<.01,row
            if key.startswith('FJ-Day-'):
                assert source[0]==0 and delta.mean()<.01,row
            else:
                assert source[0]>2 and 0<field[2]<.5,row
                assert field[2]<=source[2]*1.025+1e-5,row
            assert sky.mean()<.07 and delta.mean()<1.,row
    if strict:
        assert 'CHECK DRAINED 0' in report and len(rows)==16,(len(rows),root)
        assert sum(r['pixels_gt1']>3 for r in rows)>=3
    if output and rows:
        with output.open('w',newline='') as f:
            out=csv.DictWriter(f,fieldnames=rows[0].keys())
            out.writeheader()
            out.writerows(rows)


if __name__=='__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('root',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--strict',action='store_true')
    args=ap.parse_args()
    measure(args.root,args.out,args.strict)
