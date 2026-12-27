"""Measure focus changes at a fixed time in twelve moving shots."""
from pathlib import Path
import sys
import numpy as np
from PIL import Image

def read(image):
    with Image.open(image) as im:return np.asarray(im,'f')[:,:,:3]

def compare(path):
    cases=[]
    for pin in sorted(path.glob('*-Pin.png')):
        key=pin.stem[:-4]
        main=read(path/(key+'.png'))
        other=read(pin)
        repeat=read(path/(key+'-Repeat.png'))
        difference=np.abs(main-other)
        error=np.abs(main-repeat)
        p95=np.percentile(difference,95)
        print('%-16s  mean %.3f p95 %.1f  repeat %.5f peak %.1f'%
              (key,difference.mean(),p95,error.mean(),error.max()))
        cases.append((difference.mean(),error.mean(),error.max()))
    if len(cases)!=12:raise RuntimeError('incomplete focus sequence')
    measured=np.array(cases)
    assert measured[:,0].min()>.01
    assert measured[:,1].max()<.008 and measured[:,2].max()<3, 'unstable repeat'

for path in sys.argv[1:]:compare(Path(path))

