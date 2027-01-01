"""Measure plates and lamps in a -simSuite flicker capture at 720p or 1080p.

    python Tests/Flicker.py new --baseline old --out compare.csv

The RGB tiles are raw bottom-up ReadPixels crops. Resample around the projected
vehicle part on each frame. Brightness is Rec. 709 weighted display code.
RMS measures a frame's departure from its two neighbours. Real changes in
lighting, road spray and occlusion are also present in the Road pass.
"""
import argparse
import csv
from collections import defaultdict
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as source:
        return list(csv.DictReader(source))


def captures(folder):
    groups = defaultdict(list)
    for row in rows(folder / "frames.csv"):
        groups[row["case"], row["pass"]].append(row)
    for key, frames in groups.items():
        assert [int(f["n"]) for f in frames] == list(range(40)), key
        assert all(float(f["sky"]) > 0 and np.isfinite(float(f["sky"])) for f in frames), key
    return groups


def part_stats(images, frames, stable, part, half_width, half_height):
    dy, dx = np.mgrid[-half_height:half_height, -half_width:half_width] + .5
    patches = []
    for image, frame in zip(images, frames):
        x, y = float(frame[part+"X"]), float(frame[part+"Y"])
        u, v = int(x), int(y)
        # Work on a small window so that cubic prefiltering stays local.
        patch = image[v-half_height-2:v+half_height+3, u-half_width-2:u+half_width+3]
        assert patch.shape == (2*half_height+5, 2*half_width+5), (frame["case"], part)
        xy = (dy+y-v+half_height+1.5, dx+x-u+half_width+1.5)
        patches.append(map_coordinates(patch, xy, order=3, mode="nearest"))
    values = np.stack(patches)
    change = (values[1:-1] - .5*(values[:-2]+values[2:]))[stable]
    return (np.sqrt(np.mean(change**2)), np.percentile(np.abs(change), 99),
            values.mean(), np.std(values, axis=(1, 2)).mean())


def measure(folder, key, frames):
    stem = "-".join(key)
    with Image.open(folder / (stem+"-15.png")) as screenshot:
        assert screenshot.size in {(1280, 720), (1920, 1080)}, screenshot.size
        large = screenshot.height == 1080
    rgb = np.stack([np.fromfile(folder / f"{stem}-{i:02}.rgb", np.uint8).reshape(270, 512, 3)
                    for i in range(len(frames))])
    brightness = rgb @ np.float32([.2126, .7152, .0722])
    # Treat a changing brake state separately from a flashing light.
    moving = np.abs(np.diff([float(f["stop"]) for f in frames])) >= .001
    stable = ~(moving[1:] | moving[:-1])
    assert stable.any(), key
    offsets = [np.hypot(float(f["jitterX"]), float(f["jitterY"])) for f in frames]
    plate = part_stats(brightness, frames, stable, "plate", *((36, 13) if large else (24, 9)))
    lamp = part_stats(brightness, frames, stable, "lamp", *((24, 18) if large else (16, 12)))
    return (stable.sum(), max(offsets), *plate, *lamp)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("capture", type=Path)
    parser.add_argument("--baseline", type=Path)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    runs = [args.capture] if not args.baseline else [args.baseline, args.capture]
    data = [captures(folder) for folder in runs]
    assert data[0] and data[0].keys() <= data[-1].keys()
    result = []
    for key in data[-1]:
        if key[1] == "Cabin":
            continue
        for folder, samples in zip(runs, data):
            if key not in samples:
                continue
            for a, b in zip(samples[key], data[-1][key]):
                assert a["car"] == b["car"]
                for name in ("time", "station", "stop", "lamp", "plateX", "plateY", "lampX", "lampY"):
                    assert abs(float(a[name])-float(b[name])) < .001, (key, a["n"], name)
            result.append((*key, folder.name, *measure(folder, key, samples[key])))
    with args.out.open("w", newline="") as out:
        writer = csv.writer(out)
        writer.writerow(("case", "pass", "version", "stable", "max_offset", "plate_rms",
                         "plate_99", "plate_mean", "plate_contrast", "lamp_rms", "lamp_99",
                         "lamp_mean", "lamp_contrast"))
        writer.writerows(result)
    print(len(result), "measurements in", args.out)


if __name__ == "__main__":
    main()
