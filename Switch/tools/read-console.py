"""Offline reader for original 1280x720 libnx text captures. Never scan an Album."""
import hashlib
from pathlib import Path
import subprocess
import sys
import os

import numpy as np
from PIL import Image


def font():
    root = Path(__file__).resolve().parents[2]
    dev = Path(os.environ.get("NX_DEV_ROOT", root.parent/"Switch_Games_Devs"))
    image = (dev/"scripts/image").read_text().strip()
    data = subprocess.check_output(["docker", "run", "--rm", "--network", "none", "--pull", "never",
                                    "--platform", "linux/arm64", image, "bash", "-ec", """
        cd /tmp
        export PATH=$DEVKITPRO/devkitA64/bin:$PATH
        aarch64-none-elf-ar x "$DEVKITPRO/libnx/lib/libnx.a" default_font.bin.o
        aarch64-none-elf-objcopy -O binary default_font.bin.o font.bin
        cat font.bin
    """])
    if len(data) != 8192:
        raise ValueError("Expected 256 monochrome glyphs")
    rows = np.frombuffer(data, "<u2").reshape(256, 16)[32:127]
    return ((rows[:, :, None] >> np.arange(15, -1, -1)) & 1).reshape(95, -1).astype("f")


def decode(path, glyphs):
    with Image.open(path) as im:
        if im.size != (1280, 720) or im.mode != "RGB":
            raise ValueError("Expected an original system screenshot")
        pixels = np.asarray(im).max(axis=-1)
    cells = pixels.reshape(45, 16, 80, 16).transpose(0, 2, 1, 3).reshape(-1, 256)
    bits = (cells > 65).astype("f")
    distances = bits.sum(1)[:, None] + glyphs.sum(1)[None, :] - 2 * bits @ glyphs.T
    # Never invent missing digits. Fail if a glyph isn't an exact mask match.
    if np.max(distances.min(1)):
        raise ValueError(f"{path}: non-console pixels, verify by eye")
    lines = ["".join(map(chr, row)).rstrip() for row in (32+distances.argmin(1)).reshape(45,80)]
    if "SimGT NX" not in lines[1]:
        raise ValueError("Not a SimGT NX diagnostics capture")
    print(path.name, hashlib.sha256(path.read_bytes()).hexdigest())
    for line in lines[2:]:
        if line: print(line.strip())


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit("Provide individual M0 / M1 JPG paths.")
    f = font()
    for item in sys.argv[1:]:
        decode(Path(item), f)
