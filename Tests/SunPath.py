"""Measure directional atmospheric shadows and relit sky below rain clouds.

Both input folders are isolated -simSuite exports. Every comparison uses
one frozen pose, matching exposure and an independent repeat.
"""
import argparse
import csv
from collections import defaultdict
from pathlib import Path

import numpy as np
from PIL import Image


def table(rows,out):
    if not out:return
    with out.open('w',newline='') as stream:
        writer=csv.DictWriter(stream,fieldnames=list(rows[0]))
        writer.writeheader();writer.writerows(rows)


def frame(name):
    with Image.open(name) as pic:return np.asarray(pic.convert("RGB"),np.int16)


def inspect(folder,out,strict):
    log=(folder/'player.log').read_text(errors='ignore')
    rows=[]
    references=[]
    cloud=defaultdict(dict)
    for line in log.splitlines():
        if line.startswith('CLOUDGI '):
            t=line.split()
            name,key=t[1].rsplit('-',1)
            cloud[name][key]=float(t[5])
    for line in log.splitlines():
        if not line.startswith('SUNPATH '):continue
        t=line.split()
        tag=t[1]
        grid=t[3]
        peak,near,energy,bad,down=map(float,t[5::2])
        def read(kind):return frame(folder/(tag+'-'+kind+'.png'))
        base=read('Clear')
        lit=read('Full')
        restore=read('Repeat')
        diff=(base-lit).astype('f')
        repeat=np.abs(restore-lit)
        weight=diff@np.float32([.2126,.7152,.0722])
        assert np.isfinite([peak,near,energy]).all() and near==bad==down==0
        row=dict(tag=tag,grid=grid,volume_peak=peak,integral=energy,
                 mean=round(float(weight.mean()),5),percent_above_two=round(float((weight>2).mean()*100),4),
                 p99=round(float(np.percentile(weight,99)),3),p999=round(float(np.percentile(weight,99.9)),3),
                 min_luma=round(float(weight.min()),6),min_channel=int(diff.min()),
                 repeat=int(repeat.max()),drift=round(float(repeat.mean()),7))
        if (folder/(tag+'-Marker.png')).exists():
            residual=(base-read('Marker'))[:,:,0]
            h,w=residual.shape
            y,x=np.ogrid[:h,:w]
            inside=((x>w*.16)&(x<w*.34))
            def mean(a,b):return residual[inside&(y>a*h)&(y<b*h)].mean()
            upper,lower=mean(.16,.34),mean(.66,.84)
            references.append((upper,lower))
            print('Marker top left / bottom left',round(upper,4),round(lower,4))
            if strict:assert upper>max(2,5*lower),(upper,lower)
        if strict:
            assert repeat.max()<=1 and repeat.mean()<.001,tag
            # Tone and gamut mapping can boost blue slightly as the red
            # highlight shoulder recedes. Check luminance after display
            # quantization and record the single-channel extrema separately.
            assert weight.min()>=-1 and peak<.7,tag
            assert not np.any((diff.min(axis=2)<-1)&(weight<0)),tag
        rows.append(row)
    if strict:
        assert len(rows)==36 and len(references)==1 and len(cloud)==12
        assert np.max([r['p99'] for r in rows])>1
        assert min(r['mean'] for r in rows)>-.01
    print('Most visible paths')
    for r in sorted(rows,key=lambda a:-a['mean'])[:6]:
        print(r['tag'],'mean',r['mean'],'p99',r['p99'],'repeat',r['repeat'])
    table(rows,out)
    data=[]
    for tag,energies in cloud.items():
        a,b,c=(energies[k] for k in ('Full','Average','Restore'))
        assert min(a,b,c)>0
        if strict:assert abs(c-a)<1e-5 and abs(a-b)>1e-5
        data.append(dict(shot=tag,shadow_map=a,uniform=b,change_pct=round(100*(a/b-1),5),repeat=c))
    if out and data:table(data,out.with_name('CloudReturn.csv'))
    print(len(rows),'paired paths and',len(cloud),'dome transfer controls')


def sky(folder,out,strict):
    rows=list(csv.DictReader((folder/'light.csv').open()))
    groups=defaultdict(dict)
    for r in rows:
        name=r['shot']
        key=name.split('-')[0]
        img=frame(folder/(name+'-Full.png')).astype('f')
        y=img@np.float32([.2126,.7152,.0722])
        r['mean']=round(float(y.mean()),3)
        r['sky_mean']=round(float(y[:len(y)//4].mean()),3)
        r['sky_p95']=round(float(np.percentile(y[:len(y)//4],95)),3)
        groups[key][r['part']]=r
        assert int(r['active'])==0
    if strict:assert len(groups)==3 and len(rows)==15
    for key,case in groups.items():
        dawn,am,noon,dusk,night=[case[k] for k in ('Dawn','Morning','Noon','Dusk','Night')]
        def green(r):return float(r['dome_g'])
        def warm(r):return float(r['dome_r'])/float(r['dome_b'])
        print(key,'G',*[round(green(r),4) for r in case.values()],'R/B',
              *[round(warm(r),4) for r in case.values()], 'sky',*[r['sky_mean'] for r in case.values()])
        if strict:
            assert green(night)<green(dawn)<green(am)<green(noon)
            assert green(night)<green(dusk)<green(am)
            assert warm(dawn)<warm(noon)<warm(dusk)
            assert dusk['mean']<noon['mean'] and dawn['mean']<noon['mean']
    table(rows,out)

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('folder',type=Path)
    p.add_argument('--out',type=Path)
    p.add_argument('--hours',action='store_true')
    p.add_argument('--strict',action='store_true')
    a=p.parse_args()
    (sky if a.hours else inspect)(a.folder,a.out,a.strict)

