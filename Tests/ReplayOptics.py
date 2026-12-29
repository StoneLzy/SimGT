"""Verify replay posts with independent rays through the shipped course meshes.

Run .work/py -B Tests/ReplayOptics.py [optional course codes].
Pass --tape path/to/screen-distance.csv from -simSuite replaydistance
to also inspect the actual car positions and selected legacy mounts.
"""
import argparse
import csv
import sys
from pathlib import Path
import numpy as np
from scipy.spatial.transform import Rotation

sys.path.insert(0, str(Path(__file__).resolve().parents[1]/'SourceArt/Blender'))
from replaylens import Director, folder, include_surroundings, sites, takes


def verify_recording(course, recording):
    rows = [row for row in recording if row['course'] == course.code]
    assert rows, course.code

    def columns(*names):
        return np.array([[float(row[name]) for name in names] for row in rows], dtype='f')

    eye = columns('eye_x', 'eye_y', 'eye_z')
    car = columns('car_x', 'car_y', 'car_z')
    axes = Rotation.from_quat(columns('qx', 'qy', 'qz', 'qw')).as_matrix()
    # Mid-body plus the outside sills, doors and windows of the test GT-R.
    body = [[0., .7, 0.]] + [[x, y, z] for y in (.25, .7, 1.1)
                             for x in (.72, -.72) for z in (-1.64, 0., 1.64)]
    points = car[:, None, :] + np.einsum('nij,kj->nki', axes, np.asarray(body))
    delta = (points-eye[:, None, :]).reshape(-1, 3).astype('f')
    depth = np.linalg.norm(delta, axis=1)
    origins = np.broadcast_to(eye[:, None, :], points.shape).copy().reshape(-1, 3)
    hits = course.scene.run(origins, delta/depth[:, None], depth-.027, output=1)['primID'] >= 0
    hits = hits.reshape(len(rows), -1)
    print(course.code, 'selected frames', len(rows), 'blocked centre', hits[:, 0].sum(),
          'body rays', hits.sum(), '/', hits.size, flush=True)
    # A mirror or the outer edge of a car crossing a kerb may briefly
    # pass a distance board. Keep the driver and most of the body in view.
    assert not hits[:, 0].any() and hits.sum(1).max() < 7, course.code


def verify(code, rows, recording):
    course = Director(code)
    include_surroundings(course)
    if recording is not None:
        verify_recording(course, recording)
    cuts = {(a, b, grid): lens for a, b, lens, grid in takes(course)}
    assert np.isfinite(rows).all() and len(rows), code
    seen = set()
    strikes = count = posts = low = grid_count = 0
    for row in rows:
        n, a, b = map(int, row[1:4])
        key = (a, b, n < 0)
        assert abs(n) == course.n and key in cuts and key not in seen, (code, key)
        assert np.array_equal(row[4:8], cuts[key]), (code, key)
        assert row[11] > 0, (code, a)
        seen.add(key)
        if n < 0:
            grid_count += 1
        stations = np.arange(a-.315, b+.57, .373)
        nodes = course.node(stations)
        samples = []
        for ratio in (-.997, -.856, -.61, -.217, .086, .439, .696, .882, .998, None):
            d = nodes[:, 13] if ratio is None else nodes[:, 6]*ratio
            base = course.point(stations, d, 0.)
            levels = (.227, .53, .88, 1.329, 1.653)
            if code == 'FJ' and a == 779:
                levels += (.035,)
            for height in levels:
                samples.append(base + [0., height, 0.])
        targets = np.vstack(samples)
        for lens in row[8:].reshape(2, 4):
            if not lens[3]:
                continue
            eye = lens[:3]
            posts += 1
            road = course.point(stations, nodes[:, 13], 0.)[:, 1] if code == 'DY' else nodes[:, 2]+abs(nodes[:, 7])*nodes[:, 6]
            assert eye[1] > road.max()+1.58, (code, a)
            towards = eye - course.point(stations, nodes[:, 13], .76)
            pitch = np.rad2deg(np.arcsin(towards[:, 1]/np.linalg.norm(towards, axis=1)))
            low += int(pitch.mean() < 5)
            delta = np.asarray(targets-eye, 'f')
            depth = np.linalg.norm(delta, axis=1)
            assert depth.min() > 5, (code, a, depth.min())
            origins = np.broadcast_to(eye, delta.shape).copy()
            hit = course.scene.run(origins, delta/depth[:, None], depth-.026, output=1)['primID'] >= 0
            if hit.any():
                print(code, a, b, 'obstructed at', stations[np.flatnonzero(hit)[:5] % len(stations)], flush=True)
            strikes += int(hit.sum())
            count += len(hit)
    assert grid_count == sum(k[-1] for k in cuts), code
    print(code, len(seen), '/', len(cuts), 'takes,', posts, 'posts,', low,
          'below 5 degrees, obstructed', strikes, '/', count, flush=True)
    return len(seen), len(cuts), posts, low, strikes, count


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--tape', type=Path)
    parser.add_argument('codes', nargs='*')
    args = parser.parse_args()
    tape = None
    if args.tape:
        with args.tape.open() as source:
            tape = list(csv.DictReader(source))
    data = np.fromfile(folder/'TVLow.bytes', '<f4').reshape(-1, 16)
    results = []
    for code in args.codes or sites:
        mask = (data[:, 0].astype(int) & 65535) == ord(code[0])*256+ord(code[1])
        results.append(verify(code, data[mask], tape))
    total = np.sum(results, axis=0)
    print('Total', *total)
    if not args.codes:
        assert total[0] == len(data) and total[0] >= total[1]*.8
        assert total[3] >= total[2]*.6
    assert total[4] == 0
