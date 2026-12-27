"""Register eight matched wet-night replays by their actual vehicle transforms.

-simSuite raintrace at 1920 x 1080 SDR emits 24 consecutive 60 Hz frames
per pass. A caster independent from Unity intersects the fitted Blender
shell and its virtual image. Keep only points inside the relevant material.
Report the departure from linear change between each pair of neighbours.
Real changes in lamps, wet grain and parallax are part of that signal.
A component's additional temporal variation is measured on the matched
difference from Base, with Repeat indicating the measurement floor.

For this Tokyo replay the first ten frames include a bright transverse
bridge joint travelling through the virtual image. Keep the full sample,
and report stationary-car virtual-image statistics again after the joint.
The separate half-float plane is the actual planar camera before mip
selection, road distortion, tone mapping and TAA. It is expressed in
log2 luminance and must not be compared directly to 8-bit display codes.
"""
import argparse
from pathlib import Path
import numpy as np
from scipy import ndimage as ndi
from PIL import Image
from CoachOutline import load,rtcore_scene,TriangleMesh
from Rolling import records,write


passes='Base Probe Floor Rays Hardware Veil Race Repeat'.split()
channels=np.float32([.2126,.7152,.0722])
labels=('Outside','Other','Paint','Glass','Lamps','Metal','Carbon','Wheel')


def scene():
    # Original factory, no optional aero, as loaded by RainTraceChecks.
    classes={b'Paint':2,b'Factory':2,b'Glass':3,b'Brake':4,b'ClearRed':4,
             b'StopBar':4,b'TailClear':4,b'Metal':5,b'Carbon':6,b'FactoryBase':6}
    faces=[];code=[]
    for ob,kind,pivot,v,indices in load('R35',''):
        kind=kind.split(b'@')[0]
        if ob in (b'Roundel',b'Spoiler',b'Blade',b'Splitter') or kind in (b'SweepA',b'SweepB'):continue
        cat=7 if ob.startswith(b'OEM') else classes.get(kind,1)
        faces.append(v['p'][indices.reshape(-1,3)]+np.float32(pivot))
        code.append(np.full(len(indices)//3,cat,'u1'))
    geo=rtcore_scene.EmbreeScene()
    mesh=TriangleMesh(geo,np.ascontiguousarray(np.concatenate(faces),'f'))
    return geo,mesh,np.concatenate(code)


def matrix(row,key):
    return np.array([row[key+str(i)] for i in range(16)],float).reshape(4,4)[[0,1,3]]


def rect(row):
    return [int(row[k]) for k in ('x','y','w','h','screen_w','screen_h')]


def samples(geo,row,layer):
    scene,mesh,materials=geo
    x,y,w,h,sw,sh=rect(row)
    # Divide by the clip W row, independent of near and far planes.
    vp=matrix(row,layer)
    inverse=np.linalg.inv(vp[:,:3])
    eye=-inverse@vp[:,3]
    ndc=np.empty((h,w,3),'f')
    ndc[:,:,0]=(np.arange(w)+x+.5)*2/sw-1
    ndc[:,:,1]=(np.arange(h)[:,None]+y+.5)*2/sh-1
    ndc[:,:,2]=1
    d=np.ascontiguousarray(ndc.reshape(-1,3)@inverse.T,'f')
    o=np.broadcast_to(eye,d.shape).astype('f').copy()
    shot=scene.run(o,d,output=1)
    ids=shot['primID']
    hit=ids>=0
    mask=np.zeros(len(ids),'u1')
    mask[hit]=materials[ids[hit]]
    depth=np.zeros(len(ids),'f')
    depth[hit]=shot['tfar'][hit]
    points=o+depth[:,None]*d
    return mask.reshape(h,w),points.reshape(h,w,3)


def register(points,rows,layer):
    x,y,w,h,sw,sh=rect(rows[0])
    frames=[]
    for row in rows:
        m=matrix(row,layer)
        p=points@m[:,:3].T+m[:,3]
        assert p[:,2].min()>.1
        uv=(p[:,:2]/p[:,2:]+1)*[sw*.5,sh*.5]-.5-[x,y]
        frames.append(uv[:,::-1].T)
    return np.array(frames,'f')


def material_rows(geo,rows):
    ref=rows[len(rows)//2]
    direct,body=samples(geo,ref,'body')
    mirror,ground=samples(geo,ref,'wet')
    h,w=direct.shape
    # Retain the interior of each material. Rotating wheels, the fitted
    # wheel arch and their contact edges are deliberately not scored.
    no_tyre=~ndi.maximum_filter(direct==7,25)
    clear=~ndi.maximum_filter(direct!=0,19)
    for k in range(2,7):
        region=ndi.minimum_filter(direct==k,5)&no_tyre
        if region.sum()>100:
            yield labels[k],register(body[region],rows,'body')
    virtual=ndi.minimum_filter(mirror>0,19)&clear&~ndi.maximum_filter(mirror==7,27)
    yy,xx=np.indices((h,w))
    virtual&=(xx>14)&(xx<w-15)&(yy>14)&(yy<h-15)
    for name,region in [('Wet',virtual),('WetPaint',virtual&ndi.minimum_filter(mirror==2,7)),
                        ('WetLamps',virtual&ndi.minimum_filter(mirror==4,5))]:
        if region.sum()>100:
            uv=register(ground[region],rows,'wet')
            keep=((uv[:,0]>=2)&(uv[:,0]<h-3)&(uv[:,1]>=2)&(uv[:,1]<w-3)).all(0)
            yield name,uv[:,:,keep]


def analyse(signal,control):
    def rms(x):return float(np.sqrt(np.mean(x*x,dtype=np.float64)))
    def midpoint(x):return x[1:-1]-.5*(x[2:]+x[:-2])
    delta=midpoint(signal)
    residual=signal-control
    paired=midpoint(residual)
    # A spike must change in opposite directions on the two sides.
    # One-way movement across an edge cannot trigger this detector.
    step=np.diff(signal,axis=0)
    reversals=(step[1:]*step[:-1]<0)&(np.minimum(abs(step[1:]),abs(step[:-1]))>=12)
    alternating=(residual[1::2]-residual[::2]).mean(axis=0)*.5
    values=dict(mean=signal.mean(),step_rms=rms(step),mid_rms=rms(delta),
                mid_p99=np.percentile(abs(delta),99),reverse_pct=reversals.mean()*100,
                change_rms=rms(residual),paired_mid_rms=rms(paired),
                paired_p99=np.percentile(abs(paired),99),alternating_rms=rms(alternating))
    return {k:round(float(v),5) for k,v in values.items()}


def read(path,row):
    with Image.open(path/f"{row['pass']}-{int(row['frame']):02}.png") as im:
        picture=np.asarray(im.convert('RGB'))[::-1]
    return picture


def plane_codes(path,row):
    w,h=int(row['mirror_w']),int(row['mirror_h'])
    q=np.fromfile(path/('Base-%02d.half'%int(row['frame'])),'<f2').reshape(h*3//4,w//2,4)
    y=q[:,:,:3].astype('f')@channels
    assert np.isfinite(y).all()
    return np.log2(.0001+np.maximum(0,y))


def planes(path,rows,areas):
    x,y,w,h,sw,sh=rect(rows[0])
    mw,mh=int(rows[0]['mirror_w']),int(rows[0]['mirror_h'])
    plane=np.array([plane_codes(path,row) for row in rows])
    for name in ('Wet','WetPaint','WetLamps'):
        if name not in areas:continue
        uv=areas[name].copy()
        uv[:,0]=(uv[:,0]+y+.5)*mh/sh-.5
        uv[:,1]=(uv[:,1]+x+.5)*mw/sw-.5-mw//4
        valid=np.all((uv[:,0]>=1)&(uv[:,0]<plane.shape[1]-2)&(uv[:,1]>=1)&(uv[:,1]<plane.shape[2]-2),0)
        samples=np.array([ndi.map_coordinates(image,pt[:,valid],order=1) for image,pt in zip(plane,uv)])
        values=analyse(samples,samples)
        print('linear plane log2',name,int(valid.sum()),values['mean'],values['mid_rms'],values['mid_p99'])


def verify(rows):
    baseline=rows['Base']
    assert len(baseline)==24
    for name,run in rows.items():
        assert [int(r['frame']) for r in run]==list(range(1,25)),name
        for r,b in zip(run,baseline):
            for key in ('station','hour','time','speed_kmh','night','rain','film','sun','sky'):
                assert abs(float(r[key])-float(b[key]))<.0001,(name,key,r[key],b[key])
            assert int(r['plane'])==(name!='Floor')
            if name=='Rays':assert int(r['ray_cars'])==0
            if name=='Probe':assert int(r['faces'])==63
            else:assert int(r['faces'])==int(b['faces']),(name,r['faces'],b['faces'])
            for layer in ('body','wet'):
                if layer=='wet' and name=='Floor':continue
                assert abs(matrix(r,layer)-matrix(b,layer)).max()<.001,(name,layer)
    return baseline


def overlay(path,base,areas,out):
    pic=read(path,base[12]).copy()
    for (_,coords),rgb in zip(areas.items(),[(26,198,224),(79,221,122),(255,156,70),(168,70,253),
                                              (200,155,79),(55,101,231),(52,130,153),(202,58,204)]):
        j,i=coords[12].round().astype(int)
        pic[j,i]=np.round(.52*pic[j,i]+.48*np.array(rgb))
    Image.fromarray(pic[::-1]).save(out)


def process(path,out,plot,check):
    table=records(path,'raintrace.csv')
    rows={key:[q for q in table if q['pass']==key] for key in passes}
    base=verify(rows)
    geo=scene()
    areas=dict(material_rows(geo,base))
    print('time',base[0]['time'],base[-1]['time'],'km/h',base[0]['speed_kmh'],base[-1]['speed_kmh'],
          'probe',sorted({r['faces'] for r in base}),'native',base[0]['native'])
    for key,coords in areas.items():
        print(key,coords.shape[-1],'points, max projected motion %.4f px'%np.ptp(coords,axis=0).max())
    assert all(k in areas for k in ('Paint','Glass','Lamps','Wet'))
    if plot:overlay(path,base,areas,plot)
    planes(path,base,areas)
    result=[];control={}
    for name,run in rows.items():
        series={key:[] for key in areas}
        for j,r in enumerate(run):
            image=read(path,r)@channels
            for key,coords in areas.items():
                series[key].append(ndi.map_coordinates(image,coords[j],order=1))
        for key,values in series.items():
            samples=np.stack(values)
            if name=='Base':control[key]=samples
            item=dict(take=name,region=key,pixels=samples.shape[-1],frames=len(samples))
            item.update(analyse(samples,control[key]))
            result.append(item)
            print(name,key,item['mid_rms'],item['paired_mid_rms'],item['reverse_pct'])
            if key.startswith('Wet') and abs(float(base[0]['time'])-8.71666)<.0001:
                subset=dict(take=name,region=key+'AfterJoint',pixels=samples.shape[-1],frames=len(samples)-10)
                subset.update(analyse(samples[10:],control[key][10:]))
                result.append(subset)
    if check:
        # These are repeatability and path-selection checks. A changing
        # headlamp or lane marking is not itself a temporal failure.
        assert len(table)==len(passes)*24
        assert all(float(q['speed_kmh'])>70 and float(q['night'])>.9 and
                   float(q['film'])>.65 and int(q['ray_cars'])>0 for q in base)
        assert all(np.ptp(areas[k],axis=0).max()<.24 for k in ('Paint','Glass','Lamps'))
        assert all(q['paired_mid_rms']<.1 for q in result if q['take']=='Repeat')
    write(out,result)


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('capture',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--overlay',type=Path)
    ap.add_argument('--check',action='store_true')
    args=ap.parse_args()
    process(args.capture,args.out,args.overlay,args.check)
