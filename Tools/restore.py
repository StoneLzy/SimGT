#!/usr/bin/env python3
"""Restore the matching v3.0.1 Unity resources before opening the project."""
import argparse
import hashlib
import os
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import sys
import tarfile
import tempfile

ROOT = Path(__file__).resolve().parent.parent
URL = "https://github.com/StoneLzy/SimGT/releases/download/"
RESOURCES = PurePosixPath("Assets/Resources")


def manifest(name):
    lines = (ROOT / "Tools" / name).read_text(encoding="utf-8").splitlines()
    return {path: sha for sha, path in (line.split("  ", 1) for line in lines)}


def digest(path):
    h = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def missing(files, base):
    pending = set()
    for name, sha in files.items():
        rel = PurePosixPath(name)
        if RESOURCES not in rel.parents or ".." in rel.parts:
            raise ValueError(f"Invalid manifest path: {name}")
        dest = ROOT / rel
        if dest.resolve() != dest:
            raise ValueError(f"Refusing to follow a symlink: {dest}")
        if not dest.exists():
            pending.add(name)
        else:
            actual = digest(dest) if dest.is_file() else None
            if actual == sha:
                continue
            if actual is not None and actual == base[name]:
                pending.add(name)
            else:
                raise ValueError(f"Local changes in {name}. Back up or move it before restoring v3.0.1.")
    return pending


def unpack(archive, staging, files, pending):
    # Only copy regular files listed in the per-file manifest. Ignore tar metadata.
    with tarfile.open(archive, "r|gz") as pack:
        for item in pack:
            if item.isdir():
                continue
            if not item.isfile() or item.name not in files:
                raise ValueError(f"Unexpected archive entry: {item.name}")
            if item.name not in pending:
                continue
            path = staging / item.name
            path.parent.mkdir(parents=True, exist_ok=True)
            with pack.extractfile(item) as src, path.open("xb") as dst:
                shutil.copyfileobj(src, dst, 1024 * 1024)
            if digest(path) != files[item.name]:
                raise ValueError(f"Bad resource checksum: {item.name}")
            pending.remove(item.name)


def restore(args):
    base = manifest("UnityResources.sha256")
    overrides = manifest("UnityOverrides.sha256")
    if not overrides.keys() <= base.keys():
        raise ValueError("Unknown base resource in override manifest")
    files = {**base, **overrides}
    todo = missing(files, base)
    if not todo:
        print(f"Verified all {len(files)} Unity resource files.")
        return
    if args.check:
        raise ValueError(f"{len(todo)} missing or outdated files. Run python3 Tools/restore.py before opening Unity.")
    work = ROOT / ".work"
    work.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="restore-", dir=work) as temp:
        stage = Path(temp)
        pending = todo.copy()
        # The four new garage portraits ship with the source. A checkout
        # already using the base packs can thus be upgraded fully offline.
        for name in sorted(todo.intersection(overrides)):
            src = ROOT / "Tools" / "Overrides" / PurePosixPath(name).name
            path = stage / name
            path.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(src, path)
            if digest(path) != overrides[name]:
                raise ValueError(f"Bad override checksum: {name}")
            pending.remove(name)
        for filename, sha in manifest("UnityPacks.sha256").items():
            models = filename.endswith("-Models.tar.gz")
            if not any(name.startswith("Assets/Resources/Models/") == models for name in pending):
                continue
            print(f"Restoring {filename}", flush=True)
            package = (args.from_dir or stage) / filename
            if not args.from_dir:
                version = filename.split("-")[1]
                subprocess.run(["curl", "--proto", "=https", "-fL", "--retry", "3",
                                "--output", str(package), URL + version + "/" + filename], check=True)
            if digest(package) != sha:
                raise ValueError(f"Bad archive checksum: {filename}")
            unpack(package, stage, files, pending)
            if not args.from_dir:
                package.unlink()
        if pending:
            raise ValueError(f"Missing from release packs: {min(pending)}")
        # Only replace a known, unchanged release portrait. All other
        # resources must be absent, even if created during the download.
        for name in sorted(todo):
            target = ROOT / name
            target.parent.mkdir(parents=True, exist_ok=True)
            if target.resolve() != target:
                raise ValueError(f"Refusing to follow a symlink: {target}")
            if name in overrides and target.is_file() and digest(target) == base[name]:
                os.replace(stage / name, target)
            else:
                os.link(stage / name, target)
    print(f"Restored {len(todo)} files. All {len(files)} resource hashes match v3.0.1.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Only verify. Never download or write.")
    parser.add_argument("--from-dir", type=Path, help="Use both release packs from an offline folder.")
    try:
        restore(parser.parse_args())
    except (OSError, ValueError, tarfile.TarError, subprocess.CalledProcessError) as exc:
        sys.exit(f"Restore failed: {exc}")
