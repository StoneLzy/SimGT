"""Compare two lensfleet captures on the car body at seven metres.

Use the matched running-light pass of the original and traffic roles.
The viewing camera is rigidly attached to the sprung frame. Intersect
the full vehicle from its recorded field of view, retaining an interior
margin to avoid lamp and trim boundaries. Exclude the wheels and their
immediate surroundings. The output describes a change of rendered SDR
brightness, including the environment, not an isolated light transport.
"""
import argparse,re
from pathlib import Path
import numpy as np
from scipy import ndimage as ndi
from LensFleet import load as pixels
from LensGeometry import names,root,load,front,rear,makeScene,lift
from Rolling import records,write


def bumpers():
    folder=root/'Assets/Scripts/Simulation'
    models=(folder/'Garage.cs').read_text()+'\n'+(folder/'MotorPool.cs').read_text()
    result={}
    for name,values in re.findall(r'new Model\("([^"]+)"[^\n]+\n(.*)',models):
        spec=[float(x.strip().replace('f','')) for x in values.strip().strip(',').split(',')]
        result[name]=(spec[13]-spec[3],spec[13])
    assert set(result)==set(names)
    return result


def geometry(name):
    faces=[];labels=[]
    angle=np.deg2rad(-lift[names.index(name)])
    c,s=np.cos(angle),np.sin(angle)
    for ob,surface,origin,v,ix in load(name,''):
        m=surface.split(b'@')[0]
        if ob in (b'Roundel',b'Spoiler',b'Blade',b'Splitter') or ob.startswith(b'Hardtop '):continue
        if m in (b'SweepA',b'SweepB'):continue
        if ob.startswith(b'OEM'):g=7
        elif m in (b'Paint',b'Wrap',b'Factory'):g=2
        elif m==b'Glass':g=3
        elif m in (b'Carbon',b'FactoryBase',b'Trim',b'Bottom'):g=6
        elif m in (b'Metal',b'Exhaust',b'Tool'):g=5
        else:g=1
        p=v['p']
        if ob.startswith(b'Lift'):p=p@np.float32([[1,0,0],[0,c,s],[0,-s,c]])
        faces.append(p[ix.reshape(-1,3)]+np.float32(origin))
        labels.append(np.full(len(ix)//3,g,'u1'))
    return makeScene(np.concatenate(faces)),np.concatenate(labels)


def camera(ends,row,shape):
    width,height=shape[1],shape[0]
    head=row['face']=='Head'
    origin=np.float64([0,.714,ends[int(head)]])
    eye=origin+np.array([float(row['side']),.57,7 if head else -7])
    def unit(x):return x/np.linalg.norm(x)
    fwd=unit(origin-eye)
    right=unit(np.cross([0.,1.,0.],fwd))
    up=np.cross(fwd,right)
    v,u=np.indices((height,width),dtype='f')+.5
    focal=float(row['ppm'])*7
    d=fwd+np.outer((u-width*.5).ravel()/focal,right)+np.outer((v-height*.5).ravel()/focal,up)
    o=np.broadcast_to(eye,d.shape).astype('f').copy()
    def screen(q):
        p=q-eye
        return np.array([np.dot(p,right),np.dot(p,up)])*focal/np.dot(p,fwd)+np.array([width,height])*.5
    expected=(front if head else rear)[names.index(row['model'])]
    error=[]
    for j,sign in enumerate((-1,1)):
        point=screen(expected*[sign,1,1])
        actual=[float(row['x'+str(j)]),float(row['y'+str(j)])]
        error.append(np.max(abs(point-actual)))
    return o,np.ascontiguousarray(d,'f'),max(error)


def masks(ends,geo,row,shape):
    o,d,error=camera(ends,row,shape)
    mesh,labels=geo
    hit=mesh[0].run(o,d,output=1)
    seen=hit['primID']>=0
    p=o+d*np.where(seen,hit['tfar'],0.)[:,None]
    m=np.where(seen,labels[hit['primID']],0).reshape(shape)
    x,y,z=p.reshape(*shape,3).transpose(2,0,1)
    no_wheel=~ndi.maximum_filter(m==7,11)
    def inner(k):return ndi.minimum_filter(m==k,7)&no_wheel
    paint=inner(2)
    return dict(upper=paint&(y>1.04),middle=paint&(y>=.68)&(y<=1.04),
                lower=paint&(y<.68)&(abs(x)<.76),flank=paint&(y<.68)&(abs(x)>=.76),
                metal=inner(5),trim=inner(6),glass=inner(3)),error


def table(folder):
    return {r['file']:r for r in records(folder,'lenses.csv')
            if r['state']=='1' and r['metres']=='7'}


def compare(old,new):
    views=table(old);paired=table(new)
    assert set(views)==set(paired) and len(views)==96
    ends=bumpers()
    for name in sorted({r['model'] for r in views.values()}):
        geo=geometry(name)
        cache={}
        for row in (r for r in views.values() if r['model']==name):
            other=paired[row['file']]
            for key in ('x0','x1','y0','y1','side','ppm','beam','brake','water','time','source_gain','bands'):
                assert abs(float(row[key])-float(other[key]))<.02,(name,key,row[key],other[key])
            a=pixels(old,row);b=pixels(new,other)
            face=row['face']
            if face not in cache:cache[face]=masks(ends[name],geo,row,a.shape[:2])
            regions,error=cache[face]
            for region,use in regions.items():
                n=int(use.sum())
                if n<30:continue
                x=a[use]@np.float32([.2126,.7152,.0722])
                y=b[use]@np.float32([.2126,.7152,.0722])
                diff=y-x
                values=dict(old=x.mean(),new=y.mean(),change=diff.mean(),p01=np.percentile(diff,1),
                            p99=np.percentile(diff,99),rms=np.sqrt(np.mean(diff**2)),
                            old_dark=(x<12).mean(),new_dark=(y<12).mean(),
                            old_hot=(x>246).mean(),new_hot=(y>246).mean())
                yield dict(model=name,sky=row['sky'],role=row['role'],face=face,region=region,
                           pixels=n,projection_px=round(float(error),4),
                           **{k:round(float(v),5) for k,v in values.items()})


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('old',type=Path)
    ap.add_argument('new',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--check',action='store_true')
    args=ap.parse_args()
    rows=list(compare(args.old,args.new))
    if args.out:write(args.out,rows)
    print('projection',max(r['projection_px'] for r in rows))
    for role in ('Own','Other'):
        for name in ('upper','middle','lower','flank','metal','trim','glass'):
            group=[r for r in rows if r['role']==role and r['region']==name]
            n=[r['pixels'] for r in group]
            means=[np.average([r[k] for r in group],weights=n)
                   for k in ('old','new','change','rms','old_dark','new_dark','old_hot','new_hot')]
            print(role,name,sum(n),*(round(float(x),4) for x in means))
    if args.check:
        assert len({r['model'] for r in rows})==12
        assert max(r['projection_px'] for r in rows)<.1

