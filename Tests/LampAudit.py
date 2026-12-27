"""Read the linear changes in the player's fixed-camera lightbank checks.
The captures hold exposure, replay time, paint, launch position and camera
constant across each pair. Run with .work/py Tests/LampAudit.py .work/Review.
"""
from pathlib import Path
import sys
import numpy as np
from PIL import Image

def read(folder,i,angle):
    path=folder/f'Lamp-{i}-{angle}.png'
    a=np.asarray(Image.open(path),dtype=np.float32)[:,:,:3]/255.
    return np.where(a<=.04045,a/12.92,((a+.055)/1.055)**2.4)

def counts(delta,level=.136):
    width=delta.shape[1]
    scale=1440*810/delta.size
    return tuple(round(np.count_nonzero(s>level)*scale) for s in np.split(delta,[width//2],axis=1))

def audit(folder,i):
    low,rear,brake,back,dark=(read(folder,i,j) for j in [1,3,4,5,6])
    head=counts(np.min(low-dark,axis=2))
    stop=counts((brake-rear)[:,:,0],.089)
    reverse=counts(np.min(back-rear,axis=2))
    cross=counts(np.min(brake-rear,axis=2),.427)
    print(f'{i:2d} paired low {head} stop {stop} reverse {reverse} white under braking {cross}')
    assert min(head)>61,(i,'missing dipped headlamp')
    assert min(stop)>110,(i,'missing stop lamp')
    if i==37:  # Typ 1 with the two original red pods
        assert sum(reverse)==0,(i,'unexpected reversing light')
    else:
        assert max(reverse)>67,(i,'missing reverse lamp')
    assert sum(cross)<123,(i,'white flare under braking')
    if i in (2,5):
        h,w=rear.shape[:2]
        area=(slice(round(.08*h),round(.376*h)),slice(round(.457*w),round(.562*w)))
        rr=rear[area][:,:,0];rb=brake[area][:,:,0]
        assert np.percentile(rb,99)>.47 and np.percentile(rr,99)<.32,(i,'separate stop bar')

if __name__=='__main__':
    folder=Path(sys.argv[1] if len(sys.argv)>1 else '.work/Review')
    if len(sys.argv)>2:
        for i in range(int(sys.argv[2])):audit(folder,i)
    else:
        ids=sorted({int(p.stem.split('-')[1]) for p in folder.glob('Lamp-*-1.png')})
        assert ids, 'no lamp captures'
        for i in ids:audit(folder,i)

