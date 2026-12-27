"""Measure the projected front apron and its contact penumbra on the bank.

Use the same exposure and game geometry in all states. OldFinish disables
only self-occlusion and the low carbon material. OldContact retains the
nominal footprint. NoKit is a diagnostic for the detachable splitter.
"""
from pathlib import Path
from BankShade import frames,read
import csv
import argparse
import numpy as np


def survey(folder):
    for key,pack in frames(folder).items():
        if not (folder/(key+'-Old.png')).exists():continue
        old,new,narrow,polished,kit,again,off,fibre,cavity=[read(folder,key+'-'+tag) for tag in
            ['Old','Full','OldContact','OldFinish','NoKit','Again','Off','Fibre','Cavity']]
        assert np.array_equal(new,again),key
        h,w=new.shape
        for index in (5,6,7):
            points=pack[index]
            def at(i):return np.array([float(points[i][c]) for c in ('x','y')])
            end=at('F0')
            start=at('F2')
            axis=end-start
            size=np.sqrt(axis@axis)
            x0,y0=np.floor(np.minimum(start,end)-size*.25).astype(int)
            x1,y1=np.ceil(np.maximum(start,end)+size*.25).astype(int)
            if min(x0,y0)<0 or x1>=w or y1>=h or size<16:continue
            y,x=np.mgrid[y0:y1,x0:x1]
            dx=x+.5-start[0]
            dy=y+.5-start[1]
            u=(dx*axis[0]+dy*axis[1])/(size*size)
            v=(dy*axis[0]-dx*axis[1])/(size*size)
            apron=(u>=-.097)&(u<=1.097)&(v>=-.116)&(v<=.037)
            shadow=(u>=-.136)&(u<=1.136)&(v>=-.014)&(v<=.101)
            def samples(frame,mask=apron):
                return frame[y0:y1,x0:x1][mask]
            a,b=map(samples,(old,new))
            row=dict(shot=key,model=points['B']['model'],pixels=a.size,
                     old_bright=int((a>=192).sum()),new_bright=int((b>=192).sum()),
                     old_p95=round(np.percentile(a,95),2),new_p95=round(np.percentile(b,95),2),
                     removed_kit=int((abs(samples(kit)-b)>2).sum()))
            for label,picture in [('finish',polished),('occluders',fibre),('material',cavity),
                                  ('envelope',narrow),('contact',off)]:
                mask=shadow if label in ('envelope','contact') else apron
                diff=samples(picture-new,mask)
                row[label+'_sum']=int(np.maximum(0,diff).sum())
                row[label+'_peak']=int(diff.max())
            yield row


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('folder',type=Path)
    cli.add_argument('--out',type=Path)
    cli.add_argument('--check',action='store_true')
    args=cli.parse_args()
    rows=list(survey(args.folder))
    if args.out:
        with args.out.open('w',newline='') as f:
            w=csv.DictWriter(f,fieldnames=rows[0].keys())
            w.writeheader();w.writerows(rows)
    for row in rows:print(*row.values())
    if args.check:
        target=[r for r in rows if r['shot']=='Bank-240']
        assert len(target)==3
        # The Ford uses a factory apron. Its original strip is below 192,
        # so a clipping-only metric would never observe the change.
        kit=[r for r in target if r['removed_kit']>0]
        assert len(kit)==2 and all(r['new_bright']<=.25*r['old_bright'] and
                                   r['new_p95']<.85*r['old_p95'] for r in kit),kit
        assert all(r['old_p95']>r['new_p95'] and r['finish_peak']>=10 and
                   r['occluders_peak']>=3 and r['material_peak']>=5 and
                   r['envelope_peak']>=2 and r['contact_peak']>=4 for r in target),target
        assert all(r['new_bright']<=r['old_bright'] for r in rows)
        assert all(r['contact_peak']>=4 for r in rows if r['shot'] in ('Bank-180','Bank-262'))

