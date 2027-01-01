#!/usr/bin/env python3
"""Make two standalone update ZIPs on a Mac from the two pairs of unpacked game builds."""
import argparse
import hashlib
import os
from pathlib import Path
import plistlib
import shutil
import subprocess
import tempfile
from zipfile import ZIP_DEFLATED, ZipFile

ROOT = Path(__file__).resolve().parent
DOCS = ROOT.parents[1] / "Docs"
VERSION = "3.0.2"
BASE = "3.0.1"
APP = "SimGT Update.app"
EXE = f"SimGT-Update-{VERSION}.exe"


def compression():
    """Link the same LZ4 archive into the Mac builder and updater only."""
    prefix = Path(os.environ.get("SIMGT_LZ4_PREFIX", "/opt/homebrew/opt/lz4"))
    archive = prefix / "lib/liblz4.a"
    header = prefix / "include/lz4.h"
    if not (archive.is_file() and header.is_file()):
        print("Static LZ4 not found. Using plain byte deltas for both platforms.", flush=True)
        return {}, None
    notice = header.read_text().partition("/*")[2].partition("*/")[0].strip()
    if "BSD 2-Clause" not in notice or "Copyright" not in notice:
        raise ValueError("Check the license in " + str(header))
    return {
        "CGO_ENABLED": "1", "CGO_CFLAGS": f'"-I{header.parent}"',
        "CGO_LDFLAGS": f'"{archive}"',
    }, notice + "\n"


def run(*args, cwd=ROOT, **env):
    subprocess.run(args, cwd=cwd, check=True, env={**os.environ, "CGO_ENABLED": "0", **env})


def checksum(path):
    sha = hashlib.sha256()
    with path.open("rb") as src:
        for data in iter(lambda: src.read(1 << 20), b""):
            sha.update(data)
    return sha.hexdigest()


def mac_bundle(contents, executable, game):
    icons = contents / "Resources"
    icons.mkdir()
    shutil.copyfile(game / "Contents/Resources/PlayerIcon.icns", icons / "PlayerIcon.icns")
    info = {
        "CFBundleExecutable": executable.name,
        "CFBundleIconFile": "PlayerIcon.icns",
        "CFBundleIdentifier": "com.meridianworks.simgt.update",
        "CFBundleName": "SimGT Update",
        "CFBundlePackageType": "APPL",
        "CFBundleShortVersionString": VERSION,
        "CFBundleVersion": VERSION.replace(".", ""),
        "LSMinimumSystemVersion": "13.0",
        "NSHighResolutionCapable": True,
    }
    (contents / "Info.plist").write_bytes(plistlib.dumps(info))
    run("/usr/bin/codesign", "--force", "--sign", "-", contents.parent)
    run("/usr/bin/codesign", "--verify", "--deep", "--strict", contents.parent)


def instructions(mac):
    steps = f"""1. 预留约 5 GB 空间，将补丁 ZIP 解压。
2. 打开 {APP}，选择已安装的 SimGT {BASE} 应用（内部版本 4.4.2）。
3. 等待完成提示。打开原应用旁的 SimGT {VERSION}.app。原位置只读时，请查看个人目录下的“应用程序”。
应用和更新程序均为本地签名，未经 Apple 公证。""" if mac else f"""1. 预留约 8 GB 空间，将补丁 ZIP 解压。
2. 运行 {EXE}，选择 v{BASE} 游戏文件夹（通常是 Combined-{BASE}）里的 SimGT-Combined.exe。
3. 等待完成提示。进入原文件夹旁的 Combined-{VERSION}，运行 SimGT-Combined.exe。
如果只有 v3.0.0，请先用 v{BASE} 补丁更新。更新程序未经数字签名。"""
    text = f"""SimGT  v{BASE} → v{VERSION}    增量更新

请先退出游戏。仅支持同平台的 v{BASE} 正式版。
{steps}

更新程序离线运行，逐个校验并生成新版，原版和存档保持不变。
确认新版正常后可删除旧版。请让同一房间的所有车手都使用 v{VERSION}。
补丁若报告原版文件不匹配，请使用官方原版。若目标已存在，请移走或改名后再试。

如果还没有 v{BASE}，请按顺序安装以下两个版本。
v3.0.0 原版  https://github.com/StoneLzy/SimGT/releases/tag/v3.0.0
v{BASE} 增量更新  https://github.com/StoneLzy/SimGT/releases/tag/v{BASE}
"""
    return text.replace("\n", "\r\n").encode("utf-8-sig")


def package(root, output, platform, payload, game, codec, notice):
    mac = platform == "darwin"
    label, arch = ("macOS-arm64", "arm64") if mac else ("Windows-x64", "amd64")
    stage = root / label
    stage.mkdir()
    contents = stage / APP / "Contents"
    program = contents / "MacOS/SimGTUpdate" if mac else stage / EXE
    program.parent.mkdir(parents=True, exist_ok=True)
    # Build from a temporary source tree. Shipping bytes never enter the repository.
    project = root / ("src-" + platform)
    shutil.copytree(ROOT, project, ignore=shutil.ignore_patterns("__pycache__", "payload.bin"))
    shutil.copyfile(payload, project / "cmd/update/payload.bin")
    tags = "release,unitylz4" if mac and codec else "release"
    run("go", "build", "-trimpath", "-tags", tags, "-ldflags",
        "-s -w -X main.checksum=" + checksum(payload), "-o", program, "./cmd/update",
        cwd=project, GOOS=platform, GOARCH=arch, **(codec if mac else {}))
    if mac:
        mac_bundle(contents, program, game)
        if notice:
            (stage / "LZ4-LICENSE.txt").write_text(notice, encoding="utf-8")
    (stage / "Install.txt").write_bytes(instructions(mac))
    go_root = Path(subprocess.check_output(["go", "env", "GOROOT"], text=True).strip())
    shutil.copyfile(go_root / "LICENSE", stage / "Go-LICENSE.txt")
    shutil.copyfile(DOCS / "Combined.md", stage / "Combined.md")
    shutil.copyfile(DOCS / "Legal/GRSupra-Credits.txt", stage / "GRSupra-Credits.txt")
    path = output / f"SimGT-v{VERSION}-{label}-Patch.zip"
    with ZipFile(path, "x", compression=ZIP_DEFLATED, compresslevel=9) as z:
        for p in sorted(stage.rglob("*")):
            if p.is_file():
                z.write(p, p.relative_to(stage).as_posix())
    print(f"{path.name}   {path.stat().st_size:,} bytes", flush=True)
    return path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("win_base", "win_updated", "mac_base", "mac_updated", "output"):
        parser.add_argument(name, type=lambda x: Path(x).resolve())
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=False)
    base = [(args.win_base, args.win_updated, "windows"), (args.mac_base, args.mac_updated, "darwin")]
    sums = []
    with tempfile.TemporaryDirectory(prefix="simgt-release-", dir=args.output.parent) as temp:
        work = Path(temp)
        packer = work / "pack"
        codec, notice = compression()
        tags = ["-tags", "unitylz4"] if codec else []
        run("go", "build", "-trimpath", *tags, "-o", packer, "./cmd/pack", **codec)
        for original, updated, platform in base:
            if platform == "darwin":
                run("/usr/bin/codesign", "--verify", "--deep", "--strict", updated)
            delta = work / (platform + ".sgp")
            run(packer, original, updated, delta, platform)
            path = package(work, args.output, platform, delta, updated, codec, notice)
            sums.append(f"{checksum(path)}  {path.name}\n")
    (args.output / "SHA256SUMS.txt").write_text("".join(sums), encoding="utf-8")


if __name__ == "__main__":
    main()
