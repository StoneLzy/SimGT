"""Review a stationary directional sky switch with identical camera exposure."""
from pathlib import Path
import argparse
import csv

import numpy as np
from PIL import Image


def check(directory):
    log=(directory/'player.log').read_text(errors='ignore')
    assert 'CHECK DRAINED 0' in log and 'CHECK FAIL' not in log
    with (directory/'aperture.csv').open() as f:
        table=list(csv.DictReader(f))
    names=sorted({r['shot'] for r in table})
    assert len(names)==10
    rows=[]
    for name in names:
        def load(flavour):
            with Image.open(directory/(name+'-'+flavour+'.png')) as pic:
                return np.asarray(pic.convert('RGB'),np.float32)
        a,b,c=map(load,('Flat','Shape','Repeat'))
        assert np.array_equal(b,c),(name,abs(b-c).max())
        diff=abs(b-a)
        luma=(b-a)@np.float32([.2126,.7152,.0722])
        series=[row for row in table if row['shot']==name]
        assert {int(row['direction']) for row in series}==set(range(6))
        before=sum(float(row['reference']) for row in series)
        after=sum(float(row['current']) for row in series)
        updated=sum(int(row['positive'])+int(row['negative']) for row in series)
        variation=sum(float(row['change']) for row in series)
        assert all(float(row['repeat'])==0 and int(row['points'])>0 for row in series)
        assert float(series[3]['change'])==0
        if name.endswith('Night'):
            assert updated==0 and before==after and diff.max()==0
        else:
            assert updated>9000 and np.mean(diff)>.001
        item=dict(shot=name,changed=updated,abs_pct=round(100*variation/before,3),
                  net_pct=round(100*(after/before-1),3),mean=round(float(diff.mean()),5),
                  dark=round(float(np.percentile(luma,.1)),3),
                  light=round(float(np.percentile(luma,99.9)),3),peak=round(float(diff.max()),2),
                  within_two=round(float(np.mean(diff.max(2)<=2))*100,2),repeat=int(np.max(abs(b-c))))
        print(*item.values())
        rows.append(item)
    return rows


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('directory',type=Path)
    p.add_argument('--out',type=Path)
    args=p.parse_args()
    rows=check(args.directory)
    if args.out:
        with args.out.open('w',newline='') as f:
            w=csv.DictWriter(f,fieldnames=rows[0].keys())
            w.writeheader()
            w.writerows(rows)
