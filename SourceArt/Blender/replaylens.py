"""Survey low and medium-height replay cameras on the exported circuits.

Run .work/py -B SourceArt/Blender/replaylens.py /tmp/TVLow.bytes [codes ...]
after broadcast.py, startgrid.py and the final track and surroundings exports.
Install only a complete table as Assets/Resources/Courses/TVLow.bytes.
"""
import sys
import time
from pathlib import Path

import numpy as np

from longlens import Director, folder, include_surroundings, intervals, norm, sites
from broadcast import eifel_codes
from startgrid import schedule

def takes(course):
    base = np.fromfile(folder/(course.code+'TV.bytes'), '<f4').reshape(3, course.n, 4)
    for a, b in intervals(base[0]):
        yield a, b, base[0, a], False
    grid = np.fromfile(folder/(course.code+'Grid.bytes'), '<f4').reshape(-1, 4)
    zero, edges, *_ = schedule[course.code]
    for a, b in zip(edges, edges[1:]):
        yield zero+a, zero+b, grid[80+a], True


def platforms(track, a, b, tight):
    # Film from the verge, the inside of a corner, or a post down the
    # straight. Keep the whole sweep below eye level, even across a crest.
    u = np.r_[np.arange(-178., -44., 17.), np.arange(-43., 0., 6.),
              np.linspace(0., b-a, 29), np.arange(6., 47., 6.)+b-a,
              np.arange(53., 180., 17.)+b-a] + a
    if tight:
        u = np.arange(a-94., b+94., 2.5)
    road = track.node(u)
    width = road[:, 6]
    s = np.arange(a-1., b+1.5, .5)
    nodes = track.node(s)
    peak = np.max(nodes[:, 2] + abs(nodes[:, 7])*nodes[:, 6])
    # On the oval the top of the banking is over four metres above the
    # racing line. The replay planner checks the real car's elevation.
    if track.code == 'DY':
        peak = track.point(s, nodes[:, 13], 0.)[:, 1].max()
    poses = []
    for sign in (-1, 1):
        wall = road[:, 9 if sign < 0 else 10]
        gaps = (1.5, 4., 8., 14., 22., 32., 47., 66., 91., wall-width-1.45)
        if tight:
            gaps = (.85, 2.5, 4., 6., 10., 13., 18., 22., 29., 42., wall-width-1.2)
        if tight and track.code == 'DY':
            gaps = (1.6, 5., 9., 14., 22., 31., 45., 58., 80., 110., 145.)
        for gap in gaps:
            d = sign*(width+np.maximum(1.15, gap))
            eye = track.point(u, d, 0.)
            floor = road[:, 2] - road[:, 7]*sign*width
            lane = (road[:, 12] > .32) & (abs(d-track.lane(u)) < 3.7)
            heights = (1.85, 2.45, 3.6, 5.6, 7.9, 10.7, 15.3, 21.1, 28.7, 38.)
            if tight:
                heights = (1.72, 2.4, 3.3, 4.6, 5.4, 6.4, 7.5, 9.4, 11.7, 14.4)
            for h in heights:
                eye[:, 1] = np.maximum(floor+h, peak+1.63)
                poses.append(eye[~lane | (h > 5.)])
    if track.code == 'TK':
        for scale in (-.86, -.44, .44, .86):
            for h in (4.76, 5.35, 7.64, 10.2):
                v = track.point(u, scale*width, h)
                poses.append(v[v[:, 1] > peak+1.63])
    if tight:
        # The chicanes sometimes have only one narrow gap in the fencing.
        # Also look for a lower position close to the existing camera post.
        old = np.fromfile(folder/(track.code+'TV.bytes'), '<f4').reshape(3, track.n, 4)
        offsets = np.stack(np.meshgrid(np.arange(-8., 8.1, 2.), np.arange(1.7, 16., 1.2),
                                       np.arange(-8., 8.1, 2.)), axis=-1).reshape(-1, 3)
        for base in old[::2, a % track.n]:
            poses.append(offsets + [base[0], peak, base[2]])
    return np.unique(np.vstack(poses).astype('<f4'), axis=0)


def distant_posts(track, a, b):
    # In a few enclosed chicanes only a high crane can see both ends.
    # Move that crane further back from the apex to soften the steepest
    # passes. A repeatable irregular grid catches narrow gaps in the trees.
    s = np.linspace(a, b, 61)
    nodes = track.node(s)
    centre = track.point(s, nodes[:, 13], .76)
    top = np.max(nodes[:, 2]+abs(nodes[:, 7])*nodes[:, 6])
    rng = np.random.default_rng(a)
    poses = []
    for _ in range(10):
        eye = centre[rng.integers(0, len(s), 4200)]
        phi = rng.random(len(eye))*2*np.pi
        r = rng.uniform(15, 200, len(eye))
        eye[:, 0] += r*np.sin(phi)
        eye[:, 2] += r*np.cos(phi)
        eye[:, 1] = top+rng.uniform(1.84, 85, len(eye))
        poses.append(eye)
    return np.vstack(poses).astype('<f4')


def select(track, a, b, grid, tight=False, distant=False):
    eyes = distant_posts(track, a, b) if distant else platforms(track, a, b, tight)
    # Clear the gravel lip in front of Fuji's first downhill grandstand.
    grandstand = track.code == 'FJ' and a == 779
    if grandstand:
        eyes[:, 1] += 1.4
    s = np.linspace(a, b, 33)
    nodes = track.node(s)
    target = track.point(s, nodes[:, 13], .76)
    v = eyes[:, None, :] - target
    d = norm(v)
    near = d.min(1)
    angle = v / np.maximum(d[:, :, None], .01)
    pitch = np.rad2deg(np.arcsin(angle[:, :, 1]))
    steep, mean = pitch.max(1), pitch.mean(1)
    speed = track.speed[s[:-1].astype(int) % track.n]
    rate = (norm(np.diff(angle, axis=1))*speed).max(1)*32/(b-a)
    edge = near.copy()
    for side in (-1, 1):
        p = track.point(s, side*nodes[:, 6], .82)
        edge = np.minimum(edge, norm(eyes[:, None, :]-p).min(1))
    valid = (rate < 1.85) & (edge > 11.) & (steep < 40.)
    if tight:
        valid = (rate < 2.45) & (edge > 6.6) & (steep < 35.)
    # Three-quarter angles give the cars in the next row some separation.
    # A long straight also needs a remote view for a locked tripod shot.
    lateral = abs(angle[:, :, 0]*nodes[:, 4] - angle[:, :, 2]*nodes[:, 3])
    cost = (np.maximum(0., rate-1.22)*3. + np.maximum(0., d.max(1)-290.)*.014
            + np.maximum(0., steep-10.)*.31 + np.maximum(0., steep-18.)*.6
            + abs(lateral.mean(1)-(.51 if grid else .39))*2.)
    # A very distant but elevated telephoto can have a shallow pitch yet
    # still fill the background with asphalt. Favour a low horizon as well.
    drop = np.mean(v[:, :, 1], axis=1)
    low = (cost + abs(near-32.)*.039 + abs(mean-(2.45 if grid else 1.15))*.83
           + np.clip(drop-(3.6 if grid else 1.54), 0., 7.)*.69)
    other = cost + abs(near-55.)*.032 + abs(mean-(4.3 if grid else 3.6))*.62
    if distant:
        valid = (rate < 1.8) & (edge > 16.) & (mean < 24.) & (steep < 50.)
        low = mean + np.maximum(0., steep-12.)*.66 + np.maximum(0., d.max(1)-282.)*.04
    # Thin geometry is tested with the packed float32 eye, across the
    # carriageway at tyre, sill, glass and roof heights. Also clear the
    # entire camera near plane in every direction.
    coarse = track.targets(a, b)
    # On the viaduct, also check just beyond the fog line. Its sign posts
    # and the bases of its fence can sit only centimetres from the lane.
    shoulders = track.targets(a, b, detailed=True) if track.code == 'TK' else None
    # Cars straddling these two kerbs pass close to the marker boards.
    # Include the outboard mirrors and roof, beyond the nominal lane.
    kerb = {('IM', 3965): (4064., 4073.4, 1.), ('RB', 2075): (2093., 2107.6, -.8)}.get((track.code, a))
    if kerb:
        start, stop, offset = kerb
        x = np.arange(start, stop, .17)
        width = track.node(x)[:, 6]
        shoulders = np.vstack([track.point(x, np.sign(offset)*width + offset*w, h)
                               for w in (.23, .61, .93, 1.) for h in (.22, .59, .88, 1.13, 1.51)])
    detail = None
    local = np.array(np.meshgrid(*[[-.42, 0., .42]]*3)).reshape(3, -1).T
    local = local[np.any(local != 0., axis=1)]
    rejected = ~valid
    def pick(score):
        nonlocal detail
        order = np.argsort(score, kind='stable')
        order = order[~rejected[order]]
        for start in range(0, len(order), 88):
            group = order[start:start+88]
            for sample in (target[::4], target, coarse[::6], coarse):
                if not len(group):
                    break
                blocked = track.obstruct(eyes[group], sample).any(axis=1)
                rejected[group[blocked]] = True
                group = group[~blocked]
            for k in group:
                eye = eyes[k:k+1]
                rejected[k] = True
                if track.obstruct(eye, eye+local).any():
                    continue
                if shoulders is not None and track.obstruct(eye, shoulders).any():
                    continue
                if detail is None:
                    stations = np.arange(a-.86, b+1.04, .22)
                    section = track.node(stations)
                    lines = [section[:, 13]] + [f*section[:, 6] for f in np.linspace(-1., 1., 13)]
                    detail = np.vstack([track.point(stations, d, 0.) for d in lines])
                    heights = (.2, .48, .74, 1.1, 1.42, 1.81)
                    if grandstand:
                        heights += (.035,)
                    detail = np.vstack([detail+[0., y, 0.] for y in heights])
                if np.min(norm(eye-detail)) < 6.42:
                    continue
                if not track.obstruct(eye, detail).any():
                    return k
        return None
    first = pick(low)
    if distant:
        if first is None:
            return []
        return [(eyes[first], float(near[first]), float(mean[first]), float(steep[first]))]
    if not tight and (first is None or mean[first] > 7.5):
        alternate = select(track, a, b, grid, True)
        if alternate and (first is None or alternate[0][2] < mean[first]-1.):
            return alternate
    if first is None:
        return []
    # Seek another line of sight in case a rival masks the subject. The
    # second lens often faces the opposite way or looks over the group.
    separate = norm(eyes-eyes[first])
    diff = (angle*angle[first]).sum(2).mean(1)
    rejected |= separate < 19.
    second = pick(other+np.maximum(0., diff+.15)*2.75)
    return [(eyes[k], float(near[k]), float(mean[k]), float(steep[k]))
            for k in (first, second) if k is not None]


def legacy_risks(track, a, b, normal, cover):
    # The original pair predates the outer architecture and tree package.
    # Mark lenses looking through that geometry. The packed key has two
    # spare bits above the two ASCII bytes, still exact in a float32.
    s = np.arange(a-.3, b+.8, .53)
    nodes = track.node(s)
    lines = [nodes[:, 13]] + [f*nodes[:, 6] for f in np.linspace(-1., 1., 7)]
    base = np.vstack([track.point(s, d, 0.) for d in lines])
    targets = np.vstack([base + [0., h, 0.] for h in (.23, .68, 1.47)])
    risk = 0
    for j, lens in enumerate((normal, cover)):
        if lens is not None and lens[3] and track.obstruct(lens[None, :3], targets).any():
            risk |= 1 << j
    return risk


def survey(code):
    t = time.monotonic()
    track = Director(code)
    include_surroundings(track)
    if code in eifel_codes:
        from eifellens import supplementary
        return supplementary(track, folder)[0]
    rows = []
    shots = list(takes(track))
    cover = np.fromfile(folder/(code+'TV.bytes'), '<f4').reshape(3, track.n, 4)[2]
    for a, b, normal, grid in shots:
        options = select(track, a, b, grid)
        if not options and code != 'DY':
            options = select(track, a, b, grid, distant=True)
        print(f'{code} {a:5}..{b:<5} ' + ' '.join(
            f'{near:4.1f}m {mean:4.1f}° max {steep:4.1f}°' for _, near, mean, steep in options), flush=True)
        if not options:
            continue
        # A negative length identifies a grid shot. The original lens and
        # cut interval are checked before adopting a new mount in the game.
        risk = legacy_risks(track, a, b, normal, None if grid else cover[a])
        row = [risk*65536+ord(code[0])*256+ord(code[1]), -track.n if grid else track.n, a, b, *normal]
        for eye, near, *_ in options:
            row.extend([*eye, 3.14 if grid else 1.69 if near > 44. else 2.16])
        if len(options) == 1:
            row.extend([0.]*4)
        rows.append(row)
    print(f'{code} clear {len(rows)}/{len(shots)} in {time.monotonic()-t:.1f}s', flush=True)
    return rows


if __name__ == '__main__':
    if len(sys.argv) < 2:
        raise SystemExit('Supply destination and optionally a list of circuit codes.')
    path = Path(sys.argv[1])
    rows = []
    for key in sys.argv[2:] or sites:
        rows.extend(survey(key))
    np.asarray(rows, dtype='<f4').tofile(path)
    print(f'Wrote {len(rows)} replay rows to {path}.')
