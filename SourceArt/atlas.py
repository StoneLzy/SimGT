"""Cartographic data textures for the World Circuits menu.
Public-domain Natural Earth v5 vectors and 3.2.0 shaded relief. No network
or map service at runtime. RGB = coastal coverage, relief, coastal falloff.
A = stylised population lights, not a satellite observation.
"""
from pathlib import Path
from urllib.request import urlopen
from zipfile import ZipFile
from hashlib import sha256
import shapefile
import numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage as nd

ROOT=Path(__file__).resolve().parents[1]
CACHE=ROOT/'.work/qa/atlas'
ASSETS=ROOT/'Assets/Resources/Radiance'
FILES={
 'detailland':('10m_physical/ne_10m_land','e547d749445eaa0964aba76738090ec88f5e63c4585122170f98c67a7ea922dc'),
 'detaillakes':('10m_physical/ne_10m_lakes','0803a06f9c3cb4671d89b68c48b142aad9366ba40f665245e12a913fbc61722a'),
 'relief':('50m_raster/SR_50M','ff810f5f2747463fd8ffa612b23e5f5e5d593a345218976872b6749610976ab7'),
 'land':('50m_physical/ne_50m_land','0b8e670cf80dce9cbebe2a193bc44ba5602758c22e1fa603980553646d7ff162'),
 'lakes':('50m_physical/ne_50m_lakes','f28d42c286d96b57a17aac2cbeb432f8c65532c20063495711fbc64e24666df3'),
 'cities':('10m_cultural/ne_10m_populated_places_simple','2963ee08f7743f13f37d5243acd77a2f7a510e26a36c7e04b920f1b381f2b251')
}
def source(key):
    remote,check=FILES[key]
    local=CACHE/(key+'.zip')
    if not local.is_file():
        CACHE.mkdir(parents=True,exist_ok=True)
        payload=urlopen('https://naturalearth.s3.amazonaws.com/'+remote+'.zip',timeout=90).read()
        assert sha256(payload).hexdigest()==check
        local.write_bytes(payload)
    if sha256(local.read_bytes()).hexdigest()!=check:raise ValueError('Unexpected source revision: '+key)
    return str(local)
def geometry(detail=False):
    payload=[]
    for kind in ['land','lakes']:
        with shapefile.Reader(source(("detail" if detail else "")+kind)) as file:
            polys=[]
            for sh in file.iterShapes():
                pt=np.asarray(sh.points,dtype=float)
                br=[*sh.parts,len(pt)]
                for i,j in zip(br[:-1],br[1:]):
                    p=pt[i:j]
                    area=np.sum(p[1:,0]*p[:-1,1]-p[1:,1]*p[:-1,0])
                    if abs(area)<.0002:continue
                    polys.append((abs(area),p,p.min(axis=0),p.max(axis=0),int((area>0)==(kind=='land'))))
            payload+=sorted(polys,key=lambda x:-x[0])
    return payload
def regional(cx,cy,span,w):
    # Terrain Tiles / Mapzen Terrarium data, credits in Docs/Sources.md.
    # Assemble one continuous height field before taking any derivatives.
    import subprocess
    from concurrent.futures import ThreadPoolExecutor
    def merc(yy):return (1-np.arcsinh(np.tan(np.deg2rad(yy)))/np.pi)*64
    x=(cx+np.linspace(-.5,.5,w)*span+180)/360*128
    y=merc(cy+np.linspace(.5,-.5,w)*span)
    x0=int(x[0]);y0=int(y[0]);x1=int(x[-1])+1;y1=int(y[-1])+1
    grid=np.zeros(((y1-y0)*256,(x1-x0)*256),np.float32)
    def load(ij):
        i,j=ij
        loc=CACHE/f'elev7-{i}-{j}.png'
        if not loc.exists():
            subprocess.run(['curl','-fsSL','--retry','2','--max-time','35',
                f'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/7/{i}/{j}.png','-o',str(loc)],check=True)
        data=np.array(Image.open(loc),dtype=np.float32)
        a=(i-x0)*256;b=(j-y0)*256
        grid[b:b+256,a:a+256]=data[:,:,0]*256+data[:,:,1]+data[:,:,2]/256-32768
    with ThreadPoolExecutor(max_workers=3) as executor:
        list(executor.map(load,[(i,j) for j in range(y0,y1) for i in range(x0,x1)]))
    yy,xx=np.meshgrid((y-y0)*256-.5,(x-x0)*256-.5,indexing='ij')
    z=nd.map_coordinates(grid,[yy,xx],order=3,mode='nearest')
    scale=span*111200/w
    north,east=np.gradient(nd.gaussian_filter(z,.65),scale,scale*np.cos(np.deg2rad(cy)))
    slope=.82*east+.66*north
    return np.clip(119+78*np.tanh(slope*4.7)+np.clip(z/100,0,28),0,255)
def crop(cx,cy,span,w,h):
    ppd=w/span
    corner=np.array([cx-span/2,cy+h/(2*ppd)])
    end=corner+np.array([span,-h/ppd])
    coverage=Image.new('L',(2*w,2*h))
    ink=ImageDraw.Draw(coverage)
    for area,p,lo,hi,draw in shapes:
        if hi[0]<corner[0] or lo[0]>end[0] or hi[1]<end[1] or lo[1]>corner[1]:continue
        coords=(p-corner)*[2*ppd,-2*ppd]
        ink.polygon(list(map(tuple,coords)),fill=255*draw)
    mask=np.asarray(coverage.resize((w,h),Image.Resampling.LANCZOS))
    coast=mask>127
    d=nd.distance_transform_edt(coast)+nd.distance_transform_edt(~coast)
    shore=np.exp(np.maximum(-45,-(d-1)/max(2.8,ppd*(.108 if w==h else .57))))
    relief=terrain.resize((w,h),Image.Resampling.LANCZOS,box=(
        max(0,30*(corner[0]+180)),max(0,30*(90-corner[1])),
        min(10800,30*(end[0]+180)),min(5400,30*(90-end[1]))))
    z=np.clip(126+(np.asarray(relief).astype(float)-206)*2.67,0,255)
    if w==h:z=regional(cx,cy,span,w)
    rng=np.random.default_rng(3341)
    lights=np.zeros((h,w),np.float32)
    for lon,lat,pop in towns:
        x,y=(np.array([lon,lat])-corner)*[ppd,-ppd]
        if not 0<=x<w or not 0<=y<h:continue
        intensity=np.clip((np.log10(max(1,pop))-3.1)/4.2,.065,1)
        width=max(1.25,.039*ppd)
        n=max(4,int(41*intensity**1.9*width))
        xy=rng.standard_t(3,(2,n))*(.61+2.8*intensity**2)*width
        x=np.clip(np.rint(xy[0]+x).astype(int),0,w-1)
        y=np.clip(np.rint(xy[1]+y).astype(int),0,h-1)
        np.add.at(lights,(y,x),rng.uniform(.2,1.5,n)*intensity)
    glint=nd.gaussian_filter(lights,.52)*1.53+nd.gaussian_filter(lights,2.7)*.89+nd.gaussian_filter(lights,6.3)*.8
    light=(1-np.exp(-2.4*glint))*(mask/255.)
    return Image.fromarray(np.stack([mask,z,shore*255,light*255],axis=-1).astype('uint8'))
if __name__=='__main__':
    shapes=geometry()
    with shapefile.Reader(source('cities')) as file: towns=[(r.longitude,r.latitude,r.pop_max) for r in file.iterRecords()]
    with ZipFile(source('relief')) as archive:terrain=Image.open(archive.open('SR_50M.tif'));terrain.load()
    crop(0,0,360,4096,2048).save(ASSETS/'WorldRelief.png')
    shapes=geometry(True)
    grid=Image.new('RGBA',(3072,1536))
    for i,(x,y,span) in enumerate([(138,35.6,14),(10.4,45,15)]):
        grid.paste(crop(x,y,span,1536,1536),(1536*i,0))
    grid.save(ASSETS/'CoastalRelief.png')
