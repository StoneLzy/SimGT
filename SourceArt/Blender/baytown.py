"""Urban skyline, promenade, park attractions, villas and street furniture."""
from baybase import *
from baystructures import white,carbon,alum,vermilion,window,arcwall,park,flag,parked
from bayland import avenue

def tower(s,w,d,h,detail):
    roof=P([0xb6b4aa,0x999e99,0xaeb9ba,0x899699])
    stone=P([0x9da7a8,0xd2d1c9,0xc0b6a2,0xa7acad,0xdad9d6,0x8e9c9f])
    tint=P([0x30505f,0x2f5c6a,0x6c8389,0x1e425a,0x496375,0x344b60])
    band=P([0x2c414d,0x445360,0x637178,0x475562,0x3a5666])
    rnd=yes(.091) and h>61
    height=min(w,d)
    if rnd:
        arcwall(s,0,0,w*.5,d/w,0,h,tint,'Windows',0,30,roof)
        for z in np.linspace(h*.067,h,I(4,9)):
            arcwall(s,0,0,w*.514,d/w,z,z+h*.017,stone,'Cladding',0,27)
        s.mast((0,0,h+.074),h*.07,height*.31,stone,'Cladding',n=22)
    else:
        style=I(0,5)
        s.box((0.,0.,h*.5),(w,d,h),stone if style<3 else tint,'Enamel' if style<3 else 'Windows')
        s.box((0.,0.,h+.45),(w+.75,d+.75,1.1),roof)
        if h>40:
            s.box((0,0,h+.076*h*.5),(w*.773,d*.655,h*.079),tint if style==1 else stone)
        if style<4 or h<32:
            count=min(27,max(2,int(h/(4.1 if detail else 6.8))))
            for j in range(count):
                v=(j+.6)*h/count
                s.box((0,0,v),(w+.34,d+.34,h/count*U(.31,.64)),band if style<3 else stone,'Windows' if style<3 else 'Enamel')
        if style==5:
            for j in range(5):s.box(((j-2)*w*.221,0,h*.5),(.78,d+1.19,h*1.039),alum)
        for k in (-1,1):
            s.box((k*.46*w,0.,h*.5),(.116*w,d+.73,h*1.015),tone(stone,.966))
        if detail:
            for j in range(7):
                x=(j-3)*w/7
                s.box((x,-d*.5-.6,h*.5),(.35,1.3,h*1.022),alum)
                if j%2==0:s.box((x,0,h+.092*h),(U(1.,5.),d*.21,U(.48,2.1)),alum,'Cladding')
            s.box((0,0,2.6),(w*1.059,d*1.07,5.2),0x263b41,'Windows')
            s.box((0,-d*.5-1.94,5.3),(w*.62,5,.5),white)
        if h>80 and yes(.54):
            s.mast((0,0,h*1.023),h*.22,.86,alum,'Cladding',.26)
            s.mast((0,0,h*1.239),2.15,.79,0xf74f26,'Signals')

def skyline(bay):
    with Group('East shore • skyline') as g:
        for i in range(-32,32):
            x=i*71
            for j in range(5):
                if yes(.17):continue
                y=2079+j*110+U(0,63)
                d=math.exp(-((x-620)/645)**2)+.593*math.exp(-((x+886)/482)**2)
                h=U(18,64)+d*U(28,154)*U(.32,1.23)
                if (i,j) in [(9,1),(11,2),(8,3)]:h=U(246.,325.)
                tower(Site(g,(x+U(-7,7),y,Z0),U(-.18,.18)),U(25.,57),U(27,74),h,False)
        # A slender communications tower above the east district.
        s=Site(g,(242,2351,Z0))
        for i,a in enumerate(angle_span(4)):
            for z in np.arange(0,247,21):
                def q(t,k=0):
                    r=4.+38*(1.-t/275.)**2
                    return (r*cos(a+k),r*sin(a+k),t)
                s.bar(q(z),q(z+21),4.,4.,vermilion if i%2 else white)
                s.bar(q(z),q(z+21,pi/2),2.16,1.96,white)
                s.bar(q(z),q(z+21,-pi/2),2.16,1.96,vermilion)
        s.mast((0,0,196),18,30,0x273b50,'Windows',29,24)
        s.mast((0,0,214),5.,32.,white,'Cladding',27,24)
        s.mast((0,0,246),77.,5.8,white,'Cladding',2.2)
        for i in range(4):s.mast((0,0,266+i*16),8.,5.-i*.625,vermilion)

def villa(s,bay,width=19,depth=12,high=2):
    h=high*3.66
    body=P([0xa69c88,0xd3c3a5,0xe4dcc7,0xd8d6cc,0xf4e3c9])
    roof=P([0x985036,0x7d5342,0xa14c31,0x93432f,0x404952,0x686c6c,0xbd7741])
    s.box((0,0,h*.5),(width,depth,h),body)
    for j in range(high):
        z=2.3+j*3.48
        window(s,0,-depth*.5,z,width*.88,1.87,5)
        s.box((0,-depth*.5-.64,z-1.17),(width,2.4,.25),white)
        s.box((0,-depth*.5-1.79,z-.54),(width,.2,.73),0x37535c,'Windows')
        for side in [-1,1]:s.box((width*.5*side,0,z),(.32,depth*.56,2.1),0x23435a,'Windows')
    a=width*.5+.9;b=depth*.5+.78
    for side in (-1,1):
        s.wall([(-a,side*b,h),(a,side*b,h),(.58*a,0,h+b*.49),(-.58*a,0,h+b*.49)],roof)
        s.wall([(a*side,-b,h),(a*side,b,h),(side*a*.58,0,h+b*.49)],tone(roof,.84))
    s.box((0,0,h+.5*b),(width*.64,.35,.28),tone(roof,1.12))
    s.box((.31*width,0,h+1.4),(1.3,1.3,5.7),0xdcd2c4)

def waterfront(bay):
    with Group('Port • hotels') as g:
        land=sh.union_all([x[0] for x in bay.land]).buffer(-5.1)
        sh.prepare(land)
        for center,nx,ny,dx,dy,h,t in [
                ((-731,153),8,4,40,40,26,.11),((-791,1057),10,5,55,52,98,-.235),
                ((-431,953),4,5,37,37,40,.18),((565,514),8,5,41,43,62,-.26),
                ((878,293),5,7,44,44,68,.16),((577,-32),7,5,37,38,37,-.13),
                ((380,77),6,3,31,26,22,.13),((-290,514),3,5,31,33,36,0),
                ((-580,-118),5,3,32,32,21,.48),((743,1018),5,5,48,42,56,.1)]:
            c=Site(g,(*center,Z0),t)
            for j in range(nx):
                for k in range(ny):
                    if yes(.186):continue
                    v=c((j-.5*nx)*dx,(k-.5*ny)*dy)
                    plot=Point(v.x,v.y).buffer(.435*min(dx,dy),quad_segs=3)
                    if not land.contains(plot) or any(r.intersects(plot) for r in bay.blocked):continue
                    s=Site(g,v,t)
                    pad(s,0,0,dx*.88,dy*.94,.168,0xa4a299)
                    tower(s,U(.54,.76)*dx,U(.45,.76)*dy,U(.34,1.19)*h,v.y<339)
                    bay.occupy(plot)
        for x,y,n,m,a in [(-388,-406,8,3,.24),(-140,-515,7,2,.12),(19,-404,3,2,-.35),
            (228,-166,4,2,-.1),(377,-162,5,1,.23),(471,-115,3,4,.43),(-435,77,3,1,.32),(-83,26,3,2,-.15),
            (26,54,3,2,.12),(-151,-18,3,1,.12),(-142,-269,3,1,.08),(-234,-398,4,3,.05),(132,-494,4,2,.11),
            (-491,-171,6,4,-.07),(-328,171,4,2,.16)]:
            c=Site(g,(x,y,Z0),a)
            for j in range(n):
                for k in range(m):
                    s=c.section((j-(n-1)/2)*23,(k-(m-1)/2)*23)
                    v=s.origin
                    if abs(v.x)>.78*(v.y+912):continue
                    plot=Point(v.x,v.y).buffer(11.18,quad_segs=4)
                    if not land.contains(plot) or any(r.intersects(plot) for r in bay.blocked):continue
                    bay.occupy(pad(s,0,0,20,19,.174,0x9b947d))
                    villa(s,bay,U(11,17.2),U(8,11),I(1,3))
        # The white art museum by the promenade.
        s=Site(g,(4,24,Z0),-.38)
        bay.occupy(pad(s,0,0,64.,54.,.221,0xd6cbb3,'Paving',12))
        for j in range(3):
            b=s.section(-18+j*17,0,0,.16)
            b.box((0,0,5.36),(14.8,32,10.7),0x375367,'Windows')
            b.box((0,0,11),(17.3,35,2),0xece4d4)
            b.box((0,0,12.25),(11.33,33,1.8),0x447985,'Windows')
            for k in range(10):
                b.bar((-8.44,-16+3.61*k,11),(8.44,-16+3.61*k,14),.45,.42,white)
        s.box((0,-17.4,7),(56,7,.93),white)

def wheel(bay):
    with Group('Cove • observation wheel') as g:
        s=Site(g,(518,147,Z0),-.406)
        bay.occupy(pad(s,0,0,88,53,.22,0xabaaa6))
        r=47;h=57
        for y in (-1,1):
            for x in (-1,1):s.bar((25*x,18*y,1),(0,4*y,h),2.21,2.07,white)
            def pos(i,w,f=1.):return (r*cos(i)*f,w*y,h+r*sin(i)*f)
            for k in (1.,.927):s.pipe([pos(i,2.2,k) for i in angle_span(116)],.61,vermilion if k==1 else white,n=6,ring=True)
            for i in angle_span(48):
                s.bar(pos(i,2.2,.93),pos(i,4,.06),.17,.19,0xded5d2)
                s.bar(pos(i,2.2),pos(i+.13,2.2,.927),.31,.39,vermilion)
        for i,a in enumerate(angle_span(40)):
            b=s.section((r+1)*cos(a),0,h+(r+1)*sin(a))
            c=[vermilion,white,0xf3b135,0x3a749a][i%4]
            b.box((0,0,-1),(3.8,6.5,3.27),c,'Porcelain')
            b.box((0,0,-.68),(3.9,6.7,2.15),0x2e3d55,'Windows')
        g('Cladding').cyl(s(0,-7,h),s(0,7,h),4.25,vermilion,24)
def build(bay):
    skyline(bay);wheel(bay);waterfront(bay)

