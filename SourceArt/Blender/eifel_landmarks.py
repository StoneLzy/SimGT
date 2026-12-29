"""T13, Nürburg, Breidscheid and the forest. Shared by the three racing layouts.
XY in the same metric survey frame as eifel_data.py. The aerial and map fix
ground plans; everything above the ground is an authored approximation.
"""
from circuits import *
from collections import defaultdict
import shapely as shp
from eifel import dem
from eifelring import sections

PLASTER=(0xd8d6c6,0xf1e9da,0xe3dccc,0xd0ccc0,0xc29679,0xb9b7ae,0xe2dfdb,0xd3c3a3)
ROOFS=(0x555659,0x68707a,0x84493c,0x5d6264,0x454950,0x675452,0x793f32)
STONE=(0x8e8174,0x988e7f,0x938477,0xafa597,0x827767)
COAT=(0x172236,0x2b5364,0xaaa095,0xa6392e,0x939a9b,0x60656b,0xe7e5e1,0x475052)

def plan(l,w,d,extra=0):
    return shp.Polygon([l(i*(w*.5+extra),j*(d*.5+extra))[:2]for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]])

def height(c,xy):
    return float(c.ground(np.asarray(xy[:2])[None,:])[0])

def keep(c):
    """Basalt keep, shield wall, surviving curtain and bailey towers."""
    m=c.n.part('Nürburg • Bergfried and curtain walls','World','Village')
    rng=Random(1217)
    features={item['id']:np.asarray(item['points']) for item in c.data if item['kind'] in ('building','ruins')}
    ring=features[31010481]
    c.noWood.append(shp.Polygon(ring).buffer(5))
    def rampart(xy,top,width,breaches=()):
        z=c.ground(xy)
        for i,(a,b) in enumerate(zip(xy[:-1],xy[1:])):
            if i in breaches:continue
            base=min(z[i:i+2])-4.2
            l=Local((*((a+b)/2),base),b-a)
            span=float(np.linalg.norm(b-a));count=math.ceil(span/3)
            for k in range(count):
                y=span*((k+.5)/count-.5)
                h=top-base+rng.uniform(-1.,.94)
                l.box(m,0,y,h*.5,width,span/count+.2,h,rng.choice(STONE))
                if rng.random()<.3:l.box(m,0,y,h+.42,width*.91,span/count*.62,.87,rng.choice(STONE))
    rampart(ring,233.3,1.85,(5,9))
    rampart(np.array([(373,1189),(378,1171),(395,1166),(417,1188),(398,1195),(382,1191),(373,1189)]),242.3,2.5,(3,))
    for idx,way in enumerate([420780891,437726515,437726516,437726517,437726518,437726519,437726520]):
        shell=features[way][:-1]
        p=np.mean(shell,axis=0)
        r=np.ptp(shell,axis=0).mean()*.506
        ground=height(c,p)
        base=Vector((*p,ground))
        h=20.0 if idx==0 else [0,10,14,11,8,10,11][idx]
        cuts=36 if not idx else 16
        m.lathe(base,Z,[(-5,r*1.21),(2,r*1.09),(3,r),(h-.81,r*.93),(h-.7,r),(h,r),(h,r*.69),(h-2,r*.67)],rng.choice(STONE),cuts)
        m.cyl(base+Z*(h-2.4),base+Z*(h-2.),r*.68,0x453f3c,cuts)
        for i in range(cuts//2):
            a=i*4*pi/cuts
            t=Local(base,(cos(a),sin(a)))
            if not idx or rng.random()<.75:t.box(m,0,r*.838,h+.39,r*.196,r*.29,.91,rng.choice(STONE))
            if i%2==1:t.box(m,0,r*.988,h-4.65,.31,.18,1.15,0x2d2826)
        if not idx:
            m.cyl(base+Z*h,base+Z*(h+5.1),.087,0x676966,8)
            for j,col in enumerate([0xe5bb41,0xc63222,0x292628]):
                m.box(base+Vector((1.25,0,h+3.82+j*.46)),(2.5,.071,.46),col)
    m.bake()

def houses(c):
    """Follow the major axis of each actual building. Street-facing gables,
    chimneys, roof pitch and windows are only built close to the track."""
    rng=Random(1527)
    groups=defaultdict(list)
    for obj in c.data:
        if obj['kind']!='building' or obj['type'] in ('grandstand','roof') or len(obj['points'])<4:continue
        poly=shp.Polygon(obj['points']).convex_hull
        if poly.area<14:continue
        # GEOS may evaluate a zero-length segment on collinear survey data.
        with np.errstate(divide='ignore',invalid='ignore'):
            rect=shp.minimum_rotated_rectangle(poly)
        if rect.is_empty or rect.geom_type!='Polygon' or not np.isfinite(rect.bounds).all():continue
        pt=np.array(rect.exterior.coords)[:4]
        x,y=p=pt.mean(axis=0)
        if (x-398)**2+(y-1187)**2<65**2:continue
        # The paddock, visitor centre and historic workshops have their
        # own detailed meshes, including the trackside entrances.
        if -1300<x<260 and -1110<y<202:continue
        if y<0 and x>-50:continue
        if c.g.tree.query(p)[0]<73:continue
        dist,clear,_=c.corridor(np.vstack((pt,p,(pt+np.roll(pt,1,axis=0))*.5)))
        if clear.min()<2.3 or dist.min()>720:continue
        if not np.all(np.isfinite(c.ground(pt))):continue
        if any(poly.intersects(q) for q in c.noWood[:4]):continue
        groups[(int(x//305),int(y//305))].append((pt,p,obj,dist.min()))
    total=0
    for objects in groups.values():
        wall=c.n.part('Villages • pitched roofs','World','Village')
        front=c.n.part('Villages • joinery','Window','Village')
        for pt,p,obj,d in objects:
            z=c.ground(pt);h=float(np.median(z))
            pt1=pt[1]-pt[0];pt2=pt[2]-pt[1]
            if np.linalg.norm(pt1)>np.linalg.norm(pt2):pt1,pt2=pt2,pt1
            w=float(np.linalg.norm(pt1));l=float(np.linalg.norm(pt2))
            if w<1.6:continue
            house=Local((*p,h),pt2)
            low=min(-1,z.min()-h-1.)
            levels=1 if w<6 else 3 if w>15 else rng.choice([1,2,2,2,2,3])
            try:levels=int(obj.get('building:levels',levels))
            except ValueError:pass
            top=max(2,min(5,levels)*2.91+1,z.max()-h+.6)
            tint=rng.choice(PLASTER)
            box=obj['type'] in ('garage','industrial','commercial','garages','retail') or w>18
            if box and w<6:top=3.6
            house.box(wall,0,0,(top+low)*.5,w,l,top-low,tint)
            if box:
                house.box(wall,0,0,top+.12,w+.46,l+.46,.46,rng.choice(ROOFS))
                if d<210:
                    sign=1 if house.r.dot(vec((*c.n.p[c.n.tree.query(p)[1]],0))-house.o)>0 else -1
                    mask=rng.choice([0x254665,0x1f242e,0xb33923,0x707a80])
                    house.box(wall,sign*w*.5,0,top-.6,.28,l,1.11,mask)
                    if d<135 and l>15:
                        house.panel(wall,sign*(w*.5+.13),0,top-1.32,sign,min(l*.9,23),2.38,
                            rng.choice(('TEST CENTRE','WERKSTATT','MOTORSPORT','SPORT TECHNIK','RENNTECHNIK')),mask,white,False)
                    n=max(1,int(l/5.9))
                    for i in range(n):
                        y=l*((i+.5)/n-.5)
                        house.box(front,sign*w*.5,y,top*.29,.12,l*.78/n,top*.495,0x546674,.1)
            else:
                a,b=w*.5+.25,l*.5+.31
                pitch=rng.uniform(.54,.88)
                rise=min(6.,a*pitch)
                color=rng.choice(ROOFS)
                for side in (-1,1):
                    wall.face([house(side*a,-b,top-.14),house(side*a,b,top-.14),
                        house(0,b,top+rise),house(0,-b,top+rise)],color,hint=Z)
                    wall.face([house(-a,side*(b-.25),top-.32),house(a,side*(b-.25),top-.32),
                        house(0,side*(b-.25),top+rise)],tint,hint=house.f*side)
                    if d<225:
                        for i in range(min(4,max(1,int(l/3.28)))):
                            for j in range(min(levels,3)):
                                y=l*((i+.5)/min(4,max(1,int(l/3.28)))-.5)
                                panel=house(w*.5*side+side*.04,y,top-1.72-2.96*j)
                                front.plane(panel,house.f*1.26*side,Z*1.38,0x4d555b)
                        if d<134:
                            front.plane(house(0,side*(b-.207),top+rise*.24),-side*house.r*1.09,Z*1.07,0x434649)
                            house.box(wall,0,side*(b-.275),top-.48,w,.178,.26,0xc7beaf)
                if d<220:
                    house.box(wall,.26*w,.26*l,top+rise*.51,.7,.69,rise+1.46,rng.choice(STONE))
                if obj['type']=='church':
                    tower=house(0,l*.43)
                    wall.cyl(tower,tower+Z*18,3.9,tint,8)
                    wall.cyl(tower+Z*18,tower+Z*30,4.15,0x454957,8,.11)
            total+=1
        wall.bake();front.bake()
    print('Village footprints',total,flush=True)

def roads(c):
    """Roads under the bridges follow ground level, not the racecourse.
    Ease under the banks at abutments to avoid co-planar road overlaps."""
    groups=defaultdict(list)
    for obj in c.data:
        if obj['kind']!='road' or len(obj['points'])<2:continue
        kind=obj['type']
        if kind=='service' and obj.get('tunnel'):continue
        width={'primary':7.34,'secondary':6.7,'tertiary':6.2,'residential':5.34,'unclassified':4.34}.get(kind,3.68)
        shape=np.array(obj['points'])
        d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(shape,axis=0),axis=1))]
        if d[-1]<2.1:continue
        t=np.linspace(0,d[-1],max(2,1+int(d[-1]/3.35)))
        p=np.column_stack([np.interp(t,d,x)for x in shape.T])
        near,clear,h=c.corridor(p)
        fwd=np.gradient(p,axis=0)
        right=np.c_[fwd[:,1],-fwd[:,0]]/np.maximum(.001,np.linalg.norm(fwd,axis=1))[:,None]
        # Leave the primary circuit uninfluenced at every grade crossing.
        edges=np.stack([p+right*a for a in [-width*.5,width*.5]],axis=1)
        z=c.ground(edges.reshape(-1,2)).reshape(-1,2)
        valid=np.isfinite(z).all(axis=1)&(clear>width*.55+.8)&(near<(105 if kind=='service' else 325))
        if kind=='service':valid&=~((p[:,1]<365)&(p[:,0]<299))
        for lo,hi in sections(valid):
            if hi-lo<2:continue
            span=p[lo:hi]
            c.noWood.append(shp.LineString(span).buffer(width*.5+.92))
            for start in range(lo,hi-1,46):
                k=slice(start,min(hi,start+47));x,y=p[start]
                groups[int(x//315),int(y//315)].append((edges[k],z[k],width))
    for key,segments in groups.items():
        m=c.g.part('Country lanes','Paddock','Village')
        paint=c.g.part('Country lanes • centre dashes','World','Village')
        for pts,z,width in segments:
            deck=np.concatenate((pts,z[:,:,None]+.09),axis=2)
            m.grid(deck,0x868686 if width>5 else 0xb4b1aa,lambda i,j:(j*width*.25,i*.8),hint=Z)
            if width>6.3:
                for i in range(0,len(deck)-1,3):
                    l,r=deck[i:i+2]
                    a,b=(l[0]+l[1])*.5,(r[0]+r[1])*.5
                    v=(l[1]-l[0])*(.065/width)
                    paint.face([a-v+[0,0,.035],a+v+[0,0,.035],b+v+[0,0,.035],b-v+[0,0,.035]],0xb9b8ad,hint=Z)
        m.bake();paint.bake()

def spectators(m,l,rng,x,y,z,sign=1,standing=True):
    # Atlas horizontal axis follows a real terrace rather than the camera.
    u=rng.randrange(16)/16.;v=(2 if standing else rng.randrange(2))*.25
    h=rng.uniform(1.78,2.11)
    axis=norm(l.f*sign+l.r*rng.uniform(-.38,.38))
    m.plane(l(x,y,z+.5*h),axis*(h*.5),Z*h,tone(white,rng.uniform(.68,.97)),
            [(u+.0007,v+.001),(u+.0618,v+.001),(u+.0618,v+.249),(u+.0007,v+.249)])

def t13(c):
    """Separate sloping bays, open roof terrace and the short T13 pit."""
    n=c.n;rng=Random(1983)
    m=n.part('Tribüne 13 • service bays')
    g=n.part('Tribüne 13 • observation room','Window')
    seats=n.part('Tribüne 13 • public','Crowd','Grandstand')
    pit=n.part('Tribüne 13 • apron','Paddock','Village')
    c.noWood.append(shp.LineString([n.pos(s,26)[:2]for s in range(5,149,8)]).buffer(13.2))
    stations=np.arange(-7,157)
    edge=n.pos(stations,n.pit[stations]+6.8,-.028)
    far=n.pos(stations,np.full(len(stations),27.),-.04)
    pit.grid(np.stack([edge,far],axis=1),0xd9d9d5,lambda j,i:(i*6,j*.24),hint=Z)
    for i in range(10):
        s=13+i*13
        l=n.frame(s,24.66)
        l.box(m,.05,0,-1.33,12,13.75,10.34,0xb4b0a5)
        l.box(m,-6.,0,1.82,.36,13.48,3.68,0xdfd9cb)
        for j in (-1,1):
            y=j*3.26
            l.box(m,-6.19,y,1.62,.22,5.87,3.23,carbon)
            l.box(m,-6.29,y,1.64,.12,5.65,3.13,rng.choice((0x959596,0xa8abaa,0xa5a5a2)))
            l.box(g,-6.366,y,1.77,.04,5.37,.57,0x474e50)
            for off in (-1.39,0,1.39):l.box(m,-6.4,y+off,1.77,.03,.053,.58,0xb6b6ae)
            l.panel(m,-6.27,y+2.92,2.63,-1,.50,.45,str(2*i+(1 if j<0 else 2)),red,white,False)
        l.box(m,0,0,3.74,13.4,13.92,.42,0xc5c2b7)
        l.box(m,-6.74,0,3.78,.16,13.96,.14,0x633432)
        if i in (0,9):
            l.box(m,-.32,0,5.31,10.96,11.1,3.1,0xb3aba3)
            l.box(g,-5.89,0,5.64,.46,10.8,1.5,0x516065)
            for y in np.linspace(-5.24,5.24,8):l.box(m,-6.137,y,5.62,.068,.081,1.53,0xb4b5b2)
            l.box(m,-.21,0,7.04,12.8,12.38,.42,slate)
            l.panel(m,-5.99,0,4.43,-1,9.68,.84,'TRIBÜNE 13' if i==0 else 'NORDSCHLEIFE',0x32383a,white,False)
        else:
            for row in range(9):
                x=-4.27+row*.953
                z=4.08+row*.415
                l.box(m,x,0,(z+3.75)*.5,1.04,13.65,z-3.75,0xb3afa7)
                l.box(m,x-.29,0,z+.054,.39,12.25,.13,0x7e6f64)
                for y in np.linspace(-5.58,5.58,15):
                    if rng.random()<.8:spectators(seats,l,rng,x-.03,y,z-.31,-1,False)
            l.box(m,4.62,0,7.83,.14,13.58,1.23,0x7c7e76)
            for y in (-5.8,5.8):l.box(m,4.41,y,8.65,.12,.14,2.26,slate)
        for y in (-6,-3,0,3,6):l.box(m,-6.42,y,4.47,.055,.055,1.01,steel)
        for z in (4.28,4.95):l.box(m,-6.42,0,z,.073,13.72,.054,steel)
        if i in (2,5,7):l.panel(m,-6.45,0,4.46,-1,11.84,.84,*logos[i])
    for s,sign in ((18,-1),(148,-1),(160,1)):
        l=n.frame(s,n.wall(s,sign)+sign*2.2 if sign<0 else 19)
        l.box(m,0,0,.6,2.8,4.75,4.1,0xe1e2df)
        l.box(g,0,0,2.05,2.95,4.87,1.24,0x45545b)
        l.box(m,0,0,2.83,3.4,5.41,.28,0x424651)
        l.panel(m,-sign*1.52,0,1.05,-sign,2.6,.74,'T13',red,white,False)
    for ob in (m,g,seats,pit):ob.bake()

def signs(c):
    n=c.n;rng=Random(38566)
    # Mapped section names in racing order. Collapse repeated ways showing
    # the same corner name, but never invent a second entry at a tile cut.
    labels=[]
    for i,name in n.data['sections']:
        if labels and labels[-1][1]==name:continue
        if name in ('T13','Nürburgring Nordschleife'):continue
        target=n.tree.query(n.data['centerline'][i])[1]
        if name=='Antoniusbuche':target=20040
        labels.append((int(target),name))
    groups=defaultdict(list)
    for station,title in labels:groups[station//470].append((station,title.upper()))
    for idx,label in groups.items():
        m=n.part('Section board • '+label[0][1])
        for s,text in label:
            sign=1 if n.k[(s+45)%n.s.size]<0 else -1
            if s<240:sign=-1
            loc=s-51 if text!='HOHE ACHT' else s+37
            span=max(2.65,min(5.69,len(text)*.328))
            l=n.frame(loc,n.wall(loc,sign)+sign*(span*.5+1.33))
            for x in (-.38,.38):l.box(m,x*span,0,.69,.099,.13,4.33,0x6c726c)
            l.sign(m,0,0,2.27,span,.858,text,0x202528,0xf8f6ec,False)
            l.box(m,0,-.086,2.69,span,.14,.055,0xd84137)
            l.box(m,0,-.086,1.84,span,.08,.031,white)
        m.bake()
    for km in range(1,21):
        m=n.part('Distance panels','World','Course')
        sign=-1 if km%3==0 else 1
        loc=km*1000;l=n.frame(loc,n.wall(loc,sign)+sign*1.36)
        l.box(m,0,0,.82,.09,.097,2.89,0x909697)
        l.sign(m,0,0,1.92,.94,1.06,str(km),white,0x212728,False)
        l.sign(m,0,0,1.23,.94,.33,'km',0x282b32,white,False)
        m.bake()
    for c1 in (c.n,c.g):
        north=c1.code=='NN'
        for a in range(0,c1.n,460):
            m=c1.part('Counter and flag station','World','Village')
            flag=c1.part('Marshal posts','Crowd','Village')
            for s in range(a+41,min(a+459,c1.n),128):
                if north and (s<303 or s>20322) or not north and (s<490 or 575<s<1498 or s>4292):continue
                sign=rng.choice((-1,1));off=c1.wall(s,sign)+sign*3.23
                l=c1.frame(s,off)
                corners=np.array([l(x,y)[:2] for x in (-1.65,1.65) for y in (-1.61,1.61)])
                if c.corridor(corners)[1].min()<.37:continue
                if c.ground(corners).max()>l.o.z+1.25:continue
                c.noWood.append(plan(l,3.3,3.3,2.1))
                # Deliberately vary the density: some posts are little
                # more than a number and a lamp in the catch fence.
                label=str(max(1,int((s+60)/(86 if north else 63))))
                l.sign(m,-sign*1.74,0,1.49,.86,.58,label,0xf7f4df,0x1a1b20,False)
                l.box(m,-sign*1.74,0,.03,.087,.087,3.39,steel)
                if rng.random()<.41:continue
                l.box(m,0,0,-.42,2.99,2.67,1.54,0x888a86)
                l.box(m,0,0,1.01,2.92,2.64,1.13,rng.choice((0xbcc1bb,0x8c9791,0x959c9b)))
                for x in (-1.35,1.35):
                    for y in (-1.24,1.24):l.box(m,x,y,2.11,.083,.083,1.43,0x636d6b)
                l.box(m,0,0,2.85,3.32,3.14,.18,rng.choice((0x425349,0x5a615a,slate)))
                l.box(m,0,-1.37,1.02,2.92,.16,.29,orange)
                spectators(flag,l,rng,-.62*sign,0,.64,-sign,True)
            m.bake();flag.bake()

def landmarks(c):
    keep(c);t13(c);houses(c);roads(c);signs(c)
    bridges(c);fans(c);paint(c);hospitality(c);service_crews(c)

def bridges(c):
    # The service roads over the Nordschleife are grade separated. Panel
    # artwork is original; pillars are outside the racing envelopes.
    for s,ad in [(4062,('EIFEL  •  24H',0x194071,white)),
                 (17956,('NORDSCHLEIFE',0x202831,0xf1eee7)),
                 (19872,('SIM GT',0xc6272b,white))]:
        n=c.n; l=n.frame(s)
        m=n.part('Hillside bridge • '+str(s))
        width=2*(max(max(n.left[s-10:s+10]),max(n.right[s-10:s+10]))+4.3)
        h=7.52 if s==17956 else 7.93
        half=width*.5
        c.noWood.append(plan(l,width+5,14,1))
        l.box(m,0,0,h-.75,width+2,5.58,1.66,0x777775)
        for side in (-1,1):
            x=side*half
            l.box(m,x,0,h-7.8,2.87,5.24,13.1,0x969792)
            l.box(m,x,0,h-1.88,3.74,6.28,.57,0x575c60)
            for j in (0,1):
                l.box(m,x+side*(2.41+j*3.43),0,h-5.1,3.56,5.09,9.55,0x837b6c)
            l.box(m,x+side*4.74,0,h,9.46,5.21,.29,0x898781)
            for d in (-1,1):
                for k in range(4):
                    l.box(m,x+side*(1.21+k*2.13),d*2.39,h+.59,.061,.06,1.1,steel)
                l.box(m,x+side*4.26,d*2.39,h+1.14,8.52,.073,.072,steel)
        for x in np.linspace(-half,half,round(width/1.9)):
            for side in (-1,1):l.box(m,x,side*2.31,h+.42,.077,.09,1.24,steel)
        for y in (-2.31,2.31):
            for z in (.37,.75,1.08):l.box(m,0,y,h+z,width,.063,.063,steel)
        l.sign(m,0,-2.88,h-.47,width+2,2.14,*ad,True)
        l.box(m,0,-2.98,h-1.62,width+2,.091,.13,red if s==17956 else steel)
        for x in (-.33*width,.33*width):l.box(m,x,2.83,h-.45,7.8,.27,1.85,0x565861)
        m.bake()
    # Bridge parapets at the two village crossings, the T13 tunnel and
    # the eastern approach. The cut terrain forms a dark sill below them.
    for s in [182,1930,8033,17936,20783]:
        n=c.n; m=n.part('Road bridge fascia','World','Village')
        for side in (-1,1):
            if s in (182,20783) and side>0:continue
            q=np.arange(s-16,s+17)
            edge=(n.left if side<0 else n.right)[q]
            pts=n.pos(q,(edge+.36)*side)
            for z,h,color in ((-1.68,1.68,0xa19f99),(-.16,.26,0xd2d0c6)):
                rows=np.stack((pts+[0,0,z],pts+[0,0,z+h]),axis=1)
                m.grid(rows,color,flip=side<0)
            for a in [0,31]:
                x=vec(pts[a])
                m.box(x-Z*4.45,(1.45,1.55,8.9),0x93928f)
        m.bake()

def van(m,l,rng,camper=False):
    if camper:
        l.box(m,0,-.4,1.51,2.32,5.17,2.64,rng.choice(PLASTER))
        l.box(m,0,-.4,2.91,2.36,5.22,.18,0xe1e0d6)
        l.box(m,.12,-.37,3.12,1.19,1.37,.35,steel)
        for side in (-1,1):
            l.box(m,side*1.165,-.4,1.17,.035,5.12,.17,rng.choice(COAT))
            l.box(m,side*1.166,-1.29,1.89,.056,1.83,.69,0x404748)
            l.box(m,side*1.162,1.21,1.86,.055,.75,.63,0x3d4b51)
        l.box(m,0,2.66,1.06,2.04,1.74,1.55,0xe6e7e2)
        l.box(m,0,2.48,1.81,2.09,1.39,.87,0x3f5057)
        l.box(m,0,2.24,2.27,2.19,1.89,.14,white)
    else:
        col=rng.choice(COAT)
        l.box(m,0,0,.586,1.79,4.21,.779,col)
        l.box(m,0,-.16,1.14,1.68,2.48,.61,0x3a4448)
        l.box(m,0,-.28,1.483,1.59,2.18,.122,col)
        l.box(m,0,-2.12,.687,1.36,.08,.137,0x9f2922)
        for s in (-1,1):l.box(m,s*.685,2.121,.812,.376,.072,.156,ivory)
    for sign in (-1,1):
        for y in ([-1.23,2.79] if camper else [-1.23,1.33]):
            l.box(m,sign*(1.07 if camper else .844),y,.308,.212,.653,.59,0x28292b)

def flags(m,l,rng):
    h=rng.uniform(4.4,6.11)
    l.box(m,0,0,h*.5,.068,.068,h,0xcdc9b5)
    colors=rng.choice([(0x26272b,0xbf2c32,0xe4bc39),(0x34718c,0xe0dfd3,0x34718c),
                      (0xb0382f,0xe3e1db,0xb33836),(0x35496b,0xdcdedb,0xca3f39)])
    for k in range(3):
        rows=[[l(t*1.68,.26*sin(t*5),h-.4*(k+f)-.31*t)for t in np.linspace(0,1,7)]for f in (1,0)]
        m.grid(rows,colors[k])
        m.grid(rows,colors[k],flip=True)

def fans(c):
    n=c.n;rng=Random(131313)
    # The large sloped Brünnchen viewing area and tighter pockets at
    # Pflanzgarten, Flugplatz, Hatzenbach, Adenauer Forst and Karussell.
    for code,a,z,sign,rows in [('NN',954,1071,-1,1),('NN',2320,2478,-1,2),
                ('NN',3990,4026,1,1),('NN',5047,5193,1,2),('NN',7430,7498,1,1),
                ('NN',7956,8002,-1,1),('NN',12031,12189,1,2),('NN',13213,13312,-1,1),
                ('NN',14171,14405,-1,4),('NN',15230,15353,-1,2),('NN',16618,16719,1,1),
                ('NG',2746,2870,-1,1),('NG',3482,3654,-1,1)]:
        n=c.n if code=='NN' else c.g
        m=n.part('Spectator bank','Crowd','Village')
        vans=n.part('Race parking','World','Paddock')
        poles=n.part('Club pennants','World','Village')
        positions=[]
        for i in range(rows):
            for s in np.arange(a,z,1.24):
                if rng.random()<.26+.23*sin(.112*s)+.10*i:continue
                off=n.wall(s,sign)+sign*(1.03+i*1.65+rng.uniform(.19,.92))
                pos=n.pos(s,off)
                positions.append((s,off,*pos))
        if not positions:continue
        points=np.array(positions)[:,2:4]
        ht=c.ground(points)
        clear=c.corridor(points)[1]
        for i,(s,off,x,y,h) in enumerate(positions):
            if clear[i]<.86 or abs(ht[i]-h)>3.35:continue
            l=Local((x,y,ht[i]-.09),n.t[round(s)])
            spectators(m,l,rng,0,0,0,-sign,False)
            if rng.random()<.039:flags(poles,l,rng)
        c.noWood.append(shp.LineString(points[:max(2,len(positions)//rows)]).buffer(3.1+1.28*rows))
        # A few motorhomes on reasonably flat patches of the bank.
        if rows>1 and code=='NN':
            reserved=[]
            for s in range(a+8,z-5,11):
                x=n.wall(s,sign)+sign*rng.uniform(12.1,19.7)
                q=n.pos(s,x)
                if c.corridor(q[None,:2])[1][0]<9:continue
                yaw=sign*pi*.5+rng.uniform(-.6,.62)
                t=n.t[s]*cos(yaw)+n.r[s]*sin(yaw)
                l=Local(q,t)
                hu=plan(l,2.5,7.14)
                if any(hu.intersects(p)for p in reserved):continue
                h=c.ground(np.array(hu.exterior.coords))
                if np.ptp(h)>.91:continue
                l.o.z=np.mean(h)-.07
                reserved.append(hu)
                c.noWood.append(hu.buffer(3.2))
                trailer=rng.random()<.56
                van(vans,l,rng,trailer)
                if trailer:
                    flags(poles,l,rng)
                    cc=rng.choice([0x285691,0x484947,0xe7e4dc,0xc13726])
                    for side in (-1,1):
                        for y in (-1.84,1.84):l.box(vans,3.16+side*1.9,y,1.12,.069,.069,2.41,steel)
                    l.box(vans,3.16,0,2.39,3.85,3.88,.226,cc)
                    for sign2 in (-1,1):
                        vans.face([l(3.16+sign2*1.93,-1.95,2.49),l(3.16+sign2*1.93,1.95,2.49),l(3.16,0,3.3)],cc,hint=Z)
                        vans.face([l(1.23,sign2*1.95,2.49),l(5.09,sign2*1.95,2.49),l(3.16,0,3.3)],cc,hint=Z)
        for ob in (m,vans,poles):ob.bake()

def paint(c):
    """Faded hand-painted fan messages, mapped onto the ribbon in metres.
    A single copy suffices in the shared section of the 24h circuit."""
    n=c.n
    rng=Random(1969)
    words=['24h','GT','RING','GAS!','73','EIFEL','GUTE FAHRT','TEAM','V8','NORD','MOTOR',
           '2019','1986','V12','KURVE','P1','1993','TOUR','SCHNELL','SPEED','2017','CLUB',
           '1967','GRIP','SPORT','ACE','86','AUF GEHTS','KLASSE','MAX','V6','1972','RACING',
           'RUNDEN','DANKE','1991','BOX','M','ACHT','2007','R','24','RACE','HÖLLE']
    colors=[0xa9a9a3,0x959792,0xaba79a,0xb1aa94,0xc8baa1,0xa65e51,0x545f72,0x89937c,0xb4935a,0xa7a193]
    for a in range(325,n.n-600,237):
        m=n.part('Fan paint','Mark','Course')
        def patch(label,offset,station,width,len_,ink,rot):
            ps,fs=letters(label,False)
            if not fs:return
            x,y=ps[:,0]*width,ps[:,1]*len_
            col=rgba(ink)
            across=offset+x*cos(rot)-y*sin(rot)
            s=station+x*sin(rot)+y*cos(rot)
            pos=n.pos(s,across,.022)
            v0=len(m.v)
            m.v.extend(pos.tolist())
            m.uv.extend(np.c_[across-n.line[s.astype(int)],s].tolist())
            m.c.extend([col]*len(pos))
            m.f.extend(tuple(v0+i for i in f) for f in fs)
        s=a+rng.uniform(0,12)
        rich=(680<a<1800 or 3650<a<4180 or 4900<a<5275 or 7270<a<8020 or 11500<a<12240 or 13200<a<15500)
        while s<min(a+233,20210):
            ix=int(s)
            if abs(n.bank[ix])<.115 and (rich or rng.random()<.56):
                word=rng.choice(words)
                width=min(5.8,len(word)*rng.uniform(.38,.84))
                shoulder=n.w[ix]-width*.5-.78
                off=rng.uniform(-shoulder,shoulder)
                patch(word,off,s,width,rng.uniform(.76,1.77),rng.choice(colors),rng.uniform(-.46,.46))
                if rich and rng.random()<.29:
                    patch(str(rng.randrange(1967,2026)),off,s+2.1,2.05,.75,0x8c8985,.06)
            s+=rng.uniform(6,15 if rich else 48)
        m.bake()
    for begin,end,side in [(188,311,-1),(1014,1104,-1),(2259,2440,-1),(3767,4001,-1),
                (4912,5030,1),(5072,5210,1),(6630,6716,-1),(7417,7562,1),(7980,8086,-1),
                (8848,9072,-1),(11999,12184,1),(13763,13860,1),(14128,14225,-1),(14340,14449,-1),
                (15275,15396,-1),(16669,16780,1),(16961,17095,1),(17244,17461,-1),(20600,20666,-1)]:
        # One coloured guardrail at exposed bends, a few steel sections
        # left bare between blocks. Same corrugation as the race furniture.
        m=n.part('Red and white barriers','Safety','Course')
        for s in range(begin,end-1,6):
            q=np.arange(s,min(s+7,end))
            x=(n.left if side<0 else n.right)[q]
            p=n.pos(q,x*side)
            u=np.c_[n.r[q]*side,np.zeros(len(q))]
            bands=[(.021,.146),(-.045,.251),(.043,.327),(-.05,.46),(.046,.56),
                   (-.046,.718),(.025,.79),(.152,.811)]
            row=np.stack([p+u*d+[0.,0.,h]for d,h in bands],axis=1)
            color=0xcf392d if (s-begin)//6%2==0 else 0xe2e4dc
            palette=[tone(color,v)for v in [.53,1,.63,.85,.56,.94,.82,1]]
            m.grid(row,lambda j,i:palette[i],flip=side<0)
        m.bake()
    for n,positions in ((c.g,[(451,-1),(1580,1),(2205,-1),(3227,1),(4097,-1),(4332,1)]),
                         (c.n,[(3576,-1),(4868,1),(6125,1),(7270,-1),(8784,-1),(11880,1),(13812,1),
                               (15116,-1),(16675,1),(19946,-1)])):
        for apex,side in positions:
            m=n.part('Braking references','World','Course')
            for k in (1,2,3):
                s=apex-k*50
                width=1.83 if k>1 else 1.43
                x=n.wall(s,side)+side*1.31
                l=n.frame(s,x)
                l.box(m,0,0,.57,.12,.13,2.72,0x777873)
                l.sign(m,0,0,1.82,width,.92,str(k*50),white,0x1d2020,False)
            m.bake()

def hospitality(c):
    # Fleet at the Döttinger Höhe roundabout and the tourist ticket booths.
    n=c.n;rng=Random(199998)
    p=n.part('Tourist approach','Paddock','Village')
    m=n.part('Touristenfahrten','World','Village')
    g=n.part('Ticket office','Window','Village')
    cars=n.part('Race parking','World','Village')
    s=np.arange(18673,19076,4)
    offsets=(18,23,29,34,42,50)
    grid=np.stack([n.p[s]+n.r[s]*o for o in offsets],axis=1)
    h=c.ground(grid.reshape(-1,2)).reshape(grid.shape[:2])
    p.grid(np.concatenate((grid,h[...,None]+.13),axis=2),0xa2a19e,lambda i,j:(offsets[j]*.3,i),hint=Z)
    c.noWood.append(shp.LineString(grid[:,2]).buffer(25))
    for t in [18698,18745,18945]:
        l=n.frame(t,27)
        l.o.z=height(c,l.o)
        l.box(m,0,0,.72,5.85,10.41,4.66,0xbdbebb)
        l.box(g,0,0,2.16,6.05,10.63,1.51,0x526267)
        l.box(m,0,0,3.24,8.1,12.16,.54,0x3d4247)
        l.panel(m,-4.13,0,3.38,-1,11.8,.94,'NORDSCHLEIFE',black,white,False)
        for y in [-6.3,-4.9,4.9,6.3]:
            l.box(m,-3.98,y,1.25,.13,.14,3.4,steel)
        for u in (-1,1):l.box(m,0,u*5.36,1.77,6.26,.124,.22,red)
    for ix,t in enumerate([18705,18736,18756,18813,18851,18882,18968,19007]):
        l=n.frame(t,20)
        l.o.z=height(c,l.o)
        l.box(m,0,0,2.79,.122,.12,6.4,steel)
        l.box(m,0,.77,5.1,.082,1.6,2.86,rng.choice((black,red,0x2a507c)))
        l.panel(m,0,.76,5.07,-1,1.53,.8,'GT',black,white)
    for k in range(18692,19044,4):
        if 18790<k<18840:continue
        for a in (37,45):
            if rng.random()<.37:continue
            l=Local(n.pos(k,a),n.r[k]+n.t[k]*rng.uniform(.15,.26))
            ht=c.ground(np.array(plan(l,2.1,4.3).exterior.coords))
            if np.ptp(ht)>.43:continue
            l.o.z=ht.mean()+.09
            van(cars,l,rng)
    for piece in (m,p,g,cars):piece.bake()

def service_crews(c):
    # Standalone trailers wait across the aisle from pit garages. Use the
    # same survey frame as the pits, and reject buildings and sloped plots.
    from eifel_paddock import ALIGN
    rng=Random(180068)
    occupied=shp.union_all(c.estates)
    for area,rows in (
        (32938766,[(62,28,280),(91,-76,264),(121,111,312),(152,220,390),(179,304,413)]),
        (32894883,[(-63,-390,-362),(-85,-425,-360)]),
        (114676988,[(-101,-132,-79)])):
        yard=c.yards[area].difference(occupied.buffer(.83)).buffer(-1.5)
        m=c.g.part('Race transporters','World','Village')
        for k,(x,lo,hi) in enumerate(rows):
            for y in np.arange(lo,hi,4.85):
                if rng.random()<.27:continue
                l=Local(ALIGN(x,y+rng.uniform(-.2,.2)),ALIGN.r*(-1 if k%2 else 1))
                pad=plan(l,2.6,16.5)
                if not yard.contains(pad):continue
                points=np.array(pad.exterior.coords)[:4]
                z=c.ground(points)
                if np.ptp(z)>.52 or c.corridor(points)[1].min()<4.4:continue
                c.noWood.append(pad)
                l.o.z=z.mean()
                paint=rng.choice((0xd4d2ca,0xb6bcc6,0xdeddda,0xad2324,0x2a3542,0x2e4a78))
                l.box(m,0,-1.52,2.13,2.51,13.3,3.19,paint)
                l.box(m,0,-1.52,3.77,2.55,13.38,.12,tone(paint,1.17))
                l.box(m,0,.24,.67,2.34,15.51,.57,0x242527)
                l.box(m,0,6.77,1.85,2.49,2.61,2.59,paint)
                l.box(m,0,7.41,2.39,2.52,1.41,.92,0x3b4144)
                l.box(m,0,6.74,3.29,2.46,2.4,.55,paint)
                for side in (-1,1):
                    l.box(m,1.262*side,-1.45,1.58,.02,12.94,.39,tone(paint,.47))
                    for axle in (-6.15,-4.87,4.01,6.79):
                        l.box(m,1.05*side,axle,.493,.39,.97,.952,0x202123)
        m.bake()
