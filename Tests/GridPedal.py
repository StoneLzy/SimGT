"""Read an isolated -simSuite gridpedal run and optional complete startfilm.

Use .work/py Tests/GridPedal.py .work/QA317/gridpedal1600 \
        --film .work/QA317/startfilm1600 --out Docs/Tests/GridPedal.csv

The five wire stills come from the final display. Measure the green part
of the strip independently from the command log and the drivetrain.
"""
import argparse
import csv
from pathlib import Path
import wave

import numpy as np
from PIL import Image


def strip(path):
    with Image.open(path) as im:
        w,h=im.size
        s=min(w/1920,h/1080)
        x=w/2
        y=h/2+(973+19-540)*s
        top=round(y-1.1*s)
        crop=im.crop((round(x-166*s),top,round(x+166*s),round(y+1.1*s)))
        rgb=np.asarray(crop,dtype=float)[:,:,:3].mean(axis=0)
    r,g,b=rgb.T
    return float(np.mean((g>151)&(g-r>51)&(b-r>15)))


def tone(samples, hz):
    """Measure the dominant line before assigning its V6 harmonic order."""
    spectrum=abs(np.fft.rfft((samples-samples.mean())*np.hanning(len(samples)),65536))
    bins=np.fft.rfftfreq(65536,1/48000)
    index=np.argmax(spectrum)
    peak=bins[index]
    harmonic=round(peak/hz)
    floor=np.median(spectrum[(bins>30)&(bins<1500)])
    assert 1<=harmonic<=6 and spectrum[index]>6*floor,(peak,hz,harmonic)
    level=10*np.log10((samples*samples).mean())
    return peak/harmonic,harmonic,level


def main():
    cli=argparse.ArgumentParser()
    cli.add_argument("root",type=Path)
    cli.add_argument("--film",type=Path)
    cli.add_argument("--out",type=Path)
    a=cli.parse_args()
    root=a.root
    log=(root/"player.log").read_text()
    assert "CHECK COMPLETE gridpedal " in log and "CHECK DRAINED 0" in log and "CHECK FAIL" not in log
    with (root/"pedal.csv").open() as f:
        data={}
        for r in csv.DictReader(f):
            take=r.pop("input")
            data.setdefault(take,[]).append({k:float(v) for k,v in r.items()})
    for take in ("Wire","Radio","Keys"):
        run=data[take]
        assert len(run)==211 and next(i for i,r in enumerate(run) if r["ticks"])==196
        assert max(abs(r["command"]-r["expected"]) for r in run)<.003
        for r in run[:196]:
            assert r["speed"]==r["shaftTorque"]==0 and r["rivalThrottle"]>.77
            expected=r["command"]
            if take=="Keys" and expected>0:
                start=118 if r["frame"]>=118 else 24
                expected=min(1.,(r["frame"]-start+1)/60/.32)
            assert abs(r["request"]-expected)<.0001
            assert abs(r["micThrottle"]-expected)<.0001
            if take!="Wire" and r["frame"]>=12:
                assert abs(r["arc"]-expected)<.003
                assert abs(r["needle"]-r["rpm"]/8000)<.01
        first=run[196]
        assert first["ticks"]>0 and abs(first["request"]-first["command"])<.003
        if take!="Radio":
            assert first["throttle"]==first["micThrottle"]==first["shaftTorque"]==0
        print(take, "GO input / player / sound / torque",*[first[k] for k in
              ("command","throttle","micThrottle","shaftTorque")])
    assert data["Keys"][195]["command"]==1 and data["Keys"][196]["command"]==0
    assert abs(data["Radio"][196]["command"]-.5)<.002
    assert len(data["Team"])==20 and all(r["request"]>.77 and r["command"]==0 for r in data["Team"])
    assert len(data["EV"])==80 and max(r["rpm"] for r in data["EV"])==0
    assert .49<strip(root/"Pedal-EV-069.png")<.51
    with wave.open(str(root/"Pedal-Wire.wav")) as stream:
        assert stream.getnchannels()==2 and stream.getframerate()==48000 and stream.getsampwidth()==2
        assert stream.getnframes()==211*800
        samples=np.frombuffer(stream.readframes(stream.getnframes()),"<i2").reshape(-1,2)/32768.
    assert np.max(abs(samples))<.987
    mono=samples.mean(axis=1)
    rows=[]
    for shot,lo,hi in ((18,7,22),(42,34,51),(69,63,81),(106,98,111),(123,157,191)):
        record=data["Wire"][shot]
        actual=strip(root/f"Pedal-Wire-{shot:03d}.png")
        assert abs(actual-record["command"])<.016,(shot,actual,record)
        stable=data["Wire"][lo:hi]
        assert max(r["rpm"] for r in stable)-min(r["rpm"] for r in stable)<1
        rpm=np.median([r["rpm"] for r in stable])
        expected=np.median([r["micRpm"] for r in stable])/20
        hz,n,db=tone(mono[lo*800:hi*800],expected)
        assert abs(hz/expected-1)<.02 and -78<db<-5,(shot,hz,expected,n,db)
        row=[shot,round(record["command"],4),round(actual,4),round(record["rpm"]),round(rpm),
             round(expected,2),round(hz,2),n,round(db,2)]
        rows.append(row)
        print(*row)
    assert rows[0][4]==rows[-1][4]==980
    assert rows[-1][3]>1100, "engine inertia lost on release"
    assert min(np.diff([r[4] for r in rows[:4]]))>80
    assert min(np.diff([r[6] for r in rows[:4]]))>4
    if a.film:
        assert "CHECK DRAINED 0" in (a.film/"player.log").read_text()
        for vehicle in ("R35","Trueno"):
            pulse=[strip(a.film/vehicle/f"{i:05d}.jpg") for i in (19,42,74,114,135)]
            print(vehicle, "displayed pedal fractions", np.round(pulse,3))
            assert pulse[0]<.03 and .18<pulse[1]<.39 and pulse[2]<.03
            assert pulse[2]<pulse[3]<pulse[4] and pulse[4]>.64
    if a.out:
        with a.out.open("w",newline="") as f:
            csv.writer(f).writerows([["frame","command","bar","rpmAtFrame","rpmAfterSettling",
                 "expectedFiringHz","measuredFiringHz","harmonic","player_dBFS"],*rows])


if __name__=="__main__":
    main()
