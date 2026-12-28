"""Test installed registrations against exported meshes with donor plates hidden.

Run .work/py Tests/PlateFleet.py [keys ...] [--models path] [--out path.csv].
--models overlays a staging directory on top of Assets/Resources/Models.
The factory shell, hood trim and wings are sampled at each authored LOD.
A mask per interchangeable part lets us check 81 legal lower-body/wing
combinations without tracing the same geometry 81 times. Results are per
plate and LOD. 'worst' columns are maxima over compatible configurations.
This measures opaque mesh sight lines, not transparency, suspension travel
or shader deformation. Use the in-game plate study to check those cases.
"""
import argparse
import csv
import itertools
import math
from pathlib import Path
import re
import sys

import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

ROOT = next(p for p in Path(__file__).resolve().parents if (p / 'Tests/PlateSight.py').is_file())
sys.path[:0] = [str(ROOT / 'Tests'), str(ROOT / 'SourceArt')]
import detail
from PlateSight import angles, imported_tag, levels, mounts

SKIP = {'Glass', 'Clear', 'ClearRed', 'Badges', 'Insignia', 'Dials',
        'Telemetry', 'SweepA', 'SweepB', 'SideMirror'}
N = 47 * 23
CHOICES = list(itertools.product(range(3), repeat=4))
HEAD = ['model', 'side', 'lod', 'hidden_triangles',
        *[f'factory_{a:+d}_{e}_pct' for a, e in angles],
        'factory_edge_pct', 'worst_face_pct', 'worst_edge_pct', 'blocked_choices',
        'first_blocked_front_side_rear_wing', 'back_pct', 'back_p90_mm',
        'left_tab_pct', 'right_tab_pct', 'state']


def geometry(part):
    _, _, pivot, v, f = part
    return (v['p'] + np.asarray(pivot, 'f')) * 1000, f.reshape(-1, 3)


def triangle_sets(parts, sign, low, high):
    groups = []
    for p, f in parts:
        if np.any(p.max(0) < low) or np.any(p.min(0) > high):
            continue
        # Keep crossing triangles even when all their vertices are outside.
        depth = p[:, 2] * sign
        stop = low[2] if sign > 0 else -high[2]
        q = f[(depth >= stop)[f].any(1)]
        if len(q):
            groups.append(p[q])
    if not groups:
        return None
    world = rtcore_scene.EmbreeScene()
    mesh = TriangleMesh(world, np.concatenate(groups))
    return world, mesh


def distance(scene, origins, ray):
    if scene is None:
        return np.full(len(origins), np.inf)
    rays = np.broadcast_to(ray / np.linalg.norm(ray), origins.shape).astype('f').copy()
    return scene[0].run(np.ascontiguousarray(origins, dtype='f'), rays, query='DISTANCE')


def layout(mount, options):
    y, width, height, z, slope, x = mount
    sign = np.sign(z)
    angle = math.radians(options.get('yaw', 0))
    c, s = math.cos(angle), math.sin(angle)
    centre = np.array([x, y, z])
    right = np.array([c, 0, -s])
    up = np.array([sign * slope * s, 1, sign * slope * c]) / math.hypot(1, slope)
    normal = np.array([sign * s, -slope, sign * c]) / math.hypot(1, slope)
    height /= up[1]
    dx, dy = np.meshgrid(np.linspace(-.45, .45, 47) * width,
                         np.linspace(-.44, .44, 23) * height, indexing='ij')
    face = centre + dx.reshape(-1, 1) * right + dy.reshape(-1, 1) * up
    # Match all 16 rounded segments, including their long straight spans.
    h, w = height / 2, width / 2
    r = min(8., h * .125)
    j = np.arange(16)
    sector = j // 4
    theta = (sector + j % 4 / 3) * math.pi / 2
    ux = np.where((sector == 0) | (sector == 3), w-r, r-w) + np.cos(theta)*r
    uy = np.where(sector < 2, h-r, r-h) + np.sin(theta)*r
    edge = centre + ux[:, None] * right + uy[:, None] * up
    spans = []
    for a, b in zip(edge, np.roll(edge, -1, 0)):
        spans.append(np.linspace(a, b, max(2, math.ceil(np.linalg.norm(b-a)/3)), endpoint=False))
    return centre, up, normal, np.vstack([face, *spans]) + normal * .04


def anchors(scene, wing, mount, options, centre, up, normal):
    # The solid block sits inside the 7 mm folded outer lip. Keep the
    # support grid off its rounded corners. Its position includes yaw.
    width, height = mount[1], mount[2] / up[1]
    inset = min(8., height * .075)
    dx, dy = np.meshgrid(np.linspace(-.48, .48, 47) * (width - 2*inset),
                         np.linspace(-.46, .46, 23) * (height - 2*inset))
    pts = centre + dx.reshape(-1, 1)*np.cross(up, normal) + dy.reshape(-1, 1)*up
    depth = np.minimum(distance(scene, pts, -normal), distance(wing, pts, -normal))
    pct = 100 * (depth <= options.get('depth', 18) + 2.6).mean()
    p90 = np.percentile(np.minimum(depth, 1000.), 90)
    tabs = []
    if 'ledge' in options:
        w, h = mount[1:3]
        base = centre + up * (.5*h/up[1] - 10) - normal * 10
        half = max(7., min(14., w*.04))
        for side, key in [(-1, 'ledge'), (1, 'outerLedge')]:
            pts = np.array([base + [side*.28*w + dx, 0, dz]
                            for dx in np.linspace(-half, half, 11) for dz in range(-3, 4)])
            d = np.minimum(distance(scene, pts, np.array([0, 1, 0])),
                           distance(wing, pts, np.array([0, 1, 0])))
            tabs.append(100*(d <= options.get(key, options['ledge']) - base[1]).mean())
    support = min(tabs) if tabs else pct
    return support, [round(pct, 3), round(p90, 2), *([round(t, 3) for t in tabs] or ['', ''])]


def viewpoint(car, side, level, mount, options, shell, extras, hidden):
    centre, up, normal, points = layout(mount, options)
    sign = np.sign(mount[3])
    reach = max(380, options.get('depth', 18) + 12)
    rays = np.array([[math.tan(math.radians(yaw)), math.tan(math.radians(pitch)), sign]
                     for yaw, pitch in angles])
    ends = 900 * rays / np.linalg.norm(rays, axis=1, keepdims=True)
    low = points.min(0) + np.minimum(ends.min(0), -reach)
    high = points.max(0) + np.maximum(ends.max(0), reach)
    high[1] = max(high[1], options.get('ledge', 0), options.get('outerLedge', 0))
    fixed = triangle_sets(shell, sign, low, high)
    if fixed is None:
        raise ValueError(f'{car} {side} {level} has no body around plate')
    # R18's small identification strip is mounted to the rear wing.
    # Any fitted wing may be the mechanical support. An optional splitter
    # cannot make up for a bracket that floats on the factory car.
    movable = {k: triangle_sets(v, sign, low, high) for k, v in extras.items()}
    support, backing = min((anchors(fixed, movable[k], mount, options, centre, up, normal)
                            for k in (7, 8, 9)), key=lambda a: (a[0], -a[1][1]))

    def mask(scene):
        if scene is None:
            return np.zeros((len(angles), len(points)), dtype=bool)
        return np.asarray([distance(scene, points, ray) <= 900 for ray in rays])

    fixed_hits = mask(fixed)
    by_part = {k: mask(scene) for k, scene in movable.items()}
    # Group combinations with identical occluders; retain raw rim coverage.
    cache = {}
    blocked = 0
    first = ''
    worst_face = worst_edge = 0.
    active = {k for k, v in by_part.items() if v.any()}
    for front, skirt, rear, wing in CHOICES:
        key = tuple(k for k in (front, 2+skirt if skirt else 0, 4+rear if rear else 0, 7+wing) if k in active)
        if key not in cache:
            obs = fixed_hits.copy()
            for k in key:
                obs |= by_part[k]
            raw = 100 * obs[:, :N].mean(1)
            rim = 100 * obs[:, N:].mean(1).max()
            error = bool(obs[:, :N].any())
            cache[key] = raw, rim, error
        raw, rim, error = cache[key]
        if not any((front, skirt, rear, wing)):
            stock = [round(p, 3) for p in [*raw, rim]]
        worst_face = max(worst_face, raw.max())
        worst_edge = max(worst_edge, rim)
        if error:
            blocked += 1
            if not first:
                first = f'{front}/{skirt}/{rear}/{wing}'
    state = 'blocked' if blocked else 'support' if support < 90 else 'ok'
    return [car, side, level or 'Master', hidden, *stock, round(worst_face, 3),
            round(worst_edge, 3), blocked, first, *backing, state]


def rows(car, sites, kits, emblems, models):
    if set(kits) != set(range(1, 7)):
        raise ValueError(f'expected six {car} parts in RoadKits, got {sorted(kits)}')
    for level in levels:
        fixed = []
        if level != 'Field':
            fixed.extend(emblems)
        extras = {**kits, 7: [], 8: [], 9: []}
        hidden = 0
        for part in detail.load(car + level, models):
            label, mat = part[0].decode(), part[1].decode()
            kind = mat.split('@', 1)[0]
            if imported_tag(car, label, mat):
                hidden += len(part[4]) // 3
                continue
            if label.startswith(('OEM', 'Steering', 'Cabin', 'Hardtop ', 'Lift')) or label in ('Splitter', 'Roundel') or kind in SKIP:
                continue
            if label in ('Spoiler', 'Blade'):
                extras[8 if label == 'Spoiler' else 9].append(geometry(part))
            elif kind in ('Factory', 'FactoryBase', 'StopBar'):
                extras[7].append(geometry(part))
            else:
                fixed.append(geometry(part))
        for side, site, options in sites:
            yield viewpoint(car, side, level, site, options, fixed, extras, hidden)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('keys', nargs='*')
    parser.add_argument('--models', type=Path)
    parser.add_argument('--out', type=Path)
    args = parser.parse_args()
    if args.models and not args.models.is_dir():
        parser.error('missing overlay directory')
    registry = set()
    for name in ('Garage', 'MotorPool'):
        code = (ROOT / f'Assets/Scripts/Simulation/{name}.cs').read_text()
        registry.update(re.findall(r'new Model\("([A-Za-z0-9]+)"', code))
    table, kits, emblems = {}, {}, {}
    for car, side, site, options in mounts():
        if any(row[0] == side for row in table.get(car, ())):
            parser.error(f'duplicate {car} {side} mount')
        table.setdefault(car, []).append((side, site, options))
    if set(table) != registry:
        parser.error('plate and vehicle registries differ ' + ', '.join(sorted(set(table) ^ registry)))
    if set(args.keys) - registry:
        parser.error('unknown model ' + ', '.join(sorted(set(args.keys) - registry)))
    for part in detail.load('RoadKits', args.models):
        car, index = part[0].decode().rsplit('-', 1)
        kits.setdefault(car, {}).setdefault(int(index), []).append(geometry(part))
    for part in detail.load('Emblems', args.models):
        emblems.setdefault(part[0].decode(), []).append(geometry(part))
    results = []
    for car in (args.keys or table):
        results.extend(rows(car, table[car], kits.get(car, {}), emblems.get(car, []), args.models))
    if args.out:
        with args.out.open('w', newline='') as f:
            writer = csv.writer(f, lineterminator='\n')
            writer.writerow(HEAD)
            writer.writerows(results)
    failures = [row for row in results if row[-1] != 'ok']
    print(f'{len(args.keys or table)} cars, {len(results)} surfaces, '
          f'{len(results)*len(CHOICES):,} kit choices, {len(failures)} flagged')
    for row in failures:
        print('REVIEW', *row)
    if failures or not results:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
