"""Assemble native 60 Hz frames with their matching 48 kHz game stereo.
To reproduce, copy Tests/ShowreelCuts.txt to cuts.txt inside a fresh
-simCheck directory. Capture -simSuite showreel at 1920x1080 and wait for
CHECK DRAINED 0. Use the resulting directory in place of the example:
    .work/py Tests/Showreel.py .work/QA321/showreel1920 \
        --movie Docs/Media/SimGT-60s.mp4 --reference .work/QA321/reel.wav
No display capture, music, graphics, synthetic frames, time remapping or
interpolation. Extra samples from each side of an edit are only used as
short crossfade handles, without shifting or shrinking either take.
"""
import argparse
import csv
import json
from pathlib import Path
import subprocess
import tempfile
import wave

import numpy as np
from PIL import Image

FPS = 60
RATE = 48000
PAIR = RATE // FPS
DURATION = 60


def amplitude(db):
    return 10 ** (db / 20.0)


def db(energy):
    return 20 * np.log10(np.maximum(1e-12, energy))


def stereo(path):
    with wave.open(str(path), "rb") as source:
        assert source.getnchannels() == 2 and source.getsampwidth() == 2
        assert source.getframerate() == RATE
        return (np.frombuffer(source.readframes(source.getnframes()), "<i2")
                .reshape(-1, 2).astype(float) / 32768)


def store(path, mix):
    data = np.rint(mix * 32767)
    assert np.all(np.isfinite(data)) and np.max(abs(data)) < 32767
    with wave.open(str(path), "wb") as stream:
        stream.setnchannels(2)
        stream.setsampwidth(2)
        stream.setframerate(RATE)
        stream.writeframes(data.astype("<i2").tobytes())



def assemble(root, shots, seq, timeline):
    # Every cut has as many stereo sample pairs as its corresponding
    # photographs require. Each row in the timeline has an exclusive end.
    material, cue, ledger = [], 0, []
    prior = None
    for label, begin, size, trim_db in shots:
        end = begin + size
        total = int((root / (label + ".done")).read_text())
        pcm = stereo(root / (label + ".wav"))
        with (root / (label + ".csv")).open() as f:
            log = list(csv.DictReader(f))
        assert total == len(log) and len(pcm) == total * PAIR
        assert begin >= 0 and end <= total and size > 0
        assert all(int(row['frame']) == index for index, row in enumerate(log))
        steps = np.diff([float(row["seconds"]) for row in log])
        assert np.abs(steps - 1/FPS).max() < (.011 if label == 'Launch' else .00012)
        if label == "Launch":
            assert begin == 0 and len(set(row["peakCue"] for row in log)) == 4
        if label == "Kerb":
            assert max(float(row["kerb"]) for row in log[begin:end]) > .08
        if label == "Tyres":
            assert min(float(row["service"]) for row in log[begin:end]) >= 0
        if label in ("Oval", "Downpour", "Spray"):
            # These pairs use alternate cameras on the *same* race. The
            # nearest frame in the second angle follows the first in time.
            gap = float(log[begin]["seconds"]) - prior
            assert abs(gap * FPS - 1) <= .51, (label, gap)
        prior = float(log[end-1]["seconds"])
        for i in range(size):
            raw = root / label / f"{begin+i:05d}.jpg"
            assert raw.is_file()
            with Image.open(raw) as source:
                assert source.size == (1920, 1080)
            (seq / f"{cue+i:05d}.jpg").symlink_to(raw.resolve())
        part = pcm[begin*PAIR:end*PAIR]
        rms_db = db(np.mean(part * part) ** .5)
        ledger.append((label,cue,cue+size,begin,end,round(cue/FPS,6),size/FPS,
                       log[begin]["seconds"],log[end-1]["seconds"],trim_db,round(rms_db,2)))
        material.append((cue*PAIR,begin*PAIR,end*PAIR,pcm*amplitude(trim_db)))
        cue += size
        print(f"{label:>12} end {cue:4d}f {cue/FPS:6.2f}s  RMS {rms_db:5.1f} + ({trim_db}) dB")
    assert cue == DURATION * FPS
    if timeline:
        with timeline.open("w", newline="") as f:
            write = csv.writer(f)
            write.writerow(("take","in","out","source_in","source_out","time_s","duration_s",
                            "game_first_s","game_last_s","trim_db","raw_rms_dbfs"))
            write.writerows(ledger)
    mix = np.concatenate([pcm[s:e] for _,s,e,pcm in material],axis=0)
    # Equal-power overlaps are centred on each visual cut. Leave cues and
    # shifts at their original sample indices, never time stretch the tail.
    for prev, nxt in zip(material,material[1:]):
        _, _, tail, left = prev
        cut, head, _, right = nxt
        n = min(2*PAIR, head, len(left)-tail)
        assert n > 0
        t = np.linspace(0., np.pi/2, 2*n)[:,None]
        mix[cut-n:cut+n] = (left[tail-n:tail+n]*np.cos(t)
                           +right[head-n:head+n]*np.sin(t))
    mix[:96] *= np.linspace(0,1,96)[:,None]
    mix[-13*PAIR:] *= np.cos(np.linspace(0,np.pi/2,13*PAIR)[:,None])**2
    assert mix.shape == (PAIR*FPS*DURATION,2)
    gain = min(3., -1.75-float(db(np.max(np.abs(mix)))))
    print(f"Common gain {gain:.3f} dB")
    return mix * amplitude(gain)


def encode(seq, stereo_path, result):
    # Unity captures JPEGs in the full range. Convert the JPEG YUV matrix,
    # preserving RGB screen colours in conventional limited-range Rec.709.
    graph = ("scale=iw:ih:flags=lanczos+accurate_rnd:in_range=full:out_range=tv:"
             "in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p,"
             "setparams=range=limited:color_primaries=bt709:color_trc=bt709:colorspace=bt709,"
             "fade=t=out:start_frame=3588:nb_frames=11")
    subprocess.run([
        "ffmpeg", "-nostdin","-v","error","-xerror","-y",
        "-framerate","60","-start_number","0","-i",str(seq/"%05d.jpg"),
        "-i",str(stereo_path),"-map","0:v:0","-map","1:a:0",
        "-vf",graph,"-c:v","libx264","-threads","6","-preset","fast","-crf","16.5",
        "-maxrate","34M","-bufsize","45M","-profile:v","high","-level:v","4.2",
        "-g","120","-colorspace","bt709","-color_primaries","bt709",
        "-color_trc","bt709","-color_range","tv","-pix_fmt","yuv420p",
        "-c:a","aac","-b:a","256k","-ar","48000","-ac","2",
        "-map_metadata","-1","-movflags","+faststart",str(result)],check=True)
    stats = json.loads(subprocess.check_output(["ffprobe", "-v", "error",
                        "-show_streams","-of","json",str(result)]))["streams"]
    video, audio = stats
    assert video["nb_frames"] == "3600" and video["avg_frame_rate"] == "60/1"
    assert video["color_range"] == "tv" and video["color_space"] == "bt709"
    assert audio["sample_rate"] == "48000" and audio["channels"] == 2
    assert abs(float(audio["duration"])-60)<1/RATE
    print("Completed",result,round(result.stat().st_size/1e6,2),"MB")


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("root",type=Path)
    p.add_argument("--movie",type=Path)
    p.add_argument("--reference",type=Path)
    p.add_argument("--timeline",type=Path)
    args = p.parse_args()
    missing = [label for label, *_ in SHOTS if not (args.root / (label + ".done")).exists()]
    if missing:
        p.error("Waiting for completed takes: " + ", ".join(missing))
    with tempfile.TemporaryDirectory() as folder:
        seq = Path(folder)
        mix = assemble(args.root, SHOTS, seq, args.timeline)
        output = args.reference or seq/"stereo.wav"
        store(output, mix)
        if args.movie:
            encode(seq,output,args.movie)


# Label, first frame, frame count and static level trim (dB).
SHOTS = (
    ("Launch", 0, 311, 0.1),
    ("Scream", 2, 116, 4.6),
    ("GT40", 9, 148, 1),
    ("Forest", 30, 182, -0.6),
    ("Kerb", 51, 195, 1.5),
    ("Rivazza", 25, 194, 1.9),
    ("Bank", 52, 223, -1.2),
    ("Oval", 11, 115, 1.7),
    ("Sunset", 13, 177, 1.2),
    ("Wipers", 6, 257, 1.5),
    ("Downpour", 14, 189, -0.1),
    ("Glow", 56, 153, 3.1),
    ("Spray", 7, 246, 1.2),
    ("Approach", 66, 142, 1),
    ("Tyres", 4, 299, 0.7),
    ("City", 8, 198, 0.3),
    ("Tunnel", 33, 156, 1.4),
    ("Passage", 76, 299, 0.8),
)

if __name__ == "__main__":
    main()

