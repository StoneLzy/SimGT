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

sys.path.insert(0, str(Path(__file__).resolve().parents[1]/"tools"))
import live
import trace

directory = Path(sys.argv[1]).resolve()


def check(case, disconnected=False):
    with tempfile.TemporaryDirectory(dir=directory) as tmp:
        folder = Path(tmp)
        (folder/"tsukuba.pack").symlink_to(directory/"tsukuba.pack")
        parent, child = socket.socketpair()
        parent.settimeout(30)
        expected = {"suite": [540, 720, 540, 540], "preview": [540],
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
        with backup.open() as f:
            rows = [{k:int(v) for k,v in record.items()} for record in csv.DictReader(f)]
        marks = [r for r in rows if r["mark"]]
        assert len(rows) == 2271*len(expected)
        assert [m["height"] for m in marks] == expected
        assert [m["pass"] for m in marks] == list(range(1, len(expected)+1))
        assert all(r["docked"] == -1 and r["scenario"] == live.TESTS[case] for r in rows)
        assert all(m["tail_mpx"] > 0 and m["mark"] == m["pass"] for m in marks)
        measures = list(trace.measurements(rows))
        laps = [item for item in measures if item["window"] == "lap"]
        assert [item["height"] for item in laps] == expected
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
            pair = case == "save" or (case == "suite" and m["pass"] > 2)
            event_ms = 53300 if pair else 24000
            assert 0 <= m["lap_ms"]-event_ms < 34
            assert m["capture_rc"] == (-2 if pair and m is marks[-1] else -1)
        if case == "preview":
            with Image.open(folder/"latest.png") as image:
                assert image.size == (320, 180) and min(ImageStat.Stat(image).stddev[:3]) > 10
        else:
            assert not (folder/"latest.png").exists()
        print(f"{case} passed, {len(rows)} frames, {len(marks)} marks, " +
              ("offline fallback" if disconnected else "all streamed rows match the local backup"))


check("suite")
check("preview")
check("laps", disconnected=True)
check("save")
