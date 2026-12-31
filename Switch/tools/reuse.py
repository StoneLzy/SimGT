"""Fingerprint inputs to the Drive data pack and static managed runtime."""
import hashlib
import importlib.metadata
from pathlib import Path
import platform
import sys

from pack import ASSETS, inputs_for, layouts

ROOT = Path(__file__).resolve().parents[2]
TOOLS = ROOT/"Switch/tools"


def inputs():
    yield from (TOOLS/name for name in ("pack.py", "mesh.py", "trim.sh", "aot.sh", "reuse.py"))
    yield from dict.fromkeys(p for layout in [None,*layouts()] for p in inputs_for(layout))
    yield ASSETS/"Audio/Trackside.bytes"
    yield ASSETS/"Audio/Orders.bytes"
    for directory in ("sdk", "runtime"):
        yield from sorted(p for p in (ROOT/".work/nx"/directory).rglob("*") if p.is_file())


def fingerprint(assembly, image):
    digest = hashlib.sha256()
    for value in (image, platform.python_version(),
                  *(importlib.metadata.version(m) for m in ("numpy", "Pillow", "zstandard", "meshoptimizer"))):
        digest.update(value.encode()+b"\0")
    for path in [assembly, *inputs()]:
        digest.update(str(path.relative_to(ROOT) if path != assembly else path.name).encode()+b"\0")
        with path.open("rb") as file:
            digest.update(hashlib.file_digest(file, "sha256").digest())
    return digest.hexdigest()


if __name__ == "__main__":
    print(fingerprint(Path(sys.argv[1]), sys.argv[2]))
