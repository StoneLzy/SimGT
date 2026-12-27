"""Secondary circuit grounds. All inputs and placement are in local metres.

Read terrain and clearances from the existing Blender venue. Do not alter the
road mesh, timing line, lateral limits or driveable surfaces of the courses.
"""
from math import cos,sin,pi
import numpy as np
from types import SimpleNamespace
from circuits import Local
from geometry import Z,Vector,tone
from paddocklife import IVORY,GLASS,SILVER,STEEL,RUBBER,PAINT,RED
from weekend import Venue
from foothills import village,fencing
from pitkit import flag

def spectators(g,label,spans,shade=1.):
    """Loose spectators in existing public enclosures behind the barrier."""
    crowd=g.part(label+' • embankment visitors','Crowd')
    people=SimpleNamespace(rng=g.random)
    for a,b,side,gap,width,density in spans:
        n=int((b-a)*density)
        s=g.rng.uniform(a,b,n)
        i=s.astype(int)%g.road.n
        base=np.where(side<0,g.road.left[i],g.road.right[i])
        d=side*(base+gap+g.rng.uniform(0,width,n))
        q=g.road.p[i]+g.road.r[i]*d[:,None]+g.road.t[i]*(s%1)[:,None]
        z=g.altitude(q)
        active=(g.rng.random(n)<(.56+.21*np.sin(s*.317)+.19*np.cos(s*.647)))
        use=active&g.clear(q,z,2.,1.33)
        # Loose ground on steep cuts does not make a viewing terrace.
        cut=g.altitude(q+g.road.r[i]) - z
        use&=abs(cut)<.524
        for j in np.flatnonzero(use):
            f=g.road.t[i[j]]
            Venue.person(people,crowd,Vector((*q[j],z[j]-.025)),Vector((*f,0)),1,shade*g.random.uniform(.72,1.08))

def canopy(m,l,w,d,h,colour):
    """Folded canvas, side skirts, posts and a dark ridge beam."""
    for s in (-1,1):
        x=s*w*.5
        m.face([l(x,-d*.5,h),l(x,d*.5,h),l(0,.35*d,h+1.36),l(0,-.35*d,h+1.36)],colour,hint=Z)
        m.face([l(-.5*w,s*.5*d,h),l(.5*w,s*.5*d,h),l(0,s*.35*d,h+1.36)],colour,hint=Z)
        l.box(m,x,.0,h-.121,.107,d,.336,tone(colour,.84))
        for q in (-.48,.48):
            l.box(m,x,q*d,h*.38,.106,.106,h*1.34,STEEL)
    l.beam(m,(0,-d*.37,h+1.37),(0,d*.37,h+1.37),.094,.104,SILVER)

def tents(g,label,spans,colours=(0x2c4563,IVORY,0xac3828,0xd3c09b),crowded=True):
    m=g.part(label+' • public tents')
    fabric=g.part(label+' • club colours','Flag')
    front=[]
    for a,b,side,gap,spacing in spans:
        for s in range(a,b,spacing):
            if g.random.random()<.103:continue
            i=s%g.road.n
            radius=g.road.left[i] if side<0 else g.road.right[i]
            offset=(radius+gap)*side
            l=g.place(s,offset)
            if l.o.z<-.73:continue
            q=np.array([l(x,y)[:2] for x in (-2.2,0,2.2) for y in (-3.,0,3.)])
            z=g.altitude(q)
            if np.ptp(z)>1.17 or not g.clear(q,z,4.5,1.65).all():continue
            tint=g.random.choice(colours)
            canopy(m,l,4.54,5.7,2.82,tint)
            if s%4==0:flag(m,fabric,l,side*2.4,2.93,5.75,1.89,.996,tint,IVORY,True)
            g.avoid.append((l.o.x,l.o.y,3.32))
            front.append((s-3,s+3,side,gap-5.75,2.19,2.4))
    if crowded and front:spectators(g,label,front)

def grassland(g,name,box,count,height,dry=False,edge=36.,threshold=-3.,sparse=False):
    x0,y0,x1,y1=box
    q=g.rng.uniform((x0,y0),(x1,y1),size=(count,2))
    x,y=q.T
    mask=.26*np.sin(.032*x+.03*y)+.24*np.cos(.049*x-.013*y)+.17*np.cos(.075*y)
    h=g.altitude(q)
    ok=(g.rng.random(count)<(.313 if sparse else .58)+mask)&(h>threshold)
    q,h=q[ok],h[ok]
    use=g.clear(q,h,edge,1.6)
    q,h=q[use],h[use]
    if dry:tones=(0xe3d5a4,0xdec995,0xc5c9ab,0xd3cc9c,0xb5b98a)
    else:tones=(0xa2bb9d,0xbcc89e,0xabc3a2,0xadbca2,0xc4cfbe)
    g.stand(name,q,h,g.rng.uniform(*height,len(h)),tones,.124 if height[1]>5. else .231)

def camping(g,label,spans):
    m=g.part(label+' • recreational vehicles')
    for a,b,d,step in spans:
        for s in range(a,b,step):
            if g.random.random()<.16:continue
            z=g.place(s,d)
            l=Local(z.o,z.r if abs(d)>92 else z.f)
            q=np.asarray([l(x,y)[:2] for x in (-1.41,.0,1.41) for y in (-4.,0.,4.)])
            h=g.altitude(q)
            if np.ptp(h)>1.24 or not np.all(g.clear(q,h,5.,1.92)):continue
            accent=g.random.choice(PAINT)
            length=g.random.uniform(7.28,8.7)
            l.box(m,0,0,.15,1.74,length-.47,1.39,RUBBER)
            l.box(m,0,0,1.88,2.55,length,2.62,g.random.choice((IVORY,0xe0dac6,0xb8bbc2)))
            l.box(m,0,0,2.13,2.59,length+.062,.851,GLASS)
            l.box(m,0,0,1.21,2.61,length+.04,.267,accent)
            l.box(m,0,-1.64,3.31,1.53,2.,.396,SILVER)
            for k in range(3):l.box(m,0,(k-1)*1.86,2.184,2.62,.251,.981,IVORY)
            g.avoid.append((l.o.x,l.o.y,5.52))

def laguna(g):
    camping(g,'Chaparral',[(318,438,85,18),(1370,1510,-81,15),(1607,1810,116,14),
                            (2378,2474,90,16),(2849,2980,103,16)])
    tents(g,'Monterey',[(313,471,1,43,9),(1282,1360,-1,66,12),(1588,1763,1,41,11),
                       (2140,2236,-1,41,9),(2473,2524,-1,43,9),(2876,2945,1,50,11)])
    spectators(g,'Monterey',[(372,517,1,9,11,2.5),(1338,1430,-1,13,8,2.12),
                              (1643,1790,1,14,5.4,3.),(1980,2091,-1,14,10,2.63),
                              (2290,2442,1,10,8.,3.7),(2460,2530,-1,11,11,2.6),(2823,2950,1,11,14,2.36)])
    fencing(g,'Monterey • oak pasture',[(1401,1490,-1,66.,5,1.21,True),(1610,1857,1,73.,5,1.37,True)])
    grassland(g,'Shrub edge • Monterey sage',(-745,-860,768,671),9173,(1.32,3.79),True,29.,4.5)
    grassland(g,'Salinas • scattered live oaks',(-1050,-1110,1015,1100),3584,(6.17,13.12),True,88.,6.,True)
    g.bank('Shrub edge • Laguna',[(372,700,1,11,18,1.61,1.4,2.76),(812,1351,-1,6.,22.,1.12,1.33,2.5),
        (1352,1530,-1,4.,13.,1.14,1.26,2.71),(1425,1723,1,6.,24.,1.18,1.47,3.66),
        (1746,2150,-1,4.,14.,1.04,1.46,2.6),(2300,2540,1,5.,14.,1.2,1.6,3.31),
        (2470,2680,-1,8,17,.91,1.38,2.87),(2832,3114,1,12,18,1.42,1.41,3.66)],
        tints=(0xc3b985,0xbdc793,0xc4c4ad,0xb5b485,0xc0bb8c))

def bass_strait(g):
    # Wind-pruned tea-tree along the fence. A low horizon at the outside
    # of Siberia keeps the view to the water open between the windbreaks.
    tents(g,'Southern Loop',[(132,268,1,51.,12),(571,668,1,28.,9),(847,997,1,42.,13),(992,1116,1,18.,16),
                             (1537,1690,1,41.,12),(1850,1978,-1,27.,9),(2790,2940,1,32.,12),
                             (3331,3428,1,37.,9)],(IVORY,0x445771,0xddded8,0x319093))
    spectators(g,'Southern Loop',[(307,472,1,17,8,3.2),(605,706,1,10,8,3.8),(845,1117,1,8,7,4.86),(1120,1295,1,7,6,3.63),
                                   (1518,1667,1,9,9,3.21),(1787,1933,-1,15,12,2.57),
                                   (2243,2369,1,14,6,3.62),(2733,2855,-1,16,6,2.7),(3012,3209,1,11,6,3.28)])
    # The top of the large gravel bed hides the guardrail and most of
    # the crowd on an onboard camera. Keep the fan flags on the crest,
    # at spectator height, and leave the distant coast open.
    flags=g.part('Southern Loop • club colours','Flag')
    rails=g.part('Southern Loop • public tents')
    trim=(0x27688e,0xc3422e,0xf3bf2e,0x214460,IVORY,0x228c78)
    for s in (891,918,947,963,982,1004,1011,1036,1065,1084,1105,1115,1164,1204,1526,1560):
        l=g.place(s,g.road.right[s]+g.random.uniform(4.55,7.4))
        if not g.clear(np.array([l.o[:2]]),np.array([l.o.z]),3.,.64)[0]:continue
        flag(rails,flags,l,0,0,g.random.uniform(4.45,6.12),2.18,1.24,g.random.choice(trim),IVORY,True)
    fencing(g,'Bass Strait • pasture',[(1008,1188,1,116.,5,1.25,True),(1200,1588,1,73.,5,1.3,True),
                                      (2140,2480,1,88.,5,1.4,True)])
    grassland(g,'Shrub edge • coastal heath',(-645,-1330,780,-593),6328,(1.37,4.11),False,70.,3.2)
    g.bank('Shrub edge • tea tree',[(295,485,1,12,31,1.22,2.41,4.79),(476,714,1,6,22,1.41,1.75,4.22),
        (807,943,1,14.,21.,1.2,1.37,3.1),(966,1152,1,17.,17.,.851,2.21,4.7),(1176,1545,1,25.,14.,1.1,1.8,3.83),
        (1570,1777,1,13.,18.,1.08,1.7,3.52),(1831,2137,-1,19.,23.,1.37,1.71,3.83),
        (2940,3226,1,7.,12.,1.06,2.,4.27),(3458,3785,1,14.,8.,1.27,3.,5.42)],
        tints=(0xacc3b6,0x91acaa,0xb3ba98,0xb0c59a,0x8da991))


def avenue(g,label,spans,date):
    """Sabal palmetto fans in Florida; pinnate date palms on Yas Island."""
    m=g.part(label+' • boulevard palms')
    points=[]
    for a,b,side,offset,step,low,high in spans:
        for s in range(a,b,step):
            i=s%g.road.n
            wall=g.road.right[i] if side>0 else g.road.left[i]
            q=g.road.p[i]+g.road.r[i]*(wall+offset)*side
            points.append((q,g.random.uniform(low,high)))
    xy=np.array([q for q,_ in points]);h=g.altitude(xy)
    active=g.clear(xy,h,4.5,3.45)
    active&=h>(-.74 if date else .95)
    n=0
    for i in np.flatnonzero(active):
        q,height=points[i]
        f=Vector((*q,h[i]-.24))
        lean=Vector((g.random.uniform(-.73,.73),g.random.uniform(-.75,.75),0))
        top=f+Z*height+lean
        m.cyl(f-Z*.38,top,.049*height if date else .035*height,0x8a765c,7,.027*height)
        m.cyl(top-Z*.81,top+Z*.44,.39,0x695236,8,.65)
        spin=g.random.random()*2*pi
        for j in range(15 if date else 12):
            a=spin+j*2.399
            k=j/float(15 if date else 12)
            side=Vector((cos(a),sin(a),0));t=side.cross(Z)
            colour=tone(g.random.choice((0x3e633f,0x758647,0x5e7445,0x5a784e)),.81+.435*k)
            if date:
                reach=height*(.517-.228*k)
                def shaft(u):return top+side*(reach*u)+Z*reach*(u*(1.14+.296*k)-u*u*(1.25-.86*k))
                # Jagged outer edge with no transparent overlapping layers.
                rows=[]
                for idx,u in enumerate(np.linspace(.0,1.,7)):
                    w=.057+.574*(sin(pi*u)**.798)*(.72 if idx%2 else 1.)
                    p=shaft(u)
                    rows.append((p-t*w-Z*.245,p+t*w-Z*.245))
                m.grid(rows,colour,hint=Z)
            else:
                axis=side+Z*(k*1.35-.57)
                neck=top+axis*1.17
                m.face((top-t*.064,top+t*.064,neck+t*.172,neck-t*.172),colour,hint=Z)
                fan=[]
                for z in range(9):
                    v=(z-4)*.23
                    fan.append(neck+(axis*cos(v)+t*sin(v))*(1.01 if z%2 else 1.74)-Z*(.76-.49*k))
                x0=m.vertex(neck,colour)
                ring=[m.vertex(r,colour) for r in fan]
                for u,v in zip(ring,ring[1:]):m.f.append((x0,u,v))
        g.avoid.append((f.x,f.y,3.51));n+=1
    print(label,n,'palms')

def airport(g):
    # The original field already has the mapped terminal footprint.
    # Add the vaulted roof, translucent skylight and covered footway
    # over the low eastern facade, clear of the runway approach.
    from shapely.geometry import Polygon
    plan=next(o for o in g.road.data['objects'] if o['id']==350610362)
    poly=Polygon(np.asarray(plan['points'])*g.road.scale).buffer(0)
    rect=np.asarray(poly.minimum_rotated_rectangle.exterior.coords)[:4]
    edges=np.roll(rect,1,axis=0)-rect
    axis=edges[np.argmax(np.linalg.norm(edges,axis=1))]
    axis*=np.sign(axis[1])
    l=Local((*rect.mean(axis=0),9.85),axis)
    m=g.part('Volusia • airport concourse')
    glass=g.part('Volusia • passenger glazing','Window')
    # A low roof and narrow ribs read above the catch fence.
    inside=poly.buffer(-13.)
    if inside.is_empty:return
    pos=inside.representative_point()
    l=Local((pos.x,pos.y,9.85),axis)
    sections=[-34,-25,-16,-7,2,11,20,29,34]
    for j,y in enumerate(sections):
        l.box(m,0,y,.32,26.,.76,1.03,0x677376)
        cap=[l(13*cos(a),y,5.81*sin(a)) for a in np.linspace(.0,pi,13)]
        m.pipe(cap,.241,SILVER,5)
        if j:
            m.grid([last,cap],0xdde3df if j%3 else 0x82abbf,hint=Z)
        last=cap
    l.box(m,-6.,-36.,2.16,11.2,6.4,4.89,0xb7b8ae)
    l.box(glass,-6.,-36.,5.06,12.8,7.21,2.21,GLASS)
    l.box(m,-6.,-36.,6.52,13.71,8.21,.674,IVORY)

def campers(g):
    from circuitlight import chunks
    fabric=g.part('Volusia • campsite colours','Flag')
    street=g.part('Volusia • camping amenities')
    panes=g.part('Volusia • passenger glazing','Window')
    count=0
    for title,kind,p,f in chunks('Speedway'):
        if not title.endswith('Camp grounds'):continue
        # Bottom vertices in each RV body. Recover the actual local axes
        # of irregularly spaced vehicles. Ignore cars and covered bays.
        bottoms=np.flatnonzero(np.isclose(p[:,1],1.74,atol=.0001))
        for base in bottoms[::12]:
            corners=p[base:base+4][:,[0,2]]
            r=np.linalg.norm(corners[2]-corners[1])
            if not 6.6<r<10.6 or abs(np.linalg.norm(corners[1]-corners[0])-2.59)>.01:continue
            x,y=corners.mean(axis=0)
            dist=g.road.tree.query((x,y))[0]
            if dist>74.:continue
            l=Local((x,y,1.14),corners[1]-corners[0])
            c=g.random.choice(PAINT)
            # Windshield trim, window mullions, lights and tyres.
            m=street
            m.plane(l(.5*r+.062,0,2.39),l.f*.087,Z*1.212,0xc1c9c4)
            m.plane(l(.5*r+.064,0,2.92),l.f*2.47,Z*.087,RUBBER)
            m.plane(l(.5*r+.059,0,1.73),l.f*2.39,Z*.105,RUBBER)
            m.plane(l(.5*r+.025,0,1.08),l.f*1.37,Z*.39,0x65696e)
            # Side lights use the same wet, local-probe and evening
            # emission model as the terminal. Keep several blinds shut
            # and stagger the curtains so the entire row cannot light up.
            if dist<52.:
                occupied=(((base*27+round(y)*49)%29)<19)
                if occupied:
                    edge=-1.361
                    panes.plane(l(-r*.181,edge,2.34),l.r*(r*.284),Z*.747,GLASS)
                    if base%17<7:
                        panes.plane(l(r*.127,edge,2.31),l.r*(r*.176),Z*.686,GLASS)
                    # Half-drawn passenger blind and a lower dash recess.
                    m.plane(l(.5*r+.065,-.568,2.63),l.f*1.047,Z*.44,0xb2ab92)
                    panes.plane(l(.5*r+.067,-.591,2.097),l.f*1.027,Z*.387,GLASS)
                elif base%5<3:
                    m.plane(l(.5*r+.065,-.531,2.342),l.f*1.019,Z*.973,0xa9a596)
                # Split body paint, roof vents and parking markers on the
                # foremost row. Depth offsets are positive in body space.
                m.plane(l(.5*r+.031,0,1.479),l.f*2.42,Z*.134,c)
                m.plane(l(.5*r+.028,0,.731),l.f*1.945,Z*.291,0x292e31)
                m.plane(l(.5*r+.031,0,.789),l.f*.433,Z*.173,IVORY)
                m.plane(l(-1.11,-.694,3.28),l.r*1.66,Z*.224,0x525958)
                if base%7<3:
                    m.plane(l(.06,-1.326,1.45),l.r*(r*.943),Z*.14,c)
            for sign in (-1,1):
                m.plane(l(.5*r+.043,sign*.983,1.17),l.f*.337,Z*.234,IVORY)
                for k in (-1,0,1):
                    m.plane(l(k*r*.192,sign*1.374,2.31),l.r*.111,Z*.881,0xc1c9c9)
                m.plane(l(sign*r*.337,-1.16,.32),l.r*.927,Z*.846,RUBBER)
                m.plane(l(sign*r*.337,-1.176,.32),l.r*.42,Z*.42,STEEL)
            # A subset carry awnings and small masts. Keep the cloth
            # below 4.6 m and the legs inside the original camping plots.
            if dist<41 and g.random.random()<.46:
                m.face([l(-1.98,-1.37,3.1),l(1.98,-1.37,3.1),l(1.98,-3.29,2.49),l(-1.98,-3.29,2.49)],c,hint=Z)
                for sign in (-1,1):l.box(m,sign*1.94,-3.3,1.22,.072,.072,2.59,STEEL)
            if g.random.random()<.084:
                flag(m,fabric,l,-r*.43,-1.39,4.45,1.49,.897,c,IVORY,True)
            count+=1
    print(count,'campsites detailed')

def daytona(g):
    campers(g)
    airport(g)
    avenue(g,'Volusia',[(436,723,1,38.,17,7.1,13.0),(846,1045,1,49.,21,9.5,12.4),
                         (1213,1542,1,82.,28,8.4,11.9),(1770,2250,1,69.,29,8.,11.3),
                         (2610,2860,1,41.,19,9.1,14.2),(3330,3450,1,52.,17,10.,13.3)],False)
    # Intermittent live-oak strips on the service roads. Preserve the open
    # airport sightline between turn two and the back straight.
    g.bank('Volusia • highway oaks',[(427,1147,1,82.,59.,2.51,7.,14.),
        (1305,1812,1,114.,72.,3.47,6.3,12.71),(2320,2476,1,100.,29.,3.32,8.,12.24),
        (2742,3289,1,101.,81.,3.2,7.7,13.64)],tints=(0xbbcf9e,0xa6b59f,0x9eb69f))
    grassland(g,'Volusia • distant slash pine',(-1370.,-1480.,-580.,737.),5112,(7.9,15.8),False,169.,.9)
    grassland(g,'Volusia • north groves',(-620.,779.,1230.,1420.),3498,(7.7,13.5),False,116.,.9)
    spectators(g,'Volusia',[(531,750,-1,9.,5.,1.7),(835,1134,-1,9.,6.,1.46),
        (1215,1544,-1,16.,11.,1.3),(2079,2304,-1,10.,7.,1.14),(2893,3180,-1,13.,7.6,1.66)])


def marina(g):
    # The crest of the turn-two to turn-three link climbs to 11 m above
    # the island fill. Root the date-palm avenues in that grade. Keep the
    # sight line over the sea and both underground service exits open.
    avenue(g,'Yas • east',[(473,652,-1,35.,15,7.3,11.23),(607,799,1,17.,14,10.3,14.21),
                         (698,998,-1,23.,14,9.1,14.12),(819,1043,1,46.,17,9.,12.4),
                         (1030,1410,1,30.,14,8.92,13.86)],True)
    avenue(g,'Yas • west',[(1642,2114,-1,39.,19,7.1,12.3),(2255,2494,1,33.,19,8.9,13.2),
                            (3239,3401,1,37.,21,10.2,14.56),(4944,5114,1,51.,19,8.6,12.1)],True)
    fabric=g.part('Yas • tensile shade')
    lit=g.part('Yas • promenade lighting','Window')
    cloth=g.part('Yas • staff pennants','Flag')
    # Polished aluminium keels and folded shade sails. Windward side
    # raised over the access walk. No fabric is placed over a traffic lane.
    n=0
    for start,end,side,space in [(501,644,-1,58.),(705,840,-1,45.),(863,1047,1,30.),
                                  (1075,1314,-1,29.),(1521,1731,-1,63.),(1992,2191,-1,27.),
                                  (4856,5071,1,36.)]:
        for s in range(start,end,15):
            d=side*((g.road.left if side<0 else g.road.right)[s]+space)
            l=g.place(s,d)
            q=np.asarray([l(x,y)[:2] for x in (-4,0,4) for y in (-7.,0.,7.)])
            h=g.altitude(q)
            if np.min(h)<-.7 or np.ptp(h)>2.439 or not g.clear(q,h,3.,1.16).all():continue
            for k in (-1,1):
                a=4.8*k
                l.tube(fabric,(a,0,-1.31),(a,0,5.74),.139,IVORY,7)
                l.beam(fabric,(a,0,3.39),(a,6.45,4.24),.174,.222,SILVER)
                l.beam(fabric,(a,0,3.39),(a,-6.45,4.24),.174,.222,SILVER)
            def sail(x,y):return l(x*5.14,y*7.26,5.54-.86*x*x+.403*y*y-1.18*x*y)
            uv=np.linspace(-1,1,6)
            fabric.grid([[sail(x,y) for x in uv] for y in uv],0xe3e2d4,hint=Z)
            l.box(fabric,0,0,-.48,11.56,14.42,1.93,0xc5c3b7)
            l.box(fabric,0,0,.471,11.6,14.4,.171,IVORY)
            # Recessed light boxes, high stainless fascias and shaded
            # steps face the circuit, not a second row of track lights.
            l.box(fabric,-side*5.12,0,.795,.591,12.16,.645,0x6a7377)
            lit.plane(l(-side*5.43,0,.862),l.f*11.67,Z*.257,0x8d9d95)
            for a in (-4.8,4.8):
                l.box(fabric,a,0,3.08,.368,.487,.817,0x4e6269)
                lit.plane(l(a-side*.213,0,3.14),l.f*.354,Z*.578,0xd9e0d8)
            # Stagger occupied kiosks. Others are open to the seaward view.
            if n%4==2:
                l.box(fabric,side*2.58,.0,1.45,2.91,6.74,1.888,0x6b7675)
                l.box(fabric,side*2.58,.0,2.563,3.47,7.14,.354,IVORY)
                lit.plane(l(side*1.115,.0,1.831),l.f*6.36,Z*.931,GLASS)
                l.box(fabric,side*.93,0,1.263,.747,6.92,.134,SILVER)
            if n%3==0:flag(fabric,cloth,l,side*5.06,.02,8.17,3.12,1.65,0x007783,IVORY)
            n+=1
    print('Yas',n,'canopies')
    # Trim the edge of irrigated planting beds with low hedges.
    g.bank('Shrub edge • Yas gardens',[(626,976,-1,7.8,3.,1.54,1.61,2.45),
        (753,1102,1,15.8,4.4,1.27,1.86,2.93),(1637,2055,1,13.6,4.3,1.23,1.52,2.63),
        (3120,3379,-1,7.,6.,1.66,1.73,2.6),(3620,4027,1,14.,7.,1.61,1.72,2.9),
        (4691,5068,-1,14.,2.7,1.45,1.52,2.77)],tints=(0xb3be8c,0xb3c69d,0xa7b986))


def casements(m,l,width,depth,levels,industrial,code,trim,clearance):
    """Window openings on the mapped walls of houses and service sheds.
    Work in the frame of the roof slab. Subtract its eave, drip and height
    to recover the wall faces exported by Surroundings.surroundings.
    """
    w=width-.491;d=depth-.741
    ox=w*.5;oy=d*.5
    origin=-levels*3.364-.242
    north=code in ('BH','MN')
    frame=0xc2cac3 if industrial else 0xcecebb if north else 0xdcd9c9
    jalousie=0x314e44 if code in ('MN','IM') else 0x414b55 if industrial else 0x625b49
    verticals=round(w/2.63) if not industrial else round(w/4.43)
    if w>4:
        for level in range(levels):
            z=origin+level*3.317+2.
            for sign in (-1,1):
                face=sign*(oy+.164)
                # The sill and jambs shade a broken band of glass.
                m.plane(l(0,face,z-.635),l.r*w*.81,Z*.156,frame)
                m.plane(l(0,face,z+.634),l.r*w*.81,Z*.136,frame)
                for x in np.linspace(-w*.381,w*.381,max(2,verticals+1)):
                    m.plane(l(x,face,z),l.r*.124,Z*1.242,frame)
                if clearance<115. and not industrial:
                    for x in (-w*.338,w*.338):
                        m.plane(l(x,face+.023*sign,z),l.r*min(.734,w*.082),Z*1.275,jalousie)
    if d>7. and clearance<133.:
        l.box(m,-w*.221,-oy-.623,origin+2.51,w*.358,1.317,.146,trim)
        for side in (-1,1):
            m.plane(l(-w*.221+side*w*.14,-oy-.226,origin+1.178),l.r*.154,Z*2.407,frame)
        m.plane(l(-w*.221,-oy-.217,origin+1.531),l.r*w*.231,Z*.919,GLASS)
        if not industrial:
            for x in (-ox+.783,ox-.783):
                m.plane(l(x,-oy-.174,origin*.5),l.r*.136,Z*(-origin),0x555959)
    if industrial or d<7.4:return
    # Broad terracotta or painted timber shutters break up long strip
    # glazing. Preserve real wall length at both ends of each facade.
    for side in (-1,1):
        x=side*(ox+.196)
        for level in range(levels):
            z=origin+level*3.317+1.927
            n=max(3,round(d/2.232))
            for k,y in enumerate(np.linspace(-d*.44,d*.44,n+1)):
                width=.291 if (k+level)%3 else .482
                m.plane(l(x,y,z),l.f*width,Z*1.47,jalousie)
            if clearance<118.:
                for y in (-d*.29,d*.217):
                    l.box(m,x,y,z+.827,.813,min(3.548,d*.316),.124,frame)
                    m.plane(l(x+side*.193,y,z+.912),l.f*min(3.33,d*.31),Z*.172,trim)


def roofs(g,label,colours,pitch,maximum,industrial=False):
    """Build regional roof profiles over existing depot footprints.
    Use real exported slab dimensions. A square shed must never share a
    guessed orientation with some nearby road or spectator enclosure.
    """
    from circuitlight import chunks,sites
    m=g.part(label+' • local roofs')
    built=0
    for name,kind,p,f in chunks(sites[g.code][0]):
        if not name.endswith('Paddock buildings'):continue
        assert len(p)%24==0
        boxes=p.reshape(-1,24,3)
        d=np.ptp(boxes[:,:,1],axis=1)
        wall=np.flatnonzero(np.isclose(d,5.834,atol=.001)|np.isclose(d,9.198,atol=.001))
        selected=[]
        for j in wall:
            if j+1==len(d) or abs(d[j+1]-.484)>.003:continue
            slab=boxes[j+1];rect=slab[:4][:,[0,2]]
            fwd=rect[1]-rect[0]
            width=np.linalg.norm(rect[2]-rect[1])
            depth=np.linalg.norm(fwd)
            if not 3.28<width<22.84 or depth>62.1 or depth<5.81:continue
            centre=rect.mean(axis=0)
            clearance,i=g.road.tree.query(centre)
            if clearance>515 or clearance<18.:continue
            gaps,track=g.road.tree.query(rect)
            sign=((rect-g.road.p[track])*g.road.r[track]).sum(axis=1)
            bound=np.where(sign<0,g.road.left[track],g.road.right[track])
            if np.any(gaps<bound+1.04):continue
            z=float(slab[:,1].max())
            if g.altitude(centre[None],True)[0]>z+1.98:continue
            selected.append((clearance,j,z,centre,fwd,width,depth))
        for clearance,j,z,centre,fwd,width,depth in sorted(selected,key=lambda r:r[0])[:maximum]:
            l=Local((*centre,z),fwd)
            x=width*.5+.193;y=depth*.5+.19
            h=max(1.21,min(x*pitch*g.random.uniform(.86,1.14),5.75))
            roof=g.random.choice(colours)
            wallColour=g.random.choice((0xbdb69f,0xdcd7c7,0xccb4a0,0xb99b80))
            trim=tone(roof,.72)
            hip=0 if industrial else min(y*.433,h*1.056)
            for side in (-1,1):
                a=l(side*x,-y,-.054);b=l(side*x,y,-.054)
                m.face([a,b,l(0,y-hip,h),l(0,-y+hip,h)],roof,hint=Z)
                m.face([l(-x,side*y,-.056),l(x,side*y,-.056),l(0,side*(y-hip),h)],
                       wallColour if not hip else tone(roof,.91),hint=l.f*side)
                if clearance<176:
                    l.box(m,side*x,0,-.098,.141,y*2,.239,trim)
                    if industrial:
                        for a in np.linspace(-.79,.79,max(2,round(depth/6.4))):
                            y0=a*y
                            l.beam(m,(0,y0,h+.031),(x*side,y0,-.049),.082,.068,SILVER)
                if clearance<211 and not industrial and side<0:
                    l.box(m,-x*.347,-y*.39,h-.26,.877,.777,1.97,0x934d3b if g.code=='BH' else wallColour)
                    l.box(m,-x*.347,-y*.39,h+.733,1.06,.99,.174,trim)
            if clearance<275:
                l.beam(m,(0,-y+hip,h),(0,y-hip,h),.202,.19,trim)
            if clearance<min(143.,49.+1.67*depth) and g.code in ('IM','MN','SZ','BH','TC'):
                casements(m,l,width,depth,2 if d[j]>6. else 1,industrial,g.code,trim,clearance)
            built+=1
    print(label,built,'pitched roofs')

def tricolore(g,label,spans):
    # Local supporter flags, with a few slack sections between fasteners.
    pole=g.part(label+' • support rails')
    silk=g.part(label+' • tricolori','Flag')
    for start,end,side in spans:
        for s in range(start,end,13):
            if g.random.random()<.43:continue
            i=s%g.road.n
            d=side*((g.road.right if side>0 else g.road.left)[i]+3.38)
            l=g.place(s,d)
            test=np.array([l(0,y)[:2] for y in [-1.82,0,1.82]])
            z=g.altitude(test);ob=g.altitude(test,True)
            if np.ptp(z)>1.5 or np.max(ob-z)>1.17:continue
            top=g.random.uniform(2.77,3.81)
            for y in (-1.89,1.89):l.tube(pole,(0,y,-1.145),(0,y,top+.17),.053,STEEL,6)
            def line(x,v):
                return l(side*(.136*sin(x*6.47-v*2.3)),side*x,top-.26*cos(x*.826)-v*1.81)
            for k,c in enumerate((0x117454,IVORY,0xba342e)):
                xx=np.linspace(k*1.26-1.89,k*1.26-.63,5)
                silk.grid([[line(x,v) for x in xx] for v in (.0,.5,1.)],c)

def monza(g):
    from paddocklife import apron
    apron(g,'Monza',-98,240,26.6,82.,[(-81,-21,42.,19,0),(-67,220,69.,21,1)])
    roofs(g,'Lombardia',(0x924932,0x9d5643,0x814435,0x775d52),.534,62)
    tricolore(g,'Lombardia',[(391,649,-1),(758,838,-1),(1137,1310,1),(1749,1956,-1),(3332,3484,1),
                              (3807,3968,-1),(4620,4970,1),(5084,5261,-1)])
    spectators(g,'Monza',[(417,685,-1,8.,12.,4.4),(741,937,1,10.,8.,3.2),(1260,1501,1,6.,8.,2.4),
                          (1640,1941,-1,6.,6.,3.1),(3281,3571,-1,7.,9.,3.6),(4636,4970,1,5.,6.,2.68)])
    # The gaps under the original oak and lime crowns should stay cool
    # and dark rather than exposing the full sky at road level.
    g.bank('Shrub edge • royal park',[(918,1284,1,5.,19.,.789,1.71,5.37),(1311,1637,-1,6.,12.,.841,2.13,5.77),
        (1716,2025,1,8.,16.,.788,1.69,4.32),(2151,2785,-1,6.,14.,1.12,1.76,3.61),
        (2772,3233,1,5.,12.,.76,1.9,4.91),(2964,3371,-1,6.,11.,.73,2.13,5.44),
        (3488,3816,1,7.,11.,1.02,1.62,4.73),(4266,4583,1,7.,14.,.984,1.54,3.2),
        (4993,5198,-1,5.,18.,.846,2.37,5.1)],tints=(0x9fae88,0x9ea18c,0xa4b685))
    grassland(g,'Lombardia • oak belt',(-1074,-686,1347,1658),5216,(8.6,17.3),False,82.,-12.,True)

def imola(g):
    from paddocklife import apron
    apron(g,'Santerno',-222,87,33.2,68.,[(-214,75,46.,19,-1),(-211,81,58.,21,1)])
    roofs(g,'Romagna',(0x9c5c43,0x8e4d3e,0x9b563e,0xa9654c,0xb2755b),.437,193)
    tricolore(g,'Romagna',[(543,748,-1),(1083,1191,1),(1598,1831,1),(3155,3450,1),(3960,4182,-1)])
    tents(g,'Tosa',[(1300,1428,-1,37.,12),(1691,1828,-1,34.,12),(2919,2981,1,27.,12),(4218,4381,-1,43.,11)])
    spectators(g,'Tosa',[(564,844,1,8.,8.,2.84),(1510,1770,-1,7.,12.,3.71),
                        (3104,3408,1,8.,8.,3.12),(3967,4216,-1,5.,10.,2.58)])
    fencing(g,'Santerno • orchards',[(1430,1648,-1,96.,5,1.38,True),(2807,3095,1,105.,7,1.23,True)])
    # Lombardy poplar rows between pasture and the vineyard hills.
    g.bank('Poplar avenue • Tosa',[(1213,1508,-1,44.,1.85,5.3,10.,17.),
        (1681,2090,-1,39.,1.96,5.86,11.1,17.4),(3205,3639,1,33.,2.3,6.78,9.2,16.1),
        (4141,4445,-1,24.,1.32,5.84,10.6,18.2)])
    g.bank('Shrub edge • Santerno',[(331,713,1,6.,9.,1.23,2.17,4.32),(816,1230,-1,7.,13.,.894,1.73,4.21),
        (1955,2374,1,6.,12.,.898,1.52,4.21),(2706,2946,-1,3.,13.,1.423,2.03,4.49),
        (3008,3335,1,8.,19.,.863,2.02,4.61),(4195,4461,-1,4.15,7.,.82,1.61,3.11)])
    grassland(g,'Santerno • alder grove',(-991,-1124,1378,-251),5353,(7.12,13.92),False,83.,8.85)


def kent(g):
    roofs(g,'Kent',(0x775143,0x6b5d58,0x7f5546,0x745d57,0x475057),.794,58)
    tents(g,'Druids',[(136,271,-1,43.,10),(337,472,-1,18.,11),(521,731,1,23.,14),
                      (895,1024,1,25.,10),(3204,3440,1,28.,11)],(IVORY,0x132d59,0x862634,0x263d58))
    spectators(g,'Druids',[(121,282,1,7.,12.,3.51),(319,488,-1,7.,9.,3.32),
                            (587,744,1,5.,11.,4.4),(761,901,-1,7.,11.,3.2),
                            (1239,1419,-1,9.,12.,2.58),(3171,3422,1,6.,11.,3.47)])
    camping(g,'Kent',[(276,528,-92.,18),(851,969,93.,17),(3142,3341,-94.,15)])
    fencing(g,'Brands • paddock',[(204,404,-1,95.,5,1.51,True),(737,830,1,48.,6,1.42,True),
                                  (1134,1459,1,83.,6,1.28,True)])
    g.bank('Shrub edge • coppice',[(511,777,-1,6.,14.,1.08,2.31,4.75),(877,1267,1,8.,15.,1.3,1.88,3.52),
        (1429,2141,1,6.,18.,.828,2.26,4.89),(1488,1901,-1,5.,16.,.771,1.91,4.51),
        (2062,2431,-1,5.,13.,.737,2.38,5.76),(2442,2993,1,4.,14.,.803,2.01,4.48),
        (2719,3128,-1,6.,13.,.828,1.78,5.1),(3211,3499,1,5.1,9.,.897,1.57,3.26)])
    grassland(g,'Kent • wooded ridge',(-1564,-1230,34,817),7658,(7.86,16.23),False,128.,17.43)

def workshop(g,label,spans,colour):
    m=g.part(label+' • club workshops')
    glazing=g.part(label+' • clerestories','Window')
    for station,offset,span in spans:
        l=g.place(station,offset)
        q=np.array([l(x,y)[:2] for x in (-6.8,0.,6.8) for y in np.arange(-span*.5,span*.5+1,5)])
        h=g.altitude(q)
        if np.ptp(h)>2.42 or not g.clear(q,h,7.3,3.42).all():continue
        g.avoid.append((l.o.x,l.o.y,span*.5+3))
        slot=round(span/5.)
        l.box(m,0,0,.96,12.97,span,6.8,0xa6afb1)
        l.box(m,0,0,4.32,13.93,span+.87,.72,colour)
        l.box(glazing,0,0,3.21,13.27,span-.38,1.07,GLASS)
        for side in (-1,1):
            l.beam(m,(0,0,6.2),(6.96*side,0,4.59),span+1.02,.23,0x808c95)
            m.face([l(-6.61,span*.5*side,4.49),l(6.61,span*.5*side,4.49),l(0,span*.5*side,6.13)],0xc2c8c4,hint=l.f*side)
            for j in range(slot):
                y=((j+.5)/slot-.5)*span
                l.box(m,6.55*side,y,.91,.24,span/slot-.39,3.24,0x565d63)
                l.box(m,6.91*side,y,2.55,1.24,span/slot-.17,.173,IVORY)
                l.box(m,6.58*side,y+span/(slot*2),1.24,.43,.147,6.,IVORY)
                for z in (.92,1.74):
                    l.box(m,6.7*side,y,z,.09,span/slot-.54,.093,0x464b52)
        l.box(m,0,0,6.28,.483,span+1.03,.27,colour)

def tsukuba(g):
    roofs(g,'Ibaraki',(0x8d9c9c,0x617789,0x638c9f,0x4b5969),.273,23,True)
    workshop(g,'Ibaraki',[(85,-74,27.),(164,-104,28.),(247,-138,41.),(278,-157,31.),
                          (1082,-72,25.),(1167,-86,31.),(1305,-91,27.),(1664,-83,35.),
                          (1817,-71,26.),(1883,-72,32.)],0x345479)
    tents(g,'Ibaraki',[(137,241,-1,21.,10),(956,1032,-1,25.,10),(1494,1643,-1,14.,11)],
          (0x2c4e80,IVORY,0xdae0de,0x246e8a))
    spectators(g,'Ibaraki',[(194,316,-1,5.,4.,3.21),(696,832,1,4.,6.,2.45),
                            (1018,1182,-1,6.,8.,2.3),(1473,1677,-1,7.,9.,3.61)])
    # Keep the long pit-lane camera above the hairpin clear.
    g.avoid.extend([(-47.86,-119.,11.),(-31.,-128.,11.),(-49.,-102.,13.),(14.9,-149.78,3.61)])
    g.bank('Shrub edge • Ibaraki',[(121,337,-1,5.,12.,1.1,1.37,3.95),(427,593,1,4.,13.,1.17,1.65,3.53),
        (797,1013,-1,8.,15.,1.03,1.43,2.94),(1090,1319,-1,4.4,12.,1.31,2.,4.61),
        (1547,1914,1,4.,13.,1.55,1.65,3.5)])
    grassland(g,'Ibaraki • field boundary',(-580,-505,669,664),3497,(5.02,11.21),False,105.,-3.,True)

def suzuka(g):
    from paddocklife import apron
    apron(g,'Mie',-76,312,25.1,82.,[(-62,-38,43.,28,-1),(-67,303,60.,22,1),(-54,298,74.,21,-1)])
    roofs(g,'Mie',(0x495562,0x6f7884,0x6d8495,0x53565e),.398,89)
    workshop(g,'Mie',[(174,-102,24.),(628,-129,26.),(1986,94,30.),(3691,103,29.),
                      (4577,-123,22.),(4867,-137,30.)],0x943b34)
    tents(g,'East course',[(806,954,-1,27.,14),(1189,1413,-1,26.,11),(1517,1678,-1,39.,12),
                            (3489,3744,-1,24.,11),(3887,3985,1,33.,12)],
          (IVORY,0xc5d0d2,0xb64233,0x2e5387))
    spectators(g,'East course',[(512,770,-1,13.,14.,3.65),(891,1311,1,12.,16.,3.14),
                                 (1423,1611,-1,18.,13.,3.85),(1720,1942,1,7.,14.,3.41),
                                 (3469,3753,-1,9.,13.,4.04),(3786,4033,1,12.,15.,3.18)])
    g.bank('Shrub edge • East course',[(452,806,1,6.,13.,.98,2.31,4.18),(988,1237,-1,6.,21.,.97,2.36,4.29),
        (1382,1748,-1,7.8,17.,.84,1.74,4.06),(1736,2127,1,6.8,15.,.965,1.88,5.61),
        (2665,3049,-1,9.,21.,.942,2.1,4.14),(3251,3674,1,5.,21.,1.1,1.88,4.51),
        (3656,3987,-1,9.,17.,1.11,1.74,4.03),(4538,4911,-1,6.,13.,1.51,1.65,3.5),
        (5251,5530,1,10.1,12.,1.39,1.91,4.4)])
    grassland(g,'Mie • forest belt',(-1544,-549,708,921),7138,(8.48,15.42),False,83.,29.)

outfields={'TC':tsukuba,'LS':laguna,'PI':bass_strait,'SZ':suzuka,'BH':kent,'YM':marina,'DY':daytona,
           'MN':monza,'IM':imola}

