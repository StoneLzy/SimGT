"""European venues: terrain, infrastructure, service link and seating.
Run via Blender Python from the project root. See Docs/Sources.md for data.
"""
from grandprix import *
from survey import unit, right
from scipy.ndimage import gaussian_filter1d
from shapely.geometry import LineString
from types import SimpleNamespace

class Continental(RacePark):
 def __init__(self,code):
    super().__init__(code)
    self.datum={'IM':40.,'RB':678.,'BH':111.,'MN':178.,'SP':365.}[code]
    self.rng=Random(1931+{'IM':46,'RB':61,'BH':32,'MN':14,'SP':52}[code])
    self.woodland={'IM':[(542,1268),(1490,1619),(2084,3116),(3331,3554),(3762,4003),(4310,4558)],'RB':[(1240,2054),(2088,2352),(3460,3790)],'BH':[(1538,3203)],'SP':[(1217,2183),(2540,5984)],'MN':[(576,4930)]}[code]
    if hasattr(self,'link'):
        self.linkRight=right(unit(np.gradient(self.link[:,:2],axis=0)))
        self.inner=cKDTree(self.link[:,:2])
        self.footprints.append(LineString(self.link[:,:2]).buffer(6.7))
    self.maps[0].values[:]=gaussian_filter(self.maps[0].values,1.13)
    if code=='BH':
        self.corners=[(235,1,3),(560,1,3),(819,-1,2),(1247,-1,3),(2024,1,4),
                      (2342,1,3),(2737,1,3),(2977,-1,2),(3397,1,3)]
        self.bands=[(45,179,-1),(211,359,-1),(536,668,-1),(758,912,1),
          (1154,1330,1),(1422,1544,-1),(1927,2149,-1),(2349,2453,-1),
          (2736,2864,-1),(2956,3108,1),(3400,3647,-1),(3700,3911,1)]
        self.pennants=[(-192,-89,-1),(33,178,-1),(520,607,-1),(1021,1095,1),(3371,3440,-1)]
    elif code=='IM':
        self.corners=[(691,-1,5),(1324,-1,4),(1688,-1,3),(2320,-1,3),(2732,1,3),
                      (2844,1,1),(3353,1,4),(4125,-1,4),(4266,-1,1)]
        self.bands=[(-184,26,-1),(82,282,-1),(409,548,-1),(612,741,1),(858,971,1),
          (1187,1360,1),(1448,1512,-1),(1627,1782,1),(2006,2117,-1),(2284,2411,1),
          (2692,2827,-1),(2894,3018,1),(3286,3356,-1),(3400,3518,1),(3699,3832,1),
          (3989,4092,-1),(4174,4367,1),(4571,4657,-1)]
        self.pennants=[(-118,120,-1),(298,359,-1),(798,836,-1),(1297,1366,1),
                       (1796,1909,1),(2820,2981,-1),(3271,3350,-1),(4235,4327,1)]
    elif code=='RB':
        self.corners=[(454,1,5),(1398,1,5),(2209,1,5),(2667,-1,4),(3106,-1,2),(3772,1,3),(4005,1,2)]
        self.bands=[(-121,25,-1),(145,386,-1),(482,675,-1),(926,1116,1),
            (1288,1544,-1),(1654,1741,1),(2089,2341,-1),(2488,2615,-1),
            (2681,2840,1),(3004,3170,1),(3236,3415,-1),(3628,3861,-1),(4023,4212,-1)]
        self.pennants=[(-28,109,-1),(522,662,-1),(1259,1316,-1),(1519,1587,-1),
                       (2281,2446,-1),(3541,3670,1),(4031,4121,-1)]
    elif code=='MN':
        self.corners=[(905,1,6),(2125,-1,5),(2494,1,3),(2857,1,3),(3932,-1,5),(5094,1,6)]
        self.bands=[(24,207,1),(162,398,-1),(623,790,-1),(864,931,-1),(1021,1294,-1),
          (1384,1622,-1),(1897,2078,1),(2161,2309,-1),(2444,2601,-1),(2784,2975,-1),
          (3407,3552,-1),(3756,3910,1),(4057,4150,-1),(4204,4332,1),(4656,4761,-1),
          (4981,5110,-1),(5173,5331,-1),(5390,5510,-1),(5652,5762,-1)]
        self.pennants=[(41,217,-1),(301,424,-1),(783,875,-1),(2925,2997,-1),(5278,5424,-1)]
    else:
        self.corners=[(374,1,4),(2419,1,5),(2982,1,3),(3281,-1,2),(3863,-1,4),
          (4486,1,4),(4957,1,3),(6156,-1,2),(6736,1,6)]
        self.bands=[(18,259,1),(182,312,-1),(363,531,-1),(638,815,-1),(1044,1180,-1),
           (1220,1411,1),(1507,1688,-1),(2082,2314,-1),(2392,2480,-1),(2649,2759,-1),
           (2887,3105,-1),(3268,3381,1),(3490,3611,-1),(3876,4061,1),(4225,4326,1),
           (4464,4550,-1),(4618,4701,1),(4990,5118,-1),(5290,5479,-1),(5687,5900,-1),
           (6115,6253,1),(6493,6655,-1),(6739,6778,-1),(6901,6982,-1)]
        self.pennants=[(16,154,-1),(581,701,-1),(918,1064,-1),(1490,1545,1),(3650,3745,1),(6613,6702,-1)]
 def ground(self,pts):
    pts=np.asarray(pts)
    dist,idx=self.tree.query(pts)
    side=np.sum((pts-self.p[idx])*self.r[idx],axis=1)
    rim=np.where(side<0,self.left[idx],self.right[idx])+1.6
    pit=(side*self.pitSide>0)&(self.pit[idx]*self.pitSide>3.)
    rim[pit]=np.maximum(rim[pit],abs(self.pit[idx[pit]])+8.)
    q=pts/self.scale
    near=self.maps[0](np.clip(q,-1790.,1790.))
    mix=ramp((np.max(np.abs(q),axis=1)-1560.)/204.)
    raw=near+(self.maps[1](q)-near)*mix-self.datum
    road=self.e[idx]-self.bank[idx]*np.clip(side,-rim,rim)-.235
    # Short grading zone next to the rail, then transition into the DEM.
    blend=ramp((dist-rim)/np.clip(rim*.9,21,51))
    h=road+(raw-road)*blend
    if hasattr(self,'link'):
        d,j=self.inner.query(pts)
        crossfall=((pts-self.link[j,:2])*self.linkRight[j]).sum(axis=1)
        floor=self.link[j,2]-self.link[j,3]*crossfall-.269
        # Only grade the service link near its footprint. A global height
        # cap would cut through the high ground in Styria and the Ardennes.
        h-=np.maximum(h-floor,0)*(1.-ramp((d-4.69)/10.))
    return h
 def runoff(self,block,kind,a,a1,b,b1,s,sign,edge,grass,kerb):
    limit=self.verges[s,int(sign>0)]
    if kind.surface=='Gravel':
        x=min(b,max(a,self.w[s]+abs(limit)));y=min(b1,max(a1,self.w[(s+1)%self.n]+abs(limit)))
        if x>a+.01 or y>a1+.01:
            block(edge if limit<0 else grass,a,x,a1,y,-.002,-.007,0xcacac6 if limit<0 else 0xedf1dc)
            if limit<-5:
                colors=[0x24835b,0xe9e5db,0xc52c25] if self.code in ('MN','IM') else [0xd52a31,ivory,0xd52a31] if self.code=='RB' else [0x377556,0xf6f2dc,0x397554]
                for j,col in enumerate(colors):
                    k=.12*j+.04;v=k+.117
                    block(kerb,mix(a,x,k),mix(a,x,v),mix(a1,y,k),mix(a1,y,v),.002,.002,col)
            a,a1=x,y
    n=max(1,int(max(b-a,b1-a1)/6.+.66))
    for j in range(n):
        i=j/n;k=(j+1)/n
        block(kind,mix(a,b+.27,i),mix(a,b+.27,k),mix(a1,b1+.27,i),mix(a1,b1+.27,k),
              -.007-i*.018,-.007-k*.018,0xebeee3 if kind.surface=='Field' else 0xf1f1ea)
 def pitShortcut(self,surf,mark):
    edge=self.part('Pit entry wall' if self.code=='RB' else 'La Source service barrier','Concrete','Pit lane')
    guard=self.part('Inner pit rail','Safety','Pit lane')
    def vertex(j,x,h):
        p=self.link[j];q=self.linkRight[j]
        return Vector((p[0]+x*q[0],p[1]+x*q[1],p[2]+h-p[3]*x))
    for j in range(len(self.link)-1):
        def patch(m,x0,x1,h,col):
            m.face([vertex(j,x0,h),vertex(j,x1,h),vertex(j+1,x1,h),vertex(j+1,x0,h)],col,hint=Z)
        patch(surf,-4.32,4.32,-.013,0xefece4)
        patch(mark,-2.02,-1.86,.017,white)
        patch(mark,1.86,2.02,.017,yellow)
        if j>11 and (self.code!='RB' or j<len(self.link)-24):
            a,b=vertex(j,3.82,.407),vertex(j+1,3.82,.407)
            edge.beam(a,b,.35,1.24,0xafb1ad)
            if not j%4:edge.cyl(a+Z*.43,a+Z*2.09,.042,steel)
        if (37<j<216 if self.code=='RB' else 50<j<129):
            a,b=vertex(j,-3.6,.32),vertex(j+1,-3.6,.32)
            guard.beam(a,b,.425,1.129,red if j//4%2 else yellow)
    edge.bake();guard.bake()

 def stands(self):
    if self.code=='IM':
        self.tribune(102,266,-19.24,9,(9,17),1,'A')
        self.covered={-187,25,1304,1703,2887,3998}
        self.bleachers=[(-187,-24,117,18),(25,-27,87,20),(494,-76,36,11),(544,-49,29,17),
          (673,-41,74,13),(778,-51,54,14),(877,-31,44,13),(1304,-29,66,18),
          (1386,-56,81,18),(1703,69,63,19),(1761,48,55,15),(2350,55,68,13),
          (2760,-58,39,14),(2844,-54,42,15),(2887,-59,39,17),(2955,-40,38,15),
          (3338,-56,58,19),(3461,51,61,13),(3968,23,32,19),(3998,24,22,19),
          (4121,59,77,22),(4259,53,82,20),(4351,36,57,14)]
    if self.code=='RB':
        self.tribune(-98,280,-20.56,19,(13,20),1,'ST')
        self.covered={343,542,619,696,800,1469,2250}
        self.bleachers=[(343,-30,54,15),(393,-54,62,18),(456,-73,56,18),
          (542,-33,64,21),(619,-31,71,23),(696,-33,75,23),(800,-37,98,25),
          (903,-40,103,24),(1309,-64,82,19),(1436,-116,55,24),(1469,-81,51,22),
          (2108,-66,46,16),(2250,-107,71,25),(2321,-78,56,16),(2717,-59,89,18),
          (3093,-58,103,24),(3414,-36,88,17),(3801,-85,95,19),
          (3907,-64,73,20),(3987,-65,53,22),(4094,-52,99,21)]
    if self.code=='BH':
        self.covered={114,180,422}
        self.bleachers=[(-25,-20.7,43,13),(114,-19.5,81,16),(180,-26,44,15),(422,-50,31,14),
                        (495,-27,34,9),(572,-41,39,10),(947,-24,44,8),(3432,-47,43,11)]
    if self.code=='MN':
        self.tribune(38,261,-22.34,12,(12,18),2,'26')
        self.tribune(274,346,-24.89,4,(10,21),1,'01')
        self.covered={402,505,835,1041,4128,5510}
        self.bleachers=[(402,-24,88,19),(505,-24,78,18),(751,-22,49,18),(835,-29,62,23),
           (912,-57,51,22),(959,67,69,19),(1041,-45,89,23),(1170,-28,43,13),(2056,42,47,14),
           (2127,53,51,20),(2233,-49,46,20),(2536,-54,56,21),(2888,-50,52,17),
           (3929,56,57,18),(3997,-55,36,22),(4084,45,66,19),(4128,68,57,18),
           (4211,-32,74,23),(4299,55,82,21),(4381,36,52,16),(4942,-27,65,20),
           (5014,-38,54,17),(5117,-70,77,24),(5341,-57,65,19),(5403,21,51,15),
           (5471,23,49,14),(5510,-35,71,16),(5629,-27,71,17),(5753,-26,76,18)]
    if self.code=='SP':
        self.tribune(12,111,-22.43,5,(11,16),1,'G1')
        self.covered={235,398,655,781,1275,1350,6800}
        self.bleachers=[(235,-29,61,15),(329,-51,57,18),(398,-74,54,21),(471,-65,36,23),
           (655,-37,98,20),(781,-34,73,24),(880,-31,66,15),(968,-36,68,16),
           (1058,-56,47,16),(1206,-53,52,20),(1275,-43,85,29),(1350,-44,57,29),
           (2311,-46,78,19),(2397,-62,57,15),(2664,-52,57,17),(3058,-62,66,18),
           (3868,79,62,15),(3941,79,67,16),(4432,-39,42,15),(4673,57,61,16),
           (4925,-46,53,12),(6014,52,58,14),(6645,-34,51,20),(6723,-57,56,22),
           (6800,-57,57,23),(6861,-44,51,21),(6948,-27,67,21)]
    super().stands()
 def pavilion(self,s,off,width,depth,stories,title,accent,base=0.,tall=False):
    # Split a long hospitality building across the gradient. The cantilever
    # and stair core face the spectators, with actual glazing on each gallery.
    l=self.frame(s,off,base,reverse=off<0)
    self.footprint(l,depth*.5,0,depth+3,width+1)
    m=self.part(title+' • frame','World','Hospitality')
    glass=self.part(title+' • windows','Window','Hospitality')
    lamps=self.part(title+' • downlights','Light','Hospitality')
    h=3.46
    l.box(m,depth*.5,0,-.02,depth,width,7.32,0xa49e90)
    l.box(m,depth*.609,0,1.8+stories*h*.5,depth*.69,width-.38,stories*h+3.11,0xb6bec1)
    for i in range(stories):
        z=h*i+3.62;x=(-1.31 if tall and i==stories-1 else .0)
        color=accent if i==0 or i==stories-1 else 0xbebfb8
        l.box(m,x+depth*.5,0,z,depth+1.64,width,.41,0xe3e3dc)
        l.box(m,x-.776,0,z+.097,.38,width,.53,color)
        l.box(glass,x+.071,0,z+1.79,.128,width-.38,2.815,0x3b5c6c)
        for side in (-1,1):
            l.box(glass,x+depth*.366,side*(width*.5-.13),z+1.79,depth*.742,.227,2.99,0x405f6d)
            l.box(m,x-.172,side*(width*.5-.067),z+1.631,.41,.227,h,0xe4e8e3)
        n=round(width/1.96)
        for t in range(n+1):
            y=(t/n-.5)*(width-.44)
            l.box(m,x-.137,y,z+1.77,.232,.097 if t%4 else .213,2.993,0x353c3d if t%4 else ivory)
            if not t%4 and t<n:
                l.box(lamps,x-.29,y+1.75,z+3.088,.114,2.77,.048,0xe6e8dd)
        l.box(m,x-.251,0,z+.498,.364,width,.296,0x81898b)
    z=stories*h+3.777
    l.box(m,depth*.5-1.18,0,z,depth+4.35,width+.85,.613,ivory)
    l.box(m,depth*.5,0,z+.874,depth*.47,width*.49,1.845,0x8c9190)
    l.panel(m,-3.399,0,z+.23,-1,width*.935,1.329,title,accent,ivory)
    for i in range(3):
        x=1.486+i*1.33;y=width*(.243-.142*i)
        l.tube(m,(x,y,z),(x,y,z+4.811+i),.068,grey)
        for j in range(3):l.box(m,x,y,z+4+i-j*.427,.051,1-j*.18,.054,steel)
    m.bake();glass.bake();lamps.bake()
 def paddock(self):
    if self.code=='IM':
        self.mainBuilt.update([60890960,60890959,487546420])
        self.building(-191,52,36,15.62,24.04,1)
        self.pavilion(81,25.8,35,13.3,4,'IMOLA',0xc01d26,0.,True)
        self.pavilion(135,28,67,16.63,2,'AUTODROMO',0xc51b2d)
        self.pavilion(-63,60,102,14.8,2,'EMILIA ROMAGNA',0x323337)
        self.pavilion(303,-32,51,13,2,'RIVAZZA',0xce2623)
        self.marquees([(714,-95),(1141,-57),(1754,102),(3304,-85),(4186,82)])
        self.towerImola()
    if self.code=='RB':
        self.mainBuilt.add(118364939)
        self.building(-28,233,36,14.23,22.68,1)
        self.pavilion(251,26,32,13.64,3,'SPIELBERG',0xb9212d,0.,True)
        self.pavilion(55,53,86,20.4,2,'STEIERMARK',0x284065)
        self.pavilion(200,57,76,19.62,2,'MURTAL',0xc4273a)
        self.marquees([(585,-92),(695,-89),(877,-106),(1310,-133),(2355,-117),(3873,-107)])
        self.hillArch()
    if self.code=='BH':
        self.mainBuilt.update([28767014,115380266])
        for i in range(5):self.pitrow(-232+45*i,-187+45*i,6,11.87,20.53,True,1+i*6)
        self.pavilion(8,24,21.2,11.51,2,'BRANDS HATCH',0xa92824)
        self.pavilion(42,-18.73,50.1,12.72,3,'BRABHAM',0xab241b,.35)
        self.pavilion(97,-36.81,53.2,10.42,3,'STEWART',0xb52e1f,.53)
        self.pavilion(-89,-23.4,54,10.6,2,'KENT',0x313b47)
    if self.code=='MN':
        self.mainBuilt.update([34404652,194458105])
        self.building(3,239,33,22.17,26.3,1)
        self.pavilion(258,29.72,31,16.77,5,'MONZA',0x0b7047,0.,True)
        self.pavilion(313,29.27,71,18.09,2,'AUTODROMO NAZIONALE',0x126947)
        self.pavilion(472,-37.11,38,12.6,2,'LOMBARDIA',0x11734f)
    if self.code=='SP':
        self.mainBuilt.update([77352246,77352249])
        self.building(-4,283,41,24.71,22.64,1)
        self.pavilion(300,27.6,27,16.57,4,'SPA',0x282f38,0.,True)
        self.pavilion(155,48.27,61,13.5,3,'ARDENNES',0x3f4656)
        for j in range(5):
            s=612+57*j
            self.pitrow(s,s+56,8,12.5,max(abs(self.wall(s,1))+8,23),True,1+j*8)
    self.service()
    self.pylon()
 def pylon(self):
    s,a={'IM':(279,-15.12),'RB':(306,-17.88),'BH':(-5,-16.42),'MN':(369,-18.2),'SP':(143,-17.69)}[self.code]
    f=self.frame(s,a);m=self.part('Lap tower','World','Timing')
    h=14.9 if self.code=='BH' else 23.4
    f.box(m,0,0,h*.47,1.731,2.322,h*1.14,0x30373e)
    for i in range(8):
        y=h-3.1-i*(h-4.7)/8
        f.sign(m,0,-1.165,y,1.393,.98,str(i+1)+'  '+('%02d'%((37*i+6)%70)),0x11171b,0xeda653,False)
    f.box(m,0,0,h,2.144,2.76,2.139,ivory)
    f.sign(m,0,-1.392,h,1.996,.82,'LAP',ivory,black,False)
    m.bake()

 def hillArch(self):
    # Walkway, exhibition arch and inclined braces on the infield bank.
    m=self.part('Murtal • ring structure','World','Infield')
    l=self.frame(3183,-85)
    l.o.z=float(self.triangleHeight(np.array([l.o[:2]]))[0])
    for i in [-1.,1.]:
        l.box(m,9.9*i,0,-.31,7.2,10.,2.14,0x858483)
        l.beam(m,(9.9*i,-4,0),(11.6*i,1.3,8.16),.54,.71,0x57575c)
    for u in [0.,.91]:
        path=[l(12.52*cos(a),u+2.9*sin(a),6.1+12.28*sin(a)) for a in seq(-.534,pi+.534,72)]
        m.pipe(path,.68,0xadb4b7,12)
    for a in seq(-.42,pi+.42,19):
        x,z=12.52*cos(a),6.1+12.28*sin(a)
        l.beam(m,(x,2.9*sin(a),z),(x,.91+2.9*sin(a),z),.72,.92,0x51575c)
    m.bake()
 def towerImola(self):
    m=self.part('Imola • timing tower','World','Hospitality')
    win=self.part('Scoring control','Window','Hospitality')
    l=self.frame(182,26.)
    l.box(m,0,0,10.9,8.3,9.18,23.2,0xede4cc)
    for i in range(6):
        z=4.1+i*3.0
        l.box(m,-1.1,0,z,12.3,13.42,.62,0xc9c1b2)
        l.box(win,-1.21,0,z+1.38,11.9,12.97,2.21,0x334251)
        for y in (-6.5,-3.25,0,3.25,6.5):l.box(m,-7.23,y,z+1.41,.17,.19,2.34,ivory)
    l.box(m,-1.1,0,22.5,13.52,14.11,.86,0xbe1930)
    for y in [-4.,0.,4.]:l.tube(m,(0,y,22.9),(0,y,27.6),.065,steel)
    m.bake();win.bake()
 def bridges(self):
    if self.code=='IM':
        self.bridge(0,'IMOLA',0xbb2022,ivory,6.78,1.52,True,True)
        self.bridge(218,'AUTODROMO',0x26513a,white,6.96,1.42,True,True)
        self.bridge(464,'TAMBURELLO',red,white,6.51,3.53)
        self.bridge(1102,'FORMA',yellow,black,6.45,1.66,False,True)
        self.bridge(1998,'PIRATELLA',red,white,6.43,3.21)
        self.bridge(2528,'MERIDIAN',black,lime,6.49,1.73,False,True)
        self.bridge(3172,'ACQUE   MINERALI',0x28513a,ivory,6.56,3.67)
        self.bridge(3854,'RIVAZZA',red,ivory,6.71,3.12)
        self.bridge(4587,'KESSEN',0xcc2028,ivory,6.48,1.48,False,True)
    if self.code=='RB':
        self.bridge(0,'SPIELBERG',0x172c52,white,6.81,1.45,True,True)
        self.bridge(121,'STEIERMARK',0xb41f32,white,6.88,1.51,True,True)
        self.bridge(719,'MERIDIAN',0x172c52,ivory,6.68,3.67)
        self.bridge(1193,'VECTOR',red,ivory,6.73,1.6,False,True)
        self.bridge(1987,'TANDEM',0x21294b,yellow,6.57,3.12)
        self.bridge(2501,'NORTHSTAR',0x243861,ivory,6.36,1.65,False,True)
        self.bridge(3558,'SPIELBERG',0x182458,white,6.51,3.46)
        self.bridge(4182,'KESSEN',red,white,6.66,1.64,False,True)
    if self.code=='BH':
        self.bridge(0,'BRANDS   HATCH',0x882825,white,6.52,1.43,True,True)
        self.bridge(503,'KESSEN',red,white,6.13,3.22)
        self.bridge(1591,'KENT',0x215a44,white,6.24,3.37)
        self.bridge(3308,'MERIDIAN',0x292f36,lime,6.46,3.19)
        self.kent()
    if self.code=='MN':
        self.bridge(0,'MONZA',0x185844,white,6.97,1.42,True,True)
        self.bridge(309,'AUTODROMO   NAZIONALE',0x156347,white,6.92,1.46,True,True)
        self.bridge(513,'FORMA',yellow,black,6.99,4.33)
        self.bridge(796,'NORTHSTAR',0x224883,white,6.84,1.55,False,True)
        self.bridge(1954,'TANDEM',0x28487b,white,6.43,3.4)
        self.bridge(2659,'VECTOR',0x35434c,white,6.83,1.6,False,True)
        self.bridge(3864,'KESSEN',red,ivory,6.88,3.11)
        self.bridge(4356,'TANDEM',0x28487b,white,6.51,3.82)
        self.bridge(4868,'FORMA',yellow,black,6.82,1.45,False,True)
        self.bridge(5411,'ACUITY',white,blue,6.67,1.51,False,True)
        self.ovale()
    if self.code=='SP':
        self.bridge(0,'SPA   FRANCORCHAMPS',0x252c33,white,6.89,1.44,True,True)
        self.bridge(124,'SPA',0x292d30,yellow,6.68,1.39,True,True)
        self.bridge(856,'ACUITY',0x204070,white,7.215,3.84)
        self.bridge(1453,'ARDENNES',0x234235,white,6.55,3.12)
        self.bridge(2035,'FORMA',yellow,black,6.8,1.51,False,True)
        self.bridge(2774,'KESSEN',red,white,6.66,3.35)
        self.bridge(3678,'KAIYO',0xd2dfd8,red,6.71,1.39,False,True)
        self.bridge(4351,'MERIDIAN',0x343434,lime,6.52,3.31)
        self.bridge(4850,'ACUITY',0x204070,white,6.65,1.48,False,True)
        self.bridge(5583,'VECTOR',black,white,6.71,3.31)
        self.bridge(6422,'KESSEN',red,white,6.92,1.464,False,True)
        self.ardennes()
 def kent(self):
    # Grand Prix and Indy share a paddock and part of the lap. Draw the
    # link behind safety blocks at Surtees and the Clearways return.
    m=self.part('Indy junctions','Safety','Trackside')
    for s,side in [(1292,-1),(3364,1)]:
        for i in range(-6,7):
            j=s+i*2
            x=self.point(j-1,self.wall(j-1,side)+side*.7,.58)
            y=self.point(j+1,self.wall(j+1,side)+side*.7,.58)
            m.beam(x,y,1.42,1.31,0xb63323 if i//2%2 else 0xe5e1d9)
    m.bake()
    # Low hilltop screens and groups of small hospitality marquees.
    self.marquees([(188,-65),(288,-80),(532,-52),(1133,-53),(3347,-54)])
 def marquees(self,items):
    m=self.part('Viewing lawns','World','Hospitality')
    for s,off in items:
        for q in [-12,0,12]:
            l=self.frame(s+q,off)
            g,u=self.tree.query(np.array(l.o[:2]))
            if g<max(self.left[u],self.right[u],self.pit[u]+5)+8.3:continue
            l.o.z=float(self.triangleHeight(np.array([l.o[:2]]))[0])
            self.footprint(l,0,0,10,10)
            for x,y in [(-4,-4),(4,-4),(4,4),(-4,4)]:
                l.tube(m,(x,y,-1.2),(x,y,3.53),.072,ivory)
                m.face([l(x,y,3.55),l(-y,x,3.55),l(0,0,6.73)],0xf5f2e9,hint=Z)
                l.beam(m,(x,y,3.352),(-y,x,3.352),.081,.411,0xe1dfd8)
            l.box(m,0,0,.2,8.3,8.1,.414,0x6e7375)
    m.bake()
 def grove(self):
    rng=self.rng
    gen=np.random.default_rng(385904)
    chunks=[]
    for item in self.data['objects']:
        if item['type'] not in ('wood','forest','scrub','orchard','tree_row'):continue
        xy=np.asarray(item['points'])*self.scale
        if len(xy)<3:continue
        poly=Polygon(xy).buffer(0)
        if poly.is_empty:continue
        x,y,u,v=poly.bounds
        density=129 if item['type']=='scrub' else 74 if self.code=='BH' else 103
        pts=gen.uniform([x,y],[u,v],size=(min(18000,int((u-x)*(v-y)/density)),2))
        chunks.append(pts[contains_xy(poly,*pts.T)])
    line=[]
    for side in (-1,1):
        for s in range(0,self.n,5):
            if self.entry-60<self.signed(s)<self.exit+24:continue
            wooded=any(a<=s<=b for a,b in self.woodland)
            if rng.random()>(.857 if wooded else .293):continue
            w=abs(self.wall(s,side))
            for i in range(rng.randint(1,4 if wooded else 2)):
                a=side*(w+6.22+i*8.34+rng.uniform(0,4.56))
                line.append(self.point(s+rng.uniform(-3.37,3.37),a)[:2])
    chunks.append(np.array(line))
    for i in range(600 if self.code=='SP' else 360):
        center=gen.uniform([-2010,-2010],[2010,2010])
        if self.tree.query(center)[0]<380:continue
        chunks.append(gen.normal(0,49,size=(rng.randint(11,31),2))+center)
    pts=np.vstack(chunks)
    pts=pts[np.isfinite(pts).all(axis=1)&(np.max(np.abs(pts),axis=1)<2150)]
    self.plant(pts)
 def track(self):
    print('Preparing',self.name,flush=True)
    self.terrain();self.ranges();self.paving();self.grids();self.barriers();self.signs()
    self.bridges();self.stands();self.paddock();self.surroundings();self.details()
    self.floodlights();self.grove();link_textures()
    inspect(self)
    bpy.context.scene['credit']='© OpenStreetMap contributors, ODbL. Terrain data and modifications in Docs/Sources.md.'
    bpy.context.scene['stationing']=self.n
    save(self.name,(*self.p[30],self.e[30]+1),286)

 def ovale(self):
    """North bowl of the historic high-speed ring. Retain the crossing
    alignment, gradually raise the outer lip over the run up to Ascari.
    The banking outside the racing ribbon is illustrative."""
    ids=[19982933,725687995,725687994,34404729,34404730]
    ways={o['id']:o for o in self.data['objects']}
    p=np.vstack([np.array(ways[i]['points'])[:-1] for i in ids])*self.scale
    u=np.r_[0,np.cumsum(length(np.diff(p,axis=0)))]
    s=np.arange(0,u[-1],2.1)
    xy=CubicSpline(u,p)(s);t=unit(np.gradient(xy,axis=0));r=right(t)
    center=np.argmin(length(xy-self.p[3607]))
    gap=s-s[center]
    distance,near=self.tree.query(xy)
    clear=distance-np.maximum(self.left[near],self.right[near])>9.5
    h=self.triangleHeight(xy)
    self.footprints.append(LineString(xy).buffer(12))
    # Continuous ribbed deck on an embankment, open above the GP route.
    bridge=ramp((143.-abs(gap))/96)
    bank=ramp((s-24)/207)*ramp((s[-1]-s+13)/175)
    h=gaussian_filter1d(h,10)
    floor=h+.179+bridge*(self.e[3607]+6.061-h)
    fc=self.part('Sopraelevata Nord • concrete deck','Concrete','Heritage')
    rib=self.part('North banking • portal','World','Heritage')
    rail=self.part('North banking • outer guard','World','Heritage')
    def vertex(i,x,z=0):
        rise=bank[i]*(.139*x+.032*x*x)
        return Vector((*(xy[i]-r[i]*(x-6.41)),floor[i]+rise+z))
    for j in range(len(s)-1):
        if abs(gap[j])>46 and not (clear[j] and clear[j+1]):continue
        for u in range(8):
            a,b=u*1.606,(u+1)*1.606
            fc.face([vertex(j,a),vertex(j,b),vertex(j+1,b),vertex(j+1,a)],
                tone(0xb9b4a6,.947+.047*sin(j*9.59+u*11.33)),[(a,s[j]),(b,s[j]),(b,s[j+1]),(a,s[j+1])],hint=Z)
        for x in (0,12.84):
            start=vertex(j,x);end=vertex(j+1,x)
            fc.face([start,end,end-Z*.695,start-Z*.695],0x858578)
            if abs(gap[j])>19:
                fc.face([start-Z*.673,end-Z*.673,end-Z*13.678,start-Z*13.678],0x7d7d70)
            else:
                if not j%3:rib.beam(vertex(j,0,-.56),vertex(j,12.84,-.56),.54,.512,0x555752)
            if x>0:
                for h0 in (.43,.89,1.43):rail.beam(start+Z*h0,end+Z*h0,.167,.172,0x8c877c)
                rail.cyl(start-Z*.16,start+Z*1.58,.083,0x636762,6)
        fc.face([vertex(j,0,-.58),vertex(j,12.84,-.58),vertex(j+1,12.84,-.58),vertex(j+1,0,-.58)],0x767770,hint=-Z)
    fc.bake();rib.bake();rail.bake()
    l=self.frame(3607)
    m=self.part('Serraglio • bridge markers','World','Heritage')
    l.sign(m,0,-7.7,7.09,20.86,1.94,'MONZA',0x1c6242,0xf6f5ed)
    for x in (-8.71,8.71):
        for i,c in enumerate((0x106748,white,red)):
            l.box(m,x+(i-1)*.533,-7.822,7.11,.54,.101,1.86,c)
    m.bake()
    self.marquees([(129,-63),(356,-75),(784,-64),(1085,-58),(5019,-76),(5455,-65)])
 def ardennes(self):
    # The old endurance paddock and the spectator bank on the descent to
    # Eau Rouge. Space the masonry pylons along the rising outside gallery.
    self.marquees([(390,-125),(702,-76),(995,-85),(1220,-101),(1365,-94)])
    m=self.part('Endurance lane','Paddock','Pit lane')
    paint=self.part('Endurance kerb','Mark','Pit lane')
    for i in range(586,909):
        x=max(self.wall(i,1)+.57,14.32)
        y=max(self.wall(i+1,1)+.57,14.32)
        m.face([self.point(i,x,-.018),self.point(i,25,-.018),self.point(i+1,25,-.018),
                self.point(i+1,y,-.018)],0xe6e8e3,hint=Z)
        if i%2:self.stripe(paint,i,i+1,x+2.75,.133,ivory,.03)
    m.bake();paint.bake()
    self.pavilion(960,23.6,34.6,10.3,1,'EAU ROUGE',0x843e31)
    # Stepped tribune tail wall and horizontal roofline at the crest.
    m=self.part('Raidillon gallery • steps','World','Landmark')
    for j in range(11):
        s=1195+j*16
        l=self.frame(s,-73)
        l.box(m,0,0,.8,6.44,16.34,10.8,0x85817d)
        l.box(m,0,0,6.34,7.28,16.34,.54,0xebe6d8)
        for k in range(7):
            l.box(m,0,(k-3)*2.389,8.02,4.82,.21,3.29,0xe6e0d8)
        l.box(m,0,0,9.82,6.46,16.42,.48,0x404547)
    m.bake()
if __name__=='__main__':
    for code in (sys.argv[1:] or ['BH','MN','SP']):
        reset()
        Continental(code).track()

