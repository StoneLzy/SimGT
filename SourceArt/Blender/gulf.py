"""Yas Island. Locations © OpenStreetMap contributors, ODbL.
Architectural volumes, fabrics, lamp mounts, vessels and the hotel skin
are independently constructed from metric sections. No vendor game data.
"""
from continental import *
import shapely as shp
from shapely.geometry import box as region

teal=0x08889c
lagoon=0x16a9bc
marine=0x083850
chalk=0xf4f4ef
deck=0xd9d1b8

def faces(m,area,z,col):
    if area.is_empty or area.area<.06:return
    for triangle in shp.constrained_delaunay_triangles(area).geoms:
        xy=np.asarray(triangle.exterior.coords)[:3]
        m.face([(*row,z) for row in xy],col,[tuple(p)for p in xy],hint=Z)

def sidepanel(m,p,q,low,high,c,hint=None):
    a,b=vec(p),vec(q);dx=(b-a).length
    m.face([a+Z*low,b+Z*low,b+Z*high,a+Z*high],c,[(0,low),(dx,low),(dx,high),(0,high)],hint)

def palm_tree(m,foot,height,near,rng):
    f=vec(foot);top=f+Z*height+Vector((rng.uniform(-.87,.87),rng.uniform(-1.1,1.1),0))
    h=height*.025
    m.cyl(f-Z*2,top,h*1.21,0x896f57,7,h*.76)
    if near:
        for b in range(6):
            t=top-Z*(.8+b*.413)
            m.cyl(t,t+Z*.12,h*1.12,0x765844,7,h*1.02)
    m.cyl(top-Z*.69,top+Z*.49,h*1.247,0x624933,7,h*2.03)
    turn=rng.random()*pi
    for j in range(16 if near else 11):
        a=turn+j*2.399;d=Vector((cos(a),sin(a),0));r=d.cross(Z)
        bloom=j/(16 if near else 11)
        reach=height*rng.uniform(.42,.55)*(1-.506*bloom)
        climb=mix(.81,2.38,bloom)
        bend=mix(1.79,.967,bloom)
        def base(t):return top+d*(reach*t)+Z*(reach*t*(climb-bend*t)*.615)
        c=shade(rng.choice([0x48663c,0x4d6b44,0x586d3f,0x737841,0x5a623d]),.856+bloom*.304)
        pts=seq(0,1,7 if near else 4)
        for u,v in zip(pts,pts[1:]):
            p,q=base(u),base(v)
            w0=.021+.352*sin(pi*u)**.79;w1=.021+.352*sin(pi*v)**.79
            m.face([p-r*w0,q-r*w1,q+r*w1,p+r*w0],c,hint=Z)
        if near:
            for t in seq(.139,.976,15):
                w=.58*sin(pi*t)**.677
                for k in [-1,1]:
                    p=base(t);q=p+r*k*w+d*(w*rng.uniform(.41,.76))-Z*(.061+w*.336)
                    m.face([p,p+d*.181,q],shade(c,rng.uniform(.79,1.19)),hint=Z)

def service_footing(s):
    """Width and drop of the right-hand gravel apron above the T1 pit link.

    First narrow the 2 m skirt behind the 3.09 m lining, then run it over
    the portal slab. These sections are measured along the upper course,
    not on the shorter pit path below. The strip rejoins the stock profile
    where the two decks are again more than 4 m apart horizontally.
    """
    if s<328 or s>=374:return 2.,1.425
    width=np.interp(s,[328,344,348,352,354,356,358],[.55,.46,.395,.235,.139,.036,2.])
    drop=np.interp(s,[328,344,348,352,354,356,358,366,372,374],
                     [1.425,1.425,1.296,.81,.379,.079,.106,.883,1.245,1.425])
    return float(width),float(drop)


class Marina(Continental):
 def __init__(self):
    Weekend.__init__(self,'YM')
    self.rng=Random(642904)
    self.linkRight=right(unit(np.gradient(self.link[:,:2],axis=0)))
    self.inner=cKDTree(self.link[:,:2])
    self.obs={o['id']:np.array(o['points'])*self.scale for o in self.data['objects']}
    self.corners=[(375,-1,3),(648,-1,2),(1418,-1,4),(2631,-1,4),
        (3601,-1,4),(4102,1,2),(4358,1,2),(4599,-1,2),(4907,1,3),(5109,1,1)]
    self.bands=[(15,294,1),(-26,293,-1),(477,608,1),(788,896,1),(923,1032,-1),
        (1168,1342,-1),(1367,1453,1),(1589,1748,-1),(1911,2236,1),
        (2216,2451,-1),(2538,2631,1),(2753,2826,-1),(2906,3009,1),
        (3040,3150,-1),(3166,3354,1),(3433,3581,-1),(3695,3810,1),
        (3874,4024,1),(4054,4207,-1),(4259,4367,1),(4407,4483,-1),
        (4517,4587,1),(4672,4790,-1),(4831,4915,1),(4975,5074,-1),(5189,5268,-1)]
    self.sea=Polygon(np.vstack([self.obs[188215353],self.obs[188205155],
                    [2000,840],[2000,-2300],[733,-2300]])).buffer(0)
    self.route=LineString(self.p).buffer(10,quad_segs=2)
    self.apronZone=LineString(self.link[:,:2]).buffer(5.3)
    self.footprints.append(self.apronZone)

 def runoff(self,block,kind,a,a1,b,b1,s,sign,edge,grass,kerb):
    # The inner band is kept narrow and continuous. On the broad
    # outside aprons two curved stripes flow across the safety area.
    if kind is edge:
        block(edge,a,b+.28,a1,b1+.28,0,-.018,0xecebe6)
        return
    w=min(b-a,b1-a1)
    def part(m,left,right,c):
        block(m,mix(a,b+.32,left),mix(a,b+.32,right),mix(a1,b1+.32,left),mix(a1,b1+.32,right),-.002-left*.02,-.002-right*.02,c)
    if w<1.54 or (sign>0 and 255<s<365):
        part(edge,0,1,0xe8e8e7);return
    ix=0 if s<489 else 1 if s<1304 else 2 if s<1944 else 3 if s<2864 else 4 if s<3601 else 5 if s<4071 else 6
    broad=w>10
    long=(187<s<354 or 1612<s<2460 or 3026<s<3497 or 4721<s<4864)
    start=.13 if long else .045
    col=0x188eaa if ix%3==2 else 0x119fb6
    if broad:
        x=.37+.17*sin((s-48)*.013)
        part(kerb,0,start,0x14b2bd);part(edge,start,x,0xe2e0dd)
        part(kerb,x,x+.067,0x0e88a3)
        part(kerb,x+.067,x+.096,0xf1eee4)
        part(kerb,x+.096,.814,0x16abbf)
        part(kerb,.814,.898,0x087590)
        part(edge,.898,1,0xe4e5de)
    elif long:
        part(kerb,0,.262,col);part(edge,.262,1,0xdee2de)
    else:
        part(kerb,0,.576,col)
        part(kerb,.576,.643,0x0d839d)
        part(edge,.643,1,0xe5e5df)

 def pitShortcut(self,surf,mark):
    """A cut-and-cover road with white concrete returns. All sections are
    perpendicular to the tangents of the actual pit rail, never the main
    circuit. The roof clearances can be checked on the exported model."""
    wall=self.part('T1 • retaining walls','Concrete','Pit lane')
    braces=self.part('T1 • portal and seams','World','Pit lane')
    glass=self.part('T1 • recessed fluorescents','Light','Pit lane')
    def pt(i,x,h=0):
        p=self.link[i];v=self.linkRight[i]*x
        return Vector((p[0]+v[0],p[1]+v[1],p[2]+h-x*p[3]))
    count=len(self.link)-1
    def roof(i):return 4.12+.03*cos(i*.064)
    def high(i):
        if 65<=i<194:return roof(i)+.17
        return max(1.061,min(4.97,1.32-self.link[i,2]))
    # Overlap the short handoff to the section perpendicular to the
    # main straight. Their centre points agree, their normals differ.
    for a,b in [(0,1),(count,count-1)]:
        f=norm(pt(b,0)-pt(a,0))
        surf.face([pt(a,-3.54,-.021)-f*.37,pt(a,3.54,-.021)-f*.37,
                   pt(a,3.54,-.021)+f*.19,pt(a,-3.54,-.021)+f*.19],0xececea,hint=Z)
    for j in range(count):
        k=j+1
        def patch(m,a,b,h,c):
            m.face([pt(j,a,h),pt(j,b,h),pt(k,b,h),pt(k,a,h)],c,[(a,j),(b,j),(b,k),(a,k)],hint=Z)
        patch(surf,-3.52,3.52,-.016,0xececea)
        for side in [-1,1]:
            x=side*3.09
            patch(mark,side*2.28,side*2.386,.012,0xffc035 if side==1 else white)
            if j>411 and side>0 or j<6 and side<0 or j>443:continue
            t,u=high(j),high(k)
            # Structural wall, sloped kick plate and turquoise inlay.
            for f,g,a,b,col in [(-.34,.31,-.119,-.119,0x9b9b9a),(.31,.55,-.119,0,0xc7c9c9),
                                  (.55,.717,0,0,0x188496),(.717,1.01,0,0,0xe9efeb),(1.01,None,0,0,0xbfbfbd)]:
                y=x+side*a;z=x+side*b
                wall.face([pt(j,y,f),pt(k,y,f),pt(k,z,g or u),pt(j,z,g or t)],col,[(j,f),(k,f),(k,g or u),(j,g or t)],hint=-side*vec((*self.linkRight[j],0)))
            wall.face([pt(j,x,t),pt(k,x,u),pt(k,x+side*.46,u),pt(j,x+side*.46,t)],ivory,hint=Z)
            p,q=pt(j,x+side*.46),pt(k,x+side*.46)
            wall.face([p-Z*.46,p+Z*t,q+Z*u,q-Z*.46],grey,hint=side*vec((*self.linkRight[j],0)))
            if 66<=j<=188 and j%5==0:
                braces.beam(pt(j,side*1.84,3.993),pt(j+2,side*1.84,3.993),.387,.111,carbon)
                glass.beam(pt(j,side*1.84,3.92),pt(j+2,side*1.84,3.92),.221,.034,0xfff0d3)
            if 113<j<154 and side==1 and j%3==1:
                for h in [.75,1.41]:
                    braces.beam(pt(j+1,x-.062,1.44),pt(j,x-.062,.781 if h<1 else 2.08),.186,.067,0xf7bf15,vec((*self.linkRight[j],0)))
        if 65<=j<193:
            wall.face([pt(j,-3.25,roof(j)),pt(j,3.25,roof(j)),pt(k,3.25,roof(k)),pt(k,-3.25,roof(k))],0xaca99f,[(-3,j),(3,j),(3,k),(-3,k)],hint=-Z)
            for sign in [-1,1]:
                braces.beam(pt(j,sign*3.013,4.051),pt(k,sign*3.013,4.051),.18,.225,0x64717a)
            if j%11==0:braces.beam(pt(j,-3.13,3.92),pt(j,3.13,3.92),.092,.117,slate)
    for j in [65,193]:
        l=Local(pt(j,0),self.link[j+1]-self.link[j])
        l.box(braces,0,0,4.496,7.66,.95,.98,marine)
        l.sign(braces,0,-.477,4.431,6.13,.982,'YAS   MARINA',teal,white)
    wall.bake();braces.bake();glass.bake()


 def ground(self,pts):
    d,i=self.tree.query(pts)
    # The terrain is deliberately low inside the covered footprint. T1
    # itself comes from the main ribbon, not a second land surface.
    t=np.clip((d-19)/142,0,1)
    base=-.35+(self.e[i]-.03)*(1-((3-2*t)*t*t))
    margin=((pts-self.p[i])*self.r[i]).sum(axis=-1)
    rim=np.where(margin<0,self.left[i],self.right[i])
    base=np.minimum(base,self.e[i]-self.bank[i]*margin-.36+.115*np.maximum(0,d-rim))
    dd,u=self.inner.query(pts)
    channel=np.where(dd<4.8,self.link[u,2]-.59,self.link[u,2]-.59+np.maximum(0,dd-4.8)*.72)
    return np.minimum(base,channel)

 def terrain(self):
    # Sample boundaries more densely at road shoulders and marinas. A
    # single triangulation avoids terrain seams between map operations.
    coastline=np.vstack([self.obs[188215353],self.obs[188205155]])
    void=self.apronZone.buffer(.26)
    area=region(-1600,-1630,1320,1510).difference(self.sea)
    q=np.vstack([np.mgrid[-1600:1320:34,-1630:1510:34].reshape(2,-1).T,
                 np.mgrid[-325:719:10,-1110:872:10].reshape(2,-1).T,
                 self.pos(self.s,-self.left)[::3,:2],self.pos(self.s,self.right)[::3,:2],
                 *[self.link[:,:2]+self.linkRight*k for k in [-5,0,5]],
                 self.p[::6],coastline,np.asarray(area.exterior.coords)])
    q=np.unique(q.round(2),axis=0)
    sh=shp.contains_xy(area,q[:,0],q[:,1])
    z=self.ground(q)
    z=np.where(sh,z,-2.16)
    ids=Delaunay(q).simplices
    mid=q[ids].mean(axis=1)
    ids=ids[shp.contains_xy(area,*mid.T)]
    pp=np.c_[q,z]
    for i in range(0,len(ids),9000):
        m=self.part('Island • dressed fill','Gravel','Land')
        for tri in ids[i:i+9000]:
            m.face(pp[tri],0xe1d8c6,q[tri],hint=Z)
        m.bake()
    m=self.part('Basin • limestone quay','World','Harbour')
    for p,b in zip(coastline,coastline[1:]):
        if length(b-p)<.26:continue
        h=vec((*p,0));g=vec((*b,0))
        m.beam(h-Z*1.51,g-Z*1.51,1.92,3.2,0xb4b0a8)
        m.beam(h+Z*.1,g+Z*.1,1.98,.18,0xd8d3c7)
        if length(b-p)>4.8:
            for a in np.linspace(0,1,max(2,round(length(b-p)/6.))):
                c=h.lerp(g,float(a))
                m.cyl(c,c+Z*.57,.14,slate,7)
                m.cyl(c+Z*.54,c+Z*.63,.18,steel,7)
    m.bake()
    m=self.part('Tidal basin','Water','Harbour')
    # Keep water out of the underground service route.
    faces(m,self.sea.buffer(2.77,quad_segs=2),-2.32,0x246369)
    m.bake()
    self.landcover(area.difference(void))
    # Backfill the small slope between the structural footing and ground.
    for side in [-1,1]:
        m=self.part('Retaining slopes','Gravel','Land')
        for s in range(0,self.n,2):
            j=min(s+2,self.n)
            a=self.wall(s,side);b=self.wall(j,side)
            if self.gap((s+j)/2,side) or -269<self.signed(s)<328 and side>0 or 425<s<739 and side<0:continue
            h=self.point(s,a,-.127);g=self.point(j,b,-.127)
            w0,d0=service_footing(s) if side>0 else (2.,1.425)
            w1,d1=service_footing(j) if side>0 else (2.,1.425)
            m.face([h,g,g+vec((*self.r[j%self.n]*side*w1,-d1)),h+vec((*self.r[s]*side*w0,-d0))],0xe3dfd8,hint=Z)
        m.bake()

 def landcover(self,region):
    road=self.part('Island avenues','Paddock','Land')
    grass=self.part('Parkland','Field','Land')
    border=self.route.buffer(4.7)
    for o in self.data['objects']:
        p=self.obs[o['id']]
        if o['type'] not in ('grass','secondary','service','footway','raceway','unclassified','parking'):continue
        if len(p)<2 or np.max(abs(p))>1900:continue
        if o['type']=='footway' and len(p)<4:continue
        flat=o['type'] in ('grass','parking')
        if flat and len(p)<4:continue
        if flat:
            poly=Polygon(p).buffer(0)
            if poly.area<26:continue
        else:
            line=LineString(p)
            if line.length<30:continue
            poly=line.simplify(.73).buffer(dict(secondary=6,raceway=4,service=2.74,unclassified=3.1,footway=.84)[o['type']],cap_style=2,join_style=2,mitre_limit=1.42)
        poly=poly.intersection(region).difference(border)
        if poly.area<4.1:continue
        triangles=shp.constrained_delaunay_triangles(poly)
        if triangles.is_empty:continue
        pts=np.array([list(t.exterior.coords)[:3]for t in triangles.geoms])
        turf=o['type']=='grass'
        alt=self.ground(pts.reshape(-1,2)).reshape(-1,3)+(.063 if turf else .113)
        for f,h in zip(pts,alt):
            (grass if turf else road).face(np.c_[f,h],0xbed399 if turf else (0xfcf8e6 if flat else 0xe2dfd9),f,hint=Z)
    road.bake();grass.bake()

 def bridges(self):
    self.bridge(0,'YAS   MARINA   CIRCUIT',marine,white,6.77,1.27,True,True)
    self.bridge(115,'ABU   DHABI',teal,ivory,6.83,1.61,True,True)
    for i,s in enumerate([946,1273,1808,2350,2954,3353,3975,4795]):
        title,bg,fg=logos[(i+1)%8]
        if i in (1,6):title,bg,fg='ABU   DHABI',0x06586d,white
        self.bridge(s,title,bg,fg,6.63,3.18 if i in (0,3,4,6) else 1.55,False,i not in (0,3,4,6))

 def paddock(self):
    self.building(-16,307,36,24.3,22.94,1)
    self.service()
    m=self.part('Pit lane • hardstand','Paddock','Pit lane')
    for s in range(-49,291):
        m.face([self.point(s,16,-.049),self.point(s,25.22,-.047),self.point(s+1,25.22,-.047),
            self.point(s+1,16,-.049)],0xf3f2ea,hint=Z)
    m.bake()
    m=self.part('Paddock club • sky suites','World','Hospitality')
    g=self.part('Paddock club • tinted windows','Window','Hospitality')
    for k in range(9):
        l=self.frame(2+k*35.8,23.13)
        l.box(m,13,0,15.78,27.79,35.84,.71,0xe3e7e5)
        l.box(m,12.48,0,13.91,18.1,35.82,3.72,0x969999)
        l.box(g,3.18,0,13.85,.13,35.72,3.38,0x3c697f)
        for x in [-.68,25.6]:
            for y in [-17.6,-8.8,0,8.8]:
                l.tube(m,(x+.32,y,10.36),(x,y,15.82),.129,ivory)
        l.box(m,-.873,0,15.83,.19,35.83,.591,0x285264)
        if k%2==0:l.panel(m,-.916,0,11.8,-1,31.6,1.39,'YAS   MARINA   CIRCUIT',marine,white)
    m.bake();g.bake()


 def canopy(self,s,front,span,rows,label,bays,first=1.7,alignment=None):
    side=1 if front>0 else -1
    l=self.frame(s,front) if alignment is None else alignment
    m=self.part(label+' • mast-supported canopy','World','Seating')
    g=self.part(label+' • rear concourse','Window','Seating')
    lamp=self.part(label+' • side lighting','Light','Seating')
    self.stand(s,front,span,rows,False,first,l)
    back=rows*.771
    ceiling=first+rows*.347+4.78
    l.box(m,side*(back+2.86),0,ceiling*.5-1.77,5.65,span-.073,ceiling+2.3,0xdad6cb)
    l.box(g,side*(back-.16),0,ceiling-2.591,.146,span-.18,2.916,0x416373)
    l.box(m,side*(back+2.35),0,ceiling-.964,7.71,span+.31,.632,ivory)
    l.box(m,side*-.117,0,first-.455,.28,span,.96,0x07586b)
    step=span/bays
    z=ceiling+4.13
    def point(v,t):
        # Ridge directly above the upper deck. A scalloped leading edge
        # sweeps up between the anchor plates. Two catenaries in each bay.
        y=(v+.5)*step+y0
        i=abs(v)*2
        h=ceiling+2.383*(1-t)**3-.741*sin(pi*t)+(1-i**1.6)*(3.071*math.exp(-((t-.681)*4.26)**2)+.67)
        x=-3.528+mix(1.59,0,i)*cos(t*pi*.5)+(back+9.66)*t
        return (side*x,y,h)
    for j in range(bays):
        y0=-span*.5+j*step
        yy=y0+step*.5
        u=side*(back*.71)
        mast=(u,yy,z+2.91)
        l.tube(m,(side*(back+.81),yy,.06),mast,.213,chalk,10)
        for a in [-.5,0,.5]:
            l.tube(m,mast,point(a,0),.069,ivory,6)
            l.tube(m,mast,point(a,1),.061,ivory,6)
        l.tube(m,(side*(back+1),yy,ceiling-2.9),point(0,.03),.128,0x9fa9ac)
        pts=[[l(*point(v,t)) for t in seq(0,1,11)] for v in seq(-.5,.5,8)]
        m.grid(pts,lambda i,j:tone(0xf9f9ee,.957+.034*cos(j*.46)),hint=Z)
        m.grid([[p-Z*.082 for p in row]for row in pts],0xd2d6d6,hint=-Z)
        for row in [pts[0],pts[4]]:
            m.pipe(row,.091,white,5)
        for a,b in zip(pts,pts[1:]):
            m.beam(a[0],b[0],.19,.29,white)
            lamp.beam(a[0]-Z*.172,b[0]-Z*.172,.104,.087,0xc5e3ed)
        for k in [0,1]:
            y=y0+k*.5*step
            l.box(m,side*(back-.36),y,ceiling-2.48,.331,.264,3.24,white)
    m.bake();g.bake();lamp.bake()

 def stands(self):
    def line(label,a,b,count,rows,first,base,side=1):
        a,b=np.array(a),np.array(b)
        span=length(b-a)/count
        for i in range(count):
            xy=mix(a,b,(i+.5)/count)
            _,s=self.tree.query(xy)
            l=Local((*xy,base),b-a)
            self.canopy(s,side,span-.09,rows,label,max(1,round(span/16.7)),first,l)
    line('Main pavilion',(72,-204.1),(418,-154.27),4,23,2.58,.64,-1)
    line('Marina',(10,-646),(211,-808),3,23,2.51,.69)
    line('South',(404,-925),(603,-1013),3,21,2.92,1.47)
    line('West',(-155,-202),(-218,-377),2,21,2.4,.83)
    line('West',(-210,-398),(-124,-447),1,21,2.67,.89)
    line('North',(278,646),(256,809),2,20,2.1,1.37)
    curve=[(256,809),(244,830),(226,840),(204,837),(188,823)]
    for a,b in zip(curve,curve[1:]):line('North bowl',a,b,1,20,2.1,1.37)
    line('North',(188,823),(127,662),2,20,2.1,1.37)
    self.tower()

 def tower(self):
    # Tall glazed drum with a dish crown and twin wing decks outside T1.
    l=Local((554,-153,.44),(.139,-.9902))
    m=self.part('Sun tower • steel fins','World','Race control')
    g=self.part('Sun tower • glazing','Window','Race control')
    lights=self.part('Sun tower • crown','Light','Race control')
    m.cyl(l(0,0,-2),l(0,0,23.8),9.33,white,28,8.4)
    for side in [-1,1]:
        for y in [26,52,78,104,130]:
            l.box(m,0,side*y,4.8,21.,25.93,13.1,0xbdb9ae)
            l.box(g,10.69,side*y,8.7,.34,25.94,5.23,glass)
            for z in [5.4,8.14,11.84]:
                l.box(m,1.12,side*y,z,23.91,26.1,.517,white)
            for a in [-10,-6,-2,2,6,10]:
                l.beam(m,(12.24,side*y+a,5.12),(10.26,side*y+a,13.47),.217,.221,white)
        pts=[[l(x,side*y,13+1.93*sin((y-10)/125*pi)+2.28*(x/17)**2) for x in seq(-14,16,7)] for y in seq(9,145,17)]
        m.grid(pts,white,hint=Z)
    for j in range(5):
        h=10.84+j*3.689;r=11.84+j*.833
        g.cyl(l(0,0,h),l(0,0,h+3.69),r-.648,0x274758,40,r+.181)
        m.cyl(l(0,0,h+3.36),l(0,0,h+3.772),r+1.37,white,40)
        lights.cyl(l(0,0,h+3.22),l(0,0,h+3.34),r+1.32,0x6fcfec,40)
    for a in seq(0,2*pi,31)[:-1]:
        l.tube(m,(11.692*cos(a),11.692*sin(a),10.4),(16.63*cos(a),16.63*sin(a),30.27),.093,ivory,6)
    m.lathe(l(0,0,30.03),Z,[(0,17.8),(.241,18.32),(.775,14.94),(1.621,4), (1.62,.25)],ivory,40)
    l.tube(m,(0,0,31.1),(0,0,42.7),.183,steel)
    m.bake();g.bake();lights.bake()


 def hotel(self):
    """Two curved accommodation blocks and a sky lobby. The freeform
    envelope is sampled in staggered rows of individually tilted panes."""
    from scipy.interpolate import PchipInterpolator
    m=self.part('Harbour Hotel • limestone fins','World','Harbour')
    g=self.part('Harbour Hotel • curtain walls','SuiteGlass','Harbour')
    lamp=self.part('Harbour Hotel • sky lounge','Light','Harbour')
    for ix,oid in enumerate([1228229328,520940413]):
        outline=Polygon(self.obs[oid]).buffer(-1.97).buffer(.81,quad_segs=3).simplify(.312)
        # Main floors follow the two measured envelopes, not two cylinders.
        # Stepped lower podium, recessed glass and a slender cantilever slab.
        shape=PchipInterpolator(*self.lobes())
        # A progressively recessed top storey keeps its parapet inside the
        # compound curvature, including where the bridge meets each wing.
        def terrace(crown):
            low=[];up=[]
            for x in np.arange(176.,393.,1.5):
                y,r,h,b=shape(x);f=(crown+2.16-b)/(h-b)
                if f>=1:continue
                radius=r*math.sqrt(1-max(0,f)**2)
                if radius<1.15:continue
                low.append((x,y-radius))
                up.append((x,y+radius))
            return Polygon(low+up[::-1]).buffer(-1.12)
        ground=3.24 if ix else 1.37
        height=3.16 if ix else 3.21
        p=np.asarray(outline.exterior.coords)
        for a,b in zip(p[::4],p[2::4]):
            u=.36*a+.64*b
            m.cyl((*u,-3.11),(*u,ground+1.12),.876,white,9)
        faces(m,outline.buffer(.84),ground,0xcec4b8)
        for k in range(12):
            h=ground+k*height
            ring=outline.buffer(.48 if k<3 else -.18 if k<10 else -2.06,quad_segs=2).simplify(.33)
            if k>7:ring=ring.intersection(terrace(h+height)).simplify(.52)
            if ring.geom_type=="MultiPolygon":ring=max(ring.geoms,key=lambda s:s.area)
            poly=np.asarray(ring.exterior.coords)
            if k>=8:faces(m,ring,h+height,0xc2c2c2)
            for a,b in zip(poly,poly[1:]):
                if length(a-b)<.103:continue
                p,q=vec((*a,h)),vec((*b,h))
                sidepanel(g,p,q,.19,height,0x355467)
                m.beam(p,q,2.04,.338,0xe2e2df)
                m.beam(p+Z*1.01,q+Z*1.01,1.762,.089,0xa1a6a5)
                if k<6 or k%3==0:
                    d=norm(Z.cross(q-p))*.861
                    if ring.exterior.is_ccw:d=-d
                    lamp.beam(p+d+Z*.233,q+d+Z*.233,.095,.091,0xe6c494)
                count=max(1,round((p-q).length/3.3))
                for i in range(count):
                    t=p.lerp(q,i/count)
                    m.beam(t,t+Z*height,.093,.116,0x818b8b)
        faces(m,ring,ground+height*12,white)
        # Ten inclined pairs carry the larger skin through the podium.
        for f in np.arange(.035,1.,.2):
            location=outline.exterior.interpolate(float(f),normalized=True)
            q=outline.exterior.interpolate(float(f)+.009,normalized=True)
            tangent=norm(Vector((q.x-location.x,q.y-location.y,0)))
            u=Z.cross(tangent)*3.43 if not outline.exterior.is_ccw else tangent.cross(Z)*3.43
            p=Vector((location.x,location.y,ground+.3))+u
            for s in [-1,1]:m.cyl(p-u*.64,p+Z*16.47+s*tangent*7.31+u*.57,.478,0xc0c5c8,8,.34)
    l=self.frame(4571)
    # The bridge piers sit beyond both real barriers. The shadowed
    # soffit is 10.1 m above the racing surface at its lowest point.
    for side in [-1,1]:
        l.box(m,side*31.33,0,4.6,5.12,15.1,14.11,0xdedbd0)
        for y in [-6.81,6.81]:
            l.beam(m,(side*30.32,y,5.),(side*19.9,y,11.14),1.76,1.46,white)
        l.box(g,-3.5,side*8.22,14.8,84.08,.29,7.44,0x274b5d)
        l.box(lamp,-3.5,side*8.544,11.72,84.08,.131,.159,0x95c7ee)
    for z in [10.91,18.46]:l.box(m,-3.5,0,z,84.1,17.33,1.37,white)
    l.box(m,-3.5,0,10.13,83.77,12.8,.21,slate)
    for k in range(16):
        x=4.68*(k-8);l.box(m,x,0,10.024,.273,16.86,.476,0xc6c6bf)
        for sign in [-1,1]:l.box(lamp,x,sign*3.3,9.83,2.983,.27,.13,0xf4deb2)
    m.bake();g.bake();lamp.bake()
    glasshouse=self.part('Harbour Hotel • lozenge screens','Lattice','Harbour')
    braces=self.part('Harbour Hotel • grid shell','World','Harbour')
    shape=PchipInterpolator(*self.lobes())
    nu,nv=132,90
    corners={(i,j):self.veil(i/nu,j/nv,shape)for i in range(nu+1)for j in range(nv+1)if (i+j)%2==0}
    for i in range(1,nu):
        for j in range(1,nv):
            if (i+j)%2==0:continue
            nodes=[corners[q]for q in [(i-1,j),(i,j+1),(i+1,j),(i,j-1)]]
            centre=sum(nodes,Vector((0,0,0)))*.25
            # Open joint around each pane and a slight tip on alternating
            # rows help the real buildings show through the glass lattice.
            tilt=norm((nodes[0]-nodes[2]).cross(nodes[1]-nodes[3]))
            panels=[p.lerp(centre,.111)+tilt*h for p,h in zip(nodes,[.056,.052,-.085,-.088])]
            val=.893+.086*sin(i*.161-j*.11)+self.rng.random()*.043
            glasshouse.face(panels,tone(0xb7c9ce,val),[(0,.5),(.5,1),(1,.5),(.5,0)])
            for a,b in [(0,1),(0,3)]:
                p=nodes[a];q=nodes[b]
                u=norm(tilt.cross(q-p))*.07
                braces.face([p-u,p+u,q+u,q-u],white)
    glasshouse.bake();braces.bake()

 @staticmethod
 def lobes():
    x,y,r,h,b=np.array([
    [176,-502,1,27,24],[182,-502,18,39,19],[196,-502,28,46.8,15.3],
    [222,-499,32,49.3,16.8],[262,-493,28.4,48.1,20.9],[291,-490,24.8,46.3,22.4],
    [304,-487,22.7,39.86,17.44],[321,-481,20.81,29.2,13.29],[332,-478,26.4,31.12,14.47],
    [344,-472,67,42.1,16.77],[358,-475,79,51.3,18.1],[371,-479,75.2,52.1,23.9],
    [380,-493,56,47.1,19.7],[390,-511,22,34,14],[393,-515,1,26.7,21.4]]).T
    return x,np.array([y,r,h,b]).T
 @staticmethod
 def veil(u,v,shape):
    x=176+217*u
    y,r,h,b=shape(x)
    a=(v-.5)*pi*(.922+.129*cos(2*pi*u))
    k=sin(a)
    roll=sin(u*pi*2.-.12)
    return Vector((x+3.64*sin(a*1.81)*roll,
                   y+k*r+.118*r*cos(a)*roll,
                   b+(h-b)*cos(a)+2.42*k*roll+4.*k*sin(4.*pi*u)))


 def fleet(self):
    """Finger piers in the yacht basin. Vessel hulls use a shared loft
    with individually sized transoms, bow flare and cabin profiles."""
    m=self.part('Yacht club • pontoons and tenders','World','Harbour')
    g=self.part('Yacht club • wheelhouse glass','Window','Harbour')
    lamp=self.part('Yacht club • running lights','Light','Harbour')
    a=self.obs[188466584]
    p=LineString(a).simplify(.258)
    faces(m,Polygon(p).buffer(0),-1.535,0xb6a48d)
    for i,(h,q) in enumerate(zip(p.coords,list(p.coords)[1:])):
        u,v=vec((*h,-1.702)),vec((*q,-1.702))
        if (v-u).length>.54:
            m.beam(u,v,.46,.556,0xcdd0cb)
            if i%3==0:
                m.cyl(u-Z*.77,u+Z*1.16,.184,white,7)
                m.cyl(u+Z*1.13,u+Z*1.36,.186,slate,7)
    def vessel(origin,forward,L,wide):
        l=Local((*origin,-2.32),forward)
        t=L/33;h=1.85*t;r=wide/2
        navy=self.rng.choice([0x23313d,0x242836,0x567080,0xd9ddde,0xffffff])
        data=[(-.51,.74,.86),(-.43,.92,.93),(-.27,1,1),(.083,1,1),
              (.267,.887,1.161),(.393,.619,1.46),(.483,.25,1.61),(.516,.01,1.743)]
        for s in [-1,1]:
            rings=[]
            for y,f,a in data:
                section=[(0,-.92),(.846,.067),(1,.86),(1,1),(1.04,1.13),(.877,1.18),(0,1.18)]
                rings.append([l(s*radius*f*r,y*L,h*rise*a) for radius,rise in section])
            m.grid(rings,lambda i,j: [marine,navy,0x254054,white,ivory,0xc9b897,deck][j])
            if L>23:
                for j in range(7):
                    l.box(g,s*r*.978,(j-4.1)*L*.061,1.07*t,.17,1.15*t,.43*t,carbon)
                for a,b in zip(data,data[1:]):
                    if b[0]<-.23:continue
                    l.beam(m,(s*r*a[1]*.91,a[0]*L,h*1.16*a[2]+.67),(s*r*b[1]*.91,b[0]*L,h*1.16*b[2]+.67),.054,.063,white)
            l.box(lamp,s*r*.793,-L*.347,2.843*t,.104,.557,.155,0xffebe0)
        l.box(m,0,-L*.503,t,r*1.479,t*.21,1.97*t,white)
        for i in range(3 if L>29 else 2):
            z=(2.3+2.044*i)*t;w=wide*(.826-.107*i);cy=L*(-.044-.044*i)
            b=L*(.503-.076*i)
            l.box(m,0,cy,z+.27*t,w,b,.763*t,ivory)
            l.box(g,0,cy,z+1.32*t,w*.934,b-.31,1.36*t,0x254050)
            l.box(m,0,cy,z+2.018*t,w*1.06,b+1.1*t,.263*t,chalk)
            for side in [-1,1]:
                l.box(lamp,w*.502*side,cy,z+1.836*t,.065,b*.952,.089,0xffd6a7)
                for k in [-.47,-.24,0,.24,.47]:
                    l.beam(m,(w*.48*side,cy+b*k,z+.542*t),(w*.475*side,cy+b*k-.376*t,z+2.11*t),.166*t,.253*t,white)
        y=cy+.32*b;z+=2.11*t
        l.tube(m,(0,y,z),(0,y-1,12.4*t),.155,ivory)
        l.box(m,0,y-.68,z+t,t*3.9,t*.82,.302*t,white)
        for side in [-1,1]:
            q=l(side*t*1.185,y-.57,z+1.46*t)
            m.oval(q,l.axes,(.598*t,.598*t,.609*t),white,7,4)
        if self.rng.random()<.18:
            l.tube(m,(0,.214*L,2.339*t),(0,.214*L,23.2*t),.123,white)
            l.beam(m,(0,.214*L,23*t),(0,.441*L,3.24*t),.039,.043,grey)
    count=0
    moored=[]
    for px,py,dx,dy,cols,maxlength in [(248,-614,1,.028,3,34),(251,-638,1,.031,3,32),
            (255,-662,1,.052,2,31),(286,-712,.596,.806,3,34),(306,-724,.576,.827,2,34),
            (327,-738,.581,.814,2,34),(370,-755,.052,1,2,37),(406,-753,-.08,1,3,52),
            (442,-749,-.107,.996,3,52),(475,-745,-.119,.992,3,48),
            (518,-680,-.15,.989,4,21),(535,-678,-.15,.989,4,21),(555,-676,-.15,.989,4,21),
            (565,-579,.136,-.99,4,22),(547,-582,.136,-.99,4,22),(531,-584,.136,-.99,4,22),
            (317,-403,-.13,1,2,25),(289,-405,-.13,1,3,28),(258,-408,-.13,1,3,28),
            (210,-414,-.13,1,3,25),(185,-415,-.13,1,3,24),
            (391,-272,.132,-1,4,20),(344,-279,.132,-1,4,20),(302,-287,.132,-1,4,20)]:
        f=np.array([dx,dy]);r=right(f);w=min(8.3,maxlength*.245)
        for i in range(cols):
            col=-1 if i%2 else 1
            pair=cols==4 or cols==3 and col==1
            L=self.rng.uniform(.814,1.)*maxlength*(.465 if pair else 1.)
            beam=min(w,L*.267)
            centre=np.array([px,py])+r*col*(beam*.52+2.2)+f*(2.47+i//2*maxlength*.555+L*.54)
            footprint=Polygon([centre+a*f*L*.53+b*r*beam*.54 for a,b in [(1,1),(1,-1),(-1,-1),(-1,1)]])
            if not self.sea.contains(footprint)or any(footprint.intersects(body)for body in moored):continue
            moored.append(footprint)
            vessel(centre,f,L,beam);count+=1
    print('Yacht basin',count,'vessels',flush=True)
    m.bake();g.bake();lamp.bake()


 def buildings(self):
    # Hospitality blocks, pit-side villas and the second paddock. Use
    # surveyed footprints; retain intricate roof edges only at close range.
    excluded={133907082,188339057,1473728615,1574192944}
    m=self.part('Support paddock and island villas','World','Island')
    g=self.part('Island • curtain walls','Window','Island')
    for o in self.data['objects']:
        if o['kind']!='building' or o['type'] in ['grandstand','roof','carport'] or o['id'] in excluded:continue
        q=self.obs[o['id']]
        if len(q)<4:continue
        poly=Polygon(q).buffer(0).simplify(.73)
        if poly.area<45 or poly.geom_type!='Polygon' or self.route.intersects(poly) or self.apronZone.intersects(poly):continue
        p=np.asarray(poly.exterior.coords)
        middle=p.mean(axis=0);dd,s=self.tree.query(middle)
        self.footprints.append(poly)
        base=self.ground(middle[None])[0]
        tint=self.rng.choice([0xddd9ce,0xb8b3a4,0xd6cbba,0xece5d4,0xaba597,0xe9eae1])
        lv=1 if poly.area<103 else 2 if poly.area<1000 else 3
        if dd>270 and lv>1:lv+=self.rng.randint(2,7)
        top=base+3.87*lv
        faces(m,poly,top,tint)
        for a,b in zip(p,p[1:]):
            span=length(a-b)
            if span<.27:continue
            u,v=vec((*a,0)),vec((*b,0))
            sidepanel(m,u,v,base-4,top,tint)
            if span<2.6 or dd>480:continue
            d=norm((v-u).cross(Z))*(-1 if poly.exterior.is_ccw==False else 1)
            for h in range(lv):
                h0=base+3.87*h
                sidepanel(g,u.lerp(v,.06)+d*.166,v.lerp(u,.06)+d*.166,h0+.92,h0+3.14,glass)
                m.beam(u+Z*(h0+3.5),v+Z*(h0+3.5),.556,.277,ivory)
        if poly.area>345 and poly.contains(Point(middle)):m.box((*middle,top+.894),(4.3,6.,1.79),0xa6a193)
    # West skyline: glass hotel towers with readable shoulders and setbacks.
    for i,(x,y,rise) in enumerate([(-415,-284,48),(-479,-187,54),(-495,-264,41),(-460,-372,38),
           (-419,-443,65),(-363,-555,45),(-344,-705,44),(-316,-806,36),(-297,-964,35),
           (821,-119,52),(910,179,64),(898,292,48),(911,456,46),(908,550,53),(910,939,39)]):
        l=Local((x,y,0),(.221 if i%2 else -.161,1))
        l.box(m,0,0,rise*.46,37,51,rise+.52,0xbcb9aa)
        l.box(g,0,0,rise*.503,38.36,49,rise*.95,0x406577)
        for h in np.arange(6,rise,3.78):l.box(m,0,0,h,40.4,52,.65,ivory)
        l.box(m,0,-9,rise+2,29,26,5.8,0xb8b5ac)
        if i%2==0:l.tube(m,(0,-9,rise),(0,-9,rise+14.1),.28,grey)
    # Roof of the neighbouring indoor park. A low, scarlet three-armed
    # membrane over the north skyline, with a broad central oculus.
    l=Local((524,1338,0),(-.451,-.893))
    def roofpoint(u,v):
        r=49+(203+96*cos(3*u)*.92)*v
        z=17.3+28.25*sin(pi*pow(v,.649))**1.36+6.8*cos(3*u)**2
        return l(sin(u)*r,cos(u)*r,z)
    for a,b in zip(seq(0,2*pi,54),seq(0,2*pi,54)[1:]):
        m.grid([[roofpoint(k,t)for t in seq(0,1,13)]for k in (a,b)],0xc62b20,hint=Z)
        h=roofpoint(a,1);q=roofpoint(b,1)
        m.face([h,q,q-Z*32,h-Z*32],0xbcbcb9)
        m.beam(h,q,1.62,1.74,white)
    m.bake();g.bake()

 def planting(self):
    rng=self.rng
    def palm(m,foot,height,near):palm_tree(m,foot,height,near,rng)
    groups={}
    locations=[]
    def place(p,h):
        if self.sea.contains(Point(p)) or any(q.contains(Point(p))for q in self.footprints):return
        d,i=self.tree.query(p)
        margin=self.right[i] if np.dot(p-self.p[i],self.r[i])>0 else self.left[i]
        if d<margin+1.5 or d>467 or d<40 and (420<i<896 or i<361 or i>5032):return
        key=tuple((p//260).astype(int))
        if key not in groups:groups[key]=self.part('Date palms • '+str(key),'World','Island')
        near=d<41
        if any(np.sum((p-a)**2)<48 for a in locations):return
        locations.append(p)
        palm(groups[key],(*p,self.ground(p[None])[0]),h,near)
    for u,v,side,delta,step in [(359,642,1,4,24),(811,917,1,6,14),(956,1166,-1,9,18),
         (1714,2360,1,9,21),(1856,2535,-1,15,25),(2774,2910,-1,6,13),
         (2977,3332,-1,7,17),(3444,3606,-1,3.5,15),(3815,3985,1,4.6,15),
         (3924,4151,-1,6.1,14),(4212,4357,-1,3.46,15),(4682,4938,-1,3.9,14),
         (4717,4822,1,4.24,12),(4933,5076,-1,7,15)]:
        for s in range(u,v,step):
            p=self.p[s]+self.r[s]*(self.wall(s,side)+side*delta)
            place(p,rng.uniform(6.77,11.64))
    for o in self.data['objects']:
        if o['type']!='tree_row':continue
        line=LineString(self.obs[o['id']])
        for d in np.arange(0,line.length,16):
            place(np.array(line.interpolate(d).coords[0]),rng.uniform(6.64,10.09))
    for m in groups.values():m.bake()
    print('Palms',len(locations),flush=True)

 def track(self):
    for step in [self.terrain,self.paving,self.grids,self.barriers,self.signs,self.bridges,
                 self.stands,self.paddock,self.hotel,self.fleet,self.buildings,self.planting,self.floodlights]:
        print('Building',step.__name__,flush=True);step()
    link_textures()
    issues=inspect(self)
    if issues:raise RuntimeError('Race and service lanes must be clear')
    bpy.context.scene['credit']='© OpenStreetMap contributors, ODbL. See Docs/Sources.md.'
    bpy.context.scene['stationing']=self.n
    save(self.name,(*self.p[30],self.e[30]+1),305)

if __name__=='__main__':
    reset()
    Marina().track()
