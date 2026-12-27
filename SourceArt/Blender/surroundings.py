from weekend import *
from shapely.ops import unary_union
from shapely import prepare as prepareGeometry
from clearance import inspect
from woodland import roadside,link_textures

class Event(Venue):
 def paddockCar(self,m,l,x,y,c):
    rng=self.rng;w=rng.uniform(1.69,1.94);d=rng.uniform(4.01,4.81)
    hatch=rng.random()<.533
    # Parked background traffic, separate glass and belt lines.
    p=l(x,y)
    l.box(m,x,y,.519,w,d,.691,c,.36)
    l.box(m,x,y,.237,w-.011,d+.017,.113,carbon)
    roof=-.014 if hatch else -.146
    pts=[]
    for a,b,t,z in [(.49,.317,.254,.802),(.471,.305,.24,.947),(.384,.276 if hatch else .216,.096,1.348 if hatch else 1.224),(.377,.274 if hatch else .207,.076,1.433 if hatch else 1.295)]:
        pts.append([l(x+q*w*a,y+d*j,z) for q,j in [(-1,-b),(1,-b),(1,t),(-1,t)]])
    for j in range(3):
        for i in range(4):
            k=(i+1)%4
            m.face([pts[j][i],pts[j][k],pts[j+1][k],pts[j+1][i]],0x36404b if j==1 else c)
    m.face(pts[-1],c)
    for d1 in [-1,1]:
        for sign in [-1,1]:
            a=p+l.r*(w*.472*sign)+l.f*d*d1*.321+Z*.324
            m.cyl(a-l.r*.128,a+l.r*.128,.312,0x272a2c,8)
        l.box(m,x+d1*w*.31,y-d*.502,.657,.47,.073,.169,0x9f231d)
        l.box(m,x+d1*w*.31,y+d*.502,.624,.49,.093,.17,ivory)
 def surroundings(self):
    rng=self.rng
    m=self.part('Paddock buildings','World','Infrastructure')
    g=self.part('Paddock glass','Window','Infrastructure')
    cars=self.part('Race parking','World','Infrastructure')
    paved=self.part('Parking areas','Paddock','Infrastructure')
    ignore={116929401,815813107,815813108,639859961,639859962,639859963,220990700}
    if self.east:ignore.update(self.mainBuilt)
    for o in self.data['objects']:
        if o['kind'] not in ['building','amenity'] or o['type']=='grandstand' or o['id'] in ignore:continue
        p=np.array(o['points'])*self.scale
        # At Laguna the old utility huts were mapped inside the game's
        # expanded turn-five sand trap. Keep the pair together on the
        # rooted terrace between the impact wall and the first oaks.
        if self.code=="LS" and o["id"] in (773078645,773078646):
            p+=24.*self.r[1467]
        if len(p)<4:continue
        poly=Polygon(p).buffer(0)
        if poly.is_empty or poly.area<5:continue
        rect=np.asarray(poly.minimum_rotated_rectangle.exterior.coords)[:4]
        v=rect[1]-rect[0];u=rect[2]-rect[1]
        if length(v)<length(u):v,u=u,v
        w,d=float(length(u)),float(length(v))
        center=rect.mean(axis=0)
        h=float(self.ground([center])[0])
        l=Local((*center,h),v)
        dist,where=self.tree.query(center)
        if o['kind']=='building':
            # Keep every facade clear of both the race course and the pits.
            if dist<self.w[where]+max(w*.472,3)+3.622:continue
            if self.east or self.code=="LS" and o["id"] in (773078645,773078646):
                # Reproject the entire footprint; a terminal end of a long
                # building may reach another part of an S turn.
                samples=np.vstack([rect,rect.mean(axis=0),.5*(rect+np.roll(rect,1,axis=0))])
                howfar,i=self.tree.query(samples)
                offset=((samples-self.p[i])*self.r[i]).sum(axis=1)
                radius=np.where(offset<0,self.left[i],np.maximum(self.pit[i]+4.5,self.right[i]))
                if np.any(howfar<radius+1.5):continue
            if any(poly.intersection(q).area>.364*poly.area for q in self.footprints):continue
            self.footprint(l,0,0,w,d)
            n=2 if d>14 and rng.random()<.526 else 1
            col=rng.choice([0xc1bbab,0xdee0dc,0xb7b7b3,0xd8d4c7,0xc2c5c8])
            roof=rng.choice([0x6e777a,0x625653,0x82939b,0x929798,0x556678])
            h=n*3.364
            l.box(m,0,0,h*.5-1.28,w,d,h+2.47,col)
            l.box(m,0,0,h,w+.491,d+.741,.484,roof)
            l.box(m,0,0,h+.117,w*.86,d*.872,.343,slate)
            for j in range(n):
                for k in [-1,1]:
                    if d>5:
                        l.box(g,k*(w*.5+.04),0,j*3.317+1.928,.102,d*.877,1.37,0x3c525e)
                        l.box(m,k*(w*.5+.06),0,j*3.317+1.221,.248,d*.921,.133,grey)
                        for a in seq(-d*.441,d*.441,max(2,round(d/2.232))):
                            l.box(m,k*(w*.5+.083),a,j*3.317+1.934,.156,.117,1.408,col)
                    if w>4:l.box(g,0,k*(d*.5+.036),j*3.317+2,w*.761,.107,1.157,0x45616d)
            if d>7:
                l.box(m,-w*.32,0,h+.597,w*.154,d*.203,.578,steel)
                l.box(m,-w*.221,-d*.5-.081,1.046,w*.286,.172,2.497,slate)
        elif o['type']=='parking':
            self.footprints.append(poly.buffer(.3))
            # Sample the graded lot, rather than floating cars over the hillside.
            bases=[]
            for x in np.arange(-w*.5+3,w*.5-1,7.8):
                for y in np.arange(-d*.5+1.31,d*.5-.97,2.861):
                    if rng.random()>.432:continue
                    q=l(x,y)
                    if not poly.contains(Point(q[:2])):continue
                    bases.append(q[:2])
            if len(bases)==0:continue
            bases=np.asarray(bases)
            alts=self.ground(bases)
            dist,at=self.tree.query(bases)
            for xy,z,dd,ix in zip(bases,alts,dist,at):
                if dd<=max(self.left[ix],self.right[ix],abs(self.pit[ix])+4)+3.6:continue
                if dd>130 and rng.random()>.318:continue
                b=Local((*xy,z-.073),l.r*rng.choice([-1,1]))
                self.paddockCar(cars,b,0,0,rng.choice(fleet))
                if len(cars.v)>65500:cars.bake();cars=self.part('Paddock cars','World','Infrastructure')
            if w<5 or d<5:continue
            # Grade the asphalt to the height field below.
            xy=np.array([l(i,j)[:2] for i in grid(-w*.5,w*.5,5.5) for j in grid(-d*.5,d*.5,5.5)])
            zz=self.ground(xy)
            tri=Delaunay(xy).simplices
            ok=contains_xy(poly,*xy[tri].mean(axis=1).T)
            for idx in tri[ok]:
                paved.face([(*xy[t],zz[t]+.043) for t in idx],0xbbb9b2,hint=Z)
    m.bake();g.bake();cars.bake();paved.bake()
 def grove(self):
    # The regional habitat is different. Kanto has densely planted field
    # boundaries. Monterey has open grassy slopes and small groups of oaks.
    rng=self.rng;r=np.random.default_rng(837)
    points=[]
    for sign in [-1,1]:
        for s in np.arange(0,self.n,5 if self.tc else 4.3):
            i=int(s);wall=abs(self.wall(i,sign))
            if sign==self.pitSide and abs(self.pit[i])>2.4:wall=max(wall,abs(self.pit[i])+7)
            if self.tc:
                density=.659 if (155<s<471 or 671<s<789 or 1150<s<1803) else .267
                if s<136 or s>1940:density=.07
            else:
                density=.79 if 1690<s<2890 else .145
                if s<240 or s>3330:density=.052
            if rng.random()>density:continue
            group=2 if self.tc else rng.randrange(1,4)
            for j in range(group):
                d=sign*(wall+rng.uniform(5,13)+5*j)
                points.append(self.point(s+rng.uniform(-3,3),d)[:2])
    # Add mapped forests and long lines of trees beyond the infield.
    if self.tc:
        for obj in self.data['objects']:
            if obj['type']!='wood':continue
            poly=Polygon(np.array(obj['points'])*self.scale).buffer(0)
            lo,bo,hi,to=poly.bounds
            p=r.uniform([lo,bo],[hi,to],(int((hi-lo)*(to-bo)/32),2))
            points.extend(p[contains_xy(poly,*p.T)].tolist())
        for j in range(44):
            x,y=r.uniform(-1032,1032,2)
            for i in range(rng.randrange(11,53)):
                points.append((x+i*6.2+rng.uniform(-2,2),y+rng.uniform(-4,4)))
    else:
        for j in range(246):
            x,y=r.uniform(-1220,1220,2)
            if abs(x)<410 and abs(y)<391:continue
            points.extend((r.normal(0,39,(rng.randrange(5,31),2))+[x,y]).tolist())
    self.plant(points)
 def plant(self,points):
    rng=self.rng;japan=self.code!='LS'
    pts=np.asarray(points)
    dist,idx=self.tree.query(pts)
    side=np.sum((pts-self.p[idx])*self.r[idx],axis=1)
    edge=np.where(side<0,self.left[idx],self.right[idx])
    edge=np.where((self.pit[idx]*side>0)&(abs(self.pit[idx])>1),np.maximum(edge,abs(self.pit[idx])+5.7),edge)
    ok=dist>edge+4.08
    skip=[q.buffer(2.2) for q in self.footprints]
    for obj in self.data['objects']:
        p=np.array(obj['points'])*self.scale
        if obj['type']=='water' and len(p)>3:skip.append(Polygon(p).buffer(2))
        if obj['kind']=='highway' and len(p)>1:
            from shapely.geometry import LineString
            skip.append(LineString(p).buffer(4))
    excluded=unary_union(skip)
    prepareGeometry(excluded)
    ok&=~contains_xy(excluded,*pts.T)
    pts=pts[ok];dist=dist[ok];idx=idx[ok]
    alt=self.triangleHeight(pts)
    if not np.isfinite(alt).all():raise ValueError('Trees outside the terrain')
    difference=alt-self.ground(pts)
    print('Root interpolation (m) p5, median, p95, maximum',np.percentile(difference,[5,50,95,100]).round(2),flush=True)
    used=cKDTree(pts);placed=set()
    cells={}
    def cell(c):
        if c not in cells:
            cells[c]=[self.part('Outer trees','Grove','Vegetation'),self.part('Bark','Wood','Vegetation'),self.part('Crown','Branch','Vegetation')]
        return cells[c]
    count=near=0
    for j in np.argsort(dist):
        if j in placed:continue
        x,y=pts[j];z=alt[j];dd=dist[j];s=idx[j]
        placed.update(used.query_ball_point([x,y],3.95 if japan else 4.96))
        height=rng.uniform(6.87,15.11) if japan else rng.uniform(5.3,11.04)
        if self.east:
            height*=1.15 if dd<86 else 1.37
        if dd>85:height*=1.23
        tint=rng.choice([0xe3e8cd,0xe8efce,0xf8e6bd,0xe3e5d2,0xf6f3cf,0xe8f3eb]) if japan else rng.choice([0xb7c79a,0xd2cda2,0xc8bf8e,0xddd29f,0xccccaa])
        if self.code=='PI':
            height*=rng.uniform(.34,.65)
            tint=rng.choice([0xbfcdba,0xced3be,0xc4dacd,0xdce2c4,0xe7e9ca])
        if self.code=='DY':
            height*=rng.uniform(.42,.73)
            tint=rng.choice([0xcde1b9,0xd4e0ac,0xc7dbae,0xaac8a9,0xd0dabc])
        if self.code=='SP':tint=rng.choice([0xa2c4ae,0xb5cbb0,0xcedbb4,0xccdbbd,0xa0c799])
        if self.code=='MN':height*=1.14
        tint=tone(tint,rng.uniform(.772,1.088))
        fine=dd<39 if not self.east else dd<33.5
        cellKey=(int(x//135),int(y//135),0) if fine else (int(x//239),int(y//239),1) if dd<275 else (int(x//773),int(y//773),2)
        face,t,b=cell(cellKey)
        base=Vector((x,y,z-(.162 if fine else .203)));count+=1
        if fine:
            near+=1
            if not japan:tint=tone(tint,1.161)
            roadside(j,t,b,base,height,tint,japan,dd)
        else:
            key=rng.randrange(4) if japan else rng.choice([1,2,2,3]);u=key/4
            heading=rng.uniform(0,pi)
            for k in range(2 if dd>170 else 3):
                a=heading+k*pi/(2 if dd>170 else 3)
                ax=Vector((cos(a),sin(a),0))
                size=height*(1.082,1.116,1.266,1.096)[key]
                card(face,base+Z*size*.488,ax*size,Z*size,(u+.0004,.502,u+.2496,.999),tint)
        if len(t.v)+len(b.v)>70420:
            for el in (face,t,b):el.bake()
            cells.pop(cellKey,None)
    for items in cells.values():
        for m in items:m.bake()
    print('Vegetation',count,'trees,',near,'with individual branches',flush=True)
 def details(self):
    rng=self.rng
    poles=self.part('Light and utility poles','World','Trackside')
    lights=self.part('Floodlight lenses','LampGlass','Trackside')
    flags=self.part('Sponsor flags','Flag','Trackside')
    m=self.part('Marshal posts','World','Race control')
    staff=self.part('Marshals','Crowd','Race control')
    marshal_points=([-94,-38,34,85,163,236,390,543,630,788,835,922,1129,1212,1350,1540,1692,1789,1877] if self.tc else [-170,-95,-31,15,126,386,602,792,1082,1226,1490,1700,1900,2142,2349,2457,2588,2694,2960,3200,3326])
    if self.east:marshal_points=list(range(428,self.n-154,134 if self.suzuka else 126))
    for s in marshal_points:
        if self.suzuka and (2460<s<2620 or 4860<s<4982):continue
        side=(1 if s%3 else -1)
        if abs(self.pit[s%self.n])>1.1:side=-self.pitSide
        shift=abs(self.wall(s,side))
        f=self.frame(s,side*(shift+1.134))
        if self.tc or -260<s<190:
            f.tube(poles,(0,0,-1.44),(0,0,9.66),.106,grey)
            f.beam(poles,(0,0,8.19),(-side*2.38,0,9.04),.105,.12,steel)
            f.tube(poles,(0,0,9.045),(-side*3.31,0,9.045),.071,steel)
            for j in [-.492,.492]:
                f.box(poles,-side*3.17,j,9.098,1.01,.91,.254,slate)
                f.box(lights,-side*3.17,j,8.96,.921,.84,.034,0xfaf1dd)
        if -132<=s<=138:continue
        f=self.frame(s,side*(shift+2.87))
        if any(q.contains(Point(f.o[:2])) for q in self.footprints):continue
        self.footprint(f,0,0,2.03,3.071)
        f.box(m,0,0,.302,2.67,3.748,1.212,0x8a8d89)
        for k in [-1,1]:
            for j in [-1,1]:f.box(m,j*1.092,k*1.462,2.023,.127,.137,2.826,ivory)
        f.box(m,0,0,3.404,3.284,4.023,.207,0x627885)
        f.box(m,0,0,1.189,2.37,3.093,.715,0xe1ded0)
        f.panel(m,-1.243*side,0,1.068,-side,1.327,.724,'M '+str(round(s%self.n/100)),black,white)
        for j in [-.91,.055,.849]:
            self.person(staff,f(-side*.691,j,.931),-side*f.f,2,.83)
        f.tube(m,(-side*1.28,-1.47,.927),(-side*1.28,-1.47,1.76),.183,red)
        flag(poles,flags,f,side*.96,1.42,5.142,1.651,.914,white,red,not self.europe)
    pennants=([(-71,121,-1),(310,421,-1),(1377,1498,-1),(1862,1935,-1)] if self.tc else [(-257,-72,1),(694,765,-1),(2121,2210,-1),(3332,3395,1)])
    if self.east:
        pennants=([(-58,191,-1),(507,611,-1),(1548,1661,-1),(2876,2935,1),(4656,4839,-1),(5548,5703,-1)]
            if self.suzuka else [(-135,188,-1),(525,652,-1),(1257,1356,1),(2643,2762,-1),(3337,3465,1)])
    if self.europe:pennants=self.pennants
    for begin,end,side in pennants:
        for j,s in enumerate(range(begin,end,11)):
            d=self.wall(s,side)+side*.78
            f=self.frame(s,d);col=logos[(j//2+2)%8][1]
            flag(poles,flags,f,0,0,6.92,2.17,1.211,col,white if col!=white else red)
    if self.tc:
        # High tension line and club-level public address systems.
        for begin,end,side in [(176,469,1),(958,1197,-1),(1314,1675,-1),(1712,1981,-1)]:
            prev=None
            for s in grid(begin,end,33):
                f=self.frame(s,self.wall(s,side)+side*4.32)
                f.tube(poles,(0,0,-.619),(0,0,10.913),.145,0x71736f)
                f.box(poles,0,0,10.412,3.1,.125,.127,slate)
                for j in [-1,0,1]:
                    p=f(j*1.329,0,10.621)
                    if prev is not None:
                        line=[prev[j+1].lerp(p,t)-Z*(sin(pi*t)*.781) for t in seq(0,1,9)]
                        poles.pipe(line,.017,carbon,4)
                    f.tube(poles,(j*1.329,0,10.44),(j*1.329,0,10.641),.073,steel)
                prev=[f(j*1.329,0,10.621) for j in [-1,0,1]]
    m.bake();poles.bake();flags.bake();lights.bake();staff.bake()
 def track(self):
    self.terrain();self.paving();self.grids();self.barriers();self.signage()
    if self.tc:
        self.bridge(0,'TSUKUBA   CIRCUIT',ivory,blue,6.46,1.49,True,True)
        self.tyreArch()
    else:
        self.bridge(0,'LAGUNA  SECA',white,black,7.612,4.136,True)
        self.bridge(731,'NORTHSTAR',0x20489c,ivory,6.405,3.76)
        self.bridge(1597,'KESSEN',red,white,6.697,4.28)
        self.bridge(2264,'ACUITY',0x1c3460,white,6.947,3.64)
        self.bridge(2563,'MONTEREY',0xbf2722,white,6.334,3.366)
    self.stands();self.paddock();self.surroundings();self.details();self.grove()
    link_textures()
    inspect(self)
    bpy.context.scene['credit']='Course geometry adapted from © OpenStreetMap contributors, ODbL. See Docs/Sources.md.'
    bpy.context.scene['stationing']=self.n
    save(self.name,(*self.p[0],self.e[0]+1),205)
if __name__=='__main__':
    for code in (sys.argv[1:] or ['TC','LS']):
        reset()
        Event(code).track()
