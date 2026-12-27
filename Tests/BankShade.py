"""Measure contact visibility in both of the original superspeedway lenses.

Use the bankshade simulation. Matte/Blank remove the vehicles, Full/Off
include them. Only one member in each pair evaluates groundContact. Compare
only screen samples where a tyre or sill is visible and inside the image.
"""
import argparse
from collections import defaultdict
import csv
from pathlib import Path
import numpy as np
from PIL import Image


def frames(folder):
    groups=defaultdict(lambda:defaultdict(dict))
    with (folder/'bank-shade.csv').open() as f:
        for row in csv.DictReader(f):
            key=row['cut']+'-'+row['slot'].zfill(3)
            groups[key][int(row['car'])][row['point']]=row
    return groups


def read(folder,name):
    with Image.open(folder/(name+'.png')) as im:
        # Use the exact luma of the stored preview in 8-bit code values.
        return np.asarray(im.convert('L'),dtype='i2')


def inspect(folder,strict):
    log=(folder/'player.log').read_text(errors='replace')
    if strict:assert 'CHECK DRAINED 0' in log and 'CHECK FAIL' not in log
    groups=frames(folder)
    if strict:assert len(groups)>=16
    for key,pack in groups.items():
        if not (folder/(key+'-Again.png')).exists():continue
        images=[read(folder,key+'-'+name) for name in ['Full','Off','Matte','Blank','Again']]
        full,off,matte,blank,again=images
        h,w=full.shape
        repeat=abs(full-again)
        footprint=blank-matte
        visible=off-full
        if strict:assert repeat.max()==0,(key,repeat.max())
        assert len(pack)==8
        for car,points in pack.items():
            assert len(points)==11
            centre=points['B']
            if float(centre['depth'])<=0:continue
            tyres=[p for n,p in points.items() if n.startswith('W')]
            pixels=np.array([[float(p['x']),float(p['y'])] for p in points.values()])
            xm,ym=np.rint(pixels.min(0)).astype(int)
            xx,yx=np.rint(pixels.max(0)).astype(int)
            r=max(2,round((xx-xm)*.065))
            if xm<r or ym<r or xx>=w-r or yx>=h-r:continue
            roi=np.s_[ym-r:yx+r+1,xm-r:xx+r+1]
            def patch(img,p,s):
                x,y=(round(float(p[k])) for k in ['x','y'])
                return img[y-s:y+s+1,x-s:x+s+1]
            scale=max(1,r//3)
            core=patch(footprint,centre,scale)
            wheel=[float(patch(footprint,t,scale).mean()) for t in tyres]
            tyre_error=max(abs(float(t['clearance'])) for t in tyres)
            grade_error=max(abs(float(t['grade_error'])) for t in tyres)
            yield dict(cut=key,car=car,model=centre['model'],seconds=centre['seconds'],
                       bank=round(float(np.degrees(np.arctan(float(centre['bank'])))),3),
                       distance=centre['distance'],optical=centre['range'],x=xm,y=ym,width=xx-xm,
                       height=yx-ym,clearance_mm=round(tyre_error*1000,2),
                       plane_mm=round(grade_error*1000,2),centre=round(float(core.mean()),3),
                       tyre=round(float(np.mean(wheel)),3),wheel_min=round(min(wheel),3),
                       contour=int((visible[roi]>2).sum()),peak=int(visible[roi].max()),
                       max_repeat=int(repeat[roi].max()))

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('folder',type=Path)
    p.add_argument('--out',type=Path)
    p.add_argument('--strict',action='store_true')
    args=p.parse_args()
    results=list(inspect(args.folder,args.strict))
    if args.out:
        with args.out.open('w',newline='') as f:
            writer=csv.DictWriter(f,fieldnames=results[0].keys())
            writer.writeheader()
            writer.writerows(results)
    for row in results:print(*row.values(),flush=True)
    print(len(results),'cars, worst tyre clearance error (mm)',max(r['clearance_mm'] for r in results))
    print('No visible contact (>2 codes)',sum(r['contour']==0 for r in results))

