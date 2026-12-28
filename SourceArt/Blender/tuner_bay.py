"""Purpose-built after-hours tuning showroom. All measurements in metres.
Use .work/py SourceArt/Blender/tuner_bay.py [--out stage]."""
from pathlib import Path
import sys,argparse
from math import sin,cos,pi,tau
sys.path[:0]=['SourceArt/Blender','SourceArt']
import geometry as G
from geometry import reset,save,Part,X,Y,Z,O
from pitkit import Local,stock,trolley
from wordmark import wordmark

charcoal=0x21262b;ink=0x14171c;gun=0x424853;titan=0x868f93
black=0x0d1217;alum=0xb6bdbe;ivory=0xedece3;amber=0xffb34d
red=0xb32c24;blue=0x244778
def shop():
    reset()
    floor=Part('Honed service floor','Floor','Shell')
    ribs=Part('Black zinc structure','Studio','Shell')
    panes=Part('Smoked clerestories','StudioGlass','Shell')
    metals=Part('Anodised hardware','Brushed','Fixtures')
    panels=Part('Paint correction lights','StudioLight','Lighting')
    neon=Part('Inspection task lights','Tube','Lighting')
    machines=Part('Dyno service','Studio','Equipment')
    detail=Part('Tyres and wheel rack','Studio','Equipment')
    materials=Part('Rack metal','Brushed','Equipment')
    faces=Part('Nameboards','Studio','Marks')
    lit=Part('Breakout displays','Display','Instruments')
    floor.plane(O,X*43,Y*42,0xbcbfbc)
    ribs.box((0,0,6.6),(24,24,.28),0x25282d)
    # Overheads coincide with the six actual surface illuminants and the
    # four longitudinal soft strips in the metallic paint environment.
    for h,x,w in ((5.04,-1.72,1.09),(5.051,-.47,.552),(5.04,1.384,1.291)):
        for y in (-2.09,2.09):
            metals.box((x,y,h+.048),(w+.093,4.14,.132),ink)
            panels.box((x,y,h-.038),(w,4.072,.041),0xfff9ed)
            for b in (-1,1):
                for c in (-1,1):
                    m=(x+c*w*.47,y+b*1.876)
                    metals.cyl((*m,h+.094),(*m,6.28),.014,gun,6)
    for y in [-8.79,-5.941,5.941,8.79]:
        ribs.box((0,y,4.987),(18.02,.807,.136),charcoal)
        panels.box((0,y,4.913),(17.858,.711,.034),0xe0e5ed)
    for x in (-7.6,-4.2,0,4.2,7.6):
        for h in (5.796,6.32):
            ribs.box((x,0,h),(.123,20,.13),gun)
        for j in range(-9,9):
            k=j%2
            ribs.beam((x,j,5.84+.431*k),(x,j+1,6.271-.431*k),.076,.067,charcoal)
    # Half-height paint booths, dark folded steel, and a continuous work
    # light. Keep the architectural bands below the car's roof highlights.
    for side in (-1,1):
        for f in (Local((0,8.73*side,0),-side*Y),Local((8.6*side,0,0),-side*X)):
            B=lambda m,x,d,z,w,b,h,c:f.box(m,x,d,z,w,b,h,c,.07)
            B(ribs,0,0,3.15,17.55,.24,6.81,charcoal)
            B(ribs,0,.125,.59,17.56,.076,1.19,gun)
            for j in range(-52,53):
                B(ribs,j*.164,.164,2.67,.068,.089,3.03,0x32363b)
            for h in (.087,1.139,3.94,5.746):
                B(ribs,0,.205,h,17.49,.167,.081,0x10141a)
            for j in range(-8,9):
                B(panes,j*1.009,.168,4.835,.971,.053,1.557,0x555e6b if j%4 else 0x46505c)
                B(ribs,j*1.009,.218,4.864,.983,.09,.054,0x1e2935)
            for j in (-8.1,-4.05,0,4.05,8.1):
                B(ribs,j,.284,2.961,.214,.274,5.938,ink)
                B(metals,j,.437,2.86,.319,.067,5.711,0x34383e)
                B(metals,j,.437,.23,.427,.159,.45,0x1c2126)
            B(ribs,0,.479,3.42,17,.086,.292,black)
            B(faces,0,.531,3.418,16.98,.016,.067,0xe4973c)
            B(metals,0,.493,3.187,16.98,.091,.08,titan)
            for j in (-6.075,-2.025,2.025,6.075):
                B(neon,j,.535,3.171,3.826,.038,.044,0xf9edcd)
            for j in (-8,-4,4,8):
                B(faces,j,.49,.73,.303,.019,.233,0xffb744)
    # Machined wheel display. Deep barrels, machined flanges, contrasting
    # spokes, hub recesses and lug holes silhouette differently under light.
    def wheel(f,x,h,style):
        c=f(x,.816,h)
        col=(0x947049,0x565c64,0xb6b6b2,0x504e4c,0x8a8d8e,0x78573b)[style%6]
        materials.lathe(c,f.f,[(-.113,.202),(-.109,.239),(-.105,.25),(.101,.25),(.123,.258),(.123,.239),(.094,.229),(-.113,.216)],col,36)
        materials.lathe(c,f.f,[(.125,.257),(.128,.251),(.128,.241)],alum,36)
        count=(6,10,5,8,7,12)[style%6]
        for j in range(count):
            u=j*tau/count
            radial=f.r*cos(u)+Z*sin(u)
            tangent=Z*cos(u)-f.r*sin(u)
            for s in ((-1,1) if style%6 in (2,4) else (0,)):
                a=c+radial*.049+f.f*.036
                b=c+radial*.158+f.f*.098+tangent*.014*s
                e=c+radial*.231+f.f*.101+tangent*.049*s
                w=.031 if count<=6 and not s else .019
                materials.beam(a,b,w,.035,col);materials.beam(b,e,w*.86,.027,col)
        materials.cyl(c+f.f*.002,c+f.f*.058,.065,col,24)
        materials.cyl(c+f.f*.058,c+f.f*.065,.026,ink,18)
        for j in range(5):
            u=j*tau/5
            a=c+(f.r*cos(u)+Z*sin(u))*.045
            detail.cyl(a+f.f*.058,a+f.f*.062,.008,black,7)
    for s in (-1,1):
        f=Local((s*8.6,0,0),-s*X)
        f.box(ribs,0,.518,1.699,6.715,.089,2.777,0x1a1e23)
        for x in (-3.41,-1.13,1.13,3.41):
            f.box(metals,x,.739,1.563,.088,.592,3.107,0x23292e)
        for h in (.469,1.166,1.865,2.563):
            f.box(metals,0,.757,h,6.892,.524,.044,gun)
            f.box(neon,0,.923,h-.036,6.714,.06,.019,0xe6dac4)
        for row in range(3):
            for j in range(9):
                wheel(f,(j-4)*.743,.755+row*.697,(row*3+j//3+int(s>0))%6)
        f.box(ribs,0,.768,2.836,6.796,.462,.501,0x10141c)
        faces.label('F O R G E D    W H E E L S',f(0,1.011,2.829),-f.r*3.192,Z*.154,ivory)
        for x in (-5.77,5.77):
            f.box(ribs,x,.57,1.49,2.89,.263,2.868,ink)
            for j in range(20):
                f.box(metals,x,.716,.17+j*.13,2.849,.072,.115,gun)
            for j in range(4):
                width=.431
                d=x+(j-1.5)*width
                if x>0:
                    # Cut and polished twin exhausts and rolled tail tips.
                    a=f(d,.966,.97)
                    materials.cyl(a,a+Z*1.054,.067,titan,16)
                    materials.cyl(a+Z*.32,a+Z*.839,.144,alum,18)
                    materials.pipe([a+Z*1.05,a+Z*1.14+f.f*.08,a+Z*1.164+f.f*.202],.066,titan,14)
                    m=a+Z*1.164+f.f*.203
                    materials.lathe(m,f.f,[(0,.074),(.111,.081),(.122,.076),(.114,.068)],alum,20)
                    detail.cyl(m+f.f*.111,m+f.f*.115,.068,black,18)
                else:
                    # Adjustable spring and damper sets.
                    a=f(d,.977,1.081)
                    materials.cyl(a,a+Z*.789,.044,alum,14)
                    machines.cyl(a,a+Z*.396,.068,red,14)
                    detail.pipe([a+Z*(.294+t*.45)+.102*(f.r*cos(12*pi*t)+f.f*sin(12*pi*t)) for t in [q/96 for q in range(97)]],.017,amber,6)
                    for dz in (.289,.755):materials.cyl(a+Z*dz,a+Z*(dz+.032),.132,gun,18)
            stock(detail,f,x-.665,1.629,0,2,3,1)
            stock(detail,f,x+.135,1.746,0,2,2,1)
    # Twin cells. A service wall on one side, a shutter and a lift on the
    # other. The centre of the showroom and the full orbit stay clear.
    f=Local((0,-8.73,0),Y)
    f.box(ribs,1.27,.628,2.216,9.7,.272,1.785,0x181d22)
    wordmark(faces,f(2.09,.818,2.429),-f.r*3.29,Z,0xf6f3e9)
    faces.label('P E R F O R M A N C E',f(2.115,.817,1.866),-f.r*3.05,Z*.143,0xfbb853)
    f.box(faces,-.176,.813,2.302,.011,.031,.902,0x91877e)
    faces.label('02',f(-1.45,.818,2.31),-f.r*1.363,Z*.759,0xdcdcd4,True)
    f.box(neon,1.29,.813,1.522,9.653,.038,.029,0xd49b53)
    for j in range(8):
        x=-2.83+j*1.186
        f.box(machines,x,1.014,.512,1.175,.86,.951,red if j in (0,1,5,6) else 0x323940)
        for h in (.28,.556,.767,.881):
            f.box(machines,x,1.451,h,1.128,.016,.048,ink)
            f.box(metals,x,1.467,h+.017,1.018,.027,.018,alum)
        f.box(metals,x,1.061,1.017,1.183,1.018,.072,0x8a8b89)
        if j in (1,6):
            for q in range(5):
                p=f(x-.326+.133*q,1.05,1.058)
                machines.cyl(p,p+Z*.222,.048,ink,12)
                machines.cyl(p+Z*.07,p+Z*.178,.049,amber,12)
                materials.cyl(p+Z*.22,p+Z*.247,.023,gun,10)
        if j in (0,7):
            f.box(machines,x,1.213,1.417,.812,.065,.506,ink)
            f.box(lit,x,1.248,1.417,.779,.009,.471,0x264550)
            for q in range(9):
                f.box(lit,x-.292+.071*q,1.255,1.335+q*.015,.043,.007,.036+.217*(q%4)*.25,0x67cece if q<6 else amber)
            f.box(metals,x,1.198,1.147,.051,.052,.194,gun)
            f.box(metals,x,1.198,1.073,.31,.211,.03,gun)
    # Lightweight rolling door with a band of smoked windows.
    for f,centre,w,height in [(f,-5.63,3.95,3.084),(Local((0,8.73,0),-Y),0,7.3,4.27)]:
        f.box(ribs,centre,.691,height*.5,w+.36,.139,height,ink)
        for j in range(26):
            dz=(height-.1)/26
            f.box(metals,centre,.782,(j+.5)*dz,w,.106,dz-.008,0x474d52)
        for i in range(4):
            x=centre+(i-1.5)*w*.226
            f.box(metals,x,.851,1.68,w*.212,.09,.39,ink)
            f.box(panes,x,.904,1.68,w*.203,.021,.31,0x718184)
        for j in (-1,1):
            x=centre+j*(w*.5+.071)
            f.box(metals,x,.819,height*.5,.169,.238,height,gun)
            f.box(neon,x,.943,height*.5,.039,.038,height*.923,0xe7eedc)
        f.box(ribs,centre,.837,height-.06,w+.49,.432,.28,0x10151c)
        f.box(faces,centre,.923,.11,w,.024,.039,amber)
    # Hydraulic two-post service lift, lift pads, arms & hoses. Located off
    # the viewing plinth. Sockets, control box and tyres give a human scale.
    f=Local((0,8.73,0),-Y)
    for s in (-1,1):
        p=2.23*s
        f.box(metals,p,2.406,.069,.681,.691,.133,gun)
        f.box(machines,p,2.406,2.036,.406,.412,4.062,blue)
        f.box(metals,p-.184*s,2.406,2.016,.055,.298,3.945,charcoal)
        f.box(machines,p,2.64,1.339,.286,.142,.453,gun)
        for b in (-1,0,1):
            machines.cyl(f(p+.069*b,2.71,1.417),f(p+.069*b,2.746,1.417),.026,(amber,red,alum)[b+1],10)
        for d in (-1,1):
            a=f(p-.18*s,2.406+.12*d,.163)
            b=f(p-1.02*s,2.406+1.25*d,.163)
            machines.beam(a,b,.14,.109,0xe99126)
            machines.cyl(b,b+Z*.083,.096,ink,16)
        machines.pipe([f(p+.215*s,2.43,z) for z in (1.512,3.813)]+[f(p,2.436,4.227),f(.176*s,2.436,4.227)],.032,black,7)
        for j in (0,1):
            stock(detail,f,s*(4.06+j*.758),1.668,0,0,3+j,1)
        trolley(machines,f,s*5.311,3.416,0,s,red,1)
        trolley(machines,Local((0,-8.73,0),Y),s*4.186,2.821,0,-s,0x9a2222,1)
    f.box(machines,0,2.406,4.081,4.939,.426,.271,blue)
    f.box(neon,0,2.597,3.925,3.972,.107,.056,ivory)
    faces.label('S E R V I C E',f(0,2.63,4.081),-f.r*1.218,Z*.121,ivory)
    # Embedded drains with slotted castings outside the safety guides,
    # alignment chevrons at each corner and narrow pit-yellow paint strips.
    for s in (-1,1):
        ribs.box((s*4.771,0,.005),(.227,13.74,.009),0x12151a)
        for j in range(-103,104):
            metals.box((s*4.771,.066*j,.012),(.201,.031,.006),0x5f6569)
        faces.box((s*2.374,0,.003),(.046,6.84,.005),0xc89955)
        for edge in (-1,1):
            faces.box((s*2.038,edge*3.393,.003),(.632,.051,.005),0xc89955)
            for j in range(6):
                y=edge*(2.811+.102*j)
                faces.box((s*2.259,y,.004),(.093 if not j%5 else .161,.018,.006),0xd6d4c5)
    for part in (floor,ribs,panes,metals,panels,neon,machines,detail,materials,faces,lit):part.bake()
    save('TunerBay',(0,0,1.1),18)

if __name__=='__main__':
    arg=argparse.ArgumentParser()
    arg.add_argument('--out',type=Path)
    dst=arg.parse_args().out
    if dst:
        dst.mkdir(exist_ok=True,parents=True)
        G.DEST=G.SOURCE=dst.resolve()
    shop()
