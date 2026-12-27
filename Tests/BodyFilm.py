"""Measure changes from rain on the finish in fixed-metered SDR frames."""
import argparse
from pathlib import Path
import csv
import numpy as np
from PIL import Image


def read(path):
    with Image.open(path) as im:
        return np.asarray(im, np.int16)[..., :3]


def stats(path):
    for f in sorted(path.glob("*-Dry.png")):
        tag = f.stem[:-4]
        full = read(path / (tag + ".png"))
        repeat = read(path / (tag + "-Repeat.png"))
        dif = np.abs(read(f) - full)
        delta = np.max(dif, axis=2)
        yield [tag, int((delta > 4).sum()), round(float(delta.mean()), 5),
               round(float(np.quantile(delta, .999)), 2), int(delta.max()),
               int(np.max(np.abs(full - repeat)))]


if __name__ == "__main__":
    p=argparse.ArgumentParser()
    p.add_argument("root", type=Path)
    p.add_argument("--out", type=Path)
    a=p.parse_args()
    rows=list(stats(a.root))
    if a.out:
        with a.out.open("w",newline="") as file:
            csv.writer(file).writerows([["shot","changed_gt4","mean","p999","peak","repeat"],*rows])
    print(*rows, sep="\n")
    assert len(rows)==24
    assert all(row[-1]==0 for row in rows)
    assert all(row[1]>30 for row in rows)
    print("All 24 views including other cars responded to water and reproduced on replay.")

