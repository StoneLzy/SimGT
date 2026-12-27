"""Standing version of the pilot's Nomex suit for the profile studio.
The helmet, collar and dye channels are shared with driver.py. Z-up in
Blender, +Y forward, head pivot at eye level. Units are metres.
"""
from driver import *
from people import ell
angles=np.linspace(0,2*pi,40,endpoint=False)
deep=0x141920
trim=0x363f4e

def garment(m,levels,edge=.012,seed=0):
    # levels=(x,y,z,rx,ry). Add irregular folds with narrow rolled seams.
    def place(row,t,o=0):
        x,y,z,w,d=row
        u=(.39*sin(z*39+t*4+seed)+.22*cos(t*7-z*83)+.33*sin(t*3+z*35))
        e=1+u*edge
        return Vector((x+cos(t)*(w*e+o),y+sin(t)*(d*e+o),z+edge*.018*cos(t*3+z*51)))
    m.grid([[place(r,t) for t in angles] for r in levels],
        lambda j,i:tone(navy,.986+.041*sin(i*.62+j*2.9)),loop=True)
    return place

def jumpsuit():
    reset()
    m=Part('Overalls','Suit','Portrait')
    rings=[(.785,.109,.074,-.012),(.804,.161,.092,-.005),(.845,.177,.122,0),
        (.90,.186,.124,0),(.94,.177,.125,0),(.959,.185,.127,0),(.973,.181,.118,0),
        (.988,.182,.119,0),(1.013,.17,.112,0),(1.054,.164,.108,0),
        (1.082,.175,.117,.002),(1.096,.167,.119,.004),(1.11,.177,.113,.004),
        (1.123,.166,.118,.002),(1.162,.172,.114,0),(1.217,.182,.117,0),
        (1.268,.191,.128,.001),(1.313,.199,.134,0),(1.348,.208,.128,-.002),
        (1.372,.222,.118,-.006),(1.397,.216,.108,-.008),(1.42,.202,.098,-.013),
        (1.434,.182,.092,-.012),(1.444,.159,.088,-.008),(1.452,.12,.083,-.004),
        (1.476,.081,.071,0),(1.512,.079,.07,.011)]
    body=[(0,y,z,w,d) for z,w,d,y in rings]
    f=garment(m,body,.037)
    def ribbon(a,b,c,rows=body,offset=.0019):
        m.grid([[f(q,t,offset) for t in seq(a,b,6)] for q in rows],c,loop=False)
    for side in (-1,1):
        center=pi if side==-1 else 0
        ribbon(center-.36,center+.36,deep,body[1:-5])
        ribbon(center-.264,center-.11,acid,body[3:-5])
        for d in [-.38,.36]:
            m.pipe([f(q,center+d,.002) for q in body[2:-5]],.0026,white,6)
        # Tailored seams with a narrow illuminated piping.
        for face in [1,-1]:
            for w in (.41,.832):
                a=face*pi*.5+side*w
                m.pipe([f(q,a,.0012) for q in body[5:-4]],.00185,trim,6)
        # Epaulet follows the shoulder.
        m.rounded((side*.15,-.003,1.433),(.062,.164,.016),.006,ink,
            (X*side-Z*.141,Y,Z+X*side*.141),3)
        m.pipe([Vector((side*.129,d,1.444)) for d in [-.064,.03,.069]],.003,acid,7)
    for side in [-1,1]:
        m.pipe([f(q,pi*.5+side*.064,.003) for q in body[8:]],.0026,ink,7)
    ribbon(1.545,1.596,deep,body[8:])
    for q in body[9:23]:
        for a in [.128,1.052,2.101,3.22,4.23,5.28]:
            m.pipe([f(q,a+t,.0015) for t in seq(.0,.035,2)],.0015,soft,5)
    # Waist adjuster strap and collar.
    for z,r,d,c in [(1.026,.177,.121,ink),(1.467,.115,.105,navy)]:
        rows=[(0,0,z+t,r+w,d+w) for t,w in [(-.035,-.004),(-.033,.002),(-.03,.004),(.023,.004),(.028,.004),(.033,.002),(.034,-.006)]]
        m.grid([[f(v,t) for t in angles] for v in rows],lambda j,i:acid if j==4 else c,loop=True)
    m.rounded((.024,.13,1.025),(.116,.016,.049),.007,trim)
    m.label("SIMGT",(.022,.14,1.026),-X*.087,Z*.018,white,True)
    m.rounded((0,.106,1.45),(.022,.013,.041),.004,silver)
    # Chest embroidery, sewn on flatter fabric panels.
    for s in (-1,1):
        p=Vector((s*.092,.115,1.333))
        tangent=norm(-X+Y*s*.409)
        normal=norm(Y+X*s*.409)
        m.rounded(p,(.117,.011,.065),.005,deep,(tangent,-normal,Z),3)
        m.label("SIMGT" if s==1 else "MERIDIAN",p+normal*.0066+Z*.008,tangent*.094,Z*.018,white,True)
        for g in range(3):
            m.plane(p+normal*.0068-Z*.012+tangent*((g-1)*.032),tangent*.028,Z*.005,[acid,white,trim][g])
    m.label("MERIDIAN",(0,-.14,1.314),X*.214,Z*.036,white,True)
    # Shoulders, arms, elbow gussets and cuffs, relaxed driving gloves.
    gloves=Part("Gauntlets","Suit","Portrait")
    for s in (-1,1):
        arm=[(1.431,.196,-.019,.027),(1.413,.201,-.021,.055),(1.381,.203,-.023,.073),
            (1.347,.205,-.02,.079),(1.3,.213,-.02,.076),(1.258,.221,-.023,.071),
            (1.204,.235,-.029,.069),(1.178,.242,-.035,.068),(1.163,.243,-.036,.072),
            (1.151,.245,-.036,.065),(1.137,.248,-.038,.069),(1.119,.253,-.04,.06),
            (1.102,.256,-.039,.065),(1.084,.259,-.038,.054),(1.068,.261,-.033,.061),
            (1.035,.257,-.019,.062),(1.004,.255,.001,.059),(.982,.253,.019,.055),
            (.956,.252,.036,.051),(.933,.251,.048,.055),(.912,.25,.061,.049),
            (.878,.248,.079,.043),(.834,.248,.089,.038),(.805,.246,.097,.034)]
        rows=[(s*x,y,z,r*.903,r) for z,x,y,r in reversed(arm)]
        a=garment(m,rows,.073,s*7)
        t0=0 if s>0 else pi
        for start,finish,col in [(-.23,.17,ink),(-.149,.066,acid),(.158,.213,white)]:
            m.grid([[a(r,t0+t,.0018) for t in seq(start,finish,4)] for r in rows[3:-2]],col)
        for row in [4,5,17,18]:
            m.pipe([a(rows[row],t,.0025) for t in angles],.0038,acid if row%2==0 else white,7,True)
        gloves.grid([[a(r,t,.0027) for t in angles] for r in rows[:6]],lambda j,i:ink if j in (0,2) else navy,loop=True)
        palm=Vector((s*.247,.106,.764))
        ell(gloves,palm,(.074,.106,.143),navy,21)
        for q in range(4):
            start=palm+Y*(.033-q*.021)-Z*.044
            mid=start+Vector((-s*.011,.005,-.047+(q==3)*.01))
            end=mid+Vector((-s*.024,-.005,-.022))
            segment(gloves,start,mid,.012,.011,ink,11)
            segment(gloves,mid,end,.011,.009,navy,11)
        segment(gloves,palm+Y*.03,palm+Vector((-.031*s,.057,-.062)),.018,.013,navy,13)
        m.rounded(palm+X*s*.034,(.006,.061,.066),.002,deep)
        m.label("GT",palm+X*s*.038,Y*s*.037,Z*.022,white,True)
        # Hip panels, floating knees, boots with ribbed soles.
        rows=[(s*x,y,z,r,r*d) for z,x,y,r,d in [
            (.093,.164,-.025,.057,1.1),(.147,.164,-.019,.061,1.08),(.19,.161,-.015,.066,1.13),
            (.222,.159,-.021,.073,1.07),(.236,.158,-.022,.068,1.08),(.308,.154,-.013,.073,1.11),
            (.392,.145,.003,.07,1.15),(.448,.14,.008,.069,1.17),(.475,.137,.012,.078,1.14),
            (.501,.135,.012,.074,1.15),(.534,.133,.011,.079,1.19),(.556,.13,.008,.078,1.2),
            (.616,.122,.002,.088,1.2),(.718,.111,.002,.093,1.2),(.792,.098,0,.094,1.29),
            (.858,.093,0,.097,1.28),(.916,.093,0,.082,1.16)]]
        f2=garment(m,rows,.057,s*5)
        for u,v,c in [(-.31,.2,deep),(.2,.25,white),(-.019,.106,acid)]:
            m.grid([[f2(q,t+t0,.0019) for t in seq(u,v,4)] for q in rows[1:-1]],c)
        foot=Vector((s*.164,.035,.049))
        m.rounded(foot-Z*.029,(.124,.292,.037),.017,black)
        m.rounded(foot+Z*.013,(.121,.285,.089),.034,ink,steps=4)
        ell(m,foot-Y*.066+Z*.054,(.131,.159,.196),deep,19)
        for l in range(5):
            m.beam(foot+Vector((-.041,.0+l*.018,.071-l*.005)),foot+Vector((.043,.008+l*.018,.071-l*.005)),.007,.004,soft)
        m.pipe([foot+Vector((s*.062,u,.017+.014*sin(u*26))) for u in seq(-.129,.12,17)],.0037,acid,7)
    m.bake();gloves.bake()
    save("Overalls",(0,0,1.15),2.25)

if __name__=="__main__":jumpsuit()
