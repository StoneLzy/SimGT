"""Audit the actual sky rotations and paired images produced by -simSuite vault."""
import argparse
import csv
import datetime as dt
from pathlib import Path

import numpy as np
from PIL import Image

SITES = {"SP": (2, 6), "TK": (9, 10), "PI": (10, 11), "DY": (-4, 12)}
DATE = dt.datetime(2025, 9, 22)
EPOCH = dt.datetime(2000, 1, 1, 12)


def axes(row):
    # Mean sidereal time from J2000. The game uses a precomputed zero point
    # on the selected equinox. Calculate it here from the actual date.
    # https://aa.usno.navy.mil/faq/GAST
    west, zone = SITES[row["venue"]]
    assert zone == int(row["zone"])
    days = (DATE - EPOCH).total_seconds() / 86400 + (float(row["time"]) - west) / 24
    gmst = (18.697374558 + 24.06570982441908 * days) % 24
    angle = np.deg2rad(gmst * 15 + float(row["longitude"]))
    lat = np.deg2rad(float(row["latitude"]))
    east = np.array([-np.sin(angle), np.cos(angle), 0.])
    zenith = np.array([np.cos(angle)*np.cos(lat), np.sin(angle)*np.cos(lat), np.sin(lat)])
    north = np.cross(zenith, east)
    return np.stack([east, zenith, north], axis=1)


def rgb(path):
    with Image.open(path) as pic:
        return np.asarray(pic.convert("RGB"), np.int16)


def measure(root):
    out = []
    with (root/"directions.csv").open() as file:
        directions = list(csv.DictReader(file))
    assert len(directions) == 6
    for d in directions:
        actual = np.array([[float(d[c + axis]) for axis in "xyz"] for c in "efg"])
        error = np.max(abs(axes(d) - actual))
        assert error < 2e-5, (d["venue"], error)
        assert abs(np.linalg.det(actual) + 1.) < 4e-6
        tag = d["venue"] + "-" + d["weather"]
        for lens in range(3):
            name = tag + "-" + str(lens)
            scene = rgb(root/(name + ".png"))
            bare = rgb(root/(name + "-Base.png"))
            delta = (scene - bare).max(2)
            out.append(dict(venue=d["venue"], sky=d["weather"], lens=lens, latitude=d["latitude"],
                            longitude=d["longitude"], time=d["time"], maxAxisError=f"{error:.9f}",
                            cloud=d["cloud"], localGlow=d["town"], peak=int(delta.max()),
                            visiblePixels=int((delta > 6).sum()), visiblePerMegapixel=round(float((delta>6).mean()*1e6),3)))
    classes = {(r["venue"], r["sky"]) for r in out}
    total = {k: sum(r["visiblePixels"] for r in out if (r["venue"], r["sky"])==k) for k in classes}
    assert total["SP","Storm"] == 0 < total["SP","Cloudy"] < total["SP","Day"]
    assert 0 < total["TK","Day"] < total["DY","Day"] < total["PI","Day"]
    print("Sky measurements at three angles per case", sorted(total.items()))
    return out


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("folder", type=Path)
    ap.add_argument("--out", type=Path)
    args = ap.parse_args()
    result = measure(args.folder)
    if args.out:
        with args.out.open("w", newline="") as file:
            writer = csv.DictWriter(file, result[0].keys())
            writer.writeheader()
            writer.writerows(result)
