"""Inspect the wet-road specular seam, fixed camera and pairwise control.

Run against the unmodified 1600x900 player output of -simSuite bankmix.
Both sample regions lie right of the R35, below the painted lane divider.
Pick the largest coherent row jump in the original pass and read *the
same pair of rows* in the continuous-light pass.
"""
from pathlib import Path
import argparse, csv
import numpy as np
from PIL import Image


def frame(path):
    with Image.open(path) as image:
        return np.asarray(image.convert("RGB"),np.float32)@np.array([.2126,.7152,.0722],np.float32)


def check(folder,save,strict):
    rows=[]
    for f in sorted(folder.glob("*-Full.png")):
        tag=f.name[:-9]
        a=frame(folder/(tag+"-Hard.png"))
        b=frame(f)
        repeated=frame(folder/(tag+"-Repeat.png"))
        h,w=a.shape
        delta=np.abs(a-b)
        repeat=np.abs(b-repeated)
        # The reference position is in the 1600x900 pixel grid.
        r0,r1=round(h*585/900),round(h*645/900)
        x0,x1=round(w*990/1600),round(w*1052/1600)
        x2=round(w*1114/1600)
        def jumps(image,x,y):
            return np.abs(np.diff(image[r0:r1,x:y].mean(1)))
        old,new=jumps(a,x0,x1),jumps(b,x0,x1)
        oldSide,newSide=jumps(a,x1,x2),jumps(b,x1,x2)
        pos=np.argmax(old+oldSide)
        def fmt(n):return round(float(n),5)
        line=dict(tag=tag,max_repeat=fmt(repeat.max()),mean_repeat=fmt(repeat.mean()),
                  abs_delta=fmt(delta.mean()),p999_delta=fmt(np.quantile(delta,.999)),
                  signed_delta=fmt((b-a).mean()),row=int(r0+pos),
                  old_edge=fmt(old[pos]),edge=fmt(new[pos]),old_side=fmt(oldSide[pos]),side=fmt(newSide[pos]),
                  after_max_pair=fmt((new+newSide).max()))
        rows.append(line)
        print(tag, 'delta',line['abs_delta'],'repeat',line['mean_repeat'],
              'row',line['row'],'joint %.2f→%.2f peak %.2f'%(old[pos]+oldSide[pos],new[pos]+newSide[pos],line['after_max_pair']))
        if strict:
            assert line['mean_repeat']<.008 and line['abs_delta']<1.,line
            if tag=='TK-Storm-686':
                assert 590<=line['row']<=630 and old[pos]+oldSide[pos]>6,line
                assert new[pos]+newSide[pos] < (old[pos]+oldSide[pos])*.33,line
                assert (new+newSide).max() < (old[pos]+oldSide[pos])*.5,line
    if strict:
        assert len(rows)==17 and any(v["tag"]=="TK-Storm-686" for v in rows)
        assert 'CHECK DRAINED 0' in (folder/'player.log').read_text(errors='replace')
    if save and rows:
        with save.open('w',newline='') as f:
            w=csv.DictWriter(f,fieldnames=rows[0])
            w.writeheader();w.writerows(rows)


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('folder',type=Path)
    parser.add_argument('--out',type=Path)
    parser.add_argument('--strict',action='store_true')
    a=parser.parse_args()
    check(a.folder,a.out,a.strict)
