"""Shore, transport network and landscape for the club map."""
from baybase import *

def island(g,bay,pts,tint,name='lawn',trees=1.,h=Z0):
    shape=area(pts)
    wall=shape.buffer(3.5,quad_segs=2)
    water=shape.buffer(6.8,quad_segs=1)
    poly(g,shape,h,tint,'Garden')
    poly(g,wall,h-.092,0xbcb9aa)
    flange(g,wall,-1,h-.092,0x7f817f,'Cliffs')
    poly(g,water,.33,0x999276,'Cliffs')
    flange(g,water,-2,.33,0x888a7a,'Cliffs')
    if trees:bay.land.append((shape,trees,h,name))
    return shape

def coast(bay):
    with Group('Koyo Bay • Seafront') as g:
        g('Water').plane((0,4500,0),(47000,0,0),(0,47000,0),0x15748b)
        west=[(-1880,-942),(-1090,-530),(-863,-85),(-662,31),(-519,16),(-441,-40),
              (-378,-15),(-362,49),(-412,101),(-490,109),(-475,167),(-383,190),
              (-310,241),(-285,393),(-344,576),(-317,743),(-443,887),(-492,1101),
              (-409,1225),(-509,1480),(-1011,1685),(-1750,1322),(-2445,675)]
        east=[(132,-196),(221,-191),(268,-171),(298,-204),(217,-234),(197,-335),
              (268,-378),(442,-408),(1970,-123),(2381,781),(1719,1340),(1021,1379),
              (912,1113),(754,798),(473,708),(326,581),(344,518),(241,427),(185,366),
              (183,249),(288,156),(402,190),(487,163),(450,78),(312,43),(220,11),(167,-79)]
        foreground=[(-870,-1011),(-819,-432),(-502,-263),(-359,-284),(-287,-356),(-244,-288),
              (-190,-228),(-122,-237),(-77,-273),(-49,-309),(-3,-352),(54,-338),
              (74,-236),(121,-183),(210,-199),(236,-250),(218,-354),(166,-404),
              (189,-472),(241,-470),(337,-408),(546,-390),(877,-571),(628,-1071)]
        # Separate marinas on either side of the workshop road.
        east=[(272,-175),(388,-195),(502,-322),(691,-237)]+east[8:]
        island(g,bay,loop(west,270),0x6c9242,'Cape',.86)
        island(g,bay,loop(east,290),0x70904b,'Headland',.93)
        island(g,bay,loop(foreground,252),0x819e4a,'Boulevard',.95)
        island(g,bay,loop([(-207,68),(-253,-19),(-242,-121),(-202,-154),(-153,-167),(-66,-149),(-29,-97),
                (72,-49),(118,32),(97,116),(135,201),(67,251),(-28,211),(-126,141)],196),0x7a9a49,'Central',.808)
        for x,y,a,b in [(-123,866,97,126),(37,607,95,64),(233,1030,130,129),(440,1107,66,87),(-133,1373,100,137)]:
            p=[(x+a*cos(t)*U(.82,1),y+b*sin(t)*U(.82,1)) for t in angle_span(13)]
            island(g,bay,loop(p,63),0x5b7c4c,'Islets',1.34)
        # Far side of the strait. Mostly screened by the railway viaduct.
        island(g,bay,loop([(-2675,2046),(-900,2158),(-549,1877),(-152,2078),(712,1777),
                            (2022,1922),(3513,2429),(2941,3489),(-3045,3291)],191),
               0x5c7747,'Metropolis',0)

def hills(bay):
    rng=np.random.default_rng(7228)
    with Group('Landforms • Mt. Koyo') as g:
        def ridge(cx,cy,rx,ry,peak,colour,rough,points=166,alpine=False):
            # Multi octave relief with fluted slopes near the top.
            m=round(points*.67)
            v,u=np.meshgrid(np.linspace(-1,1,m),np.linspace(-1,1,points),indexing='ij')
            x=cx+rx*u;y=cy+ry*v
            r=np.hypot(u,v)
            angle=np.arctan2(v,u)
            if alpine:
                a=np.maximum(0.,r-.041)
                cone=(1-np.minimum(1,a*1.12))**2.28+.012*np.sin(32*angle+np.sin(r*24))*np.minimum(1,r*10)
                slope=cone-np.exp(-r**2/.0012)*.047
            else:slope=(1-np.minimum(1,r))**1.34
            z=np.zeros_like(x)
            for f in (3.4,6.8,12.6,26.1,54.,102.):
                for j in range(3):
                    t=rng.random()*tau
                    z+=np.sin((u*cos(t)+v*sin(t))*f+rng.random()*tau)/f**.83
            z*=rough
            shape=(.47+np.clip(1-r,0,1)*.4)
            z=peak*(slope+z*shape)*np.clip((1.-r)*4.2,0,1)-7
            verts=np.stack([x,y,z],axis=-1)
            def tint(j,i):
                rel=z[j,i]/peak*.99
                if alpine:
                    if rel>.61+.077*sin(angle[j,i]*28)+.064*sin(angle[j,i]*47+rel*11):return 0xf5f9fc
                    if rel>.28:return 0x716c70
                return tone(colour,1.0+.13*sin(u[j,i]*23+v[j,i]*18))
            g('Mountains').grid(verts,tint)
        ridge(-2900,11600,5700,4860,1824,0x3e5c63,.072,252,True)
        for k in range(10):
            ridge(-8146+k*1810,U(4380,7180),U(1670,3920),U(1430,2420),U(458,990),P([0x36504d,0x244b42,0x3c5043]),.35,128)
        for data in [(-2880,2090,1670,1370,612),(-1309,1510,835,607,217),(-1515,423,656,781,311),
            (1553,883,821,877,282),(2035,1625,1011,730,411),(3376,3215,2012,1604,575),
            (698,1117,248,350,116),(696,351,218,281,115),(-674,-9,188,191,67)]:
            ridge(*data,P([0x617f42,0x466638,0x497649]),.21,110)

def avenue(g,bay,name,pts,w=13.,height=Z0+.34,bridge=False,closed=False,paint=True,tree=True,n=140,deck=0):
    a=spline(pts,n,closed)
    z=np.full(n,height)
    if deck:z+=np.maximum(0.,np.sin(np.linspace(0,pi,n)))**1.48*deck
    coords=xyz(a,z)
    d=np.roll(coords,-1,0)-np.roll(coords,1,0)
    if not closed:d[0]=d[1];d[-1]=d[-2]
    side=np.stack([d[:,1],-d[:,0],d[:,2]*0],axis=-1)
    side/=np.maximum(.001,np.linalg.norm(side,axis=1)[:,None])
    align=LineString(np.vstack([a,a[0]]) if closed else a)
    bay.occupy(align.buffer(w*.5+1.5,quad_segs=3))
    strip(g('Paving'),coords,w,0x535966,loop=closed)
    extent=float(align.length)
    if paint:
        strip(g(),coords+[0,0,.04],.26,0xf3df9f,loop=closed)
        for sign in (-1,1):
            strip(g(),coords+[0,0,.04],.225,0xf9f7f2,sign*(w*.5-.86),closed)
            strip(g('Paving'),coords+[0,0,.06],2.14 if not bridge else 1.44,0xb2b2a9,sign*(w*.5+.67),closed)
            if bridge:
                edge=coords+side*sign*(w*.5+.27)
                g().grid([edge+[0,0,-1.84],edge+[0,0,.79]],0xc8c7bf,loop=closed)
                g().pipe(edge+[0,0,.82],.174,0xf4f7f9,6,closed)
        if bridge:
            strip(g('Paving'),coords+[0,0,-1.79],w+1.3,0x899099,loop=closed)
            for i in range(1,n-1,max(1,round(24*n/extent))):
                x,y,h=coords[i]
                g().cyl((x,y,-.8),(x,y,h-1.5),1.59,0xb3b8b7,8)
                g().beam(coords[i]-side[i]*w*.41-Z*2.33,coords[i]+side[i]*w*.41-Z*2.33,2.4,1.23,0xb0b2b7)
        if tree and not bridge:
            for i in range(1,n-1,max(1,round(16*n/extent))):
                for sign in (-1,1):
                    v=coords[i]+side[i]*sign*(w*.5+2.4)
                    bay.verges.append((v[0],v[1]))
    if name:bay.route(name,coords+side*(w*.25),closed)
    return coords,side

def network(bay):
    with Group('Boulevards') as g:
        a=avenue(g,bay,'Loop',[(-214,-538),(-227,-428),(-181,-308),(-110,-287),(-21,-385),(62,-407),
            (113,-373),(164,-343),(132,-311),(79,-288),(89,-239),(155,-214),(206,-254),(177,-370),
            (118,-451),(40,-472),(-82,-455),(-164,-499)],13.,closed=True,tree=True,n=244)
        avenue(g,bay,'Harbour',[(-499,-355),(-355,-313),(-276,-329),(-207,-375)],bridge=True,deck=4.5)
        avenue(g,bay,'Pier',[(-166,-296),(-141,-242),(-98,-182),(-81,-124),(-32,-62)],bridge=True,deck=6)
        avenue(g,bay,'Crossing',[(87,-243),(54,-187),(29,-125),(-32,-62)],bridge=True,deck=8.)
        avenue(g,bay,'Coast',[(201,-272),(248,-240),(267,-172),(299,-112),(334,-65),(441,-36)],bridge=True,deck=7.2)
        avenue(g,bay,'Marine',[(306,-101),(373,-174),(483,-147),(523,-74),(478,-1),
            (348,12),(240,-53),(237,-110)],w=11.5,closed=True)
        avenue(g,bay,'Circle',[(-80,-125),(-31,-62),(62,-26),(87,14),(75,69),
              (18,118),(-79,77),(-131,19),(-214,-41),(-216,-107),(-170,-136)],closed=True)
        avenue(g,bay,'South Pier',[(-395,-18),(-342,35),(-288,39),(-209,10),(-133,20)],bridge=True,deck=5.)
        avenue(g,bay,'Western', [(-394,-16),(-488,-5),(-542,82),(-494,177),(-371,248),(-335,347),(-392,508)])
        avenue(g,bay,'Club Bridge',[(-75,80),(-167,172),(-249,239),(-366,257)],15.,bridge=True,deck=7.)
        avenue(g,bay,'Seaside',[(86,42),(167,69),(217,122),(300,149),(338,214)],bridge=True,deck=6.)
        avenue(g,bay,'Bay Road',[(368,11),(468,93),(509,153),(456,220),(346,214),
            (231,263),(240,374),(386,479),(550,368),(517,242)],15.,closed=False)
        avenue(g,bay,'Foothills',[(453,217),(636,135),(767,124),(826,235),(863,502),
                            (690,652),(448,609),(364,471)],w=16.)

