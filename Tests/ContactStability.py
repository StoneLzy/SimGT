"""Locate changes between two renders of each frozen wheel-contact view.

Keep TyreLight.py as a separate, strict whole-frame comparison. This diagnostic
uses the pass with contact disabled to identify the shadow at the receiver.
A four-pixel guard on every edge includes partially covered samples. Report all
background differences, even those which are just one code in one channel.
"""
import argparse
import csv
from collections import defaultdict
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import maximum_filter


def measure(folder):
    captures=defaultdict(list)
    with (folder/'contacts.csv').open() as stream:
        for row in csv.DictReader(stream):
            captures[row['site'],int(row['index'])].append(row)
    assert len(captures)==24
    for (site,frame),rows in captures.items():
        assert len(rows)==32
        assert {(int(r['slot']),int(r['corner'])) for r in rows}=={(i,j) for i in range(8) for j in range(4)}
        dry,wet,above,grid=np.array([[float(r[k]) for k in ('dry','wet','raised','tile_error')]
                                    for r in rows]).T
        assert min(dry.min(),wet.min())>=0 and max(dry.max(),wet.max())<.04
        assert above.min()>.9998 and grid.min()>=0 and grid.max()<1e-5
        def read(tag):
            with Image.open(folder/f'{site}-{frame}-{tag}.png') as im:
                assert im.size==(1600,900)
                return np.asarray(im.convert('RGB'),dtype=np.int16)
        first=read('Wheel')
        last=read('Repeat')
        off=read('NoGrip')
        diff=np.max(abs(first-last),axis=2)
        changed=np.maximum(np.max(abs(first-off),axis=2),np.max(abs(last-off),axis=2))>2
        area=maximum_filter(changed,size=9,mode='constant')
        y,x=np.nonzero(diff)
        yield dict(site=site,frame=frame,wheels=len(rows),dry_max=dry.max(),wet_max=wet.max(),
                   raised_min=above.min(),tile_error=grid.max(),frame_pixels=diff.size,
                   visible_pixels=int(changed.sum()),guard_pixels=int(area.sum()),
                   drift_in_shadow=int(np.count_nonzero(diff[area])),
                   drift_outside=int(np.count_nonzero(diff[~area])),
                   max_code_delta=int(diff.max()),
                   first_x=int(x[0]) if x.size else '',first_y=int(y[0]) if y.size else '')


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder',type=Path)
    parser.add_argument('--out',type=Path)
    args=parser.parse_args()
    results=list(measure(args.folder))
    if args.out:
        with args.out.open('w',newline='') as f:
            writer=csv.DictWriter(f,fieldnames=results[0].keys())
            writer.writeheader()
            writer.writerows(results)
    for row in results:
        if row['max_code_delta']:print(row)
    total=lambda k:sum(row[k] for row in results)
    print(total('wheels'),'wheel poses',total('visible_pixels'),'shadow pixels,',
          total('drift_in_shadow'),'changed at receiver including 4 px guard /',
          total('drift_outside'),'outside /',total('frame_pixels'),'total pixels')
    assert total('visible_pixels')>40000 and total('drift_in_shadow')==0
    assert max(row['max_code_delta'] for row in results)<=1
