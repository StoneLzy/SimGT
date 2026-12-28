"""Audit five lossless views per car from the smokefleet/sprayfleet player suites.

The two liner comparisons separate depth clipping of a plume from an
ordinary change in albedo. Coordinates follow the projected rear tyre,
including changes in wheel diameter and track. Pixel counts flag areas for
visual inspection. An intentionally dark part is not a failed pixel.
"""
import argparse
import csv
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import label


def largest(mask):
    ids, n = label(mask)
    return int(np.bincount(ids.flat)[1:].max()) if n else 0


def audit(folder, rows):
    first = rows[0]
    model = first["car"]
    assert [row["sample"] for row in rows] == ["Full", "LinerOff", "Bare", "AirOff", "Repeat"], model
    for key in ("screenX", "screenY", "diameter", "depth"):
        assert max(abs(float(r[key]) - float(first[key])) for r in rows) < .1, (model, key)
    assert all(int(r["wake"]) > 0 for r in rows if r["sample"] in ("Full", "Repeat")), model
    x, y, d = (float(first[k]) for k in ("screenX", "screenY", "diameter"))
    assert d > 8, (model, d)
    # Lower bumper and both rear contact patches. A second, smaller window
    # isolates the tail of the liner behind the viewer-side rear wheel.
    def load(item):
        with Image.open(folder / f"{model}-{item['sample']}.png") as im:
            a = np.asarray(im, dtype=np.float32)
        return a[..., 0]*.2126 + a[..., 1]*.7152 + a[..., 2]*.0722
    full, liner_off, bare, air_off, repeat = map(load, rows)
    def area(x0, x1, y0, y1):
        return np.s_[max(0, round(y+y0*d)):round(y+y1*d),
                     max(0, round(x+x0*d)):round(x+x1*d)]
    rear = area(-3.7, 1.1, -.95, .82)
    edge = area(-1.38, -.30, .02, .49)
    change = np.minimum(full, repeat) - air_off
    # Rendering a light veil in front of a very dark tyre must not turn
    # nearby dim asphalt into an even darker block. Exclude bright lamps.
    darker = ((np.maximum(full, repeat) < air_off-8) & (air_off < 32))[rear]
    loss = ((liner_off-bare)-(full-air_off))[edge]
    cut = (loss > 12) & ((liner_off-full)[edge] > 12)
    repeat_error = np.abs(full[rear]-repeat[rear])
    return dict(car=model, px_diameter=d, air_lift_px=int((change[rear]>4).sum()),
                new_dark_px=int(darker.sum()), new_dark_max=largest(darker),
                liner_loss_px=int(cut.sum()), liner_loss_max=largest(cut),
                p99_repeat=round(float(np.percentile(repeat_error, 99)), 2))


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("folder", type=Path)
    ap.add_argument("--count", type=int)
    args = ap.parse_args()
    groups = {}
    with (args.folder / "wakes.csv").open() as stream:
        for row in csv.DictReader(stream):
            groups.setdefault(row["car"], []).append(row)
    assert groups and (args.count is None or args.count == len(groups)), len(groups)
    records = [audit(args.folder, rows) for rows in groups.values()]
    out = args.folder / "layers.csv"
    with out.open("w", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=records[0])
        writer.writeheader()
        writer.writerows(records)
    print(out, len(records), "models")
    for key in ("new_dark_max", "liner_loss_max", "p99_repeat"):
        top = sorted(((r[key], r["car"]) for r in records), reverse=True)
        print(key, sum(1 for n, _ in top if n), "nonzero", top[:5])


if __name__ == "__main__":
    main()
