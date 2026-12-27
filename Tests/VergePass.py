"""Summarise movement, clipping and off/on signal in -simSuite vergepass."""
import csv
import argparse
from pathlib import Path
import numpy as np


def analyse(path):
    assert 'CHECK DRAINED 0' in (path/'player.log').read_text()
    out=[]
    for p in sorted(path.glob('??-verge.csv')):
        rows=np.genfromtxt(p,delimiter=',',names=True)
        delta=np.diff(rows['station'])
        active=rows[rows['reference_groups']>0]
        assert len(rows)==120 and np.allclose(delta,1.25)
        assert (rows['kmh']==270).all() and len(active)==12
        assert (active['reference_groups']>=active['groups']).all()
        assert active['detail_over_8'].sum()>0
        assert active['mean_diff'].max()<.75
        out.append([p.name[:2],len(rows),len(active),int(rows['groups'].min()),int(rows['groups'].max()),
                    round(100*(1.-active['groups'].sum()/active['reference_groups'].sum()),2),
                    round(active['mean_diff'].mean(),5),round(active['mean_diff'].max(),5),
                    int(active['pixels_over_8'].max()),round(active['detail_over_8'].mean(),1)])
    assert len(out)==6
    return out


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('capture',type=Path)
    p.add_argument('--out',type=Path)
    args=p.parse_args()
    result=analyse(args.capture)
    for row in result:print(*row)
    if args.out:
        with args.out.open('w',newline='') as f:
            csv.writer(f).writerows([['venue','frames','pairs','groups_min','groups_max','fewer_groups_pct',
                                      'mean_code_delta','peak_frame_delta','max_pixels_above_8',
                                      'pixels_above_8_without_detail_mean'],*result])
