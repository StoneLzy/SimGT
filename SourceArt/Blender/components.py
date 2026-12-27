"""Original adjustable aero, competition cockpit and custom forged wheel kits."""
from geometry import *
from scipy.interpolate import PchipInterpolator
from types import SimpleNamespace
from functools import lru_cache

carbon=0x191d23;black=0x0b0f14;trim=0x242b34;gun=0x414956;steel=0x858d91;chrome=0xd4dade
lens=0x273340;rubber=0x202226;red=0xba0e12;led=0xff3421;ice=0xc8ebff
def pchip(points):
    x,y=zip(*points);f=PchipInterpolator(x,y)
    return lambda t:float(f(t))
def ring(n):return [i*2*pi/n for i in range(n)]

def axes(t):return (X,Y*cos(t)+Z*sin(t),Z*cos(t)-Y*sin(t))
def mesh(name,surf='Trim',group='Coachwork',pivot=O):return Part(name,surf,group,pivot)
def panel(m,ps,c,hint,factor=.011,edge=None):
    q=[vec(a) for a in ps]
    m.face(q,c,hint=hint)
    if edge is not None:m.pipe(q,factor,edge,n=6,loop=True)
def arc(a,b,c,n=24):
    return [vec(a)*(1-t)**2+vec(b)*(2*t*(1-t))+vec(c)*t*t for t in seq(0,1,n)]

class Components:
 def aerokit(self):
    y=self.wingY;h=self.wingHeight;s=self.style

    for sign in (-1,1):
        self.wing1.rounded((sign*.569,y,h+.037),(.049,.166,.176),.013,self.color,steps=2)
        q=Vector((sign*.498,y+.001,h+.008))
        self.wing2.beam(q,q+Vector((0,-.111,.249)),.025,.104,carbon,X)
        self.wing2.beam(q+Y*.119,q+Vector((0,-.077,.229)),.024,.051,gun,X)
        self.wing2.rounded(q+Vector((sign*(self.W-.531),-.097,.258)),(.021,.355,.169),.009,carbon,axes(.1),2)
        # detachable side skirts
        self.aero.box((sign*(self.W-.041),0,self.sill-.022),(.126,self.wb-.756,.041),carbon)
        self.aero.beam((sign*(self.W-.04),self.L-.536,.11),(sign*(self.W-.085),self.L-.05,.092),.187,.039,carbon)
        self.aero.beam((sign*(self.W-.085),self.L-.05,.092),(sign*.49,self.L+.119,.092),.152,.039,carbon)
    self.aero.box((0,self.L+.04,.093),(1.04,.232,.038),carbon)
    for part,level,width,chord,c in [(self.wing1,.128,.883,.183,self.color),(self.wing2,.26,.975,.301,carbon)]:
        rows=[]
        for x in seq(-1,1,36):
            p=Vector((x*self.W*width,y-.104+.066*x*x,h+level-.022*x*x))
            rows.append([p+Y*(u*chord)+Z*z for u,z in [(-.5,.017),(-.27,-.004),(.21,-.022),(.49,-.024),(.5,-.008),(.29,.006),(-.14,.018),(-.5,.017)]])
        part.grid(rows,c,flip=True)
        for row in [rows[0],rows[-1]]:part.face(row[:-1],c)
 def interior(self):
    m=self.inner;g=self.dash;D=self.detail;i=self.style
    leather=0x252830;stitch=0xc64732
    height=self.dashHeight
    wheelX=self.driverX
    wheelY=.257
    trimX=self.W-(.264 if i==4 else .191)
    wheelZ=height-.066
    m.box((0,-.23,.244),(self.width*.754,2.49,.116),black)
    m.box((0,-.933,.523),(self.width*.791,.196,.584),black)
    for sign in (-1,1):
        x=abs(wheelX)*sign
        origin=Vector((x,-.391,.636))
        m.rounded(origin,(.479,.16,.603),.068,leather,axes(.191),3)
        m.rounded(origin+Vector((0,-.081,.327)),(.278,.16,.267),.072,carbon,steps=3)
        m.rounded(origin+Vector((0,.239,-.253)),(.477,.486,.122),.051,trim,steps=2)
        for k in [-1,1]:
            m.rounded(origin+Vector((k*.191,.044,.038)),(.097,.201,.535),.042,black,axes(.23),2)
            m.pipe([origin+Vector((k*.131,.082-t*.14,-.25+t*.568)) for t in seq(0,1,8)],.004,stitch,5)
        m.rounded((sign*trimX,.042,.506),(.106,1.594,.482),.045,carbon,steps=2)
        m.box((sign*(trimX-.059),-.01,.535),(.052,.588,.069),trim)
        m.pipe([(sign*(trimX-.073),.1,.56),(sign*(trimX-.073),.212,.63),(sign*(trimX-.073),.4,.63)],.014,steel)
    # Instrument panel and curved dashboard hood
    m.rounded((0,.742,height-.143),(self.width*.799,.551,.281),.081,0x25292f,axes(-.096),3)
    m.pipe([Vector((x,.461+.038*x*x,height-.076-.022*x*x)) for x in seq(-.69,.69,26)],.009,gun)
    m.pipe([Vector((x,.466+.037*x*x,height-.052-.022*x*x)) for x in seq(-.69,.69,26)],.003,stitch)
    from instruments import dial
    classic=i==4
    colour=0xfff6d9 if classic else 0xdde7e6
    # Low instrument binnacle with a stitched curved top and deep lip.
    dim=.307 if classic else .231
    m.rounded((wheelX,.558,height-.014),(dim*2,.288,.155),.067,black,steps=5)
    m.rounded((wheelX,.433,height-.018),(dim*1.97,.077,.151),.036,0x161a20,steps=5)
    rows=[]
    for d in seq(.377,.671,8):
        row=[]
        for theta in seq(-1.595,1.595,42):
            t=sin(theta)
            row.append(Vector((wheelX+dim*t,d+.035*t*t,height-.023+.102*max(.001,cos(theta))**.711-.057*max(0,(d-.52)*6.2)**1.77)))
        rows.append(row)
    m.grid(rows,0x1a1d22,hint=Z)
    m.pipe(rows[0],.006,0x23272e,8)
    m.pipe([v+Z*.004+Y*.008 for v in rows[0]],.0012,0x69676a,5)
    dials=[(-.213,.035,'Fuel',1,4),(-.118,.048,'Boost',100,5),(0,.058,'Rev',8,8),
           (.123,.051,'Speed',300,10),(.217,.035,'Lap',60,12)] if classic else [
           (-.134,.046,'Speed',180,9),(-.013,.061,'Rev',9,9),(.097,.032,'Boost',100,5),(.17,.028,'Fuel',1,4)]
    for off,r,kind,total,count in dials:
        p=Vector((wheelX+off,.388+.095*off*off,height-.019-.35*off*off))
        dial(m,g,p,r,colour,kind,total,count,7 if classic else 8)
    # Period vents, heater sliders, radio bezel, push buttons and rotary controls.
    m.rounded((.017,.443,height-.114),(.228,.049,.234),.017,black,axes(-.16),3)
    radio=Vector((.017,.403,height-.106))
    m.rounded(radio,(.189,.034,.059),.004,gun,steps=3)
    m.rounded(radio-Y*.014,(.183,.012,.056),.004,black,steps=3)
    m.box(radio-Y*.021+Z*.008,(.114,.003,.023),0x0e170e)
    g.label('FM   88.2',radio-Y*.023+Z*.008,X*.078,Z*.011,0xc3bf85)
    for x in [-.076,.076]:
        p=radio+X*x
        m.cyl(p-Y*.02,p-Y*.037,.014,0x424345,20)
        m.cyl(p-Y*.036,p-Y*.039,.011,0x181a1e,20)
    for x in seq(-.051,.051,7):
        m.box(radio+X*x-Y*.023-Z*.014,(.013,.006,.008),gun)
    for x in [-.042,.017,.076]:
        m.cyl((x,.411,height-.172),(x,.38,height-.172),.023,gun,24)
        m.cyl((x,.381,height-.172),(x,.377,height-.172),.021,black,24)
        g.box((x,.375,height-.160),(.002,.004,.014),ice)
    for x in ([-.041,.075,.448] if classic else [-.578,-.035,.068,.622]):
        r=.043
        p=Vector((x,.413,height-.031))
        if classic:
            m.rounded(p,(.105,.034,.066),.009,0x181b1f,steps=3)
            for z in seq(-.024,.024,6):m.box(p-Y*.018+Z*z,(.089,.012,.003),gun)
        else:
            m.cyl(p,p-Y*.013,r,gun,32)
            m.cyl(p-Y*.013,p-Y*.016,r-.004,black,32)
            for z in seq(-.032,.032,8):
                width=sqrt(max(.00001,(r-.005)**2-z*z))*2
                m.box(p-Y*.017+Z*z,(width,.009,.003),0x43464a)
            m.box(p-Y*.022,(.006,.009,.057),trim)
    m.box((0,.096,.413),(.192,.668,.228),carbon)
    m.cyl((0,.111,.48),(0,.118,.572),.011,gun)
    m.oval((0,.118,.584),(X,Y,Z),(.066,.058,.063),trim)
    m.beam((.044,.069,.5),(.044,-.116,.534),.026,.034,carbon)
    m.beam((wheelX,.508,wheelZ-.083),(wheelX,wheelY,wheelZ-.016),.073,.048,black)
    st=mesh('Steering','Interior','Cabin',(wheelX,wheelY,wheelZ))
    st.pipe([(sin(t)*.171,0,cos(t)*.164) for t in ring(58)],.017,black,10,True)
    st.pipe([(sin(t)*.171,0,cos(t)*.164) for t in seq(-.051,.051,6)],.018,0xfbb544,9)
    for t in (-1.64,1.64,pi):
        tip=X*(sin(t)*.165)+Z*(cos(t)*.162)
        st.beam(O,tip,.046,.029,gun,Y)
        st.beam(tip*.48-Y*.014,tip*.803-Y*.014,.027,.007,black,Y)
    st.oval((0,-.024,0),(X,Y,Z),(.16,.084,.12),leather)
    st.label(self.badge,(0,-.066,0),X*.055,Z*.026,chrome,True)
    st.bake()
    # Inside mirror. Its face is replaced by the rear-view texture at run time.
    if i==4:return
    h=self.roof-.17
    D.box((0,.154,h+.063),(.027,.052,.154),black)
    D.rounded((0,.14,h-.014),(.248,.048,.073),.019,black,steps=2)
    mirror=mesh('Mirror','Mirror','Cabin')
    mirror.plane((0,.114,h-.014),X*.225,Z*.053,0xcdd4df)
    mirror.bake()

def wheel():
    reset()
    # Unit wheel model at radius .334 m, positive X faces outwards.
    # Tyre, rotor and rim share steering but the caliper does not spin.
    ty=mesh('Tyre','Rubber','Tyre')
    tr=mesh('Sidewall','Trim','Tyre')
    rotor=mesh('Rotor','Metal','Hub')
    cal=mesh('Caliper','Caliper','Hub')
    tyreProfile=[(-.11,.229),(-.119,.239),(-.122,.263),(-.124,.284),(-.121,.304),(-.113,.32),(-.105,.328),(-.087,.334),(.089,.334),(.106,.329),(.115,.321),(.12,.305),(.124,.282),(.122,.254),(.117,.232),(.11,.229)]
    ty.lathe(O,X,tyreProfile,lambda j,i:tone(rubber,.73+.28*sin(pi*j/15)),72)
    for rad in (.244,.251,.263,.307,.311):
        tr.lathe(O,X,[(.121,rad-.001),(.124,rad),(.121,rad+.001)],0x313338,54)
    for x in [-.064,-.024,.024,.064]:
        tr.lathe(O,X,[(x-.004,.3343),(x+.004,.3343)],black,62)
    for a in ring(46):
        unit=Y*cos(a)+Z*sin(a);side=unit.cross(X)
        for d in [-1,1]:
            tr.face([unit*.3347+X*d*.071,unit*.3349+X*d*.1+side*.016,unit*.3349+X*d*.1+side*.021,unit*.3348+X*d*.071+side*.004],black,hint=unit)
    rotor.cyl(X*.002,X*.047,.178,0x8c8580,56)
    rotor.cyl(X*.047,X*.056,.083,gun,40)
    for r in [.088,.106,.134,.167,.174]:
        rotor.lathe(O,X,[(.047,r-.001),(.048,r),(.047,r+.001)],0x676361,48)
    for a in ring(24):
        for r in [.132,.155]:
            t=a+r*4;pos=X*.048+(Y*cos(t)+Z*sin(t))*r
            tr.plane(pos,(Y*cos(t)+Z*sin(t))*.006,(Z*cos(t)-Y*sin(t))*.006,black)
    cal.rounded((.023,-.152,.031),(.102,.061,.166),.021,0xd72c1d,axes(-.169),3)
    cal.label('R2',(.075,-.156,.041),Z*.08,-Y*.019,ice,True)
    ty.bake();tr.bake();rotor.bake();cal.bake()
    for k in range(4):
        rim=mesh('Rim'+str(k),'Rim','Forged '+str(k+1))
        col=0xd3d6db
        rim.lathe(O,X,[(-.106,.22),(-.104,.232),(.102,.232),(.119,.239),(.123,.234),(.122,.223),(.111,.217),(.099,.217),(-.102,.216),(-.106,.22)],col,64)
        rim.cyl(X*.059,X*.1,.073,col,36)
        rim.cyl(X*.098,X*.106,.031,0x37383b,24)
        rim.lathe(O,X,[(.106,.022),(.1065,.025),(.106,.028)],chrome,30)
        count=(5,6,10,5)[k]
        for a in ring(count):
            for arm in ([-1,1] if k in [0,3] else [0]):
                rows=[]
                for f in seq(0,1,6):
                    r=mix(.046,.224,f)
                    t=a+arm*(.054+.11*smoothstep((f-.343)*1.68))+(f*f*.144 if k in (2,3) else 0)
                    u=Y*sin(t)+Z*cos(t);v=Y*cos(t)-Z*sin(t)
                    width=mix([.023,.037,.016,.039][k],[.011,.025,.009,.015][k],f)
                    p=u*r+X*(.092+.021*f+.009*sin(f*pi))
                    rows.append([p+v*h*width+X*x for h,x in [(-1,-.024),(-1,-.002),(-.77,.003),(.73,.003),(1,-.002),(1,-.024),(-1,-.024)]])
                rim.grid(rows,col)
        rim.bake()
    bolts=mesh('Bolts','Metal','Hub')
    for a in ring(5):
        p=Y*(.051*sin(a))+Z*(.051*cos(a))
        bolts.cyl(X*.101+p,X*.109+p,.009,0x56585b,12)
        bolts.cyl(X*.108+p,X*.115+p,.006,chrome,6)
    bolts.bake()
    save('Wheel',O,1.5)

if __name__=="__main__":wheel()
