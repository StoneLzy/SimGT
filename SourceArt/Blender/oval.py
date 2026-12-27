"""Daytona International Speedway • counterclockwise tri-oval. Geometry independently modelled in metres.
Map layout © OpenStreetMap contributors, ODbL. See Docs/Sources.md.
"""
from continental import *
from gulf import faces, sidepanel
import shapely as shp
from shapely.geometry import box as bounds

navy=0x16335c
cobalt=0x1e5592
milk=0xe2e4e4
moss=0x8b9043
gold=0xffbd17
warm=0xf2e4bc
cherry=0xc42926
charcoal=0x282c32
seats=[0xb6bac2,0xeaeae6,0x4b83ac,0x8a959d,0xd2423a,0xfcbd23,0x295e98]
class Speedway(Continental):
 def __init__(self):
    Weekend.__init__(self,'DY')
    self.rng=Random(195902)
    self.obs={o['id']:np.asarray(o['points'])*self.scale for o in self.data['objects']}
    self.lake=Polygon(self.obs[119970289]).buffer(0)
    self.serviceStrip=LineString([self.point(s,self.apron(s))[:2] for s in range(-482,502,2)])
    self.clearway=LineString(np.vstack([self.p,self.p[0]])).buffer(13).union(self.serviceStrip.buffer(9.1))
    self.hardscape=[]
    self.halls=[407709766,407709767,407713756,407713767,407713782]
 def level(self,s,d,z=1.32):
    l=self.frame(s,d);l.o.z=z
    return l
 def paving(self):
    # Every strip uses the same physical surface as the contact patch.
    # Vertex rows bridge the horizontal apron to the bank without a step.
    for start in range(0,self.n,144):
        end=min(self.n,start+144)
        road=self.part('Tri oval','Asphalt','Course')
        paint=self.part('Lane paint','Mark','Course')
        apron=self.part('Apron edge','Paddock','Course')
        turf=self.part('Runoff turf','Field','Course')
        seqs=list(range(start,end+1))
        def bands(part,ds,c,uv):
            off=[ds(i%self.n) for i in seqs]
            part.grid([[self.point(s,d) for d in row] for s,row in zip(seqs,off)],
                c,lambda j,k:uv(seqs[j],off[j][k]),hint=Z)
        bands(road,lambda i:np.linspace(-self.w[i],self.right[i],6),
            lambda j,k:[0xeae9e7,0xf9f8f5,0xfcfbfb,0xffffff,0xfafafa,0xe2e2e4][k],
            lambda i,d:((d-self.line[i%self.n])*6.096/self.w[i%self.n],i))
        def reach(i):
            e=self.w[i]-self.verges[i,0]
            if self.gap(i,-1):return max(self.left[i]+.4,-self.pit[i]+5.4)
            return min(self.left[i]+.35,e)
        def toe(i):
            w=self.w[i]
            return (-w,-w-.24,-w-.49,-w-.73,-w-.98,-w-1.24,-reach(i))
        bands(apron,toe,0xb4b2ad,lambda i,d:(d,i))
        for i in range(start,end):
            if self.gap(i+.5,-1):continue
            rows=[];tex=[]
            for j in (i,i+1):
                k=j%self.n;a=reach(k);b=max(self.left[k]+.34,a+.013)
                rows.append([self.point(j,-v) for v in (a,b)])
                tex.append([tuple(np.asarray(q[:2])/6.) for q in rows[-1]])
            if all((row[1]-row[0]).length<.08 for row in rows):continue
            tint=shade(0xd4edb9,.9+.05*cos(i*.036))
            turf.face([*rows[0],*reversed(rows[1])],tint,[*tex[0],*reversed(tex[1])],Z)
        # Double yellow at the lower boundary, slim white upper guide,
        # longitudinal joints in the two extra paving passes.
        for n,w,c in ((.152,.158,0xf4c026),(-.142,.151,0xefb91b)):
            self.stripe(paint,start,end,lambda s:-self.w[round(s)%self.n]+n,w,c,.013,1)
        self.stripe(paint,start,end,lambda s:self.w[round(s)%self.n]-.115,.099,0xe0ded5,.012,1)
        for k in (-1.,1.):
            self.stripe(paint,start,end,lambda s:k*self.w[round(s)%self.n]*.345,.018,0x464443,.008,1)
        for m in road,apron,turf,paint:m.bake()
 def linework(self):
    # Staggered grid, numbers follow both axes of the local bank.
    m=self.part('Chequer and grid','Mark','Course')
    for k in range(25):
        for row in range(3):
            d=(k-12)*.44
            self.stripe(m,(row-1.5)*.46,(row-.5)*.46,d,.44,0xf8f7f1 if (row+k)%2==0 else 0x222730,.026)
    for i in range(16):
        s=-7-i*self.gridPitch;d=2.25*(1 if i%2 else -1)
        self.stripe(m,s+2.16,s+2.28,d,2.66,ivory,.025)
        for sign in (-1,1):
            self.stripe(m,s+1.28,s+2.16,d+1.273*sign,.092,ivory,.027)
        across=self.point(s,d+.28)-self.point(s,d-.28)
        along=self.point(s+.484,d)-self.point(s-.484,d)
        m.label('%02d'%(i+1),self.point(s,d,.028),across,along,ivory)
    # The logo on the grass faces the stands. Concentric mowing arcs.
    f=self.level(0,-35)
    for j,h in enumerate([19,17.4,16.3]):
        m.label('DAYTONA',f(0,0,.02+.008*j),-f.f*(133-j*2),f.r*h,[navy,red,milk][j],True)
    for d,span in [(-13.6,122.),(-53.,78.)]:
        self.stripe(m,-span,span,d,1.9,ivory,.037)
        self.stripe(m,-span,span,d-.2,1.17,navy,.044)
    for s in (-145,145):
        l=self.level(s,-27)
        for j,c in enumerate((cobalt,gold,red)):
            m.plane(l(0,(j-1)*5,.02),-l.f*3.66,l.r*18-l.f*4.2,c)
    m.bake()
 def pitroad(self):
    fast=self.part('Apron pit road','Paddock','Pit lane')
    marks=self.part('Service boxes','Mark','Pit lane')
    pit=self.part('Pit wall and command stands','World','Pit lane')
    lights=self.part('Balcony pit service','Light','Lighting')
    # Flat service apron. Its edge joins the inner shoulder at each gate.
    def inner(i):
        return self.pit[i%self.n]-(8.53 if abs(i)<234 else np.interp(abs(i),[234,270,378,431],[8.53,6.,4.9,2.4]))
    for a in range(-441,460):
        def bound(s):
            if self.gap(s,-1):return -max(self.left[s]+.4,-self.pit[s]+5.4)
            return -self.left[s]-.29
        ds=[[bound(i),min(bound(i)-.08,inner(i))] for i in (a,a+1)]
        fast.grid([[self.point(i,d,-.006)for d in row]for i,row in zip((a,a+1),ds)],0xc8c5bb,
             lambda j,k:(ds[j][k],a+j),hint=Z)
    for d in (2.26,-1.584):
        self.stripe(marks,-329,334,lambda s:self.apron(s)+d,.123,ivory if d>0 else gold,.026,1)
    for s in (-299,300):
        self.stripe(marks,s-.26,s+.26,self.apron(s)-1.15,8.7,0xf2e9cb,.031)
    # A straight row of 43 stall outlines behind the through lane. The
    # eight active team bays get wheel guides and overhead service booms.
    active=sorted(self.stall(k) for k in range(8))
    for k,s in enumerate(np.linspace(-224,224,43)):
        l=self.frame(s,self.apron(s)-7.88)
        l.box(pit,0,0,.39,.49,10.2,.81,0xe7e7dd)
        if min(abs(s-v) for v in active)<9.6:continue
        c=(navy,cobalt,cherry,slate,milk,navy,gold)[k%7]
        l.box(pit,-.7,0,1.91,.121,.148,3.84,grey)
        l.box(pit,-2.,0,1.11,2.18,5.76,2.2,c)
        l.box(pit,-1.91,0,2.58,2.,5.7,.77,0x32404b)
        l.box(pit,-1.74,0,3.04,2.63,6.3,.223,c)
        l.box(lights,-.45,0,2.974,.1,5.584,.091,ivory)
        l.sign(pit,-.672,-.08,3.56,1.329,.836,'%02d'%(k+1),c,white if c not in (milk,gold) else black)
        l.box(pit,-5.8,0,1.56,4.007,8.82,3.12,0xdbdedf)
        l.box(pit,-3.788,0,1.64,.031,8.86,.6,c)
        self.stripe(marks,s-4.,s+4.,self.apron(s)-3.7,3.95,shade(c,.742),.024)
    for k in range(8):
        s=self.stall(k);x=self.apron(s,s)
        for side in (-1,1):
            self.stripe(marks,s-3.236,s+3.236,x+side*1.56,.12,milk,.019)
            self.stripe(marks,s+side*3.178-.058,s+side*3.178+.058,x,3.12,milk,.019)
            for u in (-1.73,1.73):
                self.stripe(marks,s+u-.19,s+u+.19,x+side*.907,.17,gold,.022)
        l=self.frame(s)
        marks.label('%02d'%(k+1),self.point(s-4.833,x,.018),l.r*1.727,l.f*1.482,ivory)
    fast.bake();pit.bake();marks.bake();lights.bake()
    self.service()

 def walls(self):
    # Cast inner wall, outer absorbing rail and inward-swept catch posts.
    for a in range(0,self.n,144):
        b=min(a+144,self.n)
        m=self.part('Turn barrier','Concrete','Course')
        struts=self.part('Rail and cables','World','Course')
        mesh=self.part('Debris fence','Mesh','Course')
        for k in (-1,1):
            for i in range(a,b):
                if self.gap(i+.5,k):continue
                j=i+1
                p,q=[self.point(u,self.wall(u,k)) for u in (i,j)]
                r,t=[Vector((*self.r[u%self.n],0))*k for u in (i,j)]
                h=1.12 if k>0 else .95
                def mid(x,z,y=0):
                    return (p+r*x+Z*z,q+t*x+Z*z)
                profile=[(.02,-.15),(.02,.11),(.02,h-.04),(.056,h),(.62,h),(.69,h-.07),(.69,-(p.z-1.01))]
                def batch(x,y):
                    return [x+y*d+Z*z for d,z in profile]
                m.grid([batch(p,r),batch(q,t)],lambda f,l:shade(milk,(.51,.77,.99,1,1,.96,.79)[l]),
                    lambda f,l:(i+f,profile[l][1]),hint=-r)
                if i%6==0:
                    struts.beam(p+r*.016+Z*.023,p+r*.016+Z*(h-.035),.014,.018,0x686969,r)
                if k<0:
                    if 279<abs(self.signed(i))<314 or 510<abs(self.signed(i))<570:
                        x,y=mid(.003,.53);struts.beam(x,y,.042,.725,orange if i%4<2 else white)
                    continue
                zone=(i+9)%184
                if 21<=zone<116 or 127<=zone<=130:
                    x,y=mid(.006,.839)
                    struts.beam(x,y,.025,.074,cobalt)
                    x,y=mid(.006,.285)
                    struts.beam(x,y,.025,.043,slate)
                if i%4!=0:continue
                j=min(i+4,self.n)
                q=self.point(j,self.wall(j,k));t=Vector((*self.r[j%self.n],0))
                path=[(.712,1.01),(.712,4.94),(.432,5.71),(-.376,6.51),(-1.42,7.05)]
                def posts(v,right):
                    return [v+right*x+Z*z for x,z in path]
                l0,l1=posts(p,r),posts(q,t)
                dist=(p-q).length
                mesh.grid([l0,l1],0x77848a,lambda g,l:(dist*g,path[l][1]),hint=-r)
                for z in range(len(path)-1):
                    struts.beam(l0[z],l0[z+1],.087,.092,0x666f75,r)
                    if z==0 or z==2:struts.beam(l0[z+1],l1[z+1],.041,.036,slate)
                if i%24==0:
                    struts.beam(l0[1],l1[0],.052,.072,grey)
                    struts.beam(l1[1],l0[0],.052,.072,grey)
        m.bake();mesh.bake();struts.bake()
    m=self.part('Speedway wall lettering','World','Course')
    # Project the letters onto the curved wall rather than using a
    # tangent plane, so the ends cannot sink into the banking.
    for s in range(0,self.n-55,184):
        for word,c,dy,span,high in [('DAYTONA',black,0,16.05,.825),('FLORIDA',navy,44,12.74,.453)]:
            ps,fs=letters(word,True);base=len(m.v)
            st=s+dy-ps[:,0]*span
            d=np.interp(st,self.s,self.right,period=self.n)-.011
            for v in self.pos(st,d,.57+ps[:,1]*high):m.vertex(v,c)
            m.f.extend(tuple(base+i for i in f)for f in fs)
        for offset,col in enumerate((cherry,gold,cobalt)):
            x=s+9.6+offset*.81
            f=self.frame(x,self.wall(x,1)-.047)
            m.plane(f(0,0,.566),-f.f*.647,Z*.87-f.f*.56,col)
    m.bake()
 def bowl(self):
    # Three overlapping seating decks and a ribbon of glass-fronted
    # hospitality suites. Ground plan fitted to OSM way 350943720.
    ft=self.obs[350943720]
    dist,ix=self.tree.query(ft)
    front=(dist<23)
    st=self.signed(ix[front]);span=dist[front]
    order=np.argsort(st)
    xs=np.arange(-485.,534.)
    d=gaussian_filter1d(np.interp(xs,st[order],span[order]),12)
    rng=self.rng
    def rim(s):return np.interp(s,xs,d)
    def pos(s,y,z):
        # A fixed foundation; the ground behind a banked track is level.
        p=self.point(s,rim(s)+y);p.z=1.28+z
        return p
    for a in range(-485,533,96):
        end=min(533,a+96)
        m=self.part('Stadium concourse','World','Seating')
        spectators=self.part('Grandstand race fans','Crowd','Seating')
        windows=self.part('Suite glazing','Window','Seating')
        leds=self.part('Tier edge lights','Light','Lighting')
        for s in range(a,end,12):
            e=min(s+12,end);mid=(s+e)/2
            l=self.level(mid,rim(mid))
            for x,h in [(4,5.8),(22,15.1),(41,28.6),(63,40.3)]:
                p=pos(s,x,.15)
                m.beam(p,p+Z*h,.71,.58,grey)
                if x>10:m.beam(p+Z*(h*.5),pos(e,x,h),.345,.392,steel)
            for tier,(dx,z,depth,rise,rows,lip) in enumerate([(0,4.92,19.5,8.1,21,cobalt),
                     (18.,16.71,20.,9.36,21,milk),(35.5,29.72,23.1,12.83,24,0x245698)]):
                def seat(s,t):return pos(s,dx+depth*t,z+t*rise)
                p,q=seat(s,0),seat(e,0)
                v,w=seat(s,1),seat(e,1)
                m.face([p,q,w,v],0x798387,hint=Z)
                m.face([p-Z*1.66,v-Z*1.66,w-Z*1.66,q-Z*1.66],0x424c56)
                sidepanel(m,p,q,-1.82,.23,lip,-l.r)
                sidepanel(m,p-l.r*.05,q-l.r*.05,-1.73,-1.36,cherry if tier==1 else milk,-l.r)
                m.beam(p+Z*.278,q+Z*.278,.119,.217,steel)
                m.beam(p+Z*1.116,q+Z*1.116,.056,.086,grey)
                m.beam(p+Z*.29,p+Z*1.13,.082,.082,slate)
                if tier:leds.beam(p-Z*.975-l.r*.08,q-Z*.975-l.r*.08,.098,.188,warm)
                # Broken colour strips, stair openings and individual
                # spectators keep the terraces legible at grazing angles.
                for row in range(rows):
                    t=(row+.32)/rows
                    u,v=seat(s+.77,t),seat(e-.42,t)
                    shadeRow=rng.choice(seats)
                    m.face([u,v,v+Z*.76,u+Z*.76],shade(shadeRow,.742),hint=-l.r)
                    if row%8==3 and s%36==7:
                        l.box(m,dx+depth*t,0,z+t*rise+.628,1.88,3.21,1.67,charcoal)
                    for col in range(12 if not tier else 8):
                        if rng.random()<.224:continue
                        h=(col+rng.uniform(.178,.914))/(12 if not tier else 8)
                        self.person(spectators,u.lerp(v,h)-Z*.304,-l.f,1,rng.uniform(.735,.978))
                if s==-485 or e==533:
                    for off in (s if s==-485 else e,):
                        p,q=seat(off,0),seat(off,1)
                        m.face([p,q,q-Z*3.53,p-Z*3.53],0x8b98a7)
                p,q=seat(s,1),seat(e,1)
                m.beam(p+Z*1.214,q+Z*1.214,.187,2.534,0x727c85)
            u,v=pos(s,39.,26.52),pos(e,39.,26.52)
            sidepanel(windows,u,v,-.82,1.815,0x345578,-l.r)
            m.beam(u+Z*1.985,v+Z*1.985,.372,.395,steel)
            m.beam(u-Z*1.04,v-Z*1.04,.467,.41,ivory)
            for t in (0,.34,.66):
                a1=u.lerp(v,t);m.beam(a1-Z*.96,a1+Z*1.818,.162,.166,milk)
            m.beam(pos(s,59.,42.56),pos(e,59.,42.56),.47,4.44,0xb8c7d3)
            for x in (41,57):
                m.beam(pos(s,x,20),pos(e,x,20),.507,1.4,grey)
        m.bake();windows.bake();spectators.bake();leds.bake()
    m=self.part('Stadium entrances','World','Seating')
    lit=self.part('Sky boxes','Window','Seating')
    cloth=self.part('Wind pennants','Flag','Seating')
    for i,s in enumerate([-391,-202,2,216,433]):
        l=self.level(s,rim(s)+58)
        h=50.4 if i==2 else 45.4
        l.box(m,8.,0,h*.5,18.5,38,h,0xa2a7aa)
        l.box(m,6.,0,h-2,25.4,41.,4.88,milk)
        l.box(lit,-6.75,0,h-2.32,.13,40.8,3.417,0x345979)
        l.box(m,6.,0,h+.8,25.83,42.2,1.06,navy)
        if i==2:l.panel(m,-6.8,0,h+.45,-1,39.34,3.41,'DAYTONA',navy,white)
        for j in (-15,15):
            l.box(m,19.,j,h*.482,9.42,12.1,h*.96,cherry if j<0 else cobalt)
            flag(m,cloth,l,-.492,j,h+8.6,4.4,2.188,ivory,cherry)
    for s in range(-470,531,21):
        l=self.level(s,rim(s)+56.7,45.23)
        flag(m,cloth,l,0,0,5.,2.517,1.32,rng.choice([cobalt,cherry,milk,navy]),milk)
    m.bake();lit.bake();cloth.bake()

 def infield(self):
    rng=self.rng
    land=self.part('Volusia field','Field','Environment')
    pad=self.part('Paddocks and parking','Paddock','Environment')
    water=self.part('Lake Lloyd','Water','Environment')
    flagstones=self.part('Access roads','Paddock','Environment')
    # Flat Florida landscape. Keep the graded pavement above the base,
    # and clip the infill to the lower edge of the concrete foundation.
    ts=np.arange(-1632,1632,48.)
    land.grid([[Vector((x,y,1.023)) for x in ts]for y in ts],
        lambda i,j:shade(0xd6e2ad,.84+.06*cos(i*.71)+rng.random()*.091),
        lambda i,j:(ts[j]/6.,ts[i]/6.),hint=Z)
    land.bake()
    self.dry=[]
    roads=[];tarmac=[];areas=[];edges=[]
    for o in self.data['objects']:
        k=o['id'];v=self.obs[k]
        typ=o['type'];kind=o['kind']
        if len(v)<2:continue
        if kind=='highway':
            if typ in ('steps','footway'):continue
            radius={'raceway':5.25,'tertiary':5.,'unclassified':3.3,'secondary':6.,'service':2.63}.get(typ,2.)
            ln=LineString(v).simplify(.55).buffer(radius,quad_segs=2)
            roads.append(ln)
        if len(v)<3:continue
        if kind=='amenity' and typ=='parking':tarmac.append(Polygon(v).buffer(0))
        if kind=='natural' and typ=='water':areas.append(Polygon(v).buffer(0))
        if kind=='natural' and typ=='wood':edges.append(Polygon(v).buffer(0))
    site=bounds(-1280,-1280,1280,1280)
    pools=shp.union_all(areas).intersection(site).difference(self.clearway)
    self.marsh=pools
    lakeEdge=pools.buffer(2.24,quad_segs=1)
    shoulder=shp.union_all(roads).intersection(site).difference(self.clearway).difference(pools).simplify(.381)
    hard=shp.union_all(tarmac).intersection(site).difference(self.clearway).difference(lakeEdge)
    self.access=shoulder
    faces(water,pools,1.151,0x5f8887)
    faces(pad,lakeEdge.difference(pools),1.129,0xbaac8a)
    faces(pad,hard,1.131,0xc2bfb1)
    faces(flagstones,shoulder,1.191,0x938f85)
    water.bake();flagstones.bake();pad.bake()
    # The retaining slopes under the outer rail block the empty space
    # beneath the racing surface from low infield and TV cameras.
    m=self.part('Bank foundation','Field','Environment')
    for i in range(0,self.n,2):
        row=[]
        for s in [i,min(i+2,self.n)]:
            d=self.wall(s,1)
            p=self.point(s,d);q=self.point(s,d+max(5.,(p.z-1)*2.12))
            q.z=1.013
            row.append([p-Z*.18,q])
        m.grid(row,0xb7d191,lambda j,k:(i+j*2,k*13),hint=Z)
    m.bake()
    self.sites=edges
 def structures(self):
    rng=self.rng
    m=self.part('Infield garages','World','Paddock')
    w=self.part('Garages glazing','Window','Paddock')
    lit=self.part('Balcony roof ribbons','Light','Lighting')
    fences=self.part('Victory banners','Flag','Paddock')
    for o in self.data['objects']:
        if o['kind']!='building' or o['id'] in (350943720,1448349081):continue
        p=self.obs[o['id']]
        if len(p)<4:continue
        area=Polygon(p).buffer(0)
        if area.area<8. or area.intersects(self.clearway):continue
        if not area.is_valid or area.geom_type!='Polygon':continue
        self.hardscape.append(area)
        outline=np.asarray(area.minimum_rotated_rectangle.exterior.coords)[:4]
        seg=np.roll(outline,-1,axis=0)-outline
        i=int(np.argmax(length(seg)))
        depth,width=length(seg[i]),length(seg[(i+1)%4])
        l=Local((*outline.mean(axis=0),1.126),seg[i])
        club=o['id']==407709762
        shed=o['id'] in self.halls
        h=12.32 if club else 5.87 if shed else 18.4 if o['type']=='hotel' else min(8.9,2.4+area.area**.298)
        if not club:
            exterior=np.asarray(area.exterior.coords)
            color=rng.choice((0xc7c2b4,0xeeefe7,0xb3afa8,0xe9e3da))
            for u,v in zip(exterior,exterior[1:]):
                sidepanel(m,(*u,1.01),(*v,1.01),0,h,color)
                if np.linalg.norm(u-v)>5:
                    sidepanel(m,(*u,1.01),(*v,1.01),h,h+.31,navy if shed else grey)
            faces(m,area,1.01+h+.31,0xe2e4da)
            if shed:
                for sign in (-1,1):
                    a=width*.5*sign
                    for y in np.arange(-.5*depth+3.,depth*.5,5.3):
                        l.box(m,a,y,1.99,.32,4.71,3.88,0x41474a)
                        l.box(m,a+sign*.162,y,4.09,.147,4.667,.39,milk)
                    l.box(m,a,0,4.49,1.95,depth,.188,red)
                l.box(m,0,0,h+.34,.39,depth,.53,slate)
            continue
        # Daytona 500 Club overlooking the victory area.
        l=self.level(23,-129.,1.12)
        l.box(m,-1,0,5.36,24.6,49.6,10.73,0xdadbd5)
        for j in (0,1,2):
            x=14-j*.8;z=j*3.78
            l.box(m,1.,0,z+3.54,(x-1)*2+3.14,52.1-j*2,.568,ivory)
            l.box(w,x-1.84,0,z+1.79,1.3,48.-j*2,2.683,0x45718c)
            for y in range(-23+j,24-j,4):
                l.box(m,x-.997,y,z+1.783,.495,.356,3.581,grey)
            l.box(m,x+.653,0,z+3.447,.317,50.7-j*2,.398,cherry)
        l.panel(m,11.826,0,10.85,1,29.65,2.169,'VICTORY LANE',navy,milk)
        l.box(m,25,0,.081,21.39,35.3,.213,0x48555c)
        for y in (-15,15):
            for k in range(5):
                flag(m,fences,l,16+4*k,y,9.33,2.32,1.234,navy if k%2 else cherry,milk)
        for k in range(13):
            l.box(lit,13.81,3.8*(k-6),3.262,.413,3.236,.087,warm)
        for j in range(3):
            for k in range(16):
                l.box(m,23.+(j-1)*1.6,(k-7.5)*1.6,.209,1.58,1.58,.041,milk if (j+k)%2 else slate)
    m.bake();w.bake();lit.bake();fences.bake()
    # Vertical leaderboard, starting flag bridge, oval timing lights.
    m=self.part('Scoring pylon and starter','World','Facilities')
    lamp=self.part('Position lamps','Light','Lighting')
    l=self.level(-78,-82.)
    l.box(m,0,0,13.21,3.52,3.26,26.72,slate)
    l.box(m,0,0,21.99,5.26,4.49,26.68,0x2b3036)
    for k in (-1,1):
        x=2.67*k
        l.panel(m,x,0,33.436,k,4.615,2.662,'DAYTONA',cobalt,ivory)
        for row in range(12):
            z=30.76-1.714*row
            l.box(m,x,0,z,.143,4.46,1.64,0x19212a if row%2 else 0x11171e)
            for col in (-1,1):
                content=('%02d'%(row+1)) if col<0 else ('%02d'%((11+row*7)%99))
                lamp.label(content,l(x+k*.081,k*col*1.042,z),l.f*k*1.425,Z*1.035,warm if col==1 else gold)
    for z in (9.35,32.,35.41):
        l.box(m,0,0,z,5.58,4.74,.244,steel)
    l=self.frame(0,self.wall(0,1)+.091)
    l.box(m,1.39,0,2.88,.76,1.61,6.1,grey)
    l.box(m,-.193,0,6.02,4.28,3.94,.296,navy)
    l.box(m,-.208,0,6.788,4.078,3.72,1.29,milk)
    l.sign(m,-.217,-1.914,6.823,3.87,1.17,'START',navy,ivory)
    for k in (-1,1):
        for j in (-1,1):
            l.box(m,-.217+k*1.968,j*1.778,7.975,.102,.092,2.176,slate)
        l.box(m,-.217+k*1.912,-1.991,6.1,.441,.219,1.477,black)
        for j,c in enumerate((0x3eca62,gold,red)):
            p=l(-.217+k*1.914,-2.134,5.69+j*.412)
            lamp.cyl(p,p-l.f*.052,.151,c,9)
    l.box(m,-.185,0,9.14,4.631,4.227,.317,steel)
    m.bake();lamp.bake()
 def campers(self):
    # Background transporters and RV sites. Draw in local clusters for
    # visibility culling. Prevent encroachment on Lake Lloyd or the lanes.
    rng=self.rng
    avoid=shp.union_all([self.marsh,self.access,self.clearway,*self.hardscape]).buffer(1.4)
    shp.prepare(avoid)
    palette=(0xe6e6e2,0xdfddcc,0xbfc2bc,0xced0d0,0xeeeee6)
    for a in range(365,3692,275):
        m=self.part('Camp grounds','World','Paddock')
        for s in range(a,min(a+275,3692),9):
            for d in (-34.,-52.,-68.,-95.,-121.):
                if rng.random()<.14:continue
                l=self.level(s,d+rng.uniform(-1,1.1),1.14)
                if avoid.intersects(Polygon([l(x,y)[:2]for x,y in [(-6,-2.36),(-6,2.36),(6,2.36),(6,-2.36)]])):continue
                if rng.random()<.19:
                    self.paddockCar(m,l,0,0,rng.choice(fleet))
                    continue
                c=rng.choice((navy,grey,blue,orange,red,glass))
                size=rng.uniform(6.63,10.56)
                l.box(m,0,0,.444,size-.36,2.33,.534,black)
                l.box(m,0,0,1.89,size,2.59,2.58,rng.choice(palette))
                l.box(m,0,0,.812,size+.01,2.61,.297,c)
                l.box(m,size*.5,0,2.396,.108,2.41,1.212,0x384c5c)
                for u in (-1.,1.):
                    l.box(m,0,u*1.314,2.313,size*.692,.076,.875,0x444f53)
                l.box(m,-1.11,0,3.263,2.,1.365,.346,milk)
                if rng.random()<.37:
                    l.box(m,0,2.917,2.673,4.531,3.236,.247,c)
                    l.box(m,2.16,4.428,1.286,.093,.09,2.653,grey)
                    l.box(m,-2.16,4.428,1.286,.093,.09,2.653,grey)
        m.bake()

 def ground(self,pts):return np.full(len(pts),1.023)
 def greenery(self):
    from gulf import palm_tree
    rng=self.rng
    palm=self.part('Sabal palms','World','Vegetation')
    avoid=shp.union_all([self.marsh,self.access,self.clearway,*self.hardscape]).buffer(1.5)
    shp.prepare(avoid)
    for s in range(-363,378,11):
        v=self.level(s,min(-25,self.apron(s)-19),1.14).o
        if avoid.contains(Point(v[:2])):continue
        palm_tree(palm,v,rng.uniform(5.61,10.38),False,rng)
    for s in range(587,3572,34):
        if 1212<s<2790:continue
        v=self.level(s,-rng.uniform(20.42,23.12),1.144).o
        if avoid.contains(Point(v[:2])):continue
        palm_tree(palm,v,rng.uniform(6.37,9.685),s%9==0,rng)
    palm.bake()
    self.footprints=self.hardscape+[Polygon(self.obs[350943720]).buffer(0)]
    self.triangleHeight=self.ground
    gen=np.random.default_rng(7261)
    points=[]
    for x in self.sites:
        if x.area<4.:continue
        v=gen.uniform(x.bounds[:2],x.bounds[2:],(min(3300,int(x.area/42)),2))
        points.extend(v[contains_xy(x,*v.T)])
    for o in self.data['objects']:
        if o['type']=='tree_row':
            line=LineString(self.obs[o['id']])
            for f in np.arange(1,line.length,8.65):points.append(line.interpolate(f).coords[0])
    pts=np.asarray(points)
    self.plant(pts[np.max(abs(pts),axis=1)<1390])
 def lights(self):
    # Group three lenses into each photometric emitter. The poles along
    # pit road sit behind the command stands; the course lamps attach
    # to the outside of the fence with arms above the top cable.
    m=self.part('Rim light brackets','World','Lighting')
    emit=self.part('Oval light banks','LampGlass','Lighting')
    for s in np.linspace(0,self.n,num=108,endpoint=False)+13:
        l=self.frame(s,self.wall(s,1)+1.815)
        h=13.68 if abs(self.signed(s))<535 else 15.916
        l.tube(m,(0,0,-l.o.z+.92),(0,0,h),.148,0x8e939b,7)
        l.box(m,0,0,.81,.627,.651,1.78,grey)
        l.beam(m,(0,0,h),(-3.23,0,h-.37),.263,.192,steel)
        l.beam(m,(0,0,h-2.941),(-3.15,0,h-.372),.099,.142,slate)
        l.box(m,-3.136,0,h-.493,.346,3.713,.155,steel)
        for j in (-1,0,1):
            l.box(m,-3.18,j*1.18,h-.68,1.212,1.131,.319,slate)
            l.box(emit,-3.26,j*1.18,h-.86,1.062,1.06,.094,ivory)
    for s in range(-270,271,32):
        l=self.level(s,self.apron(s)-10.226)
        l.tube(m,(0,0,-.31),(0,0,12.3),.112,steel,7)
        l.box(m,2.17,0,12.33,4.64,.169,.224,steel)
        l.beam(m,(0,0,9.774),(4.427,0,12.26),.092,.121,grey)
        for j in (-1,0,1):
            l.box(m,4.27,j*.88,12.237,.926,.85,.27,slate)
            l.box(emit,4.27,j*.88,12.052,.851,.792,.125,milk)
    m.bake();emit.bake()
 def track(self):
    for step in (self.infield,self.paving,self.linework,self.walls,self.pitroad,
                 self.bowl,self.structures,self.campers,self.greenery,self.lights):
        print('Building',step.__name__,flush=True);step()
    link_textures()
    if inspect(self):raise RuntimeError('Check DY course and service clearance')
    bpy.context.scene['credit']='Plan © OpenStreetMap contributors (ODbL). Nominal dimensions from DIS and NASCAR. Geometry and modifications in Docs/Sources.md.'
    bpy.context.scene['stationing']=self.n
    save(self.name,(*self.p[0],self.e[0]+1),374)

if __name__=='__main__':
    reset()
    Speedway().track()
