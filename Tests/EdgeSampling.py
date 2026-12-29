r"""Compare Unity player captures against independent 4 by 4 subpixel exposures.

Run aaframe, aaflow, aawiper in SDR at a common resolution, then

    .work/py Tests/EdgeSampling.py .work/QAxxx/{aaframe,aaflow,aawiper}1920 --check \
        --out Docs/Tests/EdgeSampling.csv --details Docs/Tests/EdgeComponents.csv

Each exposure uses the same replay time, unjittered camera path and focus.
An edge is a pixel within a 3 by 3 neighbourhood of a Sobel gradient above
9 in 8-bit SDR luma units. We compare the residual on those pixels, its
Laplacian divided by four, and its frame differences on the union of edges
in adjacent frames. The detail ratio compares mean gradients at sigma 0.88.
Revelation samples cover low-gradient pixels changing by more than 31 codes.
These include reflections, spray and disocclusions. Trail gain is the signed
least squares coefficient of the error in the direction of the previous
reference frame at those pixels. It estimates persistence after abrupt
changes. It cannot isolate all moving trails. Report each region and
sequence separately and weight them equally in each series. The primary
regions use fixed rectangles around cars or windscreen. Captures use 60 Hz
simulation steps. Measure real-time performance separately with aacost.
Add --details to export a separate close-up report to the given path.
These smaller overlapping regions are excluded from the averages above.
The moving scene keeps the real cadence of reflection updates, while a
stationary reference also allows the entire environment map to settle.

See Unity's camera projection and built-in postprocessing documentation
and Yang, Liu and Salvi, A Survey of Temporal Antialiasing Techniques.
https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Camera-nonJitteredProjectionMatrix.html
https://docs.unity3d.com/6000.0/Documentation/ScriptReference/MonoBehaviour.OnRenderImage.html
https://www.leiy.cc/publications/TAA/TemporalAA.pdf
"""
import argparse
import csv
import re
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as ndi

CASES=("Chrome","Field","Night","Rain")
MODES=("Hardware","Spatial","Auto")
CODES=np.array([.2126,.7152,.0722],dtype=np.float32)


def read(root,key):
    with Image.open(root/f"{key}.png") as image:
        return np.asarray(image.convert("RGB"),dtype=np.float32)


def magnitude(y):
    return np.hypot(ndi.sobel(y,0),ndi.sobel(y,1))*.125


def rms(image):
    return float(np.sqrt(np.mean(np.square(image))))


def roi(key,shape):
    # Separate the grille, windscreen, bonnet and tail of the featured car
    # from railings, gantries, neighbouring cars, buildings and vegetation.
    h,w=shape[:2]
    car=np.zeros((h,w),bool)
    l,t,r,b=(.2,.32,.83,.84) if key in ("Chrome","Night") else (.335,.46,.665,.90)
    if key=="Wiper": l,t,r,b=.08,.2,.94,.58
    car[round(t*h):round(b*h),round(l*w):round(r*w)]=True
    scene=np.logical_not(car)
    scene[:3]=scene[-3:]=False
    scene[:,:3]=scene[:,-3:]=False
    return {"windshield":car,"surround":scene} if key=="Wiper" else {"car":car,"scene":scene}


# Close-ups follow the fixed replay compositions. Pixel bounds are for
# 1080p and scale with the source dimensions without resampling the image.
CLOSE={
    "Chrome":{"mirror":(517,397,707,514),"front rim":(692,559,906,844),
              "headlamp":(824,434,1128,585),"grille":(1118,503,1518,722)},
    "Field":{"wing":(776,562,1158,638),"exhaust":(812,782,903,835),
             "other cars":(894,381,1410,565),"pit wall":(1425,306,1904,523)},
    "Night":{"lamps":(137,449,636,583),"plate":(218,610,413,734),
             "rim":(726,597,971,892),"roof highlights":(529,340,1079,490)},
    "Rain":{"lamps":(748,620,1171,679),"wet glass":(824,495,1111,592),
            "tail":(745,586,1168,805),"other car":(1313,531,1905,967),
            "rim":(1628,737,1881,1067),"wet lane":(619,803,1281,999)},
    "Wiper":{"sweep":(960,492,1616,658),"gauges":(642,718,1176,918),
             "fence":(8,354,342,520),"mirror":(1649,286,1917,380)}
}


def closeups(key,shape):
    h,w=shape
    for area,(l,t,r,b) in CLOSE[key].items():
        yield area,np.s_[round(t*h/1080):round(b*h/1080),round(l*w/1920):round(r*w/1920)]


def measure(root,key,motion=False,details=None):
    seq=[f"{key}-{i:02}" for i in range(17,25)] if motion else [key]
    last={}
    parts={}
    result=[]
    for entry in seq:
        ref=read(root,entry+"-Grid")
        y=ref@CODES
        shape=y.shape
        region=roi(key,shape)
        norm=magnitude(y)
        edge=ndi.maximum_filter(norm,size=3)>9
        grad=magnitude(ndi.gaussian_filter(y,.88))
        for mode in MODES:
            image=read(root,entry+"-"+mode)
            assert image.shape==ref.shape
            cy=image@CODES
            delta=cy-y
            residual=ndi.laplace(delta)*.25
            local=magnitude(ndi.gaussian_filter(cy,.88))
            if motion and details is not None:
                for area,patch in closeups(key,shape):
                    mask=edge[patch]
                    metrics=parts.setdefault((area,mode),dict(edge=[],detail=[],temporal=[]))
                    if mask.any():
                        metrics["edge"].append(rms(delta[patch][mask]))
                        metrics["detail"].append(local[patch][mask].mean()/grad[patch][mask].mean())
                    if mode in last:
                        prior,oldedge,_=last[mode]
                        union=mask|oldedge[patch]
                        if union.any():
                            metrics["temporal"].append(rms((delta[patch]-prior[patch])[union]))
            for area,part in region.items():
                active=part&edge
                assert int(active.sum())>64,(key,mode,area,"vanishing edge count")
                row={"case":key,"series":"motion" if motion else "fixed","area":area,"mode":mode,
                     "size":f"{shape[1]}x{shape[0]}","edge_count":int(active.sum()),
                     "edge_rmse":rms(delta[active]),"edge_mae":float(np.abs(delta[active]).mean()),
                     "edge_p95":float(np.percentile(np.abs(delta[active]),95)),
                     "highpass_rmse":rms(residual[active]),
                     "detail_ratio":float(local[active].mean()/grad[active].mean()),
                     "mean_shift":float(delta[part].mean())}
                if motion and mode in last:
                    prior,oldedge,previous=last[mode]
                    both=(edge|oldedge)&part
                    # Difference of frame changes at the same screen pixels
                    # vs the high-sampling replay. Genuine motion subtracts.
                    dt=(delta-prior)[both]
                    row["temporal_rmse"]=rms(dt)
                    reveal=(np.abs(previous-y)>31)&part&(norm<4.5)
                    previous_signal=(previous-y)[reveal]
                    current_error=delta[reveal]
                    row["revelation_rmse"]=rms(current_error) if len(current_error) else 0.
                    row["trail_gain"]=float(np.sum(previous_signal*current_error)/
                                            max(1.,np.sum(previous_signal**2)))
                result.append(row)
            last[mode]=delta,edge,y
    if not motion:
        spatial=read(root,key+"-Spatial")
        drift=np.abs(read(root,key+"-Cut")-spatial)
        print(key,"first-frame max RGB",float(drift.max()),"MAE",float(drift.mean()))
        phase=np.stack([read(root,key+"-"+tag)@CODES for tag in ("Phase25","Phase27","Phase31","Auto")])
        spread=phase.std(axis=0)
        for row in result:
            if row["mode"]=="Auto":
                sample=spread[region[row["area"]]&edge]
                row.update(phase_rms=rms(sample),phase_p95=float(np.percentile(sample,95)),
                           cut_max=float(drift.max()))
    rows=[]
    for mode in MODES:
        for area in region:
            group=[r for r in result if r["mode"]==mode and r["area"]==area]
            row={"frames":len(group)}
            for col in group[-1]:
                values=[r[col] for r in group if col in r]
                row[col]=values[0] if isinstance(values[0],str) else round(float(np.mean(values)),5)
            rows.append(row)
    for (area,mode),metrics in parts.items():
        assert all(len(sample)>0 for sample in metrics.values()),(key,area,"missing edges")
        details.append(dict(case=key,area=area,mode=mode,
            edge_rmse=round(np.mean(metrics["edge"]),4),
            detail_ratio=round(np.mean(metrics["detail"]),4),
            temporal_rmse=round(np.mean(metrics["temporal"]),4)))
    return rows


def expected_sample(key,age,near,centre,downpour):
    """Validate each of the eight strata, including a locked wet chase.

    History age in EdgeShot is one higher than in Begin. A car overtaking
    on the side must not force the steadier central body out of the test.
    These are the 4x MSAA high quality trial settings, not a generic oracle.
    """
    def smooth(a,b,x):
        u=min(1.,max(0.,(x-a)/(b-a)))
        return u*u*(3.-2.*u)
    phase=((-3,1),(3,-1),(1,5),(-1,-5),(7,3),(-7,-3),(-5,7),(5,-7))
    radius=.036-.031*smooth(.14,1.94,near)
    if key=="Wiper":
        radius=min(.007,radius)
    elif near<0:
        radius=.009
    else:
        closest=min(near,centre) if centre>=0 else near
        target=.005*smooth(.14,1.94,closest)
        radius+=(target-radius)*smooth(.018,.52,downpour)
    return np.asarray(phase[(age-2)%8])*radius


def check_samples(root,keys,motion):
    log=(root/"player.log").read_text()
    assert "CHECK DRAINED 0" in log,root
    samples={m[1]:(float(m[2]),int(m[3]),float(m[4]),float(m[5]))
             for m in re.finditer(r"EDGE (\S+) frame \d+ t ([\d.]+) age (\d+) shift \(([-\d.]+), ([-\d.]+)\)",log)}
    metrics={m[1]:tuple(map(float,m.groups()[1:]))
             for m in re.finditer(r"EDGE (\S+) frame [^\n]+? near ([-\d.]+) centre ([-\d.]+) downpour ([\d.]+)",log)}
    for key in keys:
        if motion:
            phases=[];ages=[]
            for n in range(17,25):
                entry=f"{key}-{n:02}-"
                time,age,x,y=samples[entry+"Grid"]
                assert age==16 and (x,y)==(.375,.375),(entry,"incomplete reference")
                assert all(samples[entry+m][0]==time for m in MODES),(entry,"timing")
                name=entry+"Auto"
                age=samples[name][1]
                assert age>1,(entry,"missing history")
                ages.append(age)
                phases.append(samples[name][2:])
                if metrics:
                    expected=expected_sample(key,age,*metrics[name])
                    assert np.max(np.abs(expected-phases[-1]))<.000002,(name,expected,phases[-1])
            assert np.all(np.diff(ages)==1),(key,"missing sampling phase",ages)
            # Older captures have no motion metadata. Preserve their original
            # uniqueness check. New wet sequences can hit the same exact
            # pixel centre, but only at the motion-derived radius above.
            if not metrics or key!="Rain":
                assert len(set(phases))==8,(key,"missing jitter phases")
        else:
            reference=samples[key+"-Grid"]
            assert reference[1:]==(16,.375,.375),(key,"incomplete reference")
            assert samples[key+"-Auto"][:2]==(reference[0],33),(key,"timing")
            for m in ("Cut","Inside"):
                assert samples[key+"-"+m][1:]==(1,0,0),(key,m,"stale history")


def main():
    ap=argparse.ArgumentParser(description=__doc__,formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("roots",nargs="+",type=Path)
    ap.add_argument("--out",type=Path)
    ap.add_argument("--details",type=Path)
    ap.add_argument("--check",action="store_true")
    args=ap.parse_args()
    details=[] if args.details else None
    rows=[]
    for root in args.roots:
        wiper="aawiper" in root.name
        motion="aaflow" in root.name or wiper
        keys=("Wiper",) if wiper else CASES
        if args.check: check_samples(root,keys,motion)
        if not motion and (args.check or (root/"Chrome-Photo.png").exists()):
            d=np.abs(read(root,"Chrome-Auto")-read(root,"Chrome-Photo"))
            print("photo peak RGB",float(d.max()),"MAE",float(d.mean()))
            if args.check: assert d.mean()<.2,"photo and final image disagree"
        for key in keys:
            if not (root/(key+("-24" if motion else "")+"-Grid.png")).exists():
                if args.check: raise AssertionError("missing "+key)
                continue
            group=measure(root,key,motion,details)
            rows+=group
            print(root.name,key," RMS | ΔRMS | Grad | phase      HW        Spatial         TAA")
            for area in dict.fromkeys(r["area"] for r in group):
                section=[r for r in group if r["area"]==area]
                print("  ",area,"  ".join(f'{r["edge_rmse"]:5.2f} | {r.get("temporal_rmse",0):5.2f} | {r["detail_ratio"]:.3f} | {r.get("phase_p95",0):5.2f}' for r in section))
                if args.check:
                    a,_,t=section
                    assert abs(t["mean_shift"])<2.5,(key,area,"brightness shift")
                    assert .8<t["detail_ratio"]<1.25,(key,area,"detail")
                    assert t["edge_rmse"]<=a["edge_rmse"]*1.08,(key,area,"coverage")
                    assert t.get("cut_max",0)<=2,(key,"cut")
                    if motion:
                        assert t["trail_gain"]-a["trail_gain"]<1/16,(key,area,"temporal trail")
                        assert t["temporal_rmse"]<a["temporal_rmse"]*1.1,(key,area,"unstable sequence")
                    else:
                        assert t["phase_p95"]<2.,(key,area,"unstable hold")
    if args.check:
        assert len({r["size"] for r in rows})==1,"different image sizes"
        for series in dict.fromkeys(r["series"] for r in rows):
            selected=[r for r in rows if r["series"]==series]
            for field in ("edge_rmse","highpass_rmse","temporal_rmse"):
                if field not in selected[0]: continue
                values={mode:np.mean([r[field] for r in selected if r["mode"]==mode])
                        for mode in MODES}
                assert values["Auto"]<values["Hardware"],(series,field,values)
                print(series,field,"mean reduction %.2f%%"%(100*(1-values["Auto"]/values["Hardware"])))
    for output,entries in ((args.out,rows),(args.details,details)):
        if not output or not entries: continue
        columns=list(dict.fromkeys(col for r in entries for col in r))
        with output.open("w",newline="") as report:
            writer=csv.DictWriter(report,columns)
            writer.writeheader()
            writer.writerows(entries)

if __name__=="__main__": main()
