"""Measure real player pixels when stepping a frozen car to the next mesh."""
from pathlib import Path
import argparse
import csv
import numpy as np
from PIL import Image


def capture(folder):
    with (folder/"coach.csv").open() as csv_file:
        log=list(csv.DictReader(csv_file))
    assert len(log)==48,"incomplete capture"
    for row in log:
        prefix="{slot}-{model}-{stage}-{angle}".format(**row)
        def image(name):
            with Image.open(folder/f"{prefix}-{name}.png") as im:
                return np.asarray(im).astype(np.int16)
        x=image("Fine")
        y=image("Next")
        repeat=image("Repeat")
        assert x.shape==(int(row["height"]),int(row["width"]),3)
        assert x.min()!=x.max()
        delta=np.abs(x-y).max(axis=2)
        offset=np.abs(x-repeat).max(axis=2)
        yield {**row,
            "mean_peak":round(float(delta.mean()),4),
            "large_pct":round(float((delta>=32).mean()*100),4),
            "extreme_pct":round(float((delta>=80).mean()*100),4),
            "repeat_pct":round(float((offset!=0).mean()*100),4),
            "repeat_max":int(offset.max())}


def compare(current,original):
    assert len(original)==len(current)
    for row,base in zip(current,original):
        for key in ("model","slot","stage","angle","width","height"):
            assert row[key]==base[key],(key,row[key],base[key])
        assert abs(float(row["px_per_m"])-float(base["px_per_m"]))<=.2
        for key in ("mean_peak","large_pct","extreme_pct"):
            row[key+"_old"]=base[key]


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("folder",type=Path)
    parser.add_argument("--base",type=Path)
    parser.add_argument("--out",type=Path)
    parser.add_argument("--check",action="store_true")
    args=parser.parse_args()
    current=list(capture(args.folder))
    if args.base:
        if args.base.is_file():
            with args.base.open() as f:base=list(csv.DictReader(f))
        else:base=list(capture(args.base))
        compare(current,base)
    for stage in ("1","2","3"):
        subset=[r for r in current if r["stage"]==stage]
        print("stage",stage)
        for name in ["mean_peak","large_pct","extreme_pct","repeat_pct","repeat_max"]:
            values=[r[name] for r in subset]
            ix=np.argmax(values)
            peak=subset[ix]
            old=[float(r.get(name+"_old",0)) for r in subset]
            print(f"  {name:15} mean {np.mean(values):8.4f}   worst {max(values):8.4f}  {peak['model']:10} {peak['angle']}  baseline {np.mean(old):8.4f}")
        if args.check:
            assert len(subset)==16 and len(set(r["model"] for r in subset))==8
            assert max(r["repeat_max"] for r in subset)==0,"non-repeatable lighting, pose or lens"
            # Adjacent tiers are forced simultaneously for every component.
            # Normal racing staggers the changes and uses a smaller footprint.
            i=int(stage)-1
            for key,mean_limit,peak_limit in [
                ("large_pct",(.94,1.32,2.25),(2.25,2.75,4.75)),
                ("extreme_pct",(.23,.36,.55),(.58,.8,1.2))]:
                mean=np.mean([r[key] for r in subset])
                worst=max(subset,key=lambda row:row[key])
                assert mean<mean_limit[i] and worst[key]<peak_limit[i],(key,mean,worst)
                if args.base:
                    old=np.mean([float(r[key+"_old"]) for r in subset])
                    assert mean<.73*old,(stage,key,mean,old)
    if args.out:
        with args.out.open("w",newline="") as f:
            writer=csv.DictWriter(f,fieldnames=list(current[0].keys()))
            writer.writeheader()
            writer.writerows(current)


if __name__=="__main__":main()
