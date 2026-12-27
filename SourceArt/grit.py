"""A small reusable relief sheet for rubber crumbs, aggregate break-up,
fine cracks through paint and screed marks. Nominal tile size 5.4 m."""
from pathlib import Path
from PIL import Image
import numpy as np
import scipy.ndimage as nd
from scipy.spatial import cKDTree
from trackwear import f2,sat,curve,norm
out=Path(__file__).resolve().parents[1]/'Assets/Resources/Radiance'
rng=np.random.default_rng(711901)
n=1024;shape=(n,n)
def noise(x,y=None):return f2(rng,shape,(y if y else x,x))
def gaussian(x,r):return nd.gaussian_filter(x,r,mode='wrap')
# Flats from slightly twisted rubber laths. Legible in a close-up but never
# more than a few centimetres across. Their density is a separate spatial map.
crumb=np.zeros(shape,'f')
fine=noise(124)
for k in range(37):
    left=np.int32(rng.uniform(0,n,170))
    top=np.int32(rng.uniform(0,n,170))
    clipped=fine[top,left]>-.77
    left=left[clipped];top=top[clipped]
    a=rng.normal(0,.74,len(left))
    length=rng.uniform(.94,5.7,len(left))
    width=length*rng.uniform(.18,.95,len(left))
    stain=rng.uniform(.53,1,len(left))
    for j in range(-6,7):
        for i in range(-6,7):
            x=(left+i)%n;y=(top+j)%n
            u=(i*np.cos(a)+j*np.sin(a))/width
            v=(j*np.cos(a)-i*np.sin(a))/length
            f=sat(1.24-.91*(u*u+v*v)+.116*rng.standard_normal(len(left)))
            crumb[y,x]=np.maximum(crumb[y,x],f*stain)
dots=rng.random(shape,dtype='f')
crumb=sat(np.maximum(crumb,(dots>.972)*dots*.634))
# Break the Voronoi ridges into hairline fractures with variable width and
# fine missing patches. No tile border discontinuity.
y,x=np.indices(shape,dtype='f')
cols=15
xx=x/n+.014*noise(11)+.0033*noise(56)+.00147*noise(191)
yy=y/n+.014*noise(10)+.0034*noise(53)+.00147*noise(187)
tree=cKDTree(rng.random((cols*cols,2)),boxsize=1.)
dist=tree.query(np.stack([xx%1,yy%1],-1),k=2)[0]
crack=sat(1.-(dist[...,1]-dist[...,0])*375.)
grime=noise(9)+.67*noise(16)+.421*noise(45)
crack*=curve((grime-.328)*1.37)
edge=sat(.513+.044*grime+.106*noise(86)+.146*noise(292)+.11*noise(472)+.18*crack)
scrape=.5+.126*noise(348,21)+.091*noise(177,6)+.054*noise(67,4)+.083*noise(469,286)
img=sat(np.stack((crumb,crack,edge,scrape),axis=-1))
Image.fromarray(np.uint8(img*255+.5)).save(out/'Mortar.png')
print('Mortar',img.mean(axis=(0,1)).round(3),img.std(axis=(0,1)).round(3))
