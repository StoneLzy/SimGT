"""Continuous end-to-end camera and weather readings on an accelerated 24 hour clock."""
import argparse
import csv
from pathlib import Path
import numpy as np


def quantify(folder):
    a=np.genfromtxt(folder/"sun.csv",delimiter=",",names=True)
    assert a.size>8600 and np.isfinite(a.tolist()).all()
    t=a["sim"]
    assert t[0]<.2 and t[-1]>721.8 and np.abs(np.diff(t)-1/12).max()<.0002
    assert np.min(a["hour"])<.01 and np.max(a["hour"])>23.99
    x=np.stack([a["gainR"],a["gainG"],a["gainB"]])
    assert x.min()>0 and x.max()<4
    ev=np.log2(a["base"]*x[1])
    white=np.log2(x[[0,2]]/x[1])
    step=np.abs(np.diff(ev))
    tint=np.abs(np.diff(white))
    assert step.max()<.211 and tint.max()<.044, (folder,step.max(),tint.max())
    assert np.min(a["night"])==0 and np.max(a["night"])==1 and np.max(a["lamps"])==1
    if "storm" in folder.name:
        assert np.max(a["rain"])>1.6 and np.max(a["water"])>.98
    else:
        assert np.min(a["beams"])==0 and np.max(a["cover"])>.975
    return [folder.name,len(t),*np.round([ev.min(),ev.max(),step.max(),t[step.argmax()],
        tint.max(),np.abs(np.diff(a["lamps"])).max(),a["rain"].max(),a["water"].max()],5)]


if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("folders",nargs="+",type=Path)
    p.add_argument("--out",type=Path)
    args=p.parse_args()
    rows=[]
    for f in args.folders:
        row=quantify(f)
        print(*row)
        rows.append(row)
    if args.out:
        with args.out.open("w",newline="") as stream:
            csv.writer(stream).writerows([["run","frames","ev_min","ev_max","ev_max_delta","when_s",
            "wb_max_delta","lamp_power_delta","peak_rain","peak_film"],*rows])

