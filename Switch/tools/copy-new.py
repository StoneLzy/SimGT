"""Copy one checked NRO into a new directory on an explicitly named Hekate SD volume."""
import argparse
import fcntl
import hashlib
import os
from pathlib import Path
import plistlib
import subprocess
import sys
from nxversion import SLOT

parser = argparse.ArgumentParser()
parser.add_argument("volume", type=Path)
parser.add_argument("target", choices=("M0", "M1", "Drive"))
args = parser.parse_args()
sd = args.volume.resolve()
root = Path(__file__).resolve().parents[2]
info = plistlib.loads(subprocess.check_output(["diskutil", "info", "-plist", str(sd)]))
if not (info.get("MountPoint") == str(sd) and info.get("FilesystemType") == "msdos"
        and info.get("BusProtocol") == "USB" and sd.parent == Path("/Volumes")
        and all((sd / x).is_dir() for x in ["switch", "atmosphere", "bootloader", "config/sphaira"])
        and (sd / "hbmenu.nro").is_file()):
    sys.exit("Expected the mounted USB FAT32 SD volume with Sphaira.")
subprocess.run([sys.executable, str(root/"Switch/tools/check.py"), args.target], check=True)
name = "SimGT-NX-" + args.target
src = root / "Builds/NX" / (name + ".nro")
if args.target == "Drive":
    name = SLOT
folder = sd / "switch" / name
temp = folder / (name + ".partial")
final = folder / (name + ".nro")
expected = hashlib.sha256(src.read_bytes()).digest()
folder.mkdir(exist_ok=False)
with src.open("rb") as source, temp.open("xb") as dest:
    while chunk := source.read(1024*1024):
        dest.write(chunk)
    dest.flush()
    os.fsync(dest.fileno())
digest = hashlib.sha256()
with temp.open("rb",buffering=0) as check:
    if hasattr(fcntl, "F_NOCACHE"):
        fcntl.fcntl(check, fcntl.F_NOCACHE, 1)
    while chunk := check.read(1024*1024):
        digest.update(chunk)
if digest.digest() != expected or final.exists():
    sys.exit("Readback mismatch or unexpected destination. File left as .partial.")
temp.rename(final)
print("Verified", final, final.stat().st_size, digest.hexdigest())
