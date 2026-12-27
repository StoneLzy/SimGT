"""Independent tests of the sky lighting table used by the game.

Run with .work/py Tests/SkyTransfer.py Assets/Resources/Radiance/Air.bytes.
The default test checks every pixel, near-sun peaks and ground irradiance.
--solve checks convergence against a finer spatial and angular mesh.
"""
import argparse
import csv
from pathlib import Path
import struct
import sys
import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'SourceArt'))
import sky_transport as model


def read(path):
    # Match the C# BinaryReader layout and the texture dimensions.
    f=path.read_bytes()
    n,m,layers=struct.unpack_from('<iii',f)
    assert (n,m,layers)==(192,96,24)
    assert len(f)==12+2*layers*(28+n*m*8)
    head=np.frombuffer(f,'<f4',layers*14,12).reshape(2,layers,7).astype(float)
    data=np.frombuffer(f,'<f2',offset=12+layers*56).reshape(2,layers,m,n,4).astype(float)
    assert np.isfinite(data).all() and np.isfinite(head).all()
    assert data.min()>0 and data.max()<250 and (data[...,3]==1.).all()
    assert abs(head[:,:,0]-np.radians(1.5+62*(np.arange(layers)/23)**1.73)).max()<1e-7
    assert np.all(np.diff(head[:,:,1:4],axis=1)>0)
    assert np.all(head[0,:,1:4]>head[1,:,1:4])
    rgb=data[...,:3]
    # At the zenith all azimuths meet, including both ends of the table.
    assert np.max(np.ptp(rgb[:,:,m-1],axis=2))<.001
    return head,rgb


def beam(haze,angle):
    # Independent midpoint integration along the ray to 96km, with an
    # absolute step bound of 0.034 km, including at the lowest sun.
    y=np.sin(angle)
    length=np.sqrt((6371.*y)**2+96*(12742+96))-6371*y
    ds=length/32768
    d=ds*(np.arange(32768)+.5)
    h=np.hypot(6371+d*y,d*np.cos(angle))-6371.
    masses=ds*np.array([np.exp(-h/8).sum(),np.exp(-h/1.24).sum(),
                         np.maximum(0,1-np.abs(h-25)/15).sum()])
    coeff=np.array([[.005802,.013558,.0331],haze*1.12*np.array([1.016,1.,.984]),
                    [.000650,.001881,.000085]])
    return np.array([3.324,3.239,3.198])*np.exp(-masses@coeff)


def integrate(rgb):
    # Solid angle of each Voronoi interval, including the seams. The
    # projected element is sin(elevation) * cos(elevation) dAz dEl.
    def edges(x):
        return np.r_[x[0],.5*(x[1:]+x[:-1]),x[-1]]
    u=edges(np.linspace(0,1,rgb.shape[-2])**1.62)
    v=edges(.5*np.pi*np.linspace(0,1,rgb.shape[-3])**2)
    area=np.outer(np.diff(np.sin(v)**2),np.diff(u))
    assert abs(area.sum()-1.)<1e-10
    return np.einsum('...hwc,hw->...c',rgb,area)


def mesh(head,rgb):
    mu,w=np.polynomial.legendre.leggauss(192)
    for phase in model.phases(mu):
        assert abs(2*np.dot(phase,w)-1.)<1e-10
    columns=model.optical_table()
    assert np.isfinite(columns).all() and columns.min()>=0
    # Analytic vertical column for the 8-km molecular scale height,
    # near-ground dust and a triangular ozone profile.
    expected=np.array([8*(1-np.exp(-12)),1.24,15.])
    assert abs(columns[0,-1]/expected-1).max()<.002
    opts=dict(rows=72,polar=15,azimuth=12,steps=56,orders=9)
    for k,haze in enumerate([.0047,.016]):
        base=model.Air(columns,haze).solve(**opts)
        altitude=np.array([0.,.01,4.,12.,30.,72.,95.])
        tangent=model.tangent(altitude)
        assert np.all(base.light(altitude,tangent-1e-4)==0.)
        assert np.all(base.light(altitude,tangent+1e-4)>0.)
        assert np.all(base.norm<.84) and np.all(base.tail<.00026)
        terms=np.stack(base.terms).max(1)
        assert np.all(terms>0.) and np.all(terms[1:]<=terms[:-1]+1e-9)
        reference=model.Air(columns,haze).solve(rows=92,polar=22,azimuth=18,steps=92,orders=14)
        for i in [0,5,12,19,23]:
            a=np.deg2rad(1.5+62*(i/23)**1.73)
            def scan(m,**extra):return next(m.scan(192,96,[a],**extra))
            total,_,down,extra=scan(base)
            check,_,ref,higher=scan(reference,steps=172,knots=89)
            assert np.array_equal(total.astype('f2'),rgb[k,i])
            err=abs(ref-down)/ref
            angular=abs(total-check)/np.maximum(check,.001)
            print('mesh',haze,i,'mean',err.round(5),'fraction', (extra/down).round(4),
                  'ray p99',round(float(np.percentile(angular,99)),6),'peak',round(float(angular.max()),6),flush=True)
            assert err.max()<.013 and np.percentile(angular,99)<.023 and angular.max()<.06
            assert np.all(extra>0) and np.all(extra<.72*down)
            assert np.max(abs(higher-extra)/down)<.011
        # Compare diffuse ground boundary against a black absorber.
        unlit=model.Air(columns,haze,np.zeros(3)).solve(rows=32,polar=10,azimuth=8,steps=36,orders=6)
        assert np.max(abs(unlit.mean_ground))==0.
        assert np.min(base.mean_ground[:,1])>=0.
        ref=next(unlit.scan(32,16,[.75]))
        actual=next(base.scan(32,16,[.75]))
        assert np.array_equal(ref[1],actual[1])
        assert np.all(ref[2]<actual[2])


def main():
    cli=argparse.ArgumentParser()
    cli.add_argument('table',type=Path)
    cli.add_argument('--out',type=Path)
    cli.add_argument('--solve',action='store_true')
    args=cli.parse_args()
    head,rgb=read(args.table)
    irradiance=integrate(rgb)
    rows=[]
    for k,haze in enumerate([.0047,.016]):
        for i,row in enumerate(head[k]):
            direct=beam(haze,row[0])
            err=np.max(abs(direct-row[1:4])/direct)
            dome=np.max(abs(irradiance[k,i]-row[4:])/row[4:])
            rows.append(dict(haze=haze,degrees=round(np.degrees(row[0]),6),
                beam_error=round(err,7),dome_error=round(dome,7),peak=rgb[k,i].max(),
                key_Y=round(row[1:4]@[.2126,.7152,.0722],7),
                sky_Y=round(irradiance[k,i]@[.2126,.7152,.0722],7)))
    for key,limit in [('beam_error',.004),('dome_error',.002)]:
        worst=max(r[key] for r in rows)
        print(key,worst,flush=True)
        assert worst<limit
    if args.solve:mesh(head,rgb)
    if args.out:
        with args.out.open('w',newline='') as out:
            w=csv.DictWriter(out,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
    print('All',len(rows),'sky layers passed.')


if __name__=='__main__':main()
