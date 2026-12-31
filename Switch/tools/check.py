"""Verify the actual NROs, not only the pre-packaging DLL and icon."""
from pathlib import Path
import os
import hashlib
import mmap
import re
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
    return memoryview(data)[start:start+size] if size>=128*1024**2 else bytes(data[start:start+size])


def check_managed(romfs, mid,linked=None,linked_name="base060.ref"):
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
    expected={p.name for p in packed.iterdir()}
    if linked is not None:
        check(mid=="Drive" and files.get(linked_name)==linked and len(linked)==184,"wrong scene manifest")
        expected.remove("circuits.pack")
        del files[linked_name]
    check(set(files)==expected,"unexpected RomFS content")
    for name, body in files.items():
        with (packed/name).open("rb") as stream:
            check(body and hashlib.sha256(body).digest()==hashlib.file_digest(stream,"sha256").digest(),name)
    for item in ["TC", "TCDrain", "TCSpace"]:
        check((root / f"Assets/Resources/Courses/{item}.bytes").read_bytes() in files["SimGTNX.dll"], item)
    check(b"/SimGTNX.dll" in files["aot_config.ini"] and "icudt77l.dat" in files, "AOT config")
    symbols = (packed.parent / f"build/SimGT-NX-{mid}.lst").read_text()
    required = ["SimGT_Session_StepOnce", "SimGT_Vehicle_Tick", "mono_aot_module_SimGTNX_info"]
    if mid == "Drive":
        banks=list((root/"Assets/Resources/Courses").glob("??Night.bytes"))
        check(len(banks)==14 and all(f.read_bytes() in files["SimGTNX.dll"] for f in banks),"track floodlights")
        for item in ("Air","Front","Light"):
            check((root/f"Assets/Resources/Radiance/{item}.bytes").read_bytes() in files["SimGTNX.dll"], item)
        for item in ("Orders", "Trackside"):
            check((root / f"Assets/Resources/Audio/{item}.bytes").read_bytes() in files["SimGTNX.dll"], item)
        if tuple(map(int, VERSION.split("."))) >= (0,7,10):
            for item in ("Models/Overalls.sgmesh","Style/KoyoSC.ttf","Surface/Numbers.png"):
                check((root/"Assets/Resources"/item).read_bytes() in files["SimGTNX.dll"],item)
            required.extend(["drive_identity","drive_identity_font","drive_identity_text","drive_identity_gear","drive_identity_numbers","drive_card_text"])
        if tuple(map(int, VERSION.split("."))) >= (0,7,11):
            check((root/"Assets/Resources/FX/Letterforms.png").read_bytes() in files["SimGTNX.dll"],"original transfer glyphs")
            required.extend(["drive_shelf","drive_tuner","drive_vinyl_init","drive_vinyl","drive_player_paint"])
        if tuple(map(int,VERSION.split("."))) >= (0,7,12):
            required.extend(["drive_paint_menu","drive_paint_text","drive_finish"])
        if tuple(map(int,VERSION.split("."))) >= (0,7,13):
            check((root/"Assets/Resources/FX/Registration.bytes").read_bytes() in files["SimGTNX.dll"],"original registration glyphs")
            required.extend(["drive_visual","drive_plate_aspects","drive_plate_texture","drive_appearance_result"])
        if tuple(map(int,VERSION.split("."))) >= (0,7,14):
            for item in ("Travel/Afternoon.png","Travel/HarbourDepth.bytes","Insignia/Locations.png"):
                check((root/"Assets/Resources"/item).read_bytes() in files["SimGTNX.dll"],item)
            check((root/"Switch/drive/resources/HarbourMotion.bytes").read_bytes() in files["SimGTNX.dll"],"original motion bank")
            required.extend(["drive_harbour","drive_home_wanted","drive_archive"])
        if tuple(map(int,VERSION.split("."))) >= (0,7,15):
            for item in ("WorldRelief","CoastalRelief","EifelRelief"):
                check((root/f"Assets/Resources/Radiance/{item}.png").read_bytes() in files["SimGTNX.dll"],item)
            check((root/"Switch/drive/resources/VenueCards.png").read_bytes() in files["SimGTNX.dll"],"original venue cards")
            required.append("drive_atlas")
        required.extend(["drive_audio_open", "drive_audio_wait", "drive_audio_submit", "drive_audio_close",
                         "audoutWaitPlayFinish", "appletReportUserIsActive", "SimGT_MotorDSP_Process", "Drive_Main", "drive_load", "drive_store", "drive_venue", "drive_sheet", "drive_cups", "drive_season", "drive_round", "drive_school", "drive_school_scene", "drive_school_marks", "drive_school_free", "drive_ghost_read", "drive_ghost_save", "drive_personal_check", "drive_school_check", "drive_master_check", "drive_guide_check", "drive_test_fixture", "drive_rating", "drive_balance", "drive_offer", "drive_pick", "drive_scratch", "drive_probe_result", "drive_night", "drive_sky", "drive_forecast", "drive_compound", "drive_words", "drive_car", "drive_open", "drive_input", "drive_frame", "drive_close", "drive_ns",
                         "nxlinkConnectToHost", "appletRequestFlushGamePlayingMovieForDebug",
                         "clkrstGetClockRate", "glad_glGetQueryObjectui64v",
                         "FrameSampler_Capture", "FrameSampler_Sample", "ChaseResponse_Offset",
                         "glad_glDrawElementsBaseVertex", "ZSTD_decompressDCtx"])
        if linked is not None:
            required.append("romfsMountFromFsdev")
            with (packed/"circuits.pack").open("rb") as file:
                pack=mmap.mmap(file.fileno(),0,access=mmap.ACCESS_READ)
        else:pack=files["circuits.pack"]
        src=(root/"Assets/Scripts/Simulation/Tracks.cs").read_text()
        codes=re.findall(r'"([A-Z]{2})"',re.search(r'Code=\{(.*?)\}',src)[1])
        check(len(codes)==16 and struct.unpack_from("<4sIII",pack)==(b"NXGP",1,17,16),"unexpected circuit index")
        end=288
        for i,code in enumerate(["CARS",*codes]):
            key,offset,length,gpu=struct.unpack_from("<4sIII",pack,16+16*i)
            check(key.strip(b"\0").decode()==code and offset+length<=len(pack),code)
            if i<15:
                check(offset==end and length>20 and gpu>0,"bad archive range")
                end+=length
            else:
                check((offset,length,gpu)==struct.unpack_from("<3I",pack,16+16*14+4),"Eifel section reference")
            signature,fmt,blocks,decoded,budget=struct.unpack_from("<4s4I",pack,offset)
            check(signature==b"NXTC" and fmt==6 and 0<blocks<=32768 and budget==gpu and decoded>0,code)
            if not i and tuple(map(int,VERSION.split("."))) >= (0,7,13):
                tags={};at=offset+20
                for block in range(blocks):
                    kind,id,encoded,raw=struct.unpack_from("<4I",pack,at);at+=16
                    check(encoded>0 and raw>0 and at+encoded<=offset+length,"common block range")
                    tags.setdefault(kind,set()).add(id);at+=encoded
                check(at==offset+length and tags.get(7)=={0,1,2} and tags.get(8)=={0},"original three display scenes")
                check(tags.get(10)==set(range(30)) and len(tags.get(11,set()))==64,"complete wheel/registration inventory")
                check(all(id%2==0 for id in tags[11]) and all(id*1024+512 in tags[9] for id in tags[11]),"measured carrier geometry")
                check({k%1024 for k in tags[9] if k%1024>=256}=={257,258,259,260,261,262,512},"lower hardware sections")
            if i:
                for suffix in ("","Drain","Space"):
                    check((root/f"Assets/Resources/Courses/{code}{suffix}.bytes").read_bytes() in files["SimGTNX.dll"],code+suffix)
        check(end==len(pack),"trailing circuit data")
        check(b"force_full_application = true" in files["aot_config.ini"], "launch mode")
    else:
        required.extend(["nx_poll", "nx_ticks", "nx_frequency", "nx_result", "nx_error", "Physics_Main"])
    for name in required:
        check(name in symbols, "no symbol " + name)


def verify(mid,linked=None,linked_name="base060.ref"):
    name = "SimGT-NX-" + mid
    file_name=name+("-Dev" if linked is not None else "")+".nro"
    with (out/file_name).open("rb") as stream:
        nro=mmap.mmap(stream.fileno(),0,access=mmap.ACCESS_READ)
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
    expected = f"SimGT NX - Drive {VERSION}" if mid == "Drive" else "SimGT NX " + mid
    if linked is not None:check(title==expected+" Dev","wrong Dev title")
    version = VERSION.encode() if mid == "Drive" else b"0.1.1"
    check(title.startswith(expected) and nacp[0x3060:0x3070].split(b"\0")[0] == version, "metadata")
    if mid in ("M1","Drive"):
        check_managed(region(nro, end + ro, rl), mid,linked,linked_name)
    else:
        check(mid == "M0" and not rl, "bad M0")
    check(end + max(no + nl, ro + rl) == len(nro), "trailing data")
    print(hashlib.sha256(nro).hexdigest(), file_name, len(nro), title)


def size_aligned(offset, length):
    return offset % 4096 == length % 4096 == 0 and length > 0


if __name__=="__main__":
    for milestone in sys.argv[1:] or ("M0", "M1"):
        verify(milestone)
