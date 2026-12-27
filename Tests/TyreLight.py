"""Validate receiver contact on real race poses, including a tunnel,
a kerb, adverse camber and high banking. Uses the 'footprint' check."""
from pathlib import Path
import argparse
import csv
from collections import defaultdict
import numpy as np
from PIL import Image


def analyse(folder):
    by_scene=defaultdict(list)
    with (folder/'contacts.csv').open() as stream:
        for v in csv.DictReader(stream):
            by_scene[(v['site'],int(v['index']))].append([float(v[k]) for k in ['dry','wet','raised','tile_error']])
    assert len(by_scene)==24
    for (site,frame),data in by_scene.items():
        a=np.asarray(data)
        assert a.shape==(32,4) and np.isfinite(a).all()
        assert a[:,:2].min()>=.0 and a[:,:2].max()<.04 and a[:,2].min()>.9998 and a[:,3].max()<.00001
        def read(tag):
            with Image.open(folder/f"{site}-{frame}-{tag}.png") as im:
                return np.asarray(im.convert("RGB"),np.int16)
        lit=read('Wheel')
        orig=read('Pads')
        open_road=read('NoGrip')
        repeat=read('Repeat')
        assert np.array_equal(lit,repeat),(site,frame,"drift",np.abs(lit-repeat).max())
        v=np.abs(lit-orig).max(axis=2)
        altered=(np.abs(lit-open_road).max(axis=2)>2)
        yield [site,frame,len(data),round(a[:,0].max(),6),round(a[:,1].max(),6),
               round(a[:,2].min(),6),a[:,3].max(),int(altered.sum()),int((v>2).sum()),int(v.max())]


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('folder',type=Path)
    p.add_argument('--out',type=Path)
    args=p.parse_args()
    result=list(analyse(args.folder))
    if args.out:
        with args.out.open('w',newline='') as f:
            csv.writer(f).writerows([['venue','index','wheels','dry_max','wet_max','above_min','grid_error',
                                     'pixels_affected','change_vs_decal','max_difference'],*result])
    for r in result:print(*r)
    assert sum(r[7] for r in result)>40000
    print("total wheels",sum(r[2] for r in result),"grid comparisons",sum(r[2]*61 for r in result),
          "maximum error",max(r[6] for r in result))
