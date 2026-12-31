"""Real garage paint editor; draft, cancel, lettering, style, commit, cold reload."""
from pathlib import Path
import os, subprocess, sys, tempfile, struct
import zstandard as zstd
from PIL import Image,ImageStat
root=Path(sys.argv[1]).resolve()
with tempfile.TemporaryDirectory(dir=root) as folder:
    out=Path(folder);(out/'circuits.pack').symlink_to(root/'circuits.pack')
    records=out/'records';env=dict(os.environ,NX_DRIVER_DIR=str(records),NX_PAINT_TEST='1',NX_PAINT_HEX='336699',NX_MARK_TEXT='NX EDIT',NX_CHECK_TYPE='1')
    def run(**extra):
        log=subprocess.check_output(['dotnet',str(root/'SimGTNX.dll')],cwd=out,env=dict(env,**extra),text=True,timeout=45)
        return {int(p[1]):list(map(int,p[2:])) for p in map(str.split,log.splitlines()) if p and p[0]=='paintui'}
    d=run();c=0x33669a
    assert len(d)==19
    for k,r in d.items():
        assert r[1:4]==[175000,0,0],r
        assert r[4:6]==([0,0] if k<17 else [c,1]),r
        assert r[6]==int(k>=16),r
        assert r[7]==(c if k in (3,4) or k>=7 else 0),r
        assert r[8]==int(k>=10),r
    assert d[4][0]==1 and d[5][0]==0 and d[17][0]==0
    for n in (3,4,10,14,16,17):
        im=out/f'nx-{n:04}.png'
        with Image.open(im) as img:
            assert img.size in ((1280,720),(1920,1080)) and min(ImageStat.Stat(img).stddev[:3])>8
        (root/f'paint-{n}.png').write_bytes(im.read_bytes())
    # Raw original Mark text appears independently in both the active slot
    # and its reusable style. Neither is merely a rendered label.
    blobs=[(f,zstd.ZstdDecompressor().decompress(f.read_bytes())) for f in records.glob('driver-*.zst')]
    latest=max(blobs,key=lambda y:struct.unpack_from('<i',y[1],8)[0]);f,raw=latest
    assert struct.unpack_from('<i',raw,4)[0]==12 and raw.count(b'NX EDIT')>=2
    assert b'D12S' in raw
    again=run(NX_PAINT_RELOAD='1');assert all(r[1:]==[175000,0,0,c,1,1,c,1] for r in again.values()),again
    print('Paint editor: reversible preview, cancelled draft, custom RGB, lettering, saved style and paint, cold profile reload. Balance/VIN/slot unchanged.')
