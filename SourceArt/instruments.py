"""Bake Inter's own tabular numerals for the Unity legacy GUI, which
doesn't expose the OpenType tnum switch. Run after typefaces.py."""
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools import subset

out=Path(__file__).resolve().parents[1]/'Assets/Resources/Style'
source=TTFont(out/'Headline.ttf',recalcTimestamp=False)
alternates={}
for feature in source['GSUB'].table.FeatureList.FeatureRecord:
    if feature.FeatureTag=='tnum':
        for lookup in feature.Feature.LookupListIndex:
            for table in source['GSUB'].table.LookupList.Lookup[lookup].SubTable:
                alternates.update(table.mapping)
for table in source['cmap'].tables:
    if table.isUnicode():
        for point, glyph in table.cmap.items():
            table.cmap[point]=alternates.get(glyph,glyph)
for record in source['name'].names:
    if record.nameID in (1,3,4,6,16):
        record.string='SimGTInstruments'.encode(record.getEncoding())
chars="0123456789-+±.:, %"
options=subset.Options()
options.name_IDs=['*']
options.name_languages=['*']
options.layout_features=[]
options.drop_tables+=['kern','GPOS','GSUB','GDEF']
part=subset.Subsetter(options=options)
part.populate(text=chars)
part.subset(source)
metrics=source.getBestCmap()
assert len(set(source['hmtx'][metrics[ord(c)]][0] for c in '0123456789-'))==1
assert all(ord(i) in metrics for i in chars)
source.save(out/'Instruments.ttf')
