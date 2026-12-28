"""Articulated driver fitted to each steering column. Blender +Y faces the road.
Origin is centred at the driver's eye height. Sleeve lengths are nominal and
scaled to the solved elbow and wrist joints in Unity.
"""
from geometry import *
from people import ell,segment
ink=0x10131b;navy=0x252d3c;soft=0x303a4a
silver=0xc1c6cb;white=0xe2e3dd;acid=0xd2f131;black=0x090b0e
red=0xe14528;royal=0x213c68

def tailored(m):
    # Tessellated letters can contain collinear cap vertices. Omit
    # degenerate cap triangles before generating the shared normals.
    def usable(f):
        if len(f)!=3:return True
        a,b,c=[vec(m.v[i]) for i in f]
        return (b-a).cross(c-a).length_squared>1.e-20
    m.f=[f for f in m.f if usable(f)]
    return m.bake()

def helmet(studio=False):
    """A single shell master with two sampling rates. Circumferences are
    measured from the sight line, dimensions in metres. The profile uses
    the denser surface for close inspection of the visor seal and vents.
    """
    group='Portrait' if studio else 'Driver'
    hat=Part('Helmet','Ceramic',group)
    trim=Part('Gasket','Suit',group)
    glass=Part('Visor','Polarised',group)
    # Height, half breadth, nose and rear extents. The lower arc is cut
    # back for the collar; the chin bar projects beyond the curved shield.
    sections=[
        (-.151,.071,.131,.068),(-.149,.094,.152,.086),(-.146,.103,.159,.092),
        (-.143,.106,.165,.096),(-.138,.109,.168,.100),(-.126,.113,.170,.112),
        (-.105,.116,.169,.128),(-.079,.119,.164,.139),(-.056,.122,.158,.145),
        (-.034,.123,.153,.148),(-.017,.124,.150,.149),(.005,.124,.149,.149),
        (.027,.123,.148,.147),(.048,.121,.146,.144),(.063,.118,.141,.140),
        (.081,.112,.132,.134),(.098,.103,.119,.124),(.114,.091,.101,.109),
        (.127,.076,.082,.093),(.137,.059,.060,.074),(.144,.040,.039,.052),
        (.148,.019,.014,.029),(.149,.0001,-.007,.0071)]
    def point(t,z,o=0):
        # Interpolate the same shell for every rivet, seal and duct.
        i=next((j for j,q in enumerate(sections[1:]) if q[0]>=z),len(sections)-2)
        lo,hi=sections[i:i+2]
        k=clamp((z-lo[0])/(hi[0]-lo[0]))
        w,f,b=[mix(lo[j],hi[j],k) for j in (1,2,3)]
        sn,cs=sin(t),cos(t)
        jaw=smoothstep((-z-.042)/.088)
        x=sn*(w*(1-.17*jaw*max(0,cs)**4)+o)
        y=(f-b)*.5+((f+b)*.5+o)*cs-.014*jaw*max(0,cs)*(1-cs**3)
        z+=jaw*(.014*(1-cs)+.023*max(-cs,0)**1.6)
        return Vector((x,y,z))
    angles=np.linspace(-pi,pi,84 if studio else 42,endpoint=False)
    hat.grid([[point(t,s[0]) for t in angles] for s in sections],
        lambda j,i:ink if j<=2 else acid if j==3 else white,loop=True,flip=True)
    trim.pipe([point(t,-.143,.0006) for t in angles],.0022,ink,6,True)
    trim.grid([[point(t,z,o) for t in angles] for z,o in [(-.147,-.003),(-.151,-.007)]],black,loop=True)
    # Shield and gasket share their boundary, curving into the two pivot
    # plates. The lower lip is wider at the eyes and narrows at the ears.
    segments=62 if studio else 32
    def shield(t,v,offset=0,border=0):
        slope=abs(t)/1.58
        high=.040+.0035*sin(2*t)**2-.019*slope**5
        low=-.024-.007*sin(1.87*t)**2+.018*slope**4
        z=mix(low-border,high+border,v)
        return point(t,z,.0032+offset+.0034*(1-slope*slope)+.0015*sin(pi*v))
    def sheet(m,a,b,c,d,offset,border,col,n=5):
        m.grid([[shield(t,v,offset,border) for t in seq(a,b,segments)] for v in seq(c,d,n)],col,flip=True)
    sheet(trim,-1.61,1.61,0,1,-.002,.0043,black)
    sheet(glass,-1.577,1.577,0,1,0,0,0x223248,10 if studio else 5)
    sheet(trim,-1.574,1.574,.90,.99,.0008,0,ink,1)
    for v,r,col in [(0,.00165,ink),(1,.0016,ink),(.918,.00065,acid)]:
        trim.pipe([shield(t,v,.0008) for t in seq(-1.55,1.55,segments)],r,col,5)
    # Wrap each vent in the shell tangent frame. No hardware floats when
    # changing the size of the chin bar or the rake of the brow.
    def patch(t0,t1,z0,z1,col,raiseBy=.001,bevel=.0001,n=9,m=3):
        trim.grid([[point(mix(t0,t1,u),mix(z0,z1,v),raiseBy+bevel*sin(pi*u)*sin(pi*v))
                    for u in seq(0,1,n)] for v in seq(0,1,m)],col,flip=t1>t0)
    patch(-.258,.258,-.108,-.075,ink,.0012,.0018,14)
    patch(-.223,.223,-.104,-.080,black,.0032,0,12)
    for z in (-.100,-.093,-.086):patch(-.224,.224,z,z+.002,soft,.0038,.00036,10,1)
    for side in (-1,1):
        radial=X*side
        pivot=point(side*1.49,.004,.0028)
        for r,d,c in [(.021,.002,ink),(.017,.0036,soft),(.012,.0047,ink),(.007,.0056,silver),(.0045,.0063,ink)]:
            trim.cyl(pivot-radial*.002,pivot+radial*d,r,c,24 if studio else 14)
        # Tether post and its recessed backing washer.
        neck=point(side*2.111,-.081)
        normal=norm(X*side-Y*.435-Z*.16)
        for r,d,c in [(.014,.0015,ink),(.011,.0035,silver),(.006,.009,soft),(.009,.011,silver),(.004,.0118,ink)]:
            trim.cyl(neck-normal*.002,neck+normal*d,r,c,16 if studio else 9)
        for j in range(3):
            z=-.082-.009*j
            trim.grid([[point(side*mix(.37,.72,u),z+.020*u+v,.0016)
                        for u in seq(0,1,8)] for v in [0,.0045]],black,flip=side>0)
        patch(.45*side,.66*side,.057,.091,ink,.0007,.0028,7)
        patch(.475*side,.635*side,.058,.066,black,.0026,.0006,6)
        if studio:
            # Exhaust shutters and the six recessed brow inlets.
            for z in [-.048,-.039,-.030]:
                patch(side*2.35,side*2.64,z,z+.004,black,.0009,.0005,9,2)
            for theta in [.162,.27,.377]:
                patch(side*(theta-.027),side*(theta+.027),.051,.059,ink,.00105,.0006,6,2)
            for depth,r,col in [(.001,.0044,ink),(.002,.0028,silver)]:
                post=shield(side*.974,.485,.0003)
                outward=norm(X*side*.85+Y*.48)
                trim.cyl(post-outward*.0008,post+outward*depth,r,col,12)
            # The trailing lip is faired into the crown, with a dark lower edge.
            patch(side*2.24,side*3.142,.071,.102,ink,.0005,.0044,18,4)
        if side==1:
            lock=shield(.82,.027,.0018)
            trim.rounded(lock,(.018,.009,.012),.0026,ink,(norm(X-Y),norm(X+Y),Z),2)
    # Apply the stitched brand at the brow as geometry on the curved surface.
    if studio:
        glyphs,faces=letters('SIMGT',True)
        start=len(trim.v)
        for x,y in glyphs:
            trim.vertex(point(-x*.639,.071+.013*y,.0012),0xb0bac6)
        trim.f.extend(tuple(start+i for i in f) for f in faces)
    hat.bake();tailored(trim);glass.bake()

def suit():
    m=Part('Harness','Suit','Driver')
    # Raked seat. Match the standing suit at the waist, chest and
    # collar. The sleeves are separate, driven by the shoulder pivots.
    hip=Vector((0,.048,-.655))
    rows=[(-.697,.113,.081,.047),(-.661,.184,.129,.046),
          (-.612,.190,.130,.039),(-.579,.181,.125,.036),
          (-.552,.176,.116,.027),(-.527,.171,.119,.018),
          (-.503,.175,.122,.014),(-.482,.164,.113,.012),
          (-.467,.171,.122,.009),(-.452,.168,.118,.008),
          (-.413,.176,.12,.002),(-.363,.191,.129,-.004),
          (-.320,.202,.131,-.012),(-.285,.208,.124,-.018),
          (-.249,.212,.118,-.026),(-.228,.202,.111,-.028),
          (-.204,.176,.099,-.03),(-.188,.148,.091,-.024),
          (-.176,.104,.081,-.015),(-.170,.078,.076,-.008)]
    m.grid([[Vector((w*cos(t),y+d*math.copysign(abs(sin(t))**.85,sin(t)),z))
             for t in np.linspace(0,2*pi,24,endpoint=False)] for z,w,d,y in rows],
             lambda i,j:tone(navy,1+.04*cos(1.93*i+.17*j)),loop=True)
    m.pipe([Vector((0,y+d+.001,z)) for z,w,d,y in rows[4:]],.005,ink,6)
    m.lathe((0,-.011,0),Z,[(-.219,.091),(-.193,.106),(-.167,.107),
            (-.16,.103),(-.158,.088),(-.143,.079),(-.126,.075),(-.097,.072)],
            lambda i,j:acid if i==3 else navy if i<3 else ink,22)
    for z in [-.143,-.133,-.123]:
        m.lathe((0,-.011,0),Z,[(z-.004,.076),(z,.081),(z+.005,.075)],ink,20)
    # Padded yoke rests on the shoulder blades, clear of the chin bar.
    m.pipe([Vector((.127*sin(a),-.025-.102*cos(a),-.18+.013*cos(a))) for a in seq(-2.44,2.44,24)],.025,ink,9)
    for s in (-1,1):
        ell(m,Vector((.165*s,-.026,-.251)),(.166,.178,.155),navy,16)
        m.pipe([Vector((s*x,y,z)) for x,y,z in [(.177,-.093,-.216),(.182,-.042,-.184),(.183,.014,-.186),(.168,.047,-.212)]],.006,white,6)
        # Follow the changing radius of the chest with both edges of
        # each shoulder strap. The adjuster lies on top of the webbing.
        belt=[]
        for z,w,d,y in rows[3:16]:
            x=s*(.031+.093*smoothstep((z+.604)/.329))
            belt.append([Vector((x+t,y+d*(1-((x+t)/w)**2)**.425+.007,z))
                for t in seq(-.026,.026,4)])
        for x,y,z in [(.127,.064,-.195),(.128,.048,-.172),(.128,.018,-.160),
                      (.126,-.014,-.154),(.123,-.072,-.153),(.119,-.13,-.19),(.121,-.16,-.286)]:
            belt.append([Vector((s*x+t,y,z)) for t in seq(-.026,.026,4)])
        m.grid(belt,red,flip=True)
        for k in (0,-1):m.pipe([r[k] for r in belt],.0028,ink,5)
        tab=Vector((s*.108,.116,-.345))
        m.rounded(tab,(.062,.022,.079),.006,ink,steps=2)
        m.rounded(tab+Y*.012,(.051,.006,.05),.002,royal,steps=1)
        for z in [-.031,.031]:m.box(tab+Y*.012+Z*z,(.045,.005,.005),silver)
        m.label('GT',tab+Y*.016,-X*.032,Z*.021,white,True)
        # Slightly spread knees with the feet directed toward the pedals.
        leg=hip+X*(.094*s)
        knee=Vector((.13*s,.421,-.528))
        foot=Vector((.102*s,.684,-.786))
        segment(m,leg,knee,.1,.08,navy,12);ell(m,knee,(.162,.178,.158),navy,12)
        segment(m,knee,foot,.078,.049,navy,11)
        ell(m,foot,(.103,.207,.105),ink,10)
        m.pipe([leg+X*s*.084,knee+X*s*.079,foot+X*s*.047],.005,acid,5)
    m.cyl((0,.154,-.579),(0,.177,-.579),.042,ink,18)
    m.cyl((0,.174,-.579),(0,.181,-.579),.029,silver,16)
    m.cyl((0,.18,-.579),(0,.184,-.579),.019,red,14)
    tailored(m)

def sleeves():
    for j in range(2):
        arm=Part('Forearm' if j else 'Upper arm','Suit','Driver')
        # Both tubes point along local +Y. Creases are asymmetric around
        # the elbow, with a separate ribbed glove cuff on the forearm.
        if j==0:shape=[(-.052,.013),(-.046,.046),(-.026,.067),(.011,.077),(.041,.078),
                (.075,.076),(.131,.072),(.149,.068),(.163,.071),(.183,.066),(.197,.064),
                (.205,.068),(.231,.066),(.244,.062),(.252,.066),(.287,.06),
                (.309,.056),(.331,.033),(.337,.002)]
        else:shape=[(-.047,.004),(-.036,.04),(-.014,.056),(.01,.059),(.026,.057),
                (.044,.062),(.058,.059),(.067,.054),(.086,.061),(.105,.055),(.13,.053),
                (.143,.056),(.156,.05),(.167,.052),(.184,.049),(.223,.043),
                (.264,.038),(.294,.035),(.314,.027)]
        def point(d,r,a):
            fold=smoothstep((.15-abs(d-(.08 if j else .22)))/.12)
            noise=1+(.016+.03*fold)*sin(a*5-d*39)+.017*cos(a*8+d*119)
            return X*(r*cos(a)*noise)+Z*(r*sin(a)*noise*.948)+Y*(d+fold*.0053*sin(2*a-19*d))
        ts=np.linspace(0,2*pi,18,endpoint=False)
        arm.grid([[point(d,r,t) for t in ts] for d,r in shape],lambda i,k:tone(navy,.94+.13*math.cos(i*2.5+k*.241)),loop=True,flip=True)
        for angle in [0,pi]:
            stripes=shape[2:14] if j else shape[2:-2]
            arm.grid([[point(d,r+.0018,angle+t) for t in [-.106,.106]] for d,r in stripes],acid,flip=True)
            arm.pipe([point(d,r+.001,angle+.18) for d,r in stripes],.0021,white,5)
        if j==1:
            arm.lathe(O,Y,[(.162,.05),(.164,.056),(.17,.057),(.176,.056),
                (.184,.056),(.19,.055),(.239,.049),(.269,.046),(.28,.043),(.31,.036)],
                lambda i,k:[ink,white,ink,ink,acid,navy,navy,ink,soft,ink][i],20)
        arm.bake()

def glove():
    # Local origin lies on the wheel hoop, nominal 35 mm grip. Wrists
    # are separate tapered cuffs; hands remain rigid on the rotating rim.
    m=Part('Glove','Suit','Driver')
    palm=[(-.112,.020,.027,.030),(-.102,.020,.038,.039),(-.096,.020,.039,.041),
          (-.091,.020,.038,.040),(-.082,.02,.036,.041),(-.068,.019,.035,.044),
          (-.057,.018,.032,.046),(-.044,.016,.031,.049),(-.034,.016,.030,.051),
          (-.026,.018,.027,.049),(-.018,.026,.017,.046),(-.011,.031,.012,.04)]
    def surface(row,t,push=0):
        y,x,w,h=row
        z=math.copysign(abs(sin(t))**.789,sin(t))*h
        return Vector((x+cos(t)*(w+push)-2.1*z*z,y,z))
    m.grid([[surface(row,t) for t in np.linspace(0,pi*2,24,endpoint=False)] for row in palm],
        lambda j,i:[ink,ink,white,ink,acid,navy,navy,navy,navy,navy,navy,ink][j],loop=True,flip=True)
    for a in [0,pi]:
        m.pipe([surface(q,a,.0014) for q in palm[4:]],.0017,white,5)
    for i in range(4):
        z=.0335-.0222*i
        x0=-3.1*(z+.013)**2
        def tip(u,push=0):
            t=mix(-.705,[2.34,2.77,2.63,2.149][i],u)
            r=.029+.010*(1-u)**3+push
            return Vector((x0+r*cos(t),r*sin(t),z-.0015*u))
        pts=[tip(t) for t in seq(0,1,10)]
        pts.append(pts[-1]+norm(pts[-1]-pts[-2])*.007)
        m.pipe(pts,lambda j:.0125-.00028*j if j<11 else .0006,navy,10)
        m.pipe([tip(u,.0115) for u in seq(0,.66,6)],.0019,white,5)
        m.pipe([tip(u) for u in seq(.61,.97,4)],.0115,ink,8)
        ell(m,Vector((.033-2*z*z,-.023,z)),(.03,.033,.022),soft,9)
    thumb=[Vector((x,y,z)) for x,y,z in [(.008,-.061,.013),(-.006,-.047,.025),
        (-.02,-.037,.036),(-.032,-.019,.049),(-.036,-.005,.053),(-.033,.01,.05),(-.03,.017,.049)]]
    m.pipe(thumb,lambda j:[.024,.021,.019,.016,.015,.013,.001][j],navy,12)
    m.pipe([p+Z*.014 for p in thumb[1:-1]],.0022,acid,6)
    # Symmetric cuff mark so the left glove can share this mesh.
    m.rounded((.048,-.054,0),(.009,.042,.047),.003,ink,steps=2)
    for y in [-.008,0,.008]:
        m.plane((.053,-.054+y,0),Y*.004,Z*(.024 if not y else .017),white)
    for z in [-.028,.028]:
        m.pipe([Vector((x,y,z)) for x,y in [(.051,-.08),(.049,-.059),(.044,-.032)]],.0021,acid,5)
    tailored(m)

if __name__=='__main__':
    reset();helmet();suit();sleeves();glove()
    save('Driver',(0,0,-.275),1.76)
