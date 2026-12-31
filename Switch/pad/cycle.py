"""One supervised deployment. Check two real images before each menu input."""
import argparse
from io import BytesIO
import os
from pathlib import Path
import subprocess
import sys
import time

import numpy as np
from PIL import Image
from nacl.exceptions import CryptoError

from client import LOCAL, ROOT, request
sys.path.insert(0,str(ROOT/"Switch/tools"))
import live

# Regions contain only SimGT labels, the Sphaira title and the selected icon.
# User/clock, other tiles and the homebrew list never become reference data.
PARTS = {
    "standby": [(53,24,560,55),(60,76,313,100),(60,264,775,296),(60,332,884,358)],
    "result": [(320,122,632,170),(319,480,497,516),(867,552,964,591)],
    "home": [(165,142,305,181),(96,182,374,463)],
    "sphaira": [(75,35,198,78),(525,655,1230,711)]
}


def picture(raw):
    with Image.open(BytesIO(raw)) as im:
        if im.size!=(1280,720) or im.format!="JPEG":
            raise ValueError("Expected a 1280 x 720 console image")
        return np.asarray(im.convert("RGB"))


def regions(image, kind):
    return [image[y:b,x:r] for x,y,r,b in PARTS[kind]]


def enroll(folder,kind,image):
    # Explicit local enrollment from a verified screen only.
    target=folder/(kind+".npz")
    with target.open("xb") as refs:
        np.savez_compressed(refs, *regions(image,kind))


def matches(folder, kind, image):
    with np.load(folder/(kind+".npz"),allow_pickle=False) as pattern:
        for i,area in enumerate(regions(image,kind)):
            reference=pattern[f"arr_{i}"]
            if reference.shape!=area.shape:
                return False
            diff=np.abs(area.astype(np.int16)-reference)
            if diff.mean()>8 or (diff>60).mean()>.035:
                return False
    return True


def expect(ip,kind,seconds=6):
    end=time.monotonic()+seconds
    streak=0
    while True:
        raw=request(ip,"shot")
        if matches(LOCAL,kind,picture(raw)):
            streak+=1
            if streak==2:
                print("Confirmed",kind,flush=True)
                return raw
        else:
            streak=0
        if time.monotonic()>=end:
            raise RuntimeError(f"Expected {kind}. Stopped without sending more keys.")
        time.sleep(.32)


def leave(ip,kind,folder=None):
    request(ip,"connect")
    try:
        raw=expect(ip,kind)
        if kind=="result" and folder:
            (folder/"result.jpg").write_bytes(raw)
        request(ip,"plus")
        if kind=="result":
            # The Mono runtime exits the host title. Only launch the user's
            # already selected Sphaira icon. Never navigate HOME or a dialog.
            expect(ip,"home",9)
            request(ip,"r-a")
        expect(ip,"sphaira",10)
    finally:
        request(ip,"disconnect")


def park(ip):
    expect(ip,"sphaira")
    name="SimGT-NX-Pad"
    subprocess.run([str(live.NX),"-a",ip,"-p",f"{name}/{name}.nro",
                    str(LOCAL/(name+".nro"))],check=True,timeout=20)
    expect(ip,"standby",8)


def main():
    os.umask(0o077)
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument("ip",type=live.private)
    group=cli.add_mutually_exclusive_group(required=True)
    group.add_argument("--test",choices=live.TESTS,nargs="+",help="Run these cases in order, then park once if selected.")
    group.add_argument("--return-from",dest="resume",choices=["standby","result"])
    group.add_argument("--verify",choices=PARTS)
    group.add_argument("--enroll",choices=PARTS)
    cli.add_argument("--source",type=Path,help="Verified screenshot for enrollment only")
    cli.add_argument("--from-standby",action="store_true")
    cli.add_argument("--park",action="store_true")
    args=cli.parse_args()
    if args.enroll:
        if not args.source: cli.error("Enrollment requires a manually verified JPEG")
        enroll(LOCAL,args.enroll,picture(args.source.read_bytes()))
        return
    if args.verify:
        expect(args.ip,args.verify)
        return
    if args.resume:
        leave(args.ip,args.resume)
    elif args.test:
        if args.from_standby:
            leave(args.ip,"standby")
        else:
            expect(args.ip,"sphaira")
        # Each leave confirms Sphaira twice before giving control back.
        # Abort on the first failed measurement or unexpected screen.
        for test in args.test:
            folder=live.run(args.ip,test)
            leave(args.ip,"result",folder)
    if args.park:
        park(args.ip)


if __name__=="__main__":
    try:
        main()
    except (OSError,ValueError,RuntimeError,subprocess.SubprocessError,CryptoError) as error:
        sys.exit(str(error))
