"""Matched lamp exposures from the Unity player. Values are image-relative linear light.
    .work/py Tests/TailPhotometry.py .work/QA269/lightbank1440 [--out to.csv]
"""
import argparse, csv
from pathlib import Path
import numpy as np
from LampAudit import read, counts
from LightCheck import names

def sample(folder,i):
    rear,brake,back=(read(folder,i,k) for k in (3,4,5))
    h,w=rear.shape[:2]
    # Brake and running lights share a lens on most, but not all, cars.
    # Omit high centre strips from the two outboard lens measurements.
    yy,xx=np.ogrid[:h,:w]
    border=np.abs(xx-w*.5)>.088*w
    spot=border&(yy>.13*h)&(yy<.886*h)
    d=brake-rear
    increase=d[:,:,0]
    stop=(increase>.068)&(brake[:,:,0]>1.24*brake[:,:,1])&spot
    # Subtract the same lens with all circuits open. A red-painted
    # quarter panel or an illuminated sign can otherwise pass this test.
    unlit=read(folder,i,9)
    running=rear-unlit
    tail=spot&(running[:,:,0]>.049)&(running[:,:,0]>running[:,:,1]*1.7)
    L,R=counts(tail,.5)
    B,C=counts(stop,.5)
    reverse=counts(np.min(back-rear,axis=2),.17)
    def high(x):
        return np.percentile(x,88) if x.size else 0.
    tr=high(rear[tail,0])
    sr=high(brake[stop,0])
    sg=high(brake[stop,1])
    den=max(1,stop.sum())
    gray=float(((brake[:,:,1]>.52)&stop).sum()/den)
    return [i,names[i],L,R,B,C,*reverse,round(tr,4),round(sr,4),round(sg,4),round(gray,5)]

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('folder',type=Path)
    p.add_argument('--out',type=Path)
    p.add_argument('--check',action='store_true')
    a=p.parse_args()
    ids=sorted({int(s.stem.split('-')[1]) for s in a.folder.glob('Lamp-*-5.png')})
    hdr=['id','model','left_running','right_running','left_brake','right_brake',
         'left_reverse','right_reverse','running_R88','braking_R88','braking_G88','white_fraction']
    if not ids:raise ValueError('No complete rear lamp excerpts')
    buf=[]
    for i in ids:
        item=sample(a.folder,i);buf.append(item)
        print('%2d %-9s  %6d %6d   %6d %6d   %6d %6d  %.3f %.3f %.3f %.4f'%tuple(item),flush=True)
    if a.out:
        with a.out.open('w',newline='') as f:
            rows=csv.writer(f)
            rows.writerow(hdr)
            rows.writerows(buf)
    if a.check:
        assert len(buf)==len(names)
        for i,model,l,r,sl,sr,rl,rr,pr,ps,pg,burn in buf:
            assert min(l,r)>48 and min(sl,sr)>87,model
            assert ps>.36 and burn<.083,model
            if model=='Bug':
                # Both red clusters must remain red in reverse.
                assert rl+rr==0,model
            else:assert max(rl,rr)>48,model

