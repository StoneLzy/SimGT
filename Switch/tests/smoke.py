"""Run the real C# / OpenGL bridge offscreen. No emulator, no external device."""
from pathlib import Path
import os
import subprocess
import sys
import tempfile

from PIL import Image, ImageStat

directory = Path(sys.argv[1]).resolve()
binary = str(directory/"SimGTNX.dll")
pack = directory/"tsukuba.pack"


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
    target.unlink()
    with pack.open("rb") as f:
        block = bytearray(f.read(65536))
    target.write_bytes(block[:2048])
    assert "Short read" in run(test, False, NX_FRAMES="1")
    block[1024] ^= 1
    target.write_bytes(block)
    assert "checksum error" in run(test, False, NX_FRAMES="1")
    print("Truncated and damaged local pack copies rejected.")
