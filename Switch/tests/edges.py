"""Match pre-HUD renders to a 2x2 supersampled host reference at fixed AI ticks."""
import csv
from pathlib import Path
import sys

import numpy as np
from PIL import Image


def luma(path):
    with Image.open(path) as im:
        if im.size != (1280,720):
            raise ValueError(f"Unexpected size {path}")
        return np.array(im.convert("L"),dtype=np.float32)


def scores(folder):
    # With NX_COMPARE_HIGH=1 (0.3.2+), aa=0 is standard ON and aa=1 is HIGH.
    previous = {}
    for index in [*range(241,249),551,826,1394,1760,2100]:
        ref=luma(folder/"ref"/f"nx-{30000+index}.png")
        regions={"scene":np.s_[:,:],"car":np.s_[320:570,476:804]}
        if index<=248:
            regions["fence"]=np.s_[115:235,0:450]
        for i,height in enumerate((540,540,720,720)):
            frame=folder/"test"/f"nx-{30000+2271*i+index}.png"
            error=luma(frame)-ref
            for name,region in regions.items():
                # Temporal difference of the residual, not raw motion between images.
                delta=None
                if 241<index<=248:
                    delta=np.sqrt(np.mean((error[region]-previous[i][region])**2))
                yield dict(frame=index, height=height, aa=i%2, region=name,
                           rmse=round(float(np.sqrt(np.mean(error[region]**2))),4),
                           temporal=round(float(delta),4) if delta is not None else None)
            if index<=248: previous[i]=error


def report(folder):
    rows=list(scores(folder))
    with (folder/"edges.csv").open("w",newline="") as stream:
        writer=csv.DictWriter(stream,fieldnames=rows[0],lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    for height in (540,720):
        for region in ("scene","car","fence"):
            sample=[r for r in rows if r["height"]==height and r["region"]==region]
            for key in ("rmse","temporal"):
                values=[np.mean([r[key] for r in sample if r["aa"]==aa and r[key] is not None])
                        for aa in (0,1)]
                print(f"{height} {region:>6} {key:>8} {values[0]:.2f} -> {values[1]:.2f} "
                      f"({100*(values[1]/values[0]-1):+.1f}%)")


if __name__=="__main__":
    report(Path(sys.argv[1]))
