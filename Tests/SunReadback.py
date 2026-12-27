"""Verify cached GPU visibility at road and car heights in the real player.

Example: .work/py Tests/SunReadback.py .work/QA281/sunshadow1600
"""
from pathlib import Path
import argparse
import csv
from itertools import groupby

from PIL import Image
import numpy as np
from SunCoverage import energy, reference, reduced


def read(folder,code,entries):
    n=int(entries[0]["count"])
    d=np.float32([[r[x] for x in "xyz"] for r in entries])
    data=np.fromfile(folder/(code+'.bin'),'<f4')
    xyz=data[:n*3].reshape(-1,3)
    gpu=data[n*3:].reshape(len(entries),n,2)
    assert np.isfinite(gpu).all() and -.00003<gpu.min() and gpu.max()<1.00003
    assert np.array_equal(gpu[0],gpu[1]) and np.array_equal(gpu[0],gpu[-1])
    assert [int(r["rebuilds"]) for r in entries[1:3]]==[0,1]
    unique=np.unique(np.float32([r['time'] for r in entries]),return_index=True)[1]
    gpu=gpu[unique];d=d[unique]
    xy=np.stack((xyz,xyz+np.float32([0,1.15,0])),axis=1).reshape(-1,3)
    geom=energy(reduced(code),xy,d).reshape(gpu.shape)
    real=energy(reference(code),xy,d).reshape(gpu.shape)
    b=gpu>=.5
    pc=lambda a:round(100*float(np.mean(a)),3)
    for i,key in enumerate(("pavement","car")):
        truth=real[:,:,i];mask=b[:,:,i]
        yield [code,key,truth.size,pc(truth),pc(gpu[:,:,i]),pc(~mask&truth),
               pc(mask&~truth),pc(truth==mask),pc(mask==geom[:,:,i]),pc(np.abs(truth-gpu[:,:,i]))]


def shots(folder):
    for path in sorted(folder.glob('*-Current.png')):
        def rgb(tag):
            with Image.open(str(path).replace('-Current.png','-'+tag+'.png')) as im:
                return np.asarray(im.convert('RGB'),np.int16)
        a=rgb('Current')
        effect=np.abs(a-rgb('Fixed')).max(axis=2)
        repeat=np.abs(a-rgb('Return')).max(axis=2)
        yield [path.stem[:-8],int((effect>3).sum()),round(float(effect.mean()),4),
               int(effect.max()),int((repeat>2).sum()),int(repeat.max())]


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('folder',type=Path)
    cli.add_argument('--out',type=Path)
    cli.add_argument('--frames',type=Path)
    cli.add_argument('--check',action='store_true')
    cli.add_argument('--only',nargs='+')
    args=cli.parse_args()
    table=[]
    if not args.only or 'img' not in args.only:
        with (args.folder/"occlusion.csv").open() as f:
            for code,items in groupby(csv.DictReader(f),lambda r:r['venue']):
                if args.only and code not in args.only:continue
                for row in read(args.folder,code,list(items)):
                    table.append(row)
                    print(*row,flush=True)
        if args.out:
            with args.out.open('w',newline='') as f:
                csv.writer(f).writerows([['venue','height','rays','expected_pct','gpu_pct','miss_pct',
                                          'extra_pct','agree_pct','agree_cache_pct','mean_abs_pct'],*table])
    pics=list(shots(args.folder))
    for row in pics:print(*row)
    if args.frames:
        with args.frames.open('w',newline='') as f:
            csv.writer(f).writerows([['name','changed_pixels','mean_step','max_step','drift_gt_2','max_drift'],*pics])
    if args.check:
        assert len(table)==26 and min(row[7] for row in table)>90
        assert len(pics)==24 and max(row[-2] for row in pics)==0 and sum(r[1] for r in pics)>4000
