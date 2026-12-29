"""Supplemental long-lens positions for the existing, unmodified TV shot intervals.

Run with the project's Python after broadcast.py and the final circuit export.
    python SourceArt/Blender/longlens.py /tmp/TVLong.bytes

An optional list of course codes after the destination runs a partial survey.
The output is one packed triple of float4 values per clear take. Install only
a complete survey as Assets/Resources/Courses/TVLong.bytes. No scene is modified.
"""
import sys
import time
from pathlib import Path

import numpy as np
from scipy.spatial import cKDTree
from embreex.mesh_construction import TriangleMesh

from broadcast import Director, chunks, folder, norm, sites, eifel_codes


def include_surroundings(course):
    """The running game adds a second architecture and tree package.
    Treat camera-facing trees as solid hulls in every possible orientation.
    """
    if course.code in eifel_codes:
        # make_scene already loads the shared, route-filtered Eifel meshes.
        return
    grid = cKDTree(course.data[:, :2])
    meshes = []
    t = np.arange(8) * np.pi / 4
    ring = np.stack([.61*np.cos(t), np.repeat(.528, 8), .61*np.sin(t)], axis=1)
    offsets = np.vstack([ring*[1, -1, 1], ring])
    triangles = []
    for j in range(8):
        k = (j+1) % 8
        triangles.extend([[j, k, j+8], [k, k+8, j+8]])
        if 0 < j < 7:
            triangles.extend([[0, j, k], [8, j+8, k+8]])
    for package in (sites[course.code][0], course.code+'Surrounds'):
        for name, kind, positions, indices in chunks(package):
            if kind == 'Grove':
                groups = positions.reshape(-1, 4, 3)
                centre = groups.mean(axis=1)
                keep = grid.query(centre[:, [0, 2]])[0] < 245.
                if not keep.any():
                    continue
                height = np.ptp(groups[keep, :, 1], axis=1)
                boxes = centre[keep, None, :] + height[:, None, None]*offsets
                meshes.append(boxes[:, triangles].reshape(-1, 3, 3).astype('f'))
            elif package.endswith('Surrounds') or name.startswith('Park • cabin ') or kind == 'LampGlass':
                meshes.append(positions[indices])
    course.extra_geometry = np.ascontiguousarray(np.concatenate(meshes), dtype='f')
    course.extra_mesh = TriangleMesh(course.scene, course.extra_geometry)


def intervals(plate):
    cuts = np.flatnonzero(np.any(plate != np.roll(plate, 1, axis=0), axis=1))
    for a, b in zip(cuts, [*cuts[1:], cuts[0]+len(plate)]):
        yield int(a), int(b)


def line_tests(course, a, b):
    # Shifted compared with the main survey. Include both lane edges, the
    # ideal trajectory, tyres, sill, window line and tops of taller cabins.
    s = np.arange(a-.72, b+.99, .4)
    nodes = course.node(s)
    rays = []
    for d in [nodes[:, 13]] + [nodes[:, 6]*f for f in np.linspace(-1., 1., 9)]:
        origins = course.point(s, d, 0)
        for h in (.21, .45, .72, 1.13, 1.54, 1.81):
            rays.append(origins + [0, h, 0])
    return np.vstack(rays)


def pick(course, a, b, primary, cover):
    # Each mount stays fixed for a whole braking/apex/exit, or a whole
    # straight. Favour long front/rear views down the racing line, and
    # elevated cross-track perspectives when a crest blocks both ends.
    u = np.r_[np.arange(-236., -14., 18.), np.linspace(-10., b-a+10., 27),
              np.arange(b-a+18., b-a+239., 18.)] + a
    nodes = course.node(u)
    eyes = []
    for sign in (-1, 1):
        for width in (2.05, 7.4, 15., 29., 47.):
            lateral = sign*(nodes[:, 6]+width)
            for h in (1.37, 2.72, 4.71, 6.1, 8.86, 12.85, 16.9, 21.5, 28.6, 34.8, 39.9):
                v = course.point(u, lateral, h)
                v[:, 1] = nodes[:, 2] - np.clip(lateral, -nodes[:, 6], nodes[:, 6])*nodes[:, 7] + h
                busy = (nodes[:, 12] > .32) & (abs(lateral-course.lane(u)) < 3.72)
                eyes.append(v[~busy | (h >= 5)])
    if course.code == 'TK':
        for sign in (-.82, -.3, .3, .82):
            for h in (4.73, 5.46, 7.46, 10.3):
                eyes.append(course.point(u, sign*nodes[:, 6], h))
    eyes = np.vstack(eyes).astype('<f4')
    cuts = np.linspace(a, b, 25)
    nodes = course.node(cuts)
    targets = course.point(cuts, nodes[:, 13], .71)
    delta = targets[None, :, :] - eyes[:, None, :]
    d = norm(delta)
    spans = d.min(1)
    angles = delta / np.maximum(.1, d[:, :, None])
    # Fast close passes and a camera almost directly over the car are both
    # unsuitable for a telephoto lens, particularly on a narrow screen.
    rate = (norm(np.diff(angles, axis=1))*course.speed[(cuts[:-1].astype(int)) % course.n]).max(1)*24/(b-a)
    tilt = abs(angles[:, :, 1]).max(1)
    axial = abs(angles[:, :, 0]*nodes[None, :, 3] + angles[:, :, 2]*nodes[None, :, 4]).mean(1)
    distance = np.minimum(norm(eyes-primary[:3]), norm(eyes-cover[:3]))
    nearest = spans.copy()
    for side in (-1, 1):
        edge = course.point(cuts, side*nodes[:, 6], .9)
        nearest = np.minimum(nearest, norm(edge[None, :, :]-eyes[:, None, :]).min(1))
    valid = (rate < 1.34) & (nearest > 22) & (distance > 27) & (tilt < .64)
    score = (abs(spans-64.)*.032 + abs(d.mean(1)-154.)*.009 + np.maximum(0., d.max(1)-317)*.012
             + rate*1.51 + np.maximum(0., tilt-.3)*4.6 + np.maximum(0., 83.-distance)*.017 - axial*2.65)
    order = np.argsort(np.where(valid, score, np.inf), kind='stable')
    order = order[valid[order]]
    if len(order) == 0:
        return None
    low = course.targets(a, b)
    probes = course.point(cuts, nodes[:, 13], .71)
    local = np.vstack([np.eye(3), -np.eye(3)])*.46
    high = None
    # Reject on inexpensive probes before testing tens of thousands of
    # low, high and outer-edge rays. Every actual mount is tested as float32.
    for start in range(0, len(order), 112):
        group = order[start:start+112]
        for sample in (probes[::4], probes, low[::5], low):
            if not len(group):
                break
            group = group[~course.obstruct(eyes[group], sample).any(axis=1)]
        for k in group:
            eye = eyes[k:k+1]
            if course.obstruct(eye, eye+local).any():
                continue
            if high is None:
                high = line_tests(course, a, b)
            if course.obstruct(eye, high).any():
                continue
            return eyes[k], len(high), d[k].min(), d[k].mean(), rate[k]
    return None


def survey(code):
    start = time.monotonic()
    course = Director(code)
    include_surroundings(course)
    if code in eifel_codes:
        from eifellens import supplementary
        return supplementary(course, folder)[1]
    table = np.fromfile(folder/(code+'TV.bytes'), '<f4').reshape(3, course.n, 4)
    takes = list(intervals(table[0]))
    result = []
    checked = 0
    for a, b in takes:
        primary = table[0, a]
        mount = pick(course, a, b, primary, table[2, a])
        if mount is None:
            continue
        eye, hits, closest, mean, peak = mount
        checked += hits
        row = [ord(code[0])*256+ord(code[1]), course.n, a, b, *primary, *eye, 1.51]
        result.append(row)
        print(f'{code} {a:5}..{b:<5} closest {closest:5.1f} mean {mean:5.1f} peak {peak:.2f}', flush=True)
    print(f'{code} clear {len(result)}/{len(takes)}, blocked 0/{checked}, {time.monotonic()-start:.1f}s', flush=True)
    return result


if __name__ == '__main__':
    if len(sys.argv) < 2:
        raise SystemExit('Supply destination and optionally a list of circuit codes.')
    path = Path(sys.argv[1])
    sites_to_visit = sys.argv[2:] or list(sites)
    rows = []
    for key in sites_to_visit:
        rows.extend(survey(key))
    if not rows:
        raise SystemExit('No certified viewpoints.')
    np.asarray(rows, dtype='<f4').tofile(path)
    print(f'Wrote {len(rows)} supplemental cameras to {path}.')
