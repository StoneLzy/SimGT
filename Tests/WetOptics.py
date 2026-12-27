"""Paired spray response in final SDR code values, at constant metering.

An A/B renders all cars and wakes, disables suspended water, then keeps
the water but bypasses local optical response. Repeat measures whether
those changes return to the original frame exactly. Raindrops, splashes,
camera, car poses, rain, optics and cloud fields remain active.
"""
import argparse
import csv
from pathlib import Path

import numpy as np
from PIL import Image


def rgb(root, key, suffix=""):
    with Image.open(root / (key + suffix + ".png")) as im:
        return np.asarray(im, np.int16)[..., :3]


def measure(root, key):
    full = rgb(root, key)
    veil = np.abs(full - rgb(root, key, "-Plate")).max(axis=2)
    lamps = np.abs(full - rgb(root, key, "-Ambient")).max(axis=2)
    repeat = np.abs(full - rgb(root, key, "-Repeat")).max(axis=2)
    return (round(float(veil.mean()), 4), round(100*float((veil > 12).mean()), 3),
            round(float(np.percentile(veil, 99.7)), 2),
            round(float(lamps.mean()), 4), int(lamps.max()),
            int(repeat.max()), int((repeat > 0).sum()))


def run():
    cli = argparse.ArgumentParser()
    cli.add_argument("path", type=Path)
    cli.add_argument("--out", type=Path)
    cli.add_argument("--base", type=Path)
    cli.add_argument("--check", action="store_true")
    args = cli.parse_args()
    header = ["shot", "mean_diff", "pct_over12", "p997", "light_mean",
              "light_peak", "repeat_peak", "repeat_pixels"]
    if args.base:
        header += ["base_mean", "base_pct_over12", "base_p997"]
    rows = []
    for plate in sorted(args.path.glob("*-Plate.png")):
        key = plate.stem[:-len("-Plate")]
        rec = [key, *measure(args.path, key)]
        if args.base:
            rec += measure(args.base, key)[:3]
        rows.append(rec)
    if args.out:
        with args.out.open("w", newline="") as f:
            csv.writer(f).writerows([header, *rows])
    for venue in ("Fuji", "Squall", "City", "Marina"):
        block = [x for x in rows if x[0].startswith(venue + "-")]
        assert len(block) == 6, (venue, len(block))
        print(venue, "mean code diffs", *np.round(np.mean([x[1:] for x in block], axis=0), 3))
        if args.check:
            assert all(x[6] == 0 for x in block), [x for x in block if x[6]]
            assert sum(x[5] > 1 for x in block) >= 3, (venue, "missing local light")
            assert sum(x[3] > 2 for x in block) >= 4, (venue, "missing wake")
    print(f"{len(rows)} sets, largest repeat diff {max(x[6] for x in rows)}")


if __name__ == "__main__":
    run()
