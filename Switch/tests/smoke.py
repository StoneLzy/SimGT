"""Run the real C# / OpenGL bridge offscreen. No emulator, no external device."""
from pathlib import Path
import csv
import os
import subprocess
import sys
import tempfile

from PIL import Image, ImageStat

directory = Path(sys.argv[1]).resolve()
binary = str(directory/"SimGTNX.dll")
pack = directory/"circuits.pack"


def run(cwd, ok=True, **extra):
    env = dict(os.environ, **extra)
    result = subprocess.run(["dotnet", binary], cwd=cwd, env=env, capture_output=True, text=True, timeout=150)
    log = result.stdout + result.stderr
    if (result.returncode == 0) != ok or result.returncode < 0:
        raise RuntimeError(log)
    return log


demo = run(directory, NX_FRAMES="2700")
(directory/"lap.log").write_text(demo)
if "laps=1 best=" not in demo:
    raise RuntimeError(demo)
for frame in (1, 5, 60, 150, 350, 800, 1500, 2300):
    with Image.open(directory/f"nx-{frame:04d}.png") as image:
        assert image.size == (1280,720) and min(ImageStat.Stat(image).stddev[:3]) > 10
print("Demo completed a full lap, 3 cameras, 2 resolutions, 8 frames checked.")
print(demo.splitlines()[-2])

with tempfile.TemporaryDirectory(dir=directory) as folder:
    test = Path(folder)
    target = test/pack.name
    target.symlink_to(pack)
    log = run(test, NX_INPUT_TEST="1")
    (directory/"manual.log").write_text(log)
    rows = {}
    for line in log.splitlines():
        if line.startswith("frame "):
            _, frame, action, ticks, speed, station, resets, steer = line.split()
            rows[int(frame)] = int(action), int(ticks), float(speed), float(station), int(resets), float(steer)
    assert rows[3][0] == 2 and rows[79][2] > 1, "start and acceleration"
    assert abs(rows[50][5]) > .001, "steering"
    assert rows[80][1] == rows[110][1] and rows[111][1] == rows[110][1], "pause/resume"
    assert rows[160][2] > rows[219][2], "braking"
    assert rows[241][4] == rows[240][4] + 1, "recovery"
    assert rows[341][1:3] == (0, 0), "restart"
    assert rows[361][0] == 0 and rows[370][0] == 3, "garage and demo"
    print("Manual input, pause, recovery, restart, garage and demo passed.")
    events=run(test,NX_EVENT_TEST="1")
    runs={int(i):(kind,int(size),int(laps),int(ticks),int(pos))
          for _,i,kind,size,laps,ticks,pos in (line.split() for line in events.splitlines() if line.startswith("event "))}
    for start,laps in ((3,1),(146,1),(156,2),(182,3)):
        assert runs[start]==("Sprint",8,laps,0,5)
    assert runs[98][3]==0 and runs[119][3]>0
    assert runs[119][3]==runs[120][3]==runs[126][3]<runs[127][3]
    assert runs[212][:2]==("TimeTrial",1) and runs[242][:3]==("Endurance",8,4)
    assert runs[272][:2]==("Free",1)
    assert runs[338][:2]==("Free",1)
    print("Garage: 1-3 lap sprints, P5 standing starts, countdown, pause, restart, time trial, endurance and free run passed.")
    assert not (test/"traces").exists()
    run(test, NX_FRAMES="1500", NX_TRACE_TEST="1")
    file, = (test/"traces").glob("*.csv")
    with file.open() as f:
        trace = [{k:int(v) for k,v in row.items()} for row in csv.DictReader(f)]
    assert len(trace) == 1500 and [r["mark"] for r in trace if r["mark"]] == [1,2]
    assert all(b["frame"] == a["frame"]+1 and abs(b["start_us"]-a["start_us"]-a["frame_us"]) <= 1
               for a,b in zip(trace,trace[1:]))
    for r in trace:
        assert 0 <= sum(r[k+"_us"] for k in ("input","sim","draw","audio","swap")) <= r["frame_us"]+2
    assert {r["height"] for r in trace} == {540,720}
    assert {r["variant"] for r in trace} == {1,2,3}
    assert [r["variant"] for r in trace if r["mark"]] == [2,2]
    assert {r["view"] for r in trace} == {0,1,2}
    assert all(r["mode"] == 2 and r["steps"] == 8 and r["draws"]>0 for r in trace if r["mark"])
    analyze = Path(__file__).resolve().parents[1]/"tools/trace.py"
    summary = subprocess.check_output([sys.executable, str(analyze), str(file)], text=True)
    assert "MARK 01" in summary and "MARK 02" in summary and summary.count("Peak +")==2
    print("Trace opt-in, markers, frame ordering, stage timings and export passed.")
    target.unlink()
    with pack.open("rb") as f:
        block = bytearray(f.read(65536))
    target.write_bytes(block[:2048])
    assert "Short read" in run(test, False, NX_FRAMES="1")
    block[1024] ^= 1
    target.write_bytes(block)
    assert "checksum error" in run(test, False, NX_FRAMES="1")
    print("Truncated and damaged local pack copies rejected.")
