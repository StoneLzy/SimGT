"""Hill-shaded plan for the three Eifel layouts. Each RGB channel encodes
a distance field around an actual timed route. Alpha is shaded relief.
Height data credit and projection in eifel_data.py.
"""
import numpy as np
from pathlib import Path
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt
from eifel import terrain
ROOT=Path(__file__).resolve().parents[1]/'Assets/Resources'
image=np.empty((2000,2000,4),'u1')
for i,key in enumerate(('NN','NG','NE')):
    file=ROOT/'Courses'/(key+'.bytes')
    n=np.fromfile(file,'<i4',count=2)[1]
    p=np.fromfile(file,'<f4',offset=32,count=n*15).reshape(-1,15)[:,:2]
    ix,iy=np.floor((p+[4000,3000])/5).astype(int).T
    a=np.ones(image.shape[:2],bool)
    a[iy,ix]=False
    dist=distance_transform_edt(a)
    image[:,:,i]=np.uint8(np.clip(1.-dist/14,0,1)*255)
h=terrain()[2]
v,u=np.gradient(gaussian_filter(h,2.1)/5)
g=.55+u*.98-v*1.22+np.clip((h-48)/1150,-.16,.1)
g-=.06*(1-np.clip(abs(((h/24+.5)%1)-.5)*13,0,1))
image[:,:,3]=np.uint8(np.clip(g,0,1)*255)
Image.fromarray(image[::-1]).save(ROOT/'Radiance/EifelRelief.png')
