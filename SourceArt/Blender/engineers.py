"""The pit wall is close enough to see the back and sides of a person.
Build a standing, radio-equipped garage team directly in the circuit scene.
All dimensions in metres. +Y locally points into the garage.
"""
from geometry import *
from random import Random
ink,carbon=0x1b1f25,0x33383d
white,steel=0xe8e8e3,0x949b9d
colours=[0xa42126,0x293844,0x2f527d,0x51585f,0x252833,0x4d555e,0x282c32,0x183d45]
low=[0x212531,0x202733,0x30333a,0x272833]
def bellows(m,p,q,r,toneA,toneB,leg=False):
    d=q-p;a,b,c=basis(d)
    cross=[a*cos(u)-c*sin(u) for u in np.linspace(0,2*pi,8,endpoint=False)]
    sizes=[(-.067,.62),(.04,1.),(.16,1.045),(.38,.95),(.59,.88),(.62,.919),(.724,.833),(.847,.828),(.872,.901),(.966,.767),(1.058,.415)]
    if not leg:sizes=[(-.176,.338),(-.088,.823),(.057,1.),(.246,.961),(.301,.925),(.363,.938),(.68,.847),(.761,.893),(.848,.819),(1.,.749),(1.11,.437),(1.119,.01)]
    m.grid([[p+d*z+x*scale*r for x in cross] for z,scale in sizes],
        lambda i,j:tone(toneB if i in ((6,) if leg else (4,5)) else toneA,.85 if i in (3,7) else 1),loop=True)
def marshal(m,p,across,key,team,position=0,official=False):
    rng=Random(50819+key*76)
    shirt=colours[team%len(colours)]
    trousers=low[team%len(low)]
    stripe=(0xe8e9e9,0xc5402d,0xeba81b,0xcbcfcf)[team%4]
    if official:shirt=trousers=0xcb481a;stripe=white
    speed=rng.uniform(.938,1.05)
    angle=rng.uniform(-.31,.31)+position
    width=rng.uniform(.935,1.037)
    u=norm(across);v=Z.cross(u)
    X1=norm(u*cos(angle)+v*sin(angle));Y1=Z.cross(X1)
    axes=X1,Y1,Z
    x=X1*width;y=Y1*speed;z=Z*speed
    def pt(a,b,c):return p+x*a+y*b+z*c
    def oval(q,s,c,N=9):m.oval(q,axes,s,c,N,N//2)
    def block(q,s,c):m.box(q,s,c,axes,.14)
    lean=rng.uniform(-.043,.051);rake=rng.uniform(-.071,.015)
    hip=pt(0,0,.909)
    oval(hip,(.363,.262,.287),trousers)
    # Tailored overalls. One foot generally rests slightly forward or out.
    for sign in [-1,1]:
        foot=pt(sign*rng.uniform(.121,.211),rng.uniform(-.136,.129),.083)
        knee=hip.lerp(foot,.496)-y*rng.uniform(.02,.09)+x*sign*.044
        thigh=hip+x*(.092*sign)
        bellows(m,thigh,knee,.106,trousers,trousers,True)
        bellows(m,knee,foot,.082,trousers,carbon,True)
        oval(foot-y*.044,(.131,.285,.134),ink)
        block(foot-y*.042-z*.051,(.116,.248,.037),0x16181d)
        block(foot-y*.092+z*.051,(.078,.024,.023),stripe)
        m.pipe([thigh+x*.097*sign,knee+x*.082*sign,foot+x*.066*sign],.0068,shirt,4)
    pose=key%5
    apronCos=[(cos(a),sin(a)) for a in np.linspace(0,2*pi,14,endpoint=False)]
    shoulder=pt(lean,rake,1.392)
    line=shoulder-hip
    section=[(.0,.155,.121),(.08,.169,.119),(.11,.169,.121),(.14,.181,.131),(.23,.174,.126),(.246,.165,.122),(.27,.175,.126),(.46,.172,.125),(.7,.195,.135),(.74,.195,.136),(.8,.201,.135),(.96,.213,.117),(1.05,.166,.089),(1.092,.072,.068)]
    def trim(i,j):
        if i in (1,2):return ink
        if i in (8,):return stripe
        if i in (10,11) or j in (0,6,7,13):return carbon if team%2 else trousers
        return tone(shirt,.901 if i in (4,5) else 1.)
    m.grid([[hip+line*f+a*x*w+b*y*d for a,b in apronCos] for f,w,d in section],trim,loop=True)
    # Zipper, lanyard, laminated pass, belt-mounted radio and earpiece.
    m.beam(hip-y*.119+z*.054,shoulder-y*.121,.011,.013,ink)
    anchor=shoulder-y*.147-z*.214
    for s in [-1,1]:
        m.beam(shoulder-y*.111+x*.071*s,anchor,.011,.009,0xb21b1e)
    block(anchor,(.081,.008,.116),white)
    block(anchor-y*.006+z*.016,(.072,.004,.042),0x496686)
    block(hip+x*.163+y*.033+z*.097,(.071,.071,.132),ink)
    m.cyl(hip+x*.166+y*.038+z*.145,hip+x*.175+y*.037+z*.26,.006,carbon,5)
    m.cyl(shoulder-z*.063,shoulder+z*.103,.082,ink,9,.069)
    head=shoulder+z*.192-y*.063+x*lean*.55
    # Tinted face shield and fire-resistant hood. The helmet and radio set
    # read from the sides and back even against a dark garage.
    look=rng.uniform(-.42,.42)
    hx=X1*cos(look)+Y1*sin(look);hy=Z.cross(hx)
    nod=-.313 if pose in (0,1) else rng.uniform(-.142,.061)
    hz=Z*cos(nod)-hy*sin(nod);hy=hz.cross(hx)
    helmet=(hx,hy,hz)
    paint=white if team%3 else 0xb8c7c9
    m.oval(head,helmet,(.251,.284,.288),paint,15,9)
    m.oval(head-hy*.06-hz*.06,helmet,(.236,.196,.136),paint,12,7)
    def hat(xa,ya,za):return head+hx*xa+hy*ya+hz*za
    m.grid([[hat(.122*sin(a),-.141*cos(a)-.014,h+.014*(1-cos(a))) for a in seq(-1.331,1.331,14)] for h in (-.046,-.041,-.008,.021,.034,.043)],
        lambda i,j:[ink,0x16222c,0x45556a,0x243641,ink,shirt][i],hint=-hy)
    for s in [-1,1]:
        m.cyl(hat(s*.116,0,.002),hat(s*.136,0,.002),.044,ink,10,.037)
        m.cyl(hat(s*.136,0,.002),hat(s*.139,0,.002),.029,stripe,10)
        m.pipe([hat(.06*s,-.107,.069),hat(.06*s,-.012,.128),hat(.061*s,.089,.089)],.0074,shirt,5)
    m.box(hat(0,-.157,-.074),(.046,.015,.019),ink,helmet)
    m.pipe([hat(.14,0,0),hat(.138,-.136,-.035),hat(.075,-.162,-.067)],.005,carbon,5)
    if pose in (0,1):
        block(shoulder-y*.325-z*.189,(.304,.022,.211),ink)
        block(shoulder-y*.34-z*.189,(.25,.006,.164),0x38444f)
    for j,s in enumerate([-1,1]):
        joint=shoulder+x*(.19*s)
        elbow=joint-z*.282+x*.047*s+y*.034
        if pose in (0,1):
            end=shoulder-y*.309+x*.141*s-z*.216
            elbow-=y*.076
        elif pose==2:
            end=shoulder-y*(.213+.048*j)-z*(.236-.088*j)-x*.126*s
            elbow-=y*.116
        elif pose==3 and s==1:
            end=head+x*.144-y*.026
            elbow=shoulder+x*.334-y*.219-z*.066
        elif pose==4:
            end=hip+x*.162*s+z*.061-y*.054
            elbow+=x*.088*s+y*.081
        else:end=hip+x*.201*s-z*.106-y*.037
        bellows(m,joint,elbow,.084,shirt,stripe)
        bellows(m,elbow,end,.07,trousers,shirt)
        oval(end,(.097,.103,.117),ink,8)
        oval(end-y*.034+z*.023,(.074,.066,.063),carbon,7)
