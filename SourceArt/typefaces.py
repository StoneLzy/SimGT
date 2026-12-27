"""Instantiate open type variable fonts used by the menu compositor."""
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
import sys
root=Path(__file__).resolve().parents[1]
out=root/'Assets/Resources/Style'
ref=Path(sys.argv[1]) if len(sys.argv)>1 else root/'.work/ref'
# Retain copyright, licence and source names, override only the face names.
def export(src,key,**weights):
    font=TTFont(ref/(src+'.ttf'))
    instantiateVariableFont(font,weights,inplace=True)
    for r in font["name"].names:
        if r.nameID in (1,4,6,16):
            r.string=key.encode(r.getEncoding())
        if r.nameID in (2,17):
            r.string="Regular".encode(r.getEncoding())
    font.save(out/(key+'.ttf'))
    print(key,flush=True)
export('Inter','Interface',opsz=18,wght=475)
export('Inter','Headline',opsz=32,wght=635)
export('Inter','Display',opsz=32,wght=349)
export('NotoSansSC','KoyoSC',wght=398)
# The menu's two motorsport cuts share proportions but use different
# weights and slopes for titles and small numerical labels.
export('Saira-Italic','Parade',wdth=110,wght=555)
export('Saira','Timing',wdth=102,wght=596)
# Only display copy is set in the heavier Chinese weight. Keep a compact
# subset here. Player-entered text is always set in the complete face.
def headings():
    from fontTools import subset
    repertoire=set(range(32,127))
    for p in (root/'Assets/Scripts').rglob('*.cs'):
        repertoire.update(map(ord,p.read_text()))
    font=TTFont(ref/'NotoSansSC.ttf')
    options=subset.Options()
    options.name_IDs=['*']
    options.name_languages=['*']
    tool=subset.Subsetter(options=options)
    tool.populate(unicodes=repertoire)
    tool.subset(font)
    instantiateVariableFont(font,dict(wght=626),inplace=True)
    for record in font['name'].names:
        if record.nameID in (1,4,6,16):
            record.string='KoyoTitle'.encode(record.getEncoding())
        elif record.nameID in (2,17):
            record.string='Regular'.encode(record.getEncoding())
    font.save(out/'KoyoTitle.ttf')
headings()
