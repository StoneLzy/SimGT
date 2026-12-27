from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import numpy as np, subprocess, json
from PIL import Image
from scipy.ndimage import map_coordinates
from pyproj import Transformer
from europe_data import origin
def elev(ps,z=15):
    X,Y=t.transform(*np.array(ps).T)
    scale=2**z
    u=np.array([X,-Y])/40075016.68557849*scale+scale*.5
    l=np.floor(u.min(axis=1)).astype(int); r=np.floor(u.max(axis=1)).astype(int)+1
    a=np.empty((r[1]-l[1],256,r[0]-l[0],256),dtype=np.float64)
    def get(ij):
        i,j=ij
        path=Path(f'.work/ref/tile-{z}-{i}-{j}.png')
        if not path.exists():
            subprocess.run(['curl','--max-time','29','--retry','2','-fsSL',f'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{i}/{j}.png','-o',str(path)],check=True)
        arr=np.array(Image.open(path),dtype=np.float64)
        a[j-l[1],:,i-l[0],:]=arr[:,:,0]*256+arr[:,:,1]+arr[:,:,2]/256-32768
    with ThreadPoolExecutor(max_workers=3) as ex:
        list(ex.map(get,[(i,j) for i in range(l[0],r[0]) for j in range(l[1],r[1])]))
    return map_coordinates(a.reshape((r-l)[::-1]*256),((u-l[:,None])*256-.5)[::-1],order=1,mode='nearest')


# Terrain tiles in local coordinates from public elevation grids. Grid metre
# spacing is not an accuracy guarantee. Source attribution in Docs/Sources.md.
def italy(pp,crs):
    import io,zipfile
    with zipfile.ZipFile('.work/ref/monzaTIN.zip') as z:
        name=next(n for n in z.namelist() if n.endswith('.tif'))
        img=Image.open(io.BytesIO(z.read(name)))
        x,y=Transformer.from_crs(crs,32632,always_xy=True).transform(*pp.T)
        a,b=img.tag_v2[33922][3:5]
        return map_coordinates(np.array(img),((b-y)/10-.5,(x-a)/10-.5),order=1,mode='nearest')
if __name__=='__main__':
 for code in origin:
    x,y=origin[code]
    crs=f'+proj=aeqd +lat_0={y} +lon_0={x} +datum=WGS84 +units=m'
    t=Transformer.from_crs(crs,'EPSG:3857',always_xy=True)
    for size,res,z in [(1792,8,14),(5056,24,12),(29700,120,10)]:
        dest=Path('SourceArt/Survey')/f'{code}{z}.npz'
        if dest.exists():continue
        xx=np.arange(-size,size+1,res)
        pp=np.array(np.meshgrid(xx,xx)).reshape(2,-1).T
        h=italy(pp,crs) if code=='MN' and z==14 else elev(pp,z)
        np.savez_compressed(dest,e=np.round(h*8).astype(np.int16).reshape(len(xx),-1),x=xx)
        print(code,z,h.min(),h.max(),flush=True)

