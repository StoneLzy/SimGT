"""Compare linear volume captures and fixed-exposure, same-pose SDR frames.
    -simSuite rainlight, e.g. Tests/RainLight.py <capture-directory> --strict
"""
import csv, argparse, math
from pathlib import Path
import numpy as np
from PIL import Image
def read(path):
    with Image.open(path) as pic:
        return np.asarray(pic.convert("RGB"),np.int16)
def measure(root, path, strict):
    rows=list(csv.DictReader((root/"rainlight.csv").open()))
    tests=[]
    def check(condition,description):
        if not condition: tests.append(description)
    check(len(rows)==60,"incomplete matrix")
    paired={}
    for d in rows:
        tag=d["tag"]
        active=d["active"]=="True"
        dry=float(d["rain"])<=.009
        check(active==(not dry or tag.startswith("TK-Day-")),tag+" weather gate")
        check(abs(float(d["station"])-float(tag.split("-")[2]))<.61,tag+" moving sample")
        if "Cockpit" in tag:
            check(float(d["dashMaxLinear"])<1e-5 and float(d["dashMeanLinear"])<1.2e-7,
                  tag+" depth leak before lens effects")
        check(not int(d["bad"]) and all(math.isfinite(float(d[x])) for x in ["peak","mean"]),tag+" samples")
        if not active: continue
        check(0<float(d["mean"])<float(d["peak"])<8,tag+" range")
        if not (root/(tag+"-Repeat.png")).exists(): continue
        get=lambda suf:read(root/(tag+suf+".png"))
        ref=get("-Repeat")
        # Compare the repeat to other exposures after the same warmup.
        def diff(suf):return np.abs(ref-get(suf)).max(axis=2)
        repeat=diff("");curtain=diff("-ClearAir")
        drops=np.zeros_like(curtain) if dry else diff("-NoDrops")
        falling=np.zeros_like(curtain) if dry else diff("-NoStreaks")
        h,w=repeat.shape
        panel=curtain[int(.78*h):,int(.26*w):int(.69*w)]
        d.update({"repeatMean":round(float(repeat.mean()),5),"repeatMax":int(repeat.max()),
            "veilMean":round(float(curtain.mean()),5),"veil99":round(float(np.percentile(curtain,99)),3),
            "fallingPer10k":round(float(10000*(falling>5).mean()),3),
            "brightPer10k":round(float(10000*(falling>32).mean()),3),
            "fallingMean":round(float(falling.mean()),5),
            "fallingPeak":int(falling.max()),
            "dropsPer10k":round(float(10000*(drops>5).mean()),3),
            "dropsPeak":int(drops.max()),"lowerDashMean":round(float(panel.mean()),4) if "Cockpit" in tag else ""})
        if strict:check(d["repeatMean"]<.008,tag+" camera registration")
        if float(d["roof"])>.98:
            check(d["veilMean"]<.05,tag+" rain within tunnel")
            check(d["dropsPer10k"]<1.,tag+" drops within tunnel")
        else:
            check(d["veilMean"]>.023,tag+" no visible scattering")
            if not dry:
                check(d["fallingPer10k"]>.02,tag+" no visible streaks")
                check(d["brightPer10k"]<14,tag+" conspicuous streaks")
        if "Cockpit" in tag:check(d["lowerDashMean"]<.65,tag+" scatter over dashboard")
        paired[tag]=d
    print("Volume frames",len(rows),"matched groups",len(paired))
    check(len(paired)==32,"missing isolation exposures")
    for part in ["Cockpit","Chase"]:
        for venue in ["TK","FJ"]:
            tags=lambda state:[paired[f"{venue}-{state}-{s}-{part}"] for s in ((490,1002) if venue=='FJ' else (193,686))]
            rain,storm=tags("Rain"),tags("Storm")
            mean=lambda group,k:round(sum(x[k] for x in group)/2,3)
            print(venue,part,'ordinary vs storm',[(k,mean(rain,k),mean(storm,k)) for k in ["veilMean","fallingPer10k","brightPer10k"]])
            check(mean(rain,"veilMean")<mean(storm,"veilMean"),"rain/storm separation")
            if venue=="TK":
                dust=tags("Day")
                print("Tokyo dry-night aerosol",part,mean(dust,"veilMean"))
                check(0<mean(dust,"veilMean")<mean(rain,"veilMean"),"dry vs wet aerosol")
    if path:
        with open(path,"w",newline="") as file:
            writer=csv.DictWriter(file,list(rows[0]))
            writer.writeheader();writer.writerows(rows)
    if tests:raise SystemExit("\n".join(tests))
    print("Passed all rain comparisons")
if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument("root",type=Path)
    p.add_argument("--out",type=Path)
    p.add_argument("--strict",action="store_true")
    a=p.parse_args();measure(a.root,a.out,a.strict)
