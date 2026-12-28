"""Small CPU-readable coverage atlas. Derived from our OFL Barlow and
Koyo SC fonts. The game stamps a private sRGB texture once per registration
and gives the same imprint to the front, rear and preview camera."""
import gzip
from pathlib import Path
from PIL import Image, ImageFont, ImageDraw
root = Path(__file__).resolve().parent.parent / 'Assets/Resources'
letters="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-.· "
prefix="京津沪渝冀豫云辽黑湘皖鲁新苏浙赣鄂桂甘晋蒙陕吉闽贵粤青藏川宁琼港澳"
district="品川横浜名古屋京都大阪神戸多摩練馬富士山札幌筑波湘南なさるたあすまわ"
chars=''.join(dict.fromkeys(letters+prefix+district))
latin=ImageFont.truetype(str(root/'Style/BarlowCondensed-SemiBold.ttf'),152)
cjk=ImageFont.truetype(str(root/'Style/KoyoSC.ttf'),128)
data=bytearray()
for c in chars:
    font=latin if c in letters and c!='·' else cjk
    stroke=2 if font==latin else 3
    glyph=Image.new('L',(224,224))
    x0,y0,x1,y1=font.getbbox(c,anchor='mm')
    ImageDraw.Draw(glyph).text((112,112),c,anchor='mm',font=font,stroke_width=stroke,fill=255)
    if c!=' ':
        if glyph.getbbox() is None: raise ValueError(c)
        glyph=glyph.crop(glyph.getbbox())
    data.extend(ord(c).to_bytes(2,'little'))
    data.extend(glyph.resize((72,96),Image.Resampling.LANCZOS).tobytes())
# Barlow Condensed's uppercase I is a plain vertical stem. Normalising
# its tight bounds to a full registration cell used to make a solid slab.
# Use the T's existing shoulder, stem and corner radius at both ends.
# Work in the coverage table so even small mip levels retain the serifs.
stride=2+72*96
stem=chars.index('T')*stride+2
capital=chars.index('I')*stride+2
for y in range(96):
    row=stem+min(y,95-y)*72
    dst=capital+y*72
    data[dst:dst+72]=data[row:row+72]
    data[dst:dst+6]=data[dst+66:dst+72]=bytes(6)
encoded=gzip.compress(data,compresslevel=9,mtime=0)
(root/'FX/Registration.bytes').write_bytes(encoded)
print(len(chars), 'characters,',len(encoded),'bytes')
