"""Measure visibility as lamp details pass through a pixel at 46 or 78 metres.

-simSuite tailshift (46 m), tailfar and frontfar (78 m) use a frozen, clear night and
eight subpixel offsets.
The paired screen samples have identical poses, materials and road lighting.
Count the weaker of the two corner units in each sample. A threshold flags
positions for inspection, not physical photometric units or an OEM standard.
"""
import argparse,csv
from pathlib import Path
import numpy as np
from LensFleet import load,measure
from Rolling import records,write,fleet


def positions(item):
    return np.array([[float(item['x'+str(i)]),float(item['y'+str(i)])] for i in (0,1)])


def centre_strip(root,run):
    # The two bright corners can hide a missing centre strip on the 911.
    # Test the middle 52% of the span separately. Skip the brake circuit
    # because only the two outer blades intensify when braking.
    peaks=[]
    energy=[]
    for j in range(8):
        on=run[j][1];off=run[j][0]
        a,b=sorted(positions(on)[:,0])
        y=round(float(on['y0']))
        x0=round(.76*a+.24*b);x1=round(.24*a+.76*b)
        delta=load(root,on)[:,:,0]-load(root,off)[:,:,0]
        response=np.maximum(delta[y-2:y+4,x0:x1],0)
        peaks.append(float(np.median(response.max(axis=0))))
        energy.append(float(response.sum(axis=0).mean()))
    return (min(peaks),int(np.count_nonzero(np.asarray(peaks)>=12)),
            round(float(np.std(energy)/max(.001,np.mean(energy))),4))


def measure_all(root,check):
    rows=records(root,'lenses.csv')
    distance=int(rows[0]['metres'])
    face=rows[0]['face']
    assert face in ('Head','Tail')
    lamps=('Head',) if face=='Head' else ('Tail','Stop')
    stages=len(lamps)+1
    assert distance in (46,78)
    cases={}
    for row in rows:
        assert row['role']=='Other' and row['face']==face and row['sky']=='Day'
        assert int(row['metres'])==distance
        data=cases.setdefault(row['model'],{}).setdefault(int(row['phase']),{})
        state=int(row['state'])
        assert state not in data
        data[state]=row
    if check:assert len(rows)==(8*len(fleet())+1)*stages and set(cases)==set(fleet())
    for name,run in cases.items():
        assert set(run)==set(range(8+(name=='R35'))),name
        for phase,s in run.items():
            assert set(s)==set(range(stages))
            assert float(s[0]['beam'])==0 and float(s[1]['beam'])==1
            if stages==3:assert float(s[2]['brake'])==1
            assert all(entry['time']==run[0][0]['time'] for entry in s.values())
            expected=(4-(np.array([3,1])*phase+4)%8)*.125
            for k in range(1,stages):
                assert float(s[k]['source_gain'])>0
                delta=positions(s[k])-positions(run[0][k])
                assert np.max(abs(delta-expected))<.002,(name,phase,delta)
        if name=='R35':
            for k in range(stages):
                delta=abs(load(root,run[8][k])-load(root,run[0][k]))
                print('R35 repeated state',k,'maximum pixel difference',delta.max())
                if check:assert delta.max()<=1
        for state,lamp in enumerate(lamps,1):
            readings=np.array([measure(root,run[j][state],run[j][state-1],lamp,split=True) for j in range(8)])
            peak,total,count=readings.transpose(1,0,2)
            weak=peak.min(axis=1)
            signal=total.sum(axis=1)
            assert signal.max()>0,(name,lamp)
            def value(v):return round(float(v),4) if face=='Head' else int(v)
            result=dict(model=name,lamp=lamp,metres=distance,tier=run[0][state]['part_tier'],
                        both_12=int((weak>=12).sum()),both_36=int((weak>=36).sum()),
                        none_12=int((peak.max(axis=1)<12).sum()),
                        worst=int(weak.argmin()),best=int(weak.argmax()),
                        peak_min=value(weak.min()),peak_median=round(float(np.median(weak)),4),peak_max=value(weak.max()),
                        signal_min=value(signal.min()),signal_max=value(signal.max()),
                        signal_cv=round(float(signal.std()/signal.mean()),4),
                        two_pixel_pairs=int((count.min(axis=1)>=2).sum()))
            line=centre_strip(root,run) if name=='Carrera' and lamp=='Tail' else ('','','')
            result['strip_min'],result['strip_12'],result['strip_cv']=line
            for j in range(8):
                result['left_'+str(j)]=value(peak[j,0])
                result['right_'+str(j)]=value(peak[j,1])
            yield result


def compare(root,after):
    old=list(csv.DictReader(root.open())) if root.is_file() else list(measure_all(root,True))
    def key(row):return (row['model'],row['lamp'],int(row['metres']))
    baseline={key(r):r for r in old}
    assert len(old)==len(baseline)==len(after)
    for result in after:
        original=baseline[key(result)]
        pair={k:result[k] for k in ('model','lamp','metres','tier')}
        assert int(original['tier'])==int(result['tier'])
        for k in ('both_12','both_36','none_12','peak_min','peak_median','signal_min','signal_max','signal_cv',
                  'two_pixel_pairs','strip_min','strip_12','strip_cv'):
            pair['prior_'+k]=original[k]
            pair['current_'+k]=result[k]
        yield pair


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('folder',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--reference',type=Path)
    ap.add_argument('--changes',type=Path)
    ap.add_argument('--check',action='store_true')
    args=ap.parse_args()
    table=list(measure_all(args.folder,args.check))
    for lamp in dict.fromkeys(row['lamp'] for row in table):
        group=[row for row in table if row['lamp']==lamp]
        print(lamp,'samples',len(group)*8,'both >=12',sum(r['both_12'] for r in group),
              'both >=36',sum(r['both_36'] for r in group),'neither >=12',sum(r['none_12'] for r in group))
        print('phase sensitive',[(r['model'],r['both_12'],r['peak_min'],r['peak_max'])
                                 for r in group if r['both_12']<8])
        print('highest coefficient of variation',
              [(r['model'],r['signal_cv']) for r in sorted(group,key=lambda q:-q['signal_cv'])[:7]])
    write(args.out,table)
    line=next((r for r in table if r['model']=='Carrera' and r['lamp']=='Tail'),None)
    if line:print('Carrera middle strip >=12',line['strip_12'],'minimum',line['strip_min'],'energy CV',line['strip_cv'])
    if args.reference:write(args.changes,list(compare(args.reference,table)))
    if args.check:
        for row in table:
            assert row['both_12']==8,row
        if line:
            assert line['strip_12']==8,line
            assert line['strip_cv']<(.25 if line['metres']==46 else .35),line
