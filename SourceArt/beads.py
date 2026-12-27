"""Tileable water drops with surface slopes, coverage and nucleation time.
One period represents a little less than half a metre of curved glass.
"""
import numpy as np
import scipy.ndimage as nd
from pathlib import Path
dst=Path(__file__).resolve().parents[1]/'Assets/Resources/Radiance'
r=np.random.default_rng(39232)
size=1024
h=np.zeros((size,size),np.float32)
tex=np.zeros((size,size,4),np.float32)
for k in range(2981):
    y,x=r.integers(0,size,size=2)
    radius=.89+7.37*r.random()**4.98
    squash=r.uniform(.88,1.13)+.24*radius/7
    grid=int(radius*1.9+2)
    g,j=np.mgrid[-grid:grid+1,-grid:grid+1]
    d=g/(radius*squash)+r.uniform(-.13,.13)
    u=(j/radius+.106*d*d+r.uniform(-.13,.13))*(1.+d*.126)
    a=np.arctan2(d,u)
    cap=np.maximum(0.,1.-(u*u+d*d)*(1.+.067*np.sin(4*a+x)+.064*np.cos(3*a+y)))
    z=radius*cap**.67*.818
    v=(g+y)%size,(j+x)%size
    top=z>h[v]
    tex[v[0],v[1],3]=np.where(top,r.random(),tex[v[0],v[1],3])
    h[v]=np.maximum(z,h[v])
# A drop has one birth time across its footprint. Extend the
# identifier under the transparent texels before trilinear filtering,
# otherwise a single edge interpolates through the full rain cycle.
pad=26
occupied=np.pad(h>0,pad,mode='wrap')
j,i=nd.distance_transform_edt(~occupied,return_distances=False,return_indices=True)
phase=np.pad(tex[:,:,3],pad,mode='wrap')
tex[:,:,3]=phase[j,i][pad:-pad,pad:-pad]
h=nd.gaussian_filter(h,.491,mode='wrap')
dy,dx=[.5*(np.roll(h,-1,axis=k)-np.roll(h,1,axis=k)) for k in (0,1)]
tex[:,:,0]=.5-dx*.387;tex[:,:,1]=.5-dy*.387
tex[:,:,2]=np.minimum(1,h*1.816)
(dst/'Beads.bytes').write_bytes(np.uint8(np.clip(tex*255+.5,0,255)).tobytes())
print('Glass pixel coverage',tex[:,:,2].mean())
