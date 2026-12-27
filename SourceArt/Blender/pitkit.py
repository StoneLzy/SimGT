from circuits import *

def trolley(m,l,x,y,h,side,col,detail=0):
    # Pit cart with removable side drawers, rubber bumpers and castors.
    b=lambda dx,dy,dz,w,d,t,c:l.box(m,x+dx*side,y+dy,h+dz,w,d,t,c)
    b(0,0,.531,.592,1.043,.81,col)
    b(0,0,.958,.666,1.134,.086,black)
    b(0,0,.971,.636,1.1,.073,0x6b6e73)
    for j in range(5 if detail else 3):
        dz=.862-j*(.138 if detail else .243)
        b(.304,0,dz,.024,.953,.045,carbon)
        b(.322,.037,dz+.014,.033,.779,.016,steel)
    for k in [-1,1]:
        b(0,k*.549,.84,.056,.152,.044,steel)
        for j in (-1,1):
            p=l(x+.211*j,y+k*.418,h+.084)
            m.cyl(p-l.r*.03,p+l.r*.03,.082,carbon,8)
    if detail:
        b(0,.21,1.085,.36,.56,.155,0x383b41)
        for k in range(5):
            p=l(x+side*.163,y-.369+k*.074,h+1.002)
            m.cyl(p,p+Z*(.066+.011*k),.023,0x969da3,10)
def stock(m,l,x,y,h,s,num=3,detail=0):
    # Three wet/dry compounds distinguished by narrow sidewall bands.
    for i in range(num):
        p=l(x,y,h+.119+i*.247)
        a=16+16*detail
        m.lathe(p,Z,[(-.119,.218),(-.124,.285),(-.115,.326),(-.096,.344),(.094,.344),(.118,.319),(.124,.222)],0x222528,a)
        color=(yellow,0xf14129,white,0x5295ea)[s%4]
        if i==num-1 or detail:m.lathe(p,Z,[(.119,.305),(.122,.292)],color,a)
        if detail or i==num-1:m.lathe(p,Z,[(.116,.226),(.126,.213),(.126,.197),(.062,.196)],slate,a)
        if detail:
            for d in [-.069,0,.068]:m.lathe(p,Z,[(d-.005,.3444),(d+.005,.3444)],black,a)
            for j in range(5):
                t=j*2*pi/5
                m.beam(p+Z*.06,p+Z*.115+(l.f*sin(t)+l.r*cos(t))*.208,.033,.028,steel)
def canopy(m,l,x,y,h,w,d,c,simple=False):
    for k in [-1,1]:
        for i in [-1,1]:l.box(m,x+k*(w*.5-.126),y+i*(d*.5-.112),h+1.129,.067,.067,2.77,grey)
        l.box(m,x,y+k*d*.495,h+2.57,w,.052,.32,tone(c,.81))
        l.box(m,x+k*w*.495,y,h+2.57,.052,d,.32,tone(c,.82))
    center=l(x,y,h+3.61)
    a=[l(x+i*w*.5,y+j*d*.5,h+2.71) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    for j,p in enumerate(a):
        q=a[(j+1)%4]
        m.face([p,q,center],tone(c,1 if j%2==0 else .94),hint=Z)
        if not simple:m.beam(p,center,.047,.041,tone(c,.829))
def barrier_metal(m,l,x,y,h,length,side):
    for dz in [.46,.94,1.166]:
        l.box(m,x,y,h+dz,.064,length,.064,steel)
    for offset in seq(-length/2,length/2,round(length/1.77)):
        l.box(m,x,y+offset,h+.607,.067,.067,1.201,steel)
def flag(pole,fabric,l,x,y,h,w,d,c,accent,short=False):
    pole.cyl(l(x,y,-.44),l(x,y,h+.19),.065 if not short else .038,grey,8,.034)
    ax=(l.f*.287-l.r*.95).normalized()
    p=l(x,y,h)
    for a,b,col in [(0,.239,accent),(.239,.288,ivory),(.288,1,c)]:
        fabric.grid([[p+ax*t*w+l.f*(.149*sin(8.2*t+1.71*x-v*.965)*t+.13*t)+Z*(-v*d-.174*t+.078*t*sin(12*t+y)) for t in seq(.01,1,12)] for v in seq(a,b,2)],col)
