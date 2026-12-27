"""Separate running, braking and clear reverse windows in -simSuite taildetail.

Test in SDR at 1280 x 720 with the car four metres in front of the observer.
Use the weaker of the two responses to catch a dark unit on just one side.
For the Trueno also test the two physical centres of the lower clear lenses.
"""
import argparse
from pathlib import Path
import numpy as np
from LensFleet import load
from TailShift import positions
from Rolling import records,write


def check_car(path,car,run):
    assert set(run)=={0,1,2,3}
    p=positions(run[1])
    for s in (2,3):
        assert np.max(abs(p-positions(run[s])))<.05,car
    idle,on,brake,reverse=[load(path,run[i]) for i in range(4)]
    ppm=float(run[1]['ppm'])
    u,v=np.indices(idle.shape[:2],dtype='f')+.5
    lit=(on-idle)[:,:,0]
    stopping=(brake-on)[:,:,0]
    white=np.min(reverse-on,axis=2)
    on_peak=[];stop_peak=[];back_peak=[];back_area=[]
    by_side=[]
    for x,y in p:
        zone=(np.abs(v-x)<min(.285*ppm,.43*abs(p[0,0]-p[1,0])))&(np.abs(u-y)<.194*ppm)
        on_peak.append(lit[zone].max())
        stop_peak.append(stopping[zone].max())
        back_peak.append(white[zone].max())
        back_area.append(np.count_nonzero(white[zone]>=30))
        if car=='Trueno':
            # The marked emitter centre is (±.492,.730) in metres.
            # The actual window spans .427..508 and .646..726.
            mid=(p[0,0]+p[1,0])*.5
            lens_scale=abs(x-mid)/.492
            sx=mid+(x-mid)*.467/.492
            sy=y-.044*lens_scale
            pick=(np.abs(v-sx)<.019*lens_scale)&(np.abs(u-sy)<.019*lens_scale)
            by_side.append([a[pick].mean(0) for a in (on,brake,reverse)])
    result=dict(model=car,metres=4,running=int(min(on_peak)),braking=int(min(stop_peak)),
                reverse_rgb_min=int(min(back_peak)),reverse_white_area=int(min(back_area)))
    for i,state in enumerate(('running','braking','reverse')):
        for j,channel in enumerate('rgb'):
            result['window_'+state+'_'+channel]=round(float(np.mean(by_side,axis=0)[i,j]),2) if by_side else ''
    for band,lo,hi in [('inner',.355,.405),('outer',.514,.590),('amber',.636,.695)]:
        delta=[]
        if car=='Trueno':
            for x,y in p:
                span=(x-mid)/.492
                local_x=(v-mid)/span
                local_y=(u-y)/abs(span)+.730
                use=(local_x>lo)&(local_x<hi)&(local_y>.690)&(local_y<.750)
                delta.append(float(stopping[use].mean()))
        extreme=max if band=='amber' else min
        result['brake_delta_'+band]=round(extreme(delta),2) if delta else ''
    return result


def measure(root):
    rows=records(root,'lenses.csv')
    runs={}
    for r in rows:
        assert r['sky']=='Day' and r['metres']=='4' and r['part_tier']=='0'
        n=int(r['state'])
        run=runs.setdefault(r['model'],{})
        assert n not in run
        run[n]=r
    assert len(rows)==40 and len(runs)==10
    for name,states in runs.items():yield check_car(root,name,states)


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('folder',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--check',action='store_true')
    args=ap.parse_args()
    table=list(measure(args.folder))
    write(args.out,table)
    for row in table:
        print(*list(row.values())[:6])
        if args.check:
            assert min(row['running'],row['braking'])>=12,row
            assert row['reverse_rgb_min']>32 and row['reverse_white_area']>=12,row
            if row['model']=='Trueno':
                assert row['reverse_white_area']>24,row
                assert row['window_reverse_b']-row['window_running_b']>50,row
                assert abs(row['window_braking_r']-row['window_running_r'])<12,row
                assert row['brake_delta_amber']<12,row
                assert min(row['brake_delta_inner'],row['brake_delta_outer'])>48,row
