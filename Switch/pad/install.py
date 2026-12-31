"""Stage only new module and launcher folders. Never install a boot flag."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import struct


def install(card, local):
    card=card.resolve()
    for folder in ("atmosphere/contents","switch"):
        if not (card/folder).is_dir() or (card/folder).resolve()!=card/folder:
            raise ValueError("Select the root of the Atmosphere SD card")
    if not (card/"atmosphere/package3").is_file():
        raise ValueError("Missing Atmosphere")
    title=json.loads((local/"toolbox.json").read_text())["tid"]
    if title!="4200000053475450":
        raise ValueError("Unexpected module ID")
    root=card/"atmosphere/contents"/title
    app=card/"switch/SimGT-NX-Pad"
    if any(os.path.lexists(p) for p in (app,root)):
        raise FileExistsError("SimGT NX Pad folder exists. Nothing changed.")
    package=(local/"exefs.nsp").read_bytes()
    nro=(local/"SimGT-NX-Pad.nro").read_bytes()
    if package[:4]!=b"PFS0" or nro[16:20]!=b"NRO0":
        raise ValueError("Invalid Switch binary")
    count, names=struct.unpack_from("<II",package,4)
    if count!=2: raise ValueError("Unexpected ExeFS contents")
    files={}
    for i in range(count):
        offset,length,start=struct.unpack_from("<QQI",package,16+i*24)
        base=16+count*24
        name=package[base+start:base+names].split(b"\0")[0].decode()
        files[name]=package[base+names+offset:base+names+offset+length]
    meta=files["main.npdm"]
    aci=struct.unpack_from("<I",meta,0x70)[0]
    if (files["main"][:4]!=b"NSO0" or meta[:4]!=b"META" or meta[aci:aci+4]!=b"ACI0"
            or struct.unpack_from("<Q",meta,aci+16)[0]!=int(title,16)):
        raise ValueError("Module metadata mismatch")
    sc, size=struct.unpack_from("<II",meta,aci+0x28)
    svc=meta[aci+sc:aci+sc+size]
    allowed=[b"set:sys",b"hid:dbg",b"csrng",b"bsd:u",b"caps:sc"]
    if svc != b"".join(bytes([len(x)-1])+x for x in allowed):
        raise ValueError("Unexpected service access")
    # Do not add a toolbox toggle: some versions create a boot flag when enabled.
    root.mkdir()
    app.mkdir()
    for path, data in [(root/"exefs.nsp",package),(app/"SimGT-NX-Pad.nro",nro)]:
        with path.open("xb") as f:
            f.write(data)
            f.flush()
            os.fsync(f.fileno())
        if path.read_bytes()!=data:
            raise IOError(f"Readback failed for {path}")
        print(hashlib.sha256(data).hexdigest(),path.relative_to(card),sep="  ")


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("card",type=Path)
    args=parser.parse_args()
    if not args.card.is_mount():
        parser.error("Select the mounted Switch SD volume")
    install(args.card,Path(__file__).resolve().parents[2]/".work/nx/pad")
