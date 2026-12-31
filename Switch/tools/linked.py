"""Assemble an optional development NRO against our read-only 0.6.0 scene archive."""
import hashlib
import os
from pathlib import Path
import shutil
import struct
import subprocess
import tempfile

from nxversion import VERSION

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/"Builds/NX"
BASE=OUT/"0.6.0/SimGT-NX-Drive.nro"
BASE_SHA="10242368d21e1ea1c18922651dfc27efbf10074560d8896da420507ef4e88aa1"
PACK_SHA="e00cd9af90d46ebc37e1f72e22ed514878accc658e05aa3fab593ed2684e8fb6"
NAME="SimGT-NX-Drive-Dev.nro"
BASE0711=OUT/"0.7.11-lab-base/SimGT-NX-Drive.nro"
BASE0711_SHA="cd66a65aa985ffffe1c73c012eaf571ac818d588da3087702a33f12b7aa2d20f"
PACK0711_SHA="728466adaedce4e960db5a6c8973591187359c930ff6cc2a4da95b3edcf4c192"
BASE0713=OUT/"0.7.13-lab-base/SimGT-NX-Drive.nro"
BASE0713_SHA="c8aee6142f946cf73334415d06d7cc01d616162e8e37edbce70ae8bb924f540e"
PACK0713_SHA="1291f7c8d39a50bfcca7cc4a2d687a0721740a7f364e7be924bc119312d1476e"


def reference(pack,base=BASE,pack_sha=PACK_SHA,base_sha=BASE_SHA):
    # Pin the exact local build and scene data verified on hardware. If a car
    # or course has been edited, keep the normal standalone deployment path.
    with pack.open("rb") as f:
        if hashlib.file_digest(f,"sha256").hexdigest()!=pack_sha:
            raise ValueError("Scene data changed. Send the normal standalone NRO.")
    with base.open("rb") as f:
        if hashlib.file_digest(f,"sha256").hexdigest()!=base_sha:
            raise ValueError("Missing the pinned verified complete NRO. Send a standalone build.")
        f.seek(0)
        header=f.read(128)
        f.seek(struct.unpack_from("<I",header,24)[0])
        return header+f.read(56)


def make(use0711=False,use0713=False):
    if VERSION=="0.6.0":raise ValueError("The scene base must remain a standalone NRO")
    work=Path((OUT/"drive-work.txt").read_text().strip())
    romfs=work/"native/aot/romfs"
    manifest=(reference(romfs/"circuits.pack",BASE0713,PACK0713_SHA,BASE0713_SHA) if use0713 else reference(romfs/"circuits.pack",BASE0711,PACK0711_SHA,BASE0711_SHA) if use0711 else reference(romfs/"circuits.pack"))
    manifest_name="base0713.ref" if use0713 else "base0711.ref" if use0711 else "base060.ref"
    sdk=Path(os.environ.get("NX_DEV_ROOT",ROOT.parent/"Switch_Games_Devs"))
    image=(sdk/"scripts/image").read_text().strip()
    with tempfile.TemporaryDirectory(dir=work) as stage:
        folder=Path(stage)
        small=folder/"romfs"
        small.mkdir()
        for file in romfs.iterdir():
            if file.name!="circuits.pack":shutil.copyfile(file,small/file.name)
        (small/manifest_name).write_bytes(manifest)
        args=["docker","run","--rm","--pull","never","--network","none","--platform","linux/arm64",
              "-v",str(OUT)+":/out:ro","-v",str(folder)+":/build","-w","/build",image]
        command=('nacptool --create "SimGT NX - Drive $1 Dev" SimGT "$1" game.nacp && '
                 'elf2nro /out/SimGT-NX-Drive.elf game.nro --icon=/out/icon.jpg --nacp=game.nacp --romfsdir=romfs')
        subprocess.run([*args,"bash","-ec",command,"linked",VERSION],check=True,stdout=subprocess.DEVNULL)
        target=OUT/NAME
        (folder/"game.nro").replace(target)
    from check import verify
    verify("Drive",linked=manifest,linked_name=manifest_name)
    return target


if __name__=="__main__":
    make()
