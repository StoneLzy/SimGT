"""Combine the real frame sequences emitted by Clips.cs. No motion interpolation."""
import sys
from pathlib import Path
import subprocess as sp
from PIL import Image, ImageDraw, ImageFont

root=Path(__file__).resolve().parents[1]
fonts=root/'Assets/Resources/Style'
dest=root/'Docs/Media'
dest.mkdir(exist_ok=True)
cond=ImageFont.truetype(str(fonts/'BarlowCondensed-SemiBold.ttf'),24)
cn=ImageFont.truetype(str(fonts/'NotoMedium.ttf'),30)
def tag(kind):
    # A small broadcast-style legend only. The player renders the entire scene.
    accent=(117,240,197) if kind==0 else (255,165,86)
    card=Image.new('RGBA',(376,91),(11,17,24,212))
    d=ImageDraw.Draw(card)
    d.rectangle((0,0,6,91),fill=accent)
    d.text((25,12),'ABS   ON    /    141 KM/H' if not kind else 'ABS   OFF    /    141 KM/H',font=cond,fill=accent)
    d.text((23,39),'防抱死系统介入' if not kind else '前偏制动 · 持续抱死',font=cn,fill='white',stroke_width=0)
    return card

def frames(folder):
    shots=sorted(folder.glob('*.jpg'))
    if not shots: raise RuntimeError(folder)
    for index,shot in enumerate(shots):
        assert shot.stem==f'{index:05}'
        with Image.open(shot) as im:
            assert im.size==(1920,1080)
            yield im.convert('RGB')

def stops(folder):
    tags=[tag(0),tag(1)]
    n=0
    for suffix in ('','Side'):
        for a,b in zip(frames(folder/('ABS'+suffix)),frames(folder/('Locked'+suffix)),strict=True):
            screen=Image.new('RGB',(1920,1080),(14,21,29))
            for i,im in enumerate([a,b]):
                x=i*962
                screen.paste(im.crop((481,0,1439,1080)),(x,0))
                screen.paste(tags[i],(x+38,39),tags[i])
            yield screen
            n+=1
    assert n==284

def render(file,sequence):
    path=dest/file
    step=['ffmpeg','-v','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s','1920x1080','-r','60','-i','-','-an',
        '-vf','scale=out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709',
        '-c:v','libx264','-threads','4','-preset','fast','-crf','16','-movflags','+faststart',str(path)]
    with sp.Popen(step,stdin=sp.PIPE) as out:
        for n,im in enumerate(sequence):out.stdin.write(im.tobytes())
        out.stdin.close()
        if out.wait():raise RuntimeError('ffmpeg')
    print(file,n+1,path.stat().st_size,flush=True)

if __name__=='__main__':
    task=sys.argv[1]
    folder=Path(sys.argv[2])
    if task=='stops':render('Brakes.mp4',stops(folder))
    elif task=='rain':render('Wet.mp4',(im for key in ('Rain','Cabin','Pack') for im in frames(folder/key)))
    else:render(task+'.mp4',(im for key in sys.argv[3:] for im in frames(folder/key)))
