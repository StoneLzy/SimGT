"""Tileable turf and sand aggregate. RG stores tangents, B local albedo,
A local cavity access. Procedural texture sources, no baked light direction.
"""
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter
from PIL import Image
from trackwear import f2
rng=np.random.default_rng(31628)
dest=Path(__file__).resolve().parents[1]/'Assets/Resources/Surface'
w=512
def blurred(a,sigma):return gaussian_filter(a,sigma,mode='wrap')
def field(rock):
    h=np.zeros((w,w),'f')
    value=h.copy()
    drift=f2(rng,h.shape,(12,12))
    mass=f2(rng,h.shape,(25,25))
    for batch in range(147 if not rock else 64):
        count=512
        x,y=rng.integers(0,w,(2,count))
        u,v=np.mgrid[-10:11,-10:11].reshape(2,-1,1)
        a=rng.uniform(0,6.28,count) if rock else rng.normal(.44,.58,count)+drift[y,x]*.67
        l=u*np.cos(a)+v*np.sin(a)
        t=v*np.cos(a)-u*np.sin(a)
        if rock:
            extent=rng.uniform(.56,1,count)+4.85*rng.random(count)**4
            extent*=np.clip(.77+.17*mass[y,x],.33,1.25)
            side=extent*rng.uniform(.54,1.09,count)
            d=1.-(l/extent)**2-(t/side)**2
            z=np.sqrt(np.maximum(0,d))*np.sqrt(extent)*rng.uniform(.47,1.35,count)
        else:
            extent=rng.uniform(2.23,9.55,count)
            side=rng.uniform(.89,1.61,count)
            t+=.022*l*l
            z=np.clip(1.-abs(l/extent)**2-abs(t/side),0,1)**.65*rng.uniform(.54,2.17,count)
        mask=z>.001
        X,Y=(x+u)[mask]%w,(y+v)[mask]%w
        top=z[mask]>h[Y,X]
        val=np.broadcast_to(rng.random(count),mask.shape)[mask]
        value[Y[top],X[top]]=val[top]
        np.maximum.at(h,(Y,X),z[mask])
    h=blurred(h,.51)
    u,v=[np.roll(h,1,i)-np.roll(h,-1,i)for i in (1,0)]
    n=1./np.sqrt(1+u*u+v*v)
    fall=np.tanh((h-blurred(h,3.11))*.986)
    gain=.5+.162*fall+.343*(blurred(value,.423)-np.mean(value))
    cavity=np.clip(.912+.284*fall+.066*(h-1),.46,1)
    packed=np.stack([.5+.49*u*n,.5+.49*v*n,gain,cavity],axis=2)
    Image.fromarray(np.clip(packed*255+.5,0,255).astype('uint8')).save(dest/('GrainRock.png' if rock else 'GrainTurf.png'))
if __name__=='__main__':
    field(True);field(False)
