"""Compare two deterministic, uncompressed prints of the same live starts.

    .work/py Tests/StartingMix.py .work/QA317 .work/QA318 --out Docs/Tests/StartingMix.csv

Both directories must contain startfilm1600 and gridpedal1600. These are
whole-field stereo levels. The dry R35 validation uses the isolated solo
test, with the other cars and cues muted in both builds.
"""
import argparse
import csv
from pathlib import Path
import wave

import numpy as np


def read(root, name):
    solo = name=="Pedal-Wire"
    source = root/("gridpedal1600" if solo else "startfilm1600")
    log = (source/"player.log").read_text()
    assert "CHECK DRAINED 0" in log and "CHECK FAIL" not in log, source
    with wave.open(str(source/(name+".wav"))) as wav:
        assert wav.getframerate()==48000 and wav.getnchannels()==2 and wav.getsampwidth()==2
        assert wav.getnframes()==800*(211 if solo else 258)
        pcm = np.frombuffer(wav.readframes(wav.getnframes()),"<i2").reshape(-1,800,2)/32768
    path = source/("pedal.csv" if solo else name+".csv")
    cues = [s for s in log.splitlines() if s.startswith("START CUE "+name+" ")]
    if solo:
        # The one isolated recording belongs to the wired trace. The same
        # CSV also contains wireless and keyboard runs. The dial animation
        # tracks wall frame intervals and is checked by GridPedal.py.
        with path.open() as f:
            trace=[{k:v for k,v in row.items() if k!="needle"}
                   for row in csv.DictReader(f) if row["input"]=="Wire"]
        assert len(trace)==len(pcm)
    else:
        trace=path.read_text()
    return pcm, trace, cues


def dbfs(x):
    return 10*np.log10(max(1e-12, np.mean(x*x)))


def blip(lines,car):
    # Use an integral 1 Hz grid to locate peaks, reporting only the
    # nearest bin of each broad Hann-windowed harmonic. The two small
    # frequency bands correspond to the demonstrator's engine order and
    # the strongest unrelated low note on each original grid.
    mono=lines.mean(axis=2).ravel()
    window=np.hanning(len(mono))
    spectrum=abs(np.fft.rfft(mono*window,48000))
    peak=18+int(spectrum[18:800].argmax())
    source,other=(204,53) if car=="R35" else (55,94)
    def level(f):
        return 20*np.log10(max(1.e-8,spectrum[f-6:f+7].max()))
    return peak,round(level(source)-level(other),2)


def main():
    cli=argparse.ArgumentParser()
    cli.add_argument("baseline", type=Path)
    cli.add_argument("current", type=Path)
    cli.add_argument("--out", type=Path)
    args=cli.parse_args()
    # Sample inside each stage to exclude the attack of the 3-2-1 cues,
    # the camera cuts and the beginning of the throttle blip.
    spans = (("idle",11,22),("blip",38,49),("lift",73,81),
             ("squeeze",108,119),("staged",151,162),
             ("approach",180,192),("release",206,218),
             ("blend",226,238),("running",249,258))
    rows=[]
    for name in ("Pedal-Wire","R35","Trueno"):
        old, trace, cues = read(args.baseline,name)
        new, trace2, cues2 = read(args.current,name)
        assert trace==trace2 and cues==cues2, (name,"different controls, cameras or cue times")
        if name=="Pedal-Wire":
            assert np.array_equal(old,new), "isolated engine changed"
            print("Isolated R35 track unchanged",len(old)*800,"stereo samples")
            continue
        for label, lo, hi in spans:
            a,b=old[lo:hi],new[lo:hi]
            prev,level,delta=dbfs(a),dbfs(b),dbfs(b-a)
            if label=="idle":
                assert -11<level-prev<-.4,(name,"idle traffic balance")
            if label=="running":
                assert delta-level < -24 and abs(level-prev)<.25, (name,"restored field level")
            order=("","","","")
            if label=="blip":
                p0,s0=blip(a,name)
                p1,s1=blip(b,name)
                assert s1>s0+3 and s1>2, (name,"weak throttle cue",p1,s1)
                order=p0,p1,s0,s1
            row=(name,label,lo,hi-1,round(prev,2),round(level,2),round(level-prev,2),round(delta,2),*order)
            rows.append(row)
            print(*row)
    if args.out:
        with args.out.open("w",newline="") as f:
            csv.writer(f).writerows([("car","interval","first_frame","last_frame","baseline_dBFS",
                                      "live_dBFS","change_dB","residual_dBFS","old_peak_Hz","peak_Hz",
                                      "old_engine_order_dB","engine_order_dB"),*rows])


if __name__=="__main__":
    main()
