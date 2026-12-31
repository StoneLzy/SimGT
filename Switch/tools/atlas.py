"""Keep the NX offline chart's group, pin and survey coordinates identical to PC."""
from pathlib import Path
import re, struct, sys
root=Path(__file__).resolve().parents[2]
source=(root/'Assets/Scripts/Frontend/RaceAtlas.cs').read_text()
loc=re.findall(r'new CircuitLocation\(([-.0-9]+)f,([-.0-9]+)f,"([^"]+)"\)',source)
groups=re.findall(r'new CircuitGroup\("([^"]+)",(\d+),(\d+),(\d+),([0-9,]+)\)',source)
local=re.findall(r'(\d+)=>new Vector2\((\d+),(\d+)\)',source)
assert len(loc)==16 and len(groups)==10 and len(local)==9
rows=[list(map(int,v.split(','))) for *_,v in groups];assert sorted(sum(rows,[]))==list(range(16))
def fp(x):return f'{float(x):.8f}f'
eifel=[]
for code,index in [('NN',3898),('NG',2432),('NE',22863)]:
 road=(root/f'Assets/Resources/Courses/{code}.bytes').read_bytes()
 length=struct.unpack_from('<i',road,4)[0];assert index<length
 x,z=struct.unpack_from('<ff',road,32+index*60)
 eifel.append((6.9618+(x-1000)*.09/6363.636,50.3541+(z-2000)*.09/10000))
out='// Generated from desktop RaceAtlas.cs and the original course surveys.\n#pragma once\n'
out+='static const vec2 coordinates[16]={\n'+',\n'.join('    {'+fp(x)+','+fp(y)+'}' for x,y,_ in loc)+'};\n'
out+='static const char* cities[16]={'+','.join('"'+n+'"' for _,_,n in loc)+'};\n'
out+='struct Group{const char* country;int continent;vec2 label;int count;int ids[4];};\nstatic const Group groups[10]={\n'
out+=',\n'.join('    {"'+name+'",'+region+',{'+x+','+y+'},'+str(len(venues))+',{'+','.join(map(str,venues))+'}}' for (name,region,x,y,_),venues in zip(groups,rows))+'};\n'
out+='static const vec2 localLabels[16]={'+','.join('{'+','.join(next(([x,y] for i,x,y in local if int(i)==j),['960','540']))+'}' for j in range(16))+'};\n'
out+='static const vec2 eifelPins[3]={'+','.join('{'+fp(x)+','+fp(y)+'}' for x,y in eifel)+'};\n'
dest=root/'Switch/drive/atlas_data.h'
if '--check' in sys.argv:assert dest.read_text()==out,'Atlas coordinates changed; regenerate explicitly'
else:dest.write_text(out)

# One small original-photo atlas rather than sixteen GPU textures or
# per-frame uploads. The already approved game resources are not re-authored.
from PIL import Image
import io
tracks=re.search(r'Code=\{(.*?)\}',(root/'Assets/Scripts/Simulation/Tracks.cs').read_text())[1]
codes=re.findall(r'"([A-Z]{2})"',tracks);assert len(codes)==16
bank=Image.new('RGB',(1024,576))
for i,code in enumerate(codes):
 with Image.open(root/f'Assets/Resources/Travel/{code}-Day.jpg') as im:
  assert im.width/im.height>1.7
  bank.paste(im.convert('RGB').resize((256,144),Image.Resampling.LANCZOS),(i%4*256,i//4*144))
card=root/'Switch/drive/resources/VenueCards.png'
if '--check' in sys.argv:
 with Image.open(card) as old:assert bank.tobytes()==old.convert('RGB').tobytes(),'Original postcards changed'
else:bank.save(card,optimize=True)
