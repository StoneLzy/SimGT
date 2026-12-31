"""Run the garage controls, commit one tyre bill and launch a tuned sprint."""
from pathlib import Path
import os
import subprocess
import sys
import tempfile
from PIL import Image,ImageStat

root=Path(sys.argv[1]).resolve()
with tempfile.TemporaryDirectory(dir=root) as folder:
    out=Path(folder)
    (out/"circuits.pack").symlink_to(root/"circuits.pack")
    env=dict(os.environ,NX_TUNE_TEST="1",NX_DRIVER_DIR=str(out/"records"))
    def run(**extra):
        log=subprocess.check_output(["dotnet",str(root/"SimGTNX.dll")],cwd=out,
                                    env=dict(env,**extra),text=True,timeout=45)
        return {int(parts[1]):parts[2:] for parts in map(str.split,log.splitlines()) if parts and parts[0]=="tune"}
    result=run()
    assert len(result)==150
    for n in range(1,151):
        action,slot,balance,ecu,tyre,ticks,paint,state,mode=result[n]
        # Pending changes, cancelled bill, copy/undo, and discard all stay off-profile.
        assert [slot,balance,ecu,tyre]==(["0","175000","0","1"] if n<14 else ["1","173680","1","8"]),result[n]
        assert paint==state=="0"
        assert mode==("Free" if n<24 else "Sprint")
    assert int(result[150][5])>0
    for n in (3,5,7,10,14,25):
        source=out/f"nx-{n:04}.png"
        with Image.open(source) as img:
            assert img.size==(1280,720) and min(ImageStat.Stat(img).stddev[:3])>10
        (root/f"workshop-{n}.png").write_bytes(source.read_bytes())
    saved=run(NX_TUNE_RELOAD="1")
    assert saved[1][1:5]==["1","173680","1","8"] and int(saved[5][5])>0
    assert saved[2][0]=="2" and saved[2][-1]=="Free"
    print("Workshop controls OK. Staged edits, copy, undo, discard, single charge, sprint, restart, direct free drive.")

    # Versions 1 and 2 used a fixed word array. Load a known older driver,
    # confirm the first save retains the vehicle and serial number, and
    # protect an unknown future format from any writes.
    import struct
    import zstandard as zstd
    for version in (1,2,99):
        profile=out/f"older-{version}"
        profile.mkdir()
        words=[0]*(268 if version==1 else 768)
        words[:5]=[0x584e4753,version,17,2,76500]
        if version==2:
            words[11]=1
            words[270]=4
            words[396:398]=[1,9]
        blob=zstd.ZstdCompressor(write_checksum=True).compress(struct.pack(f"<{len(words)}i",*words))
        first=profile/"driver-0.zst"
        second=profile/"driver-1.zst"
        first.write_bytes(blob)
        log=run(NX_DRIVER_DIR=str(profile))
        if version==99:
            assert log[1][-2]=="2" and first.read_bytes()==blob and not second.exists()
            continue
        assert log[1][2]=="76500" and log[1][6]==str(int(version==2))
        assert log[14][1:5]==["1","75180","1","8"]
        data=zstd.ZstdDecompressor().decompress(second.read_bytes())
        assert struct.unpack_from("<4i",data)==(0x584e4753,12,18,2)
        assert struct.unpack_from("<i",data,44)[0]==int(version==2)
        restored=run(NX_DRIVER_DIR=str(profile),NX_TUNE_RELOAD="1")
        assert restored[1][1:5]==["1","75180","1","8"]
    # Recreate the previous workshop header with its smaller records table.
    # Strip the season extension for true pre-season records.
    data=data[:data.rindex(b"D12S")]
    prior=out/"older-11";prior.mkdir();old=bytearray(data);struct.pack_into("<i",old,4,11)
    (prior/"driver-0.zst").write_bytes(zstd.ZstdCompressor(write_checksum=True).compress(old))
    restored=run(NX_DRIVER_DIR=str(prior),NX_TUNE_RELOAD="1")
    assert restored[1][1:5]==["1","75180","1","8"] and restored[1][6:8]==["1","0"]
    data=data[:data.rindex(b"D11L")]
    prior=out/"older-10";prior.mkdir();old=bytearray(data);struct.pack_into("<i",old,4,10)
    (prior/"driver-0.zst").write_bytes(zstd.ZstdCompressor(write_checksum=True).compress(old))
    restored=run(NX_DRIVER_DIR=str(prior),NX_TUNE_RELOAD="1")
    assert restored[1][1:5]==["1","75180","1","8"] and restored[1][6:8]==["1","0"]
    data=data[:data.rindex(b"D10A")]
    prior=out/"older-9";prior.mkdir();old=bytearray(data);struct.pack_into("<i",old,4,9)
    (prior/"driver-0.zst").write_bytes(zstd.ZstdCompressor(write_checksum=True).compress(old))
    restored=run(NX_DRIVER_DIR=str(prior),NX_TUNE_RELOAD="1")
    assert restored[1][1:5]==["1","75180","1","8"] and restored[1][6:8]==["1","0"]
    data=data[:data.rindex(b"GRF9")]
    prior=out/"older-8";prior.mkdir();old=bytearray(data);struct.pack_into("<i",old,4,8)
    (prior/"driver-0.zst").write_bytes(zstd.ZstdCompressor(write_checksum=True).compress(old))
    restored=run(NX_DRIVER_DIR=str(prior),NX_TUNE_RELOAD="1")
    assert restored[1][1:5]==["1","75180","1","8"] and restored[1][6:8]==["1","0"]
    data=data[:data.rindex(b"SUG8")]
    prior=out/"older-7"
    prior.mkdir()
    old=bytearray(data)
    struct.pack_into("<i",old,4,7)
    (prior/"driver-0.zst").write_bytes(zstd.ZstdCompressor(write_checksum=True).compress(old))
    restored=run(NX_DRIVER_DIR=str(prior),NX_TUNE_RELOAD="1")
    assert restored[1][1:5]==["1","75180","1","8"] and restored[1][6:8]==["1","0"]
    data=data[:data.rindex(b"SCA7")]
    prior=out/"older-6"
    prior.mkdir()
    old=bytearray(data)
    struct.pack_into("<i",old,4,6)
    (prior/"driver-0.zst").write_bytes(zstd.ZstdCompressor(write_checksum=True).compress(old))
    restored=run(NX_DRIVER_DIR=str(prior),NX_TUNE_RELOAD="1")
    assert restored[1][1:5]==["1","75180","1","8"] and restored[1][6:8]==["1","0"]
    data=data[:data.rindex(b"SGT6")]
    prior=out/"older-5"
    prior.mkdir()
    old=bytearray(data)
    struct.pack_into("<i",old,4,5)
    (prior/"driver-0.zst").write_bytes(zstd.ZstdCompressor(write_checksum=True).compress(old))
    restored=run(NX_DRIVER_DIR=str(prior),NX_TUNE_RELOAD="1")
    assert restored[1][1:5]==["1","75180","1","8"] and restored[1][6:8]==["1","0"]
    data=data[:data.rindex(b"SGC5")]
    prior=out/"older-4"
    prior.mkdir()
    old=bytearray(data)
    struct.pack_into("<i",old,4,4)
    (prior/"driver-0.zst").write_bytes(zstd.ZstdCompressor(write_checksum=True).compress(old))
    restored=run(NX_DRIVER_DIR=str(prior),NX_TUNE_RELOAD="1")
    assert restored[1][1:5]==["1","75180","1","8"] and restored[1][6:8]==["1","0"]
    old=bytearray(data[:268*4]+data[(268+3840)*4:])
    struct.pack_into("<i",old,4,3)
    prior=out/"older-3"
    prior.mkdir()
    (prior/"driver-0.zst").write_bytes(zstd.ZstdCompressor(write_checksum=True).compress(old))
    restored=run(NX_DRIVER_DIR=str(prior),NX_TUNE_RELOAD="1")
    assert restored[1][1:5]==["1","75180","1","8"] and restored[1][6:8]==["1","0"]
    print("Workshop migration OK. V1, V2 additional VINs, V3 tuned car V4 workshop, V5 cups, V6 career, V7 school, V8 guide preferences and V9 restart, V10 identity, V11 tuner rights and livery, V12 style library. Unknown versions protected.")
