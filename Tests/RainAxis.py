"""Sanity-check the zoomed rain depth partition used by RainVolume.
This CPU calculation checks the analytic mapping, not the rendered game.
It does not estimate FPS. The isolated 65 cm profile is a numerical probe.
"""
import math
import numpy as np


def coefficients(focal, amount):
    active=(amount>.0001)&(focal>12)
    f=np.minimum(focal,306)
    depth=np.where(active,156+amount*np.maximum(0,f-128),156)
    target=np.where(active,np.minimum(f,depth-28)/depth,.25)
    u=np.sqrt(target)
    centre=u+amount*(.33-.58*u)
    slope=np.minimum(2*u+(29/depth-2*u)*amount,
                     1.999*np.minimum(target/centre,(1-target)/(1-centre)))
    return centre,target,slope,active,depth


def bend(edge,centre,target,slope):
    span=abs(edge-centre)
    return (abs(edge-target)-slope*span)/(span*span)


def project(s,mapping,n):
    t,z,m,active,far=mapping
    k=s-t
    change=bend((k>=0).astype(s.dtype),t,z,m)*abs(k)
    actual=z+k*(m+change)
    width=(m+2*change)/n
    cross=np.maximum(0.,.5/n-abs(k))
    width+=cross*cross*(bend(0,t,z,m)+bend(1,t,z,m))
    return np.where(active,actual,s*s),np.where(active,width,2*s/n)


def locate(depth,mapping):
    t,z,m,active,far=mapping
    d=depth-z
    b=bend((d>=0).astype(depth.dtype),t,z,m)
    root=t+2*d/(m+np.sqrt(np.maximum(0,m*m+4*b*abs(d))))
    return np.where(active,root,np.sqrt(np.maximum(0,depth)))


def exercise():
    for n in (28,40,48):
        values=np.linspace(0,1,2*n+1,dtype='f')
        worst=0
        for amount in np.linspace(0,1,25,dtype='f'):
            target=np.arange(12,321,.5,dtype='f')[:,None]
            mapping=coefficients(target,amount)
            depth,width=project(values,mapping,n)
            back=locate(depth,mapping)
            assert np.isfinite(depth).all() and np.isfinite(back).all()
            assert (np.diff(depth)>0).all() and (width[:,1:-1]>0).all()
            assert abs(depth[:,0]).max()<2e-6 and abs(depth[:,-1]-1).max()<2e-6
            assert np.max(abs(width[:,1::2].sum(-1)-1))<5e-6
            worst=max(worst,float(np.max(abs(values-back))*n))
            if not amount:
                assert np.all(depth==values*values)
        print(n,'slices, max addressing error in cells',round(worst,5))
        assert worst<.02


def impulse():
    # Probe the integration error as one smooth patch of incident light
    # moves relative to a 48-plane sample grid. No scattering is added here.
    n=48
    q=(np.arange(n)+.5)/n
    for focal in (36,55,93,110,146,195):
        area=[]
        for setting in (0.,1.):
            geom=coefficients(float(focal),setting)
            depth,step=project(q,geom,n)
            far=geom[-1]
            i=abs(depth*far-focal).argmin()
            dx=np.linspace(-2,8,72)[:,None]
            sample=np.exp(-.5*((depth*far-focal+dx)/.65)**2)
            fraction=(sample*step*far).sum(1)/(.65*math.sqrt(2*math.pi))
            area.append((step[i]*far,max(abs(fraction-1))))
        print(f"{focal}m   local depth sample {area[0][0]:.2f} -> {area[1][0]:.2f} m   "
              f"max test-profile error {area[0][1]:.2f} -> {area[1][1]:.2f}")
        assert area[1][0]<1 and area[1][1]<area[0][1]


if __name__=='__main__':
    exercise()
    impulse()
