"""Real Metal response to projected tree size, yaw and a driving camera.

Run .work/py Tests/Canopy.py <canopymeter dir> [--speed <treespeed dir>].
No rendering or image processing is done here. Data are captured by the
player. The moving-camera signal includes overlapping objects and lighting.
"""
import argparse
import csv
from itertools import groupby
from pathlib import Path
import numpy as np


def complete(folder,suite):
    log=(folder/'player.log').read_text()
    assert ('CHECK COMPLETE '+suite) in log and 'CHECK DRAINED 0' in log and 'CHECK FAIL' not in log,folder


def read_meter(folder,check):
    if check:complete(folder,'canopymeter')
    rows=[]
    with (folder/'canopy.csv').open() as src:
        crops=list(csv.DictReader(src))
    for key,group in groupby(crops,lambda row:(row['track'],row['test'],int(row['planes']))):
        data=np.float64([[float(row[k]) for k in ('pixels','angle','light','coverage','green')] for row in group])
        if check:
            assert np.isfinite(data).all() and (data[:,2:]>0).all(),key
        values=data[data[:,2]>0]
        if not len(values):continue
        size,angle,y,a,g=values.T
        if key[1]=='repeat':
            matching=next(i for i in crops if i['track']==key[0] and i['test']=='turn' and
                          int(i['planes'])==key[2] and int(i['angle'])==21)
            if check:
                assert y[0]==float(matching['light']) and a[0]==float(matching['coverage']),key
            continue
        if key[1] in ('size','spray'):
            # A screen-area integral of linear luminance remains comparable
            # between resolutions. Alpha itself is already coverage-weighted
            # by Metal's multisample resolve. Report it separately.
            rate=lambda v: np.round(100*(v/v[0]-1),3)
            light=rate(y);alpha=rate(a)
            out=(*key,len(y),round(y[0],6),round(a[0],6),
                 round(abs(light[size>=16]).max(),3),round(abs(alpha[size>=16]).max(),3),
                 round(light[-1],3),round(alpha[-1],3))
            if check:
                assert len(values)==18 and size[0]==128 and size[-1]==8,key
                if key[1]=='size':assert out[6]<5 and out[7]<5,key
        else:
            dy=100*np.diff(np.log(y));da=100*np.diff(np.log(a))
            out=(*key,len(y),round(y[0],6),round(a[0],6),
                 round(abs(dy).max(),3),round(abs(da).max(),3),
                 round(abs(np.diff(dy)).max(),3),round(abs(np.diff(da)).max(),3))
            if check:
                assert len(values)==91 and np.array_equal(angle,np.arange(91)),key
                assert out[6]<.5 and out[7]<.5,key
        rows.append(out)
    if check:assert len(rows)==28 and len(crops)==800
    return rows


def read_orbit(folder,check):
    angle,cover,step,mirror,probe=np.loadtxt(folder/'treeorbit.csv',delimiter=',',skiprows=1,dtype=int).T
    if check:
        assert len(angle)==361 and np.array_equal(angle,np.arange(361))
        assert np.array_equal(angle[probe>=0],np.arange(0,361,15))
        assert np.array_equal(angle[mirror>=0],np.arange(0,361,15))
        assert cover.min()>660 and abs(cover[-1]-cover[0])<3
        assert step[1:].max()<.085*cover.min()
        assert max(mirror.max(),probe.max())<.04*cover.min()
    return [[len(angle),cover.min(),cover.max(),step[1:].max(),
             round(100*(step[1:]/cover[1:]).max(),3),int((probe>=0).sum()),mirror.max(),probe.max()]]


def read_roof(folder,check):
    angle,cover=np.loadtxt(folder/'treeroof.csv',delimiter=',',skiprows=1,dtype=int).T
    if check:
        assert np.array_equal(angle,np.arange(90))
        assert cover[0]>660 and cover.min()>.40*cover[0]
    return [[len(angle),cover[0],cover.min(),round(100*cover.min()/cover[0],3)]]


def read_drive(folder,check):
    if check:complete(folder,'treespeed')
    data={}
    with (folder/'treepath.csv').open() as src:
        for title,group in groupby(csv.reader(src),lambda row:row[0]):
            if title=='run':continue
            a=np.float32([row[1:] for row in group])
            ordered=np.lexsort((a[:,0],a[:,1]))
            frame,ident,speed,distance,x,y,size,r,g,b=a[ordered].T
            same=(np.diff(frame)==1)&(np.diff(ident)==0)
            fraction=(g-.5*r-.5*b)/255
            leaf=(fraction>.025)&(g>23)
            light=(.2126*r+.7152*g+.0722*b)/255
            # Sample a patch within a crown. The colour screen only
            # rejects clearly unrepresentative points such as sky or kerb.
            green=leaf[1:]&leaf[:-1]&same
            falloff=(distance[1:]>=145)&(distance[1:]<=218)
            move=np.hypot(np.diff(x),np.diff(y))
            valid=green&(move<.229*size[1:])
            motion=np.abs(np.diff(light))
            n=int(valid.sum());m=int((valid&falloff).sum())
            def delta(mask):
                return np.round(255*np.percentile(motion[mask],[50,95,99]),2) if mask.any() else ('','','')
            data[title]=[title,len(np.unique(frame)),len(a),len(np.unique(ident)),round(speed.max(),1),
                         n,*delta(valid),m,*delta(valid&falloff)]
            if check:
                assert np.isfinite(a).all() and len(a)>270 and speed.max()>54,title
                assert len(np.unique(frame))==270 and len(list(folder.glob(title+'-*.png')))==3,title
                assert all((folder/(kind+'-'+title+'.png')).is_file() for kind in ('Branch','Detail')),title
    if check:assert len(data)==7
    return list(data.values())


def report(prefix,head,rows):
    for r in rows:print(*r)
    if prefix:
        with prefix.open('w',newline='') as out:
            csv.writer(out).writerows([head.split(),*rows])


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('meter',type=Path)
    p.add_argument('--speed',type=Path)
    p.add_argument('--out',type=Path)
    p.add_argument('--check',action='store_true')
    opt=p.parse_args()
    report(opt.out,'site test planes rows light coverage light_step_pct coverage_step_pct light_tail_pct coverage_tail_pct',read_meter(opt.meter,opt.check))
    if (opt.meter/'treeorbit.csv').exists() or opt.check:
        report(opt.out.with_name(opt.out.stem+'Orbit.csv') if opt.out else None,
            'steps min_covered max_covered max_change_px max_change_pct mirror_pairs max_mirror_error_px max_probe_error_px',
            read_orbit(opt.meter,opt.check))
    if (opt.meter/'treeroof.csv').exists() or opt.check:
        report(opt.out.with_name(opt.out.stem+'Roof.csv') if opt.out else None,
            'steps horizontal_px min_covered min_horizontal_pct',read_roof(opt.meter,opt.check))
    if opt.speed:
        report(opt.out.with_name(opt.out.stem+'Speed.csv') if opt.out else None,
            'run frames patches trees peak_kmh green_pairs delta50 delta95 delta99 fade_patches fade50 fade95 fade99',
            read_drive(opt.speed,opt.check))

