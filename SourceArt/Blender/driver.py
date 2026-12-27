"""Articulated driver for the six steering columns. Blender +Y faces the road.
Origin is centred at the driver's eye height. Sleeve lengths are nominal and
scaled to the solved elbow and wrist joints in Unity.
"""
from geometry import *
from people import ell,segment,clothing
ink=0x10131b;navy=0x252d3c;soft=0x303a4a
silver=0xc1c6cb;white=0xe2e3dd;acid=0xd2f131;black=0x090b0e
red=0xe14528;royal=0x213c68

def helmet():
    hat=Part('Helmet','Ceramic','Driver')
    trim=Part('Gasket','Suit','Driver')
    visor=Part('Visor','Polarised','Driver')
    # Circumferences measured from the brow. Elongate toward the chin.
    rings=[(-.156,.084,.102,.018),(-.151,.114,.139,.028),(-.139,.126,.154,.03),
           (-.118,.134,.163,.023),(-.066,.143,.167,.016),(-.021,.147,.167,.003),
           (.018,.148,.166,-.003),(.049,.145,.158,-.009),(.081,.136,.149,-.01),
           (.105,.124,.133,-.014),(.128,.102,.105,-.014),(.143,.081,.085,-.015),
           (.155,.053,.056,-.014),(.161,.03,.031,-.014),(.163,.0001,.001,-.014)]
    angles=np.linspace(-pi,pi,48,endpoint=False)
    def ring(h,x,y,d):
        return [Vector((x*sin(t),d+y*cos(t),h-.0054*cos(t)*clamp(-h*10))) for t in angles]
    hat.grid([ring(*s) for s in rings],lambda j,i:ink if j<=1 else acid if j==2 else white,loop=True,flip=True)
    trim.pipe(ring(*rings[1]),.0045,ink,7,True)
    def screen(t,z,r=0):
        return Vector(((.152+r)*sin(t),(.181+r)*cos(t)-.002,z+.016*(1.-cos(t))-.004*(z*18)**2))
    for m,col,w,d in [(trim,ink,.056,0),(visor,0x1b2f48,.046,.003)]:
        m.grid([[screen(t,z,d) for t in seq(-1.467,1.467,46)] for z in seq(-w,w,8)],col,hint=Y)
    trim.pipe([screen(t,.046,.004) for t in seq(-1.426,1.426,39)],.006,acid,7)
    trim.pipe([screen(t,-.048,.004) for t in seq(-1.397,1.397,37)],.0038,black,8)
    for side in [-1,1]:
        for c,r,d in [(ink,.034,.155),(silver,.019,.157),(navy,.012,.159),(silver,.006,.16)]:
            p=Vector((side*d,.029,.002))
            hat.cyl(p-X*side*.009,p,r,c,18)
        trim.pipe([Vector((side*x,y,z)) for x,y,z in [(.071,.103,.097),(.086,.077,.114),(.089,.029,.137),(.073,-.016,.15),(.058,-.091,.137)]],.007,ink,9)
        trim.pipe([Vector((side*x,y,z)) for x,y,z in [(.067,.107,.095),(.082,.084,.115),(.086,.062,.125)]],.002,acid,6)
        trim.pipe([Vector((side*x,y,z)) for x,y,z in [(.109,.127,-.063),(.091,.15,-.086),(.067,.168,-.115),(.05,.18,-.118)]],.006,black,8)
        trim.cyl((.116*side,-.095,-.062),(.131*side,-.095,-.062),.015,0x59616c,16)
        for z in [-.117,-.109,-.101]:
            trim.beam(Vector((.046*side,.181,z)),Vector((.081*side,.157,z+.017)),.004,.004,ink)
    trim.rounded((0,.185,-.084),(.081,.014,.034),.006,navy,steps=3)
    for j in range(-3,4):trim.box((.0094*j,.1926,-.084),(.004,.002,.019),black)
    trim.label('MERIDIAN',(0,.145,.069),-X*.102,Z*.014-Y*.006,navy,True)
    hat.bake();trim.bake();visor.bake()

def suit():
    m=Part('Harness','Suit','Driver')
    # Raked seating, HANS collar, shoulder braces, lap belts and turn buckle.
    hip=Vector((0,.048,-.655))
    clothing(m,hip-Z*.063,.192,.133,.565,navy,.082,24)
    m.cyl((0,-.03,-.223),(0,-.022,-.095),.074,ink,22)
    ell(m,Vector((0,-.035,-.207)),(.361,.251,.135),ink,22)
    m.pipe([Vector((.147*sin(a),-.034+.097*cos(a),-.184)) for a in seq(-2.98,2.98,29)],.009,soft,9)
    for s in (-1,1):
        ell(m,Vector((.166*s,-.026,-.237)),(.188,.208,.174),navy,20)
        m.pipe([Vector((s*x,y,z)) for x,y,z in [(.17,-.12,-.284),(.218,-.064,-.174),(.174,.032,-.156),(.129,.059,-.199)]],.012,white)
        path=[(.048,.152,-.591),(.079,.146,-.479),(.112,.132,-.342),(.122,.089,-.205),(.122,.045,-.162),(.12,-.035,-.151),(.114,-.109,-.19),(.12,-.154,-.27)]
        rows=[[Vector((s*x+t,y+.005*(1-(t/.029)**2),z)) for t in seq(-.029,.029,5)] for x,y,z in path]
        m.grid(rows,red,hint=Y)
        for k in (0,-1):m.pipe([r[k] for r in rows],.0029,ink,6)
        m.rounded((s*.104,.142,-.348),(.069,.022,.079),.008,ink,steps=2)
        m.rounded((s*.105,.155,-.343),(.049,.006,.054),.003,royal,steps=2)
        m.label('GT',(s*.104,.16,-.341),-X*.032,Z*.021,white,True)
        leg=hip+X*(.102*s)
        knee=Vector((.134*s,.421,-.532))
        foot=Vector((.108*s,.683,-.789))
        segment(m,leg,knee,.106,.081,navy,14);ell(m,knee,(.166,.183,.157),navy,13)
        segment(m,knee,foot,.081,.05,navy,12);ell(m,foot,(.103,.207,.105),ink,11)
    m.cyl((0,.155,-.584),(0,.177,-.584),.046,ink,18)
    m.cyl((0,.174,-.584),(0,.181,-.584),.032,silver,16)
    m.bake()

def sleeves():
    for j in range(2):
        arm=Part('Forearm' if j else 'Upper arm','Suit','Driver')
        # Both tubes point along local +Y. Creases are asymmetric around
        # the elbow, with a separate ribbed glove cuff on the forearm.
        if j==0:shape=[(-.044,.031),(-.025,.072),(.016,.082),(.063,.08),(.151,.074),(.18,.069),(.189,.074),(.201,.067),(.237,.063),(.243,.069),(.26,.066),(.283,.061),(.311,.056),(.326,.031),(.33,.001)]
        else:shape=[(-.046,.012),(-.033,.047),(0,.064),(.028,.063),(.045,.068),(.058,.065),(.067,.058),(.086,.063),(.103,.056),(.161,.052),(.176,.057),(.193,.052),(.219,.046),(.294,.04),(.317,.029)]
        def point(d,r,a):
            noise=1+.051*sin(a*5-d*26)+.023*cos(a*11+d*119)
            return X*(r*cos(a)*noise)+Z*(r*sin(a)*noise)+Y*d
        ts=np.linspace(0,2*pi,18,endpoint=False)
        arm.grid([[point(d,r,t) for t in ts] for d,r in shape],lambda i,k:tone(navy,.94+.13*math.cos(i*2.5+k*.241)),loop=True,flip=True)
        for angle in [0,pi]:
            for a,col in [(angle,white),(angle+.168,acid)]:
                arm.pipe([point(d,r+.001,a) for d,r in shape[2:-2]],.0037 if col==white else .002,col,5)
        if j==1:
            arm.lathe(O,Y,[(.178,.056),(.184,.058),(.192,.058),(.201,.057),(.276,.042),(.309,.039)],lambda i,k:acid if i in (1,2) else ink,20)
            arm.lathe(O,Y,[(.208,.057),(.224,.053),(.233,.049)],white,20)
        else:
            arm.lathe(O,Y,[(.083,.085),(.098,.085),(.111,.084)],acid,20)
        arm.bake()

def glove():
    # Right glove in the three-o'clock grip. Left is mirrored at runtime.
    m=Part('Glove','Suit','Driver')
    palm=Vector((.023,-.033,0))
    ell(m,palm,(.079,.068,.108),ink,18)
    ell(m,palm+Vector((.008,-.013,.002)),(.064,.058,.098),navy,14)
    m.oval((.026,-.074,0),(X,Y,Z),(.082,.088,.089),ink,16,9)
    for i in range(4):
        z=.0345-.0228*i
        path=[(.035,-.031),(.041,-.014),(.039,.011),(.033,.025),(.021,.033),(.002,.035),(-.012,.03),(-.016,.018)]
        r=.0118 if i<3 else .0102
        pts=[Vector((x,y,z)) for x,y in path]
        m.pipe(pts,r,navy if i<3 else ink,9)
        m.pipe([Vector((x+.0107,y,z)) for x,y in path[:4]],.0028,white,5)
        m.pipe(pts[3:6],r+.0006,white if i==0 else soft,9)
        ell(m,pts[-1],(r*1.92,r*2,r*1.91),ink,9)
        ell(m,Vector((.039,-.028,z)),(.036,.027,.023),soft,10)
    thumb=[Vector((x,y,z)) for x,y,z in [(.018,-.064,.015),(-.002,-.049,.034),(-.017,-.027,.045),(-.023,-.003,.045),(-.018,.016,.038)]]
    m.pipe(thumb,.016,ink,11)
    m.pipe([p+Z*.014 for p in thumb],.0037,acid,7)
    ell(m,thumb[-1],(.032,.032,.03),navy,12)
    for z in [-.033,.032]:
        m.beam(Vector((.004,-.071,z)),Vector((.045,-.067,z*.77)),.003,.004,white,Y)
    m.rounded((.025,-.078,0),(.043,.006,.046),.003,soft,steps=2)
    m.label('GT',(.025,-.082,0),X*.031,Z*.017,white,True)
    m.pipe([Vector((.026+.04*sin(t),-.079,.044*cos(t))) for t in seq(-pi,pi,19)],.0034,acid,6,True)
    m.bake()

if __name__=='__main__':
    reset();helmet();suit();sleeves();glove()
    save('Driver',(0,0,-.275),1.76)
