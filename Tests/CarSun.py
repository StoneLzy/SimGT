"""Daylight receiver checks for the two player suites suncontact and sunrange.

The pose is from the real countersteering test in Tsukuba. Use 1920x1080
for the vehicle/ground test and 1600x900 for the distance sweep.
"""
from pathlib import Path
import argparse
import csv
from PIL import Image
import numpy as np


def frame(file, expected):
    with Image.open(file) as image:
        assert image.size == expected, (file, image.size)
        return np.asarray(image.convert("L"), np.float32)


def test_sun(root):
    with (root / "suncontact.csv").open() as stream:
        rows = list(csv.DictReader(stream))
    assert len(rows) == 9
    for row in rows:
        key = row["frame"]
        sun = np.array([float(row["sun"+axis]) for axis in "XYZ"])
        assert abs(np.linalg.norm(sun)-1) < .001 and float(row["groundN"]) > .01
        def read(tag):
            return frame(root / f"{key}-{tag}.png", (1920, 1080))
        full, old, open_road, no_cast, again = map(read, ("Full", "Old", "NoGrip", "NoCast", "Repeat"))
        # The old mask on lit and shaded ground, excluding the vehicle itself.
        mask = open_road - old > 5
        assert mask.sum() > 1000, key
        before, after = (int(np.count_nonzero(im[mask] < 4)) for im in (old, full))
        gain = (full[mask]-old[mask]).mean()
        assert after < .2*before and gain > 4, (key, before, after, gain)
        assert (open_road[mask]-full[mask]).mean() > 0.5, "lost contact " + key
        assert np.percentile(abs(full[mask]-again[mask]), 99.99) <= 1, "unstable contact " + key
        # The cast can be hidden by the car or an existing gantry shadow.
        # Check the bearing where the projection is long and fully exposed.
        yy, xx = np.where(no_cast-full > 9)
        if key.startswith("Morning") or key in ("Dusk-High", "Dusk-Track"):
            assert len(xx) > 1000, "missing cast " + key
            origin = np.array([float(row["x0"]),float(row["y0"])])
            direction = np.array([float(row["x1"]),float(row["y1"])]) - origin
            measured = np.array([xx.mean(),yy.mean()]) - origin
            cosine = measured@direction/(np.linalg.norm(direction)*np.linalg.norm(measured))
            assert cosine > .86, (key, cosine)
        print(f"{key}  bottom codes {before} -> {after}, mean lift {gain:.2f}, visible cast {len(xx)}")


def test_range(root):
    for tier in (1, 3):
        values = []
        for metres in (30,72,91,110,145,163,181,202,225,269):
            def read(tag):
                return frame(root/f"Lens-{tier}-{metres:03}-{tag}.png", (1600,900))
            lit = read("Full")
            # The morning roof shadow falls LEFT of the rear tyre. Neighbour
            # patches on the same surface control for exposure and weather.
            def depth(image):
                return float(image[333:376,270:352].mean()-image[390:433,511:593].mean())
            contrast = depth(lit)
            assert contrast > 13, (tier,metres,contrast)
            if metres >= 202:
                assert contrast - depth(read("Static")) > 12, "missing distant moving shadow"
            values.append(contrast)
        print(f"tier {tier} minimum road contrast {min(values):.2f}, 269 m {values[-1]:.2f}")


if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("suncontact", type=Path)
    parser.add_argument("sunrange", type=Path)
    args=parser.parse_args()
    test_sun(args.suncontact)
    test_range(args.sunrange)
