"""Read SGM3 / SGD1 using the same ordering as MeridianImporter and RoadCar."""
from pathlib import Path
from typing import NamedTuple
import struct
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Assets/Resources"


class Part(NamedTuple):
    name: str
    material: str
    pivot: tuple
    xyz: np.ndarray
    normals: np.ndarray
    color: np.ndarray
    uv: np.ndarray
    faces: np.ndarray


def mesh(name, previous=None):
    path = ASSETS / "Models" / (name + ".sgmesh")
    with path.open("rb") as f:
        def read(fmt):
            s = struct.Struct("<" + fmt)
            return s.unpack(f.read(s.size))

        def label():
            return f.read(read("H")[0]).decode("utf8")

        magic, count = read("4sI")
        reduced = magic == b"SGD1"
        if not (magic == b"SGM3" or reduced) or (previous and len(previous) != count):
            raise ValueError(path)
        parts = []
        for i in range(count):
            title, mat = label(), label()
            pivot = read("3f")
            n, t = read("II")
            if reduced and previous[i][:3] != (title, mat, pivot):
                raise ValueError(f"mismatched part {i} in {name}")
            if reduced and not (n or t):
                parts.append(previous[i])
                continue
            packed = read("I")[0] if reduced else 0
            if packed > 1 or not n or not t:
                raise ValueError(title)
            dtype = np.dtype([("p","<3f"), ("n","<4i2" if reduced else "<3f"),
                              ("c","4u1"), ("uv","<2u2" if packed else "<2f")])
            v = np.frombuffer(f.read(n*dtype.itemsize), dtype, n)
            normals = v["n"][:,:3].astype("f") / 32767 if reduced else v["n"]
            uv = v["uv"].astype("f") / 65535 if packed else v["uv"]
            idx = np.dtype("<u2" if reduced and n <= 65535 else "<u4")
            faces = np.frombuffer(f.read(3*t*idx.itemsize), idx, t*3).reshape(-1,3)
            if faces.max() >= n:
                raise ValueError(title)
            parts.append(Part(title, mat, pivot, v["p"], normals, v["c"], uv, faces))
        if f.read(1):
            raise ValueError(f"unexpected trailing data in {path}")
    return parts


def vehicle(name, lod="Tour"):
    parts = mesh(name)
    if not lod:
        return parts
    for level in ("Close","Tour","Field"):
        parts = mesh(name+level, parts)
        if level == lod:
            return parts
    raise ValueError(lod)
