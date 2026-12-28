"""Measure the resolved image of each real left and right source in -simSuite beamorigin.

Run python Tests/LampAir.py <suite directory> [--out lights.csv]. Every
photometric delta is On-minus-Off at the same race clock. Opposing traffic,
road material, spray, weather, tone curve and AA are present on both plates.
Point the same tool at -simSuite beamload to read paired timing data.
"""
import argparse
import csv
from pathlib import Path
import numpy as np
from PIL import Image

def plate(path):
    return np.asarray(Image.open(path).convert('L'),dtype=np.float32)

def roi(frame,x,y,r):
    h,w=frame.shape
    x,y=int(x+.5),int(y+.5)
    if x<0 or y<0 or x>=w or y>=h:return np.zeros((1,1))
    return frame[max(0,y-r):y+r+1,max(0,x-r):x+r+1]

def sheet(folder,dest):
    """Same sensor crop and resampling in both columns. No exposure edits."""
    rows=[('Storm-Long',(68,42,1518,983)),('Storm-Quarter',(8,342,926,764)),
          ('Storm-Forward',(302,225,1532,798))]
    width=720
    heights=[round((b-t)*width/(r-l)) for _,(l,t,r,b) in rows]
    out=Image.new('RGB',(2*width+4,sum(heights)+8),'#0b1017')
    y=0
    for (name,box),height in zip(rows,heights):
        for x,suffix in [(0,'Off'),(width+4,'On')]:
            with Image.open(folder/f'{name}-{suffix}.png') as frame:
                assert frame.size==(1920,1080), 'The paired crops use 1080p captures'
                tile=frame.convert('RGB').crop(box).resize((width,height),Image.Resampling.LANCZOS)
                out.paste(tile,(x,y))
        y+=height+4
    out.save(dest,quality=93,method=6)

def envelope(shape,shot,ports,bounds):
    """CPU silhouette of each independent, finite optical volume.

    Clip the twelve frustum edges in camera space before the perspective
    divide. A close camera can see a shaft with either end behind the eye.
    The measured image is deliberately not used to choose the mask.
    """
    from PIL import ImageDraw,ImageFilter
    from scipy.spatial import ConvexHull
    h,w=shape
    image=Image.new('L',(w,h))
    draw=ImageDraw.Draw(image)
    for lamp in ports:
        if lamp['shot']!=shot or float(lamp['viewCos'])<-.22 or float(lamp['power'])<=0:continue
        group=bounds[shot,lamp['slot'],lamp['side']]
        assert len(group)==8
        q=np.array([group[i] for i in range(8)])
        q[:,:2]*=q[:,2:]
        near=.2
        points=list(q[q[:,2]>=near])
        for j,a in enumerate(q):
            for bit in (1,2,4):
                if j&bit:continue
                b=q[j|bit]
                if (a[2]>=near)!=(b[2]>=near):
                    points.append(a+(b-a)*((near-a[2])/(b[2]-a[2])))
        if not points:continue
        points=np.asarray(points)
        xy=points[:,:2]/points[:,2:]
        hull=ConvexHull(xy)
        draw.polygon([tuple(pt) for pt in xy[hull.vertices]],fill=255)
    # Include AA around the analytically projected edge.
    return np.asarray(image.filter(ImageFilter.MaxFilter(7)))>0

def check(folder,strict=False):
    rows=list(csv.DictReader((folder/'lamp-ports.csv').open()))
    bounds={}
    if (folder/'lamp-bounds.csv').is_file():
        with (folder/'lamp-bounds.csv').open() as stream:
            for r in csv.DictReader(stream):
                key=r['shot'],r['slot'],r['side']
                bounds.setdefault(key,{})[int(r['corner'])]=tuple(float(r[k]) for k in ('px','py','depth'))
    result=[]
    for shot in dict.fromkeys(r['shot'] for r in rows):
        on,off,again=[folder/f'{shot}-{mode}.png' for mode in ('On','Off','Again')]
        if not (on.exists() and off.exists()):continue
        y=plate(on)
        d=y-plate(off)
        control=np.abs(y-plate(again)) if again.exists() else None
        if strict:
            if shot.startswith(('Day-','Sunset-')):
                if bounds:
                    inside=envelope(y.shape,shot,rows,bounds)
                    ambient=np.abs(d[~inside])
                    # Where the eye lies inside the cone, the volume can
                    # legitimately fill the frame. Still reject broad haze.
                    if ambient.size>d.size*.01:
                        assert ambient.mean()<.18,(shot,'outside beam',ambient.mean())
                    assert np.mean(d>=4)<.20,(shot,'broad dry haze')
                    assert not np.any((y>=251)&(d>=4)),(shot,'clipped by beam')
                if shot.endswith('-Chase') or not bounds:
                    assert np.abs(d).mean()<.18,(shot,'dry air behind car')
            if shot in ('Storm-Axle','Storm-Near','Storm-Chase'):
                assert np.abs(d).mean()<.42, (shot,'rear haze')
            if shot in ('Storm-Long','Storm-Quarter','Storm-Chase'):
                assert control is not None and control.mean()<.07, (shot,'repeat')
        n=np.count_nonzero(d>=4)
        changed=100*n/d.size
        print(f'{shot:17} mean {d.mean():6.3f}, max {d.max():3.0f}, changed >=4 {changed:5.2f}%, '
              f'overlap {np.count_nonzero((y>=251)&(d>=4))}',end='')
        if control is not None:print(f', repeat {control.mean():.5f} peak {control.max():.0f}',end='')
        print()
        for r in rows:
            if r['shot']!=shot or float(r['pz'])<=0 or float(r['power'])<=0:continue
            w,h=y.shape[1],y.shape[0]
            x0,y0=float(r['px']),float(r['py'])
            if not (0<=x0<w and 0<=y0<h):continue
            ppm=float(r['pixelsPerMetre'])
            mu=float(r['viewCos'])
            info=dict(shot=shot,slot=r['slot'],model=r['file'],side=r['side'],px=r['px'],py=r['py'],depth=r['pz'],cos=r['viewCos'])
            for tag,dist in [('p',0),('25',.25),('100',1),('250',2.5),('500',5)]:
                x,y1=(x0,y0) if tag=='p' else (float(r['x'+tag]),float(r['y'+tag]))
                radius=max(1,int(ppm*(.031+dist*.026)))
                info[f'surface_{tag}']=round(float(roi(y,x,y1,radius).mean()),2)
                info[f'add_{tag}']=round(float(roi(d,x,y1,radius).mean()),2)
            result.append(info)
            if mu>0 and r['slot']=='0' or shot=='Storm-Long' and mu>0:
                print(f"  #{r['slot']} {r['file']:10} {r['side']:>2} "
                      f"({x0:4.0f},{y0:4.0f})  core {info['surface_p']:5.1f}   "
                      +" ".join(f"{info['add_'+u]:5.1f}" for u in ('p','25','100','250','500')))
    if strict:
        apertures=[('Storm-Long','add_100',35),
                                 ('Storm-Quarter','add_25',12),
                                 ('Storm-Cross','add_25',10),
                                 ('Rain-Long','add_25',6)]
        if bounds:
            apertures.extend([('Day-Quarter','add_25',12),('Sunset-Quarter','add_25',10),
                              ('Day-Long','add_100',7),('Sunset-Long','add_100',7)])
        for name,key,minimum in apertures:
            pair=[r[key] for r in result if r['shot']==name and r['slot']=='0']
            assert len(pair)==2 and min(pair)>minimum,(name,key,pair)
        lamps=[r for r in result if r['shot']=='Storm-Long' and float(r['cos'])>.94]
        other=[r['add_100'] for r in lamps if r['slot']!='0' and r['surface_p']>173]
        hidden=[r['add_100'] for r in lamps if r['surface_p']<70]
        assert sum(v>14 for v in other)>=4, ('traffic',other)
        assert hidden and max(hidden)<6, ('occlusion',hidden)
        print('PASS left/right aperture, traffic, intervening body, clear sky and replay controls')
    return result

def cost(folder):
    """Pair real wall-time measurements by replay tick. Metal returns the GPU
    clock asynchronously, so expose that clock only as a run aggregate."""
    result=[]
    for view in ('Long','Chase','Front'):
        paths=sorted(folder.glob(view+'-?-*.csv'))
        assert len(paths)==4, (view,paths)
        on=np.array([p.stem.endswith('-On') for p in paths])
        assert on.sum()==2 and on[0]==on[3]
        samples=[list(csv.DictReader(p.open())) for p in paths]
        assert all(len(values)==96 for values in samples)
        field=lambda key:np.array([[float(s[key]) for s in values] for values in samples])
        for k in ('time_s','station_m'):
            assert np.ptp(field(k),axis=0).max()<.002, (view,k)
        frame=field('frame_ms')
        delta=(frame[on].mean(axis=0)-frame[~on].mean(axis=0))
        data={'view':view,'order':''.join('A' if x else 'B' for x in on),
              'paired_median_ms':round(float(np.median(delta)),3)}
        for key,mask in [('on',on),('off',~on)]:
            values=frame[mask]
            gpu=field('gpu_ms')[mask]
            for stat,value in [('fps',1000/values.mean()),('median',np.median(values)),
                               ('p95',np.quantile(values,.95)),('gpu',np.median(gpu)),
                               ('over25',int((values>25).sum()))]:
                data[key+'_'+stat]=round(float(value),3)
        print(data)
        result.append(data)
    return result

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('data',type=Path)
    parser.add_argument('--out',type=Path)
    parser.add_argument('--sheet',type=Path,help='save the paired 1080p crops to a WebP contact sheet')
    parser.add_argument('--check',action='store_true',help='verify the 1920 by 1080 reference sequence')
    a=parser.parse_args()
    rows=cost(a.data) if list(a.data.glob('Long-?-*.csv')) else check(a.data,a.check)
    if a.sheet:sheet(a.data,a.sheet)
    if rows and a.out:
        with a.out.open('w',newline='') as f:
            log=csv.DictWriter(f,fieldnames=list(rows[0]))
            log.writeheader()
            log.writerows(rows)
