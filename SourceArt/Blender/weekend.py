"""Circuit architecture, grandstands, trees, pit lane and race-weekend furniture.
Run with Blender Python, e.g. python SourceArt/Blender/weekend.py TC LS.
"""
from pitkit import *
from engineers import marshal
from shapely.geometry import Polygon,Point
from shapely import contains_xy
from scipy.interpolate import CubicSpline
import json

def card(m,p,horizontal,vertical,uv,c):
    a,b,u,v=uv
    m.plane(p,horizontal,vertical,c,[(a,b),(u,b),(u,v),(a,v)])

class Venue(Weekend):
 def footprint(self,l,x,y,width,depth,clearance=1):
    q=l(x,y)
    a=l.r*(width*.5+clearance);b=l.f*(depth*.5+clearance)
    self.footprints.append(Polygon([v[:2] for v in (q-a-b,q+a-b,q+a+b,q-a+b)]))
 def person(self,m,base,across,kind=0,value=1):
    rng=self.rng;h=rng.uniform(.92,1.08)
    u=rng.randrange(16)/16;v=(rng.randrange(2) if kind==0 else 2 if kind==1 else 3)/4
    # Gentle three-quarter view makes the rows readable on approach.
    axis=norm(across)
    axis=norm(axis+axis.cross(Z)*rng.uniform(-.437,.437))
    card(m,base+Z*(1.03*h),axis*(1.03*h),Z*(2.06*h),(u+.0007,v+.001,u+1/16-.0007,v+.249),tone(white,value))
 def stand(self,s,a,span,rows,roof=False,first=1.24,alignment=None):
    rng=self.rng;tc=self.tc;side=1 if a>0 else -1
    m=self.part('Grandstand '+str(s),'World','Seating')
    fans=self.part('Spectators','Crowd','Seating')
    l=self.frame(s,a) if alignment is None else alignment
    slope=.385 if tc else .347;stride=.771
    back=side*rows*stride
    self.footprint(l,back*.5,0,abs(back),span)
    end=span*.5
    floor=first+rows*slope
    # Long galvanized steel stringers, cross bracing and columns.
    for y in seq(-end+.169,end-.169,max(3,round(span/3.4))):
        l.beam(m,(0,y,first+.059),(back,y,floor+.059),.197,.219,slate)
        for t in [.04,.459,.935]:
            h=first+t*rows*slope
            l.box(m,back*t,y,h*.5-1.05,.155,.167,h+1.97,grey)
            l.box(m,back*t,y,-.146,.418,.389,.84,slate)
            if t>.1:
                l.beam(m,(back*t,y,h-.36),(back*(t-.363),y,-.341),.093,.093,0x59636e)
                l.beam(m,(back*(t-.363),y,h-1.173),(back*t,y,-.141),.093,.093,0x59636e)
        if roof:
            for t in [.162,.941]:
                h0=first+t*rows*slope
                top=floor+3.5+(1-t)*.75
                l.box(m,t*back,y,(top+h0)*.5,.134,.13,top-h0,ivory)
            for dz in [0,-.51]:
                l.beam(m,(-side*.89,y,floor+4.38+dz),(back+side*.68,y,floor+3.49+dz),.124,.128,steel)
            for j in range(rows):
                t0=j/rows;t1=(j+1)/rows
                l.beam(m,(back*t0,y,floor+4.3-.77*t0-.51*(j%2)),(back*t1,y,floor+4.3-.77*t1-.51*(1-j%2)),.064,.064,steel)
    if roof:
        l.beam(m,(-side*.99,0,floor+4.44),(back+side*.86,0,floor+3.55),span+1.53,.161,ivory)
        l.box(m,-side*.911,0,floor+4.1,.109,span+1.51,.696,0x305977)
        for j in range(2):
            l.box(m,-side*.981,0,floor+4.2-j*.27,.058,span+1.583,.066,ivory)
        for k in seq(.1,.97,7):l.box(m,back*k,0,floor+4.246-.774*k,.132,span+.49,.11,grey)
    stairs=seq(-end+.67,end-.67,max(1,round(span/11.64)))
    for row in range(rows):
        x=side*stride*row;z=first+slope*row
        l.box(m,x+side*stride*.5,0,z+.013,stride+.015,span,.124,0x818487)
        l.box(m,x+side*.032,0,z-slope*.436,.08,span,slope,0x616365)
        for j,(lo,hi) in enumerate(zip(stairs,stairs[1:])):
            w=hi-lo-1.04;cy=(lo+hi)*.5
            l.box(m,x+side*.563,cy,z+.256,.106,w,.361,slate)
            col=([0x277e9e,0x23669b,0x417187,0xc1c3b8][(j+row//4)%4] if tc else 0xb1b4b4)
            l.box(m,x+side*.537,cy,z+.44,.37,w,.081,col)
            if tc:l.box(m,x+side*.73,cy,z+.55,.058,w,.247,col)
            density=rng.uniform(.59,.94) if roof else rng.uniform(.48,.91)
            for y in seq(lo+.83,hi-.83,max(1,round(w/.54)-1)):
                if rng.random()>density:continue
                base=l(x+side*.47,y+rng.uniform(-.065,.065),z+.073)
                self.person(fans,base,-side*l.f,0,.655+.22*row/rows if roof else rng.uniform(.81,1.07))
        for y in stairs:
            l.box(m,x+side*.542,y,z+.137,.37,1.044,.167,0xbab8b0)
            l.box(m,x+side*.369,y,z+.216,.069,1.041,.034,yellow)
    # Guard rails, stairs, aisle signs and aluminium kick boards.
    for x,h in [(0,first),(back,floor)]:
        for dz in [.313,.787,1.103]:l.box(m,x,0,h+dz,.047,span,.058,steel)
        for y in seq(-end,end,round(span/1.72)):l.box(m,x,y,h+.541,.059,.059,1.138,steel)
    for y in stairs:
        for k in [0,.946]:
            l.beam(m,(0,y,first+k),(back,y,floor+k),.047,.049,ivory)
        for t in seq(.019,.99,max(3,rows//4)):
            l.box(m,back*t,y,first+t*(floor-first)+.452,.048,.05,1.058,ivory)
    if span>30:
        for j,y in enumerate(seq(-end+5.59,end-5.59,max(1,int(span/11)-1))):
            title,bg,fg=logos[(j+int(s))%len(logos)]
            l.panel(m,-side*.074,y,first+.057,-side,9.105,.883,title,bg,fg)
    m.bake();fans.bake()
 def stands(self):
    if self.tc:
        self.stand(1,-16.1,34,15,True,1.35)
        self.stand(59,-17.44,50.8,9,False,1.14)
        self.stand(647,22.85,32,8,False,.92)
        self.stand(841,-17.7,32,11,False,.93)
        self.stand(891,32.7,28,9,False,1.23)
        self.stand(1819,-32.01,45,10,False,.96)
    else:
        for s,a,w in [(-184,19.26,34),(-130,19.81,65),(-81,21.26,26),(-56,20.187,19)]:
            self.stand(s,a,w,18,False,1.49)
        self.stand(1103,-46.67,65,21,False,1.97)
        self.stand(1171,-37.83,63,18,False,1.31)
 def pitrow(self,begin,end,n,bay,front,deck,first):
    m=self.part('Service bays','World','Pit lane')
    lights=self.part('Workbench strips','Light','Pit lane')
    fans=self.part('Garage staff','Crowd','Pit lane')
    g=self.part('Suites','Window','Pit lane')
    rng=self.rng;tc=self.tc;k=self.pitSide
    engineers=None;step=(end-begin)/n
    for i in range(n):
        s=begin+(i+.5)*step
        f=self.frame(s,front*k)
        self.footprint(f,k*bay*.5,0,bay,step)
        def box(x,y,z,w,d,h,col,shade=.27):
            f.box(m,x*k,y,z,w,d,h,col,shade)
        # Each bay follows the local pitch rather than hanging off the apron.
        roof=3.68 if tc else 4.09
        box(bay*.5,0,-.345,bay+.11,step+.166,.679,0x777b7e)
        box(bay,0,roof*.49,.185,step+.16,roof+.126,0x343b42)
        box(bay*.5,-step*.486,roof*.5,bay,.221,roof+.106,0x555964)
        box(bay*.5,0,roof+.03,bay+.69,step+.135,.246,0xc7c8c2)
        box(0,-step*.5,roof*.493,.35,.302,roof+.307,ivory)
        box(0,-step*.5,.6,.371,.338,1.25,0x345d72 if tc else 0x8e3033)
        box(0,-step*.5,1.273,.374,.34,.112,yellow)
        box(bay*.5,0,roof-.116,bay,step-.33,.206,0x3c3d40)
        for z in [.114,.6,roof*.51]:
            box(bay-.131,0,z,.055,step-.28,.12,0x61666a)
        for x in [.95,bay*.57,bay-.89]:
            f.box(lights,x*k,0,roof-.23,.106,step*.68,.053,0xe7f5ff)
            box(x,0,roof-.173,.17,step*.73,.079,0x464d51)
        # Roller shutter cassette, team fascia and one plate per garage.
        number=first+(n-1-i if self.code=="PI" else i)
        if tc:
            if number>=4:number+=1
            if number>=13:number+=1
        number='%02d'%number
        title,bg,fg=logos[(i//2+first)%len(logos)]
        band=0x3d7b7b if tc else 0x575f64
        box(-.09,0,roof-.24,.496,step+.13,.699,ivory)
        box(-.261,0,roof+.205,.497,step+.19,.317,band)
        f.panel(m,-.385*k,-step*.326,roof-.24,-k,.673,.526,number,blue if tc else red,white,False)
        f.panel(m,-.379*k,step*.104,roof-.242,-k,step*.602,.481,title,bg,fg)
        f.panel(m,(bay-.208)*k,0,2.015,-k,step*.644,.921,title,bg,fg)
        if rng.random()>.846 and abs(s-self.box)>15:
            box(.148,0,1.719,.064,step-.305,3.415,0x848584)
            for z in seq(.3,3.3,18):box(.078,0,z,.052,step-.331,.039,slate)
        else:
            # Work cabinets, hose reel and timing consoles.
            box(bay-.731,.002,.486,1.032,step-.631,.988,0x1d2125)
            box(bay-.741,0,1.012,1.114,step-.621,.079,grey)
            for j in range(3):
                box(bay-1.195,.697*(j-1),1.314,.15,.62,.403,black)
                box(bay-1.277,.697*(j-1),1.314,.013,.568,.326,0x5c829d)
            trolley(m,f,k*1.483,-step*.32,.006,-k,red)
            stock(m,f,.578*k,step*.307,.002,i,2+i%3)
            if i%3:stock(m,f,1.32*k,step*.302,.002,i,2)
            for z in range(2+i%2):
                # Consume the old wardrobe/placement draws so changing the
                # garage does not reseed the woodlands or dune grass.
                rng.uniform(.61,bay-1.521);rng.uniform(-.959,.994)
                rng.uniform(.92,1.08);rng.randrange(16);rng.uniform(-.437,.437)
            if i%6==0 or engineers is None:
                if engineers is not None:engineers.bake()
                engineers=self.part('Garage engineers','Uniform','Pit lane')
            seed=int(number)
            marshal(engineers,f(.873*k,-.324,.004),-k*f.f,seed,first+i//2)
            if i%3!=2:
                marshal(engineers,f(k*min(3.63,bay*.52),.981,.004),-k*f.f,seed+32,first+i//2,-.549)
        if deck:
            box(bay*.5,0,roof+1.747,bay,step+.111,2.984,0x858580)
            box(0,0,roof+.62,.235,step+.135,.685,ivory)
            f.box(g,-.057*k,0,roof+1.927,.057,step+.085,1.984,0x395762 if tc else 0x4d606d)
            for j in [-.5,-.25,.0,.25,.5]:
                box(-.114,step*j,roof+1.891,.15,.066,1.973,0xacaeae)
            box(bay*.454,0,roof+3.153,bay+1.54,step+.201,.34,ivory)
            box(-.531,0,roof+3.164,.25,step+.16,.421,band)
            top=roof+3.35
        else:
            top=roof+.197
        barrier_metal(m,f,.131*k,0,top,step,-k)
        for j in range(rng.randrange(1,6)):
            self.person(fans,f(k*rng.uniform(.52,2.39),rng.uniform(-.439,.434)*step,top),-k*f.f,1,.976)
        if self.code=='LS':
            canopy(m,f,k*3.951,0,top,5.453,step-.097,ivory,True)
            # Shallow garages are separated from the pit box by a wide apron.
            box(-4.2,0,-.542,8.6,step+.22,1.044,0x797976)
        if i==n-1:
            box(bay*.5,step*.514,roof*.5,bay,.21,roof+.12,white)
            box(.063,step*.514,roof*.5,.243,.46,roof+.12,ivory)
    m.bake();fans.bake();g.bake();lights.bake()
    if engineers is not None:engineers.bake()
 def control(self):
    m=self.part('Race control tower','World','Race control')
    windows=self.part('Race control glazing','Window','Race control')
    fans=self.part('Race officials','Crowd','Race control')
    tc=self.tc
    l=self.frame(5,18.641) if tc else self.frame(5,16.91)
    self.footprint(l,6,0,12,18)
    def box(*args):l.box(m,*args)
    # Rounded corner on the race-control face, recessed green glazing and
    # horizontal white bands. The actual control-room floor is raised to
    # look over the pit wall and cable tray.
    name='TSUKUBA   CIRCUIT' if tc else 'LAGUNA   SECA'
    level=3.31;band=0x38868c if tc else 0x69747e
    box(6.27,0,1.76,11.61,16.587,5.81,0x969a9a)
    for y in [-6,-3,0,3,6]:
        box(.392,y,2.07,.232,2.416,3.977,0x435968)
        box(.285,y,1.54,.29,2.471,.092,ivory)
    box(.21,0,3.829,.947,17.48,.573,white)
    box(5.421,0,7.186,9.87,15.58,7.529,0x999d9e)
    for floor in range(3):
        h=4.114+level*floor
        if not tc and floor==2:break
        x=.024-.232*floor
        w=7.857+.317*floor
        outer=[l(x+1.741+cos(a)*1.741,-w+1.741+sin(a)*1.741,h) for a in seq(-pi/2,-pi,7)]
        outer.extend([l(x,y,h) for y in seq(-w+1.741,w-1.741,9)[1:-1]])
        outer.extend([l(x+1.741+cos(a)*1.741,w-1.741+sin(a)*1.741,h) for a in seq(pi,pi/2,7)])
        outer=[l(10.89,-w,h),l(6.13,-w,h)]+outer+[l(6.13,w,h),l(10.89,w,h)]
        for p,q in zip(outer,outer[1:]):
            local=Local((p+q)*.5,q-p)
            w1=(p-q).length
            local.box(windows,0,0,1.305,.073,w1+.061,2.61,0x326975 if tc else 0x586f7a)
            local.box(m,-.117,w1*.5,1.376,.235,.107,2.743,0xd6d7d3)
            for dz,color,d,w2 in [(.039,band,.207,.293),(.294,ivory,.177,.29),(2.67,white,.559,.557),(3.1,ivory,.327,.431)]:
                local.box(m,-.127,0,dz,w2,w1+.223,d,color)
        m.face([q+Z*3.249 for q in outer],0xe2e1d8,hint=Z)
        if floor==1:l.panel(m,x-.538,0,h+2.84,-1,10.48,.701,name,ivory,blue if tc else black,True)
    h=(13.997 if tc else 10.68)
    box(5.379,0,h,12.97,17.891,.433,white)
    box(4.934,0,h+.211,12.651,17.788,.165,band)
    box(8.81,0,h+.856,6.099,10.407,1.22,0x798a92)
    for y in [-6.9,0,6.9]:
        flag(m,m,l,1.106,y,h+4.419,2.3,1.25,white,red)
    for x,y,r in [(8.915,2.21,.06),(5.34,-6.258,.047),(6.473,7.38,.052)]:
        l.tube(m,(x,y,h),(x,y,h+8.213),r,steel)
        for j in range(5):box(x,y,h+5.802+j*.371,1.141-j*.051,.051,.051,steel)
    m.bake()
    for y in seq(-6.187,6.305,11):
        self.person(fans,l(.674,y,4.116),-l.f,2,.673)
    fans.bake();windows.bake()
 def service(self):
    # Team data consoles at the pit wall, tyre islands and boom arms.
    tc=self.tc;k=self.pitSide
    m=self.part('Tyre service','World','Pit lane')
    people=self.part('Service mechanics','Uniform','Pit lane')
    flagcloth=self.part('Team pennants','Flag','Pit lane')
    rng=self.rng
    for i in range(8):
        s=self.stall(i)
        x=abs(self.apron(s,s))
        l=self.frame(s,k*x)
        col,second=([0xbe2520,0x444a52],[0x1b4688,0xf8c430],[0xc9c7bf,red],[black,0xb6d358])[i%4]
        label='SIM GT' if i==0 else logos[i][0]
        y=3.423
        if tc or self.east:
            # Recess the Tsukuba console into the pit wall. The final unit
            # otherwise projects towards the curved lane by the exit.
            f=self.frame(s,self.wall(s,k)-(.327 if tc else .126))
            f.box(m,k*.823,.26,.479,.71,3.445,.981,0x495560)
            f.box(m,k*.837,.26,1.045,.815,3.6,.09,steel)
            for j in [-1,0,1]:
                f.box(m,k*.847,.26+j*.873,1.367,.118,.769,.472,black)
                f.box(m,k*.909,.26+j*.873,1.367,.021,.689,.373,0x56899d)
            for z in [1.88,2.077]:
                f.box(m,k*.755,.26,z,.997,3.67,.123,col)
            for j in [-1,1]:f.box(m,k*.32,.26+j*1.64,1.48,.066,.066,1.18,slate)
        else:
            canopy(m,l,k*6.49,0,0,5.647,7.56,col)
            l.panel(m,k*3.637,0,2.562,-k,4.369,.374,label,black,white)
            trolley(m,l,k*4.426,-2.288,.012,-k,col,1)
            for j in [-1,0,1]:stock(m,l,k*(5.1+.76*j),1.743,0,i,3)
            for j in [-1,1]:
                rng.uniform(.92,1.08);rng.randrange(16);rng.uniform(-.437,.437)
                marshal(people,l(k*4.81,j*.672,0),-k*l.f,i*2+j,i,j*.241)
            flag(m,flagcloth,l,k*8.029,2.853,6.02,2.12,1.08,col,second)
        lateral=2.124 if tc else 2.26 if self.code=='FJ' else 3.084
        l.box(m,k*lateral,y,1.43,.16,.16,2.92,col)
        l.box(m,k*lateral*.456,y,2.943,lateral*1.194,.144,.134,grey)
        l.beam(m,(k*lateral,y,1.921),(k*(lateral-1.07),y,2.921),.089,.084,steel)
        l.sign(m,k*.375,y-.087,2.897,1.742,.436,label,col,white if i%4!=2 else black)
        l.box(m,k*.374,y-.174,2.693,1.793,.032,.043,second)
        for j in (-1,1):
            stock(m,l,k*lateral,y*j-.5*j,0,i,3)
        rng.uniform(.92,1.08);rng.randrange(16);rng.uniform(-.437,.437)
        if not tc:marshal(people,l(k*lateral,2.124,0),-k*l.f,65-i,i,.066)
        # Overhead compressed air and coiled lines.
        pts=[l(k*(lateral-.149),mix(3.43,-2.733,t),2.833-.259*sin(pi*t)) for t in seq(0,1,14)]
        m.pipe(pts,.039,0x383b43,7)
        for t in [-2.7,2.516]:
            top=l(k*(lateral-.146),t,2.756)
            p=[top+l.f*(.064*sin(26*pi*a))+l.r*(.064*cos(26*pi*a))-Z*(a*.853) for a in seq(0,1,96)]
            m.pipe(p,.012,second,5)
        l.box(m,k*lateral,-2.617,1.38,.097,.097,2.78,steel)
    for i,s in enumerate((self.entry+34,self.exit-49)):
        k=self.sideAt(s)
        x=k*(abs(self.pit[round(s)%self.n])+2.841)
        if self.east:x=k*max(abs(x),self.w[round(s)%self.n]+2.1)
        l=self.frame(s,x)
        l.box(m,0,0,1.634,.116,.116,3.526,steel)
        l.sign(m,0,0,3.357,2.226,.552,'PIT IN' if not i else 'PIT OUT',black,white)
        if not i:
            l.tube(m,(0,0,2.521),(0,-.109,2.521),.442,red,26)
            l.tube(m,(0,-.11,2.521),(0,-.131,2.521),.355,white,26)
            m.label('55' if self.code=='DY' else '40' if self.code=='PI' else '50' if tc or self.code=='BH' else '60',l(0,-.138,2.521),l.r*.422,Z*.357,black)
    people.bake();m.bake();flagcloth.bake()
 def paddock(self):
    if self.tc:
        self.pitrow(-57,-7,10,8.277,18.44,True,1)
        self.pitrow(16,114,20,6.296,18.394,False,11)
    else:
        self.pitrow(-267,-149,20,12.12,35.93,True,1)
        self.pitrow(-149,-72,13,10.14,34.86,True,21)
    self.control()
    self.service()
