"""Grand Prix infield, back straight and Müllenbach spectator valley.

Planimetry in the shared UTM32 frame, digitised from the Rheinland-Pfalz
DOP20 (GeoBasis-DE / LVermGeoRP 2026, dl-de/by-2-0), with ground plans
© OpenStreetMap contributors. Trackside furnishings are modelled estimates.
No orthophotography is shipped or sampled by the game.
"""
from random import Random
import numpy as np
import shapely as shp
from scipy.spatial import cKDTree
from geometry import Z,Vector
from circuits import Local
from eifel_paddock import Site,SILVER,WHITE,STONE,INK,ZINC,NIGHT,SCARLET,OCHRE
from eifel_landmarks import plan,flags,spectators,van

# T12a is a set of bleachers (way 34435115), not a roofed building.
# The inside-corner observation tower at the hairpin is way 233659684.
FRONT=np.array([(-373.90,-36.10),(-261.50,-.40)])
TOWER=(-981.69,-1249.24)
BLUE=0x294663

def crest(c,point,direction):
    x,y=point
    return Local((x,y,float(c.ground(np.array([[x,y]]))[0])),direction)

def reserve(c,l,w,d,clear=.7):
    area=plan(l,w,d)
    rim=np.asarray(shp.segmentize(area,2.4).exterior.coords)
    # Check both the full GP arena and the endurance bypass, including pits.
    if c.corridor(rim)[1].min()<clear:return False
    c.noWood.append(area.buffer(1.65))
    return True

def terraces(c):
    """Follow the rising back straight in stepped blocks. The upper row
    meets the service path instead of floating above the embankment."""
    site=Site(c.g)
    m=c.g.part('T12a • open back straight stand')
    fans=c.g.part('T12a • public','Crowd','Grandstand')
    d=FRONT[1]-FRONT[0]
    length=np.linalg.norm(d)/6
    for k in range(6):
        p=FRONT[0]+d*(k+.5)/6
        l=crest(c,p,-d)
        depth=24.08
        half=length*.5
        q=np.array([l(u,y)[:2] for u in (0,-depth) for y in (-half,0,half)])
        elev=c.ground(q)-l.o.z
        h0=max(1.07,elev[:3].max()+.41)
        rise=max(.333,min(.457,(elev[3:].max()-.04)/28.))
        # The bank crests between the measurements at its front and back.
        # Clear the actual interpolated grade beneath every riser.
        steps=np.repeat(np.arange(29),7)
        under=np.array([l(-.86*j,y)[:2] for j in range(29)
                        for y in np.linspace(-half,half,7)])
        h0=max(h0,np.max(c.ground(under)-l.o.z-rise*steps)+.18)
        z=h0+rise*28.
        c.noWood.append(shp.Polygon([q[i] for i in (0,2,5,3)]).buffer(1))
        site.bank(m,fans,l,length-.08,28,rise,.86,h0,
                  [0x274767,0x203f60,0x355578,0x375977],.43)
        for y in (-half+.29,half-.29):
            l.beam(m,(.08,y,h0+1.02),(-depth,y,z+.91),.074,.074,SILVER)
            for j in range(0,29,4):
                l.box(m,-.86*j,y,h0+rise*j+.41,.071,.061,1.12,ZINC)
        for dz in (.37,1.08):
            l.box(m,-depth,0,z+dz,.08,length,.075,WHITE)
        for y in np.linspace(-half,half,7):
            l.box(m,-depth,float(y),z+.56,.11,.11,1.26,ZINC)
        l.panel(m,.23,0,h0-.16,1,length-.25,1.11,
                'EIFEL' if k in (0,5) else 'STRAIGHT   12A',SCARLET if k%3==0 else NIGHT,WHITE)
        if k in (0,3,5):flags(m,Local(l(-depth,0,z),l.f),site.rng)
    m.bake();fans.bake()

def tower(c):
    m=c.g.part('Müllenbach • observation deck')
    l=crest(c,TOWER,(.018,-1))
    if not reserve(c,l,6.34,6.34,1.42):raise ValueError('tower overlaps racing envelope')
    # Exposed steel tower with a platform overlooking both directions of
    # the hairpin. Cocoa-coloured windows sit under a pale projecting roof.
    l.box(m,0,0,-.37,6.2,6.2,1.43,STONE)
    for i in (-1,1):
        for j in (-1,1):
            l.box(m,2.1*i,2.1*j,3.77,.37,.37,7.86,ZINC)
        for z in (.47,3.86):
            for j in (-1,1):
                l.beam(m,(-2.1*j,i*2.1,z),(2.1*j,i*2.1,z+3.22),.146,.146,SILVER)
                l.beam(m,(i*2.1,-2.1*j,z),(i*2.1,2.1*j,z+3.22),.146,.146,SILVER)
    for z in (3.8,7.29):l.box(m,0,0,z,5.2,5.2,.25,0x666c71)
    l.box(m,0,0,8.21,5.4,5.4,1.87,BLUE)
    l.box(m,0,0,9.65,5.14,5.14,1.14,0x374450)
    for axis in (l.f,l.r):
        a=Local(l.o,axis)
        for side in (-1,1):
            a.panel(m,2.72*side,0,8.24,side,5.39,1.72,'EIFEL',BLUE,OCHRE)
            for y in np.linspace(-2.46,2.46,5):
                a.box(m,2.60*side,y,9.65,.1,.092,1.1,0xbbbfbd)
    l.box(m,0,0,10.37,6.06,6.04,.29,WHITE)
    l.box(m,-2,-2,11.42,.074,.074,2.44,SILVER)
    m.bake()

# These were skipped by the broad exclusion for the hand-built pit
# complex. Use actual ground plans for the small buildings in its gaps.
# Some lie on the tops of the banks and are visible from both loops.
def support(c):
    sites={p['id']:p for p in c.data if p['kind']=='building'}
    for key,level,roof,wall in (
        (46194387,5.63,SCARLET,0xcfc8bb),        # pit exit service bay
        (1079802249,4.03,WHITE,0xbabbad),       # air ambulance hangar
        (1113104861,5.72,0xe4e5dd,SILVER),      # between T5b and the S
        (740015658,6.72,0x6c7783,0xa8a6a3),     # service yard across B258
        (904981631,4.75,0x585f63,0xb6a996),      # driving centre 2
        (185273684,6.35,0x4d5a64,SILVER),
        (904688808,4.33,0x656a6f,0xa2a5a5),
        (1070976545,4.29,0x85959b,0xb4b8bc)):   # scrutineering
        p=np.asarray(sites[key]['points'])[:-1]
        rect=shp.minimum_rotated_rectangle(shp.Polygon(p))
        q=np.array(rect.exterior.coords)[:4]
        a,b=q[1]-q[0],q[2]-q[1]
        w,d=np.linalg.norm(a),np.linalg.norm(b)
        if w>d:w,d,a,b=d,w,b,a
        l=crest(c,q.mean(0),b)
        if not reserve(c,l,w,d):continue
        h=level+max(0,max(c.ground(q))-l.o.z-.85)
        low=min(-2,min(c.ground(q))-l.o.z-1.5)
        m=c.g.part('GP service court '+str(key))
        l.box(m,0,0,(low+h)*.5,w,d,h-low,wall)
        l.box(m,0,0,h-.23,w+.31,d+.31,.51,0x37424a)
        if key==1079802249:
            for j in (-1,1):
                m.face([l(j*(w*.5+.26),y,s+h)for y,s in ((-d*.517,0),(d*.517,0))]+
                       [l(0,y,h+2.21)for y in (d*.517,-d*.517)],roof,hint=Z)
                m.face([l(x,j*.5*d,h)for x in (-w*.5,w*.5)]+[l(0,j*.5*d,h+2.2)],wall,hint=j*l.f)
                l.box(m,0,j*(d*.5+.04),1.74,w*.86,.13,3.88,0x515e6a)
        else:
            l.box(m,0,0,h+.03,w+.59,d+.59,.21,roof)
            l.box(m,w*.18,.18*d,h+.43,1.76,2.09,.76,0x9ba5a6)
            for i in (-1,1):
                n=max(3,round(d/4.5));pitch=(d-1.2)/n
                for j in range(n):
                    y=(j+.5-n*.5)*pitch
                    l.box(m,i*(w*.5+.038),y,h-1.46,.086,pitch-.24,1.29,0x465562)
                    if j%3==1:l.box(m,i*(w*.5+.074),y,.91,.153,pitch*.76,2.77,0x757e83)
        m.bake()

# Surveyed service strips, paddock accesses, helipad, training and storage
# lots. Tessellate them into the same elevation sheet as the grass. There
# is no second polygon that can flicker through the running surface.
def service_aprons(c):
    plots=[
        [(-771,-343),(-744,-358),(-737,-383),(-760,-381),(-767,-372),(-808,-364),(-808,-342)],
        [(-751,-373),(-718,-379),(-727,-391),(-752,-384)],
        [(-849,-464),(-828,-450),(-774,-492),(-777,-516),(-846,-474)],
        [(-888,-558),(-857,-521),(-810,-553),(-848,-601),(-867,-590)],
        [(-895,-802),(-903,-782),(-924,-783),(-917,-1002),(-901,-1012)],
        [(-1080,-974),(-1062,-930),(-1017,-959),(-969,-985),(-988,-1039),(-1042,-1020)],
        [(-739,-1006),(-754,-976),(-720,-958),(-708,-973)],
        [(-475,-372),(-461,-333),(-435,-340),(-425,-365),(-449,-386)],
        [(-118,-9),(-82,28),(-59,10),(-90,-16)],
        [(-20,101),(19,147),(71,135),(63,110),(2,64)],
        [(-1199,-180),(-1264,-158),(-1219,-84),(-1147,-60),(-1052,-143),(-1067,-196)],
        [(-1148,-876),(-1153,-835),(-1060,-781),(-1038,-819),(-1091,-873)]]
    for i,xy in enumerate(plots):
        p=shp.Polygon(xy).buffer(0)
        if not p.is_empty and p.geom_type=='Polygon':
            c.yards[-100-i]=p

# In the public dataset many tree lines on property boundaries are part
# of a parking or camping polygon rather than tagged as woodland.
def rows(c,exclusion,existing):
    lines=[
        # Small trees along the last turn, the service yard and medical post.
        (5.2,[(-7,70),(26,96),(55,118)]),
        (5.4,[(-352,-240),(-385,-270),(-432,-321)]),
        (5.5,[(-403,-302),(-366,-265)]),
        (7.2,[(-281,-66),(-365,-88),(-478,-125),(-582,-158),(-649,-183),(-733,-237),(-785,-282)]),
        (8.3,[(-600,-180),(-668,-206),(-726,-235),(-759,-261)]),
        (6.9,[(-694,-558),(-758,-523),(-850,-451),(-899,-371),(-920,-297)]),
        (6.4,[(-753,-500),(-795,-465),(-862,-431),(-898,-348)]),
        (7.1,[(-613,-557),(-549,-581),(-487,-584),(-433,-547)]),
        (6.3,[(-578,-611),(-501,-624),(-422,-588)]),
        (7.7,[(-534,-677),(-500,-700),(-441,-745)]),
        (5.3,[(-625,-625),(-582,-653),(-550,-675),(-469,-679)]),
        (5.4,[(-632,-648),(-613,-717),(-584,-784),(-560,-810),(-537,-852)]),
        (6.2,[(-603,-723),(-541,-770)]),
        (6.9,[(-600,-745),(-543,-787)]),
        (8.1,[(-590,-777),(-547,-808)]),
        # The service centre and tree rows behind T10a/b are on the
        # left of the uphill S. Keep the open view through the reversal.
        (6.9,[(-823,-598),(-854,-651),(-887,-717),(-910,-774)]),
        (6.8,[(-844,-607),(-863,-666),(-901,-751)]),
        (8.3,[(-896,-754),(-899,-836),(-907,-924),(-910,-993),(-911,-1035),(-954,-1082)]),
        (7.6,[(-853,-730),(-865,-787),(-866,-897),(-901,-1018),(-968,-1095)]),
        (8.4,[(-928,-641),(-949,-765),(-961,-923),(-952,-1019)]),
        (7.6,[(-756,-962),(-742,-942),(-772,-930),(-765,-918)]),
        (8.1,[(-988,-1089),(-1050,-1132),(-1104,-1161),(-1147,-1192)]),
        (7.2,[(-1114,-1223),(-1152,-1297),(-1125,-1382),(-1046,-1451),(-941,-1410)]),
        (6.8,[(-995,-1394),(-919,-1355),(-865,-1243),(-806,-1171),(-744,-1121)]),
        # Campground hedges behind T6 and T7.
        (9.8,[(-853,-1287),(-807,-1217),(-707,-1118),(-631,-1072)]),
        (9.6,[(-865,-1349),(-789,-1235),(-720,-1212),(-655,-1187),(-580,-1122),(-521,-1087)]),
        (8.6,[(-775,-1314),(-715,-1257),(-645,-1233),(-584,-1205),(-528,-1133)]),
        (8.2,[(-905,-1462),(-829,-1420),(-796,-1386),(-754,-1380)]),
        # Visitor car parks along the back straight and up to Hohenrain.
        (6.3,[(-281,132),(-199,144),(-119,168),(-21,227)]),
        (7.8,[(-878,-201),(-880,-112),(-817,-62),(-790,-59)]),
        (7.8,[(-828,-157),(-789,-114),(-731,-94)]),
        (7.2,[(-968,-129),(-902,-70),(-874,-52)]),
        (7.3,[(-917,-89),(-878,-31),(-868,14)]),
        (7.4,[(-883,-17),(-818,6),(-765,58),(-746,99)]),
        (8.5,[(-838,-26),(-792,8),(-746,66)]),
        (8.0,[(-801,-6),(-762,19),(-716,75)]),
        (7.3,[(-789,124),(-749,164),(-676,166),(-606,168)]),
        (6.4,[(-1202,-61),(-1101,-88),(-1063,-107)]),
        (6.6,[(-1218,-87),(-1094,-112),(-1044,-134)]),
        (7.5,[(-1235,-111),(-1109,-133),(-1027,-148)]),
        (7.1,[(-1244,-137),(-1063,-169)])]
    rng=np.random.default_rng(161985)
    samples=[]
    for pitch,points in lines:
        trace=shp.LineString(points)
        s=np.arange(1.6,trace.length-1.1,pitch)
        line=shp.get_coordinates(shp.line_interpolate_point(trace,s))
        samples.extend(line+rng.uniform(-1.14,1.14,line.shape))
    p=np.array(samples)
    d,gap,_=c.corridor(p)
    allow=(gap>4.4)&(d>14)&(c.pits.query(p)[0]>9.5)
    allow&=~shp.contains_xy(exclusion,p)
    # Avoid both interpenetration and a second row inside mapped woods.
    near=existing[(existing[:,0]<360)&(existing[:,1]<500),:2]
    allow&=cKDTree(near).query(p)[0]>3.88
    ix=np.flatnonzero(allow)
    for i,j in cKDTree(p[ix]).query_pairs(4.12):
        if allow[ix[i]]:allow[ix[j]]=False
    print('GP boundary trees',int(allow.sum()),flush=True)
    return np.c_[p[allow],c.ground(p[allow]),d[allow],gap[allow],np.ones(allow.sum())]

def fascia(c):
    """Runs on the surveyed fence, not a second free-standing barrier.
    At the two cut-throughs only the active configuration may carry signs."""
    from eifelring import surface
    # Same layout visibility convention as Eifel.blocks(rails=True).
    arenas=[
        (c.g,3,[(595,670,-1,1),(797,967,1,0),(966,1054,1,2),(1175,1247,-1,3)]),
        (c.g,7,[(1551,1657,-1,3),(2240,2358,-1,0),(2461,2539,-1,0),
                (2668,2735,1,3),(3335,3408,1,1),(3488,3575,-1,1),
                (3890,3976,1,2),(4112,4208,1,3)]),
        (c.g,3,[(4382,4462,1,1),(4530,4597,1,1),(4732,4850,-1,2)]),
        (c.e,4,[(628,731,1,2),(809,894,-1,0),(3821,3920,1,1),(4087,4162,-1,2)])]
    series=[('FORMA',0xe2b332,0x21374c),('KESSEN',0xac2530,0xffeee5),
            ('ACUITY',0xdfded4,0x1d3c61),('NORTHSTAR',0x22486c,0xf0f4ec)]
    for g,mask,runs in arenas:
        for a,b,sign,k in runs:
            name,bg,fg=series[k]
            m=g.part('Arena barrier • '+g.code+' '+str(a))
            if mask!=7:m.name='@'+str(mask)+' '+m.name
            edge=g.left if sign<0 else g.right
            samples=np.arange(a,b+1)
            rail=surface(g,samples,sign*edge[samples])
            rail[:,:2]-=sign*g.r[samples]*.13
            # Polygonal protection fronts have gaps for access. Never cover
            # an opening, cross a runoff taper or mount a board on a pit wall.
            allow=(edge[samples]-g.w[samples]>1.37)&(g.pit[samples]<2)
            allow&=np.array([not g.gap(int(j),sign) for j in samples])
            lengths=np.linalg.norm(np.diff(rail,axis=0),axis=1)
            i=0
            while i<len(lengths):
                j=i+1
                while j<len(lengths) and lengths[i:j].sum()<7.4:j+=1
                span=rail[j]-rail[i]
                dist=np.linalg.norm(span)
                if (not allow[i:j+1].all() or not 4.2<dist<10. or abs(span[2])>.93
                        or lengths[i:j].max()>2.4):
                    i+=1
                    continue
                direction=span/dist
                normal=np.array([direction[1],-direction[0],0.])*sign
                normals=sign*g.r[samples[i:j+1]]
                delta=(rail[i:j+1]-rail[i])@normal
                if (np.ptp(delta)>.35 or (normals@normal[:2]).min()<.935):
                    i+=1
                    continue
                inward=-Vector(normal).normalized()
                # Stand the artwork in front of the catch fence and guardrail.
                centre=Vector((rail[i]+rail[j])*.5)+Z*1.03+inward*(.063-min(0.,delta.min()))
                along=Vector(direction)*(-sign)
                m.box(centre,(.078,dist-.04,1.69),bg,(inward,along,Z),.08)
                m.label(name,centre+inward*.047,along*(dist*.82),Z*.86,fg,True)
                i=j
            if m.f:m.bake()

def race_support(c):
    """A few service vehicles and flagpoles on level, accessible aprons."""
    rng=Random(12914)
    used=shp.union_all(c.estates+c.noWood)
    shp.prepare(used)
    n=0
    for x,y,dx,dy,count in (
        (-455,-360,1,2,4),(-448,-344,1,2,4),
        (-757,-361,-1,-2,4),(-789,-353,1,2,4),
        (-840,-479,-2,1,3),(-871,-566,1,1,5),
        (-908,-830,0,-1,6),(-909,-919,0,-1,5),
        (-725,-990,2,-1,3),(-975,-1008,1,1,4),
        (-364,-83,3,1,4),(-321,-69,3,1,3),
        (-204,-11,1,1,3),(-130,-44,1,-1,3)):
        m=c.g.part('Service compound • '+str(abs(x)))
        ref=crest(c,(x,y),(dx,dy))
        for j in range(count):
            camper=(j%3==0)
            spacing=8.4 if dx==0 else 4.32
            centre=ref(0,spacing*(j-(count-1)*.5))
            l=crest(c,centre[:2],ref.r if dx else ref.f)
            area=plan(l,2.52,7.26 if camper else 4.75)
            if shp.intersects(used,area):continue
            feet=np.asarray(area.exterior.coords)
            h=c.ground(feet)
            if not np.all(np.isfinite(h)) or np.ptp(h)>.43:continue
            if not reserve(c,l,2.52,7.26 if camper else 4.75,3.):continue
            # Match the local footprint rather than balancing rigid wheels
            # at the height of a single sample on sloping campgrounds.
            q=feet[:-1]-np.asarray(l.o.xy)
            gradient=np.linalg.lstsq(q,h[:-1]-np.mean(h[:-1]),rcond=None)[0]
            l.r.z=gradient@np.array(l.r.xy)
            l.f.z=gradient@np.array(l.f.xy)
            l.o.z=float(np.mean(h[:-1]))-.043
            van(m,l,rng,camper)
            if j==0:flags(m,Local(l(1.4,-1,0),l.f),rng)
            n+=1
        if m.f:m.bake()
    print('Service vehicles',n,flush=True)

def build(c):
    terraces(c)
    tower(c)
    support(c)
    fascia(c)
    race_support(c)
    racing_weekend(c)

def racing_weekend(c):
    """Temporary service canopies, camera positions and paddock flags.
    Keep the GP infield open, especially the helicopter landing zone."""
    rng=Random(49053)
    taken=shp.union_all(c.estates+c.noWood)
    shp.prepare(taken)
    def place(l,w,d,max_grade):
        a=plan(l,w,d,.3)
        if shp.intersects(taken,a):return False
        rim=np.asarray(shp.segmentize(a,2.).exterior.coords)
        h=c.ground(rim)
        if not np.all(np.isfinite(h)) or np.ptp(h)>max_grade:return False
        if not reserve(c,l,w,d,2.1):return False
        l.o.z=float(h.max())
        return True
    marquees=platforms=0
    # Temporary awnings stand in three small groups along the outer edges
    # of the arena paddock and the spectator ridge above the chicane.
    for x,y,dx,dy,count in ((-488,-199,-1,.4,4),(-551,-175,-1,.25,6),
                            (-175,12,1,.42,5)):
        m=c.g.part('Competition paddock • canopies')
        ref=crest(c,(x,y),(dx,dy))
        for i in range(count):
            loc=ref(0,(i-count*.5+.5)*9.6)
            l=Local(loc,ref.f)
            if not place(l,8.4,8.4,.85):continue
            marquees+=1
            tint=WHITE if i%4 else 0xd4d9d5
            band=(BLUE,SCARLET,NIGHT)[i%3]
            l.box(m,0,0,1.27,7.9,7.9,4.32,0xc9ccc4)
            for sign in (-1,1):
                l.box(m,3.972*sign,0,2.06,.083,7.61,1.61,0x3c4d58)
                l.box(m,0,sign*3.972,1.9,7.76,.083,1.96,0x626d74)
                for j in [-3.86,-1.4,1.4,3.86]:
                    l.box(m,sign*4.02,j,1.34,.11,.14,4.5,SILVER)
            l.box(m,0,0,3.53,8.27,8.27,.50,band)
            q=[l(x*4.18,y*4.18,3.78) for x,y in [(-1,-1),(1,-1),(1,1),(-1,1)]]
            for j in range(4):
                m.face([q[j-1],q[j],l(0,0,6.09)],tint,hint=Z)
            if i%2==0:flags(m,Local(l(0,0,5.91),l.f),rng)
        if m.f:m.bake()
    # These sit across the fence, never above the road or a service gap.
    # Each is one static mesh with no extra scene camera or realtime light.
    for s,sign,offset,h in [(836,1,11,6.2),(1000,1,4.7,6.8),(1095,1,5,5.9),
                             (3366,-1,21,7.7),(3840,1,12.5,5.4),
                             (4254,1,22,6.1),(4760,-1,12.6,6.9)]:
        g=c.g
        xy=g.p[s]+g.r[s]*sign*((g.right if sign>0 else g.left)[s]+offset)
        l=crest(c,xy,g.t[s])
        if not place(l,4.1,4.1,1.4):continue
        m=g.part('Circuit broadcast • '+str(s))
        platforms+=1
        for side in (-1,1):
            for end in (-1,1):l.box(m,side*1.51,end*1.51,h*.5+.66,.13,.13,h+4.03,ZINC)
            for j in range(3):
                lo=h*j/3;hi=h*(j+1)/3
                l.box(m,1.51*side,0,lo,.13,3.18,.12,SILVER)
                l.box(m,0,1.51*side,lo,3.18,.13,.12,SILVER)
                u=1.5 if j%2 else -1.5
                l.beam(m,(1.51*side,u,lo),(1.51*side,-u,hi),.09,.09,SILVER)
                l.beam(m,(u,1.51*side,lo),(-u,1.51*side,hi),.09,.09,SILVER)
        l.box(m,0,0,h-.11,3.55,3.55,.32,NIGHT)
        l.box(m,0,0,h+.42,3.31,3.31,.84,BLUE)
        l.box(m,sign*1.52,0,h+1.57,.18,3.14,1.56,0x404955)
        l.box(m,0,0,h+2.54,3.9,3.9,.24,WHITE)
        l.box(m,0,0,h+2.38,3.86,3.86,.16,SCARLET)
        l.box(m,-1.32*sign,-.36,h+1.01,.18,.18,.83,ZINC)
        l.box(m,-1.36*sign,-.36,h+1.47,1.12,.62,.54,INK)
        l.box(m,-1.93*sign,-.36,h+1.49,.21,.51,.43,0x11161b)
        m.bake()
    # Track marshals and visiting crews on the infield embankment.
    for start,end,distance in ((865,918,6.1),(3340,3394,8.3),(4454,4536,16.5)):
        m=c.g.part('Ridge viewers','Crowd','Village')
        poles=c.g.part('Ridge flags')
        sign=-1 if start==3340 else 1
        axis=c.g
        for s in range(start,end,2):
            if rng.random()<.28:continue
            D=(axis.right if sign>0 else axis.left)[s]+distance+rng.uniform(-1.7,1.1)
            p=axis.p[s]+axis.r[s]*sign*D
            if c.corridor(p[None,:])[1][0]<3 or shp.contains_xy(taken,*p):continue
            l=crest(c,p,axis.t[s])
            spectators(m,l,rng,0,0,-.06,-sign,False)
            if rng.random()<.16:flags(poles,l,rng)
        if m.f:m.bake()
        if poles.f:poles.bake()
    print('GP canopies and camera decks',marquees,platforms,flush=True)
