"""Look for wall stripes in the underpass using unmodified landbanks frames.

Take the median across a short vertical strip to remove horizontal grout.
Measure each side separately. The broad-band smooth lighting and tunnel
curvature remain in the baseline, using a Gaussian sigma of 2.2% of width.
This checks actual PNG code values at matched positions, not scene energy.
"""
import argparse
from pathlib import Path
import csv
import numpy as np
from scipy.ndimage import gaussian_filter1d
from PIL import Image


def sample(directory,label):
    with Image.open(directory/(label+'.png')) as f:
        rgb=np.asarray(f)[:,:,:3]
    h,w=rgb.shape[:2]
    def region(x,y,right,base):
        a=rgb[round(h*y):round(h*base),round(w*x):round(w*right)]
        return a@np.array([.2126,.7152,.0722])
    def wall(x,right):
        scan=np.median(region(x,.319,right,.459),axis=0)
        residual=scan-gaussian_filter1d(scan,w*.022)
        strength=np.percentile(abs(residual),95)
        return np.median(scan),strength,100.*strength/max(1,np.median(scan))
    floor=region(.427,.778,.598,.898)
    return [label,*np.round([np.median(floor),*wall(.021,.229),*wall(.771,.979)],4)]


def inspect(directory,check,layer):
    if check:
        log=(directory/'player.log').read_text()
        assert 'CHECK DRAINED 0' in log and 'CHECK FAIL' not in log
    rows=[sample(directory,'YM-'+layer+'-'+str(s)) for s in (392,442,460)]
    for row in rows:
        print(*row)
        if check:
            assert min(row[1],row[2],row[5])>7.,row
            assert max(row[4],row[7])<25.,row
    return rows


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('directory',type=Path)
    cli.add_argument('--layer',choices=['Plain','Lower'],default='Plain')
    cli.add_argument('--check',action='store_true')
    cli.add_argument('--out',type=Path)
    args=cli.parse_args()
    rows=inspect(args.directory,args.check,args.layer)
    if args.out:
        with args.out.open('w',newline='') as stream:
            csv.writer(stream).writerows([['frame','floor_p50','left_p50','left_residual_p95',
                'left_residual_pct','right_p50','right_residual_p95','right_residual_pct'],*rows])
