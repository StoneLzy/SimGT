"""Profile driver. Blender metres with +Y forward and Z up. The eye pivot
is 1.666 m above the soles. The articulated version in driver.py shares the
helmet surface, colours and glove construction but uses lighter tessellation.
"""
from driver import *

deep=0x12151a
zipper=0x2c3035
woven=0x66717a
stitch=0x8d969b
TAU=2*pi
eyes=(0,.028,1.666)

def circle(n):
    return [TAU*i/n for i in range(n)]

def rim(m,ring,r,c):
    m.pipe(ring,r,c,6,True)

def ribbon(m,rows,place,t0,t1,col,push=.0016,n=5,reverse=False):
    m.grid([[place(q,t,push) for t in seq(t0,t1,n)] for q in rows],col,flip=reverse)

def fabric(m,rows,fn,n=40,reverse=False):
    # Every colour in this range is dyed in the game. Small variations in
    # luminance preserve the underlying weave in the shadow of each fold.
    m.grid([[fn(q,t) for t in circle(n)] for q in rows],
        lambda j,i:tone(navy,1+.023*sin(.47*i+1.79*j)),loop=True,flip=reverse)

def curved_label(m,word,surface,colour):
    glyphs,faces=letters(word,True)
    start=len(m.v)
    for u,v in glyphs:m.vertex(surface(float(u),float(v)),colour)
    m.f.extend(tuple(start+j for j in face) for face in faces)

def rounded(x,n):
    return math.copysign(abs(x)**n,x)

def boots(m,s,ankle):
    """A thin heel, high ankle support and a low asymmetric toe box."""
    a=s*.14;across=Vector((cos(a),-sin(a),0));ahead=Vector((sin(a),cos(a),0))
    def shoe(x,y,z):return ankle+across*x+ahead*y+Z*z
    # Station, half width, rise, lateral toe bias.
    sections=[(-.099,.00002,.058,0),(-.094,.023,.098,0),(-.078,.041,.142,0),
        (-.056,.048,.157,0),(-.027,.050,.162,0),(.002,.049,.158,0),
        (.028,.049,.143,0),(.045,.048,.130,0),(.060,.049,.108,0),
        (.086,.051,.093,-.002),(.111,.054,.077,-.003),(.137,.055,.065,-.004),
        (.16,.051,.055,-.007),(.179,.041,.049,-.011),(.191,.021,.041,-.017),
        (.194,.00002,.034,-.017)]
    for bottom,top,c in [(0,.019,black),(.016,.024,zipper),(.023,None,ink)]:
        def section(q,t):
            y,w,h,bias=q
            rocker=.012*smoothstep((y-.14)/.062)+.007*smoothstep((-y-.064)/.038)
            x=w*rounded(cos(t),.77)*(1.04 if top else .963)
            z=mix(bottom,h if top is None else top,.5+.5*rounded(sin(t),.76))
            return shoe(x+s*bias,y,z+rocker)
        m.grid([[section(q,t) for t in circle(24)] for q in sections],c,loop=True,flip=True)
    for side in [-1,1]:
        m.pipe([shoe(side*(w+.0006)+s*r,y,.021+.01*smoothstep((y-.147)/.05))
            for y,w,h,r in sections[1:-1]],.0016,acid if side==s else zipper,6)
    stripe=[(-.063,.048,.06),(-.041,.05,.08),(-.014,.05,.093),(.015,.05,.087),
        (.042,.049,.071),(.070,.05,.059),(.092,.05,.044)]
    m.grid([[shoe(s*x,y,z+offset) for y,x,z in stripe] for offset in [0,.008]],white,flip=s<0)
    for y,h in [(.044,.137),(.052,.124),(.060,.113),(.071,.104),(.085,.098),(.097,.089)]:
        for d in (-1,1):
            m.pipe([shoe(x,y+d*x*.139,h-10*x*x-.003*d) for x in seq(-.027,.027,5)],.0026,zipper,6)
    m.pipe([shoe(.049*cos(t),-.024+.057*sin(t),.12+.006*cos(t)) for t in circle(24)],.004,deep,7,True)

def trousers(m):
    # The two semicircles at the top of the thighs exactly fit the waist.
    # The inner halves meet along the curved crotch seam, rather than
    # leaving two closed cylinders poking through a separate pelvis.
    for s in (-1,1):
        shift=.031*s
        ankle=Vector((s*.144,-.022+shift,0))
        boots(m,s,ankle)
        # z, x, y, half breadth, half depth, amount of cloth gathered.
        rows=[
            (.128,.144,-.026,.065,.073,.01),(.155,.144,-.025,.064,.074,.02),
            (.184,.143,-.027,.064,.073,.02),(.203,.143,-.028,.065,.074,.046),
            (.213,.142,-.027,.068,.078,.068),(.224,.142,-.028,.066,.075,.063),
            (.238,.142,-.029,.068,.077,.044),(.257,.142,-.030,.064,.074,.052),
            (.314,.138,-.028,.069,.081,.032),(.363,.134,-.021,.072,.083,.017),
            (.402,.132,-.008,.070,.080,.024),(.438,.130,.003,.069,.080,.041),
            (.456,.129,.009,.071,.080,.062),(.469,.128,.012,.069,.081,.023),
            (.487,.126,.018,.073,.084,.029),(.508,.124,.019,.077,.088,.013),
            (.537,.121,.013,.076,.088,.021),(.556,.120,.011,.074,.087,.048),
            (.572,.118,.010,.078,.087,.055),(.586,.116,.009,.075,.085,.052),
            (.604,.114,.008,.079,.092,.039),(.652,.111,.006,.085,.101,.027),
            (.703,.107,.002,.091,.106,.023),(.729,.104,.001,.092,.112,.034),
            (.755,.103,.002,.094,.114,.036),(.786,.102,.001,.095,.118,.041),
            (.807,.101,.001,.097,.12,.037),(.826,.101,.001,.099,.12,.041),
            (.849,.1,0,.100,.12,.027),(.873,.1,0,.1,.12,.018),(.905,.1,0,.1,.12,0)]
        def leg(q,t,b=0):
            z,x,y,w,d,a=q
            c,h=cos(t),sin(t)
            facet=(.57*sin(4*t-36*z+s)+.21*cos(7*t+80*z)+.35*sin(2*t+93*z))
            gather=1+a*facet
            u=x+c*(w*gather+b)
            v=y+shift*(1-smoothstep((z-.47)/.38))+h*(d*gather+b)
            junction=smoothstep((z-.72)/.185)
            u=mix(u,max(c,0)*(.191+b),junction)
            v=mix(v,-.006+h*(.128+b),junction)
            h0=z+.25*a*sin(2*t+s*36*z)
            # Lower the rise progressively, leaving all ring rows monotone.
            return Vector((s*u,v,h0-.076*max(0,-c)**2*clamp((z-.746)/.159)))
        fabric(m,rows,leg,28,s<0)
        for t0,t1,c in [(-.245,.214,deep),(-.187,-.122,white),(-.109,.052,acid)]:
            ribbon(m,rows[2:],leg,t0,t1,c,.002 if c==deep else .004,6,s<0)
        for z in [1,2,13,17]:
            rim(m,[leg(rows[z],t,.001) for t in circle(28)],.00165,zipper)
        for angle in [.32,-.36,1.13,-1.15]:
            m.pipe([leg(q,angle,.0011) for q in rows[3:-2]],.00145,zipper,5)
        # Quilting at the flex panel is stitched across the knee cap.
        for j in range(14,17):
            m.pipe([leg(rows[j],t,.0007) for t in seq(.53,2.46,16)],.00106,soft,5)
    pelvis=[(.905,.191,.128,-.006),(.923,.192,.127,-.007),(.954,.186,.124,-.007),
            (.984,.178,.122,-.005),(1.022,.17,.119,0),(1.04,.168,.117,0)]
    def hip(q,t,b=0):
        z,w,d,y=q
        return Vector((cos(t)*(w+b),y+sin(t)*(d+b),z))
    fabric(m,pelvis,hip,56)
    for centre in [0,pi]:
        for a,b,c in [(-.245,.214,deep),(-.187,-.122,white),(-.109,.052,acid)]:
            if centre:a,b=-b,-a
            ribbon(m,pelvis,hip,centre+a,centre+b,c,.002 if c==deep else .004,6)
        k=1 if centre==0 else -1
        m.pipe([hip(q,centre+k*(.81-.086*i),.0017) for i,q in enumerate(pelvis)],.0025,zipper,6)

def jacket(m):
    # Lower jacket laps under the belt. The waist and the head are separate
    # articulation points so the driver can breathe without skating the boots.
    rows=[(.996,.164,.109,0,.018),(1.022,.171,.120,-.003,.018),
        (1.056,.176,.116,-.005,.047),(1.069,.17,.116,-.003,.055),
        (1.078,.175,.124,-.003,.053),(1.091,.166,.115,0,.046),
        (1.102,.173,.120,0,.043),(1.118,.171,.118,0,.043),
        (1.15,.168,.114,0,.023),(1.182,.173,.114,0,.018),
        (1.226,.180,.119,.002,.021),(1.271,.186,.123,.002,.022),
        (1.314,.194,.128,.002,.019),(1.351,.201,.131,0,.017),
        (1.381,.209,.126,-.004,.012),(1.417,.211,.116,-.011,.014),
        (1.445,.197,.108,-.014,.015),(1.462,.169,.098,-.014,.01),
        (1.478,.131,.087,-.009,.012),(1.488,.103,.076,-.003,.012),
        (1.507,.081,.075,.007,.021)]
    def surface(q,t,b=0):
        z,w,d,y,a=q
        ripple=.44*sin(t*5+z*64)+.33*cos(t*7+z*24)+.36*sin(t*2-z*92)
        e=1+a*ripple
        c,h=cos(t),sin(t)
        # Flatter front and a slight compression along the zip.
        tuck=.006*math.exp(-c*c*105)*max(h,0)
        return Vector((rounded(c,.954)*(w*e+b),y+rounded(h,.86)*(d*e+b)-tuck,z+.137*a*cos(t*2.3+z*43)))
    fabric(m,rows,surface,56)
    for s in (-1,1):
        centre=0 if s>0 else pi
        for a,b,col in [(-.46,.42,deep),(-.17,.16,navy),(.19,.26,acid),(.30,.34,white)]:
            u,v=sorted((centre+s*a,centre+s*b))
            ribbon(m,rows[2:-3],surface,u,v,col,.0026 if col==deep else .004)
        for side in [-1,1]:
            for gamma in [.56,.99]:
                pts=[surface(q,side*pi*.5+s*(gamma+.064*cos(j*.27)),.0017) for j,q in enumerate(rows[2:-3])]
                m.pipe(pts,.00138,zipper,5)
        for angle,col in [(.053,deep),(.083,zipper)]:
            m.pipe([surface(q,pi*.5+s*angle,.002) for q in rows[2:]],.0021,col,6)
        # Flat shoulder epaulettes with a contrasting woven inset.
        m.rounded((s*.148,-.012,1.464),(.068,.126,.017),.007,deep,
            (norm(X*s-Z*.219),Y,norm(Z+X*s*.219)),3)
        m.rounded((s*.149,-.012,1.474),(.056,.083,.004),.0018,acid,
            (norm(X*s-Z*.219),Y,norm(Z+X*s*.219)),2)
        # A stitched rather than floating chest patch. Use a front-facing
        # arc that follows the torso at both ends of the lettering.
        def patch(u,v,b=.0065):
            return surface((1.367+v*.059,.205,.129,-.002,0),pi*.5-s*.49+u*.59,b)
        m.grid([[patch(u,v) for u in seq(-.5,.5,12)] for v in seq(-.5,.5,4)],deep)
        for d in (-1,1):
            m.pipe([patch(u,.449*d,.007) for u in seq(-.46,.46,11)],.0011,woven,5)
        curved_label(m,'SIMGT' if s>0 else 'MERIDIAN',
            lambda u,v:patch(u*.83,.082+v*.336,.0079),white)
        for i,col in enumerate([acid,white,deep]):
            m.grid([[patch(u+i*.257,v,.0079) for u in seq(-.403,-.165,4)] for v in [-.302,-.213]],col)
    # A broad rear yoke follows the shoulder blades, leaving room at the neck.
    curved_label(m,'SIMGT',lambda u,v: surface((1.348+v*.048,.201,.132,-.005,0),-pi*.5+u*1.22,.0045),white)
    for i,col in enumerate([white,acid]):
        m.pipe([surface((1.292+i*.009,.193,.129,-.004,0),a,.003)
            for a in seq(-2.284,-.858,29)],.0022,col,6)
    # Ribbed balaclava and a standing collar under the rubber neck roll.
    def band(z,w,d,h,c):
        profiles=[(z+t*h,w+b,d+b,0,0) for t,b in [(-.5,-.004),(-.46,.002),(-.4,.004),
            (.32,.004),(.36,.004),(.43,.004),(.48,.002),(.5,-.007)]]
        m.grid([[surface(q,t) for t in circle(56)] for q in profiles],
               lambda j,i:acid if j==4 else c,loop=True)
    m.cyl((0,0,1.456),(0,.021,1.62),.076,ink,30,.067)
    for j in range(3):
        rim(m,[Vector((.075*cos(t),.011+.075*sin(t),1.52+j*.005)) for t in circle(24)],.002,zipper)
    band(1.487,.106,.09,.052,navy)
    band(1.027,.181,.135,.06,deep)
    m.rounded((0,.094,1.477),(.020,.012,.033),.004,stitch,steps=2)
    m.rounded((.011,.135,1.027),(.123,.018,.045),.007,zipper,steps=3)
    m.label("SIMGT",(.011,.1446,1.027),-X*.085,Z*.018,white,True)

def arms(m,g,s):
    # Small differences between the two shoulders and wrists, with a
    # relaxed elbow just behind the midline and the palms turned inward.
    rows=[(.847,.239,.068,.034),(.865,.241,.064,.037),(.90,.247,.051,.044),
        (.941,.251,.033,.048),(.961,.255,.021,.051),(.977,.257,.013,.053),
        (.989,.258,.008,.054),(1.021,.26,-.012,.057),(1.052,.258,-.025,.061),
        (1.075,.257,-.033,.061),(1.084,.257,-.036,.064),(1.096,.254,-.037,.060),
        (1.107,.253,-.038,.065),(1.124,.251,-.039,.065),(1.134,.25,-.038,.068),
        (1.148,.247,-.036,.064),(1.164,.245,-.036,.07),(1.182,.242,-.035,.068),
        (1.204,.239,-.034,.066),(1.25,.225,-.029,.071),(1.30,.214,-.024,.077),
        (1.347,.208,-.021,.077),(1.378,.20,-.018,.078),(1.401,.191,-.013,.073),
        (1.426,.18,-.013,.064),(1.451,.174,-.013,.044),(1.465,.164,-.012,.023)]
    def sleeve(q,t,b=0):
        z,x,y,r=q
        ease=clamp((1.265-z)/.32)
        a=.055 if 1.036<z<1.19 else .017
        fold=(.54*sin(t*4+19*z+s)+.35*cos(t*5-z*83)+.41*sin(t*3-z*110))
        w=r*(1+fold*a)
        return Vector((s*(x+.004*ease*s+(.937*w+b)*cos(t)),
            y+.014*s*ease+(1.11*w+b)*sin(t),z+.19*a*sin(t*3+z*12)))
    fabric(m,rows,sleeve,32,s<0)
    for a,b,col in [(-.372,.37,deep),(-.281,-.108,acid),(-.064,.016,white),(.205,.254,white)]:
        ribbon(m,rows[6:-1],sleeve,a,b,col,.002 if col==deep else .0035,6,s<0)
    for i in [17,18,22]:
        rim(m,[sleeve(rows[i],t,.0015) for t in circle(32)],.00235,white if i==18 else zipper)
    for d in [-.81,.83]:
        m.pipe([sleeve(q,d,.0014) for q in rows[6:-3]],.00146,zipper,5)
    # Long gauntlets, reinforced at the elasticated wrist.
    g.grid([[sleeve(q,t,.0032) for t in circle(32)] for q in rows[:7]],
        lambda j,i:ink if j in (0,5,6) else navy,loop=True,flip=s<0)
    for row,col in [(0,deep),(1,white),(4,acid),(6,zipper)]:
        rim(g,[sleeve(rows[row],t,.004) for t in circle(30)],.0028,col)
    wrist=Vector((s*(.239+.004*s),.068+.014*s,.86))
    lateral=norm(s*X+.29*Y);along=norm(Y-s*.29*X)
    def hand(x,y,z):return wrist+lateral*x+along*y+Z*z
    def section(q,t):
        z,x,y,w,d=q
        return hand(x+w*rounded(cos(t),.818),y+d*rounded(sin(t),.813),z)
    shape=[(-.112,-.006,.013,.018,.035),(-.099,-.002,.011,.024,.045),
        (-.086,.002,.009,.026,.049),(-.063,.004,.008,.030,.052),
        (-.042,.004,.008,.032,.049),(-.013,.002,.003,.033,.044),
        (.005,.001,0,.033,.038),(.021,0,-.004,.031,.036)]
    g.grid([[section(q,a) for a in circle(24)] for q in shape],navy,loop=True,flip=s<0)
    # Wrap four tapered, individually curved fingers around the palm.
    for j in range(4):
        y=.041-.021*j
        length=[.083,.093,.086,.071][j]
        curl=.055+j*.0035
        def tip(u):
            return hand(.003-curl*u*u,y+.003*sin(pi*u)-.002*u*j,-.087-length*(u-.33*u**3))
        points=[tip(t) for t in seq(0,1,9)]
        points.append(points[-1]+(points[-1]-points[-2]).normalized()*.009)
        g.pipe(points,lambda j:.01165-.00023*j if j<10 else .0012,navy,10)
        g.pipe([tip(t)+lateral*.0102-Z*.006*t for t in seq(.04,.75,7)],.00168,white,5)
        g.oval(tip(.086),(lateral,along,Z),(.034,.022,.037),deep,10,6)
    thumb=[hand(x,y,z) for x,y,z in [(-.008,.027,-.034),(-.021,.052,-.055),
        (-.025,.059,-.071),(-.032,.058,-.089),(-.038,.053,-.101),(-.044,.048,-.105)]]
    g.pipe(thumb,lambda i:[.023,.019,.016,.015,.013,.002][i],navy,14)
    g.pipe([q+along*.015 for q in thumb[1:-1]],.0027,acid,6)
    g.rounded(hand(.034,.009,-.055),(.006,.061,.054),.0025,deep,(lateral,along,Z),2)
    g.label("GT",hand(.0375,.009,-.054),along*s*.044,Z*.021,white,True)
    for side in [-1,1]:
        g.pipe([hand(.031,.009+.029*side,z) for z in [-.001,-.034,-.066,-.078]],.0021,acid,6)

def jumpsuit():
    reset()
    trousersPart=Part("Overalls","Suit","Portrait")
    jacketPart=Part("Jacket","Suit","Portrait")
    gloves=Part("Gauntlets","Suit","Portrait")
    trousers(trousersPart)
    jacket(jacketPart)
    for s in [-1,1]:arms(jacketPart,gloves,s)
    # Weld the trouser seat along the common arc, preserving fabric normals
    # through the waist. Do not merge the parallel piping stitches.
    import bmesh
    trousersMesh=trousersPart.bake().data
    bm=bmesh.new();bm.from_mesh(trousersMesh)
    seam=[v for v in bm.verts if .825<v.co.z<.906]
    bmesh.ops.remove_doubles(bm,verts=seam,dist=.000005)
    bm.to_mesh(trousersMesh);bm.free();trousersMesh.update()
    tailored(jacketPart);tailored(gloves)
    helmet(studio=True)
    for key in ['Helmet','Gasket','Visor']:bpy.data.objects[key].location=eyes
    save("Overalls",(0,0,1.15),2.25)

if __name__=="__main__":jumpsuit()
