"""Original edition transactions, stock/kit confirmation and rendered transfers A/B."""
from pathlib import Path
import subprocess, tempfile, os, sys
from PIL import Image,ImageStat
import numpy as np
root=Path(sys.argv[1]).resolve()
with tempfile.TemporaryDirectory(dir=root) as folder:
    out=Path(folder);(out/"circuits.pack").symlink_to(root/"circuits.pack")
    logs=[]
    for name in ("Trueno","Altezza","E36","FD","Supra","Evo9Wide","Altezza:attack"):
        log=subprocess.check_output(["dotnet",str(root/"SimGTNX.dll")],cwd=out,text=True,timeout=60,
          env=dict(os.environ,NX_DRIVER_DIR=str(out/("profile-"+name.replace(":","-"))),NX_TUNER_TEST=name))
        assert "TUNER "+name in log,log
        logs.append(log.strip())
    print("\n".join(logs))
    def ui(variant):
        work=out/variant;work.mkdir()
        (work/"circuits.pack").symlink_to(root/"circuits.pack")
        env=dict(os.environ,NX_TUNER_UI_TEST="1",NX_CHECK_TYPE="1",NX_DRIVER_DIR=str(work/"records"))
        if variant=="no-vinyl":env["NX_DISABLE_VINYL"]="1"
        log=subprocess.check_output(["dotnet",str(root/"SimGTNX.dll")],cwd=work,env=env,text=True,timeout=60)
        d={int(p[1]):list(map(int,p[2:])) for p in map(str.split,log.splitlines()) if p and p[0]=="tunerui"}
        assert len(d)==18
        for i in range(1,10): assert d[i][5]==175000
        assert d[10]==[0,0,6,0,0,125200,6,1],d[10]
        assert d[15][:2]==[0,1] and d[15][5]==125200
        assert d[16]==[0,0,6,0,1,125200,6,1],d[16]
        return work,d
    actual,a=ui("vinyl");other,b=ui("no-vinyl")
    assert a==b
    for i in (5,6,7,8,10,14,15,16):
        p=actual/f"nx-{i:04}.png"
        with Image.open(p) as im:
            assert im.size==(1280,720) and min(ImageStat.Stat(im).stddev[:3])>8
        (root/f"tuner-{i}.png").write_bytes(p.read_bytes())
    left=np.asarray(Image.open(actual/"nx-0010.png").convert("RGB")).astype(np.int16)
    right=np.asarray(Image.open(other/"nx-0010.png").convert("RGB")).astype(np.int16)
    diff=np.abs(left-right).max(axis=2)
    print("Identical tuner orders, only mark sampling switched. Differing image pixels > 5:",int((diff>5).sum()))
    assert (diff>5).sum()>250
    assert (diff[:140]>5).sum()==0,"unrelated HUD/scenery changed"
    (root/"tuner-no-vinyl.png").write_bytes((other/"nx-0010.png").read_bytes())
    print("Tuner UI: cancel unchanged, full original drift delivery 49,800 CR, entitlement and marks, no second kit charge, draft saved to B. Rendered transfers visible.")
