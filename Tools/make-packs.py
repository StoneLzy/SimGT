#!/usr/bin/env python3
"""Package the runtime assets kept out of Git. Run from a complete, exported project."""
import argparse
import gzip
import hashlib
import os
import tarfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RELEASE = "v2.1.0"
GROUPS = {
    "Environment": ("CarMaps", "Insignia", "Radiance", "Style", "Surface", "Travel"),
    "Models": ("Models",),
}
ALLOWED = {".bytes", ".hdr", ".jpg", ".json", ".meta", ".png", ".sgmesh", ".ttf"}


def file_hash(path):
    sha = hashlib.sha256()
    with path.open("rb") as source:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            sha.update(block)
    return sha.hexdigest()


def files(directory):
    base = ROOT / "Assets" / "Resources" / directory
    if base.resolve() != base or not base.is_dir():
        raise ValueError(f"Missing resource folder or symlink: {base}")
    for path in sorted(base.rglob("*")):
        if path.is_symlink():
            raise ValueError(f"Unexpected symlink: {path}")
        if path.name == ".DS_Store" or path.is_dir():
            continue
        if path.suffix not in ALLOWED or not path.is_file():
            raise ValueError(f"Unexpected runtime file: {path}")
        other = path.with_suffix("") if path.suffix == ".meta" else path.with_name(path.name + ".meta")
        if not other.exists():
            raise ValueError(f"Missing Unity asset or metadata: {other}")
        yield path


def archive(output, name, folders):
    dest = output / f"SimGT-{RELEASE}-Unity-{name}.tar.gz"
    tmp = dest.with_suffix(".part")
    hashes = {}
    try:
        with tmp.open("xb") as raw, gzip.GzipFile(filename="", fileobj=raw, mode="wb",
                                                  mtime=0, compresslevel=6) as zipped:
            with tarfile.open(mode="w|", fileobj=zipped) as tar:
                for directory in folders:
                    for path in files(directory):
                        key = path.relative_to(ROOT).as_posix()
                        info = tarfile.TarInfo(key)
                        info.size = path.stat().st_size
                        info.mode = 0o644
                        with path.open("rb") as stream:
                            tar.addfile(info, stream)
                        hashes[key] = file_hash(path)
        if not hashes or tmp.stat().st_size >= 2**31:
            raise ValueError(f"Invalid GitHub release asset size: {tmp}")
        os.replace(tmp, dest)
    except BaseException:
        tmp.unlink(missing_ok=True)
        raise
    print(f"{dest.name}  {dest.stat().st_size:,} bytes  {len(hashes)} files", flush=True)
    return dest.name, file_hash(dest), hashes


def manifest(name, entries):
    path = ROOT / "Tools" / name
    path.write_text("".join(f"{entries[key]}  {key}\n" for key in sorted(entries)), encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="Output directory for the two release packs")
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    packages, resources = {}, {}
    with ThreadPoolExecutor(max_workers=2) as pool:
        jobs = [pool.submit(archive, args.output, name, folders) for name, folders in GROUPS.items()]
        for job in jobs:
            filename, checksum, entries = job.result()
            packages[filename] = checksum
            resources.update(entries)
    manifest("UnityPacks.sha256", packages)
    manifest("UnityResources.sha256", resources)
