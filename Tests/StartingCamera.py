"""Check live grid cameras and join the two 60 Hz takes with their own game audio.
No player launch, hardware listening or retiming. Example from the project:
    .work/py Tests/StartingCamera.py .work/QA317/startlens1920 \
        --film .work/QA317/startfilm1600 --movie Docs/Media/StartingGrid.mp4 \
        --out Docs/Tests/StartingGrid.csv --audio Docs/Tests/StartingAudio.csv \
        --letters Docs/Tests/StartingType.csv
"""
import argparse
import csv
from itertools import groupby
import json
from pathlib import Path
import re
import subprocess
import tempfile
import wave

import numpy as np
from PIL import Image, ImageFont
from scipy.signal import fftconvolve
from scipy.ndimage import maximum_filter

FONT = Path(__file__).resolve().parents[1] / "Assets/Resources/Style/SimGTGrid.ttf"

STARTERS = ("R35", "Trueno", "LeMans", "Abarth", "R34")
TAKES = STARTERS[:2]
FRAMES = 258
RATE = 48000
SAMPLES = RATE // 60
FIELDS = ("file", "hz", "shot", "frames", "min_own_m", "min_rival_m", "min_road_m",
          "min_side_m", "max_m_s", "min_focus_m", "max_focus_m", "vfov_from", "vfov_to")


def player(root, suite):
    log = (root / "player.log").read_text()
    assert f"CHECK COMPLETE {suite} " in log and "CHECK DRAINED 0" in log, root
    assert "CHECK FAIL" not in log and "Exception:" not in log, root
    print(*re.findall(r"^START .*frames clearance.*", log, re.M), sep="\n")


def check_digits(root):
    # Detect the legacy five-lens HUD at both scales, without objecting to
    # red brake lamps or real track lights anywhere else in the same frame.
    samples = [(56, 149, 38.5), (68, 149, 38.5), (95, 304, 68), (108, 304, 68)]
    for name in STARTERS:
        for frame, cy, step in samples:
            path, = root.glob(f"Start-*-{name}-{frame:03d}.png")
            with Image.open(path) as image:
                s = min(image.width/1920, image.height/1080)
                y = round(image.height/2+(cy-540)*s)
                ref = [114, 241, 188] if frame == 108 else [255, 101, 84]
                hits = 0
                for j in range(-2, 3):
                    x = round(image.width/2+j*step*s)
                    spot = np.asarray(image.crop((x-2,y-2,x+3,y+3)),float)[:,:,:3]
                    hits += int(abs(spot.mean((0,1))-ref).max() < 32)
                assert hits < 3, ("signal lights in countdown", path, hits)
    for view in ("SkipSeat", "SkipChase", "Team", "TeamGo"):
        with Image.open(root / ("Countdown-" + view + ".png")) as image:
            image.verify()
    print("20 HUD samples free of the old signal row, four manual and team views present")


def read_mark(path, mark):
    # Check the measured location independently of Unity's font metrics.
    # Allow subpixel hinting differences between the two font rasterisers.
    with Image.open(path) as image:
        s = min(image.width/1920,image.height/1080)
        em = round((137 if mark=="GO" else 176)*s)
        f = ImageFont.truetype(str(FONT), em)
        mask = f.getmask(mark, "L")
        glyph = np.asarray(mask,dtype="f").reshape(mask.size[::-1])/255
        pad = round(11*s)
        glyph = np.pad(glyph,pad)
        y,x = np.nonzero(glyph>.5)
        margin = round(49*s)
        h,w = glyph.shape
        cx = image.width*.5
        cy = image.height*.5+(238-540)*s
        left,top = round(cx-w*.5)-margin,round(cy-h*.5)-margin
        crop = image.crop((left,top,left+w+2*margin,top+h+2*margin))
        rgb = np.asarray(crop,dtype="f")[:,:,:3]
    edge = maximum_filter(glyph,2*pad+1)-glyph
    # Prefer the expected near-neutral ink and its darker surrounding edge.
    lit = np.clip((np.min(rgb,axis=2)-139)/101,0,1)
    search = glyph/glyph.sum()-.68*edge/edge.sum()
    scores = fftconvolve(lit,search[::-1,::-1],mode="valid")
    v,u = np.unravel_index(scores.argmax(),scores.shape)
    patch = lit[v:v+h,u:u+w]
    core = float(np.mean(patch[glyph>.95]))
    surround = float(np.mean(patch[edge>.8]))
    centre_x = (left+u+.5*(x.max()+x.min()+1)-cx)/s
    centre_y = (top+v+.5*(y.max()+y.min()+1)-cy)/s
    return [path.name, mark, round(960+centre_x,1), round(238+centre_y,1),
            int(round((y.max()-y.min()+1)/s)), round(core,4), round(surround,4)]

def samples(lens, film):
    for name in STARTERS:
        for j,key in ((27,"3"),(56,"2"),(79,"1"),(108,"GO")):
            path, = lens.glob(f"Start-*-{name}-{j:03d}.png")
            yield read_mark(path,key)
    for view,key in (("SkipSeat","3"),("SkipChase","1"),("Team","3"),("TeamGo","GO")):
        yield read_mark(lens/f"Countdown-{view}.png",key)
    if film:
        for name in TAKES:
            for j,key in ((26,"3"),(91,"2"),(156,"1"),(218,"GO")):
                rec = read_mark(film/name/f"{j:05d}.jpg",key)
                rec[0]=name+"/"+rec[0]
                yield rec


def lettering(lens, film, target):
    rows = list(samples(lens, film))
    for name, mark, x, y, h, inside, outside in rows:
        assert abs(x-960) < 8 and abs(y-238) < 7, ("mark moved", name, mark, x, y)
        assert inside > .91 and inside-outside > .67, ("unclear mark", name, inside, outside)
        assert y-.5*h > 151, ("mirror overlap", name)
    if target:
        with target.open("w", newline="") as stream:
            csv.writer(stream).writerows([["frame", "mark", "centre_x", "centre_y", "height",
                                            "coreScore", "edgeScore"], *rows])
    print(len(rows), "validated 3, 2, 1 or GO glyphs at the same optical centre")


def check_track(root, name, hz, table):
    with (root / (name + ".csv")).open() as stream:
        path = list(csv.DictReader(stream))
    assert path and all(float(row["time"]) < 0 for row in path)
    for i, row in enumerate(path):
        assert int(row["frame"]) == i
        assert abs(float(row["time"]) + 3.27 - (i + 1) / hz) < .0002
    segments = [(int(k), list(rows)) for k, rows in groupby(path, lambda r: r["shot"])]
    assert [k for k, _ in segments] == [3, 2, 1]
    for index, rows in segments:
        xyz = np.array([[float(r["eye" + a]) for a in "XYZ"] for r in rows])
        velocity = np.linalg.norm(np.diff(xyz, axis=0), axis=1) * hz
        limits = [min(float(r[key]) for r in rows) for key in ("clearance", "other", "ground", "paved")]
        assert all(a > b for a, b in zip(limits, (.27, .38, .19, .22)))
        assert .3 < velocity.max() < 5.8 and velocity.mean() > .1, (name, index, velocity)
        history = [int(r["history"]) for r in rows]
        assert history == list(range(1, len(rows) + 1)), (name, index, history)
        focus = [float(r["focus"]) for r in rows]
        assert .21 < min(focus) <= max(focus) < 10
        table.append([name, hz, index, len(rows), *limits, round(velocity.max(), 3),
                      min(focus), max(focus), rows[0]["verticalFov"], rows[-1]["verticalFov"]])
    margin = .093 if name in ("R35", "LeMans") else .485
    assert abs(float(path[-1]["time"]) + margin) <= 1 / hz
    return [int(rows[0]["frame"]) for _, rows in segments[1:]] + [len(path)]


def film_changes(root, name, shots):
    files = sorted((root / name).glob("*.jpg"))
    assert len(files) == FRAMES
    prev, change = None, []
    for j, frame in enumerate(files):
        assert frame.stem == f"{j:05d}"
        with Image.open(frame) as im:
            pixels = np.asarray(im)
            h, w = pixels.shape[:2]
            interior = pixels[h // 5: h * 4 // 5:4, w // 8: w * 7 // 8:4, :3].astype("f")
            if prev is not None:
                change.append(np.abs(interior - prev).mean())
            prev = interior
    delta = np.array(change)
    assert delta.min() > 0, ("duplicate frame", name, delta.argmin() + 1)
    cuts = shots if name == "Trueno" else shots[:2]
    noncut = [j for j in range(6, FRAMES) if j not in cuts]
    peak = delta[np.array(noncut) - 1].max()
    print(name, "cuts at", cuts, "mean RGB step at cuts", delta[np.array(cuts)-1].round(2),
          "max within shot after fade", round(float(peak), 3))
    return w, h


def audio_take(root, name, shots, cues):
    with wave.open(str(root / (name + ".wav")), "rb") as stream:
        assert stream.getframerate() == RATE and stream.getnchannels() == 2
        assert stream.getsampwidth() == 2 and stream.getnframes() == FRAMES * SAMPLES
        pcm = np.frombuffer(stream.readframes(stream.getnframes()), "<i2").reshape(-1, 2) / 32768
    assert .002 < abs(pcm).max() < .98
    mono = pcm.mean(axis=1)
    logs = re.findall(rf"^START CUE {name} frame (\d+) sample (\d+) hz (\d+) digit (\d+) "
                      r"engine (\d+) mic (\d+)", (root / "player.log").read_text(), re.M)
    assert len(logs) == 4, logs
    for k, stamp in enumerate(logs):
        frame, index, frequency, digit, engine, mic = map(int, stamp)
        expected = [0, shots[0], shots[1], int(3.27 * 60)][k]
        assert frame == expected and index == expected * SAMPLES and digit == 3-k
        assert frequency == (538 if digit else 1051)
        if frame in shots[:2]:
            assert engine == mic, ("Doppler on a camera cut", name, frame, engine, mic)
        # Also check the actual audio waveform over the first 50 ms. Logging
        # a cue without mixing it into the printed samples must not pass.
        length = RATE // 20
        window = np.hanning(length)
        tone = np.exp(-2j * np.pi * frequency * np.arange(length) / RATE)
        amplitude = 2 * abs((mono[index:index+length] * window) @ tone) / window.sum()
        assert amplitude > .008, (name, frame, index, amplitude)
        cues.append([name, digit, frame, index, frequency, engine, mic, round(20*np.log10(amplitude), 2)])
    print(name, "peak", round(abs(pcm).max(), 4), "cue amplitudes dBFS", [r[-1] for r in cues[-4:]])
    return mono


def audio_round_trip(movie, printed):
    data = subprocess.check_output(["ffmpeg", "-nostdin", "-v", "error", "-i", str(movie),
                                    "-map", "0:a:0", "-ac", "2", "-f", "f32le", "pipe:1"])
    decoded = np.frombuffer(data, "<f4").reshape(-1, 2).mean(axis=1)
    expected = np.concatenate(printed)
    assert len(expected) <= len(decoded) < len(expected) + 1024
    a = expected - expected.mean()
    b = decoded[:len(expected)] - decoded[:len(expected)].mean()
    nfft = 1 << (2*len(a)-1).bit_length()
    correlation = np.fft.irfft(np.fft.rfft(b, nfft) * np.fft.rfft(a, nfft).conj())
    peak = int(correlation.argmax())
    lag = peak if peak < nfft // 2 else peak - nfft
    score = correlation[peak] / np.sqrt((a @ a)*(b @ b))
    print("decoded AAC vs printed samples", lag, "samples offset, correlation", round(score, 5))
    assert abs(lag) < 24 and score > .94


def export(root, size, output, printed):
    output.parent.mkdir(exist_ok=True, parents=True)
    with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
        movie = Path(tmp) / "grid.mp4"
        inputs = [s for name in TAKES for s in ("-framerate", "60", "-i", str(root / name / "%05d.jpg"))]
        inputs.extend(s for name in TAKES for s in ("-i", str(root / (name + ".wav"))))
        # Unity's JPEGs are full-range JFIF. Convert once and write a
        # corresponding AVC bitstream and MP4 colour description.
        subprocess.run(["ffmpeg", "-nostdin", "-v", "error", *inputs, "-filter_complex",
                        "[0:v][1:v]concat=n=2:v=1:a=0,scale=in_range=full:out_range=limited:"
                        "in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p,"
                        "setparams=range=limited:color_primaries=bt709:color_trc=bt709:colorspace=bt709[v];"
                        "[2:a]afade=t=out:st=4.27:d=0.03:curve=hsin[r];"
                        "[3:a]afade=t=out:st=4.27:d=0.03:curve=hsin[t];"
                        "[r][t]concat=n=2:v=0:a=1[a]",
                        "-map", "[v]", "-map", "[a]", "-c:a", "aac", "-b:a", "192k", "-ar", str(RATE),
                        "-threads", "4", "-c:v", "libx264", "-crf", "18", "-preset", "fast",
                        "-maxrate", "18M", "-bufsize", "24M", "-color_range", "tv",
                        "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
                        "-x264-params", "colorprim=bt709:transfer=bt709:colormatrix=bt709:fullrange=off",
                        "-movflags", "+faststart", str(movie)], check=True)
        video, audio = json.loads(subprocess.check_output(["ffprobe", "-v", "error", "-show_streams",
                                                           "-of", "json", str(movie)]))["streams"]
        assert audio["channels"] == 2 and int(audio["sample_rate"]) == RATE
        assert abs(float(video["duration"])-float(audio["duration"])) < .001
        assert (video["width"], video["height"]) == size
        assert video["avg_frame_rate"] == "60/1" and int(video["nb_frames"]) == len(TAKES) * FRAMES
        assert video["color_range"] == "tv" and video["pix_fmt"] == "yuv420p"
        assert all(video[field] == "bt709" for field in ("color_space", "color_primaries", "color_transfer"))
        audio_round_trip(movie, printed)
        movie.replace(output)
    print(output, size, len(TAKES) * FRAMES, "frames at 60 Hz")


def main():
    cli = argparse.ArgumentParser()
    cli.add_argument("lens", type=Path)
    cli.add_argument("--film", type=Path)
    cli.add_argument("--movie", type=Path)
    cli.add_argument("--out", type=Path)
    cli.add_argument("--audio", type=Path)
    cli.add_argument("--letters", type=Path)
    args = cli.parse_args()
    if (args.movie or args.audio) and not args.film:
        cli.error("--movie and --audio require --film")
    rows = []
    player(args.lens, "startlens")
    check_digits(args.lens)
    lettering(args.lens, args.film, args.letters)
    for name in STARTERS:
        check_track(args.lens, name, 30, rows)
        assert len(list(args.lens.glob(f"Start-*-{name}-*.png"))) == 8
    if args.film:
        player(args.film, "startfilm")
        sizes = set()
        printed, cues = [], []
        for name in TAKES:
            shots = check_track(args.film, name, 60, rows)
            sizes.add(film_changes(args.film, name, shots))
            printed.append(audio_take(args.film, name, shots, cues))
        assert len(sizes) == 1
        if args.movie:
            export(args.film, sizes.pop(), args.movie, printed)
        if args.audio:
            with args.audio.open("w", newline="") as f:
                csv.writer(f).writerows([["car", "digit", "frame", "sample", "hz", "engine_rpm",
                                          "mic_rpm", "cue_dBFS"], *cues])
    if args.out:
        with args.out.open("w", newline="") as f:
            csv.writer(f).writerows([FIELDS, *rows])
    print(len(rows), "camera moves passed")


if __name__ == "__main__":
    main()
