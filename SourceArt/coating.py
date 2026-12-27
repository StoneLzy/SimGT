"""Seamless slope and pigment distribution for the automotive clear film.
This is a synthetic finish, not a scan or a factory mixing formula. The
tile is fixed to the sheet metal. Averaging mip levels preserves mean energy.
"""
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter

N=768
rng=np.random.default_rng(530814)
cell=.00037
def field(sigma):
    q=gaussian_filter(rng.standard_normal((N,N)),sigma,mode='wrap')
    return (q-q.mean())/q.std()
height=field(1.18)*1.36e-6+field(3.14)*1.94e-6+field(9.6)*2.27e-6
def slope(axis):
    return (np.roll(height,1,axis)-np.roll(height,-1,axis))/(2*cell)
x=slope(1);y=slope(0)
concentration=(rng.gamma(1.6,.299,(N,N))+.12*field(1.36)).clip(0,1)
azimuth=rng.uniform(0,2*np.pi,(N,N))
data=np.stack((x/.018,y/.018,concentration*np.cos(azimuth)*.49,concentration*np.sin(azimuth)*.49),axis=-1)
data=np.round((.5+data).clip(0,1)*255).astype(np.uint8)
out=Path(__file__).resolve().parents[1]/'Assets/Resources/Radiance/SealCoat.bytes'
out.write_bytes(data.tobytes())
print(out.name,'pitch',round(N*cell,6),'m; RMS slope',round(np.sqrt((x*x+y*y).mean()),6))

