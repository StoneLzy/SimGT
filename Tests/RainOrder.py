"""Measure moving rainfall at both sides of the temporal resolve.

Run the standalone player with -simSuite rainorder at 1600 x 900, then use
    .work/py Tests/RainOrder.py .work/QA317/rainorder1600 --out Docs/Tests/RainOrder.csv
The capture has no HUD, display sharpening or compressed image transport.
The units here are 255 * sqrt(.25R + .5G + .25B) after the film curve.
"""
import argparse
import csv
from pathlib import Path

import numpy as np
from scipy.ndimage import maximum_filter, minimum_filter


def read_table(path):
    with path.open() as f:
        rows = list(csv.DictReader(f))
    result = {(r["group"], r["pass"], int(r["frame"])): r for r in rows}
    assert len(result) == len(rows), path
    return result


def recover(y, dx, dy):
    """Replicate the fresh luma in FrameEdges.cginc, before history mixing.

    The source images are stored bottom first. Discard the outside pixel
    later so no wrapped samples take part in comparisons.
    """
    if not dx and not dy:
        return y
    l, r = np.roll(y, 1, 1), np.roll(y, -1, 1)
    b, t = np.roll(y, 1, 0), np.roll(y, -1, 0)
    lo = np.minimum(np.minimum(y, l), np.minimum(np.minimum(r, t), b))
    hi = np.maximum(np.maximum(y, l), np.maximum(np.maximum(r, t), b))
    lower, upper = np.minimum(l, r), np.maximum(l, r)
    lo += .53 * (np.minimum(lo, np.minimum(np.roll(lower, 1, 0), np.roll(lower, -1, 0))) - lo)
    hi += .53 * (np.maximum(hi, np.maximum(np.roll(upper, 1, 0), np.roll(upper, -1, 0))) - hi)
    x = (.5*dx*(dx+1))*l + (1-dx*dx)*y + (.5*dx*(dx-1))*r
    z = (.5*dy*(dy+1))*np.roll(x,1,0) + (1-dy*dy)*x + (.5*dy*(dy-1))*np.roll(x,-1,0)
    return np.clip(z, lo, hi)


def frame(root, t):
    file = root / ("{group}-{pass}-{frame}.bin".format(**t))
    buf = np.fromfile(file, "<u2").reshape(int(t["height"]), int(t["width"]), 3).astype("f")
    buf[:, :, :2] /= 257
    buf[:, :, 2] /= 16
    buf[:, :, 0] = recover(buf[:, :, 0], float(t["dx"]), float(t["dy"]))
    return buf[1:-1, 1:-1]


def rms(a):
    return np.sqrt(np.mean(a*a, dtype=np.float64))


def metrics(pre, post, plain, mask):
    # The slope measures the same rain detail in the same projected pixel.
    # Overall RMS alone would also reward streaks hanging over from the past.
    # Exclude the modern streak's entire 7x7 footprint when reporting
    # distant residuals. A sharp background edge can change its AA blend
    # when a particle clears; separate those from quiet sky and flat paint.
    away = maximum_filter(abs(pre),(1,7,7))<.6
    spread = maximum_filter(plain,(1,3,3))-minimum_filter(plain,(1,3,3))
    error = away & (abs(post)>1.5)
    pre, post = pre[mask], post[mask]
    x, y = np.abs(pre), np.abs(post)
    result = dict(pixels=x.size, inputRMS=rms(pre), resolvedRMS=rms(post),
                  input3Per10k=1e4*np.mean(x>3), resolved3Per10k=1e4*np.mean(y>3),
                  residualPer10k=1e4*np.mean((x<.3)&(y>1.5)),
                  distantPer10k=1e4*np.mean(error[mask]),
                  quietPer10k=1e4*np.mean((error&(spread<5))[mask]),
                  edgePer10k=1e4*np.mean((error&(spread>15))[mask]))
    for key, use in (("all", x>=1), ("faint", (x>=1)&(x<3)), ("clear", x>=3), ("bright", x>=10)):
        a, b = pre[use], post[use]
        result[key+"N"] = len(a)
        result[key+"Gain"] = ((a*b).sum(dtype=np.float64)/(a*a).sum(dtype=np.float64)
                             if len(a) else np.nan)
    return result


def measure(root, records, markers, group):
    inputs, results, control, depth, errors, mismatch, background = [], [], [], [], [], [], []
    passes = ("Full", "Match", "NoTag", "ClearNoTag", "Clear")
    for j in range(4):
        take = [records[group,k,j] for k in passes]
        for key in ("time", "speed", "width", "height", "rain", "heavy", "blur", "dx", "dy"):
            assert all(t[key] == take[0][key] for t in take), (group, j, key, [r[key] for r in take])
        assert all(int(t["age"])>8 for t in take)
        full, match, base, plain, clear = [frame(root, t) for t in take]
        wet = (full+match)*.5
        mismatch.append(np.mean((full[:,:,2]!=clear[:,:,2])|(full[:,:,2]!=match[:,:,2])|
                                (full[:,:,2]!=base[:,:,2])|(full[:,:,2]!=plain[:,:,2])))
        errors.append(full[:,:,:2]-match[:,:,:2])
        inputs.append(wet[:,:,0]-clear[:,:,0])
        results.append(wet[:,:,1]-clear[:,:,1])
        control.append(base[:,:,:2]-plain[:,:,:2])
        background.append(clear[:,:,0])
        depth.append(clear[:,:,2])
    pre, post, z = map(np.stack, (inputs, results, depth))
    control = np.stack(control)
    background = np.stack(background)
    errors = np.stack(errors)
    row = dict(group=group, repeatIn=rms(errors[:,:,:,0]), repeatOut=rms(errors[:,:,:,1]),
               untaggedChange=rms(control[:,:,:,0]-pre), depthDisagreement=np.mean(mismatch))
    if markers:
        for k in passes:
            for field in ("negativeInput", "negativeHistory"):
                row[k+field] = sum(int(markers[group,k,j][field]) for j in range(4))
    mask=z>=0
    yield dict(row, mode="NoTag", **metrics(control[:,:,:,0],control[:,:,:,1],background,mask))
    yield dict(row, mode="Full", **metrics(pre,post,background,mask))


def main():
    p = argparse.ArgumentParser()
    p.add_argument("root", type=Path)
    p.add_argument("--out", type=Path)
    p.add_argument("--partial", action="store_true", help="preview complete groups during collection")
    a = p.parse_args()
    if not a.partial:
        log = (a.root / "player.log").read_text()
        assert "CHECK COMPLETE rainorder " in log and "CHECK DRAINED 0" in log
        assert "CHECK FAIL" not in log and "Exception:" not in log
    table = read_table(a.root / "order.csv")
    markers = read_table(a.root / "markers.csv") if (a.root / "markers.csv").exists() else {}
    if not a.partial:
        assert len(table) == 180 and table.keys()==markers.keys()
        for (group,kind,j),marker in markers.items():
            assert marker["negativeInput"]==marker["negativeHistory"], (group,kind,j)
            if kind in ("NoTag","ClearNoTag"):
                assert int(marker["negativeInput"])==0
            if kind=="Full":
                assert int(marker["negativeInput"]) > int(markers[group,"Clear",j]["negativeInput"])
    rows = []
    print("event                           input      post RMS    pixels >3/10k      gain >=1      gain >=3       residual/10k")
    for group in sorted(set(k[0] for k in table)):
        if a.partial and (group,"Clear",3) not in table:
            continue
        values = list(measure(a.root, table, markers, group))
        rows.extend(values)
        a0, r = values[:2]
        print(f"{group:30s} {r['inputRMS']:6.3f} {a0['resolvedRMS']:5.2f} →{r['resolvedRMS']:5.2f}"
              f"   {a0['resolved3Per10k']:5.1f} →{r['resolved3Per10k']:5.1f}"
              f"   {a0['allGain']:5.1%} →{r['allGain']:5.1%}  {a0['clearGain']:5.1%} →{r['clearGain']:5.1%}"
              f"  {a0['residualPer10k']:6.1f} →{r['residualPer10k']:6.1f}")
        if markers:
            print(" " * 18, "marked input/history", [(r[k+"negativeInput"], r[k+"negativeHistory"])
                                                        for k in ("Full", "Match", "NoTag", "ClearNoTag", "Clear")])
        if not a.partial:
            assert r["allGain"]>.85 and r["allGain"]>a0["allGain"], (group,"missing rain detail")
            assert .85<r["clearGain"]<1.06 and r["clearGain"]>a0["clearGain"], (group,"bright streaks")
            assert r["quietPer10k"]<3., (group,"stale detail on a smooth background")
            assert r["edgePer10k"]<24., (group,"stale detail around high contrast edges")
            if not group.endswith("-Shutter"):
                assert r["untaggedChange"]<.05, (group,"changed unfiltered input")
    if rows and a.out:
        with a.out.open("w",newline="") as f:
            out = csv.DictWriter(f, fieldnames=rows[0].keys())
            out.writeheader()
            for row in rows:
                out.writerow({k: round(float(v),6) if isinstance(v, (float, np.floating)) else v
                              for k,v in row.items()})
    if rows:
        print("max repeat error",max(r["repeatOut"] for r in rows),"untagged input change",
              max(r["untaggedChange"] for r in rows),"depth mismatch",max(r["depthDisagreement"] for r in rows))
        assert max(r["depthDisagreement"] for r in rows) == 0, "paired camera depth mismatch"
        assert max(max(r["repeatIn"],r["repeatOut"]) for r in rows) < .05, "replay repetition error"


if __name__ == "__main__":
    main()
