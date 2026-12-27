"""Phillip Island. Vicmap Elevation DEM 10m © State of Victoria,
CC BY 4.0. Resampled to a local tangent plane and used as a road datum.
Read ArcGIS elevation tiles with Esri LERC installed in .work/demreader.
Only the three sampled regional height grids are required to build the
venue. All samples are heights in metres, without a vertical offset.
"""
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from scipy.ndimage import map_coordinates, distance_transform_edt
from pyproj import Transformer
from pathlib import Path
import subprocess
from europe_data import origin
web='https://tiles-ap1.arcgis.com/P744lA0wf4LlBZ84/arcgis/rest/services/Vicmap_10m_DEM/ImageServer'
cache=Path('.work/ref')
decoder="""
const lerc=require('lerc');
const fs=require('node:fs');
lerc.load().then(()=>{
    for (const file of process.argv.slice(1)){
        const job=lerc.decode(fs.readFileSync(file));
        if (job.width!==257 || job.height!==257)throw Error("tile shape");
        const dem=new Float32Array(job.pixels[0]);
        if(job.mask)for(let i=0;i<dem.length;i++)if(!job.mask[i])dem[i]=NaN;
        fs.writeFileSync(file+'.raw',Buffer.from(dem.buffer));
    }
});
"""

def grid(code,radius,delta,z):
    x,y=origin[code]
    crs=f'+proj=aeqd +lat_0={y} +lon_0={x} +datum=WGS84 +units=m'
    tr=Transformer.from_crs(crs,3857,always_xy=True)
    q=np.arange(-radius,radius+delta,delta)
    p=np.asarray(np.meshgrid(q,q)).reshape(2,-1)
    E,N=tr.transform(*p)
    uv=(.5+np.array([E,-N])/40075016.68557849)*2**z
    low=np.floor(uv.min(axis=1)).astype(int)
    high=np.floor(uv.max(axis=1)).astype(int)+1
    def fetch(xy):
        i,j=xy
        fn=cache/f'VIC-{z}-{i}-{j}.lerc'
        if not fn.is_file():
            r=subprocess.run(['curl','--retry','1','--max-time','28','--fail','--silent','--location',f'{web}/tile/{z}/{j}/{i}','-o',str(fn)])
            if r.returncode or not fn.is_file():return None
        if not fn.read_bytes()[:10].startswith((b'CntZImage',b'Lerc2')):return None
        return i,j,fn
    with ThreadPoolExecutor(3) as pool:
        source=list(pool.map(fetch,[(i,j) for j in range(low[1],high[1]) for i in range(low[0],high[0])]))
    ok=[f for f in source if f]
    if not ok:raise ValueError('No sampled heights')
    subprocess.run(['node','-e',decoder,*[str(k[2].resolve())for k in ok]],cwd='.work/demreader',check=True)
    dem=np.full(tuple((high-low)[::-1]*256+1),np.nan,dtype=np.float32)
    for i,j,fn in ok:
        raw=Path(str(fn)+'.raw')
        d=np.fromfile(raw,'<f4').reshape(257,257)
        X,Y=(np.array([i,j])-low)*256
        h=dem[Y:Y+257,X:X+257]
        good=np.isfinite(d)&(d> -10)&(d<1000)
        h[good]=d[good]
        raw.unlink()
    # Keep open sea at datum. Fill isolated single-sample voids at the coast.
    miss=~np.isfinite(dem)
    if miss.any():
        dist,b=distance_transform_edt(miss,return_indices=True)
        dem[miss]=np.where(dist[miss]<2.,dem[tuple(b[:,miss])],0.)
    pos=map_coordinates(dem,((uv-low[:,None])*256)[::-1],order=1,mode='nearest')
    print(code,z,len(ok),'tiles',len(source)-len(ok),'empty',round(float(pos.min()),2),round(float(pos.max()),2),flush=True)
    np.savez_compressed('SourceArt/Survey/'+code+str(z)+'.npz',e=np.round(pos*16).astype('<i2').reshape(len(q),-1),x=q)
if __name__=='__main__':
    for r,step,z in ((1584,6,14),(5056,32,12),(24576,128,10)):grid('PI',r,step,z)
