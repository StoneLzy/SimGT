"""Verify the actual NROs, not only the pre-packaging DLL and icon."""
from pathlib import Path
import os
import hashlib
import struct
import sys
from nxversion import VERSION

root = Path(__file__).resolve().parents[2]
out = Path(os.environ.get("NX_OUT", root / "Builds/NX"))


def check(ok, message):
    if not ok:
        raise ValueError(message)


def region(data, start, size):
    check(0 <= start <= start + size <= len(data), "section outside file")
    return data[start:start + size]


def check_managed(romfs, mid):
    size, _, _, _, _, _, _, table, length, base = struct.unpack_from("<10Q", romfs)
    check(size == 80, "unexpected RomFS header")
    files = {}
    data = region(romfs, table, length)
    at = 0
    while at < length:
        parent, _, offset, size, _, count = struct.unpack_from("<IIQQII", data, at)
        name = region(data, at + 32, count).decode("utf-8")
        check(parent == 0 and name and name not in files, "bad RomFS entry")
        files[name] = region(romfs, base + offset, size)
        at += 32 + ((count + 3) & ~3)
    pointer = out / (mid.lower()+"-work.txt")
    fallback = pointer.read_text().strip() if pointer.exists() else root / ".work/nx/build"
    packed = Path(os.environ.get("NX_WORK", fallback)) / "native/aot/romfs"
    check(set(files) == {p.name for p in packed.iterdir()}, "unexpected RomFS content")
    for name, body in files.items():
        check(body and body == (packed / name).read_bytes(), name)
    for item in ["TC", "TCDrain", "TCSpace"]:
        check((root / f"Assets/Resources/Courses/{item}.bytes").read_bytes() in files["SimGTNX.dll"], item)
    check(b"/SimGTNX.dll" in files["aot_config.ini"] and "icudt77l.dat" in files, "AOT config")
    symbols = (packed.parent / f"build/SimGT-NX-{mid}.lst").read_text()
    required = ["SimGT_Session_StepOnce", "SimGT_Vehicle_Tick", "mono_aot_module_SimGTNX_info"]
    if mid == "Drive":
        for item in ("Orders", "Trackside"):
            check((root / f"Assets/Resources/Audio/{item}.bytes").read_bytes() in files["SimGTNX.dll"], item)
        required.extend(["drive_audio_open", "drive_audio_wait", "drive_audio_submit", "drive_audio_close",
                         "audoutWaitPlayFinish", "appletReportUserIsActive", "SimGT_MotorDSP_Process", "Drive_Main", "drive_load", "drive_store", "drive_balance", "drive_offer", "drive_pick", "drive_scratch", "drive_probe_result", "drive_car", "drive_open", "drive_input", "drive_frame", "drive_close", "drive_ns",
                         "nxlinkConnectToHost", "appletRequestFlushGamePlayingMovieForDebug",
                         "clkrstGetClockRate", "glad_glGetQueryObjectui64v",
                         "FrameSampler_Capture", "FrameSampler_Sample", "ChaseResponse_Offset",
                         "glad_glDrawElementsBaseVertex", "ZSTD_decompressDCtx"])
        check(files["tsukuba.pack"].startswith(b"NXTC"+struct.pack("<I",6)), "unexpected circuit version")
        check(b"force_full_application = true" in files["aot_config.ini"], "launch mode")
    else:
        required.extend(["nx_poll", "nx_ticks", "nx_frequency", "nx_result", "nx_error", "Physics_Main"])
    for name in required:
        check(name in symbols, "no symbol " + name)


def verify(mid):
    name = "SimGT-NX-" + mid
    nro = (out / (name + ".nro")).read_bytes()
    elf = (out / (name + ".elf")).read_bytes()
    check(elf[:6] == b"\x7fELF\x02\x01" and struct.unpack_from("<H", elf, 18)[0] == 183, "not AArch64 ELF")
    magic, _, end = struct.unpack_from("<4sII", nro, 16)
    # elf2nro records the ELF build id at 0x40, zero-padded to 32 bytes.
    build_id = nro[64:84]
    check(any(build_id) and build_id in elf, "NRO/ELF build IDs do not match")
    check(magic == b"NRO0" and end % 4096 == 0 and end > 0, "bad NRO header")
    for pos in (32, 40, 48):
        offset, length = struct.unpack_from("<II", nro, pos)
        check(0 < offset + length <= end and size_aligned(offset, length), "bad NRO segment")
    tag, version, io, il, no, nl, ro, rl = struct.unpack_from("<4sI6Q", nro, end)
    check((tag, version, nl) == (b"ASET", 0, 16384), "bad assets")
    icon = region(nro, end + io, il)
    check(icon.startswith(b"\xff\xd8") and icon == (out / "icon.jpg").read_bytes(), "icon")
    nacp = region(nro, end + no, nl)
    title = nacp[:512].split(b"\0")[0].decode()
    expected = f"SimGT NX - Tsukuba {VERSION}" if mid == "Drive" else "SimGT NX " + mid
    version = VERSION.encode() if mid == "Drive" else b"0.1.1"
    check(title.startswith(expected) and nacp[0x3060:0x3070].split(b"\0")[0] == version, "metadata")
    if mid in ("M1","Drive"):
        check_managed(region(nro, end + ro, rl), mid)
    else:
        check(mid == "M0" and not rl, "bad M0")
    check(end + max(no + nl, ro + rl) == len(nro), "trailing data")
    print(hashlib.sha256(nro).hexdigest(), name + ".nro", len(nro), title)


def size_aligned(offset, length):
    return offset % 4096 == length % 4096 == 0 and length > 0


for milestone in sys.argv[1:] or ("M0", "M1"):
    verify(milestone)
