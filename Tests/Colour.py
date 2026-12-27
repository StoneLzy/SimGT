"""Check actual scene-to-display output including Unity Metal's PQ swapchain.

.work/py Tests/Colour.py .work/QA259/{palette1600,dynamicrange1280}
"""
from pathlib import Path
import csv
import sys
import numpy as np


def read(file):
    with file.open() as f:
        return list(csv.DictReader(f))


def pq(rgb):
    v = np.clip(rgb/10000., 0., 1.)**(2610./16384.)
    return ((3424./4096.+(2413./128.)*v)/(1.+(2392./128.)*v))**(2523./32.)


P3_TO_EXTENDED=np.array([[1.22494018,-.22494018,0.],[-.04205696,1.04205696,0.],
                         [-.01963756,-.07863605,1.09827361]])


def srgb(v):
    return np.clip(np.where(v <= .0031308, 12.92*v, 1.055*v**(1/2.4)-.055), 0., 1.)


def swapchain(folder):
    matrix = np.array([[.627404, .329283, .043313],
                       [.069097, .919540, .011363],
                       [.016391, .088013, .895596]])
    table = read(folder/"transfer.csv")
    for active in ("False", "True"):
        samples = [r for r in table if r["active"] == active and int(r["tint"]) <= 8]
        assert len(samples) == 64, (active, "missing colour patches")
        source = np.array([float(r["linear"]) * np.array([[0,0,1], [0,1,0], [1,0,0], [1,1,1]])[int(r["tint"])-5]
                           for r in samples])
        white = float(samples[0].get("nits", 160.))
        expected = pq((source @ matrix.T)*white) if active == "True" else srgb(source)
        raw = np.array([[float(r[x]) for x in ("pngR", "pngG", "pngB")] for r in samples])
        delta = np.abs(expected-raw)*255
        print(f"HDR {active}   channel codes {delta.size}   mean {delta.mean():.4f}   peak {delta.max():.4f}")
        assert delta.max() < 1.55, "unexpected transfer or colour primaries"
    p3 = [r for r in table if r["active"]=="True" and int(r["tint"])>8]
    if p3:
        assert len(p3)==48
        # Convert P3 to extended 709 from D65 chromaticities. UIKit,
        # capture tools and GPU controls can clip negative values, which
        # would make a wider target volume invalid for this path.
        targets = np.array([[0.,0.,1.0982736],[-.22494018,1.04205696,-.07863605],
                            [1.22494018,-.04205696,-.01963756]])*.993+.007
        linear = np.array([float(r["linear"])*targets[int(r["tint"])-9] for r in p3])
        measured = np.array([[float(r[x]) for x in ("pngR","pngG","pngB")] for r in p3])
        scale = float(p3[0]["nits"])
        for label, src in (("extended",linear),("preclipped",np.maximum(0,linear))):
            encoded = pq((src @ matrix.T)*scale)
            err = np.abs(encoded-measured)*255
            print(f"Display P3 {label}   mean {err.mean():.4f}   peak {err.max():.4f}")
            if label=="extended":assert err.max()<1.55, "wide gamut clipped before output transform"


def response(folder):
    rows = read(folder/"response.csv")
    luma = np.array([.2126, .7152, .0722])
    for cap in sorted(set(float(r["headroom"]) for r in rows)):
        signal = {}
        gamut = {r.get("primaries","709") for r in rows if r["profile"]=="volume" and float(r["headroom"])==cap}
        assert len(gamut)==1
        p3 = gamut=={"P3"}
        for name in ("grey", "signal", "orange", "sky", "red", "green", "blue", "violet", "leaf", "pearl", "street"):
            def values(profile):
                return np.array([[float(r[c]) for c in ("energy","r","g","b")] for r in rows
                                 if r["tint"] == name and r["profile"] == profile and float(r["headroom"]) == cap])
            sampled = values("volume")
            assert sampled.shape == (257,4), name
            x, rgb = sampled[:,0], sampled[:,1:]
            assert np.isfinite(rgb).all() and rgb.min() >= -.0002 and rgb.max() <= cap+.002
            assert np.max(np.abs(rgb[0])) < .0005, name
            if p3:rgb = rgb @ P3_TO_EXTENDED.T
            y = rgb @ luma
            assert np.diff(y).min() > -.002*cap, (name, cap, np.diff(y).min())
            signal[name] = rgb
            if name == "grey":
                err = np.abs(y-values("approx")[:,1:] @ luma)
                spread = np.ptp(rgb,axis=1)
                print(f"limit {cap}   worst grey spread {spread.max():.6f}   worst curve error {err.max():.6f}")
                assert spread.max() < .008 and err.max() < .0045*cap
                assert np.all(np.diff(y)>=-.0003) and y[-1] > .98*cap
        for v in (.18, .5, 1, 2, 4):
            i = np.abs(x-v).argmin()
            orange, red, sky = (signal[k][i] for k in ("orange", "signal", "sky"))
            assert orange[0]>orange[1]>orange[2] and sky[0]<sky[1]<sky[2], v
            assert red[0]>red[1] and red[0]>red[2] and red[0]>red[1]*1.42, v
            print(f"  {v:4.2f} orange {np.round(orange,3)}   signal {np.round(red,3)}   sky {np.round(sky,3)}")


if __name__ == "__main__":
    response(Path(sys.argv[1]))
    if len(sys.argv)>2:
        swapchain(Path(sys.argv[2]))
