"""Verify raw light transfer, course coverage and the rendered integration.

.work/py Tests/Radiance.py [.work/QA265/transport1600]
"""
from pathlib import Path
import zlib
import struct
import sys

import numpy as np
from PIL import Image

sys.path.insert(0,str(Path("SourceArt/Blender").resolve()))
from circuitlight import sites, dst, physical_course, light_sites, eifel_codes
from broadcast import folder

def field(code):
    f=dst/(physical_course(code)+'Bounce.bytes')
    raw=f.read_bytes()
    tag,size,count=struct.unpack_from('<4sii',raw)
    assert tag==b'SGI1' and 32<=size<=1024 and 1<count<180000
    sun=np.frombuffer(raw,"<f4",count=12,offset=12).reshape(4,3)
    assert np.max(np.abs(np.linalg.norm(sun,axis=1)-1.))<1.e-5 and np.min(sun[:,1])>0
    records=np.frombuffer(zlib.decompress(raw[60:],-15),"<u4").reshape(count,44)
    index=records[:,0]
    i,j=index&65535,index>>16
    assert max(i.max(),j.max())<size and len(np.unique(index))==count
    confidence=records[:,1].copy().view('<f4')
    assert np.isfinite(confidence).all() and confidence.min()>=0 and confidence.max()<=1
    volume=records[:,2:].copy().view("u1").reshape(count,6,7,4)
    assert volume[:,:,:,0].max()>115 and volume[:,:,0,3].max()>200
    assert np.percentile(volume[:,2,0,3],75.)>np.percentile(volume[:,3,0,3],75.)+60
    assert np.max(volume[:,:,5,:3])>22
    atlas=np.zeros((size,size),np.float32)
    atlas[j,i]=confidence
    course=folder/(code+'.bytes')
    n=np.fromfile(course,'<i4',offset=4,count=1)[0]
    road=np.fromfile(course,'<f4',offset=32,count=int(n)*15).reshape(-1,15)
    _,corner,span,_,_=sites[code]
    idx=(road[:,:2]-corner)*(size/span)
    if code=="SZ":
        p=road[:,:2]+[301.1312,159.1025]
        inside=(np.max(abs(p),axis=1)<38)&(road[:,2]<32.64)
        assert inside.any()
        idx[inside]=(134.4+p[inside])*(size/span)
    x,y=np.floor(idx).astype(int).T
    assert (x>=0).all() and (x<size).all() and (y>=0).all() and (y<size).all()
    cover=atlas[y,x]
    if code in eifel_codes:
        # A common atlas can cover the GP grid but miss the other pit road,
        # the endurance link or the outside racing line on a hillside.
        from scipy.ndimage import map_coordinates
        entry,exit=np.fromfile(course,'<i4',offset=12,count=2)
        lane=road[np.arange(entry,exit+1)%n]
        assert len(lane)>0
        for path,d in ((road,-3.75),(road,3.75),(lane,lane[:,11:12])):
            xy=path[:,:2]+d*path[:,[4,3]]*[1,-1]
            uv=(xy-corner)/span
            assert np.minimum(uv,1-uv).min()*span>100
            weights=map_coordinates(atlas,uv[:,::-1].T*size-.5,order=1)
            assert np.mean(weights>.99)>.991,(code,weights.min())
    if code=='TK':
        sky=np.zeros_like(atlas)
        sky[j,i]=volume[:,2,0,3]/255.
        assert np.median(sky[y[4540:5140],x[4540:5140]])<.1
        assert np.median(sky[y[:3000],x[:3000]])>.33
    print(f'{code}    {count:5d} probes   {np.mean(cover>.99):.4%} centreline covered    {len(raw)/2**20:.3f} MiB')
    assert np.mean(cover>.99)>.991
    return count,len(raw)

def frames(group):
    found=0
    for path in sorted(group.glob('*-Full.png')):
        def read(label):
            with Image.open(group/(path.stem[:-4]+label+'.png')) as file:
                return np.asarray(file,dtype='f')[:,:,:3]
        all_light=read('Full')
        baseline=read('Dome')
        repeat=read('Repeat')
        changed=np.abs(all_light-baseline)
        drift=np.abs(all_light-repeat)
        print(f"{path.stem} mean {changed.mean():.5f} codes   p95 {np.percentile(changed,95):.1f}   repeat peak {drift.max():.1f}")
        assert np.max(changed)>2 and np.mean(changed)>.03
        assert np.max(drift)<2 and np.mean(drift)<.001
        found+=1
    assert found==5

if __name__=='__main__':
    # Verify every route against its bytes, while counting physical atlases once.
    coverage={c:field(c) for c in sites}
    totals=np.array([coverage[c] for c in light_sites(sites)])
    n,b=totals.sum(axis=0)
    print(len(totals),'venues',n,'probes',round(b/2**20,3),'MiB')
    if len(sys.argv)>1:frames(Path(sys.argv[1]))
