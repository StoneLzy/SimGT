"""Linear surface fields in local metres, for the vehicle material library.

R/G encode bumps in the two tangent directions. B is perceptual roughness.
A carries sub-texel cavities for leather, or strand direction for the twills.
"""
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
root=Path(__file__).resolve().parents[1]/'Assets/Resources'
dest=root/'Radiance'
def save(key,*fields):
    pixels=np.stack(fields,axis=-1)
    assert np.isfinite(pixels).all()
    Image.fromarray(np.rint(255*np.clip(pixels,0,1)).astype('uint8')).save(dest/(key+'.png'))
    print(key,pixels.shape,np.round(pixels.mean((0,1)),3))
def leather():
    key='fabric_leather_01'
    def read(p):return np.asarray(Image.open(p),np.float32)/255
    grain=read(root/'Surface'/(key+'.jpg'))
    slope=read(dest/(key+'_nor_gl.jpg'))[...,:2]
    props=read(dest/(key+'_arm.jpg'))
    # Recentre the photographed surface before tiled projection. Otherwise
    # its capture tilt steers the sun reflection on the entire dashboard.
    slope-=slope.mean((0,1))
    y=grain@np.array([.2126,.7152,.0722])
    depth=.5+(props[...,0]-props[...,0].mean())*1.21+1.96*(y-y.mean())
    save('Hide',.5+3.58*slope[...,0],.5+3.58*slope[...,1],props[...,1],depth)
def twill(name,count,over):
    n=512
    y,x=np.indices((n,n),dtype='f')
    u=x*count/n;v=-y*count/n
    ix=np.floor(u);iy=np.floor(v)
    top=((ix-iy)%(2*over))<over
    phase=np.where(top,u%1,v%1)
    body=np.sin(phase*np.pi)**.427
    # Each tow bends under the next one after the specified over-under run.
    r=np.where(top,(v-ix-1+over)%(2*over),(u-iy)%(2*over))
    seam=.5+.5*np.sin(np.pi*(r/over))
    tow=.54*body+.46*seam
    fibre=np.cos(phase*2*np.pi*5)
    sub=tow+.026*body*fibre
    dx=(np.roll(sub,1,1)-np.roll(sub,-1,1))*.5
    dy=(np.roll(sub,-1,0)-np.roll(sub,1,0))*.5
    orient=.5+np.where(top,.46,-.46)*(.267+.733*body)
    roughness=(.474 if over==2 else .831)-.115*tow+.031*fibre
    save(name,.5+1.31*dx,.5+1.31*dy,roughness,gaussian_filter(orient,.71,mode='wrap'))
if __name__=='__main__':
    leather()
    twill('Twill',24,2)
    twill('Nomex',32,1)
