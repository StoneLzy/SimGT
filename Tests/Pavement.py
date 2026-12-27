"""Compare dry aggregate and directional reflections in standalone SDR captures.

After running nightfall at 1600x900 and lightparts at 1920x1080 on each build:
    .work/py Tests/Pavement.py .work/QA315 .work/QA316 --out .work/AAfix/pavement.csv

The camera sees several competing sources, including the car following the
camera. The four renders of each site isolate them without subtracting
nonlinear display values as if they were a sum of physical light energies.
"""
import argparse
import csv
from pathlib import Path

import numpy as np
from PIL import Image


# Rectangles in a 412x232 inspection view. Never select pixels by their
# brightness. The same boxes are used with and without direct illumination.
NEAR = ((102,190,141,224),(269,191,289,224))
CASES = {
    "DYDay-1": ((136,193,159,223),(273,166,324,211)),
    "SPDay-1": NEAR,
    "SPStorm-1": NEAR,
    "TKDay-1": NEAR,
    "TKDay-4": NEAR,
    "TKStorm-1": NEAR,
    "TKStorm-4": NEAR,
    "YM-Chase": NEAR,
    "TK-Chase": NEAR,
    "Rain-Chase": NEAR,
}
THROW = {
    "DYDay-1": ((230,102,256,116),),
    "SPDay-1": ((183,95,224,104),),
    "SPStorm-1": ((183,95,224,104),),
    "TKDay-1": ((172,96,196,105),),
    "TKDay-4": ((170,104,189,115),),
    "TKStorm-1": ((172,96,196,105),),
    "TKStorm-4": ((170,104,189,115),),
    "YM-Chase": ((166,95,189,106),),
    "TK-Chase": ((164,99,189,108),),
    "Rain-Chase": ((164,99,189,108),),
}
# A puddle, a diffuse wheel track and a painted line, each on a distinct
# region of interest. No resampling, histogram matching or auto contrast.
FEATURES = {
    "Rain-Chase": {"standingWater": ((134,174,154,221),)},
    "TKStorm-1": {"standingWater": ((268,135,280,156),)},
    "TKDay-4": {"lineAndAsphalt": ((74,178,118,200),)},
    "SPStorm-1": {"standingWater": ((249,109,267,157),)},
}
GRID = {
    "Start-0-R35-068": {"sun":((61,114,93,126),),"shade":((311,117,389,190),)},
    "Start-1-Trueno-068": {"rain":((326,119,388,176),)},
    "Start-2-LeMans-068": {"dusk":((313,120,385,182),)},
    "Start-3-Abarth-068": {"cloud":((8,111,92,184),)},
    "Start-4-R34-068": {"rain":((53,130,101,182),),"reflection":((351,134,378,149),)},
}


def read(path):
    with Image.open(path) as image:
        assert image.size in ((1600,900),(1920,1080)), path
        rgb = np.asarray(image,dtype=np.float32)[:,:,:3]
    return rgb[:,:,0]*.2126+rgb[:,:,1]*.7152+rgb[:,:,2]*.0722


def region(image, rects):
    h,w = image.shape
    windows = []
    for x0,y0,x1,y1 in rects:
        windows.append(image[round(h*y0/232):round(h*y1/232),round(w*x0/412):round(w*x1/412)])
    return windows


def stats(parts):
    values = np.concatenate([p.ravel() for p in parts])
    low,mid,hi,peak = np.percentile(values,[10,50,90,99])
    # A symmetric difference rejects the macroscopic light gradient.
    bands = [p[1:-1,1:-1]-.25*(p[1:-1,2:]+p[1:-1,:-2]+p[2:,1:-1]+p[:-2,1:-1]) for p in parts]
    detail = np.median(abs(np.concatenate([p.ravel() for p in bands])))
    return dict(pixels=len(values),p10=low,p50=mid,p90=hi,p99=peak,
                detail=detail,normalisedDetail=detail/max(8.,mid))


def capture(root, key):
    night = key in ("DYDay-1","SPDay-1","SPStorm-1","TKDay-1","TKDay-4","TKStorm-1","TKStorm-4")
    suite = root / ("nightfall1600" if night else "lightparts1920")
    log = (suite / "player.log").read_text()
    assert "CHECK DRAINED 0" in log and "CHECK FAIL" not in log, suite
    suffix = ("-Base","-Lamp","-Beam","-Full","-Repeat") if night else ("-Sky","-Fixture","-Beams","")
    areas = {"near":CASES[key],"ahead":THROW[key],**FEATURES.get(key,{})}
    all_lights = None
    for mode,tag in zip(("sky","poles","beams","all","repeat"),suffix):
        image = read(suite / (key+tag+".png"))
        if mode=="all":
            all_lights=image
        for area,boxes in areas.items():
            pixels=region(image,boxes)
            if mode=="repeat":
                difference=max(np.abs(a-b).mean() for a,b in zip(pixels,region(all_lights,boxes)))
                assert difference<.16, (suite,key,area,difference)
            yield dict(build=root.name,key=key,region=area,mode=mode,**stats(pixels))


def run():
    parser=argparse.ArgumentParser()
    parser.add_argument("roots",type=Path,nargs="+")
    parser.add_argument("--out",type=Path)
    parser.add_argument("--single",choices=CASES)
    parser.add_argument("--grid",action="store_true",help="also read startlens at 1920x1080")
    args=parser.parse_args()
    rows=[]
    print("8-bit display luma, medians. Sky, poles only, headlights only, all, road ahead, local detail.")
    for key in ([args.single] if args.single else CASES):
        for root in args.roots:
            obs=list(capture(root,key))
            rows.extend(obs)
            near=[r["p50"] for r in obs if r["region"]=="near" and r["mode"]!="repeat"]
            ahead=next(r["p50"] for r in obs if r["region"]=="ahead" and r["mode"]=="all")
            detail=next(r["normalisedDetail"] for r in obs if r["region"]=="near" and r["mode"]=="all")
            print(f"{root.name:8} {key:12}"," ".join(f"{v:6.1f}" for v in (*near,ahead)),f" {100*detail:5.2f}%")
    if args.grid:
        print("Start grid, fixed frame at 30 Hz. Median, 99th percentile and relative local detail.")
        for mark,areas in GRID.items():
            for root in args.roots:
                suite=root/"startlens1920"
                assert "CHECK DRAINED 0" in (suite/"player.log").read_text()
                image=read(suite/(mark+".png"))
                for area,boxes in areas.items():
                    obs=stats(region(image,boxes))
                    rows.append(dict(build=root.name,key=mark,region=area,mode="all",**obs))
                    print(f"{root.name:8} {mark:20} {area:12} {obs['p50']:6.1f} {obs['p99']:6.1f} {100*obs['normalisedDetail']:5.2f}%")
    if args.out:
        with args.out.open("w",newline="") as f:
            out=csv.DictWriter(f,fieldnames=list(rows[0]))
            out.writeheader()
            for row in rows:
                out.writerow({k:round(float(v),5) if isinstance(v,(np.floating,float)) else v for k,v in row.items()})


if __name__=="__main__":
    run()
