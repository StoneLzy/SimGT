"""Check optical alignment and image differences in the Unity player.
Run 'polish' and 'varnish' in separate folders. These are paired captures
from the same stage, with the menus hidden during paint changes.
"""
from pathlib import Path
import argparse, csv, re
import numpy as np
from PIL import Image

def frames(root, count):
    log=(root/'player.log').read_text()
    assert 'CHECK DRAINED 0' in log and 'CHECK FAIL' not in log, root
    q=[float(i) for i in re.findall(r'CHECK PASS plane \d+ projection ([0-9.]+) px',log)]
    assert len(q)==count and max(q)<.04,(len(q),max(q,default=-1))
    print(root.name,count,'views, maximum projection error',max(q),'pixels')
    return q

def test(a):
    frames(a.polish,16)
    frames(a.varnish,25)
    records=[]
    for tint,name in [(3,'blue'),(7,'silver'),(1,'red'),(2,'white'),(6,'black')]:
        def read(mode):
            with Image.open(a.varnish/f'Coat-{tint}-{mode}.png') as src:
                return np.asarray(src.convert('RGB'),dtype=np.float32)
        stack=np.stack([read(m) for m in range(5)])
        _,h,w,_=stack.shape
        # Restrict to the car. The floor and windows are excluded from
        # the paint sample, and exposure and pose are locked by the suite.
        box=stack[:,int(.31*h):int(.63*h),int(.27*w):int(.73*w),:]
        region=np.max(np.ptp(box,axis=0),axis=2)>15
        assert region.mean()>.08, (name,region.mean())
        for i,finish in enumerate(['standard','metallic','matte','pearl','chrome']):
            pixels=box[i][region]
            luma=pixels@np.array([.2126,.7152,.0722],dtype=np.float32)
            low,mid,high=np.percentile(luma,[5,50,95])
            blown=100*np.mean(np.min(pixels,axis=1)>=253)
            diff=min(np.mean(np.abs(pixels-box[j][region])) for j in range(5) if j!=i)
            assert diff>.42 and blown<4 and high-low>7, (name,finish,diff,blown,low,high)
            records.append([name,finish,*[round(float(x),3) for x in (low,mid,high,blown,diff)]])
    print(len(records),'finishes, worst white clip',max(r[-2] for r in records),'%, closest finish difference',min(r[-1] for r in records))
    if a.report:
        with open(a.report,'w',newline='') as f:
            table=csv.writer(f)
            table.writerow(['color','finish','luma_05','luma_50','luma_95','white_clip_pct','nearest_other_rgb_mae'])
            table.writerows(records)

if __name__=='__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('polish',type=Path)
    ap.add_argument('varnish',type=Path)
    ap.add_argument('--report',type=Path)
    test(ap.parse_args())

