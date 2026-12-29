"""Verify all local sky payloads, then validate the light increment on Metal.

With --baseline, prove the existing six-way irradiance, sky coverage, lamp
and surface data did not change. With --gpu, compare a Metal capture on
the actual sparse circuit grid to a separate CPU reconstruction.
"""
from pathlib import Path
import sys
import csv
import zlib
import struct
import argparse
import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"SourceArt"))
from sky_moments import rotate, decode
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"SourceArt/Blender"))
from circuitlight import sites, light_sites, physical_course


def data(path):
    blob=path.read_bytes()
    code,width,count=struct.unpack_from('<4sii',blob)
    assert code==b'SGI1' and 32<=width<=1024 and count>256
    return blob[:60],width,np.frombuffer(zlib.decompress(blob[60:],-15),'<u4').reshape(count,44)


def inspect(folder,baseline):
    fields=sorted(folder.glob('??Bounce.bytes'))
    assert {p.name[:2] for p in fields}==set(light_sites(sites))
    for path in fields:
        head,size,raw=data(path)
        if baseline:
            old,_,ref=data(baseline/path.name)
            assert head==old
            assert np.array_equal(raw[:,:2],ref[:,:2])
            assert not np.any((raw[:,2:]^ref[:,2:])&0xffffff)
            assert np.array_equal(raw[:,2::7],ref[:,2::7])
        alpha=(raw[:,2:]>>24).reshape(-1,6,7)
        visible=alpha[...,0]
        encoded=alpha[...,1:]
        moments=decode(encoded)
        assert (encoded>=1).all()
        assert (encoded[visible==0]==128).all()
        assert (visible[:,3]==0).all()
        assert (abs(moments[:,3])==0).all()
        assert np.max(np.linalg.norm(moments[:,:,2:4],axis=-1))<=1.006
        assert np.max(np.linalg.norm(moments[:,:,4:],axis=-1))<=1.006
        # The X and Z first moments of a lit positive or negative wall
        # must point outwards or be zero, including on the lower deck.
        for side,axis,direction in [(0,2,1),(1,2,-1),(4,3,1),(5,3,-1)]:
            assert np.min(direction*moments[:,side,axis])>=0
        yield dict(track=path.name[:2],width=size,probes=len(raw),
                   moments=encoded.size,lit=int((visible>0).sum()),
                   down=int(np.count_nonzero(visible[:,3])),bytes=path.stat().st_size,
                   baseline_checked=int(baseline is not None))


def compare(folder,captures):
    shapes=np.fromfile(folder/'SkyShape.bytes','<f4',offset=12).reshape(2,24,4,3).astype('d')
    for path in sorted(captures.glob('*.bin')):
        with path.open('rb') as f:
            size=struct.unpack('<i',f.read(4))[0]
            x,z,r,g,b,elevation,haze,cloud,cover,night=struct.unpack('<10f',f.read(40))
            obs=np.fromfile(f,dtype=[('index','<i4'),('a','<f4'),('b','<f4')])
        _,width,raw=data(folder/(physical_course(path.name[:2])+'Bounce.bytes'))
        assert size==width
        ij=raw[:,0]
        flat=(ij&65535)+(ij>>16)*width
        confidence=raw[:,1].copy().view('<f4')
        phi=np.arctan2(z,x)
        t=23.*np.clip((elevation-1.5)/62.,0,1)**(1./1.73)
        lo=min(22,int(t))
        frac=t-lo
        bands=shapes[:,lo]*(1-frac)+shapes[:,lo+1]*frac
        sky=rotate((1-haze)*bands[0]+haze*bands[1],phi)
        clear=(1-night)*(1-cover)*(.75-.19*cloud)
        cloudy=(1-night)*cover
        k=sky*clear
        k[0]+=cloudy*(6./7.)
        luminance=np.array([r,g,b])*[.2126,.7152,.0722]
        alpha=(raw[:,2:]>>24).reshape(-1,6,7)
        change=decode(alpha[...,1:])@(k@luminance)
        change[:,[0,1,4,5]]+=.136*(clear+cloudy)*luminance.sum()
        change*=alpha[:,:,0]/255.*confidence[:,None]
        lookup=np.zeros(6*size*size)
        active=(flat[:,None]+np.arange(6)*size*size).ravel()
        lookup[active]=change.ravel()
        measured=obs['b'].astype('d')-obs['a']
        predicted=lookup[obs['index']]
        error=np.abs(predicted-measured)
        # Each component was rounded to half before weighted luminance.
        limit=.00115*np.maximum(.0001,np.fmax(obs['a'],obs['b']))+2.5e-7
        worst=(error/limit).max()
        assert np.isfinite(error).all() and worst<=1,(path,worst,error.max())
        assert len(obs)>9000 and np.count_nonzero(change)>0 if night<.999 else np.max(abs(measured))==0
        yield dict(shot=path.stem,points=len(obs),expected=round(abs(predicted).mean(),9),
                   measured=round(abs(measured).mean(),9),mean_error=round(error.mean(),10),
                   max_error=round(error.max(),8),peak_fraction=round(worst,4))


if __name__=='__main__':
    cmd=argparse.ArgumentParser()
    cmd.add_argument('folder',type=Path)
    cmd.add_argument('--baseline',type=Path)
    cmd.add_argument('--gpu',type=Path)
    cmd.add_argument('--out',type=Path)
    args=cmd.parse_args()
    table=list(compare(args.folder,args.gpu) if args.gpu else inspect(args.folder,args.baseline))
    if args.gpu:assert len(table)==10
    for row in table:print(*row.values())
    if args.out:
        with args.out.open('w',newline='') as out:
            w=csv.DictWriter(out,fieldnames=table[0].keys())
            w.writeheader()
            w.writerows(table)

