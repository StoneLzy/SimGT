"""Assess a pair of in-engine capture runs, without changing either image."""
from argparse import ArgumentParser
from pathlib import Path
from PIL import Image
import numpy as np

def compare(a,b):
    x,y=(np.asarray(Image.open(path),np.float32)[:,:,:3] for path in [a,b])
    diff=np.abs(x-y)
    mse=np.mean(diff*diff)
    psnr=20*np.log10(255/np.sqrt(mse)) if mse else np.inf
    grey=np.max(diff,axis=2)
    row,col=np.unravel_index(grey.argmax(),grey.shape)
    return (a.stem,b.stem,round(float(diff.mean()),4),round(float(psnr),3),
            round(float(100*np.mean(grey>12)),4),round(float(np.percentile(grey,99.98)),2),int(diff.max()),int(col),int(row))

if __name__=='__main__':
    parser=ArgumentParser()
    parser.add_argument('a',type=Path)
    parser.add_argument('b',type=Path,nargs='?')
    parser.add_argument('--replace',nargs=2)
    opts=parser.parse_args()
    if opts.a.is_file():pairs=[(opts.a,opts.b)]
    elif opts.replace:
        x,y=opts.replace
        pairs=[(p,p.with_name(p.name.replace(x,y))) for p in sorted(opts.a.glob('*'+x+'*.png'))]
    else:pairs=[(p,opts.b/p.name) for p in sorted(opts.a.glob('*.png')) if (opts.b/p.name).exists()]
    print("original,candidate,mae,psnr,over12_pct,p99_98,maximum,x,y")
    for a,b in pairs:print(*compare(a,b),sep=',')
