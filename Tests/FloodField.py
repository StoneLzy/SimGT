"""Inspect the actual emitted lamp fields at 1 m spacing on five track lines.
The packed grid stores scene-linear relative illuminance, not measured lux.
"""
import argparse
import csv
from pathlib import Path
import struct
import zlib

import numpy as np
from scipy.ndimage import map_coordinates

ROOT = Path(__file__).resolve().parents[1]
COURSES = ROOT / "Assets/Resources/Courses"


def survey(code, root):
    data = (root / (code + "Night.bytes")).read_bytes()
    version, width, lookup, count, x, z, scale = struct.unpack_from("<4s3i3f", data)
    assert version in (b"SGN2", b"SGN5")
    p = 28 + 32 * count
    spans = struct.unpack_from("<i", data, p)[0]
    p += 4 + 32 * spans + 4 * lookup**2
    grid = np.frombuffer(zlib.decompress(data[p:], -15), "u1").reshape(width, width, 4 if version == b"SGN5" else 2)
    path = COURSES / (code + ".bytes")
    n = int(np.fromfile(path, "<i4", count=2)[1])
    road = np.fromfile(path, "<f4", count=15*n, offset=32).reshape(-1, 15)[:, :2]
    delta = np.roll(road, -1, axis=0) - np.roll(road, 1, axis=0)
    side = delta[:, ::-1] * [1., -1.] / np.maximum(.001, np.linalg.norm(delta, axis=1))[:, None]
    lanes = []
    for offset in (-6, -3, 0, 3, 6):
        index = ((road + offset*side - [x, z])*(width*scale) - .5).T[::-1]
        assert index.min() > 0 and index.max() < width-1
        field = map_coordinates(grid[:, :, 0].astype("f")/255, index, order=1)**2*1.82
        assert np.isfinite(field).all()
        q = np.percentile(field, [0, 1, 10, 50, 90, 99, 100])
        result = dict(track=code, offset=offset, samples=n, masts=count)
        result.update({k: round(float(v), 5) for k,v in zip(["minimum","p01","p10","median","p90","p99","maximum"], q)})
        result["darkMetres"] = int((field < .01).sum())
        lanes.append(result)
    return lanes


def measure(original):
    rows = []
    for code in ("YM", "DY"):
        current = survey(code, COURSES)
        previous = survey(code, original) if original else None
        for j, item in enumerate(current):
            if previous:
                item.update({"previous"+k[0].upper()+k[1:]:v for k,v in previous[j].items()
                             if k in ("minimum","p10","median","p90","maximum","darkMetres")})
            assert item["darkMetres"] == 0 and .19 < item["median"] < .84
            assert item["maximum"] < 1.25
        print(code, current[2])
        assert current[2]["p10"] > .3
        assert current[2]["p90"]/current[2]["p10"] < 1.85
        rows.extend(current)
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--original", type=Path)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    data = measure(args.original)
    if args.out:
        with args.out.open("w", newline="") as file:
            w = csv.DictWriter(file, data[0].keys())
            w.writeheader()
            w.writerows(data)
