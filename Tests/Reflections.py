"""Measure moving replay captures relative to a newly drawn six-face probe.

Run on a -simSuite sheen output. Timing and the lens must be identical.
The fixed centre crop contains the test vehicle. JPEG and scene animation
still contribute to the difference, so compare matched runs, not releases.
"""
import sys
from pathlib import Path
from PIL import Image
import numpy as np

def crop(path):
    with Image.open(path) as image:
        w,h=image.size
        # Centred crop excludes leaderboard, background and letterboxing.
        rect=(int(w*.31),int(h*.29),int(w*.69),int(h*.733))
        return np.array(image.crop(rect).convert('L'),dtype=np.float32)

def evaluate(root,cam):
    old,current,ref=[root/(name+str(cam)) for name in ['One','Game','Full']]
    names=sorted(p.name for p in ref.glob('*.jpg'))
    assert len(names)>60
    values=[];previous=None
    for name in names:
        target=crop(ref/name)
        errors=np.array([crop(sub/name)-target for sub in [old,current]])
        err=np.abs(errors)
        deriv=err*0 if previous is None else np.abs(errors-previous)
        previous=errors
        values.append(np.array([err.mean((1,2)),(err**2).mean((1,2)),(err>16).mean((1,2)),deriv.mean((1,2)),(deriv**2).mean((1,2))]))
    m=np.asarray(values)
    print('View',cam,'frames',len(m))
    for j,title in enumerate(['One','Game']):
        x=m[:,:,j]
        print('%-6s MAE %.3f, RMS %.3f, >16 %.4f%%, temporal MAE %.3f RMS %.3f, worst frames %s'%
              (title,x[:,0].mean(),np.sqrt(x[:,1].mean()),100*x[:,2].mean(),x[1:,3].mean(),
               np.sqrt(x[1:,4].mean()),np.argsort(x[:,1])[-6:][::-1]))
    np.savetxt(root/('paint-%d.csv'%cam),m.reshape(len(m),-1),delimiter=',',fmt='%.7f',
               header='maeOne,maeGame,mseOne,mseGame,outOne,outGame,dtOne,dtGame,dt2One,dt2Game')
if __name__=='__main__':
    for path in sys.argv[1:]:
        print(path)
        for view in [5,0]:evaluate(Path(path),view)
