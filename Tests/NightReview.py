"""Analyse a -simSuite nightreview or -simSuite nightseek camera log and captures.
The regular time series uses presentation frames and 60 Hz replay, not FPS.
Use --other to compare a second capture and --out to keep the split-lens table.
"""
import argparse
import csv
from pathlib import Path
from collections import defaultdict

import numpy as np
from PIL import Image


def read(root):
    sets=defaultdict(list)
    with (root/'nightreview.csv').open() as source:
        for line in csv.DictReader(source):
            if not line.get('edges'):continue
            entry={k: (v if k in ('file','view','mode') else float(v)) for k,v in line.items()}
            sets[entry['mode']].append(entry)
    return sets


def luma(root,row):
    with Image.open(root/row['file']) as source:
        rgb=np.array(source.convert('RGB'),np.float32)
    return .2126*rgb[...,0]+.7152*rgb[...,1]+.0722*rgb[...,2]


def crops(image,row):
    h,w=image.shape
    x,y=round(row['px']),round(row['py'])
    ppm=min(h*.27, max(10,row['ppm']))
    areas=(
        ('frame',(0,0,w,h)),
        ('subject',(x-.7*ppm,y-.32*ppm,x+.7*ppm,y+.39*ppm)),
        ('road',(x-1.5*ppm,y+.86*ppm,x+1.5*ppm,y+1.68*ppm)))
    for label,bounds in areas:
        left,top,right,bottom=(max(0,round(v)) for v in bounds)
        crop=image[top:bottom,left:right]
        if min(crop.shape)>6:yield label,crop


def contrast(image):
    q=np.percentile(image,[10,50,90,99])
    grad=np.mean(abs(np.diff(image,axis=1)))+np.mean(abs(np.diff(image,axis=0)))
    return [image.mean(),*q,q[2]-q[0],grad]


def components(root,sets):
    for site in ['Far','Mid','Close']:
        head='Storm-'+site
        if head+'Raw' not in sets:continue
        src=sets[head+'Raw'][0]
        ref=luma(root,src)
        for key,group in sets.items():
            if not key.startswith(head):continue
            frame=group[0]
            assert abs(frame['t']-src['t'])<.0001
            other=luma(root,frame)
            for (zone,a),(_,b) in zip(crops(ref,src),crops(other,src)):
                delta=b-a
                yield [site,key[len(head):],zone,frame['depth'],frame['fov'],frame['gainG'],
                       *contrast(b),delta.mean(),abs(delta).mean(),np.percentile(abs(delta),99)]


def driver(sets,weather):
    prefix=weather+'-'
    live,play=sets.get(prefix+'Drive',[]),sets.get(prefix+'Match',[])
    if len(live)!=48 or len(play)!=48:return
    def difference(name):
        return max(abs(a[name]-b[name]) for a,b in zip(live,play))
    print(weather,'live/replay max',*(f'{k}={difference(k):.4f}' for k in
           ['t','station','eyeX','eyeY','eyeZ','fov','gainG','blur','water']))
    assert difference('t')<.001 and difference('station')<1.0 and difference('water')<.05
    assert all(a['view']=='Chase' for a in live+play)


def summary(sets):
    for weather in ('Storm','Rain'):
        driver(sets,weather)
    modes=[key for key in sets if key.endswith(('-Entry','-Review','-Seek','-Reverse','-Return','-Match'))]
    for name in modes:
        group=sets[name]
        view=group[0]['view']
        cuts=[int(r['frame']) for r in group if r['cut']]
        lo=lambda key:min(r[key] for r in group)
        hi=lambda key:max(r[key] for r in group)
        print(f"{name:16} {view:11} {len(group):3}f   {lo('depth'):6.1f}–{hi('depth'):6.1f}m   "
              f"fov {lo('fov'):5.1f}–{hi('fov'):5.1f}   meter {lo('gainG'):.3f}–{hi('gainG'):.3f}   "
              f"ages {lo('age'):.0f}–{hi('age'):.0f}   cuts {cuts}")
        assert all(r['drawn']==r['lod'] for r in group)
        assert all(r['mirror']>0 and r['night']>.5 and r['rain']>0 for r in group)
        assert all(r['age']<=1 for r in group if r['cut'])
        if name.endswith('-Seek'):
            assert all(r['cut']==1 and r['running']==0 for r in group)
        if name.endswith('-Reverse'):
            assert all(r['rate']==-1 for r in group)
        if name.endswith('-Review'):
            changes=np.diff([r['shot'] for r in group])!=0
            assert all(not c or r['cut'] for r,c in zip(group[1:],changes))


def matched(root,other):
    # Verify that an apparent optical gain was not obtained by selecting a
    # different replay, changing lens, lowering the rain or dropping cars.
    before,after=read(root),read(other)
    fields=('t','station','subject','rate','cut','shot','depth','fov','px','py',
            'eyeX','eyeY','eyeZ','lamp','night','rain','roof','water','wakes','fog',
            'exposure','mirror','edges')
    limits={'px':.05,'py':.05,'depth':.01,'station':.02}
    for name,b in after.items():
        if name not in before:
            continue
        a=before[name]
        assert len(a)==len(b), name
        for key in fields:
            d=max(abs(u[key]-v[key]) for u,v in zip(a,b))
            assert d<=limits.get(key,.001), (name,key,d)
        assert all(u['file']==v['file'] and u['view']==v['view'] for u,v in zip(a,b))
        # Separate the actual presentation and the diagnostic toggles.
        if name.startswith(('Storm-Far','Storm-Mid','Storm-Close')):
            continue
        for u,v in zip(a,b):
            if not u['file']:
                continue
            first=luma(root,u)
            last=luma(other,v)
            assert first.shape==last.shape
            for (zone,im),(_,new) in zip(crops(first,u),crops(last,u)):
                c0=contrast(im)
                c1=contrast(new)
                yield [name,u['frame'],u['t'],u['view'],u['depth'],u['fov'],zone,
                       u['gainG'],v['gainG'],c0[2],c1[2],c0[5],c1[5],c0[6],c1[6],
                       np.mean(abs(new-im)),np.mean(new>250)*100]


def pairs(args):
    if not args.other:
        raise ValueError('--pairs requires both a root and --other')
    with args.pairs.open('w',newline='') as f:
        w=csv.writer(f)
        w.writerow(('group','frame','clock','lens','depth_m','vertical_fov','region',
                    'old_gain','new_gain','old_p50','new_p50','old_span','new_span',
                    'old_gradient','new_gradient','mae','bright_pct'))
        for r in matched(args.root,args.other):
            w.writerow([round(float(x),5) if not isinstance(x,str) else x for x in r])


def lens_checks(root,sets):
    """Check tail-light colour contrast and rain above the pack independently.

    Only valid for the opening rear-facing camera in this Tokyo grid. We
    use left and right windows in metres, not a luminance threshold to
    identify lamps. A narrow upper-road rectangle excludes the car lights.
    """
    for sky in ('Storm','Rain'):
        frames=sets.get(sky+'-Review',[])
        for r in frames:
            # The R34 in ordinary rain reaches the next camera four frames
            # ahead of the R35. Never treat the next car's nose as a lamp.
            if r['frame']>225 or r['frame']%25 or r['shot']!=0:continue
            assert r['file'] and r['view']=='Trackside'
            with Image.open(root/r['file']) as source:
                a=np.asarray(source.convert('RGB'),np.float32)
            x,y,d=r['px'],r['py'],r['ppm']
            roi=a[round(y-.2*d):round(y+.32*d),round(x-d):round(x+d)]
            red=roi[...,0]-roi[...,1:].max(2)
            for side,window in zip(('left','right'),np.array_split(red,2,axis=1)):
                mid,hi=np.percentile(window,[50,95])
                yield [sky,r['frame'],'tail_'+side,window.size,'red_p95_minus_p50',hi-mid]
    for pos in ('Far','Mid'):
        prefix='Storm-'+pos
        if not sets.get(prefix+'Raw'):continue
        def upper(name):
            r=sets[prefix+name][0]
            with Image.open(root/r['file']) as source:
                w,h=source.size
                box=tuple(round(v) for v in (318*w/1920,125*h/1080,1602*w/1920,428*h/1080))
                return np.array(source.crop(box).convert('L'),np.float32)
        raw=upper('Raw')
        # Repeat is a separate render, useful for monitoring noise floor.
        for key in ('Streaks','Repeat'):
            delta=np.abs(raw-upper(key))
            yield ['Storm',-1,pos+'_'+key,delta.size,'upper_abs_difference',delta.mean()]
            yield ['Storm',-1,pos+'_'+key,delta.size,'upper_pixels_ge_5',np.sum(delta>=5)]


def optics(args):
    with args.optics.open('w',newline='') as f:
        w=csv.writer(f)
        w.writerow(('run','weather','frame','area','samples','measure','value'))
        for root in [args.root,args.other]:
            if not root:continue
            rows=list(lens_checks(root,read(root)))
            for row in rows:
                w.writerow([root.parent.name,*row[:-1],round(float(row[-1]),5)])
            for sky in ('Storm','Rain'):
                values=[r[-1] for r in rows if r[0]==sky and r[1]>=0]
                if values:
                    assert len(values) in (18,20)
                    print(root.parent.name,sky,'left/right tail contrast',round(np.median(values),2))


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('root',type=Path)
    p.add_argument('--out',type=Path)
    p.add_argument('--other',type=Path)
    p.add_argument('--pairs',type=Path)
    p.add_argument('--optics',type=Path)
    args=p.parse_args()
    result=[]
    for path in [args.root,args.other]:
        if path is None:continue
        print(path)
        sets=read(path)
        summary(sets)
        for row in components(path,sets):
            if row[2]=='subject':
                print(f"{row[0]:6} {row[1]:10} median {row[8]:6.2f} ∆P90-10 {row[11]:6.2f} "
                      f"gradient {row[12]:5.2f} MAE {row[14]:6.2f} p99 {row[15]:6.2f}")
            result.append([path.parent.name]+row)
    if args.out:
        with args.out.open('w',newline='') as f:
            w=csv.writer(f)
            w.writerow(['run','position','condition','area','depth','fov','adaptation',
                        'mean','p10','p50','p90','p99','contrast','sharpness','delta','mae','p99_diff'])
            for row in result:
                w.writerow([round(float(x),5) if not isinstance(x,str) else x for x in row])
    if args.pairs:
        pairs(args)
    if args.optics:
        optics(args)


if __name__=='__main__':main()

