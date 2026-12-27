"""Check the scene-linear values present in the coating's probe, before image processing.
Usage: .work/py Tests/ReflectionAtlas.py .work/QA267/reflectionAtlas1600
"""
import sys
import numpy as np
from pathlib import Path


def inspect(file):
    name, pixels = file.stem.rsplit('-',1)
    n = int(pixels)
    faces = np.fromfile(file,'<f2').reshape((6,n,n,4)).astype('f')
    assert np.isfinite(faces).all()
    assert faces[...,3].min() >= -.001 and faces[...,3].max() <= 1.001
    assert faces[...,:3].min() >= -.05
    print(name, 'px per side', n)
    print('area            Y50       Y95      Y99    Y99.9     Ymax  pixels over 0.1    over 1')
    def report(tag, samples):
        y = samples.reshape((-1,4))[:,:3] @ np.array([.2126,.7152,.0722], 'f')
        if not len(y):
            raise RuntimeError('no samples for '+tag)
        print('%-12s'%tag, *(('%8.4f'%f) for f in np.percentile(y,[50,95,99,99.9,100])),
              '%11.3f%%'%(100*(y>.1).mean()),'%8.4f%%'%(100*(y>1).mean()))
    for side, face in zip(['+X','-X','+Y','-Y','+Z','-Z'],faces):
        report(side,face)
    horizontal=faces[[0,1,4,5]]
    # Exclude sky texels and avoid counting the road and the close barrier
    # when evaluating the distant source distribution.
    distance=1/np.maximum(1-horizontal[...,3],.00001)
    report('horizon',horizontal[:,n//4:3*n//4])
    report('15-130m',horizontal[(distance>15.) & (distance<130.)])
    assert np.ptp(horizontal[...,3])>.05


for path in sys.argv[1:]:
    probes=sorted(Path(path).glob('*.rgba16f'))
    if len(probes)!=3:raise RuntimeError('reflectionAtlas needs three probes')
    for file in probes:inspect(file)
