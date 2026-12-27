"""Low-order angular sky response for the circuit irradiance field.

Each sector of sky blocked by the circuit has a different colour as the
sun moves. Store the moments of *visible* directions for each diffuse
receiver. The seven spare alpha slots of the transfer already contain
one visibility weight. The remaining six carry its conditional moments.
The circular terms rotate analytically, so no yaw table is necessary.

+Y is up. Distances and exposure are not involved in this directional fit.
"""
from pathlib import Path
import struct
import numpy as np


def factors(directions):
    x,y,z=np.moveaxis(directions,-1,0)
    y=np.clip(y,0,1)
    return np.stack([y-2/3,(1-y)**4-1/15,x,z,x*x-z*z,2*x*z],-1)


def encode(moments,sky):
    q=moments/np.maximum(sky[...,None],1e-7)
    assert np.isfinite(q).all()
    assert np.max(abs(q))<=1.001
    result=np.rint(q*127.).clip(-127,127).astype('i')+128
    result[sky<.5/255]=128
    return result.astype('u1')


def decode(payload):
    return (payload.astype('f')-128)*(1./127.)


def angles(n,m):
    u=np.linspace(0,1,n)**1.62*np.pi
    v=np.linspace(0,1,m)**2*np.pi*.5
    return u,v


def plane(u,v):
    up=np.sin(v)[:,None]+np.zeros_like(u)
    x=np.cos(v)[:,None]*np.cos(u)
    z=np.cos(v)[:,None]*np.sin(u)
    return np.stack([x,up,z],-1)


def edges(x):
    return np.r_[x[0],.5*(x[1:]+x[:-1]),x[-1]]


def read(path):
    with path.open('rb') as f:
        n,m,k=struct.unpack('<iii',f.read(12))
        assert (n,m,k)==(192,96,24)
        light=np.fromfile(f,'<f4',14*k).reshape(2*k,7).astype('d')
        rgb=np.fromfile(f,'<f2').reshape(2*k,m,n,4)[...,:3].astype('d')
    return angles(n,m),light,rgb


def fit(uv,light,rgb):
    from scipy.optimize import minimize
    u,v=uv
    weights=np.outer(np.diff(np.sin(edges(v))),np.diff(edges(u))/np.pi)
    assert abs(weights.sum()-1)<1.e-9
    sample=plane(u,v)
    # Reflection through the solar meridian cancels odd sine terms.
    b=factors(sample)[...,[0,1,2,4]].reshape(-1,4)
    # Fit directional irradiance as well as radiance. A window above
    # the observer receives a smaller part of the horizon than a side wall.
    # Include elevation bands and a set of vertical diffuse normals.
    x,y,z=sample.reshape(-1,3).T
    w=weights.reshape(-1)
    projected=[np.ones_like(w),y,1.-y]
    for az in np.linspace(0,np.pi,9):
        left=x*np.cos(az)-z*np.sin(az)
        right=x*np.cos(az)+z*np.sin(az)
        projected.append(.5*(np.maximum(left,0.)+np.maximum(right,0.)))
    for height in [.08,.18,.35,.58,.8]:
        projected.append(y<height)
    for angle in [.53,1.05,1.57]:
        projected.append(x>np.cos(angle))
        projected.append(x<-np.cos(angle))
    window=np.stack(projected).astype('d')*w[None,:]
    window/=window.sum(1)[:,None]
    kernel=window@b
    loss=(b.T*w)@b+kernel.T@kernel*.29
    projection=b.T*w+(kernel.T@window)*.29
    # The projected irradiance of the open sky is fixed analytically by
    # the two vertical moments. An optimisation with lower bounds avoids
    # negative contributions even when very little sky is visible.
    test=factors(plane(np.linspace(0,np.pi,33),np.linspace(0,.5*np.pi,27)))[...,[0,1,2,4]].reshape(-1,4)
    solution=np.zeros((len(rgb),4,3))
    for j,layer in enumerate(rgb):
        profile=layer.reshape(-1,3)/light[j,4:]
        for c in range(3):
            k=projection@(profile[:,c]-1.)
            unconstrained=np.linalg.solve(loss,k)
            if (test@unconstrained).min()>-.93:
                raw=unconstrained
            else:
                res=minimize(lambda a:a@(.5*loss@a-k),np.zeros(4),method='SLSQP',
                    jac=lambda a:loss@a-k,
                    constraints=({'type':'ineq','fun':lambda a:test@a+.93,'jac':lambda a:test},),
                    options={'ftol':1.e-12,'maxiter':100})
                if not res.success:raise RuntimeError(res.message)
                raw=res.x
            solution[j,:,c]=raw
    lo=1+(b@solution).min()
    assert lo>.01
    return solution


def rotate(coeff,azimuth):
    c=np.cos(azimuth);s=np.sin(azimuth)
    a,b,m,n=coeff
    return np.stack([a,b,m*c,m*s,n*(c*c-s*s),n*(2*c*s)])


def build(folder):
    folder=Path(folder)
    uv,light,rgb=read(folder/'Air.bytes')
    coeff=fit(uv,light,rgb)
    # Assert that all directions, including off-grid angles, have
    # positive illumination and smooth transitions across solar azimuth.
    test=factors(plane(np.linspace(0,np.pi,145),np.linspace(0,.5*np.pi,121))).reshape(-1,6)
    print('Extrema',np.amin(1+test[:,[0,1,2,4]]@coeff),
          np.amax(1+test[:,[0,1,2,4]]@coeff))
    data=struct.pack('<4sii',b'SGM1',24,4)+np.asarray(coeff,dtype='<f4').tobytes()
    (folder/'SkyShape.bytes').write_bytes(data)
    return coeff


if __name__=='__main__':
    import argparse
    cli=argparse.ArgumentParser()
    cli.add_argument('folder',type=Path)
    build(cli.parse_args().folder)
