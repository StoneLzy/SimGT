"""Check the actual localized text as well as the state machine in -simSuite workshop."""
from pathlib import Path
import sys
import numpy as np
from PIL import Image

# Internal text bounds avoid the separator, white button edge and navigation arrow.
# Include both text polarities. The save button uses dark type on porcelain.
fields = {
    'title': (542, 400, 848, 465),
    'details': (545, 475, 1380, 539),
    'continue': (592, 618, 742, 655),
    'discard': (852, 618, 1018, 655),
    'save': (1127, 618, 1300, 655),
}

def verify(p):
    with Image.open(p) as im:
        w,h = im.size
        s = min(w/1920,h/1080)
        x = (w-1920*s)/2
        y = (h-1080*s)/2
        gray = np.asarray(im.convert('L'))
    counts = []
    for name,(u,v,r,b) in fields.items():
        tile = gray[round(y+s*v):round(y+s*b),round(x+s*u):round(x+s*r)]
        marks = tile < 110 if name == 'save' else tile > 135
        # A highlight or controller arrow cannot satisfy the expected text width.
        columns = np.flatnonzero(np.any(marks, axis=0))
        minimum = {'title':145, 'details':486,'continue':62,'discard':62,'save':76}[name]
        assert columns.size and columns[-1]-columns[0] > minimum*s, (p, name, 'no full label')
        assert marks.sum() > (125 if name != 'details' else 600)*s*s, (p,name,'insufficient contrast')
        counts.append(str(marks.sum()))
    print(f'{w}x{h}', p.name, ' '.join(counts))

if __name__ == '__main__':
    if len(sys.argv)<2:
        raise SystemExit('supply one or more workshop output directories')
    for name in sys.argv[1:]:
        folder=Path(name)
        for image in ['Unsaved.png','SaveFromGarage.png']:
            verify(folder/image)
        log=(folder/'player.log').read_text()
        assert log.count('CHECK PASS three labelled workshop choices')==4
        assert 'CHECK DRAINED 0' in log and 'CHECK FAIL' not in log, folder
