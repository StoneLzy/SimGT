"""Verify the actual headlight projection under matched night exposure.

Use -simSuite beamdrive on the standalone player. The source lenses stay on.
Off disables the emitted local light, its road return and air scattering. A
short repeat on three circuits checks for accidental camera or timing shifts.
"""
from pathlib import Path
import argparse
import csv
import re

import numpy as np
from PIL import Image


def read(path):
    with Image.open(path) as image:
        return np.asarray(image.convert("L"), dtype=np.float32)


def stats(folder, name):
    def sample(tag):
        return read(folder / f"{name}-{tag}.png")

    on = sample("On")
    off = sample("Off")
    delta = on - off
    h, w = on.shape
    assert h * 16 == w * 9 and np.std(on) > 3, name
    again = folder / f"{name}-Again.png"
    repeat = np.abs(on - sample("Again")).mean() if again.exists() else None
    forward = delta[h*34//100:h*76//100, w//5:4*w//5]
    return dict(scene=name, width=w, height=h,
                gain_avg=round(float(delta.mean()), 4),
                centre_p99=round(float(np.percentile(forward, 99)), 2),
                lit_pct=round(100*float((delta >= 5).mean()), 4),
                negative_pct=round(100*float((delta < -4).mean()), 4),
                new_clip_pct=round(100*float(((on >= 252) & (off < 252)).mean()), 4),
                repeat_mae=round(float(repeat), 5) if repeat is not None else "")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("folder", type=Path)
    parser.add_argument("--out", type=Path)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    names = sorted(f.stem[:-3] for f in args.folder.glob("*-On.png"))
    assert names
    rows = [stats(args.folder, name) for name in names]
    if args.out:
        with args.out.open("w", newline="") as dest:
            writer = csv.DictWriter(dest, fieldnames=rows[0].keys())
            writer.writeheader()
            writer.writerows(rows)
    for r in rows:
        print(*r.values())
    if args.check:
        text = Path("Assets/Scripts/Simulation/Tracks.cs").read_text()
        codes = re.findall(r'"(\w+)"', re.search(r'\bCode=\{([^}]+)\}', text)[1])
        assert codes
        assert {f"{c}-Chase" for c in codes}.issubset(names)
        for view in ("Free", "Cockpit", "Chase"):
            assert len([r for r in rows if r["scene"].endswith(view) and r["repeat_mae"] != ""]) >= 3
        for r in rows:
            assert r["lit_pct"] > .01 and r["gain_avg"] > 0, r
            assert r["new_clip_pct"] < 1, r
            if r["repeat_mae"] != "":
                assert r["repeat_mae"] < .15, r


if __name__ == "__main__":
    main()
