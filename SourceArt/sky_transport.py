"""Spherical-shell diffuse transport for the SimGT sky bake.

A cosine grid along solar elevation and quadratic height coordinates resolve
sunrise, the lower haze layer and Earth shadow. The first scattering has the
Rayleigh / Henyey-Greenstein angular distribution. Higher orders use an
isotropic mean field, transported between spherical shells. Keep the source
code and tests in linear RGB. All distances are km.

This solver is independent of the display transform. It has no runtime cost.
"""
import math
import numpy as np

R=6371.
TOP=96.
BETA=np.float64([.005802,.013558,.0331])
OZONE=np.float64([.000650,.001881,.000085])
SOLAR=np.float64([3.324,3.239,3.198])
LAND=np.float64([.127,.142,.102])


def tangent(h):
    return -np.sqrt(h*(2*R+h))/(R+h)


def travel(h,y):
    a=(R+h)*y
    return np.sqrt(a*a+(TOP-h)*(2*R+TOP+h))-a


def density(h):
    h=np.maximum(h,0.)
    return np.stack([np.exp(-h/8),np.exp(-h/1.24),np.clip(1-np.abs(h-25)/15,0,1)],axis=-1)


def segment_geometry(h,y,steps):
    # Outgoing paths hit either the planet or the top of atmosphere.
    # Integrate more finely at BOTH ends so slant paths also resolve the
    # approach to the lower atmosphere on a downward-facing direction.
    earth=y<tangent(h)
    u=(R+h)*y
    floor=-u-np.sqrt(np.maximum(0.,u*u-h*(2*R+h)))
    length=np.where(earth,floor,travel(h,y))
    x=np.linspace(0,1,steps+1)
    s=length[...,None]*(.5-.5*np.cos(math.pi*x))
    ds=np.diff(s,axis=-1)
    m=(s[...,1:]+s[...,:-1])*.5
    def level(t):
        return np.maximum(0.,np.sqrt((R+h[...,None])**2+t*(t+2*u[...,None]))-R)
    # A two-node Gaussian rule keeps the integrated mass of the thin
    # lower aerosol layer stable on both long and nearly vertical rays.
    offset=ds*(.5/math.sqrt(3.))
    masses=(density(level(m-offset))+density(level(m+offset)))*(.5*ds[...,None])
    return earth,length,m,level(m),masses


def phases(dot,g=.773):
    # Units of solar irradiance/pi. Phase functions are multiplied by pi.
    return .1875*(1+dot**2),.25*(1-g*g)/np.maximum(1.e-12,1+g*g-2*g*dot)**1.5


def bracket(a,count):
    a=np.clip(a,0,count-1.00000001)
    i=a.astype(np.int32)
    return i,a-i


def optical_table(rows=257,cols=384,steps=144):
    # Horizontal coordinates use the distance from the tangent, hence
    # interpolation cannot mix sunlight with points under Earth's shadow.
    h=TOP*np.linspace(0,1,rows)**2
    b=np.linspace(0,1,cols)**2
    result=np.empty((rows,cols,3))
    for i in range(0,rows,12):
        z=h[i:i+12,None]
        y=tangent(z)+(1.-tangent(z))*b
        z,y=np.broadcast_arrays(z,y)
        result[i:i+12]=segment_geometry(z,y,steps)[-1].sum(-2)
    return result


def table_sample(table,h,y):
    h=np.clip(h,0.,TOP)
    k,j=table.shape[:2]
    mu=tangent(h)
    rows,rh=bracket(np.sqrt(h/TOP)*(k-1),k)
    cols,ry=bracket(np.sqrt(np.maximum(0.,(y-mu)/(1.-mu)))*(j-1),j)
    rh=rh[...,None];ry=ry[...,None]
    lo=table[rows,cols]*(1-rh)+table[rows+1,cols]*rh
    hi=table[rows,cols+1]*(1-rh)+table[rows+1,cols+1]*rh
    return lo+(hi-lo)*ry


class Air:
    def __init__(self,columns,haze,ground=LAND):
        self.mie=haze*np.float64([1.016,1.,.984])
        self.ext=np.array([BETA,self.mie*1.12,OZONE])
        self.ground=ground
        self.brightness=np.exp(-np.einsum('...i,ij->...j',columns,self.ext))

    def light(self,h,y):
        return table_sample(self.brightness,h,y)*(y>=tangent(h))[...,None]*SOLAR

    def segments(self,s):
        tau=np.einsum('...i,ij->...j',s,self.ext)
        entry=np.exp(-(np.cumsum(tau,axis=-2)-tau))
        exact=entry*(-np.expm1(-tau))/np.maximum(tau,1e-25)
        # Radiation scattered along this interval, with the entire optical
        # path from the receiver factored into the weights.
        ray=exact*s[...,0:1]*BETA
        fog=exact*s[...,1:2]*self.mie
        return ray,fog,np.exp(-tau.sum(axis=-2))

    def solve(self,rows=56,polar=12,azimuth=10,steps=42,orders=7):
        h=TOP*np.linspace(0,1,rows)**2
        # Sky irradiance changes fastest around the horizon.
        sun=np.r_[np.linspace(-.21,0.,14,endpoint=False),np.linspace(0,1,37)**2]
        self.angle=sun
        self.h=h
        self.directions=polar*2*azimuth
        phi=(np.arange(azimuth)+.5)*math.pi/azimuth
        cosphi=np.cos(phi)
        x,w=np.polynomial.legendre.leggauss(polar)
        operator=np.zeros((rows+1,rows+1,3))
        first=np.zeros((rows+1,len(sun),3))
        for j,z in enumerate(h):
            y0=tangent(z)
            # Integrate each side of the horizon independently. The lower
            # hemisphere at ground takes its proper Lambertian boundary.
            y=np.r_[-1+.5*(1+y0)*(x+1), y0+.5*(1-y0)*(x+1)]
            weight=np.r_[w*(1+y0),w*(1-y0)]*.25
            d,length,m,alt,s=segment_geometry(np.broadcast_to(z,y.shape),y,steps)
            r,f,end=self.segments(s)
            a=y[:,None,None]*sun[None,:,None]
            b=np.sqrt(1-y*y)[:,None]*np.sqrt(1-sun*sun)[None,:]
            mu=a+b[...,None]*cosphi
            pr,pm=phases(mu)
            # Correct small quadrature bias around the tight forward peak.
            # Normalisation conserves angular power in the transparent limit.
            pr*=.25/(weight[:,None]*pr.mean(axis=2)).sum(axis=0)[None,:,None]
            pm*=.25/(weight[:,None]*pm.mean(axis=2)).sum(axis=0)[None,:,None]
            # At the scattering point the local vertical is rotated. Compute
            # direct transmission using that local solar angle even at dusk.
            local=((R+z)*sun[None,:,None,None]+m[:,None,None,:]*mu[...,None])/(R+alt[:,None,None,:])
            incident=self.light(alt[:,None,None,:],local)
            single=(np.einsum('yasec,yas,yec->yac',incident,pr,r)+
                    np.einsum('yasec,yas,yec->yac',incident,pm,f))/azimuth
            # Direct sunlight reflected by the ground is a first-order
            # contribution. Reflected diffuse skylight is advanced below.
            surface_mu=((R+z)*sun[None,:,None]+length[:,None,None]*mu)/R
            reflected=self.light(np.zeros_like(surface_mu),surface_mu)*np.maximum(0,surface_mu)[...,None]
            single+=d[:,None,None]*end[:,None,:]*self.ground*reflected.mean(axis=2)
            first[j]=np.einsum('y,yac->ac',weight,single)
            if j==0:
                cosine=4.*np.maximum(0.,y)*weight
                first[-1]=self.ground*np.einsum('y,yac->ac',cosine,single)
            # Later orders use the isotropic mean at each sampled height,
            # assuming constant solar elevation over one diffuse free path.
            k,t=bracket(np.sqrt(np.maximum(alt,0.)/TOP)*(rows-1),rows)
            def place(row,weights):
                flux=(r+f)*weights[:,None,None]
                for c in range(3):
                    for shift,factor in [(0,1-t),(1,t)]:
                        operator[row,:rows,c]+=np.bincount((k+shift).ravel(),(flux[:,:,c]*factor).ravel(),minlength=rows)
                operator[row,rows]=np.sum(end*(d*weights)[:,None],axis=0)
            place(j,weight)
            if j==0:place(-1,cosine)
        operator[-1]*=self.ground
        # For each colour the maximum row sum bounds the spectral radius.
        self.norm=operator.sum(axis=1).max(axis=0)
        assert np.max(self.norm)<1
        field=first.copy()
        last=first
        self.terms=[first.max(0)]
        for _ in range(1,orders):
            last=np.einsum('ijc,jkc->ikc',operator,last)
            self.terms.append(last.max(0))
            field+=last
        self.field=field[:-1]
        self.mean_ground=field[-1]
        self.tail=np.max(last,axis=(0,1))*self.norm/(1-self.norm)
        assert np.isfinite(field).all() and field.min()>=0
        return self

    def diffuse(self,h,y):
        i,t=bracket(np.sqrt(np.maximum(h,0)/TOP)*(len(self.h)-1),len(self.h))
        y=np.clip(y,self.angle[0],1.)
        k=np.clip(np.searchsorted(self.angle,y)-1,0,len(self.angle)-2)
        a=(y-self.angle[k])/(self.angle[k+1]-self.angle[k])
        f=self.field
        t=t[...,None];a=a[...,None]
        lo=f[i,k]*(1-t)+f[i+1,k]*t
        hi=f[i,k+1]*(1-t)+f[i+1,k+1]*t
        return lo+(hi-lo)*a


    def scan(self,width,height,angles,steps=96,knots=43):
        # Directional images retain the historic non-uniform runtime UVs.
        phi=math.pi*np.linspace(0,1,width)**1.62
        theta=math.pi*.5*np.linspace(0,1,height)**2
        vy=np.sin(theta)
        vx=np.cos(theta)[:,None]*np.cos(phi)
        zero=np.zeros_like(vy)
        _,_,dist,alt,seg=segment_geometry(zero,vy,steps)
        ray,fog,_=self.segments(seg)
        # Explicit endpoint weights avoid assigning finite solid angle to
        # the azimuth seam. The sun disk is integrated in the direct term.
        u=np.gradient(phi);u[[0,-1]]*=.5
        v=np.gradient(theta);v[[0,-1]]*=.5
        area=2.*u[None,:]*(v*np.cos(theta)*vy)[:,None]
        area/=area.sum()
        line=np.linspace(-1,1,knots)
        for a in angles:
            sy=np.sin(a)
            mu=(sy*vy[:,None]+np.cos(a)*vx).clip(-1,1)
            pr,pm=phases(mu)
            local=(R*sy+dist[...,None]*line)/(R+alt[...,None])
            direct=self.light(alt[...,None],local)
            diffuse=self.diffuse(alt[...,None],local)
            spans=(mu+1.)*((knots-1)*.5)
            k,t=bracket(spans,knots)
            ix=np.arange(height)[:,None]
            def at(table,weight):
                r=np.einsum('mekc,mec->mkc',table,weight)
                return r[ix,k]*(1-t[...,None])+r[ix,k+1]*t[...,None]
            first=at(direct,ray)*pr[...,None]+at(direct,fog)*pm[...,None]
            rest=at(diffuse,ray+fog)
            total=first+rest
            down=np.einsum('hwc,hw->c',total,area)
            key=self.light(np.array(0.),np.array(sy))
            extra=np.einsum('hwc,hw->c',rest,area)
            assert np.min(total)>=0 and np.max(total)<250 and np.isfinite(total).all()
            yield total,key,down,extra


def save(folder,width=192,height=96,layers=24,orders=9):
    import csv
    import struct
    from pathlib import Path
    root=Path(folder)
    root.mkdir(parents=True,exist_ok=True)
    atmosphere=optical_table()
    rows=[];params=[]
    data=np.ones((layers*2,height,width,4),dtype='<f2')
    angles=np.deg2rad(1.5+62*(np.arange(layers)/(layers-1))**1.73)
    for regime,haze in enumerate((.0047,.016)):
        medium=Air(atmosphere,haze).solve(rows=72,polar=15,azimuth=12,steps=56,orders=orders)
        print('aerosol',haze,'operator bound',medium.norm,'tail bound',medium.tail,flush=True)
        for i,(total,direct,down,extra) in enumerate(medium.scan(width,height,angles)):
            data[regime*layers+i,:,:,:3]=total
            params.append([angles[i],*direct,*down])
            rows.append([haze,np.rad2deg(angles[i]),*direct,*down,*extra,*(extra/down)])
            if i in (0,5,11,19,23):
                print('alt',round(rows[-1][1],2),'key',direct.round(3),'dome',down.round(3),'higher',extra.round(4),flush=True)
    with (root/'Atmosphere.csv').open('w',newline='') as f:
        w=csv.writer(f);w.writerow(['aerosol','degrees']+[a+'_'+c for a in ('key','dome','multiple','fraction') for c in 'rgb'])
        w.writerows([[round(float(v),8) for v in r] for r in rows])
    raw=struct.pack('<iii',width,height,layers)+np.array(params,dtype='<f4').tobytes()+data.tobytes()
    output=root/'Air.bytes'
    output.with_suffix('.partial').write_bytes(raw)
    output.with_suffix('.partial').replace(output)
    return data,params


if __name__=='__main__':
    import argparse
    from pathlib import Path
    cli=argparse.ArgumentParser()
    cli.add_argument('--out',type=Path,required=True)
    cli.add_argument('--orders',type=int,default=9)
    config=cli.parse_args()
    save(config.out,orders=config.orders)

