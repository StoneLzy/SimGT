"""Studio photography of original generic hardware for the parts catalogue.

All meshes live in one Blender file, in named collections. Run under bpy
with e.g. "python showpieces.py 512 32 METAL" to make all plates.
"""
from geometry import *
from math import tau
import random
iron=0x686d73; pewter=0x979da3; pale=0xe5ebef; alloy=0xc8ced1
black=0x282b32;coal=0x191b1f; seal=0x36373a; gold=0xd7b069
red=0xc51a10; navy=0x2958b2
name=''
def polar(t,r,z=0):return (cos(t)*X+sin(t)*Y)*r+Z*z
def frame(t):return polar(t,1),polar(t+pi/2,1),Z
def box(p,d,c=iron,a=0,r=.02,b=None):
    sheet.rounded(p,d,r,c,b or frame(a),steps=2)
def screw(p,r=.043,axis=Z,c=pale):
    rod.lathe(p,axis,[(.0001,r*1.31),(.007,r*1.37),(.012,r*1.3),(.012,r*.81)],pewter,24)
    rod.cyl(p+axis*.009,p+axis*.036,r,c,6,r*.91)
    dark.cyl(p+axis*.036,p+axis*.037,r*.47,black,6)
def groove(p=O,r=.5,z=.005,c=alloy,w=.01):
    rod.lathe(p,Z,[(z-w,r-w),(z,r+w*.3),(z+.002,r+w),(z+.002,r-w)],c,96)
def stud(p,r=.05,c=pewter):
    rod.lathe(p,Z,[(0,r*1.3),(.014,r*1.3),(.02,r*1.16),(.026,r),(.081,r),(.087,r*.85),(.087,.0001)],c,24)
def ecu():
    box(O,(1.6,1.14,.248),0x343841,r=.094)
    box(.116*Z,(1.567,1.10,.12),black,r=.042)
    box(.107*Z,(1.586,1.115,.019),red)
    for i in range(23):
        x=(i-11)*.0623
        box(X*x+.191*Z,(.033,.918,.031+.036*(1-abs(i-11)/12)),0x545963,r=.012)
    box(Z*.239,(.94,.472,.034),black,r=.017)
    badge.plane(Z*.258,X*.861,Y*.396,0x24252c)
    badge.label("SIM GT",Z*.26+Y*.039,X*.588,Y*.134,pale,True)
    ink.label("M C U     /     E C U",Z*.26-Y*.106,X*.449,Y*.043,0xff5125,False)
    for a in (-1,1):
        for b in (-1,1):
            screw(.721*a*X+b*.493*Y+.176*Z,.026)
            box(.849*a*X+b*.431*Y,(.24,.162,.053),iron)
            dark.cyl(.869*a*X+b*.431*Y+Z*.026,.869*a*X+b*.431*Y+Z*.028,.048,coal,22)
    for i in (-1,0,1):
        p=X*(i*.463)-Y*.611-Z*.017
        box(p,(.432,.252,.218),coal,r=.019)
        dark.box(p-Y*.127,(.377,.004,.157),0x0d0c0c)
        for j in range(7):
            for k in range(3):
                v=p+(j-3)*.05*X+(k-1)*Z*.046
                rod.cyl(v-Y*.13,v-Y*.178,.0085,gold,9)
        box(p+Z*.113,(.212,.205,.036),red if i==0 else pewter)

def filterkit():
    # Pleated conical intake filter with two stainless hose clamps.
    axis=X
    for k in range(88):
        t=k*tau/88
        d=Y*cos(t)+Z*sin(t)
        a=-X*.82+d*.272;b=-X*.09+d*.405
        ink.beam(a,b,.0234,.061,0xd42b22,d)
    for t,r in [(-.841,.315),(-.105,.446)]:
        dark.lathe(O,axis,[(t-.065,.001),(t-.066,r*.87),(t-.046,r),(t+.026,r),(t+.05,r*.972),(t+.05,.001)],seal,76)
        rod.lathe(O,axis,[(t-.016,r),(t-.014,r+.006),(t+.011,r+.006),(t+.013,r)],alloy,72)
    cap=.25
    curve=[X*x for x in [-.13,-.03,.03,.14,.23]]
    for i in range(1,19):
        a=i/18*1.383
        curve.append(X*(.23+sin(a)*.525)+Y*(cos(a)-1)*.525)
    curve.extend([curve[-1]+(X*.19-Y)*k for k in [.039,.126,.216]])
    rod.pipe(curve,cap,alloy,62)
    for q,u in [(O,X),(curve[-2],norm(X*.19-Y))]:
        dark.lathe(q,u,[(-.12,.246),(-.109,.268),(.095,.268),(.099,.259),(.101,.234),(-.04,.227)],black,68)
        for s in (-.078,.056):
            rod.lathe(q,u,[(s-.024,.267),(s-.02,.275),(s+.017,.275),(s+.025,.267)],pale,68)
            box(q+u*s+Z*.263,(.093,.123,.045),pewter)
    s=curve[-1];u=norm(curve[-1]-curve[-2])
    dark.cyl(s-u*.001,s,.239,0x0d0f10,80)
    rod.lathe(s,u,[(-.02,.253),(.006,.253),(.01,.239),(-.02,.239)],alloy,72)

def exhaust():
    for j in (-1,1):
        p=Y*.246*j
        rod.lathe(p,X,[(-.636,.0001),(-.636,.183),(-.594,.231),(-.531,.246),(.416,.246),(.461,.237),(.506,.191),(.509,.031)],alloy,80)
        for x in (-.573,.413):
            rod.lathe(p,X,[(x-.008,.244),(x,.251),(x+.011,.245)],pale,80)
        rod.lathe(p,X,[(.49,.116),(.632,.116),(.638,.179),(.651,.19),(.963,.19)],iron,72)
        rod.lathe(p,X,[(.636,.191),(.845,.191),(.881,.191)],0xe4cbb0,72)
        rod.lathe(p,X,[(.88,.191),(.96,.191)],0x8d9bd6,72)
        rod.lathe(p,X,[(.958,.192),(.998,.193),(1.,.176),(.932,.169)],pale,72)
        dark.lathe(p,X,[(1.,.174),(.57,.174),(.57,.002)],coal,76)
        rod.pipe([p-X*.615,p-X*.76,p*.86-X*.857,p*.413-X*.995],.107,pewter,40)
        rod.lathe(p,X,[(-.422,.245),(-.41,.252),(-.348,.252),(-.341,.245)],iron,72)
    rod.cyl(-X*.943,-X*1.197,.145,alloy,54)
    for a in (-1,1):
        rod.pipe([X*.267+Y*.44*a,X*.25+Y*.49*a+Z*.08,X*.209+Y*.51*a+Z*.206,X*.013+Y*.51*a+Z*.21],.033,pewter,14)
    box(Y*-.491,(.457,.016,.187),black)
    badge.label("SIM GT",-.504*Y,.377*X,.071*Z,pale,True)

def turbo():
    # Compressor snail, vaned impeller, curved outlet and cast hot section.
    for a,z,r,c in [(0,.017,.249,alloy),(pi,-.567,.202,0x796c65)]:
        curve=[]
        for j in range(101):
            s=j/100
            t=a+s*tau*.983
            curve.append(polar(t,.423+s*.118,z))
        f=curve[-1]
        tangent=norm(curve[-1]-curve[-3])
        curve.extend(f+tangent*d for d in [.178,.369,.621,.787])
        sheet.pipe(curve,lambda k:r*(.499+.501*min(1,k/100)),c,54)
        p=curve[-1];d=tangent
        rod.lathe(p,d,[(-.169,r),(-.069,r),(-.039,r*1.1),(-.004,r*1.11),(.009,r),(.01,r*.844),(-.01,r*.844)],alloy,72)
        dark.cyl(p-d*.019,p-d*.001,r*.847,coal,64)
    sheet.lathe(O,Z,[(-.306,.128),(-.294,.533),(-.247,.623),(-.188,.674),(-.141,.64),(-.121,.54),(-.035,.497),(.104,.44),(.182,.419),(.25,.387),(.327,.363),(.412,.367)],pewter,100)
    rod.lathe(O,Z,[(.33,.365),(.411,.371),(.432,.395),(.491,.395),(.51,.383),(.512,.302),(.496,.287),(.312,.267),(.185,.254),(.117,.301)],pale,90)
    dark.cyl(Z*.091,Z*.14,.343,0x131418,72)
    for i in range(14):
        a=tau*i/14
        blades=[]
        for i0 in range(12):
            t=i0/11
            blades.append([polar(a+.574*u+.317*t,.065+.195*t,.171+u*(.209-.134*t)) for u in seq(0,1,11)])
        rod.grid(blades,pale)
    rod.lathe(O,Z,[(.13,.169),(.163,.123),(.372,.078),(.398,.041),(.398,.001)],alloy,48)
    screw(Z*.387,.051)
    for j in range(8):
        a=tau*j/8
        screw(polar(a,.544,-.189),.041)
    rod.cyl(-Z*.569,-Z*.178,.289,iron,60)
    rod.lathe(O,Z,[(-.441,.316),(-.402,.347),(-.347,.347),(-.334,.317)],gold,60)

def flywheel():
    rod.lathe(O,Z,[(-.165,.252),(-.136,.81),(-.115,.857),(.014,.857),(.036,.817),(.036,.782),(.132,.768),(.148,.758),(.148,.131),(.116,.112),(-.117,.112),(-.161,.216)],pewter,120)
    for i in range(84):
        a=i*tau/84
        sheet.box(polar(a,.867,-.036),(.069,.037,.118),alloy,frame(a))
    rod.lathe(O,Z,[(.135,.637),(.159,.616),(.159,.403),(.147,.398)],pale,120)
    for i in range(43):
        r=.408+i*.00486
        groove(r=r,z=.161,w=.00192,c=alloy)
    for i in range(8):
        a=i*tau/8
        for r,w in [(.696,.049),(.29,.074),(.162,.021)]:
            p=polar(a,r,.149)
            rod.lathe(p,Z,[(0,w+.008),(.007,w+.005),(.007,w)],alloy,28)
            dark.cyl(p,p+Z*.003,w,coal,32)
        screw(polar(a+.392,.692,.149),.025,c=gold)
    rod.lathe(O,Z,[(.133,.124),(.173,.124),(.191,.104),(.191,.089),(.16,.089)],gold,64)

def brakes():
    for z in (-.089,.013):
        rod.lathe(O,Z,[(z,.37),(z,.8),(z+.009,.817),(z+.053,.817),(z+.059,.805),(z+.059,.372),(z,.37)],0x9e9c99,128)
    for i in range(46):
        a=i*tau/46
        sheet.box(polar(a,.604),(.411,.021,.084),iron,frame(a+.21))
    for i in range(19):
        groove(r=.431+i*.0208,z=.073,c=pewter,w=.0014)
    for j in range(29):
        t=j*tau/29
        for i in range(4):
            p=polar(t+i*.032,.48+i*.084,.074)
            dark.cyl(p,p+.003*Z,.021,0x191815,11)
    rod.lathe(O,Z,[(.057,.408),(.093,.436),(.106,.431),(.126,.32),(.207,.295),(.234,.274),(.234,.136),(.22,.12),(-.118,.12),(-.118,.411)],iron,112)
    dark.cyl(-Z*.044,-Z*.041,.138,coal,36)
    for j in range(5):
        p=polar(tau*j/5,.196,.235)
        dark.cyl(p,p+.004*Z,.04,0x191815,21)
    for j in range(12):screw(polar(tau*j/12,.372,.11),.029)
    a=-.616
    u,v,_=frame(a)
    ink.lathe(O,Z,[(-.11,.557),(-.194,.648),(-.207,.804),(-.114,.903),(.107,.902),(.196,.838),(.234,.676),(.226,.584),(.14,.51),(.13,.51)],red,48,a-.666-pi/2,a+.666-pi/2,False)
    for s in (-1,1):
        for j in range(3):
            t=a+s*(.51+.071*j)
            box(polar(t,.716,.015),(.348,.133,.421-.061*j),red,t,.061)
        for j in range(2):
            v0=polar(a+s*(.189+.28*j),.64,.133)
            ink.cyl(v0,v0+Z*.118,.116,red,44,.092)
            screw(v0+Z*.118,.023)
    ink.rounded(.721*u+.235*Z,(.251,.766,.102),.046,red,frame(a))
    badge.label("SIM GT",.721*u+.287*Z,.464*v,-.084*u,0xffffff,True)
    screw(.739*u+.294*v+.29*Z,.029,c=iron)
    screw(.739*u-.294*v+.29*Z,.029,c=iron)

def intercooler():
    for i in range(32):
        p=(i-15.5)*Z*.025
        sheet.box(p,(1.625,.203,.01),pale)
    for i in range(82):
        x=(i-40.5)*.0198
        sheet.box(X*x,(.007,.193,.781),pewter)
    for s in (-1,1):
        box(X*.86*s,(.128,.233,.828),alloy)
        box(Z*.404*s,(1.713,.229,.033),pale)
        for k in range(4):
            x=.865*s
            screw(X*x-.118*Y+Z*(k-1.5)*.242,.022,-Y)
        p=.912*X*s+.24*Z*s
        rod.lathe(p,X*s,[(0,.081),(.052,.105),(.091,.104),(.092,.119)],alloy,42)
        dark.lathe(p,X*s,[(.081,.119),(.193,.119),(.193,.086),(.106,.086)],navy,38)
        rod.lathe(p,X*s,[(.13,.121),(.139,.128),(.161,.128),(.17,.121)],pale,32)
        box(.572*X*s+.445*Z,(.189,.178,.104),pewter)
        screw(.572*X*s+.498*Z,.043)
    badge.label("SIM GT",-.103*Y,.665*X,.131*Z,0x26282b,True)

def bucket():
    for s in (-1,1):
        p=X*.469*s
        sheet.rounded(p+.291*Y+Z*.394,(.864,.203,1.525),.151,0x34383b,(X,Y-.16*Z,Z+.16*Y),steps=5)
        dark.rounded(p+.21*Y+.345*Z,(.769,.192,1.376),.09,coal,(X,Y-.16*Z,Z+.16*Y))
        for j in range(4):
            dark.rounded(p+Y*.037+j*Z*.193,(.476,.168,.191),.073,seal,steps=4)
        dark.rounded(p-Y*.176-Z*.307,(.721,.873,.284),.121,black,steps=4)
        for k in (-1,1):
            q=p+X*.314*k
            ink.rounded(q+Y*.019+Z*.178,(.147,.369,1.236),.072,0xbb1618,(X,Y-.248*Z,Z+.248*Y))
            dark.rounded(q-Y*.186-Z*.237,(.149,.902,.394),.074,0x34353a)
            ink.rounded(q-Y*.088+Z*.644,(.178,.424,.237),.075,red)
            dark.rounded(p+.148*k*X+Y*.119+Z*.739,(.209,.121,.131),.046,0x111111)
        badge.label("SIM GT",p+Y*.078+Z*.921,.389*X,.078*Z,pale,True)
        rod.box(p-Z*.54,(.479,.457,.176),iron)
        for k in (-1,1):
            rod.box(p-Z*.61+X*.248*k,(.081,.981,.079),pewter)

def spring():
    for s in (-1,1):
        p=X*.303*s
        sheet.lathe(p,Z,[(-.788,.14),(-.705,.148),(-.641,.118),(.427,.113),(.44,.098),(.44,.079)],gold,52)
        for i in range(22):groove(p,.119,-.48+i*.016,pewter,.0041)
        rod.cyl(p+Z*.36,p+Z*.784,.074,pale,38)
        for z in (-.159,-.256,.65,.728):
            rod.lathe(p,Z,[(z-.047,.125),(z-.044,.226),(z-.033,.236),(z+.027,.236),(z+.033,.224),(z+.035,.088)],pewter if z>0 else 0x2958c2,64)
        ink.pipe([p+polar(t,.179,-.101+.109*t/tau) for t in seq(0,6.66*tau,250)],.034,0xddd220,13)
        screw(p+Z*.778,.063)
        for j in range(3):stud(p+polar(j*tau/3,.169,.757),.025)
        dark.lathe(p,Z,[(-.674,.145),(-.616,.146),(-.616,.001)],black,46)
        rod.cyl(p-Z*.857-Y*.093,p-Z*.857+Y*.093,.121,iron,38)
        dark.cyl(p-Z*.857-Y*.094,p-Z*.857+Y*.094,.081,coal,38)
        rod.cyl(p-Z*.857-Y*.095,p-Z*.857+Y*.095,.041,alloy,38)
def gearbox():
    for j in range(4):
        z=(j-1.5)*.333
        for k in (-1,1):
            p=.442*k*X+Z*z
            r=.422+k*(j-1.5)*.093
            rod.lathe(p,Z,[(-.094,.142),(-.094,r),(.086,r),(.096,r-.019),(.096,.162),(.143,.147),(.143,.044)],alloy,76)
            n=round(54*r)
            for a in seq(0,tau,n)[:-1]:
                sheet.box(p+polar(a,r+.009),(.068,.069,.179),pale,frame(a))
            for a in seq(0,tau,7)[:-1]:
                q=p+polar(a,r*.688,.096)
                dark.cyl(q,q+.002*Z,.109*r,0x181b1d,18)
            rod.cyl(p+Z*.074,p+Z*.164,.163,gold,48)
    for k in (-1,1):
        p=X*.442*k
        rod.cyl(p-Z*.763,p+Z*.809,.105,pewter,58)
        screw(p+Z*.805,.068)

def tyre(kind=0):
    for side in (-1,1):
        p=X*side*.29-Y*side*.101
        forward=X
        dark.lathe(p,forward,[(-.19,.573),(-.236,.594),(-.263,.647),(-.279,.755),(-.275,.84),(-.256,.888),(-.227,.916),(-.202,.922),(.202,.922),(.227,.916),(.256,.888),(.275,.84),(.279,.755),(.263,.647),(.236,.594),(.19,.573),(.145,.586),(.149,.617),(.219,.66),(.22,.82),(.19,.878),(-.19,.878),(-.22,.82),(-.22,.66),(-.149,.617),(-.145,.586),(-.19,.573)],0x494b50,116)
        for s in (-1,1):
            for r,z in [(.783,.28),(.625,.259),(.718,.279),(.864,.269)]:
                dark.lathe(p,s*X,[(z-.01,r-.009),(z+.002,r),(z,r+.004),(z-.006,r+.011)],0x5e5e5e,92)
            if kind in [2,3]:dark.lathe(p,s*X,[(.281,.812),(.281,.826)],0xce291f if kind==2 else 0xeeeeee,96)
        ink.label("SIM  GT",p+X*.288+Z*.742,.518*Y,.068*Z,0xf9f7ed,True)
        if kind in (0,1,4):
            for z in [-.141,-.022,.028,.147]:
                dark.lathe(p,X,[(z-.007,.923),(z+.007,.923)],0x131516,104)
            for j in range(58):
                a=tau*j/58
                for s in (-1,1):
                    q=p+Z*.925*cos(a)+Y*.925*sin(a)
                    u=cos(a)*Z+sin(a)*Y;v=u.cross(X)
                    d=[.21,.389,.01,.01,.768][kind]*s
                    dark.box(q+s*.162*X,(.241,.021,.005),coal,(X*cos(d)+v*sin(d),v*cos(d)-X*sin(d),u))
        else:
            dark.lathe(p,X,[(-.008,.923),(.008,.923)],0x484749,112)
def wing():
    for j in [-1,1]:
        p=X*.928*j
        sheet.rounded(p,(.035,.517,.298),.017,iron,(X,Y+Z*.176,Z-Y*.176),steps=4)
        ink.label("GT",p+j*.021*X,.211*Y*j,.079*Z,pale,True)
        q=X*.486*j
        rod.box(q-Z*.199+Y*.05,(.044,.151,.474),iron,(X,Y-Z*.264,Z+Y*.264))
        sheet.rounded(q-Z*.429,(.136,.43,.036),.015,iron)
        screw(q-Z*.418-Y*.145,.031);screw(q-Z*.418+Y*.142,.031)
    for i in range(22):
        x=(i-10.5)*.086
        y=.146*x*x; z=.09*x*x
        sheet.box(X*x+Y*y+Z*z,(.088,.421,.046),0x484954,(X,Y+Z*.124,Z-Y*.124))
        rod.box(X*x+Y*(y+.204)+Z*(z+.042),(.089,.045,.031),alloy)

def rim(style):
    if style:
        from forgings import forge
        forge(sheet,style-1,hardware=rod,bolts=True)
        # +X outboard in the vehicle, +Z up in the product light tent.
        for m in (sheet,rod):
            m.v=[(y*3.9,z*3.9,(x-.06)*3.9) for x,y,z in m.v]
        return
    rod.lathe(O,Z,[(-.45,.841),(-.45,.906),(-.431,.916),(-.417,.912),(-.396,.871),(.186,.869),(.204,.917),(.224,.917),(.237,.886),(.23,.846),(.188,.828),(-.45,.828)],pale,96)
    rod.lathe(O,Z,[(-.151,.134),(-.143,.31),(.107,.318),(.124,.295),(.142,.202),(.175,.184),(.181,.078),(.182,.032),(.14,.001)],iron,94)
    for j in range(5):
        a=j*tau/5
        q=polar(a,.224,.129)
        dark.cyl(q,q+Z*.006,.056,coal,23)
        screw(q+.006*Z,.031)
    n=[8,5,6,10,5][style]
    for j in range(n):
        a=tau*j/n
        for k in [-1,1] if style in (1,4) else [1]:
            d=k*(.25 if style==1 else .441 if style==4 else .264 if style==3 else 0)
            z=.112 if style==4 else .163
            path=[polar(a,.24,.062),polar(a+d*.15,.47,.049),polar(a+d,.874,z)]
            for i in (0,1):
                rod.beam(path[i],path[i+1],.101 if style in (1,4) else .158,.118,pale)
                rod.beam(path[i]+Z*.043,path[i+1]+Z*.043,.051 if style in (1,4) else .075,.055,alloy)
def paint(chip):
    sheet.lathe(O,Z,[(-.27,.916),(-.19,.963),(-.131,.957),(-.117,.911),(-.021,.905),(.017,.866),(.024,.838),(.037,.826)],iron,92)
    ink.lathe(O,Z,[(.017,.881),(.09,.871),(.184,.837),(.264,.771),(.375,.633),(.457,.448),(.527,.248),(.556,.007),(.557,.001)],chip,96)
    rod.lathe(O,Z,[(-.141,.961),(-.091,.965),(-.086,.891)],pale,90)

parts=[
    ('Ecu',ecu,(1.49,-3.22,2.88)),('Induction',filterkit,(1.68,-3.41,1.88)),
    ('Exhaust',exhaust,(2.72,-3.51,2.21)),('Turbo',turbo,(1.59,-2.51,3.18)),
    ('Flywheel',flywheel,(1.46,-2.72,3.65)),('Seat',bucket,(2.61,-4.23,1.72)),
    ('Discs',brakes,(1.11,-3.19,3.61)),('Intercooler',intercooler,(1.85,-3.14,1.24)),
    ('Coilovers',spring,(1.02,-3.42,1.23)),('Transmission',gearbox,(2.41,-3.32,2.62)),
    ('Spoiler',wing,(1.29,3.32,1.72))]
for i in range(5):
    parts.append(('Tyre'+str(i),lambda i=i:tyre(i),(2.51,-3.21,1.32)))
from forgings import designs
for i in range(len(designs)+1):
    parts.append(('Rim'+str(i),lambda i=i:rim(i),(.75,-1.13,3.88)))
for i in range(5):
    parts.append(('Coat'+str(i),lambda i=i:paint([0xfe2313,0x1675bc,0x444b50,0x6036ac,0xe0e7ec][i]),(1.65,-2.636,2.51)))
def setup():
    reset()
    prefs=bpy.context.preferences.addons['cycles'].preferences
    sc=bpy.context.scene
    sc.render.engine='CYCLES'
    if device=='METAL':
        prefs.compute_device_type='METAL'
        prefs.refresh_devices()
        for a in prefs.devices:a.use=a.type=='METAL'
        sc.cycles.device='GPU'
    sc.render.film_transparent=True
    sc.render.image_settings.file_format='PNG'
    sc.render.image_settings.color_mode='RGBA'
    sc.render.resolution_x=sc.render.resolution_y=width
    sc.render.resolution_percentage=100
    sc.render.threads_mode='FIXED';sc.render.threads=4
    sc.cycles.samples=samples
    sc.cycles.max_bounces=4
    sc.cycles.use_adaptive_sampling=True
    sc.cycles.adaptive_threshold=.036
    sc.cycles.use_denoising=True
    sc.render.use_persistent_data=True
    sc.cycles.sample_clamp_indirect=4.5
    sc.world=bpy.data.worlds.new('White booth')
    sc.world.use_nodes=True
    env=sc.world.node_tree.nodes['Background']
    env.inputs['Color'].default_value=(.239,.266,.317,1)
    env.inputs['Strength'].default_value=.986
    sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
    sc.view_settings.exposure=-.239
    cam=bpy.data.cameras.new('Tabletop');cam.type='ORTHO'
    eye=bpy.data.objects.new('Tabletop',cam)
    sc.collection.objects.link(eye);sc.camera=eye
    for label,p,sz,sy,energy,c in [
        ('Linen',(-2,-2,3),3.7,1.62,287,(1,.95,.855)),
        ('Tracing paper',(2.7,-.47,1.11),1.29,3.8,197,(.799,.893,1)),
        ('Strip',(-.146,1.83,3.29),2.99,.53,369,(1,1,1)),
        ('Back',(-3.9,.28,-1.23),1.071,5,174,(.871,.927,1)),
        ('Fill',(1.22,-4.17,-1.47),3,3,86,(1,.865,.75))]:
        light=bpy.data.lights.new(label,'AREA')
        light.shape='RECTANGLE';light.size=sz;light.size_y=sy
        light.energy=energy;light.color=c
        obj=bpy.data.objects.new(label,light)
        sc.collection.objects.link(obj)
        obj.location=vec(p);obj.rotation_euler=(-obj.location).to_track_quat('-Z','Y').to_euler()
    return sc

def run():
    global sheet,rod,dark,badge,ink,name
    sc=setup();groups=[];camera=sc.camera
    for i,(name,assemble,axis) in enumerate(parts):
        if selected and name not in selected:continue
        sheet,rod,dark,badge,ink=[Part(name+' '+id,name+' • '+id,name) for id in ('Cast','Turned','Seat','Badge','Paint')]
        assemble()
        allpts=[vec(v) for part in (sheet,rod,dark,badge,ink) for v in part.v]
        pt=Vector(((i%6-2)*3,(i//6-2)*3,0))
        loc=collection(name)
        for p,m,r in [(sheet,.735,.339),(rod,.931,.203),(dark,.031,.48),(badge,.217,.319),(ink,.389,.228)]:
            obj=p.bake()
            if not obj:continue
            obj.location=pt
            s=obj.data.materials[0].node_tree.nodes['Principled BSDF']
            if p is ink and name.startswith("Coat"):
                m=[.018,.735,.22,.352,.981][int(name[-1])]
                r=[.18,.25,.574,.227,.057][int(name[-1])]
                if name=='Coat3':
                    s.inputs['Thin Film Thickness'].default_value=493
            s.inputs['Metallic'].default_value=m
            s.inputs['Roughness'].default_value=r if name!="Seat" else .645
            if p is ink and name!='Coat2':
                s.inputs['Coat Weight'].default_value=.767
                s.inputs['Coat Roughness'].default_value=.109
        loc.hide_render=True
        rot=(-vec(axis)).to_track_quat('-Z','Y')
        pos=np.asarray([tuple(rot.inverted()@p) for p in allpts])
        delta=rot@vec(.5*(np.max(pos,axis=0)+np.min(pos,axis=0)))
        span=max(np.ptp(pos,axis=0)[:2])*1.104
        groups.append((name,loc,rot,pt+delta+norm(axis)*5.,span,pt))
    lights=[obj for obj in sc.objects if obj.type=='LIGHT']
    lightpos=[obj.location.copy() for obj in lights]
    for idx,(name,loc,rot,target,span,pt) in enumerate(groups):
        camera.data.ortho_scale=span;camera.rotation_euler=rot.to_euler();camera.location=target
        for obj,p in zip(lights,lightpos):obj.location=pt+p
        loc.hide_render=False
        sc.render.filepath=str(dest/('Part'+name+'.png'))
        if idx==0 and not selected:
            bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'Showpieces.blend'),compress=True)
        print("ART PLATE",name,flush=True)
        bpy.ops.render.render(write_still=True)
        loc.hide_render=True
if __name__=='__main__':
    width=int(sys.argv[1]);samples=int(sys.argv[2]);device=sys.argv[3]
    selected=set(sys.argv[4:])
    dest=ROOT/'Assets/Resources/Insignia'
    if selected:dest=ROOT/'.work/Parts'
    dest.mkdir(exist_ok=True,parents=True)
    run()
