"""Side-by-side player and editor comparisons. No colour correction.
python3 Tests/PaintReview.py .work/Sheen74 .work/Sheen84 .work/Paint76 .work/Paint84 1.6.1
"""
from pathlib import Path
import sys
from PIL import Image,ImageDraw,ImageFont
from Render import render,frames,fonts,cond

dark=(14,18,23)
highlight=(218,252,46)
bold=ImageFont.truetype(str(fonts/'BarlowCondensed-SemiBold.ttf'),34)
body=ImageFont.truetype(str(fonts/'NotoMedium.ttf'),27)

def label(text,colour):
    t=Image.new('RGBA',(266,56),(*dark,232))
    d=ImageDraw.Draw(t)
    d.rectangle((0,0,5,55),fill=colour)
    d.text((24,7),'SIM GT',font=bold,fill=(240,244,249))
    d.text((128,7),text,font=bold,fill=colour)
    return t

def comparison(old,new,photos,updated,version):
    a,b=label('1.6',(196,202,208)),label(version,highlight)
    def decorate(image):
        image.paste(a,(42,44),a)
        image.paste(b,(1002,44),b)
        d=ImageDraw.Draw(image)
        d.rectangle((959,0,960,1079),fill=dark)
        return image
    for i,view in [(5,114),(0,168)]:
        # Both crops retain full pixel pitch and camera timing.
        src=[frames(s/('Game'+str(i))) for s in (old,new)]
        for j,(left,right) in enumerate(zip(*src)):
            if j>=view:break
            image=Image.new('RGB',(1920,1080),dark)
            image.paste(left.crop((480,0,1440,1080)))
            image.paste(right.crop((480,0,1440,1080)),(960,0))
            yield decorate(image)
    for selection,title,detail in [
            ('Day-1-7-0','银色车漆','晴天  /  后翼子板与车尾'),
            ('Studio-1-1-0','红色车漆','车库  /  顶灯与清漆反射'),
            ('Studio-0-7-0','银色车漆','车库  /  机盖与金属底色')]:
        image=Image.new('RGB',(1920,1080),dark)
        for offset,src in [(0,photos),(960,updated)]:
            with Image.open(src/(selection+'.png')) as im:
                assert im.size==(1584,891)
                image.paste(im.resize((960,540),Image.Resampling.LANCZOS),(offset,127))
                rect=(93,289,1053,622) if '-1-' in selection else (297,279,1257,612)
                image.paste(im.crop(rect),(offset,679))
            d=ImageDraw.Draw(image)
            d.text((offset+890,51),'R35   /   '+title,font=body,fill='white',anchor='ra')
            d.text((offset+43,1030),detail,font=body,fill=(190,196,202))
        frame=decorate(image)
        for _ in range(133):yield frame

if __name__=='__main__':
    render('Lacquer.mp4',comparison(*(Path(s) for s in sys.argv[1:5]),sys.argv[5]))

