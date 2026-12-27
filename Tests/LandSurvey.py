"""Inspect unmodified Metal captures from landatlas, landscape or landweather.

Read-only checks of recorded image availability, angle diversity, actual
mirrors and post-exposure levels. The percentiles are display code values
from the supplied SDR PNG export, not physical illumination measurements.
"""
import argparse
import csv
import re
from collections import Counter
from pathlib import Path

import numpy as np
from PIL import Image


def levels(frame):
    with Image.open(frame) as view:
        w,h=view.size
        # Systematic two-pixel sampling of the original RGB values.
        rgb=np.asarray(view)[::2,::2,:3]
        luma=np.einsum('ijk,k->ij',rgb,np.float32([.2126,.7152,.0722]))
    # Side fields above the wheels in player views. Exclude both the
    # upper sky and the road centre that contains the driver's car.
    rim=np.r_[luma[round(h*.16):round(h*.28),:round(w*.125)].ravel(),
              luma[round(h*.16):round(h*.28),-round(w*.125):].ravel()]
    return [w,h,*np.round(np.percentile(luma,(5,50,95)),2),
            round(100.*np.mean(luma<2.5),3),round(100.*np.mean(luma>252.5),3),
            *np.round(np.percentile(rim,(15,50,85)),2)]


def report(directory,strict):
    weather=(directory/'landweather.csv').exists()
    log=(directory/'player.log').read_text()
    if strict:assert 'CHECK DRAINED 0' in log and 'CHECK FAIL' not in log,directory
    index='landweather.csv' if weather else 'sightlines.csv'
    with (directory/index).open() as stream:
        frames=list(csv.DictReader(stream))
    labels=set()
    rows=[]
    for shot in frames:
        label='-'.join(shot[x] for x in ('site','period','sky','station')) if weather else shot['label']
        if strict:assert label not in labels,(directory,label)
        labels.add(label)
        data=levels(directory/(label+'.png'))
        bad=count=''
        if weather:
            wet=shot['sky']!='Day'
            if strict:
                assert float(shot['tape'])>.0 and .0<float(shot['kmh'])<520.,label
                assert float(shot['exposure'])>0 and wet==(float(shot['film'])>.032),label
            if wet:
                test=re.search(r'CHECK PASS '+re.escape(label)+r' mirror invalid pixels (\d+)/(\d+)',log)
                if test:bad,count=map(int,test.groups())
                if strict:assert test and bad==0 and count>0,label
        if strict:
            assert data[0]>=960 and data[1]>=540 and data[4]>data[2]+1,label
            assert data[5]<97 and data[6]<97,label
        rows.append([label,shot['site'],shot['station'],shot.get('kmh',''),
                     shot.get('exposure',''),shot.get('film',''),bad,count,*data])
    sites=Counter(row[1] for row in rows)
    if strict:
        assert sites and min(sites.values())>=(4 if weather else 7),directory
        # Plain is a deliberate second exposure of Lower with vehicle
        # lights and contact shadows muted. It may be pixel-identical when
        # the active car is on a different deck or outside the frame.
        unique={}
        for row in rows:
            label=row[0].replace('YM-Plain-','YM-Lower-')
            assert unique.setdefault(tuple(row[8:]),label)==label,('Repeated frame',row[0])
    print(directory,len(sites),'sites',len(rows),'frames',
          sum(r[7]!='' for r in rows),'wet',sum(int(r[7] or 0) for r in rows),'mirror samples')
    return rows


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('directories',type=Path,nargs='+',help='More recent runs replace earlier matching views.')
    cli.add_argument('--check',action='store_true')
    cli.add_argument('--all-sites',action='store_true')
    cli.add_argument('--out',type=Path)
    args=cli.parse_args()
    rows={r[0]:r for directory in args.directories for r in report(directory,args.check)}
    if args.all_sites:assert len(set(r[1] for r in rows.values()))==13
    if args.out:
        with args.out.open('w',newline='') as stream:
            csv.writer(stream).writerows([['frame','site','station','kmh','exposure','wet_film',
                'invalid_mirror_samples','mirror_samples','width','height','code_p05','code_p50','code_p95',
                'black_pct','white_pct','flanks_p15','flanks_p50','flanks_p85'],*rows.values()])
