"""Pixel stability and relative lighting diagnostics from the Unity player.
    .work/py Tests/OpticReport.py .work/QA243/light1920 [.work/QA244/isolate1920]
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image

def read(f):
    with Image.open(f) as im:
        return np.asarray(im, dtype=np.float32)[:,:,:3]

def delta(folder):
    for swap in sorted(folder.glob('*-Swap.png')):
        name=swap.stem[:-5]
        ref=read(folder/(name+'-Trackside.png'))
        new=read(swap)
        raster=read(folder/(name+'-Raster.png'))
        dif=np.max(np.abs(new-ref),axis=2)
        native=np.max(np.abs(raster-ref),axis=2)
        print('%s switch mean %.4f p99.9 %.1f peak %.0f changed>2 %d native>2 %d'%
              (name,dif.mean(),np.quantile(dif,.999),dif.max(),(dif>2).sum(),(native>2).sum()))

def panels(folder):
    for sky in sorted(folder.glob('*-Chase-Sky.png')):
        name=sky.stem[:-4]
        shots=[read(folder/(name+ext+'.png')) for ext in ('','-Fixture','-Beams','-Sky')]
        def luminance(im):
            return (im/255.)**2.2 @ np.array([.2126,.7152,.0722],'f')
        for part,box in (('road',(.13,.78,.36,.94)),('body',(.439,.578,.564,.68)),
                         ('distant',(.42,.34,.68,.434)),('facade',(.04,.05,.208,.27))):
            def value(x):
                h,w,_=x.shape
                l,t,r,b=np.int32(np.array(box)*(w,h,w,h))
                return luminance(x[t:b,l:r]).mean()
            print('%s %-8s composite %.4f noBeams %.4f noFixtures %.4f skyOnly %.4f'%
                  (name,part,*map(value,shots)))
for path in sys.argv[1:]:
    delta(Path(path))
    panels(Path(path))

