"""Perceptual hue paths in the 65^3 camera profile and the cheap fallback.
    .work/py Tests/Hue.py .work/QA272/palette1600 --out Docs/Tests/Highlights.csv
All errors refer to readback values, not to a physical screen measurement.
"""
import argparse
import colorsys
import csv
from pathlib import Path
import numpy as np
from Colour import pq, P3_TO_EXTENDED

def opponent709(rgb,nits):
    to2020=np.array([[.627404,.329283,.043313],[.069097,.91954,.011363],[.016391,.088013,.895596]])
    cone=np.array([[1688,2146,262],[683,2951,462],[99,309,3688]])/4096
    axis=np.array([[2048,2048,0],[6610,-13613,7003],[17933,-17390,-543]])/4096
    return pq(rgb@(cone@to2020).T*nits)@axis.T

def census(folder):
    samples={}
    for row in csv.DictReader(open(folder/'response.csv')):
        if row['tint'].startswith('edge'):
            key=(float(row['headroom']),row['profile'],row.get("primaries","709"))
            samples.setdefault(key,[]).append([float(row[k]) for k in ('energy','r','g','b')])
    return {k:np.array(v).reshape(96,257,4) for k,v in samples.items()}

def analyse(cap,profile,gamut,measure):
    luma=np.array([.2126,.7152,.0722])
    paper=250 if cap==1 else 160
    energy=measure[:,:,0]
    assert np.all(np.diff(energy)>0)
    rgb=measure[:,:,1:]
    assert np.isfinite(measure).all() and rgb.min()>=-.001 and rgb.max()<=cap+.004
    src=np.array([colorsys.hsv_to_rgb(k%48/48.,1 if k<48 else .822,1) for k in range(96)])
    original=opponent709(src[:,None,:]*energy[:,:,None],paper)
    if gamut=="P3":
        rgb=rgb@P3_TO_EXTENDED.T
        beyond=(np.min(rgb,axis=2)<-.0002)|(np.max(rgb,axis=2)>cap+.0005)
        print("  extra gamut used on",int(beyond.sum()),"samples")
    display=opponent709(rgb,paper)
    def hue(x):return np.arctan2(x[:,:,1],x[:,:,2])
    delta=hue(original)-hue(display)
    deg=np.abs(np.arctan2(np.sin(delta),np.cos(delta)))*180/np.pi
    chroma=np.linalg.norm(display[:,:,1:],axis=2)
    loss=np.diff(rgb@luma,axis=1)
    worst=loss.min()/cap
    i,j=np.unravel_index(loss.argmin(),loss.shape)
    print(f'{profile:7} cap {cap:g}  largest negative step {worst:.5f} at hue {i} level {energy[i,j]:.4f}')
    values=[]
    for lo,hi in [(.035,.18),(.18,1),(1,2),(2,4),(4,8),(8,16)]:
        eligible=(energy>=lo)&(energy<hi)
        mask=eligible&(chroma>.019)
        errors=deg[mask]
        if not len(errors):continue
        summary=np.percentile(errors,[50,95,100])
        retained=100*mask.sum()/eligible.sum()
        print('  %.3g – %.3g retained %.1f %%   median %.2f°  p95 %.2f°  peak %.2f°'%(lo,hi,retained,*summary))
        values.append([profile,cap,lo,hi,mask.sum(),eligible.sum(),*np.round(summary,3),round(worst,6),gamut])
    return values

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('folder',type=Path)
    p.add_argument('--out',type=Path)
    a=p.parse_args()
    rows=[]
    for params,measure in census(a.folder).items():
        rows.extend(analyse(*params,measure))
    assert len(rows)==36
    if a.out:
        with a.out.open('w',newline='') as f:
            w=csv.writer(f)
            w.writerow('path,headroom,min_energy,max_energy,measurable_count,total,median_degree,p95_degree,max_degree,worst_luma_step_in_curve,primaries'.split(','))
            w.writerows(rows)

