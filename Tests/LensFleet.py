"""Measure traffic lamp visibility against the same car in the player role.

Use a frozen night replay from -simSuite lensfleet at 1280x720 SDR. Each
pair holds the weather, projector coordinates, brake and observer position
constant. Compare head and tail to dark, and the brake to the running lamp.
Measure inside a metric aperture around each of the two surveyed positions.
No OEM photometry is inferred from the game's tone-mapped screen values.
"""
import argparse,csv
from pathlib import Path
import numpy as np
from PIL import Image
from Rolling import records,write,fleet


def load(root,item):
    with Image.open(root/(item['file']+'.png')) as im:
        return np.asarray(im.convert('RGB'),dtype='f')[::-1]


def measure(root,on,off,kind,split=False):
    a=load(root,on);b=load(root,off)
    if kind=='Head':
        weight=np.float32([.2126,.7152,.0722])
        strength=(a-b)@weight
        brightness=a@weight
    else:
        strength=a[:,:,0]-b[:,:,0]
        brightness=a[:,:,0]
    height,width=brightness.shape
    ppm=float(on['ppm'])
    y,x=np.indices(brightness.shape,dtype='f')+.5
    cx=np.array([float(on['x0']),float(on['x1'])])
    cy=np.array([float(on['y0']),float(on['y1'])])
    assert min(cx)>0 and max(cx)<width and min(cy)>0 and max(cy)<height,on
    peaks=[];total=[];area=[];shift=[];core=[];dark=[]
    for j in range(2):
        dx=x-cx[j];dy=y-cy[j]
        # The central high-mounted strip should not compensate for a
        # dark corner. Exclude the opposite unit and narrow inner edge.
        q=(dx/(ppm*.308+1.18))**2+(dy/(ppm*.156+1.18))**2
        use=(q<=1)&(np.abs(dx)<abs(cx[0]-cx[1])*.47)
        delta=np.maximum(0,strength[use])
        peaks.append(float(delta.max(initial=0)))
        total.append(float(delta.sum()))
        area.append(int((delta>=12).sum()))
        weight=np.maximum(0,delta-2)
        if weight.sum()>0:
            dx0=dx[use]@weight/weight.sum()
            dy0=dy[use]@weight/weight.sum()
            shift.append(float(np.hypot(dx0,dy0)))
        core.append(float(brightness[use].max(initial=0)))
        dark.append(float(np.median(brightness[use]-strength[use])))
    if split:return np.asarray([peaks,total,area])
    return dict(peak_min=round(min(peaks),4),peak_max=round(max(peaks),4),
                signal=round(sum(total),3),area=sum(area),weaker_area=min(area),
                dimmest_core=round(min(core),3),background=round(float(np.mean(dark)),3),
                centre_shift_px=round(max(shift),3) if shift else '')


def samples(models):
    order=fleet()
    assert models and models.issubset(set(order))
    close={order[i] for i in (0,2,3,5,10,11,16,23,29,30,31,34)}|set(order[38:])
    return len(models)+3*len(close&models)


def compare(root,check=False,models=None):
    if models is None:models=set(fleet())
    rows=records(root,'lenses.csv')
    all_cases={}
    repeats=0;peak=0
    for row in rows:
        key=(row['sky'],row['model'],int(row['metres']),row['face'])
        role=row['role']
        states=all_cases.setdefault(key,{}).setdefault(role,{})
        n=int(row['state'])
        assert n not in states
        states[n]=row
    for (sky,name,distance,face),pair in all_cases.items():
        assert set(pair)=={'Own','Other'},(sky,name,face,distance)
        first=pair['Own'];other=pair['Other']
        steps=2 if face=='Head' else 3
        for run in pair.values():
            assert set(run)==set(range(steps+(name=='R35')))
            if name=='R35':
                a=load(root,run[1]);b=load(root,run[steps])
                peak=max(peak,float(np.abs(a-b).max()))
                repeats+=1
        for n in range(1,steps):
            kind=face if n==1 else 'Stop'
            own=first[n];traffic=other[n]
            assert int(own['part_tier'])==0 and float(own['beam'])>.99
            assert float(traffic['source_gain'])>0
            for field in ('x0','x1','y0','y1','time','water','source_gain','brake','beam'):
                error=abs(float(traffic[field])-float(own[field]))
                assert error<.01,(field,name,distance,sky,error)
            p=measure(root,own,first[n-1],kind)
            t=measure(root,traffic,other[n-1],kind)
            item=dict(sky=sky,model=name,metres=distance,lamp=kind,
                      trim_tier=int(traffic['part_tier']),source_gain=own['source_gain'],
                      water=own['water'],own_traced=own['traced'],other_traced=traffic['traced'])
            for label,result in [('own',p),('other',t)]:
                item.update((label+'_'+k,v) for k,v in result.items())
            item['signal_pct']=round(t['signal']*100/p['signal'],2) if p['signal']>1 else ''
            yield item
    print('screens',len(rows),'repeat pairs',repeats,'largest repeat difference',peak)
    if check:
        extra=32 if 'R35' in models else 0
        assert len(rows)==20*samples(models)+extra and repeats==extra and peak<=1
        assert {r['model'] for r in rows}==models


def summary(data,models=None):
    if models is None:models=set(fleet())
    for weather in ('Day','Storm'):
        for kind in ('Head','Tail','Stop'):
            group=[row for row in data if row['sky']==weather and row['metres']==46 and row['lamp']==kind]
            assert len(group)==len(models) and {r['model'] for r in group}==models
            print(weather,kind,'46 m')
            for role in ('own','other'):
                values=np.array([r[role+'_peak_min'] for r in group])
                print(role,'both >=12',int((values>=12).sum()),'median weaker',round(float(np.median(values)),2))
            valid=[r for r in group if r['signal_pct']!='' and r['own_peak_max']>=6]
            losses=sorted(valid,key=lambda r:r['signal_pct'])
            print('worst',[(r['model'],r['signal_pct']) for r in losses[:5]])


def changes(ref,data):
    """Use matched roles within each run to limit the effect of shared lighting changes."""
    def key(r):return (r['model'],r['sky'],int(r['metres']),r['lamp'])
    raw=list(csv.DictReader(ref.open())) if ref.is_file() else list(compare(ref,True))
    bykey={key(r):r for r in raw}
    assert len(bykey)==len(raw)==len(data)
    for row in data:
        # The forward 78 m view crossed a wall in the original suite. Its
        # corrected sight line is valid only within the latest capture.
        if row['lamp']=='Head' and row['metres']==78:continue
        prior=bykey[key(row)]
        for k in ('trim_tier','source_gain','water','own_traced','other_traced'):
            assert abs(float(prior[k])-float(row[k]))<.0001,(key(row),k)
        result={k:row[k] for k in ('sky','model','metres','lamp','trim_tier')}
        for k in ('own_peak_min','other_peak_min','own_signal','other_signal','signal_pct'):
            result['prior_'+k]=prior[k]
            result['current_'+k]=row[k]
        yield result


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('folder',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--reference',type=Path)
    ap.add_argument('--changes',type=Path)
    ap.add_argument('--models',help='Exact comma-separated list passed to -simModels')
    ap.add_argument('--check',action='store_true')
    args=ap.parse_args()
    models=set(args.models.split(',')) if args.models else set(fleet())
    table=list(compare(args.folder,args.check,models))
    summary(table,models)
    write(args.out,table)
    if args.reference:write(args.changes,list(changes(args.reference,table)))
    if args.check:
        assert len(table)==6*samples(models)
        for row in table:
            assert min(row['own_peak_min'],row['other_peak_min'])>=12,row
