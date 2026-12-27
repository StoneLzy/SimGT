"""Build two independent Japanese GP weekends in Blender metres.
Run with Blender Python after survey.py. The editable projects, export
geometry and transport bake all use identical local coordinates.
"""
from landmarks import *

class RacePark(Landmarks):
 def bridges(self):
    if self.suzuka:
        self.crossover()
        self.bridge(0,'SUZUKA   CIRCUIT',ivory,0x205787,6.982,1.74,True,True)
        self.bridge(300,'SUZUKA',0x234972,white,6.65,1.45,True,True)
        self.bridge(549,'KESSEN',red,white,6.87,4.19)
        self.bridge(988,'KAIYO',ivory,red,6.83,3.75)
        self.bridge(1985,'MERIDIAN',black,lime,7.19,3.79)
        self.bridge(2703,'TANDEM',0x234a83,white,6.771,1.74,False,True)
        self.bridge(3358,'VECTOR',0x242a35,white,6.79,1.435,False,True)
        self.bridge(4522,'NORTHSTAR',0x1b415a,white,6.82,3.252)
        self.bridge(5298,'KESSEN',red,ivory,6.857,4.008)
        self.ferris()
    else:
        self.bridge(0,'FUJI   SPEEDWAY',0x202935,white,7.029,1.427,True,True)
        self.bridge(307,'FUJI   SPEEDWAY',0xf1eee5,0x2a303e,6.84,1.5,True,True)
        self.bridge(591,'ACUITY',0x16417a,ivory,6.962,4.187)
        self.bridge(1142,'KESSEN',red,white,6.726,1.691,False,True)
        self.bridge(1824,'MERIDIAN',0x1d2838,lime,6.735,4.16)
        self.bridge(2451,'KAIYO',white,red,7.131,1.47,False,True)
        self.bridge(2729,'FORMA',yellow,black,6.942,3.926)
        self.bridge(3237,'TANDEM',0x224579,white,6.867,3.62)
        self.bridge(3828,'NORTHSTAR',0x25465f,white,6.797,4.18)
        self.bridge(4253,'VECTOR',0x202831,white,7.071,1.58,False,True)
 def floodlights(self):
    # Multi-head floodlights and trackside signal panels.
    shaft=self.part('Lighting poles','World','Night running')
    glass=self.part('Floodlights','LampGlass','Night running')
    screens=self.part('Track lights','World','Night running')
    for i,s in enumerate(range(0,self.n,114 if self.suzuka else 70)):
        if self.suzuka and (2444<s<2611 or 4800<s<4950):continue
        side=-1 if abs(self.pit[s])>1 or not i%3 else 1
        off=self.wall(s,side)
        l=self.frame(s,off+side*1.16)
        z=12.86 if self.suzuka else 14.62
        l.tube(shaft,(0,0,-1.72),(0,0,z+.1),.139,0x727b81)
        l.beam(shaft,(0,0,z-2.61),(-side*2.57,0,z-.16),.107,.127,0xa4a8a6)
        l.beam(shaft,(0,0,z),(-3.66*side,0,z),.158,.194,0x818d97)
        for j in range(3):
            x=side*(-1.61-j*.809)
            l.box(shaft,x,0,z-.028,.766,.957,.269,0x525c64)
            l.box(glass,x,0,z-.173,.673,.84,.031,0xf8f7f1)
        if i%2:
            l.box(screens,-side*.792,0,4.934,1.71,.325,1.304,0x333e42)
            l.box(screens,-side*.792,-.171,4.934,1.554,.051,1.174,0x19242a)
    shaft.bake();glass.bake();screens.bake()
 def grove(self):
    rng=self.rng
    r=np.random.default_rng(4705 if self.suzuka else 26619)
    pts=[]
    # Plant the mapped wooded slopes, then thin against the final footprints.
    for o in self.data['objects']:
        if o['type'] not in ('wood','forest','scrub'):continue
        if len(o['points'])<4:continue
        poly=Polygon(np.array(o['points'])*self.scale).buffer(0)
        if poly.is_empty:continue
        x,y,a,b=poly.bounds
        density=97 if o['type']=='scrub' else 68
        xy=r.uniform([x,y],[a,b],size=(min(14000,int((a-x)*(b-y)/density)),2))
        pts.extend(xy[contains_xy(poly,*xy.T)].tolist())
    bounds=np.array([1230,953] if self.suzuka else [972,972])
    # Broad light breaks on the viewing banks, dense planting in the west.
    for side in [-1,1]:
        for s in range(0,self.n,5):
            if -172<self.signed(s)<491:continue
            if self.suzuka and (2452<s<2631 or 4840<s<4978):continue
            wooded=1585<s<4983 if self.suzuka else 871<s<1880 or 2310<s<3680
            if rng.random()>(.818 if wooded else .321):continue
            w=max(abs(self.wall(s,side)),self.pit[s]+5 if side>0 else 0)
            for j in range(rng.randrange(1,4)):
                a=side*(w+6.42+j*7.4+rng.uniform(0,4.56))
                pts.append(self.point(s+rng.uniform(-3,3),a)[:2])
    for i in range(280 if self.suzuka else 422):
        center=r.uniform(-bounds*1.68,bounds*1.68)
        if np.max(abs(center)/bounds)<.797:continue
        points=r.normal(0,48,size=(rng.randrange(11,39),2))+center
        pts.extend(points.tolist())
    pts=np.asarray(pts)
    pts=pts[(np.max(abs(pts),axis=1)<2300)&np.isfinite(pts).all(axis=1)]
    self.plant(pts)
 def track(self):
    self.terrain();self.ranges();self.paving();self.grids();self.barriers();self.signs()
    self.bridges();self.stands();self.paddock()
    self.utilities();self.surroundings();self.details();self.floodlights();self.grove()
    link_textures()
    inspect(self)
    bpy.context.scene['credit']='© OpenStreetMap contributors, ODbL. 出典：国土地理院。地理院タイル（標高タイル）を加工して作成。 See Docs/Sources.md.'
    bpy.context.scene['stationing']=self.n
    save(self.name,(*self.p[30],self.e[30]+1),286)
if __name__=='__main__':
    for code in (sys.argv[1:] or ['SZ','FJ']):
        reset()
        RacePark(code).track()
