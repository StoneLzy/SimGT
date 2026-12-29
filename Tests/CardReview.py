"""Check track photography. Arguments: [source [proof directory [NN,NG,NE]]]."""
import sys, csv, hashlib
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import numpy as np

root=Path(sys.argv[1] if len(sys.argv)>1 else 'Assets/Resources/Travel')
dest=Path(sys.argv[2] if len(sys.argv)>2 else '.work/qa/FrameProof')
dest.mkdir(parents=True,exist_ok=True)
codes='TC LS SZ FJ BH MN SP RB IM YM TK PI DY NN NG NE'.split()
if len(sys.argv)>3:
    selected=sys.argv[3].split(',')
    if len(selected)!=len(set(selected)) or not set(selected)<=set(codes):
        raise SystemExit('Specify unique circuit codes separated by commas.')
    codes=selected
states='Day Cloudy Showers Rain Storm Clearing Dynamic'.split()
times='Dawn Morning Noon Dusk Night'.split()
def key(state,period):
    if state=='Day' and period=='Dusk':
        return 'Sunset'
    return state if period=='Noon' else state+'-'+period
stats={}
seen={}
errors=[]
with (dest/'proof.csv').open('w') as f:
    data=csv.writer(f)
    data.writerow(['image','average','p02','p95','p99','shadow','white'])
    for code in codes:
        for state in states:
            for period in times:
                name=code+'-'+key(state,period)
                path=root/(name+'.jpg')
                if not path.exists():
                    errors.append('missing '+name)
                    continue
                stamp=hashlib.sha256(path.read_bytes()).digest()
                if stamp in seen:
                    errors.append('same bytes '+name+' and '+seen[stamp])
                seen[stamp]=name
                with Image.open(path) as im:
                    if im.width<1500 or im.height*16!=im.width*9:
                        errors.append('size '+name)
                    im.draft('RGB',(200,112))
                    g=np.asarray(im.convert('L'))
                    p02,p95,p99=np.percentile(g,[2,95,99])
                    a=g.mean()
                    low=(g<3).mean()
                    white=(g>=252).mean()
                    stats[name]=a
                    if a<3 or a>235 or p99-p02<7 or white>.26:
                        errors.append('exposure '+name)
                    data.writerow([name]+[round(v,4) for v in (a,p02,p95,p99,low,white)])
for code in codes:
    day,night=code+'-Day',code+'-Day-Night'
    if day in stats and night in stats and stats[day]<=stats[night]:
        errors.append('time '+code)
for label,rows in [('photography',['Day','Sunset','Rain','Day-Night','Storm-Night']),
                   ('weather',['Day-Dawn','Cloudy','Storm','Clearing','Dynamic'])]:
    w,h=240,135
    img=Image.new('RGB',(w*len(rows)+50,len(codes)*(h+3)+32),'#0d1422')
    pen=ImageDraw.Draw(img)
    for i,k in enumerate(rows):
        pen.text((54+i*w,9),k,fill='#dfe4eb')
    for j,code in enumerate(codes):
        y=32+j*(h+3)
        pen.text((12,y+h//2-6),code,fill='#f4f3f2')
        for i,k in enumerate(rows):
            path=root/(code+'-'+k+'.jpg')
            if path.exists():
                with Image.open(path) as pic:
                    pic.draft('RGB',(w,h))
                    img.paste(pic.resize((w-3,h),Image.Resampling.LANCZOS),(i*w+50,y))
    img.save(dest/(label+'.jpg'),quality=92)
print('Verified',len(stats),'views.',len(errors),'issues',errors[:14])
if errors:sys.exit(1)
