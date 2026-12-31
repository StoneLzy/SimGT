"""Drive the shared stock directory and owned garage using ordinary menu inputs."""
from pathlib import Path
import os,sys,subprocess,tempfile
from PIL import Image,ImageStat
root=Path(sys.argv[1]).resolve()
with tempfile.TemporaryDirectory(dir=root) as folder:
    out=Path(folder);(out/"circuits.pack").symlink_to(root/"circuits.pack")
    env=dict(os.environ,NX_CATALOGUE_TEST="1",NX_DRIVER_DIR=str(out/"records"),NX_CHECK_TYPE="1")
    log=subprocess.check_output(["dotnet",str(root/"SimGTNX.dll")],cwd=out,env=env,text=True,timeout=45)
    d={int(p[1]):list(map(int,p[2:])) for p in map(str.split,log.splitlines()) if p and p[0]=="catalogue"}
    assert len(d)==21,d
    for f,row in d.items(): print(f,row)
    # Fields: open,view,group,shelf,count,id,stock,buying,book car,VIN,balance
    assert d[2][:5]==[1,0,0,0,67] and d[3][:5]==[1,1,0,0,1]
    assert d[4][:5]==[1,1,0,1,0] and d[4][5]==-1 and d[5][4]==1
    assert d[6][:5]==[1,2,0,0,66]
    assert d[7][:5]==[1,2,1,0,66] and 0<d[8][4]<66
    assert d[9][:5]==[1,2,1,2,1] and d[9][6]==1
    for f in range(1,13): assert d[f][-1]==175000,d[f]
    assert d[10][7]==1 and d[11][7]==0 and d[12][7]==1
    assert d[13][-1]<175000 and d[13][8]==d[9][5] and d[13][9]==0
    assert d[17][:5]==[1,0,0,0,67] and d[18][:5]==[1,1,0,0,2]
    assert d[19][-1]==d[13][-1]
    for f in (2,3,4,6,8,9,10,11,18):
        p=out/f"nx-{f:04}.png"
        with Image.open(p) as im:
            assert im.size==(1280,720) and min(ImageStat.Stat(im).stddev[:3])>8
        (root/f"catalogue-{f}.png").write_bytes(p.read_bytes())
    print("Stock catalogue, owned filters, empty shelf, region and brand, canceled confirmation and actual new VIN purchase passed.")
