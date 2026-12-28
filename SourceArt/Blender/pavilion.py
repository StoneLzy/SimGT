"""Motor Gallery, a circular glass and travertine pavilion at the water.
Display cars are not part of this building. They use the actual vehicle rigs.
The emitter positions correspond to the light integrals in SimLight.cginc.
"""
from geometry import *
from wordmark import wordmark
from math import tau
from random import Random
def run():
    reset()
    stone=Part('Shell • limestone','Stone','Pavilion')
    floor=Part('Stage • honed limestone','Floor','Pavilion')
    soffit=Part('Soffit • daylight','Glaze','Pavilion')
    timber=Part('Gallery • ash fins','Ash','Pavilion')
    iron=Part('Curtain wall • frames','Alloy','Pavilion')
    warm=Part('Amber reveal','Tube','Luminaires')
    day=Part('Diffusers','StudioLight','Luminaires')
    banks=Part('Ceiling • opal softboxes','SoftBox','Luminaires')
    outside=Part('Vista • marina','Panorama','Pavilion')
    garden=Part('Terrace • hedge','Terrace','Pavilion')
    ivory=0xf0eddf;cedar=0xac744f;silver=0xb0a999;graphite=0x36383b;gold=0xd4b283
    rng=Random(4706)
    def polar(a,r,z):return Vector((r*cos(a),r*sin(a),z))
    def axes(a):return polar(a,1,0),polar(a+pi/2,1,0),Z
    # Curved curtain wall, with a clear view to the lake between glazing beads.
    outside.lathe(O,Z,[(-44,1),(-42,35),(42,35),(43,1)],0xffffff,144)
    floor.plane(O,X*46,Y*46,0xd6d2cc)
    # Concentric inlaid aluminium and two narrow luminescent reveals.
    for r,w,c in [(3.375,.012,silver),(3.42,.006,graphite),(3.56,.024,0x3b3531),
                  (3.627,.006,gold),(4.51,.012,silver),(9.46,.05,0x3b3936),(9.75,.01,graphite)]:
        iron.lathe(O,Z,[(.0021,r),(.0021,r+w)],c,n=320)
    warm.lathe(O,Z,[(.002,3.585),(.002,3.603)],0xffdfa8,n=300)
    # The skylight has a central diffuser with a graduated ring and open slots.
    stone.lathe(O,Z,[(7.87,14.3),(7.87,9.41),(8.41,9.41),(8.41,14.3)],ivory,144)
    stone.lathe(O,Z,[(7.62,9.29),(7.62,5.77),(7.89,5.74),(7.89,9.29)],0xe9e2d2,144)
    iron.lathe(O,Z,[(7.73,5.69),(7.41,5.65),(7.41,5.45),(7.96,5.45)],silver,n=180)
    warm.lathe(O,Z,[(7.39,5.581),(7.39,5.628)],0xffebca,180)
    day.lathe(O,Z,[(7.891,5.46),(7.891,.001)],0xe8eef9,n=180)
    for r in (1.88,4.96):
        iron.lathe(O,Z,[(7.851,r),(7.851,r+.043)],0x808c90,n=144)
    # The broad key and two narrow kickers are real, recessed emitters.
    # Their long axes follow the panels of a car parked on the dais.
    for x,y,sx,sy,tint in [(-2.45,-.14,1.49,7.12,0xfff7ee),
                           (2.85,.31,.79,6.76,0xf1f8ff),
                           (.14,3.96,4.88,.61,0xfffffa)]:
        p=Vector((x,y,7.573))
        iron.box(p+Z*.076,(sx+.32,sy+.32,.127),0x2a2b2f)
        iron.box(p+Z*.007,(sx+.092,sy+.092,.023),0x827e73)
        banks.plane(p-Z*.012,X*sx,-Y*sy,tint)
        for i in (-1,1):
            for j in (-1,1):
                foot=p+X*(i*sx*.42)+Y*(j*sy*.42)
                iron.cyl(foot+Z*.128,foot+Z*.33,.013,graphite,n=6)
    for j in range(48):
        a=tau*(j+.24)/48
        q=axes(a)
        iron.box(polar(a,12.682,3.92),(.155,.048,7.84),graphite,q)
        iron.box(polar(a,12.586,3.92),(.047,.032,7.84),silver,q)
        if j%3==1:
            stone.cyl(polar(a,11.75,0.),polar(a,11.75,7.83),.234,0xeae6da,40,.187)
            for z,c in [(0.,silver),(.087,graphite),(7.47,gold)]:
                iron.cyl(polar(a,11.75,z),polar(a,11.75,z+.073),.263,c,32,.258)
        iron.box(polar(a,7.615,7.621),(3.46,.042,.039),0x67665c,q)
        if j%2==0:
            iron.cyl(polar(a,6.61,7.21),polar(a,6.61,7.63),.118,graphite,n=15)
            day.cyl(polar(a,6.61,7.17),polar(a,6.61,7.228),.095,0xffefe1,n=16)
    for z in (.061,.18,3.89,7.55,7.81):
        iron.lathe(O,Z,[(z-.035,12.54),(z+.035,12.54),(z+.035,12.81)],graphite,n=192)
    # Warm wood screens alternate with north-facing glass. Leave the aisle
    # open at camera height and avoid repetitive bright lines across the paint.
    for a,b in [(1.29,1.904),(-3.035,-2.273),(.014,.602)]:
        stone.lathe(O,Z,[(0,11.92),(6.55,11.92),(6.55,12.51),(0,12.51)],0x93877d,n=48,start=a,end=b,close=False)
        for j in range(38):
            t=mix(a,b,j/37)
            timber.box(polar(t,11.796,3.31),(.27,(b-a)*.175,6.48),tone(cedar,rng.uniform(.84,1.08)),axes(t+.28))
        if a<0:
            # Keep the entrance board below the title rail and off the account balance.
            q=-2.451;u,v,z=axes(q)
            mid=polar(q,11.514,1.605)
            iron.box(mid,(.108,3.042,1.249),0x131d2a,(u,v,z))
            wordmark(iron,mid-u*.067+Z*.105,-v*1.953,Z,0xfff8f0)
            iron.label('M O T O R   G A L L E R Y',mid-u*.069-Z*.319,-v*1.591,Z*.077,0xd3d8dd)
    # Curved plaster wall behind the delivery side of the stage.
    for a,b in [(-2.23,-1.95),(.642,.934),(2.21,2.48)]:
        for j in range(3):
            a0=mix(a,b,j/3);a1=mix(a,b,(j+1)/3)
            stone.lathe(O,Z,[(.09,12.14),(5.37,12.14),(5.37,12.59),(.09,12.59)],0xddd8cb,n=14,start=a0+.0009,end=a1,close=False)
            warm.lathe(O,Z,[(.134,12.09),(.223,12.09)],0xffd7a1,n=14,start=a0,end=a1,close=False)
    # Terrace with stepped stone rail and thin stainless steel handrails.
    stone.lathe(O,Z,[(-.57,13.),(-.57,22.),(-1.01,22.)],0xc8c6be,144)
    stone.lathe(O,Z,[(-.58,21.31),(-.26,21.31),(-.24,21.83)],0xb5b6b5,180)
    for j in range(72):
        a=j*tau/72
        iron.cyl(polar(a,21.62,-.4),polar(a,21.62,.477),.028,0x849499,7)
        if j not in range(44,67):
            for i in range(8):
                pos=polar(a+i*.010,19.61+rng.uniform(-.42,.42),-.14)
                garden.oval(pos,(X,Y,Z),(1.06,1.36,rng.uniform(.71,1.56)),tone(0x6e8547,rng.uniform(.66,1.2)),9,6)
    iron.lathe(O,Z,[(.447,21.59),(.514,21.59),(.514,21.68)],0x465056,n=216)
    for j in (1,7):
        # Wall washer at the bronze entrance.
        a=pi*j*.25
        for k in range(13):
            t=a+.015*k
            lum=polar(t,10.3,5.75+sin(k*.446)*.368)
            iron.cyl(lum,lum+Z*(7.78-lum.z),.012,graphite,5)
            warm.oval(lum,(X,Y,Z),(.154,.154,.234),0xffddac,12,8)
    for p in [stone,floor,soffit,timber,iron,warm,day,banks,outside,garden]:
        p.bake()
    save('Pavilion',(0,0,1.36),21.)
if __name__=='__main__':run()
