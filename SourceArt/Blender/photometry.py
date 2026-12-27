"""Integrate the actual linear sky maps. The sun disk is handled by the key
light, so only bounded sky radiance is convolved for diffuse irradiance.
Also integrate a two-channel split-sum GGX lookup over view/roughness.
Requires radiance.py assets and the Blender Python environment.
"""
import bpy,numpy as np,math,struct
from pathlib import Path
root=Path(__file__).resolve().parents[2]
dst=root/'Assets/Resources/Radiance'
tau=math.tau
maps=[
    ('kloofendal_48d_partly_cloudy_puresky',(1.47,1.47,1.47),(.183,.156,.121),(.221,.201,.162)),
    ('syferfontein_6d_clear_puresky',(1.96,1.175,.75),(.163,.107,.068),(.209,.131,.079)),
    ('kloofendal_overcast_puresky',(.42,.446,.509),(.125,.123,.129),(.162,.156,.149))]
def basis(x,y,z):
    return np.array([np.ones_like(y),x,y,z,x*y,y*z,3*y*y-1,x*z,x*x-z*z])
def integrate(name,scale,tc,ls):
    sky=bpy.data.images.load(str(dst/(name+'.hdr')))
    w,h=sky.size
    im=np.empty((h,w,4),np.float32)
    sky.pixels.foreach_get(im.ravel())
    bpy.data.images.remove(sky)
    uy,ux=np.unravel_index(im[:,:,1].argmax(),(h,w))
    elev=math.pi*((uy+.5)/h-.5)
    source=(ux+.5)/w-.5
    yield np.array([elev,source,*scale],np.float32)
    span=8
    v,u=np.mgrid[span//2:h:span,span//2:w:span]
    alt=math.pi*((v+.5)/h-.5)
    ceiling=np.minimum(im[v,u,:3]*scale,np.array([5.32,4.91,4.56]))
    for i,ground in enumerate([tc,ls]):
        phi=math.radians(151.6 if i==0 else -41.63) if name.startswith('kloo') else math.radians(126.4 if i==0 else -104.2)
        az=tau*((u+.5)/w-.5-source)+phi
        irr=np.where((alt>0)[...,None],ceiling,np.asarray(ground))
        x=np.cos(az)*np.cos(alt);y=np.sin(alt);z=np.sin(az)*np.cos(alt)
        area=tau/(w/span)*math.pi/(h/span)*np.cos(alt)
        # Real SH normalisations squared, then the Lambert kernel / pi.
        weights=np.array([1,2,2,2,15/4,15/4,5/16,15/4,15/16])/(4*math.pi)
        coeff=((basis(x,y,z)*area).reshape(9,-1)@irr.reshape(-1,3))*weights[:,None]
        to_sun=np.array([math.cos(phi)*math.cos(elev),math.sin(elev),math.sin(phi)*math.cos(elev),source-phi/tau])
        print(name,i,'light',to_sun.round(3),'up',(basis(0,1,0)@coeff).round(3),'down',(basis(0,-1,0)@coeff).round(3),'side',(basis(1,0,0)@coeff).round(3))
        yield np.r_[to_sun,coeff.ravel()].astype(np.float32)
def fg_lookup(n=128,samples=1024):
    # Importance sample the visible projected GGX distribution.
    nv=np.maximum(.0001,(np.arange(n)[:,None]+.5)/n)
    j=np.arange(samples)
    x=(j+.5)/samples
    y=np.array([int(format(i,'010b')[::-1],2) for i in j])/1024
    table=[]
    for a in range(n):
        alpha=max(.001,((a+.5)/n)**2)
        nh=np.sqrt((1-y)/(1+(alpha*alpha-1)*y))
        hx=np.sqrt(1-nh*nh)*np.cos(tau*x)
        vh=np.maximum(0,np.sqrt(1-nv**2)*hx+nv*nh)
        nl=np.maximum(0,2*vh*nh-nv)
        gv=nl*np.sqrt(nv**2*(1-alpha**2)+alpha**2)
        gl=nv*np.sqrt(nl**2*(1-alpha**2)+alpha**2)
        weight=2*nl*vh/(np.maximum(.00001,gv+gl)*nh)
        fc=(1-vh)**5
        table.append(np.column_stack([np.mean(weight*(1-fc),axis=1),np.mean(weight*fc,axis=1)]))
    return np.array(table,dtype='<f2')
if __name__=='__main__':
    with (dst/'Light.bytes').open('wb') as out:
        for m in maps:
            for q in integrate(*m):out.write(q.tobytes())
        out.write(fg_lookup().tobytes())
