"""Locations around the harbour, with actual 3D projecting pin locations."""
from baybase import *
white=0xeee9dc
carbon=0x202536
alum=0xb8c5ca
vermilion=0xec422c
pane=0x274d63
ocean=0x233947

def window(s,x,y,h,width,height,strips=20,t=0):
    b=s.section(x,y,h,t)
    b.box((0,0,0),(width,.37,height),pane,'Windows')
    b.box((0,-.24,.15*height),(width,.2,.19),alum,'Cladding')
    for j in range(strips+1):
        b.box((width*(j/strips-.5),-.3,0),(.116,.36,height),alum,'Cladding')
        if j<strips and yes(.12):
            b.box((width*((j+.5)/strips-.5),-.212,-.28*height),(width/strips,.045,.42*height),0x8d7045,'Warm')
def flag(s,x,y,z,h,c):
    s.mast((x,y,z),h,.091,alum,'Cladding',.062)
    path=np.linspace(0,1,13)
    def at(v,u):return s(x+(u*.41+.012)*h,y+h*(.033*sin(11*u+v*.4)+.089*u),z+h*(1.-v*.236-.05*u+.018*sin(6*u)))
    s.g().grid([[at(v,u) for u in path] for v in np.linspace(0.,1.,5)],c)
def park(s,x,y,n,spacing=3.6,depth=6,occupied=.55,h=.298):
    # Reuse the licensed field meshes also used in the race. Do not build
    # simplified substitute silhouettes for the map's parked vehicles.
    for i in range(n+1):
        t=x+spacing*(i-.5*n)
        s.box((t,y,h),(.12,depth,.043),0xe6e5da)
        if i<n and yes(occupied):parked(s(t+spacing*.5,y,h+.04),s.angle+P([0,pi])+U(-.04,.04))
    s.box((x,y+depth*.5,h),(n*spacing,.12,.042),white)
def parked(p,t):
    if '--empty' in sys.argv:return
    j=I(0,11)
    code=['R35','R34','Civic','FD'][j%4]
    tint=[0xefeff2,0x3164aa,0xc31f16,0xf0a329,0x2c343d,0x236e94,0xb7c5cb,0xececef,0x919299,0x801124,0xeceee6,0x3c4543][j]
    def make(o):
        sys.path.insert(0,str(ROOT/'SourceArt'))
        import detail
        for name,mat,offset,v,f in detail.load(code+'Field'):
            sub=mat.decode().split('@')[0]
            if sub in ('Dials','Interior','WheelSkin','TurnDisc','Caliper','FixedBobbins','Rotor'):continue
            colour=(tint if sub in ('Paint','FactoryBase','Wrap','Factory') else
                    0x971818 if sub in ('Tail','ClearRed','RoundStop') else
                    0xc1cad2 if sub in ('Metal','Rim','Projector','Clear') else
                    0x1c2a35 if sub=='Glass' else 0x16191c)
            pts=v['p'][:,[0,2,1]]+np.array(offset)[[0,2,1]]
            start=len(o.v)
            o.v.extend(pts.tolist());o.c.extend([rgba(colour)]*len(pts));o.uv.extend([(0.,0.)]*len(pts))
            o.f.extend((f.reshape((-1,3))[:,::-1]+start).tolist())
    mesh=stock('Display • %s-%02d'%(code,j),make)
    mesh.materials[0]=material('Porcelain')
    place(mesh,p,t,(1.,1.,1.),'Parking')
def facade(s,width,depth,h,n,z=0,accent=vermilion):
    s.box((0,0,z+h*.5),(width,depth,h),0x888887,'Cladding')
    for j in range(n):
        x=width*((j+.5)/n-.5)
        y=-depth*.5
        s.box((x,y-.13,z+.415*h),(width/n-.72,.29,.81*h),carbon)
        for k in range(8):
            v=(k+.5)/8
            s.box((x,y-.29,z+(.77*v+.029)*h),(width/n-1.,.085,.081*h),pane if k in (4,5) else alum,'Windows' if k in (4,5) else 'Cladding')
        s.box((x-.5*width/n+.64,y-.5,z+.401*h),(.41,.4,.79*h),accent)
    s.box((0,-depth*.5-.41,z+.9*h),(width+.12,.87,.2*h),accent,'Cladding')

def garage(bay):
    with Group('Pine House • collection') as g:
        s=Site(g,(-110,-365,Z0),.194)
        bay.pin('Garage',s(0,-1,14))
        bay.occupy(pad(s,0,-4,113,74,.165,0x8a8d91,'Paving',7))
        pad(s,1,-3,98,56,.292,0xbab6a6)
        # A long cedar and glass collector villa on a concrete podium.
        s.box((0,.2,2.93),(84,32,5.68),0x97765a)
        for i in range(8):
            x=-37+i*8
            window(s,x,-15.98,2.81,7.15,4.47,4)
            s.box((x+3.822,-16.,2.64),(.46,2.,5.15),0xd0bfaa)
            s.box((x,-16.4,5.04),(7.7,.36,.12),0xffd88d,'Backlit')
        window(s,42.,-.29,2.86,30,4.5,13,pi/2)
        for i in range(19):
            s.box((24+i*.92,-16.28,2.87),(.5,.58,5.04),0x674632)
        s.box((.4,.26,5.98),(89,37,.88),white,'Enamel',bevel=.3)
        s.box((.4,.26,6.51),(88.86,36.85,.24),carbon,'Cladding')
        s.box((-4,4,9.11),(71,23,5.32),0x53453c)
        window(s,-4,-7.6,9.16,69,4.78,35)
        window(s,31.49,4,9.11,22.6,4.88,11,pi/2)
        s.box((-11,-8.,9.1),(24,1.9,5.14),0xa06d4b)
        for i in range(39):
            s.box((-23+i*.626,-9.1,9.2),(.35,.39,5.16),0x6c4530)
        s.box((6,-9.48,10),(13,.82,2.6),carbon)
        s.sign('SIM GT', (6,-9.98,10.05),9.,1.63,white,'Backlit')
        s.box((-4,4,11.86),(79,30,.67),white,'Porcelain',bevel=.185)
        s.box((-4,4,12.28),(78.6,29.5,.24),0x434d51,'Cladding')
        for i in range(15):s.box((-4,-9.9+1.98*i,12.48),(78.2,.093,.14),0x888f8c,'Cladding')
        for x in (-24,12):
            s.box((x,6,12.71),(22,6.4,.58),alum)
            for j in range(9):s.box((x+2.4*(j-4),6,13.16),(2.2,6.12,.42),pane,'Windows')
        s.box((31,4,7.92),(11.5,22,15.63),0x565957,'Paving')
        s.box((31,4,15.99),(11.76,22.43,.57),white)
        s.box((31,4,16.38),(10.57,21.49,.2),0x484d4b,'Cladding')
        s.box((44,-27,3.7),(2,2.5,7),carbon)
        for j in range(3):flag(s,-47+j*7,-33,.2,9,white if j==1 else 0x0f6ea0)
        park(s,-12,-22,12,4.8,7.,.73,.357)
        for j in range(7):
            x=31.5+j*1.1
            s.box((x,-20.9,.63-.06*j),(1.28,9.76,.84-.072*j),0xd0cabe)
        for x in np.arange(--.45,1.1,.32):
            s.box((52,-7+25*x,1),(3,5.4,1.61),0x46742b,'Garden')
        s.box((-64,0,.196),(25,11,.34),0x8a8d91,'Paving')

def works(bay):
    with Group('North pier • works') as g:
        s=Site(g,(145,-257,Z0),-.28)
        bay.pin('Works',s(0,0,16.4))
        bay.occupy(pad(s,0,0,90,59,.21,0x767c83,'Paving',4))
        facade(s.section(0,6),74,26,8.03,8,.31)
        # Three trussed monitor roofs with north-facing clerestories.
        for j in range(3):
            y=-7+j*9
            s.wall([(-37.5,y,8.46),(37.5,y,8.46),(37.5,y+8.96,12.21),(-37.5,y+8.96,12.21)],0xc2c6c3,'Cladding')
            s.box((0,y+8.96,10.25),(75,.36,3.54),pane,'Windows')
            for side in [-1,1]:
                x=side*37.46
                s.wall([(x,y,8.34),(x,y+9,8.34),(x,y+9,12.24)],alum)
            for i in range(34):
                x=(i-16.5)*2.2
                s.bar((x,y,8.5),(x,y+9,12.27),.18,.17,white,'Cladding')
            for k in range(6):
                x=-32+k*12.82
                s.wall([(x-3,y+2,9.37),(x+3,y+2,9.37),(x+3,y+5.4,10.79),(x-3,y+5.4,10.79)],0x4d7079,'Windows')
        s.box((25.2,4,7.68),(22,26,15.3),carbon,'Cladding')
        s.box((25,4,15.67),(23,27,1.0),vermilion,'Porcelain',bevel=.36)
        s.box((25,4,16.21),(21,24,.21),0x87898a)
        for k in range(3):
            window(s,25,-9.11,2.85+4.35*k,19,3.4,8)
            window(s,36.36,4.,2.85+4.35*k,22.52,3.27,9,pi/2)
        s.box((-12,-8.23,9.21),(52,1.3,3.36),vermilion)
        s.sign('WORKS   /   04',(-12,-8.98,9.23),23,1.97,white,'Backlit')
        for j in range(6):
            x=-32.83+j*9.21
            s.box((x,-10.1,5.64),(8.71,4.09,.34),carbon)
            s.box((x,-12.13,5.64),(8.71,.27,.48),vermilion)
            for k in range(6):s.box((x-4.78,-11-k*1.7,.249),(.24,1.19,.042),0xffd539)
            if j%3:parked(s(x,-15.93,.28),s.angle+pi+.29)
            if j%2==0:flag(s,x+3.7,-20,.21,8.81,vermilion)
        park(s,22,-19,6,3.2,6,.71,.298)
        for i in range(3):s.mast((20+4*i,6,16.31),1.21,1.52,alum,'Cladding')
        for i in range(2):
            s.mast((-39,8*i+6,0),12.3,.82,alum,'Cladding')
            s.mast((-39,8*i+6,11.5),.67,1.02,vermilion)


def arcwall(s,x,y,r,sy,h0,h1,c,mat='Cladding',tilt=0,n=96,top=None):
    def ring(z,j):
        return [s(x+r*cos(a),y+r*sy*sin(a),z+(tilt*sin(a) if j else 0.)) for a in angle_span(n)]
    lower=ring(h0,False);upper=ring(h1,True)
    s.g(mat).grid([lower,upper],c,loop=True)
    if top:s.g(mat).face(upper,top,hint=Z)
def gallery(bay):
    with Group('Sea glass • showroom') as g:
        s=Site(g,(-151,-62,Z0),.137)
        bay.pin('Dealer',s(0,4,22))
        bay.occupy(pad(s,0,1,117,90,.36,0xbdbab0,'Paving',26))
        # Cantilevered elliptical roof and a glazed central oculus.
        for a,w,h,z,top,c,m in [
                     (47,.64,1.16,.36,0xdad9d3,alum,'Enamel'),
                     (43,.60,14.9,1.1,None,0x1d465b,'Windows'),
                     (44,.614,7.98,7.17,None,0xfaf9f7,'Porcelain'),
                     (54,.64,17.9,14.64,white,white,'Porcelain')]:
            arcwall(s,0,4,a,w,z,h,c,m,0.,96,top)
        for j,a in enumerate(angle_span(64)):
            x=43*cos(a)
            y=4+25.85*sin(a)
            s.mast((x,y,1.02),13.6,.16,alum,'Cladding')
            if j%4==0:
                s.bar((x*1.035,(y-4)*1.036+4,1),(x*1.175,(y-4)*1.187+4,15.48),.82,.86,white)
        for z,r,c in [(14.61,54.28,0x172731),(17.91,54,0xf6f8f9)]:
            s.pipe([(r*cos(a),4+.641*r*sin(a),z) for a in angle_span(112)],.31,c,'Cladding',8,True)
        for k in range(4):arcwall(s,0,4,28-2*k,.57,17.91+k*.74,18.72+k*.74,alum,'Cladding',0,88,0xb4c7ce)
        arcwall(s,0,4,20,.59,20.84,21.2,pane,'Windows',0.,80,0x2f687e)
        for j in range(1,13):
            x=(j-7)*3.1
            y=11.8*sqrt(1-x*x/400.)
            s.bar((x,4-y,21.23),(x,4+y,21.23),.28,.31,alum)
        s.box((0,-23.8,8.59),(28,3.4,4.46),0x122630)
        s.sign('MOTOR  GALLERY',(0,-25.63,8.59),24.53,2.79,white,'Backlit')
        s.box((0,-48,.28),(19,24,.42),0x888888,'Paving')
        for x in [-1,1]:
            park(s,x*25,-31,6,4.59,6.,.71,.416)
            for i in range(3):flag(s,x*(12+6*i),-37,.31,10.36,0x317f9b if i!=1 else white)


def atelier(bay):
    with Group('Custom studio • wind tunnel') as g:
        s=Site(g,(396,-82,Z0),-.236)
        bay.pin('Livery',s(0,0,18))
        bay.occupy(pad(s,0,0,115,83,.26,0x899398,'Paving',8))
        s.box((0,0,7.7),(86,40,15.41),0x34485a,'Cladding')
        window(s,0,-20,7.45,85,12.3,23)
        for k in range(3):
            b=s.section(-28+k*28,0,0)
            c=[0x2bafe7,0xf5bc43,0xef3e29][k]
            # Three painted ribbon shells from the service yard to the sea.
            path=spline([(-25,0),(-25,8),(-20,16),(-12,19),(14,19),(20,17),(24,11),(25,1)],32)
            for x in [-12,12]:
                b.pipe([(x,y,h) for y,h in path],.61,white,n=7)
            g('Porcelain').grid([[b(x,y,h) for x in (-12,12)] for y,h in path[8:]],c)
            for j in range(7):
                x=-9+j*3
                b.pipe([(x,y,z+.14) for y,z in path[11:25]],.147,white)
            b.box((0,-24,13),(24.6,2,1.45),c,'Porcelain')
            for i in range(2):
                b.mast((i*16-8,-23,.2),12.5,.53,c)
            park(b,0,-32,5,4.,6.,.74,.33)
        for k in range(3):
            flag(s,48,-18+k*16,0,12,P([white,vermilion,0xf5b935]))
        s.box((-66,-12,.18),(21,13,.28),0x8a928c,'Paving')

def museum(bay):
    with Group('Timing • museum') as g:
        s=Site(g,(39,166,Z0),.147)
        bay.pin('Archive',s(0,0,44))
        bay.occupy(pad(s,0,0,101,77,.29,0xddd7c9,'Paving',26))
        for j in range(4):
            r=48-j*4
            arcwall(s,0,0,r,.69,.32+j*4.8,4.41+j*4.8,pane,'Windows')
            arcwall(s,0,0,r+1.34,.69,4.38+j*4.8,5.4+j*4.8,white,'Cladding',0,72,alum)
        for j in range(8):
            arcwall(s,0,0,13-2*cos(j*.55),.92,19.75+4.1*j,24.11+4.1*j,0x1b4559,'Windows',0,52,0x2a3641)
            arcwall(s,0,0,13.76-2*cos(j*.55),.92,20.6+4.1*j,21.5+4.1*j,white)
        for i in range(12):
            s.pipe([((13.76-2*cos(v*.55))*cos(i*pi/6+.118*v),
                .92*(13.76-2*cos(v*.55))*sin(i*pi/6+.118*v),20.7+4.1*v) for v in range(9)],.57,alum,'Cladding')
        s.mast((0,0,53.2),1.7,21,white,'Cladding',24.,64)
        s.mast((0,0,54.91),4.63,22,pane,'Windows',22.8,72)
        s.mast((0,0,59.5),2.14,24.,vermilion,'Porcelain',23.,64)
        s.mast((0,0,61.62),3.39,19,white,'Cladding',8.,48)
        s.mast((0,0,65),13.42,1.03,alum,'Cladding',.28)
        s.mast((0,0,78),.75,.64,vermilion,'Signals')
        s.box((7,-48,.15),(12,32,.51),0xb1aba1,'Paving')
def beacon(bay):
    with Group('Headland • lighthouse') as g:
        s=Site(g,(-417,25,Z0),.26)
        bay.pin('Photo',s(0,0,37))
        bay.occupy(pad(s,0,0,59,44,.21,0x988e76,'Paving',17))
        for k in range(5):
            s.mast((0,0,.3+k*7),7,10-k,vermilion if k%2 else white,'Enamel',9-k,42)
        s.mast((0,0,35),2.2,5,white,'Cladding',8.9,44)
        s.mast((0,0,37.12),.54,9.,carbon,n=40)
        s.mast((0,0,37.73),5.2,5.2,0xfbeec5,'Arc',n=32)
        for a in angle_span(14):
            s.mast((5.2*cos(a),5.2*sin(a),37.57),5.64,.29,carbon)
        s.mast((0,0,42.82),4.5,6.99,vermilion,'Cladding',.24,47)
        for j in range(2):
            b=s.section(-14,5+j*13,0)
            b.box((0,0,3),(17,11,6),white)
            b.wall([(-9,-7,5.8),(9,-7,5.8),(9,0,10),(-9,0,10)],0xb44d2c)
            b.wall([(-9,0,10),(9,0,10),(9,7,5.8),(-9,7,5.8)],0xb44d2c)
            window(b,0,-5.56,3,14,3,5)

def arena(bay):
    with Group('Grand Prix arena') as g:
        s=Site(g,(367,336,Z0),-.26)
        bay.pin('Cups',s(0,0,34))
        bay.occupy(pad(s,0,0,234,182,.16,0x929698,'Paving',76))
        # Latticed stadium shell with an open oval paddock and partial canopy.
        for j in range(5):
            r=88+j*3.27
            arcwall(s,0,0,r,.72,1+j*5,6.5+j*5,0x365265,'Windows',0,124)
            arcwall(s,0,0,r+.39,.72,4+j*5,6.6+j*5,0x436987 if j==2 else white)
            arcwall(s,0,0,47+j*7.1,.63,4+j*4.2,6.4+j*4.2,0x27547b,'Porcelain',0,100,0x344f6d)
        for i,a in enumerate(angle_span(60)):
            r=83;d=108
            s.bar((r*cos(a),r*.72*sin(a),.4),(d*cos(a+.151),d*.72*sin(a+.151),33+7*sin(a*2)),1.45,1.39,white)
            s.bar((r*cos(a),r*.72*sin(a),.4),(d*cos(a-.151),d*.72*sin(a-.151),33+7*sin(a*2)),1.45,1.39,white)
            if i%4==0:
                s.mast((102*cos(a),73*sin(a),.35),49,1.,alum,'Cladding',.58)
                s.box((102*cos(a),73*sin(a),50.2),(5.9,5.2,2.4),white,'Arc',t=a)
        def ring(k,a):
            v=72+37*k
            return s(v*cos(a),.72*v*sin(a),30.+k*5+6*sin(2*a)+.54*sin(a*72))
        g('Enamel').grid([[ring(k,a) for a in angle_span(288)] for k in [1,.85,.5,0]],0xf3f1e7,loop=True)
        for k in [0,1]:g('Cladding').pipe([ring(k,a) for a in angle_span(144)],1.34,vermilion if k==1 else alum,7,True)
        s.box((0,-71.5,10.8),(59,11.9,17.2),0x192c3d,'Windows')
        s.box((0,-77.1,19),(62,5,5),0xf2bb27)
        s.sign('CLUB  GRAND  PRIX',(0,-79.86,19.1),47,3.7,carbon)
        s.box((0,-105,.19),(23,43,.39),0xc9c4ac,'Paving')
        for i in range(6):flag(s,-50+i*20,-85,.27,14,vermilion if i%2 else white)
        for a in angle_span(28):
            s.bar((111*cos(a),86*sin(a),.16),(117*cos(a),91*sin(a),.16),1.31,.5,0xcdc8b8)
def build(bay):
    garage(bay);works(bay);gallery(bay);atelier(bay);museum(bay);beacon(bay);arena(bay)

