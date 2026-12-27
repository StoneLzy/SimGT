"""Ferrari 458 Spider. Metre-scale shut roof for rain and the garage.

The donor has the roof down. All arcs are independently authored and
matched to transverse sections measured on its header and flying buttresses.
+Y points to the front. Every other body part keeps its original origin.
"""
from geometry import *
from scipy.interpolate import PchipInterpolator

def close_height(z):return z-.055*max(0,z-.8)
def register(keep):
    # The catalogue height is measured over the crown, not the open
    # windscreen. Adjust the daylight opening only, above the belt.
    for (base,material),items in keep.items():
        if base.startswith('OEM'):continue
        for p,n,uv,ix,tint in items:
            upper=p[:,2]>.8
            p[upper,2]=.8+(p[upper,2]-.8)*.945
            n[upper,2]/=.945
            if base=='Shell' and material=='Interior':
                # Leave clearance for the weather strip over the upholstered
                # hoop caps. Keep the painted flying buttresses unchanged.
                height=np.clip((p[:,2]-1.023)/.057,0,1)
                fore=np.clip((.133-np.abs(p[:,1]+.387))/.049,0,1)
                outboard=np.clip((np.abs(p[:,0])-.31)/.081,0,1)
                p[:,2]-=.0077*height*fore*outboard
            n[upper]/=np.maximum(1e-7,np.linalg.norm(n[upper],axis=1,keepdims=True))
def profile(keys):
    return PchipInterpolator(*zip(*keys),extrapolate=True)
# Height at transverse x measured at Y = 0.334 m and Y = -0.451 m.
header=profile([(0,1.211),(.10,1.208),(.22,1.203),(.30,1.199),(.40,1.186),(.48,1.172),
                (.52,1.162),(.56,1.15),(.585,1.137),(.60,1.129),(.615,1.117),(.628,1.102)])
aft=profile([(0,1.182),(.176,1.18),(.31,1.169),(.41,1.155),(.48,1.142),(.515,1.137),
             (.56,1.127),(.60,1.106),(.626,1.083)])
def span(t):return .609+.016*sin(pi*t)+.007*t
def dome(u,t):
    # Hermite loft with independent slopes on the two rails. Right and
    # left are evaluated in one patch to preserve a smooth highlight.
    width=span(t)
    x=u*width
    front=close_height(float(header(abs(u)*.616)))
    back=close_height(float(aft(abs(u)*.609)))
    departure=.153-.076*abs(u)**3
    arrival=-.125+.046*abs(u)**3
    z=mix(back,front,t*t*(3-2*t))+t*(1-t)*((1-t)*departure-t*arrival)
    y=mix(-.452+.013*abs(u)**6,.335,t)
    return Vector((x,y,z))
_peak=max(dome(0,t).z for t in seq(0,1,800))
def cap(u,t):
    p=dome(u,t)
    p.z+=(1.211-_peak)*16*t*t*(1-t)*(1-t)
    return p
def build():
    # Visible skins, shut lines, head lining and movable window glass
    # are separate to support lighting on both sides of the shell.
    body=Part('Hardtop roof','Paint','Retractable hardtop')
    seals=Part('Hardtop seals','Trim','Retractable hardtop')
    inside=Part('Hardtop suede','Interior','Retractable hardtop')
    glass=Part('Hardtop glass','Glass','Retractable hardtop')
    paint=0xc91718;dark=0x131618
    xs=seq(-1,1,52)
    joint=.337
    def slit(u):return joint+.056*(1-u*u)
    for back in (True,False):
        rows=[]
        for t in seq(0,1,15 if back else 24):
            rows.append([cap(x,mix(0,slit(x)-.0026,t) if back else mix(slit(x)+.0026,1,t)) for x in xs])
        body.grid(rows,paint,hint=Z)
        for edge in [rows[0],rows[-1]]:
            body.grid([edge,[p-Z*.008 for p in edge]],paint,hint=Y if edge is rows[-1] else -Y)
    for t in [lambda x:0,slit,lambda x:1]:
        seals.pipe([cap(x,t(x))-Z*.0039 for x in xs],.0046,dark,8)
    inside.grid([[cap(x,t)-Z*(.029-.010*x**4) for x in xs] for t in seq(-.014,1.016,27)],0x393b40,hint=-Z)
    for sign in [-1,1]:
        rim=[cap(sign,t) for t in seq(0,1,39)]
        body.grid([rim,[p+sign*X*.002-Z*.005 for p in rim],[p-Z*.016-sign*X*.005 for p in rim]],paint,hint=X*sign)
        seals.pipe([p-sign*X*.003-Z*.018 for p in rim],.0085,dark,8)
        inside.pipe([p-sign*X*.017-Z*.022 for p in rim],.013,0x323436,9)
        # Geometric transition to the existing roll hoops on the rear deck.
        # The small transverse backlight sits below a turned return flange.
        arch=[]
        for i in seq(0,1,14):
            roof=cap(sign*(.636+.364*i),0)
            lower=Vector((sign*(.373+.343*i),-.411-.044*sin(i*pi),close_height(.98+.148*sin(pi*i))))
            arch.append((roof,lower))
        body.grid([[a.lerp(b,t)-Y*(.014*sin(pi*t)) for a,b in arch] for t in seq(0,1,12)],paint,hint=-Y)
        inside.grid([[a.lerp(b,t)+Y*.013 for a,b in arch] for t in seq(0,1,8)],0x17191b,hint=Y)
        # Window sill, A and B pillars. The downturned ends of both
        # window seals are continuous, including at full steering lock.
        beltX=profile([(-.42,.7),(-.34,.727),(-.24,.751),(-.1,.77),(.1,.787),(.3,.804),
                        (.56,.806),(.8,.803),(.938,.781)])
        beltZ=profile([(-.42,.954),(-.33,.931),(-.24,.909),(-.1,.887),(0,.875),(.25,.846),
                        (.35,.832),(.56,.808),(.80,.789),(.94,.782)])
        pillarX=profile([(.335,.615),(.36,.625),(.415,.643),(.50,.674),(.612,.712),(.735,.755),(.829,.787),(.902,.789)])
        pillarZ=profile([(.335,1.0815),(.36,1.075),(.415,1.049),(.50,1.011),(.612,.956),(.735,.882),(.829,.819),(.902,.774)])
        def pane(t,u):
            # u goes from the belt to the header. A shallow cylindrical
            # bow catches the horizontal reflection of the track fencing.
            rail=cap(sign,mix(.044,1,t))-Z*.018
            y0=mix(-.401,.902,t)
            sill=Vector((sign*(float(beltX(y0))+.004),y0,close_height(float(beltZ(y0))-.011)))
            p=sill.lerp(rail,u)
            p.x+=sign*.014*sin(pi*u)
            y=mix(.902,.335,u)
            p.x+=sign*t**3*(float(pillarX(y))-mix(float(beltX(.902))+.004,.616,u)-.014*sin(pi*u))
            p.z+=t**3*(float(pillarZ(y))-mix(close_height(float(beltZ(.902))-.011),cap(1,1).z-.018,u))
            return p
        rows=[[pane(t,u) for t in seq(0,1,40)] for u in seq(0,1,16)]
        glass.grid(rows,0x96a9ac,hint=sign*X)
        seals.pipe(rows[0],.0062,dark,8)
        seals.pipe(rows[-1],.0058,dark,8)
        for j in (0,-1):
            edge=[row[j] for row in rows]
            seals.pipe(edge,.008,dark,8)
        # Fill the trailing corner between the pillar, acoustic seal
        # and wing. Keep a small black frit around the side glass.
        sideRear=[row[0] for row in rows]
        sideFront=[row[-1] for row in rows]
        body.grid([[p-Y*w for w in [0,.012,.035,.057]] for p in sideRear],paint,hint=sign*X)
        inside.grid([[p-Y*w-X*(sign*.007) for w in [0,.025,.057]] for p in sideRear],0x191b1e,hint=-sign*X)
        # Return to the inboard face of the A pillar under its trim.
        inside.grid([[p,p-sign*X*.011+Z*.008,p-sign*X*.034+Z*.017+Y*.015]
                     for p in sideFront],0x1c2024,hint=-sign*X)
    rail=[cap(x,0) for x in xs]
    body.grid([rail,[p-Z*.029+Y*.002 for p in rail]],paint,hint=-Y)
    inside.grid([[p+Y*.018 for p in rail],[p+Y*.016-Z*.037 for p in rail]],0x191b1f,hint=Y)
    seals.pipe([p-Z*.031 for p in rail],.006,dark,8)
    rows=[]
    for t in seq(0,1,8):
        row=[]
        for x in seq(-1,1,35):
            top=cap(x*.666,0)-Z*.031+Y*.01
            low=Vector((x*.416,-.392+.011*(1-x*x),close_height(.947+.011*abs(x))))
            row.append(low.lerp(top,t))
        rows.append(row)
    glass.grid(rows,0x6e7f86,hint=-Y)
    for j in (0,-1):seals.pipe([r[j] for r in rows],.009,dark,8)
    seals.pipe([cap(x,1)-Z*.014 for x in xs],.013,dark,8)
    for p in (body,seals,inside,glass):p.bake()
