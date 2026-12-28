"""Original wheel centres. Millimetres, +X outboard. One profile per
style is shared by the Cycles shop still, showroom mesh and race LODs."""
from geometry import *

# Count, hub half-width, lip half-width, sweep, fork angle, lip inset,
# outer land, convexity, split start, rounding. All lengths in mm.
designs=(
    (5,23,10,0,.163, 3,219,7,.28,3),      # split V
    (6,35,24,0,0,   8,218,5,0,5),          # forged six
    (10,16,10,.23,0, 2,219,3,0,3),         # turbine
    (5,21,14,.14,.26,5,216,6,.08,3),       # twin star
    (12,13,5,0,.225,15,200,3,.21,2),       # laced two-piece
    (8,21,17,0,0,  17,201,10,0,6),         # vintage rounded
    (5,32,43,0,0,   6,219,7,0,7),          # broad five
    (15,11,8,0,0,  9,213,6,0,2),           # gravel
    (16,16,14,0,0, 6,212,6,0,2),           # brake duct
    (3,52,60,.12,0, 14,204,6,0,9),         # trefoil
    (7,23,15,-.144,0,2,219,4,0,4),         # blade
    (6,15,9,0,.115,6,216,4,.44,3),         # split six
    (10,22,35,.48,0,1,216,3,0,2),         # directional aero
    (9,16,8,-.043,0,3,217,2,0,2))          # endurance

def forge(m,style,level=0,hardware=None,bolts=False):
    n,root,tip,sweep,fork,inset,end,rise,separate,b=designs[style]
    steel=m if hardware is None else hardware
    face=0xd9dce0; web=0x929aa1; polished=0xf4f6f8
    shadow=0x40464a; cap=0x292d30
    coarse=level==2; full=level==0
    # Barrel with a rolled bead. Keep the same silhouette even in mirrors.
    seg=(72,48,28)[level]
    def lathe(part,profile,c,s=seg):
        part.lathe(O,X,[(z*.001,r*.001) for z,r in profile],c,s)
    lathe(m,[(-106,218),(-104,232),(102,232),(118,239),(123,235),(123,225),
             (116,218),(99,217),(-104,216),(-106,218)] if full else
             [(-106,218),(-104,232),(118,238),(123,225),(114,217),(-106,218)],face)
    if end<215:
        lathe(steel,[(101,218),(114,220),(119,218),(119-inset*.5,211),
                    (117-inset,end-3),(91,end-3),(91,218)],polished)
    if full:
        lathe(steel,[(119,239),(123.5,235),(123.5,232)],polished)
    lathe(m,[(56,.01),(56,58),(65,72),(88,72),(99,62),(101,40),(103,25),(103,.01)],face,(44,25,14)[level])
    def point(a,r,x):
        return (X*x+(Y*sin(a)+Z*cos(a))*r)*.001
    def fastener(a,r,x,diam=6):
        p=point(a,r,x)
        steel.cyl(p,p+X*.003,.001*diam,shadow,8)
        steel.cyl(p+X*.003,p+X*.006,.00067*diam,polished,6)
    if full and end<210 and style!=5:
        for j in range(n*(4 if n>=6 else 10)):
            fastener(j*2*pi/(n*(4 if n>=6 else 10)),(end+215)*.5,120-inset*.49,3.45)
    if style==8:
        # Vent holes between radial ribs. No opaque disc covering the vents.
        lathe(m,[(80,144),(97,144),(106,131),(108,67),(98,55),(88,56),(80,144)],face)
        lathe(steel,[(111,220),(118,218),(119,196),(112,186),(103,190),(93,216)],polished)
        if full:
            lathe(steel,[(106,133),(107.5,131),(108.2,128)],shadow)
            lathe(steel,[(108.3,78),(109,74),(108.4,71)],polished)
    if style==7:
        lathe(m,[(97,216),(112,216),(116,206),(112,200),(99,200)],face)
    if full or not coarse:
        lathe(steel,[(102,31),(106,30),(108,28),(108,.01)],cap,28 if full else 14)
        lathe(steel,[(105,31),(108.6,30),(108.6,26),(108.1,25)],polished,28 if full else 14)
        if full:
            # Inset pair of machined chevrons
            for y in (-7,5):
                steel.plane(X*.1088+Y*(y*.001),Y*.007,Z*.023+Y*.011,polished)
    if bolts:
        for k in range(5):fastener(k*2*pi/5,51,101,9)
    for k in range(n):
        ang=(k+.5)*2*pi/n
        # Forked spokes have a shared root and two swept branches.
        for branch in ((-1,1) if fork else (0,)):
            rows=[]
            for t in seq(0,1,(8 if n<=9 else 6,4,2)[level]):
                r=mix(58 if style!=8 else 135,end+2,t)
                u=smoothstep((t-separate)/(1-separate))
                s=ang+branch*(.032+fork*u)+sweep*(t*t if style not in (12,10) else (1.6*t-.6*t*t))
                mid=sin(pi*t)
                w=mix(root,tip,t)
                if style in (1,6,9):w-=.17*root*mid
                if style in (4,7,13):w-=.23*root*mid
                if style==5:w+=4.5*mid
                p=point(s,r,93+(22-inset)*t+rise*mid)
                tangent=Y*cos(s)-Z*sin(s)
                bevel=min(.44,b/w)
                depth=min(22,10+12*t)
                # Along the spoke, banked blades have different approach and exit faces.
                lean=4*mid if style==2 else 11*mid if style==12 else -5*mid if style==10 else 0
                if coarse:profile=[(-1,-10),(-1,1),(1,1),(1,-10)]
                elif style==5 and full:
                    profile=[(cos(j*pi/6),-5+11*sin(j*pi/6)) for j in range(12)]
                    profile.reverse()
                else:
                    profile=[(-1,-depth),(-1,-b*.75),(-1+bevel,3),(1-bevel,3),(1,-b*.75),(1,-depth)]
                    if full and style in (1,6,9,10,11):
                        profile[3:3]=[(-.46,3),(-.35,.1),(.35,.1),(.46,3)]
                    elif full and style in (3,4,12):profile.insert(3,(0,6))
                rows.append([p+(tangent*(f*w)+X*(z+lean*f))*.001 for f,z in profile])
            # tangent x radial = +X. Front and back faces are joined.
            m.grid(rows,lambda j,i:web if i==0 or i==len(rows[j])-1 else face,loop=True)
