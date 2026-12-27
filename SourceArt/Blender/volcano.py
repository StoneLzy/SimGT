"""Bake mountain normal, local relief and snow retention from GSI elevations.
XY samples are aligned to the local map, not the player or the sky dome.
出典：国土地理院。地理院タイル（標高タイル）を加工して作成。
"""
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter
from PIL import Image
root=Path(__file__).resolve().parents[2]
data=np.load(root/'SourceArt/Survey/FJPeak.npz')
z=data['e']
step=data['x'][1]-data['x'][0]
a,b=np.gradient(gaussian_filter(z,.74),step)
dy,dx=np.gradient(gaussian_filter(z,4.8),step)
t=np.sqrt(1+a*a+b*b)
n=np.stack([-b/t,-a/t],axis=-1)
convex=.61*(z-gaussian_filter(z,3.41))+.39*(z-gaussian_filter(z,9.14))
shade=.5+.355*np.tanh(convex/12.6)
catch=np.clip(.5-.343*np.tanh(convex/7.7)+(.902-t**-1)*1.51+.174*np.tanh(-a),0,1)
out=np.dstack((.5+n*.49,shade,catch))
Image.fromarray(np.clip(255*out[::-1]+.5,0,255).astype(np.uint8)).save(root/'Assets/Resources/Radiance/FujiRelief.png')

# The closer ridges use a different height survey at 20 m spacing.
# Estimate hillside shade and terrain openness in eight radial directions.
for code in ['SZ','FJ','BH','MN','SP','RB','IM','PI']:
    eu=code in ('BH','MN','SP','RB','IM','PI')
    data=np.load(root/('SourceArt/Survey/'+code+('12' if eu else '13')+'.npz'))
    z=data['e']/(16. if code=='PI' else 8.) if eu else data['e']
    step=data['x'][1]-data['x'][0]
    a,b=np.gradient(gaussian_filter(z,.689),step)
    t=np.sqrt(1.+a*a+b*b)
    normal=np.stack((-b/t,-a/t),axis=-1)
    padding=45
    full=np.pad(z,padding,mode='edge')
    total=np.zeros_like(z)
    for dx,dy in [(-1,-1),(-1,0),(-1,1),(0,-1),(0,1),(1,-1),(1,0),(1,1)]:
        ceiling=np.zeros_like(z)
        for i in [1,2,4,7,13,22,31,45]:
            x=padding+dx*i;y=padding+dy*i
            profile=full[y:y+len(z),x:x+len(z)]
            ratio=(profile-z)/(step*i*np.hypot(dx,dy))
            ceiling=np.maximum(ceiling,ratio)
        total+=np.arctan(ceiling)/8.
    slope=.5+.421*np.tanh((z-gaussian_filter(z,4.51))*.102)
    out=np.dstack((.5+normal*.491,slope,np.clip(1.-total*.91,.057,1.)))
    Image.fromarray(np.clip(255*out[::-1]+.5,0,255).astype(np.uint8)).save(root/('Assets/Resources/Radiance/'+code+'Slope.png'))
