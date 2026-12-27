"""Original SimGT signage, pictograms and textured chrome. Uses resvg-py.
All geometry is authored in this file. Rendering at build time keeps icon edges
sharp on Retina while avoiding vector tessellation work in the game loop.
"""
from pathlib import Path
from math import cos,sin,pi
from resvg_py import svg_to_bytes
out=Path(__file__).resolve().parents[1]/'Assets/Resources/Insignia'
out.mkdir(exist_ok=True)
def mark(name,body,size=256,span=64,defs='',fill='#fff',w=0):
    s=f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 {span} {span}"><defs>{defs}</defs><g fill="{fill}" stroke-linecap="round" stroke-linejoin="round">{body}</g></svg>'
    (out/(name+'.png')).write_bytes(svg_to_bytes(svg_string=s))
def line(p,w=3,c='#fff'):return f'<path d="{p}" fill="none" stroke="{c}" stroke-width="{w}"/>'
def block(p,c='#fff'):return f'<path fill="{c}" fill-rule="evenodd" d="{p}"/>'
def ring(x,y,r,w,c='#fff'):return f'<circle cx="{x}" cy="{y}" r="{r}" fill="none" stroke="{c}" stroke-width="{w}"/>'
def dot(x,y,r,c='#fff'):return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{c}"/>'
def arc(x,y,r,a,b,w,c='#fff'):
    p=lambda a:f'{x+r*cos(a):.3f},{y+r*sin(a):.3f}'
    return line('M'+p(a)+f' A{r},{r},0,{int(b-a>pi)},1,'+p(b),w,c)
def rot(shape,a,cx=32,cy=32):return f'<g transform="rotate({a} {cx} {cy})">{shape}</g>'
def metal(id,colors,radial=False):
    typ='radialGradient' if radial else 'linearGradient'
    start='cx="43%" cy="6%" r="91%"' if radial else 'x1="0%" x2="11%" y1="0%" y2="100%"'
    return f'<{typ} id="{id}" {start}>'+''.join(f'<stop offset="{k}%" stop-color="#{c}"/>' for k,c in colors)+f'</{typ}>'

def housing(name,top,side,base,lip):
    defs=metal('rim',[(0,'ffffff'),(7,'f2f5f8'),(33,'b1c0d3'),(50,'4c5260'),(72,'b7c2d1'),(89,'eef3f5'),(100,'a8b5c3')])
    defs+=metal('in',[(0,top),(44,side),(60,base),(100,lip)],True)
    defs+=metal('gleam',[(0,'fbfdff'),(100,'a8c2e3')])
    glass='<path opacity=".102" fill="url(#gleam)" d="M 5,35 A27.1,27.1 0,1,1 58,24 Q30,17 5,35Z"/>'
    mark(name,dot(32,32,31.8,'#1c2635')+dot(32,31.8,31.05,'url(#rim)')+dot(32,31.8,28.96,'#0b1422')+dot(32,31.8,27.8,'url(#in)')+glass+arc(32,31.8,27.2,3.58,5.88,.54,'#a2aebb'),384,defs=defs)
housing('Medal','586f86','29405c','12243c','18354e')
housing('Sapphire','3bccff','127be6','0349b6','0f73c8')
housing('Bronze','f8c964','d08c1e','96500e','c78721')
mark('Halo',ring(32,32,30.5,1.12)+arc(32,32,27.9,3.27,4.22,.68)+arc(32,32,27.9,.06,1.03,.68),384)
mark('Circle',ring(32,32,30.53,1.24),256)
mark('Arrow',block('M10 20 H54 L32 44 Z'))
mark('Spark',block('M32 0L36 26L62 32L36 37L32 64L28 37L0 32L28 26Z'))
mark('Pointer',block('M10 5L57 37L34 39L23 59Z'))
# A waving six-column start flag. This layer is independent of the pole.
def xy(u,v):
    return 10.3+u*43.3+v*.91,12.81+sin(tau*(u-.5))*(2.9+1.06*v)+v*28.1
tau=pi*2
tiles=''
for j in range(4):
    for k in range(6):
        if (j+k)%2:continue
        q=[xy((k+x)/6,(j+y)/4) for x,y in ((0,0),(1,0),(1,1),(0,1))]
        tiles+=block('M'+' L'.join('%g,%g'%v for v in q)+'Z')
contour=line('M10.3 12.8Q20 5.9 32 12.8T53.5 12.8L54.51 41Q45 50 33 41T11.1 41Z',2.14)
mark('Race',rot(tiles+contour+line('M8 9L9 58',4),10))
mark('Cups',line('M18 17H7Q7 37 24 35 M46 17H57Q57 37 40 35',3.8)+
     block('M16 10H48C48 31 45 37 35 41V46Q35 50 45 51L45 55H19V51Q29 50 29 46V41Q16 37 16 10Z M21 15C21 27 24 32 29 34Q25 26 25 15Z'))
front=block('M10 28L14 20Q15 16 19 16H45Q49 16 50 20L54 28L59 27V31L56 34V49H50V45H14V49H8V34L5 31V27Z M15 28H49L45 20H19Z M13 34L23 35L25 39H15Z M51 34L41 35L39 39H49Z M28 39H36V41H28Z')
mark('Dealer',front)
mark('Garage',line('M6 51V21L32 10L58 21V51M13 50V25H51V50',3.6)+line('M15 31H49',2.4))
mark('GarageDoor','<g transform="translate(12,22)scale(.625)">'+front+'</g>')
mark('Works',block('M42 8Q49 6 54 9L44 18L46 25L53 27L61 18C64 31 55 39 43 36L22 56Q15 63 9 56Q3 50 10 43L31 25Q28 13 42 8Z M11 50A4 4 0 1 0 19 50A4 4 0 1 0 11 50Z'))
mark('Photo',block('M5 20H17L21 14H42L46 20H59V50H5Z M32 22A13 13 0 1 0 32 48A13 13 0 1 0 32 22Z M48 24V27H54V24Z')+ring(32,35,8.1,3.8))
mark('Livery',block('M8 8H27V20Q27 24 23 24H12Q8 24 8 20Z M15 27H31V31H39V41H30L26 54H18L21 40H13V36H8V30H15Z')+line('M32 43L34 48',2.6))
mark('Atomise',line('M43 32L56 25M45 36H58M43 40L56 47',2.8))
mark('Archive',ring(32,36,19.6,4.3)+line('M26 7H38M32 8V14M49 19L53 15M50 12L56 18',3.9)+dot(32,36,3))
mark('Hand',line('M32 37L32 21',3.2))
mark('Cog',ring(32,32,18,5)+ring(32,32,7,4)+''.join(rot(line('M32 9V13',6.1),a) for a in range(0,360,45)))
mark('Back',line('M29 14L10 32L29 50M11 32H55',4.3))
mark('Coins',ring(31,34,17,3.4)+arc(38,27,18,3.72,6.93,3.3)+line('M36 28Q26 23 24 34Q25 44 36 41',3))
mark('Grid',''.join(f'<rect x="{x}" y="{y}" width="16" height="16" rx="3"/>' for x in (12,36) for y in (12,36)))
mark('Driver',dot(32,22,10)+block('M11 54Q12 36 32 36Q52 36 53 54Z'))
mark('Power',line('M32 9V32',5)+arc(32,32,20,-1.,4.14,4.7))
mark('Save',line('M11 32L25 45L55 15',5.6))
mark('Lock',block('M14 29H50V54H14Z M32 35A4 4 0 0 0 30 42V48H34V42A4 4 0 0 0 32 35Z')+line('M21 29V22C21 8 43 8 43 22V29',4))
mark('Pin',block('M32 60Q11 39 11 26A21 21 0 1 1 53 26Q53 39 32 60Z M32 16A10 10 0 1 0 32 36A10 10 0 1 0 32 16Z'))
mark('Wheel',ring(32,32,23,3.9)+ring(32,32,14,2.8)+dot(32,32,4.4)+''.join(rot(line('M32 32V18',3.),a) for a in range(0,360,72)))
mark('Trophy',line('M15 13H49Q46 41 32 41Q18 41 15 13ZM15 18H8Q9 34 19 33M49 18H56Q55 34 45 33M32 42V53M21 54H43',3.6))
mark('Clock',ring(32,32,22,3.7)+line('M32 18V33L44 38',3.4))
mark('Plus',line('M32 12V52M12 32H52',4.1))
mark('Minus',line('M12 32H52',4.1))
mark('Camera',line('M14 21L19 14H44L49 21H57V51H7V21ZM51 27H46',3.2)+ring(32,35,10,3.5))
mark('Next',line('M12 32H52M37 18L52 32L37 46',3.5))
mark('Repeat',arc(32,32,22,-.875,4.4,3.8)+block('M30 11L50 4L41 21Z'))
mark('Cloud',line('M17 46C2 46 4 24 18 24C19 5 46 5 47 26C62 26 62 46 47 46H17Z',3.8))
mark('Sun',ring(32,32,12.6,3.6)+''.join(rot(line('M32 7V12',3.8),a) for a in range(0,360,45)))
mark('Moon',block('M51 44Q37 64 17 49Q-1 28 21 11Q29 6 38 10Q22 16 28 34Q35 48 51 44Z'))
for name,j in [('Rain',3),('Storm',5),('Overcast',0)]:
    icon=line('M16 35C2 35 4 17 19 17C24 1 45 6 46 21C60 18 63 35 48 35H16Z',3.6)
    mark(name,icon+''.join(rot(line(f'M{32+(v-(j-1)/2)*8} 41v{16 if j==5 else 10}',3.6),19,32,41) for v in range(j)))
mark('Sunset',arc(32,41,15,pi,tau,3.7)+line('M6 42H58M14 50H50M32 12V17M14 20L18 24M50 20L46 24',3.6))
mark('Wet',block('M32 5Q51 29 51 40A19 19 0 1 1 13 40Q13 29 32 5Z M19 36Q16 50 31 52V48Q21 46 23 36Z'))
mark('Flag',rot(tiles+contour+line('M8 9L9 58',4),10))

# Sloped five-letter wordmark cut from two matching ribbons. Also legible
# on the garage wall, where the mesh sits in front of the walnut slats.
def wide(key,w,h,body,factor=4):
    svg=f'<svg xmlns="http://www.w3.org/2000/svg" width="{w*factor}" height="{h*factor}" viewBox="0 0 {w} {h}"><g fill="#fff">{body}</g></svg>'
    (out/(key+".png")).write_bytes(svg_to_bytes(svg_string=svg))
name=block("M8 0H34V6.2H10C6.8 6.2 6.8 10.7 10 10.7H26C37.7 10.7 37.7 28 26 28H0V21.8H24C27.2 21.8 27.2 17.2 24 17.2H8C-3 17.2-3 0 8 0Z")
name+=block("M38 0H46V28H38ZM50 0H62L70 17.4L78 0H90V28H82V9.7L73.4 28H66.7L58 9.7V28H50Z")
name+=block("M105 0H128V6.2H107Q101.8 6.2 101.8 12V16Q101.8 21.8 107 21.8H120V17H110V11H128V28H105Q93.5 28 93.5 16V12Q93.5 0 105 0Z")
name+=block("M131 0H163V6.2H151V28H143V6.2H131Z")
wide("Logotype",174,30,f'<g transform="translate(10 1) skewX(-17)">{name}</g>')
mark('Orbit',ring(32,32,30.8,.74)+arc(32,32,27.6,-.54,.54,.74)+arc(32,32,27.6,pi-.54,pi+.54,.74),384)
mark('Hair',ring(32,32,30.96,.82),384)
mark('Tick',block('M5 32L11 26L25 40L53 11L59 17L25 52Z'))
mark('Caret',block('M14 17L32 43L50 17L32 25Z'))
mark("Diamond",block("M32 2L62 32L32 62L2 32Z"))
mark("East",line("M7 32H55M37 13L56 32L37 51",3.5))
mark('Daylight',arc(32,32,29.7,.6,3.8,1.9)+dot(53,11,2.4),360)
mark('Cross',line('M15 15L49 49M49 15L15 49',4))
mark('Sweep',arc(32,32,28,3.37,5.88,1.38),384)
mark('Frame',line('M19 9H9V19M45 9H55V19M19 55H9V45M45 55H55V45',3.3)+dot(32,32,4.4))
# Thumbnail highlights are intentionally neutral. The paint code stays visible.
defs='<radialGradient id="sw" cx=".32" cy=".13" r=".83"><stop offset="0" stop-color="white" stop-opacity=".61"/><stop offset=".47" stop-color="white" stop-opacity=".023"/><stop offset=".6" stop-color="#000" stop-opacity=".03"/><stop offset="1" stop-color="#000" stop-opacity=".47"/></radialGradient>'
mark('Finish',dot(32,32,31.96,'url(#sw)')+'<path opacity=".22" d="M5 24Q11 3 37 5Q25 4 16 21Z"/>',256,defs=defs)
# Stylised swatches of the seven paint masks in Coachwork.shader.
for i,p in enumerate([
    'M12 51L52 13',
    'M26 10H31V54H26ZM33 10H38V54H33Z',
    'M11 10H16V54H11ZM48 10H53V54H48Z',
    'M17 10H26V54H17ZM28 10H30V54H28Z',
    'M9 42L55 13V22L9 51ZM9 37L55 8V11L9 40Z',
    'M9 48L32 15L55 48H48L32 25L16 48ZM9 40L32 7L55 40V43L32 10L9 43Z',
    'M9 16H55V22H9ZM9 42H55V48H9Z']):
    mark("Stripes"+str(i),line('M11 10H53Q55 10 55 12V52Q55 54 53 54H11Q9 54 9 52V12Q9 10 11 10Z',1.15)+(block(p) if i else line(p,2)))

# Country markers and the engraved season wreath.
wide('NationAT',54,36,block('M0 0H54V36H0Z','#ed2939')+block('M0 12H54V24H0Z'))
wide('NationDE',54,36,block('M0 0H54V36H0Z','#171719')+block('M0 12H54V36H0Z','#dd0000')+block('M0 24H54V36H0Z','#ffce00'))
wide('NationAE',54,36,block('M0 0H54V36H0Z')+block('M0 0H54V12H0Z','#00843d')+block('M0 24H54V36H0Z','#101116')+block('M0 0H13.5V36H0Z','#ed1c24'))
def star(x,y,r,n=7):
    def xy(i):
        a=pi*i/n
        d=(.477 if i%2 else 1)*r
        return f'{x+d*sin(a):.3f},{y-d*cos(a):.3f}'
    return block('M'+'L'.join(xy(i) for i in range(2*n))+'Z')
aus=block('M0 0H54V36H0Z','#052665')
aus+='<svg x="0" y="0" width="27" height="18" overflow="hidden">'
aus+=line('M0 0L27 18M0 18L27 0',3.6)+line('M0 0L27 18M0 18L27 0',1.5,'#cc1b32')
aus+=line('M13.5 0V18M0 9H27',5.8)+line('M13.5 0V18M0 9H27',3.3,'#cc1b32')+'</svg>'
aus+=star(13.5,27,5.56)+star(40.5,30,2.82)+star(33,15.6,2.86)+star(40.5,6.1,2.88)+star(47.6,13.4,2.77)+star(43.8,20.1,1.64,5)
wide('NationAU',54,36,aus)
wide('NationJP',54,36,block('M0 0H54V36H0Z')+dot(27,18,10.8,'#bc002d'))
stripe=''.join(block(f'M0 {i*36/13}H68v{36/13+.1}H0Z','#b2233b') for i in range(0,13,2))
blue=block('M0 0H29V19.385H0Z','#263966')
stars=''.join(dot((x+1+(j%2)*.5)*4.133,(j+1)*1.94,.664) for j in range(9) for x in range(6-j%2))
wide('NationUS',54,36,block('M0 0H54V36H0Z')+'<g transform="scale(.795 1)">'+stripe+blue+stars+'</g>')
for k,a,b,c in [('BE','161619','fdda27','e52c3c'),('IT','009246','f8f8fb','ce2b37'),('FR','224293','f5f6f7','e62334')]:
    wide('Nation'+k,54,36,''.join(block(f'M{18*j} 0h18v36H{j*18}Z','#'+code) for j,code in enumerate([a,b,c])))
wide('NationGB',54,36,block('M0 0H54V36H0Z','#102457')+line('M0 0L54 36M0 36L54 0',7)+line('M0 0L54 36M0 36L54 0',3,'#d52c31')+line('M27 0V36M0 18H54',12)+line('M27 0V36M0 18H54',7,'#d52c31'))
bronze=metal('brass',[(0,'ffeac2'),(29,'fff3c5'),(51,'b7884a'),(65,'e8bc73'),(77,'fff0bc'),(100,'ab7836')])
motif=''
for k in (-1,1):
    motif+=arc(32,29,25,1.57 if k<0 else -.52,3.66 if k<0 else 1.57,.33,'url(#brass)')
    for i in range(13):
        a=(i*8.81+8)*k
        leaf=block('M32 54Q31 57 25 57Q28 54 32 54 M32 54Q27 54 26 49Q31 50 32 54','url(#brass)')
        motif+=rot(leaf if k>0 else '<g transform="translate(64 0) scale(-1 1)">'+leaf+'</g>',a,32,29)
mark('Wreath',motif,512,defs=bronze)
mark('Laurel',ring(32,32,30.7,.38,'url(#brass)')+ring(32,32,29.3,.17,'url(#brass)')+motif,512,defs=bronze)
mark('Season',block("M16 12H48V19Q47 32 35 37V43Q35 45 41 46V49H23V46Q29 44 29 43V37Q16 32 16 19Z M23 15Q23 28 31 33Q20 31 20 15Z","url(#brass)")+line('M16 16H9Q9 31 22 31M48 16H55Q55 31 42 31',2.77,'url(#brass)')+block('M21 50H43V53H21Z','url(#brass)'),384,defs=bronze)

