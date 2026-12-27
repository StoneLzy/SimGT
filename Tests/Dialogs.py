"""Check rendered glyph runs independently from the Unity prompt assertions.
Run .work/py Tests/Dialogs.py .work/QA193/dialogs* after -simSuite dialogs."""
from pathlib import Path
import sys
import numpy as np
from PIL import Image
from WorkshopPrompt import verify

def check(folder):
    log=(folder/'player.log').read_text()
    assert 'CHECK DRAINED 0' in log and 'CHECK FAIL' not in log
    verify(folder/'Draft.png')
    for name in ['Stock','Copy','Exit','Leave','Purchase','Reset','Restart']:
        with Image.open(folder/(name+'.png')) as image:
            w,h=image.size
            a=np.asarray(image.convert('L'))
        s=min(w/1920,h/1080);dx=.5*(w-s*1920);dy=.5*(h-s*1080)
        for role,x,y,x2,y2,span in [
                ('title',578,412,1325,471,107),('body',582,481,1344,538,218),
                ('cancel',690,611,842,651,30),('confirm',1023,611,1265,651,61)]:
            patch=a[round(dy+y*s):round(dy+y2*s),round(dx+x*s):round(dx+x2*s)]
            mask=patch<124 if role=='confirm' else patch>133
            cols=np.flatnonzero(mask.any(axis=0))
            assert len(cols)>span*.43*s and cols[-1]-cols[0]>span*s,(name,role,folder)
            assert mask.sum()>73*s*s,(name,'low contrast',role)
        print(w,h,name,'title, text and two actions OK')
    print('Runtime:',log.count('CHECK PASS'),'assertions. 8 visible prompts.')
for directory in sys.argv[1:]:
    check(Path(directory))
