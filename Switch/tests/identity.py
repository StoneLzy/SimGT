"""Driver card through the normal garage UI: cancellation, acceptance, storage and recovery."""
from pathlib import Path
import os,struct,sys,subprocess,tempfile
from PIL import Image, ImageStat
import zstandard as zstd
root=Path(sys.argv[1]).resolve()
with tempfile.TemporaryDirectory(dir=root) as folder:
    out=Path(folder)
    (out/"circuits.pack").symlink_to(root/"circuits.pack")
    records=out/"records"
    env=dict(os.environ,NX_IDENTITY_TEST="1",NX_DRIVER_DIR=str(records),NX_NAME_INPUT="蘇蘭测试",NX_PLATE_INPUT="B123GT",NX_CHECK_TYPE="1")
    def run(**extra):
        log=subprocess.check_output(["dotnet",str(root/"SimGTNX.dll")],cwd=out,env=dict(env,**extra),text=True,timeout=45)
        return {int(p[1]):p[2:] for p in map(str.split,log.splitlines()) if p and p[0]=="identity"}
    data=run()
    assert len(data)==33
    fresh=["DRIVER","7","0","0","SIM-GT","0","1","5","0","3","0","2"]
    final=["蘇蘭测试","8","2","1","B123GT","1","2","6","0","3","0","2"]
    for f,row in data.items():
        assert row[1:5]==["0","175000","0","0"],(f,row)
        assert row[5:]==(fresh if f<26 else final),(f,row)
    print("Profile edit/cancel/commit, 33 UI frames; no garage or credit changes.")
    checkframes=(4,7,9,19,23,26,27,31)
    for f in checkframes:
        source=out/f"nx-{f:04}.png"
        with Image.open(source) as img:
            assert img.size==((1920,1080) if os.environ.get("NX_TEST_TV") else (1280,720)) and min(ImageStat.Stat(img).stddev[:3])>8
            if f==23:
                scale=img.height/720
                # Detailed original 3D portrait must render (flat schematic
                # fallback has far fewer distinct colors in the empty region).
                crop=img.convert("RGB").crop(tuple(round(v*scale) for v in (130,200,514,494)))
                assert len(crop.getcolors(1_000_000))>1000,"3D portrait fallback"
        (root/f"identity-{1080 if os.environ.get('NX_TEST_TV') else 720}-{f}.png").write_bytes(source.read_bytes())
    slots=list(records.glob("driver-*.zst"));assert len(slots)==1
    saved=slots[0].read_bytes(); raw=zstd.ZstdDecompressor().decompress(saved)
    at=raw.rindex(b"D10A");assert struct.unpack_from("<i",raw,4)[0]==12
    # Restart, inspect and leave without new write.
    recovered=run(NX_IDENTITY_RELOAD="1")
    assert all(row[1:5]==["0","175000","0","0"] and row[5:]==final for row in recovered.values())
    assert slots[0].read_bytes()==saved and len(list(records.glob("driver-*.zst")))==1
    # Unknown/corrupt identity payload must not silently substitute a profile.
    # The actual v9 prefix is separately exercised by workshop.py.
    good=slots[0]
    design=raw.rindex(b"D11L");style=raw.rindex(b"D12S")
    for bad in [raw[:at+5], raw[:at+4]+bytes([255])+raw[at+5:],raw[:at+5]+bytes([255])+raw[at+6:],
                raw[:design+6],raw[:design+6]+bytes([255])+raw[design+7:],
                raw[:style+5],raw[:style+4]+struct.pack("<i",0x1000001)+raw[style+8:]]:
        invalid=zstd.ZstdCompressor(write_checksum=True).compress(bad)
        good.write_bytes(invalid)
        broken=run(NX_IDENTITY_RELOAD="1")
        assert all(row[1]=="2" for row in broken.values()) and good.read_bytes()==invalid
    good.write_bytes(saved)
    print("V12 profile/library reload and corrupt extension read-only protection passed.")
