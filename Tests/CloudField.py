"""Trace optical thickness independently through the source density volumes.
Run .work/py Tests/CloudField.py .work/QA283/cloudfield1600
"""
from pathlib import Path
import argparse
import csv
from collections import defaultdict
import numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates

root=Path(__file__).resolve().parents[1]
src=root/'Assets/Resources/Radiance'
front=np.fromfile(src/'Front.bytes',np.uint8).reshape(1024,1024,4).transpose(2,0,1).astype(np.float32)/255
cloud=np.fromfile(src/'Vapour.bytes',np.uint8).reshape(128,128,128,4).transpose(3,0,1,2).astype(np.float32)/255


def sample(a,q,s=0):
    return [map_coordinates(layer,q,order=1,mode='grid-wrap',prefilter=False) for layer in a[s:]]


def smooth(lo,hi,q):
    a=np.clip((q-lo)/(hi-lo),0,1)
    return a*a*(3-2*a)


def march(row,ix,n=192):
    def get(*names):return [float(row[i]) for i in names]
    sx,sy,sz,wx,wz,low,thick=get('sx','sy','sz','wx','wz','low','thick')
    cx,cz,inv,alt,rain,amount=get('cx','cz','inv','alt','rain','amount')
    u=(ix+.5)/int(row['n'])-.5
    h=(np.arange(n)+.5)/n
    y=low+h*thick
    up=np.sqrt(sy*sy+.00112)
    dist=(y-alt)/up
    x=cx+u[:,0,None]/inv+wx+sx*dist
    z=cz+u[:,1,None]/inv+wz+sz*dist
    y=np.broadcast_to(y,x.shape)
    r,g,b,a=sample(front,np.stack((z,x))*1024/16800+511.5)
    j,k,l,_=sample(cloud,np.stack((y*.000236,(z+h*84)*.000208,(x+h*h*216)*.000208))*128-.5)
    m,o=sample(cloud,(np.stack((y,z,x))*3.913+193)*np.array([.000236,.000208,.000208])[:,None,None]*128-.5,2)
    grade=amount*.88+r*.92+b*.39-.681+.235*(g-.5)
    top=.466+.496*g-.104*rain+.106*(k-.5)
    base=.052+.159*a
    profile=smooth(base,base+.129,h)*(1.-smooth(top-.296,top,h))
    fill=np.clip((j+.27*k+.74*grade-1.012)*2.6,0,1)*profile
    erode=.136*(1-m)+.093*(1-o)+.106*(1-l)
    f=np.where(fill>.005,np.clip((fill-erode*(.681-.6*fill))*1.32,0,1),fill)
    depth=np.where(f>.004,f,0).mean(1)*thick/up
    return (1.-np.exp2(-np.minimum(24.,depth*(.0068+.0035*rain))))*smooth(.017,.193,sy)


def layers(folder):
    groups=defaultdict(list)
    rg=np.random.default_rng(182)
    with (folder/'layers.csv').open() as labels,(folder/'layers.dat').open('rb') as maps:
        for row in csv.DictReader(labels):
            side=int(row['n'])
            maps.seek(int(row['offset']))
            frame=np.fromfile(maps,'<f4',side*side).reshape(side,side)
            assert len(frame)>0 and np.isfinite(frame).all() and frame.min()>=0 and frame.max()<=1
            ix=rg.integers(0,side,(112,2))
            target=march(row,ix)
            result=frame[ix[:,1],ix[:,0]]
            key=(row['track'],row['sky'],row['time'],int(row['quality']))
            groups[key].append((float(row['seconds']),target,result,frame))
    for key,frames in groups.items():
        stack={}
        for t,_,_,frame in frames:
            if t in stack:
                assert np.array_equal(frame,stack[t]),key
            stack[t]=frame
        close=np.abs(stack[101.005]-stack[min(x for x in stack if x>101.005)])
        y=np.concatenate([x[1] for x in frames])
        r=np.concatenate([x[2] for x in frames])
        delta=np.abs(y-r)
        fields=[y.mean(),r.mean(),delta.mean(),np.percentile(delta,95),close.mean(),close.max()]
        yield [*key,len(y),*np.round(fields,6)]


def frames(folder):
    data=[]
    for image in sorted(folder.glob('*-Weather.png')):
        def read(name):
            with Image.open(str(image).replace('-Weather.png','-'+name+'.png')) as p:
                return np.asarray(p.convert('RGB'),np.int16)
        a=read('Weather')
        b=read('Footprint')
        assert np.array_equal(a,read('Replay')),image
        q=np.abs(a-b).max(axis=2)
        data.append((image.stem[:-8],round(a.mean(),2),round(b.mean(),2),round(q.mean(),2),int(q.max())))
    return data


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('folder',type=Path)
    cli.add_argument('--out',type=Path)
    cli.add_argument('--check',action='store_true')
    args=cli.parse_args()
    rows=[]
    for row in layers(args.folder):
        print(*row,flush=True)
        rows.append(row)
    if args.out:
        with args.out.open('w',newline='') as f:
            csv.writer(f).writerows([['venue','sky','period','quality','rays','expected','actual','mae','p95',
                                    'step_mean','step_max'],*rows])
    diffs=frames(args.folder)
    for r in diffs:print(*r)
    if args.check:
        assert len(diffs)==24 and len(rows)==16
        assert max(r[7] for r in rows)<.036
        assert max(r[8] for r in rows if r[3]==3)<.09
        assert max(r[9] for r in rows)<.012
