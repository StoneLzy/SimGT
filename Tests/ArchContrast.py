"""Compare wheelhouse toggles in the Unity display, report loss of exterior paint.
Run on wheelpair captures only, which use the same camera and exposure per pair.
"""
import sys
from pathlib import Path
from PIL import Image
import numpy as np
from scipy.ndimage import label
names=[]
for p in Path(sys.argv[1]).glob('*-0-on.jpg'):
    car=p.name.split('-')[0]
    areas=[]
    for k in [0,1,2]:
        def read(end):
            return np.asarray(Image.open(p.with_name(f'{car}-{k}-{end}.jpg')).resize((800,450))).astype(float)
        a,b=read('off'),read('on')
        dark=(b.max(axis=2)<23)&(a.mean(axis=2)>48)&((a-b).mean(axis=2)>38)
        labels,c=label(dark)
        components=np.bincount(labels.ravel())[1:]
        areas.append((np.count_nonzero(dark),max(components,default=0)))
    names.append((max(m for n,m in areas),car,areas))
for _,car,areas in sorted(names,reverse=True):
    print('%10s'%car,' '.join('%4d(%4d)'%a for a in areas))
