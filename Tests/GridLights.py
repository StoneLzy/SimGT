"""Validate player, grid, manual stop, restart, and dipped-beam photometry.

    .work/py Tests/GridLights.py .work/QA318/gridlights1600 \
        --previous .work/QA317/startfilm1600 --out Docs/Tests/GridLights.csv

All image measurements use the same 1600 by 900 SDR framing. The lamp
coordinates in the log are projections of the emitters, in screen pixels.
"""
import argparse
import csv
from pathlib import Path

import numpy as np
from PIL import Image


def luma(path):
    with Image.open(path) as f:
        assert f.size==(1600,900), path
        return np.asarray(f.convert("RGB"),dtype="f")@np.array((.2126,.7152,.0722),dtype="f")


def glass(image):
    # Measured interior rectangles, excluding the nearly black lamp seals.
    regions=((845,330,919,392),(1293,351,1343,410),(900,472,951,507),
             (1322,476,1354,508),(774,411,799,434))
    return np.array([np.percentile(image[y:v,x:u],(10,50,95,99)) for x,y,u,v in regions])


def main():
    cli=argparse.ArgumentParser()
    cli.add_argument("root",type=Path)
    cli.add_argument("--previous",type=Path)
    cli.add_argument("--out",type=Path)
    a=cli.parse_args()
    log=(a.root/"player.log").read_text()
    assert "CHECK COMPLETE gridlights " in log and "CHECK DRAINED 0" in log and "CHECK FAIL" not in log
    takes={}
    with (a.root/"gridlights.csv").open() as f:
        for record in csv.DictReader(f):
            key=record.pop("run")
            model=record.pop("model")
            take=takes.setdefault(key,{})
            sample={k:float(v) for k,v in record.items()}
            take.setdefault(int(sample["slot"]),[]).append(dict(sample,model=model))
    rows=[]
    for key in ("Rain","Restart","Dry","Team","Day","Cycle"):
        take=takes[key]
        assert len(take)==8
        expected=int(key!="Day")
        manual=key in ("Restart","Dry")
        for car,trace in take.items():
            frames=len(trace)
            assert [int(t["frame"]) for t in trace]==list(range(frames))
            first=trace[0]
            assert first["time"]< -3.22 and first["started"]==0
            go=next(k for k,r in enumerate(trace) if r["started"]==1)
            assert go==(196 if key in ("Rain","Restart") else 98)
            assert first["beam"]==first["travel"]==first["pose"]==first["command"]==expected
            assert all(r["auto"]==expected for r in trace)
            if expected:
                assert all(r["source"]>.4 and r["tail"]>.035 for r in (first,trace[go]))
            else:
                assert all(r["source"]==0 and r["tail"]==0 for r in trace)
            if manual and car==0:
                dark=[r for r in trace if r["travel"]==0]
                assert dark and all(r["source"]==0 and r["tail"]==0 and r["beam"]==0 for r in dark)
                assert trace[go]["travel"]==trace[go]["pose"]==1
            else:
                assert all(r["travel"]==r["pose"]==r["beam"]==expected for r in trace)
                if expected:
                    assert all(r["source"]>.4 and r["tail"]>.035 for r in trace)
            rows.append((key,car,first["model"],frames,
                         *[first[k] for k in ("travel","pose","beam","source","tail")],
                         min(t["source"] for t in trace),trace[go]["source"],trace[go]["tail"]))
        print(key,frames,"frames",len(take),"vehicles",rows[-len(take)][4:])
    first=luma(a.root/"Lamps-Rain-First.png")
    cells=glass(first)
    print("AE86 first frame near, far, bumper pair and flank (p10, p50, p95, p99)")
    if a.previous:
        old=glass(luma(a.previous/"Trueno/00000.jpg"))
        print("Previous",old.round(1))
    print("Current",cells.round(1))
    assert min(cells[:2,3])>236 and min(cells[:2,2])>max(cells[2:,2])
    assert max(cells[2:,1])<min(cells[:2,1])
    # Check light actually received, separately from the log and lens.
    # Two road strips ahead of the player at rest in the chase camera.
    for run in ("Dry","Restart"):
        on,off,back=[luma(a.root/f"Lamps-{run}-{state}.png") for state in ("On","Off","Back")]
        change=np.array([[np.median((img-off)[384:400,x:x+65]) for x in (709,842)]
                          for img in (on,back)])
        print(run,"pavement gain on and restored, left/right",change.round(1))
        assert np.min(change)>10 and np.max(abs(change[0]-change[1]))<9
    if a.out:
        with a.out.open("w",newline="") as f:
            csv.writer(f).writerows([("mode","slot","vehicle","frames","firstLift","firstRecordedLift",
                                      "firstBeam","firstProjector","firstTail","minProjector",
                                      "goProjector","goTail"),*rows])


if __name__=="__main__":
    main()
