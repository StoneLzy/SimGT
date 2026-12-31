"""Exercise the real native lab and Python nxlink reader without a console."""
from contextlib import redirect_stdout
import csv
import io
import json
import os
from pathlib import Path
import socket
import subprocess
import sys
import tempfile

from PIL import Image, ImageStat
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]/"tools"))
import live
import trace

directory = Path(sys.argv[1]).resolve()


def test_windows():
    def stream(durations):
        return [dict(frame_us=dt,lap_ms=i*100) for i,dt in enumerate(durations)]
    assert trace.slowest_second(stream([999999])) is None
    assert trace.slowest_second(stream([100000]*10)) == (10.0,0,1000000)
    assert trace.slowest_second(stream([100000]*10+[250000]*4)) == (4.0,1000,1000000)
    assert trace.slowest_second(stream([350000]*4)) == (3000000/1050000,0,1050000)
    assert trace.slowest_second(stream([100000,1100000])) == (1000000/1100000,100,1100000)


def check(case, disconnected=False):
    with tempfile.TemporaryDirectory(dir=directory) as tmp:
        folder = Path(tmp)
        (folder/"circuits.pack").symlink_to(directory/"circuits.pack")
        parent, child = socket.socketpair()
        parent.settimeout(30)
        expected = {"auto": [540,0,720,0,540], "drive": [540,540,720,540], "stills": [540], "aa": [540,540,720,720,540,720],
                    "power": [720, 720, 720, 540, 720],
                    "profile": [540, 540, 720, 720, 540, 540],
                    "suite": [540, 720, 540, 540], "preview": [540],
                    "laps": [540, 720], "save": [540, 540]}[case]
        env = dict(os.environ, NX_LAB="sg-"+case, NX_LAB_FD=str(child.fileno()),
                   NX_FRAMES=str(2271*len(expected)+10))
        with parent, child, (folder/"run.log").open("wb") as log, subprocess.Popen(
                ["dotnet", str(directory/"SimGTNX.dll")], cwd=folder, env=env,
                pass_fds=[child.fileno()], stdout=log, stderr=log) as process:
            child.close()
            try:
                if disconnected:
                    # A disconnected Mac must not stop a lap or prevent the SD backup.
                    parent.close()
                else:
                    with parent.makefile("rb") as stream, redirect_stdout(io.StringIO()):
                        live.read_stream(stream, folder, case)
                if process.wait(timeout=60) != 0:
                    raise RuntimeError((folder/"run.log").read_text())
            finally:
                if process.poll() is None:
                    process.kill()
        backup, = (folder/"traces").glob("*.csv")
        if not disconnected:
            assert (folder/"frames.csv").read_bytes() == backup.read_bytes()
        rows = trace.read_log(backup)
        marks = [r for r in rows if r["mark"]]
        assert len(rows) == 2271*len(expected)
        assert all(m["height"] in ((540,720) if not h else (h,)) for m,h in zip(marks,expected))
        assert [m["pass"] for m in marks] == list(range(1, len(expected)+1))
        assert all(r["docked"] == -1 and r["scenario"] == live.TESTS[case] for r in rows)
        assert all(m["tail_mpx"] > 0 and m["mark"] == m["pass"] for m in marks)
        measures = list(trace.measurements(rows))
        laps = [item for item in measures if item["window"] == "lap"]
        assert [item["height"] for item in laps] == ([] if case=="stills" else expected)
        assert all(item["frames"] == 2166 for item in laps)  # After start, before next lap
        if case == "suite":
            trace.write_summary(rows, folder/"summary.csv")
            with (folder/"summary.csv").open() as f:
                # Host wall time is much shorter than the synthetic lap.
                summary = list(csv.DictReader(f))
                assert len(summary) == len(measures)
                assert sum(item["window"] == "+0..+2" for item in summary) == 4
            trace.write_perfetto(rows[:100], folder/"timeline.json")
            events = json.loads((folder/"timeline.json").read_text())["traceEvents"]
            assert sum(e["ph"] == "X" for e in events) == 100
            assert sum(e["ph"] == "C" and e["name"] == "frame_us" for e in events) == 100
            # Stopping mid-lap or changing mode must not yield a full-lap comparison.
            assert not any(m["window"] == "lap" for m in trace.measurements(rows[:2100]))
        for m in marks:
            pair = case == "save" or (case in ("suite","profile") and m["pass"] > len(expected)-2)
            event_ms = 53300 if pair else 24000
            assert 0 <= m["lap_ms"]-event_ms < 34
            assert m["capture_rc"] == (-2 if pair and m is marks[-1] else -1)
        if case == "preview":
            with Image.open(folder/"latest.png") as image:
                assert image.size == (320, 180) and min(ImageStat.Stat(image).stddev[:3]) > 10
        else:
            assert not (folder/"latest.png").exists()
        if case == "stills":
            assert len(list(folder.glob("pose-*.png")))==12
            for shot in range(1,4):
                for h in (540,720):
                    def render(name):
                        with Image.open(folder/f"pose-{shot}-{h}p-{name}.png") as im:
                            assert im.size == (1280,720)
                            return np.asarray(im.convert("RGB"),dtype=np.float32)
                    base,aa=render("base"),render("aa")
                    assert base[:80,:,2].mean()>base[-80:,:,2].mean()
                    assert .01<np.abs(aa-base).mean()<12
        if case in ("auto","drive","laps","preview"):
            assert all(r["variant"] == 2 and r["capture_rc"] == -1 for r in rows)
        if case == "auto":
            # A change of target inside an adaptive lap preserves the lap.
            # The same event in a fixed baseline invalidates that lap.
            for r in rows:
                if r["pass"] in (1,2) and 32000 < r["lap_ms"] < 42000:
                    r["height"]=720
            changed = [m for m in trace.measurements(rows) if m["window"]=="lap"]
            assert [m["pass"] for m in changed]==[2,3,4,5]
            assert changed[0]["resolution_changes"]==2 and 13<changed[0]["native_frame_pct"]<15
            trace.write_summary(rows,folder/"summary.csv")
        if case == "drive":
            assert all(r["gpu_us"] == r["gpu_frame"] == -1 for r in rows)
            assert all(r[k+"_us"]==0 for r in rows for k in trace.DRAW_STAGES)
            assert all(lap["gpu_samples"]==0 and lap["track_ms"] is None for lap in laps)
        if case == "aa":
            assert [m["variant"] for m in marks] == [1,2,1,2,2,2]
            assert all(m["capture_rc"] == -1 and m["apm_mode"] == -1 for m in marks)
        if case == "power":
            assert all(m["variant"] == 1 and m["capture_rc"] == -1 for m in marks)
            assert all(r["apm_mode"] == r["apm_rc"] == r["charger"] == r["battery_pct"] ==
                       r["soc_mc"] == r["usb_mv"] == r["usb_ma"] == -1 and r["apm_config"] == 0
                       for r in rows)
            assert all(r["gpu_khz"] == r["cpu_khz"] == r["emc_khz"] == -1 for r in rows)
        if case == "profile":
            assert [m["variant"] for m in marks] == [0,1,1,0,1,1]
            assert all(r["cpu_khz"] == r["gpu_khz"] == r["emc_khz"] == -1 for r in rows)
            assert all(sum(r[k+"_us"] for k in ("setup","sky","track","car","resolve","hud"))
                       <= r["draw_us"] for r in rows)
            assert all(r["gpu_frame"] == r["gpu_us"] == -1 or
                       (0 <= r["gpu_frame"] < r["frame"] and r["gpu_us"] >= 0) for r in rows)
            assert all(rows[r["gpu_frame"]]["gpu_elapsed_us"] == r["gpu_us"]
                       for r in rows if r["gpu_frame"] >= 0)
            assert sum(r["gpu_samples"] for r in laps) <= 2166*len(laps)
            for a,b in [(0,1),(3,2)]:
                ref = rows[2271*a:2271*(a+1)]
                new = rows[2271*b:2271*(b+1)]
                assert all(r["tail_mpx"] == n["tail_mpx"] and r["station_dm"] == n["station_dm"]
                           for r,n in zip(ref,new))
                before,after = (sum(r["tris"] for r in group) for group in (ref,new))
                assert after < before
                for frame in range(101, 2272, 200):
                    def pixels(index):
                        with Image.open(folder/f"nx-{10000+index*2271+frame}.png") as im:
                            return np.asarray(im)
                    assert np.array_equal(pixels(a), pixels(b)), (a,b,frame)
                print(f"{ref[0]['height']}p, {before/2271:.0f} -> {after/2271:.0f} triangles/frame, "
                      "11 scene pairs identical before HUD")
        print(f"{case} passed, {len(rows)} frames, {len(marks)} marks, " +
              ("offline fallback" if disconnected else "all streamed rows match the local backup"))


test_windows()
check("auto")
check("drive")
check("stills")
check("aa")
check("power")
check("profile")
check("suite")
check("preview")
check("laps", disconnected=True)
check("save")
