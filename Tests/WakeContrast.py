"""Regression test for the two long-lens black bars in the Tokyo spray.

Run on the citywake player capture at 1920x1080. All comparisons use a
single real replay and the same exposure. The road camera, wetness and
spray lighting must remain identical between Full, Before and NoGrip.
"""
from pathlib import Path
from PIL import Image
import numpy as np
import argparse


def streaks(image, air):
    """Find thin straight ridges in the veil, including vertical and oblique edges."""
    # At this lens the wake has one ray per 5x5 pixels. Look for repeated
    # narrow pulses along 24 consecutive rays, rejecting silhouette edges,
    # sloping light gradients and regions with negligible airborne spray.
    best = (0., (0, 0), (0, 0))
    span = 24
    for transpose in (False, True):
        view = (image.T if transpose else image)[2::5, 2::5]
        back = (air.T if transpose else air)[2::5, 2::5]
        veil = view - back
        gate = ((np.abs(back[1:-1] - back[:-2]) < 5) &
                (np.abs(back[1:-1] - back[2:]) < 5) &
                (np.abs(view[2:] - view[:-2]) < 9) &
                (np.abs(veil[1:-1]) >= 10))
        pulse = veil[1:-1] - .5 * (veil[:-2] + veil[2:])
        score = np.where(gate, pulse.clip(-15, 15), 0.)
        rows, cols = score.shape
        x = np.arange(cols)[None, :]
        intercept = np.arange(-cols, rows + cols)[:, None]
        for slope in np.arange(-16, 17) / 16.:
            y = intercept + np.rint(x * slope).astype(int)
            samples = np.where((y >= 0) & (y < rows), score[y.clip(0, rows-1), x], 0.)
            totals = np.cumsum(np.pad(samples, ((0, 0), (1, 0))), axis=1)
            energy = np.abs(totals[:, span:] - totals[:, :-span]) / span
            i, j = np.unravel_index(energy.argmax(), energy.shape)
            if energy[i, j] > best[0]:
                def point(k):
                    p = (5 * int(k) + 2, 5 * int(y[i, k]) + 7)
                    return p[::-1] if transpose else p
                best = energy[i, j], point(j), point(j + span - 1)
    return best


def contrast(folder):
    def plate(phase, camera="Long"):
        with Image.open(folder / (camera + "-" + phase + ".png")) as image:
            assert image.size == (1920, 1080), "run citywake at 1920x1080"
            return np.array(image.convert("L"), np.float32)

    layers = {k:plate(k) for k in ("Before", "Full", "AirOff", "NoGrip", "Repeat")}
    # Stay clear of the road marking, tyres, headlights and bumper edges.
    for name, x1, x2, y in (("left", 188, 266, 766), ("Trueno", 863, 1085, 722)):
        def band(image):
            line = image[:, x1:x2].mean(axis=1)
            return .5 * (line[y-26:y-15].mean()+line[y+18:y+29].mean()) - line[y-5:y+5].mean()
        old, current = [band(layers[k]) for k in ("Before", "Full")]
        area = np.s_[y-5:y+5, x1:x2]
        lift = (layers["Full"] - layers["AirOff"])[area].mean()
        residual = (layers["NoGrip"] - layers["Full"])[area].mean()
        print(f"{name} local dark band {old:.2f} -> {current:.2f}, veil +{lift:.2f}, surface contribution {residual:.2f}")
        assert lift > 8, "spray did not cover the test area"
        assert current < max(5, old*.45) and abs(residual) < 4, "shadow on top of suspended spray"
    for key in ("Full", "Repeat"):
        im = layers[key]
        # A 40-on/40-off grid pattern in a former bounding-volume path.
        # Remove the smooth vertical profile before testing its two phases.
        for y in (732, 917):
            r = (im[y-1:y+2,:560].mean(0) -
                 .5 * (im[y-8:y-5,:560].mean(0) + im[y+6:y+9,:560].mean(0)))
            tile = r.reshape(-1, 80).mean(0)
            delta = abs(tile[:39].mean()-tile[40:79].mean())
            print(f"{key} y{y} grid modulation {delta:.2f}")
            assert delta < 3.0, "periodic horizontal seam in spray"
        # The shared diagonal of a former rectangular proxy crossed the
        # front tyre of the Trueno, then continued across clear pavement.
        x = np.arange(697, 815, 5)
        y = 2 + 5 * np.rint((1156 - x * (9/16) - 2) / 5).astype(int)
        veil = im - layers["AirOff"]
        pulse = veil[y, x] - .5 * (veil[y-5, x] + veil[y+5, x])
        line = abs(np.median(pulse))
        score, start, end = streaks(im, layers["AirOff"])
        print(f"{key} diagonal {line:.2f}, strongest streak {score:.2f} {start} to {end}")
        assert line < 3., "diagonal spray seam below the Trueno"
        assert score < 3.5, "thin straight streak elsewhere in spray"
    err = abs(layers["Full"] - layers["Repeat"])
    print("Lock-off repeated p99.9", np.percentile(err, 99.9), "max", err.max())
    assert np.percentile(err, 99.9) <= 1 and err.max() <= 3, "spray instability"
    # Short disconnected runs below the length of the line scan. At these
    # wider angles the wake grid pitch is three pixels, not five. Isolate
    # the atmospheric term against the exact same shot without spray.
    for camera, dx, dy, dots in (
        ("Quarter", 0, 3, [(295, 643), (289, 646), (136, 733), (130, 736),
                           (124, 739), (118, 742), (121, 742)]),
        ("Axle", 3, 0, [(1822, 643), (1843, 739), (1855, 787), (1855, 790)]),
    ):
        x, y = np.asarray(dots).T
        air = plate("AirOff", camera)
        for key in ("Full", "Repeat"):
            veil = plate(key, camera) - air
            pulse = veil[y, x] - .5 * (veil[y+dy, x+dx] + veil[y-dy, x-dx])
            peak = np.max(np.abs(pulse))
            print(f"{camera} {key} disconnected streak peak {peak:.2f}")
            assert peak < 5., "short broken line at a partially visible plume"


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("folder", type=Path)
    contrast(cli.parse_args().folder)
