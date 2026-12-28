"""Measure number-plate sight lines against all exported factory body meshes.

Run .work/py Tests/PlateSight.py [file ...] [--out /path/checks.csv].
No Unity install, gameplay data, screenshots or third-party ray tracer needed.
"""
import argparse
import csv
import math
from pathlib import Path
import re
import sys

import bpy  # Provides mathutils in the project Python environment.
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import numpy as np

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / "SourceArt"))
import detail

angles = ((0, 0), (0, 10), (-30, 5), (30, 5), (-46, 5), (46, 5), (0, 23))
headers = ["model", "side", "lod"] + [f"covered_{a:+d}_{e}_pct" for a, e in angles] + [
    "left_anchor_pct", "right_anchor_pct", "deep_back_pct"]
levels = ("", *detail.levels)


def mounts():
    code = (root / "Assets/Scripts/View/NumberPlates.cs").read_text()
    for line in code.splitlines():
        if "=>new Sites(" not in line:
            continue
        name = line.split('"')[1]
        for side, args in enumerate(re.findall(r"new Mount\(([^)]+)\)", line)):
            items = [s.strip().rstrip("f") for s in args.split(",")]
            primary = list(map(float, items[:6]))
            extra = {s.split(":")[0]: float(s.split(":")[1]) for s in items[6:]}
            assert (primary[3] > 0) == bool(side) and set(extra) <= {"ledge", "outerLedge", "depth", "yaw"}
            yield name, "front" if side else "rear", primary, extra


def donor_rules():
    # Read the simple name, shell and material patterns from the same
    # method as the runtime. Revisit the parser if that method changes.
    code = (root / 'Assets/Scripts/View/NumberPlates.cs').read_text()
    method = code.split('static bool ImportedTag(', 1)[1].split('}', 1)[0]

    def literals(pattern):
        group = re.search(pattern, method, re.S)
        if not group:
            raise ValueError('ImportedTag changed, check plate visibility rules')
        return set(re.findall(r'"([^"]+)"', group.group(1)))

    return (literals(r'if\s*\(p\.name\s+is\s+([^)]+)\)'),
            literals(r'if\s*\(p\.name\s*==\s*"Shell Decals"\)\s*return\s+car\s+is\s+([^;]+);'),
            literals(r'return\s+p\.surface\s+is\s+([^;]+);'))


names, shells, surfaces = donor_rules()


def imported_tag(car, label, material):
    if label in names:
        return True
    if label == 'Shell Decals':
        return car in shells
    return material in surfaces


def body(name, signed_z):
    # Trim to the near half. Skip alternatives, transparent lenses and
    # individual decal triangles whose alpha would occlude empty space.
    sign = math.copysign(1, signed_z)
    vertices, faces = [], []
    car = next((name[:-len(s)] for s in detail.levels if name.endswith(s)), name)
    for label, material, pivot, buf, index in detail.load(name):
        if not label.startswith(b"Shell") or imported_tag(car, label.decode(), material.decode()):
            continue
        mat = material.split(b"@")[0]
        if mat in (b"Clear", b"Glass", b"ClearRed", b"Badges", b"Insignia"):
            continue
        p = (buf["p"] + np.array(pivot, np.float32)) * 1000
        idx = index.reshape(-1, 3)
        ids = idx[(sign * p[:, 2] > abs(signed_z) - 360)[idx].any(axis=1)]
        if not len(ids):
            continue
        keys, remap = np.unique(ids, return_inverse=True)
        faces.extend((remap.reshape(-1, 3) + len(vertices)).tolist())
        vertices.extend(p[keys].tolist())
    assert faces, name
    return BVHTree.FromPolygons(vertices, faces, all_triangles=True)


def hits(tree, points, direction, reach):
    ray = Vector(direction).normalized()
    return 100 * sum(tree.ray_cast(p, ray, reach)[0] is not None for p in points) / len(points)


def measure(tree, name, side, mount, extra):
    y, w, h, z, slope, x = mount
    sign = math.copysign(1, z)
    # The legible face extends to 90% of width and 88% of height.
    # A 0.04 mm bias keeps a flush backing from counting as a blocker.
    turn = math.radians(extra.get("yaw", 0))
    c, s = math.cos(turn), math.sin(turn)

    def local(dx, dy):
        dz = sign * (slope * dy + .04)
        return Vector((x + c * dx + s * dz, y + dy, z - s * dx + c * dz))

    face = [local(dx, dy)
            for dx in np.linspace(-.45*w, .45*w, 47)
            for dy in np.linspace(-.44*h, .44*h, 23)]
    result, blocked = [], False
    for yaw, elevation in angles:
        ray = Vector((math.tan(math.radians(yaw)), math.tan(math.radians(elevation)), sign)).normalized()
        observed = np.array([tree.ray_cast(p, ray, 900)[0] is not None for p in face]).reshape(47, 23)
        result.append(round(100*float(observed.mean()), 3))
        blocked |= bool(observed.any())
    left = right = back = None
    if "ledge" in extra:
        # Reconstruct both tabs including their installed depth and incline.
        length = math.hypot(1, slope)
        edge = .5 * h * length - 10
        base = y + (edge + 10*slope) / length
        mid = z + sign * (edge*slope - 10) / length
        half = max(7, min(14, w*.04))

        def bracket(side, ledge):
            tab = [Vector((x + side*.28*w + dx, base, mid + dz))
                   for dx in np.linspace(-half, half, 11) for dz in range(-3, 4)]
            return round(hits(tree, tab, (0, 1, 0), ledge-base), 3)

        left = bracket(-1, extra["ledge"])
        right = bracket(1, extra.get("outerLedge", extra["ledge"]))
    if "depth" in extra:
        back = round(hits(tree, face, (-s * sign, slope, -c * sign), extra["depth"] + 2.6), 3)
    return [*result, left, right, back], blocked


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("files", nargs="*")
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    requested = set(args.files)
    rows, seen, failures = [], set(), []
    registry = set()
    for source in ("MotorPool", "Garage"):
        text = (root / "Assets/Scripts/Simulation" / (source + ".cs")).read_text()
        registry.update(re.findall(r'new Model\("([A-Za-z0-9]+)"', text))
    for name, side, site, extra in mounts():
        if requested and name not in requested:
            continue
        if side == 'rear':
            assert name not in seen, f'duplicate rear plate {name}'
            seen.add(name)
        for level in levels:
            result, blocked = measure(body(name + level, site[3]), name, side, site, extra)
            row = [name, side, level or "Master", *result]
            rows.append(row)
            if not level and max(result[:7]) > 0:
                print("Factory edge", name, side, *result[:7])
            if blocked or any(v is not None and v < 90 for v in result[7:]):
                failures.append(row)
    if not requested and registry != seen:
        parser.error("plate and vehicle registries differ " + ", ".join(sorted(registry ^ seen)))
    if requested - seen:
        parser.error("unknown model " + ", ".join(sorted(requested - seen)))
    if args.out:
        with args.out.open("w", newline="") as f:
            writer = csv.writer(f, lineterminator="\n")
            writer.writerow(headers)
            writer.writerows(rows)
    print(f"{len(seen)} models, {len(rows) // len(levels)} sites, {len(rows)} surfaces,"
          f" {len(rows)*47*23*len(angles):,} viewing rays")
    for row in failures:
        print("REVIEW", *row)
    if failures or not rows:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
