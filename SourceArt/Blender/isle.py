"""Phillip Island / Yurnga. Local XY is east/north, in metres.
Car pit exit, twelve corners, sloping paddock, exhibition centre and the
sightline across Bass Strait. Source notes and modifications in Docs/Sources.md.
"""
from continental import *
from scipy.interpolate import RegularGridInterpolator
import shapely as shp

navy=0x102746
lagoon=0x008998
azur=0x369ec7
alloy=0x878b89
cream=0xe7e6dc

class Phillip(Continental):
 def __init__(self):
    Weekend.__init__(self,'PI')
    self.rng=Random(3367)
    self.datum=0.
    self.obs={o['id']:np.asarray(o['points'])*self.scale for o in self.data['objects']}
    self.mainBuilt={43598497,43598517,217036678,326066905,952937914}
    for zoom in (14,12,10):
        d=np.load(SRC/f'PI{zoom}.npz')
        x=d['x']
        z=d['e'].T/16.
        if zoom==14:
            z=gaussian_filter(z,.51)
        self.maps.append(RegularGridInterpolator((x,x),z,bounds_error=False,fill_value=0.))
    self.corners=[(561,1,5),(885,-1,3),(1501,-1,2),(1895,1,5),(2184,-1,3),
        (2681,1,2),(2987,-1,2),(3344,1,3),(3511,-1,1)]
    self.bands=[(-287,-86,1),(-43,87,1),(409,591,-1),(708,785,-1),(907,1140,1),
        (1376,1464,1),(1591,1705,1),(1845,1918,-1),(2148,2305,1),
        (2510,2629,1),(2734,2825,-1),(2943,3085,1),(3267,3389,-1),
        (3508,3579,1),(3696,3792,1),(3892,4019,1)]
    self.pennants=[(-183,-86,1),(108,184,1),(932,1007,-1),(1931,1980,-1),
        (2688,2746,1),(2970,3036,1),(3487,3553,1),(3961,4032,1)]
    # The kart facility is a separate circuit. Its kerb mesh must not
    # turn the inactive motorcycle exit into an extra race lane.
    for o in self.data['objects']:
        if o['id']==43598484:o['type']='service'
 def ground(self,pts):
    # Blend the coarse DEM before leaving the 6 m grid.
    pts=np.asarray(pts)
    dist,idx=self.tree.query(pts)
    side=np.sum((pts-self.p[idx])*self.r[idx],axis=1)
    rim=np.where(side<0,self.left[idx],self.right[idx])+1.6
    pit=(side<0)&(self.pit[idx]<-3.)
    rim[pit]=np.maximum(rim[pit],-self.pit[idx[pit]]+9.4)
    q=pts/self.scale
    near=self.maps[0](q)
    far=self.maps[1](q)
    raw=near+(far-near)*ramp((np.max(abs(q),axis=1)-1424.)/150.)
    raw-=.48*(1.-ramp(raw/1.55))
    deck=self.e[idx]-self.bank[idx]*np.clip(side,-rim,rim)-.283
    return deck+(raw-deck)*ramp((dist-rim)/np.clip(.6*rim,19,41))
 def ocean(self):
    # Long-period groundswell keeps the horizon quiet. Store distance to
    # the real coast in metres so breaking waves only occur by the rocks.
    coast=LineString(self.obs[376010295])
    d=np.arange(1,1920,14.6)
    v=np.arange(-1860,2350,14.6)
    field=np.stack(np.meshgrid(v,-d),axis=-1).reshape(-1,2)
    alt=self.maps[0](field/self.scale)
    field=field[(alt<12)|(field[:,0]>1350)]
    field=field[(field[:,1]<-352)&(field[:,0]>-957)]
    radii=np.r_[np.arange(1500.,3470.,104.),np.geomspace(3550,23150,17)]
    theta=np.arange(0,2*pi,.0394)
    surround=np.stack((np.cos(theta),np.sin(theta)),axis=1)
    q=(radii[:,None,None]*surround).reshape(-1,2)
    pts=np.vstack([q,field,self.obs[376010295]])
    pts=np.unique(pts.round(3),axis=0)
    faces=Delaunay(pts).simplices
    # Distant flat ocean is cut by the real island heightfield. A broad
    # empty interior also keeps the ocean out of the internal reservoir.
    faces=faces[np.max(length(pts[faces]),axis=1)>545]
    water=self.part('Bass Strait • swells','Strait','Environment')
    samples=shp.distance(shp.points(pts),coast)
    depth=np.maximum(0,length(pts)-2200)
    water.v=np.c_[pts,.52-.0000000785*depth**2].tolist()
    water.f=faces.tolist()
    water.uv=np.c_[samples,pts[:,0]].tolist()
    water.c=np.full((len(pts),4),255,dtype='u1').tolist()
    water.bake()
    # Low black basalt shelves break the continuous pale sandy margin.
    rock=self.part('Bass Strait • basalt reefs','World','Environment')
    for a,b in zip(self.obs[376010295],self.obs[376010295][1:]):
        if not (4<a[0]<1430 and a[1]>-1170):continue
        d=b-a;count=min(11,max(1,int(length(d)/6.2)))
        for j in range(count):
            p=a+d*(j/count)
            l=Local((*p,.63),d)
            x=self.rng.uniform(-6.,13.);h=self.rng.uniform(.39,3.31)
            l.box(rock,x,0,h*.35,self.rng.uniform(5,13),self.rng.uniform(4,12),h,self.rng.choice([0x755e4d,0x7c6e5b,0x54534b,0x514844]))
    rock.bake()
    # Northern grazing land and the distant coast. The offshore floor is
    # below the sea plane, leaving the southern horizon uninterrupted.
    ang=np.arange(448)*2*pi/448
    a=np.stack((np.cos(ang),np.sin(ang)),axis=1)
    radii=np.r_[np.arange(1700,3650,40),np.geomspace(3680,23500,34)]
    xy=radii[:,None,None]*a
    q=xy.reshape(-1,2)/self.scale
    blend=ramp((length(q)-2848)/1590)
    h=self.maps[1](q)*(1-blend)+self.maps[2](q)*blend
    h-=.73+np.maximum(0,length(q)-1900)**2*7.85e-8
    h-=49*(1-ramp((length(q)-1700)/256))
    pts=np.c_[q*self.scale,h]
    base=np.arange(len(q)-len(a)).reshape(-1,len(a))
    i=base.ravel();j=np.roll(base,-1,axis=1).ravel()
    tri=np.r_[np.c_[i,i+len(a),j+len(a)],np.c_[i,j+len(a),j]]
    hills=self.part('Phillip Island • headlands','Ranges','Environment')
    hills.v=pts.tolist();hills.uv=q.tolist();hills.c=np.full((len(q),4),255).tolist()
    hills.f=tri[np.max(pts[tri,2],axis=1)>0].tolist();hills.bake()
 def bridges(self):
    # Timing is registered at the checkerboard line in front of control.
    # The lamp gantry is beyond that and clears both exit lanes.
    m=self.part('Gardner straight • circuit bridge','World','Trackside')
    lens=self.part('Gardner straight • signal optics','Light','Trackside')
    l=self.frame(83)
    for side,x in [(-1,-21.6),(1,12.2)]:
        for y in (-.832,.832):
            for p in (-.87,.87):
                l.tube(m,(x+p,y,-1.23),(x+p,y,8.21),.103,alloy,7)
            for i in range(5):
                a=i*1.51
                l.beam(m,(x-.85,y,a),(x+.85,y,a+1.51),.073,.069,steel)
                l.beam(m,(x+.85,y,a),(x-.85,y,a+1.51),.073,.069,alloy)
        for i in range(26):
            l.box(m,x+1.62*side,-.323*i,6.28-.246*i,3.72,.369,.261,grey)
        l.beam(m,(x+3.36*side,.24,7.46),(x+3.36*side,-8.929,.97),.113,.142,steel)
        l.beam(m,(x+3.36*side,.24,6.83),(x+3.36*side,-8.929,.33),.723,.658,cream)
    l.box(m,-4.71,0,6.254,35.71,2.04,.303,steel)
    l.box(m,-4.71,0,7.389,35.972,1.817,2.142,navy)
    for k in range(26):l.box(m,-21.5+k*1.37,0,8.47,.089,2.01,.108,steel)
    for sign in (-1,1):
        l.box(m,-4.71,.947*sign,7.42,35.946,.157,2.538,navy)
        for y in (-15.92,6.5):l.box(m,y,1.05*sign,7.42,13.656,.09,2.535,lagoon)
        out=1.122*sign
        m.label('MELBOURNE',l(-4.73,out,7.384),l.r*(-9.682*sign),Z*1.212,white,False)
        for x,t in [(-16.916,'AUSTRALIA'),(7.092,'VICTORIA')]:
            m.label(t,l(x,out,7.396),l.r*(-7.81*sign),Z*1.052,white,True)
        for x in [-10.11,.74]:
            m.face([l(x-1.261,out,8.672),l(x+1.262,out,8.672),l(x,out,6.923)],cream)
            m.face([l(x-.718,out+.014*sign,8.68),l(x+.722,out+.014*sign,8.68),l(x+.004,out+.014*sign,7.623)],lagoon)
    for i in range(-2,3):
        l.box(m,i*.648,0,5.805,.606,.477,.564,carbon)
        for row in [-.105,.105]:
            for shift in [-.117,.117]:
                x=i*.648+shift
                l.tube(m,(x,-.241,5.81+row),(x,-.343,5.81+row),.087,black,10)
                l.tube(lens,(x,-.344,5.81+row),(x,-.364,5.81+row),.068,0x57180f,10)
    l.box(m,3.91,-.1,5.845,2.746,.346,.771,black)
    self.bridge(3468,'BASS    STRAIT',navy,ivory,6.17,2.37,False,True)
    m.bake();lens.bake()

 def paddock(self):
    # The pit complex steps down towards race control. Preserve the view
    # over the low flat garage roof rather than adding a second storey.
    self.pitrow(-338,-72,59,13.36,19.66,False,1)
    self.pavilion(-19,-17.79,41.3,14.8,2,'PHILLIP ISLAND',navy,.06,True)
    self.pavilion(-106,55.5,103.3,13.7,1,'EXPO PAVILION',lagoon)
    self.pavilion(373,97.7,48,19,1,'VISITOR CENTRE',navy,-1.5)
    self.pavilion(101,-31,37,12,1,'COAST CLUB',lagoon)
    m=self.part('Pit wall • flag platforms','World','Pit lane')
    g=self.part('Safety glazing • wall','Mesh','Pit lane')
    lane=self.part('End of working lane','Paddock','Pit lane')
    for a in range(-341,30):
        p=[self.point(i,b,-.028) for i,b in [(a,-14.04),(a,-20.55),(a+1,-20.55),(a+1,-14.04)]]
        lane.face(p,0xece9df,hint=Z)
    for s in np.arange(-330,14.5,3.11):
        l=self.frame(s,self.wall(s,-1)-.246)
        l.box(m,0,0,1.617,.092,.117,3.855,alloy)
        l.beam(m,(0,0,3.57),(.469,0,4.01),.082,.082,steel)
        for z in (1.248,3.57):
            l.box(m,.014,1.562,z,.076,3.158,.076,steel)
        g.face([l(0,0,1.211),l(0,3.124,1.211),l(0,3.124,3.56),l(0,0,3.56)],white,
                [(0,0),(3.12,0),(3.12,2.34),(0,2.34)])
    for s in [-299,-254,-209,-164,-119,-74,-32]:
        l=self.frame(s,-20.23)
        l.box(m,0,0,6.02,.151,.147,5.167,steel)
        l.beam(m,(0,0,8.58),(1.98,0,8.92),.138,.127,alloy)
        l.box(m,2,0,8.92,.694,.382,.207,alloy)
    exit_x=-8.775
    for s,x in [(-5,-9.02),(29,exit_x)]:
        l=self.frame(s,x)
        l.box(m,0,0,2.924,.176,.23,5.854,alloy)
        l.box(m,0,0,4.807,.781,.658,2.12,black)
        for i,col in enumerate([0x00b286,0x583332,0x62302d]):
            l.tube(m,(0,-.277,4.193+i*.661),(0,-.46,4.193+i*.661),.247,col,16)
    # Keep both timing lines fixed. Face the exit panels towards drivers,
    # with the right one mounted ahead of the signal mast at the same gate.
    paint=self.part('Pit speed line','Mark','Pit lane')
    for si in (-697,29):
        x=self.pit[si]
        self.stripe(paint,si-.13,si+.13,x,5.47,ivory,.022)
        for off in (-2.98,2.98):
            release=si==29
            if release and off>0:
                l=self.frame(si,exit_x)
                for z in (.45,1.04):
                    l.box(m,0,-.122,z,.517,.046,.065,alloy)
                l.o-=l.f*.196
            else:
                l=self.frame(si,x+off)
                if release:
                    for foot in (-.32,.32):
                        l.box(m,foot,0,.036,.17,.34,.1,carbon)
                        l.box(m,foot,0,.15,.063,.07,.21,steel)
            l.box(m,0,0,.746,1.01,.12,1.06,white)
            for depth,radius,col in [(.072,.428,grey if release else red),(.083,.409 if release else .352,white)]:
                l.tube(m,(0,-depth,.763),(0,-depth-.008,.763),radius,col,22)
            m.label('40',l(0,-.101,.756),l.r*.501,Z*.302,0x8d9393 if release else carbon,False)
            if release:
                along,across=norm(l.r+Z),norm(Z-l.r)
                for j in range(-2,3):
                    d=j*.069
                    extent=math.sqrt(.419**2-d*d)
                    m.plane(l(0,-.114,.763)+across*d,along*(2*extent),across*.034,carbon)
    m.bake();lane.bake();g.bake();paint.bake()
    self.service()
 def stands(self):
    for s,side,rows,span in [(-273,1,10,64),(-182,1,12,57),(-92,1,12,69),(-16,1,10,51),
            (612,-1,9,43),(903,1,7,47),(1879,-1,10,40),(2212,1,9,34),
            (3111,1,10,49),(3331,-1,8,37),(3525,1,8,39),(3974,1,8,41)]:
        a=side*(max(abs(self.wall(i,side)) for i in range(s-span//2,s+span//2+1))+6.42)
        self.stand(s,a,span,rows,False,1.09)
    self.marquees([(-208,48),(-361,43),(120,44),(480,-75),(608,-113),
        (932,99),(1544,79),(1896,-89),(2240,94),(3052,99),(3505,76),(3904,106)])
 def grove(self):
    # Windbreaks and short trees on actual wooded patches. Keep a clear
    # view towards the water below Doohan, Stoner and Siberia.
    gen=np.random.default_rng(792006)
    stands=[]
    for item in self.data['objects']:
        v=self.obs[item['id']]
        if item['type'] in ('wood','scrub') and len(v)>3:
            polygon=Polygon(v).buffer(0)
            if polygon.area<28 or not polygon.is_valid:continue
            pts=gen.uniform(v.min(axis=0),v.max(axis=0),size=(min(1100,round(polygon.area/20)+4),2))
            stands.append(pts[shp.contains_xy(polygon,*pts.T)])
        if item['type']=='tree_row':
            d=np.r_[0,np.cumsum(length(np.diff(v,axis=0)))]
            along=np.arange(0,d[-1],5.123)
            stands.append(np.c_[[np.interp(along,d,x) for x in v.T]].T+gen.normal(0,1.2,(len(along),2)))
    for x,y,dx,dy,num in [(-311,634,47,13,89),(-490,-21,16,201,119),
            (-156,-236,13,44,104),(311,604,176,11,150),
            (235,758,217,16,237),(749,251,9,239,165),(28,168,39,19,86),
            (367,-197,37,12,39),(-236,-326,21,59,64),(45,-263,22,11,39),
            (-395,-797,105,22,94),(-459,-1310,54,21,45),(-109,-1250,37,13,50),
            (-17,318,49,11,40),(-112,640,39,6,49),(121,591,97,8,111)]:
        stands.append(gen.normal([x,y],[dx,dy],(num,2)))
    pts=np.vstack(stands)
    pts=pts[(length(pts)<1720)&(self.maps[0](pts/self.scale)>5)]
    self.plant(pts)
 def floodlights(self):
    # Night sessions use portable lighting, with the poles on the land
    # side along the south coast. Twin heads on the pit straight are
    # already supplied by the paddock. All emitters feed the night bake.
    support=self.part('Event masts','World','Lighting')
    lights=self.part('Temporary light arrays','LampGlass','Lighting')
    for j,s in enumerate(range(173,self.n-421,116)):
        side=-1 if not j%3 or 890<=s<=1710 else 1
        if abs(self.pit[s])>2.2:side=1
        l=self.frame(s,self.wall(s,side)+side*1.69)
        h=9.8 if s<1490 else 12.66
        l.tube(support,(0,0,-1.63),(0,0,h),.095,alloy,6)
        l.box(support,0,0,.124,1.76,1.81,1.044,grey)
        l.box(support,-side*.612,0,h,3.48,.319,.146,steel)
        l.beam(support,(0,0,h-2.046),(-side*1.756,0,h-.072),.087,.096,steel)
        for i in range(3):
            x=side*(.131-i*.814)
            l.box(support,x,0,h+.145,.769,.812,.324,slate)
            l.box(lights,x,0,h-.055,.696,.726,.077,ivory)
    support.bake();lights.bake()
 def track(self):
    for step in [self.terrain,self.ocean,self.paving,self.grids,self.barriers,
            self.signs,self.bridges,self.paddock,self.stands,self.surroundings,
            self.details,self.floodlights,self.grove]:
        print('Building',step.__name__,flush=True);step()
    link_textures()
    if inspect(self):raise RuntimeError('Check PI course and service clearance')
    bpy.context.scene['credit']='Vicmap Elevation © State of Victoria (CC BY 4.0). Plan © OpenStreetMap contributors (ODbL). See Docs/Sources.md.'
    bpy.context.scene['stationing']=self.n
    save(self.name,(*self.p[88],self.e[88]+1),286)

if __name__=='__main__':
    reset()
    Phillip().track()

