"""A purpose-built service studio and scrutineering bay. Unit metres."""
from pitkit import *
from geometry import *
from wordmark import wordmark
from math import tau
rng=Random(91352)
silver=0x85898b;charcoal=0x3b4044;graphite=0x282a2d;slate=0x686f76
race=0xf25132;acid=0xdbf542
def studio():
    reset()
    base=Part('Sealed concrete','Floor','Shell')
    wall=Part('Architecture','Studio','Shell')
    glass=Part('Laminated glass','StudioGlass','Shell')
    steel=Part('Fixtures','Brushed','Fittings')
    lum=Part('Ceiling softboxes','StudioLight','Lighting')
    edge=Part('Work lamps','Tube','Lighting')
    decals=Part('Lettering','Studio','Graphics')
    screen=Part('Diagnostics','Display','Electrics')
    staff=Part('Workshop','Studio','Workshop')
    dark=0x12171d
    base.plane(O,X*43,Y*42,0xc1c5c4)
    wall.box((0,0,6.57),(38,37,.326),graphite)
    for y in seq(-14,14,14):
        steel.box((0,y,6.234),(32,.101,.241),0x414344)
        steel.box((0,y,6.097),(32,.231,.061),silver)
        for i in [-13,-9,-4,0,4,9,13]:
            wall.box((i,y,6.363),(.22,.21,.449),graphite)
    for x in [-10.9,-5.824,-2.691,2.691,5.824,10.9]:
        for y in seq(-12,12,4):
            wall.box((x,y,5.47),(.197,6,.191),carbon)
            edge.box((x,y,5.369),(.119,5.963,.025),0xeaf0fa)
            steel.box((x,y,5.93),(.063,.064,.66),grey)
    for h,dx,width in [(5.04,-1.72,1.09),(5.051,-.47,.552),(5.04,1.384,1.291)]:
        for dy in (-2.09,2.09):
            steel.box((dx,dy,h+.048),(width+.093,4.14,.132),dark)
            lum.box((dx,dy,h-.038),(width,4.072,.041),0xfffcf5)
    for y in [-8.79,-5.941,5.941,8.79]:
        wall.box((0,y,4.987),(18.02,.807,.136),graphite)
        lum.box((0,y,4.913),(17.858,.711,.034),0xddeaef)
    for sign in [-1,1]:
        # Deep wall and backlit glass fins. Reflected light is visible across
        # the car's roof and shoulder in every viewing direction.
        x=sign*12.7
        wall.box((x+sign*.43,0,3.221),(.522,31.52,6.82),0x535b62)
        wall.box((x,0,3.74),(.052,29.18,3.954),0x57636e)
        for y in seq(-13.44,13.44,14):
            col=0xc5d1db if sign==1 else 0xa9b7c4
            glass.box((x,y,3.781),(.174,1.883,4.647),tone(col,rng.uniform(.629,.905)))
            wall.box((x-sign*.121,y+.949,3.897),(.246,.091,5.073),carbon)
        for h in [1.526,3.684,5.975]:
            wall.box((x-sign*.211,0,h),(.187,29,.098),dark)
        for j in [-12,-8,-4,0,4,8,12]:
            wall.box((x-sign*.4,j,3.3),(.534,.27,6.7),charcoal)
            wall.box((x-sign*.35,j,.36),(.694,.446,.731),carbon)
            if sign>0:
                lum.box((x-sign*.712,j,3.66),(.038,.497,4.407),0xe9f6ff)
        wall.box((x-sign*.325,0,.703),(.607,29.969,1.441),0x3d444b)
        edge.box((x-sign*.654,0,.296),(.036,28.377,.045),0xe4f4f9)
        for y in (-12,12):
            for j in seq(-12,12,12):wall.box((j,y,3.222),(1.981,.297,6.72),0x444a50)
            wall.box((0,y,1.078),(28.2,.646,2.149),0x303438)
            for z in [.142,1.442,2.254,3.311,5.116,5.677]:
                steel.box((0,y*.964,z),(26,.135,.083),0x596068)
            for z in [2.409,5.28]:edge.box((0,y*.963,z),(25.99,.133,.043),0xfff9ec)
            for j in [-9,-3,3,9]:
                wall.box((j,y*.936,3.389),(.391,.651,6.92),graphite)
                wall.box((j,y*.935,.38),(.462,.673,.763),0x181c20)
                wall.box((j,y*.932,.899),(.429,.693,.151),0x90989f)
    for side in [-1,1]:
        # Pit wall, glass interview room, and sound-insulated sliding doors.
        f=Local((-4.2,side*8.936,0),-Y*side)
        f.box(wall,0,0,2.531,13.1,.619,5.073,0x393e43)
        for j in seq(-5.917,5.917,10):
            f.box(wall,j,.375,2.379,1.164,.128,4.592,0x52565a)
        f.box(wall,0,.43,3.902,13.3,.226,1.86,0x2e3236)
        f.box(wall,0,.438,1.567,13.3,.23,2.864,0x393e42)
        for z in [.18,.351,2.917,3.219,4.916]:
            f.box(steel,0,.599,z,13.3,.108,.041,0x676e73)
        for j in [-5.95,-3.15,-.35,2.45,5.25]:
            f.box(wall,j,.625,2.467,.102,.078,4.831,0x232a31)
            f.box(edge,j,.663,2.41,.041,.059,4.378,0xfaf4e7)
        f.box(edge,0,.649,3.129,13.191,.011,.048,white)
        for k in range(7):
            x=-4.8+1.409*k
            f.box(staff,x,1.217,.482,1.383,1.072,.973,tone(0x353b40,rng.uniform(.931,1.08)))
            f.box(steel,x,1.236,1.017,1.385,1.104,.086,0x878889)
            for z in [.239,.457,.681,.852]:
                f.box(staff,x,1.755,z,1.161,.031,.082,0x191d22)
                f.box(steel,x,1.774,z+.028,1.028,.061,.018,0x909495)
            if k%2:
                f.box(staff,x,.941,2.421,1.383,.517,.691,0x23292e)
                f.box(steel,x,1.234,2.161,1.284,.092,.031,0x979da0)
                f.box(edge,x,1.08,2.059,1.207,.207,.033,0xfbf5e8)
            else:
                f.box(staff,x,1.241,1.613,1.118,.125,.634,dark)
                f.box(screen,x,1.311,1.61,1.062,.019,.581,0x253039)
                for a in [-.282,-.079,.126,.289]:
                    for b in range(10):
                        f.box(screen,x+a,1.328,1.844-b*.047,rng.uniform(.02,.122),.007,.013,rng.choice([0x5b747c,0x758778,0x5c8587,0x6b7a85]))
        # Distinctive angled light blades near each end.
        for x in [-6.391,6.38]:
            f.box(wall,x+.074,.812,2.374,.344,.239,4.774,0x171a1e)
            f.box(lum,x,.956,2.351,.084,.034,4.384,0xf2f8ff)
        for x,y in [(-4.06,2.84),(3.84,2.38)]:
            stock(staff,f,x,y,0,1,3,1)
            stock(staff,f,x+.706,y+.063,0,1,2,1)
        trolley(staff,f,5.29,2.275,0,-1,0xa52320,1)
        f.box(wall,-4.46,.667,4.073,2.768,.192,1.327,dark)
        decals.label('BAY   01',f(-4.461,.771,4.069),-f.r*1.394,Z*.369,0xd4d4cc)
        wordmark(decals,f(3.31,.648,4.066),-f.r*1.51,Z,0xd3d8de)
        decals.label('M O T O R   W O R K S',f(.392,.648,4.066),-f.r*3.451,Z*.218,0xb1b6bb)
    # Personal work bay at the opposite side. Shallow ceramic louvres and
    # in-wall luminous panels become a second set of specular accents.
    f=Local((-8.764,-.44,0),X)
    f.box(wall,0,0,2.476,11.9,.487,5.018,graphite)
    for k in range(33):
        x=(k-16)*.342
        f.box(steel,x,.293,1.987,.049,.112,3.787,0x565c62)
    for k in range(5):
        f.box(glass,3.638+k*.361,.359,2.376,.302,.114,3.661,0x929da7)
    for h in [.361,3.996,4.589]:
        f.box(steel,0,.382,h,11.33,.297,.109,black)
        f.box(edge,0,.537,h-.012,11.09,.017,.035,0xe6eef3)
    f.box(wall,-.806,.397,2.212,6.007,.117,1.703,0x282c30)
    wordmark(decals,f(-.806,.464,2.345),-f.r*2.548,Z,0xe2e2de)
    decals.label('C L U B    C I R C U I T',f(-.803,.464,1.728),-f.r*2.633,Z*.142,0xb4b9bf)
    # Rubber pit guides and survey marks, shallow trench drain around the pad.
    for s in [-1,1]:
        for y in [-5.57,5.57]:
            wall.box((0,y,.006),(25,.24,.009),0x24282c)
            for t in seq(-9,9,172):steel.box((t,y,.013),(.036,.212,.007),0x51565a)
        for y in [3.351,-3.351]:
            wall.box((s*2.243,y,.004),(.4,.041,.005),0xacae9c)
            wall.box((s*2.423,y-.186*(1 if y>0 else -1),.004),(.039,.391,.005),0xacae9c)
    for m in [base,wall,glass,steel,lum,edge,staff,screen,decals]:m.bake()
    save('Atelier',(0,0,1.1),18)
if __name__=='__main__':studio()
