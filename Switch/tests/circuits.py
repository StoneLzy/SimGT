"""Run the game's own B / R / A / Y path through all layouts, including a return to TC."""
from pathlib import Path
import os
import socket
import subprocess
import sys
import tempfile
from PIL import Image,ImageStat

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
import live

root=Path(sys.argv[1]).resolve()
with tempfile.TemporaryDirectory(dir=root) as folder:
    out=Path(folder)
    (out/"circuits.pack").symlink_to(root/"circuits.pack")
    parent,child=socket.socketpair()
    parent.settimeout(35)
    env=dict(os.environ,NX_LAB="sg-tour",NX_LAB_FD=str(child.fileno()),NX_FRAMES="3250")
    with parent,child,subprocess.Popen(["dotnet",str(root/"SimGTNX.dll")],cwd=out,env=env,
                                         pass_fds=[child.fileno()]) as game:
        child.close()
        try:
            with parent.makefile("rb") as stream:
                frames=live.read_stream(stream,out,"tour")
            assert game.wait(timeout=35)==0
        finally:
            if game.poll() is None:game.kill()
    backup,=(out/"traces").glob("*.csv")
    assert frames.read_bytes()==backup.read_bytes()
    for i in range(1,18):
        path=out/f"tour-{i}.png"
        with Image.open(path) as img:
            assert img.size==(1280,720) and min(ImageStat.Stat(img).stddev[:3])>10
        (root/path.name).write_bytes(path.read_bytes())
    (root/"circuits.csv").write_bytes((out/"circuits.csv").read_bytes())
    print("Circuit tour OK. Every original layout, sectors, pit locations and TC return.")
    with tempfile.TemporaryDirectory(dir=root) as garage:
        path=Path(garage)
        (path/"circuits.pack").symlink_to(root/"circuits.pack")
        env=dict(os.environ,NX_WEEKEND_TEST="1",NX_DRIVER_DIR=str(path/"records"))
        log=subprocess.check_output(["dotnet",str(root/"SimGTNX.dll")],cwd=path,env=env,timeout=40,text=True)
        rows={int(fields[1]):fields[2:] for fields in map(str.split,log.splitlines()) if fields and fields[0]=="weekend"}
        assert rows[4][0]=="TC" and rows[21][0]=="TC" and rows[22][0]=="LS"
        assert rows[24]==["LS","Sprint","7","2","2","1","1","True","True","0","0"],rows[24]
        assert rows[170][-3:]==["False","0","1"] and rows[180][1]=="Free"
        for n in (21,23,24,170):
            (root/f"weekend-{n}.png").write_bytes((path/f"nx-{n:04}.png").read_bytes())
        print("Weekend menu OK. Cancel, course switch, grid, AI, starting position, rolling flag, no contact and garage.")

    with tempfile.TemporaryDirectory(dir=root) as garage:
        path=Path(garage)
        (path/"circuits.pack").symlink_to(root/"circuits.pack")
        env=dict(os.environ,NX_PIT_TEST="1",NX_DRIVER_DIR=str(path/"records"))
        log=subprocess.check_output(["dotnet",str(root/"SimGTNX.dll")],cwd=path,env=env,timeout=40,text=True)
        data={int(r[1]):r[2:] for r in map(str.split,log.splitlines()) if r and r[0]=="pit"}
        assert data[17][:9]==["Endurance","4","False","False","64","4","None","False","1"],data[17]
        assert data[120][8]=="2" and data[130][8]=="1"
        assert data[122][6:8]==["Booked","False"] and data[125][6:8]==["Booked","True"]
        assert data[132][6]=="None" and data[134][6]=="Booked"
        assert data[134][-1]==data[136][-1] and int(data[141][-1])>int(data[136][-1])
        assert all(row[9:12]==["1","175000","0"] for row in data.values())
        assert data[142][0]=="Free"
        for n in (5,14,132,136):
            (root/f"strategy-{n}.png").write_bytes((path/f"nx-{n:04}.png").read_bytes())
        print("Driver and pit controls OK. Manual gears, ABS, pre-race fuel and tyres, pit request and no garage changes.")

    with tempfile.TemporaryDirectory(dir=root) as garage:
        path=Path(garage)
        (path/"circuits.pack").symlink_to(root/"circuits.pack")
        env=dict(os.environ,NX_SKY_TEST="1",NX_DRIVER_DIR=str(path/"records"))
        log=subprocess.check_output(["dotnet",str(root/"SimGTNX.dll")],cwd=path,env=env,timeout=40,text=True)
        rows={int(r[1]):r[2:] for r in map(str.split,log.splitlines()) if r and r[0]=="sky"}
        assert rows[13][:4]==["Storm","Night","Rain","True"],rows[13]
        assert rows[26][:4]==["Storm","Night","Sport","False"],rows[26]
        assert all(r[4:]==["1","0","175000"] for r in rows.values())
        for n in (9,13,22,26):
            (root/f"weather-menu-{n}.png").write_bytes((path/f"nx-{n:04}.png").read_bytes())
        print("Weather controls OK. 16 venue fixtures, storm, 21:00, auto rain and stock override.")

    with tempfile.TemporaryDirectory(dir=root) as garage:
        path=Path(garage)
        (path/"circuits.pack").symlink_to(root/"circuits.pack")
        env=dict(os.environ,NX_CUP_TEST="1",NX_DRIVER_DIR=str(path/"records"))
        log=subprocess.check_output(["dotnet",str(root/"SimGTNX.dll")],cwd=path,env=env,timeout=40,text=True)
        rows={int(r[1]):r[2:] for r in map(str.split,log.splitlines()) if r and r[0]=="cup"}
        assert len(rows)==136 and rows[10][-2:]==["18","0"]
        assert rows[12][:3]==["Cup","1","True"]
        assert rows[121][3:5]==["Push","Push"] and rows[122][4]=="Attack"
        assert rows[124][4:6]==["Defend","-1"]
        assert int(rows[125][6])>0 and rows[126][6]==rows[125][6] and rows[127][6]=="0"
        assert all(r[7:10]==["0","0","175000"] for r in rows.values())
        assert rows[130][0]=="Free" and rows[132][:3]==["Cup","1","False"]
        assert rows[135][0]=="Free"
        for n in (4,5,6,8,10,124,130,134):
            (root/f"season-menu-{n}.png").write_bytes((path/f"nx-{n:04}.png").read_bytes())
        print("Cup controls OK. Loan, workshop, driver training screen, commands, restart, abandon and manual entry.")

    with tempfile.TemporaryDirectory(dir=root) as garage:
        path=Path(garage)
        (path/"circuits.pack").symlink_to(root/"circuits.pack")
        env=dict(os.environ,NX_CAREER_TEST="1",NX_DRIVER_DIR=str(path/"records"))
        log=subprocess.check_output(["dotnet",str(root/"SimGTNX.dll")],cwd=path,env=env,timeout=40,text=True)
        rows={int(r[1]):r[2:] for r in map(str.split,log.splitlines()) if r and r[0]=="career"}
        assert rows[5][0]=="0" and rows[5][-1]=="0" and rows[7][:2]==["1","True"]
        assert rows[155][2]=="Push" and rows[295][3]=="1" and rows[300][3]=="2"
        assert rows[301][3:5]==["5","-1"] and rows[304][3]=="3" and rows[305][3]=="4"
        assert rows[308][2:5]==["Push","0","0"]
        assert rows[322][0]=="0" and rows[325][-1]=="1"
        assert all(r[5:8]==["0","175000","0"] for r in rows.values())
        print("Career controls OK. Locked entry, push, pass, tow, lane, brake, gas, release and abandonment.")
