"""Spectators and mechanics. The person meshes are authored with +Y behind
the wearer. The 64 people in the seating atlas are rendered in Blender, with
pose, headwear, clothing, accessories and proportions varied independently."""
from geometry import *
from random import Random
rng=Random(502313)
u=rng.uniform
choice=rng.choice
shirts=[0x1d3449,0x252a32,0x8a99a7,0xcac2b4,0xd2b88d,0x223b61,0x194782,0x223336,0x6f878d,0x752026,0xd72f17,0xe3391a,0xb03c31,0x2a648e,0xe3e3e2,0xf5f0e8,0xd5d6da,0x31353e,0x5989b6,0x9c8946,0x976f51,0xd89913,0x6e2537,0x919497]
denim=[0x434654,0x21262d,0x1f1f23,0x5a6d86,0x233248,0x918a71,0x39424c,0x768192]
skins=[0xe7b093,0xd59774,0x9e6246,0x784636,0xd08b6c,0xe1ad87,0xe7b293,0xd69773,0x955943]
hair=[0x241e1f,0x1b1918,0x1a1716,0x423130,0x5e4c40,0x544237,0xa17a4e,0xb7a78e]
ink=0x1a2028;chalk=0xdadadd;red=0xd5291f;lemon=0xdcf641;alloy=0x969da1
def ell(m,p,dims,c,steps=9,ax=(X,Y,Z)):
    m.oval(p,ax,dims,c,steps,max(5,steps//2+1))
def segment(m,p,q,r,t,c,n=9):
    v=norm(q-p);f=basis(v)[0];side=v.cross(f)
    ring=[f*cos(a)+side*sin(a) for a in np.linspace(0,2*pi,n,endpoint=False)]
    m.grid([[p.lerp(q,k)+w*rad for w in ring] for k,rad in [(-.09,r*.51),(-.03,r*.93),(.09,r),(.32,mix(r,t,.32)*1.018),(.84,t),(.977,t*.969),(1.042,t*.77),(1.08,t*.22)]],c,loop=True)
def clothing(m,p,rx,ry,h,c,rake=0,n=12):
    ring=[(rx*cos(a),ry*sin(a)) for a in np.linspace(0,2*pi,n,endpoint=False)]
    m.grid([[p+Vector((x*w,y*w-rake*t,h*t)) for x,y in ring] for t,w in [(0,.63),(.064,.971),(.126,.989),(.27,.952),(.71,1.09),(.87,1.07),(.98,.76),(1,.476),(1.003,0)]],
        lambda i,j:tone(c,1-.17*(i<1 or i==4 and j%4==0)),loop=True)
def spectator(m,base,sit,staff):
    skin=choice(skins);hat=choice(shirts);strand=choice(hair)
    top,pants=choice(shirts),choice(denim)
    if staff:
        top=choice([0xf15c13,0xf26217,0xd7231a,0x1f2a3d,0x22232e,0x3264a2,0xebebea])
        pants=hat=top
    h=u(.93,1.042);w=u(.86,1.15)
    hip=base+Z*((.494 if sit else .902)*h)
    slant=u(.012,.135 if sit else .074)
    offset=choice([-1,1])*u(.016,.103)
    pose=rng.randrange(8)
    if staff:pose=4
    shoulder=hip+Vector((0,-slant,.485*h))
    head=shoulder+Vector((offset*.69,-.042,.218*h))
    clothing(m,hip-Z*.074,.182*w,.13*w,.636*h,top,slant)
    m.cyl(shoulder,head,.071,tone(skin,.73),8)
    ell(m,head,(.193,.229,.257),skin,14)
    ell(m,head+Vector((0,.032,.047)),(.209,.212,.212),strand,12)
    ell(m,head+Vector((0,-.105,-.019)),(.052,.048,.059),tone(skin,.9))
    m.box(head+Vector((0,-.103,-.069)),(.062,.01,.012),tone(skin,.61))
    if u(0,1)<.45:ell(m,head+Vector((0,-.094,.007)),(.206,.064,.065),ink,12)
    for d in [-1,1]:
        ell(m,head+Vector((.044*d,-.103,.013)),(.026,.015,.017),0x382920,7)
        ell(m,head+Vector((.097*d,0,.0)),(.026,.038,.059),skin,6)
    if u(0,1)<.61 or staff:
        ell(m,head+Z*.101,(.223,.252,.13),hat,13)
        ell(m,head+Z*.071-Y*.116,(.201,.182,.023),tone(hat,.7),10)
        m.box(head+Z*.101-Y*.122,(.073,.006,.033),chalk)
    elif u(0,1)<.44:ell(m,head+Vector((0,.054,-.064)),(.23,.188,.339),strand,10)
    if u(0,1)<.42 or staff:
        for a in [-1,1]:
            m.pipe([shoulder+Vector((a*.069,-.046,.062)),shoulder+Vector((a*.102,-.133,-.048)),hip+Vector((a*.128,-slant-.083,.133))],.016,choice([chalk,ink]),5)
        m.box(shoulder+Vector((0,-.128*w,-.117)),(.187,.026,.052),tone(top,1.75))
    for d in [-1,1]:
        s=shoulder+X*(d*.19*w)
        el=s+Vector((d*u(.038,.124),u(-.151,.052),-.256*h))
        hand=hip+Vector((.123*d,-.297,.127)) if sit else el+Vector((-.041*d,-.036,-.23*h))
        if pose in [2,3] and (d>0 or pose==2):
            el=s+Vector((d*.162,-.083,.178))
            hand=el+Vector((d*.056,-.036,.254))
        if pose==7 or pose==6:
            el=s+Vector((d*.123,-.143,-.172))
            hand=shoulder+Vector((d*.056,-.232,.058 if pose==6 else -.151))
            if d>0:m.box(hand,(.112,.038,.089),ink)
        segment(m,s,s.lerp(el,.71 if not staff else 1),.086*w,.069,top)
        if not staff:segment(m,s.lerp(el,.58),el,.059*w,.051,skin)
        ell(m,el,(.111,.114,.11),top if staff else skin)
        segment(m,el,hand,.063*w,.037,top if staff else skin)
        ell(m,hand,(.079,.101,.132),skin,9)
        leg=hip+X*(.104*d)
        knee=leg+Vector((d*.049,-.393 if sit else -.04,-.428*h if not sit else -.026))
        shoe=base+Vector((d*.171,-.346 if sit else d*offset,.098))
        segment(m,leg,knee,.117*w,.085,pants)
        ell(m,knee,(.177,.18,.178),pants)
        segment(m,knee,shoe,.092,.065,pants)
        ell(m,shoe-Y*.076,(.127,.267,.152),choice([ink,chalk,0x2d3846]),8)
        m.box(shoe-Y*.064-Z*.055,(.117,.245,.027),chalk)

def atlas():
    reset()
    for row in range(4):
        m=Part('Stand '+str(row),'Race fans','Spectators')
        for col in range(16):
            spectator(m,Vector(((col-7.5)*1.03,0,(row-2)*2.06+.012)),row<2,row==3)
        m.bake()
    sc=bpy.context.scene
    bpy.ops.object.camera_add(location=(0,-24,0),rotation=(pi/2,0,0))
    sc.camera=bpy.context.object;sc.camera.data.type='ORTHO';sc.camera.data.ortho_scale=16*1.03
    sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.cycles.max_bounces=2
    sc.render.resolution_x=4096;sc.render.resolution_y=2048;sc.render.film_transparent=True
    sc.world.color=(.723,.792,.917)
    bpy.ops.object.light_add(type='SUN',location=(2,-4,10))
    light=bpy.context.object;light.data.energy=2.25;light.data.angle=.22
    light.rotation_euler=Vector((.48,.476,-1)).to_track_quat('-Z','Y').to_euler()
    sc.view_settings.view_transform='Standard'
    sc.render.filepath=str(ROOT/'Assets/Resources/Surface/Spectators.png')
    bpy.ops.render.render(write_still=True)

def helmet(m,p,ax,colour):
    # Shell, visor gasket, dark curved visor, lower vent and communication plug.
    x,y,z=ax
    def at(dx,dy,dz):return p+x*dx+y*dy+z*dz
    ell(m,p,(.295,.319,.342),colour,26,ax)
    m.oval(at(0,-.075,-.073),ax,(.258,.249,.146),colour,20,11)
    for k,(c,dist,width) in enumerate([(ink,.165,.062),(0x25343f,.169,.049)]):
        m.grid([[at(.144*sin(a),-dist*cos(a)-.008,dz+.009+.019*(1-cos(a))) for a in seq(-1.285,1.285,31)] for dz in seq(-width,width,4)],c,hint=-y)
    m.pipe([at(.147*sin(a),-.168*cos(a)-.009,.045+.014*(1-cos(a))) for a in seq(-1.28,1.28,24)],.007,lemon,7)
    for k in [-1,1]:
        for c,r,h in [(ink,.039,.149),(alloy,.023,.153),(ink,.009,.156)]:
            m.cyl(at(k*(h-.009),-.046,.022),at(k*h,-.046,.022),r,c,12)
        m.pipe([at(k*.091,-.136,-.056),at(k*.065,-.183,-.084),at(k*.039,-.19,-.091)],.007,ink,8)
        m.pipe([at(k*.061,-.104,.116),at(k*.076,.007,.144),at(k*.066,.079,.124)],.014,ink,8)
    m.rounded(at(0,-.197,-.068),(.054,.015,.027),.005,ink,ax,2)

# The pit crew is exported as a small articulated assembly. Vertical bones
# have unit length so arms and tools can be aimed at each car's actual hubs.
def workwear():
    navy=0x202936;graphite=0x313a47;lace=0xd2d7da;welt=0xa3a9ab
    flood=0xb31d25;signal=0xe34831
    def make(name,surf='Suit'):return Part(name,surf,'Tyre service')
    legs=make('Overall')
    hip=Vector((0,.635,.485))
    ell(legs,hip,(.386,.293,.257),navy,18)
    for d in [-1,1]:
        leg=hip+X*d*.101
        knee=Vector((d*.247,.383 if d<0 else .421,.118 if d<0 else .512))
        foot=Vector((d*.258,.826 if d<0 else .552,.089))
        segment(legs,leg,knee,.115,.091,navy,15)
        segment(legs,knee,foot,.091,.071,graphite,14)
        ell(legs,knee,(.182,.211,.197),ink,13)
        # Trouser stripe and reflective filament, bellows over the ankle.
        for x,r,c in [(.005,.009,flood),(-.019,.004,welt)]:
            legs.pipe([leg+d*X*.105+Y*x,knee+d*X*.086+Y*x,foot+X*d*.069+Y*x],r,c,7)
        for k in range(4):
            a=k*.058+.61;p=knee.lerp(foot,a)
            legs.cyl(p,knee.lerp(foot,a+.055),.084-.003*k,navy if k!=2 else graphite,12,.079-.003*k)
        ell(legs,foot-Y*.046,(.15,.292,.142),ink,15)
        legs.rounded(foot-Y*.049-Z*.057,(.147,.287,.046),.021,0x0e1216,steps=2)
        for s in [-1,1]:
            legs.pipe([foot+Vector((.069*s,-.057,.004)),foot+Vector((.071*s,.029,.032)),foot+Vector((.062*s,.069,.028))],.009,lace,6)
        for j in range(4):
            legs.cyl(foot-Y*(.05+.016*j)+Z*.065-X*.041,foot-Y*(.05+.016*j)+Z*.065+X*.041,.004,ink,5)
    legs.bake()
    # Flattened back, tucked waist, action pleats, shoulder yokes and a
    # patch sewn to the rear of the fire suit. Origin at the pelvis.
    m=make('Jacket')
    ring=np.linspace(0,2*pi,26,endpoint=False)
    rows=[(-.079,.132,.123,.002),(-.031,.174,.142,0),(.0,.166,.148,-.004),(.026,.178,.162,-.008),(.043,.168,.145,-.009),(.067,.17,.154,-.011),(.104,.169,.155,-.016),(.143,.165,.146,-.022),(.173,.18,.16,-.024),(.194,.17,.154,-.024),(.294,.203,.147,-.041),(.372,.218,.141,-.05),(.415,.226,.139,-.055),(.462,.209,.118,-.065),(.481,.169,.113,-.072),(.493,.121,.106,-.075),(.501,.086,.086,-.073),(.506,0,0,-.073)]
    def stitch(i,a):
        z,w,h,y=rows[i]
        bulge=.0031*sin(a*6+i*.82) if 1<i<10 else .0011*cos(a*11+i)
        return Vector(((w+bulge)*cos(a),y+(h+bulge)*sin(a),z+.003*sin(a*2+i)))
    def pattern(i,j):
        side=abs(cos(ring[j]))
        c=navy if i<13 else flood
        if i==12:c=lace
        if i==5:c=ink
        if i>=2 and i<=11 and side>.904:c=graphite if i>5 else ink
        return tone(c,1-.104*(i in (2,4,7,9))-.036*sin(j*4))
    m.grid([[stitch(i,a) for a in ring] for i in range(len(rows))],pattern,loop=True)
    for d in [-1,1]:
        for a,r,c in [(.56,.006,flood),(.52,.0025,lace),(.841,.0029,welt)]:
            m.pipe([stitch(i,a if d==1 else pi-a) for i in range(3,14)],r,c,6)
        m.pipe([stitch(i,.32 if d>0 else pi-.32) for i in [10,11,12,13,14,15]],.01,signal,6)
    p=Vector((0,.123,.306));up=norm(Z-Y*.19)
    m.plane(p,-X*.289,up*.126,ink)
    m.label('MERIDIAN',p+Y*.003+up*.023,-X*.233,up*.046,0xe7e9ec,True)
    m.label('MOTOR SPORT',p+Y*.004-up*.028,-X*.182,up*.019,lace)
    m.plane(p+Y*.003-up*.053,-X*.257,up*.009,signal)
    m.cyl(Vector((0,-.071,.418)),Vector((0,-.094,.557)),.114,ink,22,.096)
    m.cyl(Vector((0,-.08,.491)),Vector((0,-.084,.516)),.126,graphite,22,.125)
    m.cyl(Vector((0,-.085,.513)),Vector((0,-.087,.518)),.126,lace,24)
    m.bake()
    shell=make('Shell','Ceramic')
    scale=Vector((.85,.843,.872))
    helmet(shell,O,(X*scale.x,Y*scale.y,Z*scale.z),0xd8dcdd)
    # Visor strip, centre crown band and a pair of narrow accent stripes.
    for c,w in [(0x162132,.054),(signal,.036),(0xf4f2ec,.013)]:
        shell.grid([[Vector((x,.138*sin(a)*sqrt(1-(x/.135)**2),.151*cos(a)*sqrt(1-(x/.135)**2))) for x in [-w,w]] for a in seq(-.97,1.743,22)],c,hint=Z)
    shell.label('M1',(0,.142,-.012),-X*.069,Z*.026,ink,True)
    shell.bake()
    for forearm in [False,True]:
        m=make('Gauntlet' if forearm else 'Sleeve')
        # Length along positive local Z, mapped to the animated bone in Unity.
        if not forearm:
            profile=[(-.212,.012),(-.159,.059),(-.052,.083),(.052,.094),(.18,.093),(.249,.088),(.283,.087),(.32,.085),(.414,.087),(.576,.078),(.62,.086),(.648,.077),(.743,.071),(.781,.08),(.811,.073),(.913,.07),(1.04,.069),(1.13,.05),(1.202,.013)]
            colors=[navy,flood,flood,flood,flood,lace,lace,navy,navy,graphite,navy,navy,graphite,ink,graphite,ink,ink,ink,ink]
        else:
            profile=[(-.208,.023),(-.087,.065),(.05,.073),(.149,.075),(.18,.071),(.25,.076),(.55,.067),(.594,.071),(.622,.066),(.657,.06),(.697,.062),(.731,.063),(.754,.067),(.872,.058),(.96,.052),(1.04,.049),(1.139,.019)]
            colors=[ink,ink,graphite,navy,ink,navy,navy,graphite,navy,lace,lace,flood,ink,graphite,ink,ink,ink]
        m.grid([[Vector((cos(a)*r,sin(a)*r*(.946+.023*cos(3*a)),z+.012*sin(a*3+i))) for a in ring] for i,(z,r) in enumerate(profile)],lambda i,j:colors[i],loop=True)
        if forearm:
            # Sculpted hand with knuckle pads and leather fingertips.
            ell(m,Z*1.097,(.104,.109,.345),0x252a33,14)
            for i in range(4):
                p=Vector((-.037+i*.024,0,1.218))
                m.oval(p,(X,Y,Z),(.027,.085,.16),0x16191d,9,7)
                m.box(p+Z*.064,(.016,.035,.04),lace)
            m.oval((.042,-.019,1.102),(X,Y,Z),(.03,.072,.201),ink,9,7)
        m.bake()

def service_brakes():
    # X positive is the outboard side of the upright. The inboard end of the
    # lower wishbone disappears into the subframe. Unit tyre radius .334 m.
    m=Part('Stub','Tool','Brakes')
    dark=0x313033
    m.cyl(-X*.141,X*.008,.054,0x555353,24)
    for d in [-1,1]:
        m.beam(Vector((-.104,.025*d,-.074)),Vector((-.384,.156*d,-.118)),.038,.051,dark)
        m.beam(Vector((-.094,.026*d,.097)),Vector((-.315,.121*d,.151)),.025,.033,0x575453)
    m.cyl(Vector((-.114,0,-.032)),Vector((-.171,0,.281)),.031,0x343435,15)
    m.cyl(Vector((-.133,0,.093)),Vector((-.172,0,.238)),.021,0xb2aea3,15)
    coil=[Vector((-.132-.035*u+.045*cos(u*2*pi*6),.046*sin(u*2*pi*6),.073+.175*u)) for u in seq(0,1,96)]
    m.pipe(coil,.0065,0xbd3422,6)
    # The rotor and caliper belong to the actual car. Only add the
    # inboard wishbones, spindle and wheel studs during a wheel change.
    m.lathe(O,X,[(.029,.0),(.03,.094),(.047,.094),(.052,.084),(.054,.067),(.057,.062),(.057,.031),(.068,.029),(.068,.001)],0x424040,48)
    for count,r,rad,x,c in [(10,.077,.004,.055,0xb7aca2),(5,.049,.0064,.059,0xc5c0ae)]:
        for a in np.linspace(0,2*pi,count,endpoint=False):
            p=Y*cos(a)*r+Z*sin(a)*r
            m.cyl(X*.05+p,X*x+p,rad,c,8)
            if count==5:m.cyl(X*x+p,X*(x+.029)+p,.0054,0x918879,9)
    m.bake()

def mechanic():
    reset()
    workwear()
    service_brakes()
    tool=Part('Impact wrench','Tool','Tyre service')
    tool.lathe(O,Y,[(.0,.005),(.002,.024),(.074,.024),(.082,.044),(.124,.046),(.154,.065),(.243,.059),(.265,.056),(.271,0)],alloy,21)
    tool.cyl(Y*.134,Y*.23,.067,0xf9ab0d,19)
    tool.cyl(Y*.224,Y*.233,.069,ink,19)
    tool.rounded((0,.212,-.075),(.049,.069,.156),.016,ink)
    tool.cyl(Y*.212-Z*.106,Y*.212-Z*.158,.028,alloy,12)
    tool.bake()
    jack=Part('Jack','Tool','Tyre service')
    for j in [-1,1]:
        jack.rounded((.116*j,.125,.055),(.038,.782,.079),.011,red)
        for k in [-.15,.424]:
            jack.cyl((j*.104,k,.052),(j*.156,k,.052),.051,ink,14)
            jack.cyl((j*.156,k,.052),(j*.163,k,.052),.022,alloy,9)
    jack.rounded((0,.354,.061),(.264,.208,.071),.016,red)
    jack.cyl((0,.487,.076),(0,.75,.921),.016,ink,12)
    jack.cyl((0,.504,.129),(0,.562,.315),.023,alloy,12)
    jack.cyl((-.171,.75,.921),(.171,.75,.921),.018,red,12)
    jack.bake()
    arm=Part('Arm','Tool','Tyre service')
    for k in [-1,1]:arm.beam((.062*k,0,0),(.062*k,-.554,.015),.03,.045,0x414347)
    arm.cyl((0,-.554,.015),(0,-.554,.06),.078,ink,19)
    arm.cyl((-.134,0,0),(.134,0,0),.023,alloy,12)
    arm.bake()
    save('Crew',(.0,.4,.56),3)
black=0x191b1e
if __name__=='__main__':
    if 'crew' not in sys.argv:atlas()
    if 'crowd' not in sys.argv:mechanic()
