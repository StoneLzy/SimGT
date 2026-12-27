"""Tileable cloud extinction noise and large-scale horizontal fields.
The volume uses a coherent base plus inverted cellular voids at two scales.
These are densities and flow samples, not pre-rendered sky images.
"""
from pathlib import Path
import numpy as np
import scipy.ndimage as nd
from scipy.spatial import cKDTree
root=Path(__file__).resolve().parents[1]
dst=root/'Assets/Resources/Radiance'
rng=np.random.default_rng(1657784)
def norm(a):
    return (a-a.mean())/max(1e-6,a.std())
def cubic(shape,n):
    a=rng.normal(size=(n,)*len(shape)).astype('f')
    return norm(nd.map_coordinates(a,np.indices(shape,dtype='f')*(n/shape[0]),order=3,mode='grid-wrap'))
def fractal(shape,n,amps):
    return norm(sum(cubic(shape,n*2**i)*w for i,w in enumerate(amps)))
def worley(size,n):
    q=rng.random((n**3,3))
    tree=cKDTree(q,boxsize=1.)
    x=np.zeros((size,size,size),np.float32)
    for k in range(0,size,16):
        p=np.indices((16,size,size),dtype='f').reshape(3,-1).T
        p[:,0]+=k
        x[k:k+16]=tree.query(p/size,k=1,workers=5)[0].reshape(16,size,size)
    return norm(-x)
def pack(file,data):
    maps=np.stack(data,axis=-1)
    print(file,maps.shape,'range',np.quantile(maps,[0,.1,.25,.5,.75,.9,1]).round(3),flush=True)
    (dst/file).write_bytes(np.uint8(np.clip(maps*255+.5,0,255)).tobytes())

wide=(1024,1024)
q=fractal(wide,6,[1,.82,.48,.28,.23,.144,.051])
t=fractal(wide,9,[1,.77,.44,.241,.129,.068])
f=fractal(wide,13,[1,.88,.67,.39,.214,.15])
streak=fractal(wide,27,[1,.86,.569,.325,.177])
pack('Front.bytes',[.494+q*.163,.5+t*.16,.5+f*.177,.5+streak*.158])

size=128
shape=(size,)*3
coarse=fractal(shape,4,[1,.68,.42,.225,.142])
med=fractal(shape,11,[1,.89,.56,.31])
w1=worley(size,6)
w2=worley(size,15)
w3=worley(size,28)
w4=worley(size,47)
pack('Vapour.bytes',[.5+.176*norm(coarse+.58*w1+.193*w2),.5+.179*norm(w1+.67*w2+.4*w3),
                     .5+.167*norm(w2+.75*w3+.66*w4),.5+.17*norm(med+.36*w3)])
