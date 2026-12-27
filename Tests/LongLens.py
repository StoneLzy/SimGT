"""Compare matched 145-pixel/metre replay windows about the old shutter limits."""
import argparse
from pathlib import Path
import numpy as np
from PIL import Image
from Rolling import records,write


def series(folder):
    rows=records(folder,'telephoto.csv')
    tags=('Sharp','Before','After','Repeat','TemporalOld','TemporalNew')
    runs={tag:[r for r in rows if r['pass']==tag] for tag in tags}
    frames=len(runs['Before'])
    assert frames>0 and all(len(r)==frames for r in runs.values())
    for i,group in enumerate(zip(*runs.values())):
        for r in group:
            assert int(r['frame'])==i+1
            if r['pass'] in ('After','TemporalNew'):
                assert float(r['depth_m'])<80*float(r['bin_m']),r
        for k in ('reel_time','depth_m','fov','mesh'):
            assert np.ptp([float(r[k]) for r in group])<.002,(i,k,group)
    shots=[r for r in runs['After'] if r['shot']=='True']
    assert len(shots)==7 and len({r['mesh'] for r in shots})==1,shots
    for j,r in enumerate(shots):
        def read(tag):
            with Image.open(folder/f'tele-{j}-{tag}.png') as f:
                p=np.asarray(f,dtype=np.int16)
            y,x=np.asarray(p.shape[:2])//2
            # The crop follows the projection of the vehicle centre.
            # A track bridge occludes this location at the end of the
            # run, providing an independent foreground control.
            return p[y-108:y+108,x-81:x+81,:3]
        sharp,old,new,repeat,ta,tb=[read(t) for t in tags]
        def delta(a,b):return np.abs(a-b).max(axis=2)
        def average(a,b):return round(float(delta(a,b).mean()),5)
        yield dict(frame=r['frame'],distance_m=r['depth_m'],speed_kmh=r['speed_kmh'],bin_m=r['bin_m'],
                   fov=r['fov'],mesh=r['mesh'],repeat_peak=int(delta(old,repeat).max()),
                   prior_mae=average(sharp,old),new_mae=average(sharp,new),
                   changed_px=int((delta(old,new)>=12).sum()),temporal_changed_px=int((delta(ta,tb)>=12).sum()))


if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('folder',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--check',action='store_true')
    args=ap.parse_args()
    result=list(series(args.folder))
    print(*result[0])
    for row in result:print(*row.values())
    if args.check:
        assert max(r['repeat_peak'] for r in result)==0
        near=[r for r in result if float(r['distance_m'])<146]
        # Compare fully visible views before the intervening bridge.
        far=[r for r in result if 146<float(r['distance_m'])<165]
        assert near and far
        assert all(r['changed_px']==0 for r in near)
        assert sum(r['changed_px'] for r in far)>300
        assert sum(r['new_mae'] for r in far)<.65*sum(r['prior_mae'] for r in far)
    write(args.out,result)
