"""Shiodome / Tokyo. A purpose-built elevated *race* circuit with an
original western link, real urban fabric and recognisable navigation cues.
Local metric origin and attribution in SourceArt/tokyo_data.py.
"""
from continental import *
from gulf import faces,sidepanel
import json
import shapely as shp
from shapely.geometry import box as region

pearl=0xdfe1dc;tin=0x839196;flint=0x505962;petrol=0x1c4658
vermilion=0xd24c2c;amber=0xf3b64c
def legend(m,index,p,u,v,tint=white):
    step=128
    if index<48:
        a=index%4*512;b=index//4*128;w=512;h=128
    else:
        a=(index-48)*128;b=1536;w=128;h=512
    uv=lambda x,y:((a+3+(w-6)*x)/2048,1-(b+3+(h-6)*y)/2048)
    m.plane(p,u,v,tint,[uv(0,1),uv(1,1),uv(1,0),uv(0,0)])
def rect(p,a,b):
    return Polygon([q[:2]for q in (p-a-b,p+a-b,p+a+b,p-a+b)])

class Shiodome(Continental):
 tunnel=(4490,5186)
 def __init__(self):
    Weekend.__init__(self,'TK')
    self.rng=Random(417523)
    self.city=json.loads((SRC/'Shibaura.json').read_text())['objects']
    self.route=LineString(self.p).buffer(11.63,quad_segs=2)
    self.roads=[]
    self.bands=[]
    self.corners=[]
    self.footprints=[]
    self.districts={}
    self.isolation=Polygon(np.vstack([self.pos(np.arange(-223,248),-37.1)[:,:2],self.pos(np.arange(247,-224,-1),50.1)[:,:2]]))
    self.cityMask=self.route.union(self.isolation)
    shp.prepare(self.cityMask)

 def runoff(self,block,kind,a,a1,b,b1,s,sign,edge,grass,kerb):
    # Sealed viaduct with a concrete drainage gutter rather than an
    # unpaved penalty between the outer paint stripe and the guard rail.
    if kind is edge:
        block(edge,a,b+.36,a1,b1+.36,0,-.013,0xeae9e3)
    else:
        block(edge,a,b-.159,a1,b1-.159,0,-.021,0xc6c6be)
        col=0x565859 if s%13==0 else 0xc5c7c4
        block(edge,b-.159,b+.16,b1-.159,b1+.16,-.021,-.006,col)

 def ground(self,pt):
    return np.zeros(len(pt))-.8

 def deck(self):
    """Each carriageway is a surfaced box girder with stepped abutments,
    diaphragms, elastomer bearings and a beam seat every sixth slab."""
    for start in range(0,self.n,240):
        m=self.part('Deck • concrete diaphragm','World','Roadway')
        b=self.part('Viaduct • columns and bearings','World','Roadway')
        post=self.part('Delineators and edge rail','World','Roadway')
        lamps=self.part('Edge studs','Light','Roadway')
        wall=self.part('Extruded side parapet','Concrete','Roadway')
        pane=self.part('Safety mesh','Mesh','Roadway')
        ground=self.part('Approach apron','Paddock','Pit lane')
        for i in range(start,min(self.n,start+240),2):
            s=self.signed(i);j=i+2
            left,right=self.wall(i,-1),self.wall(i,1)
            nl,nr=self.wall(j,-1),self.wall(j,1)
            inside=self.tunnel[0]<=i<self.tunnel[1]
            def end(u,lat):
                if -326<=self.signed(u)<=372:
                    t=smoothstep((self.signed(u)+326)/179.)*smoothstep((372-self.signed(u))/189.)
                    return max(lat,abs(self.pit[u%self.n])+4.088,lat+38*t)
                return lat
            extent,ext2=end(i,right),end(j,nr)
            if extent>right or ext2>nr:
                ground.face([self.point(i,right,-.083),self.point(j,nr,-.083),self.point(j,ext2,-.083),self.point(i,extent,-.083)],0xd6d8d7,hint=Z)
            if i%32==0 and self.e[i]>3:
                l=self.frame(i)
                z=self.e[i]+2.5
                outer=extent-3.1
                d=(left+extent)*.5
                l.box(b,0,0,-z*.5-1.36,2.99,3.15,z,0xbebbb2)
                l.box(b,d,0,-2.47,extent-left-2.51,3.59,1.09,0xaaa8a3)
                if outer>13.9:l.box(b,outer-1.7,0,-z*.5-1.3,2.87,3.22,z,0xbebbb2)
                for side in [-1,1]:
                    x=side*5.78
                    l.box(b,x,0,-1.882,1.43,1.941,.32,carbon)
                    l.beam(b,(side,0,-5.61),(x,0,-2.34),1.231,2.76,0xb2b2ae)
            # Closed side faces all along the elevated slab.
            for side,x,x2 in [(-1,left,nl),(1,right,nr)]:
                p=self.point(i,x);q=self.point(j,x2)
                outward=norm((q-p).cross(Z))*side
                def pt(u,d,h):return u+outward*d+Z*h
                outside=extent if side>0 else x;outside2=ext2 if side>0 else x2
                a=self.point(i,outside);z=self.point(j,outside2)
                m.face([pt(a,.48,-.08),pt(z,.48,-.08),pt(z,.478,-1.18),pt(a,.478,-1.18)],0xa6aaa5,hint=outward)
                m.face([pt(a,.475,-1.18),pt(z,.475,-1.18),pt(z,-1.21,-1.336),pt(a,-1.21,-1.336)],0x878d8a,hint=-Z)
                if side>0 and extent>right+.17:
                    sidepanel(m,a,z,-.136,1.012,0xbabab4,-outward)
                if self.gap(s+1,side):continue
                box=side>0 and -194<s<207
                profile=[(.013,-.21),(.009,.183),(.118,.387),(.169,.967),
                         (.179,1.106),(.479,1.105),(.486,-.134)]
                if box:profile=[(d,h*.9)for d,h in profile]
                wall.grid([[pt(u,d,h)for d,h in profile]for u in (p,q)],
                    lambda k,v:tone(0xd0cec3,[.29,.56,.81,.896,.99,.878,.74][v]),
                    lambda k,v:(i+2*k,profile[v][1]),hint=-outward)
                if i%8==0:
                    post.beam(pt(p,.106,.382),pt(p,.159,.972),.021,.014,0x4b5357,outward)
                if inside or box:continue
                glow=0xf3b887 if side<0 else 0xf4e1cc
                if i%16==0:
                    post.box(pt(p,.07,.726),(.123,.206,.075),0x6e797c)
                    lamps.box(pt(p,.069,.755),(.124,.191,.069),glow)
                # The bayside stretch has open guard rails. Blocks near
                # residences get higher alternating metal and mesh screens.
                solid=(2520<=i<2792 or 3376<=i<3756 or 4016<i<4208 or 6016<i<6144)
                screen=solid or -235<=s<=265 or (side<0 and 1160<=i<1696) or 5360<=i<5520
                if screen:
                    ht=3.33 if not solid else 4.24
                    low=1.054 if not solid else 2.83
                    if solid:
                        sidepanel(m,pt(p,.363,0),pt(q,.363,0),.982,low,0xb0b7b4,-outward)
                        for h in [1.342,1.89,2.39,2.803]:
                            post.beam(pt(p,.289,h),pt(q,.289,h),.075,.063,tin)
                    pane.face([pt(p,.371,low),pt(q,.371,low),pt(q,.371,ht),pt(p,.371,ht)],0x798a91,
                        [(0,low),(2,low),(2,ht),(0,ht)])
                    if i%4==0:
                        post.beam(pt(p,.34,1.07),pt(p,.34,ht+.039),.081,.103,flint)
                    post.beam(pt(p,.364,ht),pt(q,.364,ht),.069,.086,tin)
                elif i%4==0:
                    post.beam(pt(p,.31,1.11),pt(p,.31,1.393),.096,.098,tin)
                if not screen:post.beam(pt(p,.309,1.334),pt(q,.309,1.334),.124,.099,0x9ca5a4)
        for obj in (m,b,post,lamps,wall,pane,ground):obj.bake()


 def underpass(self):
    start,end=self.tunnel
    m=self.part('Park tunnel • acoustic tiles','World','Tunnel')
    lining=self.part('Park tunnel • cast roof','Concrete','Tunnel')
    glass=self.part('Park tunnel • light guides','Light','Tunnel')
    signs=self.part('Park tunnel • safety','MetroPanel','Tunnel')
    source=self.part('Park tunnel • LED lenses','LampGlass','Tunnel')
    for s in range(start-88,end+77,2):
        j=s+2
        cover=start<=s<end
        def height(i):return 7.03-.77*smoothstep((i-start)/47.)*smoothstep((end-i)/47.)
        def pt(i,side,z,cut=0):return self.point(i,self.wall(i,side)+side*cut,z)
        h,h2=height(s),height(j)
        for side in [-1,1]:
            lo=pt(s,side,0,.29);lo2=pt(j,side,0,.29)
            w=h if cover else max(1.47,h-.052*max(0,s-end,start-s))
            e=h2 if cover else max(1.47,h2-.052*max(0,j-end,start-j))
            u=norm((lo2-lo).cross(Z))*side
            for z,top,col in [(1.02,1.496,0x818588),(1.496,1.817,0x25768a),(1.817,4.118,0xe7e1d6),(4.118,4.411,0x9da3a5),(4.411,8,0x55595d)]:
                if z>max(w,e):continue
                wall=lining if z>3 or z<1.49 else m
                wall.face([lo+Z*z,lo2+Z*z,lo2+Z*min(top,e),lo+Z*min(top,w)],col,
                    [(s,z),(j,z),(j,top),(s,top)],hint=-u)
            if not cover:
                m.beam(lo+Z*w,lo2+Z*e,.427,.25,0x8a8e91)
                continue
            # The guide strips run continuously through bends and under
            # the clearance frame. Cable trays disappear behind the beam.
            for z in [1.419,2.731,3.629,4.204]:
                m.face([lo+Z*z-u*.016,lo2+Z*z-u*.016,lo2+Z*(z+.018)-u*.016,lo+Z*(z+.018)-u*.016],0x737570)
            m.beam(lo+Z*4.407-u*.14,lo2+Z*4.407-u*.14,.237,.263,slate)
            glass.beam(lo+Z*4.219-u*.18,lo2+Z*4.219-u*.18,.056,.034,0x739d95)
            if (s-start)%12==0:
                m.beam(lo-u*.021,lo+Z*4.29-u*.021,.078,.116,0x677077)
                m.beam(lo+Z*4.28,pt(s,side,h-.26,-2.08),.229,.213,0x8a9194)
                if s%24<12:
                    glass.box(lo-u*.277+Z*.773,(.194,.17,.236),0xe49333)
            if (s-start)%86==0:
                at=lo+Z*2.49-u*.174
                m.box(at,(.172,.482,.853),vermilion)
                glass.box(at+Z*.68,(.194,.52,.18),0x8bc2a2)
                legend(signs,19,lo2-u*.078+Z*2.61,norm(lo2-lo)*(-side*2.061),Z*.587,0xbabab9)
        if not cover:continue
        lining.face([pt(s,-1,h-.12,.66),pt(s,1,h-.12,.66),pt(j,1,h2-.12,.66),pt(j,-1,h2-.12,.66)],
                    0x59595b,[(-8,s),(8,s),(8,j),(-8,j)],hint=-Z)
        if (s-start)%8==0:
            m.beam(pt(s,-1,h-.154,.4),pt(s,1,h-.154,.4),.21,.324,0x636767)
        for side in [-1,1]:
            x=side*4.357
            a=self.point(s,x,h-.559);b=self.point(s+2,x,h2-.559)
            m.beam(a,b,.478,.237,carbon)
            if (s-start)%6==0 and (s-start+2)%32>2:
                # Paired linear strips between the high-output modules.
                for shift in (-.101,.101):
                    ofs=norm((b-a).cross(Z))*shift-Z*.132
                    glass.beam(a+ofs,b+ofs,.071,.031,0xf3d3a1)
            if (s-start)%32==0:
                l=self.frame(s)
                l.box(m,x,0,h-.699,1.009,1.72,.127,carbon)
                for k in [-1,1]:
                    l.box(m,x+k*.242,0,h-.772,.391,1.596,.039,flint)
                    l.box(source,x+k*.242,0,h-.799,.246,1.461,.018,0xfff0dc,0)
        if (s-start)%108==0:
            l=self.frame(s)
            for x in [-4.1,0,4.1]:
                l.box(m,x,0,h-1.17,.95,.236,.743,carbon)
                for a in [-1,1]:
                    l.beam(glass,(x+a*.25,-.134,h-1.01),(x,-.134,h-1.28),.096,.085,0x28e19c)
    for s in [start,end]:
        l=self.frame(s)
        l.box(lining,0,0,7.81,19.78,2.67,1.831,0xb9b8b3)
        l.box(m,0,-1.39,7.47,18.62,.23,.88,0x283938)
        for side in [-1,1]:
            l.box(m,side*7.77,-1.48,6.95,1.368,.28,1.42,0xacb5b3)
            for k in range(13):
                l.box(glass,side*(k*.427+1.54),-1.521,7.2,.247,.116,.176,0xf4b33f)
        legend(signs,23,l(0,-1.56,7.87),l.r*5.879,Z*1.387,0xd5d7d8)
    for p in (m,lining,glass,signs,source):p.bake()

 def lighting(self):
    # Tapered arms with integral cutoff optics. Each main unit shares
    # one shallow housing across its three recessed photometric cells.
    m=self.part('Viaduct gantry lamps','World','Roadway')
    glass=self.part('Viaduct LED banks','LampGlass','Roadway')
    pilot=self.part('Guide markers','Light','Roadway')
    for i,s in enumerate(range(9,self.n,78)):
        if self.tunnel[0]-14<s<self.tunnel[1]+14:continue
        side=(1 if i%2 else -1)if abs(self.signed(s))>387 else -1
        for j in (0,26,52):
            t=(s+j)%self.n
            if self.tunnel[0]-7<t<self.tunnel[1]+6:continue
            main=j==0
            l=self.frame(t,self.wall(t,side)+side*(.55 if main else .48))
            h,x=(11.11,-3.31*side) if main else (9.42,-1.943*side)
            base=0x68737b if main else 0x737e84
            m.cyl(l(0,0,-.84),l(0,0,h-.86),.113,base,8,.074,False)
            m.cyl(l(0,0,-.69),l(0,0,1.187),.178,slate,8,.127)
            m.cyl(l(0,0,1.124),l(0,0,1.218),.14,tin,8)
            m.pipe([l(0,0,h-.98),l(0,0,h-.712),l(-.067*side,0,h-.516),
                l(-.226*side,0,h-.367),l(-.443*side,0,h-.291),
                l(x*.91,0,h+.039)],.073 if main else .061,base,7)
            wd,dep=(1.491,.597) if main else (1.106,.424)
            # Dark lip and a weather seal leave the optical plane
            # barely proud of the casting. The edges emit no light.
            m.rounded(l(x,0,h),(wd,dep,.189),.077,0x4c5860,l.axes,steps=1)
            l.box(m,x,0,h-.093,wd-.013,dep-.024,.037,0x242c32,0)
            l.box(m,x,0,h-.115,wd-.061,dep-.067,.014,0x7e8a8d,.02)
            l.box(m,x+side*wd*.271,0,h+.114,wd*.309,dep*.581,.073,slate)
            if main:
                for offset in [-1,0,1]:
                    l.box(glass,x+side*offset*.428,0,h-.126,.399,.423,.018,0xf2f5f7,0)
            else:
                l.box(pilot,x-.037*side,0,h-.126,.811,.289,.018,0xfaf9f4,0)
    m.bake();glass.bake();pilot.bake()


 def marking(self):
    # Paired broken white stripes interrupted at the grid and chicanes.
    # All raised boards are mounted to the back of the real collision rail.
    m=self.part('Reflective lane marks','Mark','Roadway')
    p=self.part('Expansion joints','World','Roadway')
    for i in range(0,self.n,16):
        if not -154<self.signed(i)<177:
            for s in [-1,1]:
                if i<575 and s==1:continue
                self.stripe(m,i,i+5.21,s*2.026,.138,0xdeddda,.013,1.33)
        if i%64==0 and abs(self.signed(i))>170:
            for j in range(15):
                x=(j/15-.5)*self.w[i]*2.;dx=self.w[i]*2/15
                a,b=self.point(i,x,.01),self.point(i,x+dx,.01)
                p.beam(a,b,.082,.012,slate)
                if j%2:p.beam(a+self.frame(i).f*.078,b+self.frame(i).f*.078,.032,.012,tin)
    for start,end in [(842,1012),(2021,2102),(2539,2738),(3411,3481),(4361,4464),
        (4981,5054),(5351,5436),(6091,6162)]:
        for i in range(start,end,9):
            for side in [-1,1]:
                d=side*(self.w[i]-1.31)
                m.face([self.point(i,d,.019),self.point(i+.711,d,.019),
                        self.point(i+3.1,d+side*.812,.019),self.point(i+2.34,d+side*.812,.019)],
                        0xe1dfd9,hint=Z)
    m.bake();p.bake()

 def boards(self):
    self.bridge(0,'TOKYO    SHIODOME',0x164956,white,6.98,1.345,False,True)
    self.bridge(self.gridLine,'SIM   GT',0x124257,white,6.77,1.493,True,True)
    # Straight-through destinations read in Japanese with a secondary
    # Latin label. The open route is coded by a chevron over the live lane.
    m=self.part('Metro gantries • structure','World','Roadway')
    g=self.part('Metro gantries • signs','MetroPanel','Roadway')
    glow=self.part('Metro gantries • matrix','Light','Roadway')
    gantries=[(239,2,9,'01'),(818,2,13,'02'),(1291,2,4,'03'),(1732,4,5,'04'),
             (2045,3,4,'05'),(2441,3,11,'06'),(2843,5,11,'07'),(3265,5,8,'08'),
             (3670,5,6,'09'),(4118,0,7,'10'),(4394,23,0,'11'),(5343,7,0,'12'),
             (5885,1,6,'13'),(6226,21,22,'14')]
    for ix,(s,a,b,n) in enumerate(gantries):
        l=self.frame(s)
        x=-abs(self.wall(s,-1))-.88;y=abs(self.wall(s,1))+.9
        if s==239:y=26.5
        h=6.82 if ix%3 else 6.43
        for lane in [x,y]:
            l.tube(m,(lane,0,-.48),(lane,0,h+.535),.216,0x898d8c,9)
            l.box(m,lane,0,.65,.578,.554,1.89,tin)
            l.beam(m,(lane,0,h-1.712),(lane*.838,0,h+.38),.216,.217,tin)
        for v in [h,h+.894]:l.beam(m,(x,0,v),(y,0,v),.302,.336,0xa8b2b1)
        q=round((y-x)/.979)
        for k in range(q):
            z=0 if k%2==0 else .882
            l.beam(m,(mix(x,y,k/q),0,h+z),(mix(x,y,(k+1)/q),0,h+.882-z),.101,.117,0x79868b)
        for j,(dx,name) in enumerate([(-3.42,a),(3.42,b)]):
            w=6.37
            l.box(m,dx,-.246,h+.434,w,.24,2.209,0x204843)
            l.box(m,dx,-.388,h+.435,w-.073,.049,2.147,0x07623f)
            legend(g,name,l(dx+.41,-.422,h+.574),l.r*5.191,Z*1.706,0xc1c7cd)
            # A stylised destination arrow on the left edge and a short
            # alpha code under each gantry help with braking references.
            p=dx-2.645
            guide=0xf3f7ef
            l.box(m,p,-.451,h+.37,.132,.029,1.143,guide)
            for sign in [-1,1]:
                m.beam(l(p, -.47,h+.98),l(p+.326*sign,-.47,h+.517),.129,.032,guide,l.f)
            l.box(m,dx,-.859,h-.792,1.127,.522,.16,carbon)
            l.box(glow,dx,-.911,h-.697,.961,.431,.076,0xe4e2db)
            l.beam(m,(dx,-1.106,h-.762),(dx,-.162,h-.763),.198,.142,flint)
        l.sign(m,x+.148,-.317,h+.35,1.324,1.274,n,0x173b66,ivory)
        if ix%3==1:
            l.box(m,0,.31,h+2.013,6.554,.485,1.292,0x151713)
            m.label('RACE    COURSE',l(0,.034,h+2.019),l.r*5.721,Z*.798,0xf39734)
            for x in [-2.79,2.79]:l.box(m,x,.26,h+1.151,.14,.14,1.66,slate)
    for i,s in enumerate([387,1115,1678,2112,2316,2741,3072,3475,4051,4280,5042,5457,6140,6382]):
        side=-1 if sum(self.k[s:s+56])>0 else 1
        distance_side=-1 if s<400 else side
        for j in [1,2,3]:
            y=s-50*j
            a=self.wall(y,distance_side)
            l=self.frame(y,a)
            l.box(m,.4*distance_side,0,1.591,.095,.211,3.266,slate)
            l.sign(m,distance_side*.045,0,2.457,1.66,.949,str(50*j),0xf4f6ee,0x15262e,False)
            l.box(m,distance_side*.047,-.11,2.057,1.617,.032,.092,red if j==1 else blue)
        for y in range(s-4,s+56,8):
            if self.gap(y,side):continue
            l=self.frame(y,self.wall(y,side))
            x=side*.156
            l.box(m,x,0,1.691,.098,.096,1.78,steel)
            l.box(m,x,0,2.174,1.121,.109,1.199,0xf5df9a)
            for k in [1,-1]:
                m.beam(l(x-side*.315,-.094,2.167),l(x+side*.22,-.094,2.167+k*.475),.228,.042,0xcf3d21,l.f)
    m.bake();g.bake();glow.bake()

 def paddock(self):
    self.building(-147,163,36,20.33,22.35,1)
    self.service()
    m=self.part('Pit • elevated podium','World','Pit lane')
    g=self.part('Pit • skyboxes','CurtainWall','Pit lane')
    for i in range(5):
        s=-129+i*64
        l=self.frame(s,-13.93)
        self.stand(s,-13.93,63.81,15,False,2.34)
        l.box(m,-8.297,0,-.85,20.576,64.07,1.78,0x7f878b)
        l.box(m,-14.381,0,4.081,5.84,64.06,8.37,0xb4b7b4)
        l.box(m,-12.854,0,9.39,8.354,63.68,3.76,0x586365)
        g.face([l(-8.64,-31.72,7.68),l(-8.64,31.72,7.68),l(-8.64,31.72,11.11),l(-8.64,-31.72,11.11)],0x6693a4,
               [(0,0),(25,0),(25,1),(0,1)])
        for dy in [-30,-20,-10,0,10,20,30]:
            l.box(m,-14.1,dy,6.5,.512,.47,13.21,tin)
            l.beam(m,(-14.1,dy,11.11),(.997,dy,14.11),.257,.262,tin)
        l.box(m,-7.171,0,13.57,21.37,64.07,.525,0xd8dedf)
        l.panel(m,3.55,0,13.55,1,59.32,1.04,'TOKYO    METROPOLITAN    SERIES',petrol,ivory)
        l.box(m,-2.,0,12.946,8.413,62.91,.409,slate)
        l.box(m,1.18,0,12.649,.917,62.814,.192,ivory)
    m.bake();g.bake()


 def coast(self):
    return Polygon([(1141,429),(810,-18),(643,-352),(547,-632),(516,-1198),
        (320,-1399),(277,-1928),(2280,-2063),(2061,136)])

 def groundworks(self):
    # Artificial cut in the west descends beneath both street level and the
    # railway. Never close it with a second slab over the tyres.
    start,end=self.tunnel
    cut=LineString(self.p[start-126:end+194]).buffer(11.67)
    self.cut=cut
    coast=self.coast()
    paved=region(-2460,-2210,2260,2450).difference(cut).difference(coast)
    self.sea=coast
    soil=self.part('Minato • street plane','World','District')
    faces(soil,paved,-1.28,0x97958e)
    soil.bake()
    water=self.part('Tokyo bay','Water','District')
    faces(water,coast.buffer(2),-3.46,0x386575)
    water.bake()
    a=self.part('Approach roads','Paddock','District')
    hedges=self.part('Shiba and Hamarikyu gardens','Field','District')
    local=self.part('Street markings and curbs','World','District')
    self.parkland=[]
    for o in self.city:
        p=np.asarray(o['points'])
        if o['kind']in ('landuse','leisure')and len(p)>3:
            shape=Polygon(p).buffer(0).intersection(paved)
            if shape.area>96:
                faces(hedges,shape,-1.155,0xd1d499)
                self.parkland.append(shape)
        if o['kind']!='highway' or o['type'] in ('motorway','motorway_link'):continue
        width={'trunk':12,'primary':8.7,'secondary':7.2,'tertiary':5.7}.get(o['type'],3.1)
        for x,b in zip(p,p[1:]):
            if length(x-b)<.9:continue
            h=vec((*x,-1.036));k=vec((*b,-1.03))
            if cut.intersects(LineString([x,b])):continue
            side=norm((k-h).cross(Z))
            a.face([h-side*width,h+side*width,k+side*width,k-side*width],0xe1deda,hint=Z)
            if width<4.5:continue
            for j in [-1,1]:
                off=side*(width-.67)*j+Z*.024
                local.beam(h+off,k+off,.18,.059,pearl)
            local.beam(h+Z*.11,k+Z*.11,.188,.096,amber)
    a.bake();hedges.bake();local.bake()
    self.railways(cut)

 def railways(self,cut):
    steelwork=self.part('Tokaido rail corridor','World','District')
    glazing=self.part('Platform glass','Window','District')
    # Boilerplate rail service remains below the elevated race road.
    for o in self.city:
        if o['kind']!='railway':continue
        p=np.array(o['points'])
        if cut.intersects(LineString(p)):continue
        h=1.08 if o['type']=='rail' else 3.11
        for a,b in zip(p,p[1:]):
            if length(a-b)<1:continue
            u,v=vec((*a,h)),vec((*b,h))
            if min(self.tree.query([a,b])[0])<17 and h>2:continue
            side=norm((v-u).cross(Z))
            steelwork.beam(u-Z*.37,v-Z*.37,3.15,.66,0x716a5d)
            for z in [-1,1]:steelwork.beam(u+side*(.71*z),v+side*(.71*z),.088,.124,tin)
            if length(a-b)>10:
                steelwork.beam(u-Z*3.2,u,2.04,.741,0xb5b4ad)
    for x,y,az in [(28,695,.035),(-114,-402,.211),(-77,-220,.209)]:
        l=Local((x,y,1.12),(az,1))
        l.box(steelwork,0,0,.76,24,147,1.64,0xc1beb1)
        l.box(steelwork,0,0,7.26,24,142,.51,0xc9c6b4)
        for j in range(7):
            for k in [-1,1]:
                l.box(steelwork,11.36*k,(j-3)*21,4.21,.287,.362,5.822,flint)
                l.box(steelwork,14.24*k,(j-3)*20.21,2.39,3.07,19.84,3.1,ivory)
                l.box(glazing,15.792*k,(j-3)*20.21,2.5,.173,18.83,1.229,glass)
                l.box(steelwork,15.812*k,(j-3)*20.21,1.743,.19,19.42,.402,0x346d81)
    steelwork.bake();glazing.bake()

 def block(self,x,y):
    index=(int(x//336),int(y//336))
    if index not in self.districts:
        self.districts[index]=[self.part('Ward %2d %2d • '%index+title,key,'District')
            for title,key in [('walls','CityWall'),('towers','CurtainWall'),('structure','World'),('signs','MetroPanel'),('beacons','Light')]]
    return self.districts[index]

 def architecture(self):
    from tokyowards import architecture
    architecture(self)

 def tower(self):
    """Four tapering legs on Shibakoen hill with alternating paint above
    the main deck. Structural spacing is fitted to the long view from C1."""
    m=self.part('Tokyo Tower • rolled truss','Landmark','Shibakoen')
    g=self.part('Tokyo Tower • observatories','Window','Shibakoen')
    glow=self.part('Tokyo Tower • guide lights','Light','Shibakoen')
    l=Local((-1138,66,10.54),(.049,.999))
    orange=0xdf562d
    def radius(y):
        return 8.92+42.4*(1-min(y/175.,1.))**2.43-5.66*max(y/252.,0.)
    def paint(h):
        return orange if h<151 or 172<h<193 or 215<h<239 or 257<h<274 or 287<h<299 or 311<h<321 or h>328 else pearl
    # The plinth and rounded foot town under the curved lattice.
    l.box(m,0,0,-7,119,122,13.84,0xaca69e)
    l.box(m,0,0,9.71,65,66,20.23,0xc1bcb7)
    for k in range(4):
        l.box(g,0,0,2.81+k*4.71,66.24,66.28,2.23,0x374650)
    legs=[(-1,-1),(1,-1),(1,1),(-1,1)]
    for k,(x,y)in enumerate(legs):
        x2,y2=legs[(k+1)%4]
        for xx,yy in [(x,y),(x*.802,y*.811),(x,y*.816),(x*.816,y)]:
            for a,b in zip(range(0,264,8),range(8,272,8)):
                l.beam(m,(xx*radius(a),yy*radius(a),a),(xx*radius(b),yy*radius(b),b),.879,.794,paint(b))
        for k0,a in enumerate(range(0,264,8)):
            b=a+8;p=paint(a)
            l.beam(m,(x*radius(a),y*radius(a)*.813,a),(x*radius(b)*.821,y*radius(b),b),.365,.295,p)
            l.beam(m,(x*radius(a)*.83,y*radius(a),a),(x*radius(b),y*radius(b)*.83,b),.289,.269,p)
            if a<40:continue
            A=(x*radius(a),y*radius(a),a);B=(x2*radius(a),y2*radius(a),a)
            C=(x2*radius(b),y2*radius(b),b);D=(x*radius(b),y*radius(b),b)
            l.beam(m,A,B,.526,.55,p)
            l.beam(m,A,C,.41,.409,p);l.beam(m,D,B,.426,.395,p)
            if a<152:
                l.beam(m,A,(0,0,b),.45,.46,paint(b))
        for h in [72.16,105.14,134.3,166.6,204.4,220.9]:
            r=radius(h)
            l.box(glow,x*r,y*r,h,.625,.626,.71,0xda221b)
    l.box(m,0,0,74.,5.96,5.91,149.6,0xa44327)
    for k in range(4):
        p0=legs[k];p1=legs[(k+1)%4]
        def corner(a):return l(p0[0]*a,p0[1]*a,46)
        def across(t):
            q=2*t-1
            return l(mix(p0[0],p1[0],t)*33,mix(p0[1],p1[1],t)*33,40.7-16.34*q*q)
        m.pipe([across(t)for t in seq(0,1,18)],.641,orange,6)
    for z,w,h in [(150,34.7,12.6),(249,19.45,7.63)]:
        l.box(g,0,0,z,w,w,h,0x334751)
        for a in [-.5,.5,0]:
            l.box(m,0,0,z+h*a,w+1.37,w+1.37,1.1,pearl)
            l.box(glow,0,0,z+h*a-.649,w+1.36,w+1.36,.248,0xffa864)
        for a in seq(-.476,.476,14):
            for sign in [-1,1]:
                l.box(m,a*w,w*sign*.5,z,.25,.52,h,pearl)
                l.box(m,w*sign*.5,a*w,z,.52,.25,h,pearl)
    for h in range(265,333,4):
        l.tube(m,(0,0,h-1),(0,0,h+3),max(.471,1.945-(h-258)*.025),paint(h),9)
    for h in [213,217,238,270,277,302,331]:
        m.cyl(l(0,0,h),l(0,0,h+1.53),6.76 if h<240 else 3.25 if h<280 else 1.38,white,10)
    l.box(glow,0,0,333,.826,.83,.988,0xfb2111)
    m.bake();g.bake();glow.bake()

 def bypasses(self):
    # Grade-separated transverse streets and an adjacent connector around
    # the Shiodome interchange. All spans are clear of both pit approach
    # and track. The undersides catch direct sun between each girder.
    from ramps import spans,approaches
    for id,(s,amount,across,skew) in enumerate(spans):
        p=self.frame(s)
        l=Local(p(0,0,amount),p.r+p.f*skew)
        half=across/2.
        self.cityMask=self.cityMask.union(rect(l.o,l.r*7.55,l.f*(half+1)))
        m=self.part('Upper level '+str(id),'World','Junctions')
        lamp=self.part('Bridge markers','Light','Junctions')
        col=[0x6c8f85,0xa6a5a2,0x538391,0xb46b51][id%4]
        l.box(m,0,0,.032,12.746,across,.732,0x828582)
        l.box(m,0,0,.421,12.377,across,.081,0x656b70)
        for x in [-5.61,-1.95,1.95,5.61]:
            l.box(m,x,0,-.985,.204,across,1.386,col)
            l.box(m,x,0,-1.612,.681,across,.121,col)
            for y in np.arange(-half,half,4.81):l.box(m,x,y,-.959,.626,.13,1.37,col)
        for side in [-1,1]:
            l.box(m,side*6.16,0,.963,.34,across,1.43,pearl)
            for h in (1.47,1.98):
                l.box(m,side*6.18,0,h,.158,across,.12,tin)
            for y in np.arange(-half+.176,half,5.972):
                l.box(m,side*6.19,y,1.64,.156,.143,.827,slate)
                l.box(lamp,side*6.366,y,.86,.073,.119,.13,0xf1ad49)
            for y in np.arange(18.69,half,34.8):
                h=self.e[s]+amount
                l.box(m,0,side*y,-.53*h,3.16,2.92,h+4.47,0xc3c2b8)
                l.box(m,0,side*y,-2.286,11.73,2.86,1.53,0xb7b4ab)
                for x in [-4.358,4.358]:
                    l.beam(m,(x,side*y,-2.61),(0,side*y,-7.746),1.592,1.79,0xb9b5ae)
        for y in np.arange(-half+2,half,30):
            l.box(m,-6.05,y,4.89,.143,.142,8.77,tin)
            l.beam(m,(-6.05,y,9.18),(-3.71,y,9.586),.132,.132,slate)
            l.box(lamp,-3.54,y,9.38,.837,.351,.081,0xfae2a1)
        m.bake();lamp.bake()


    for first,second,points,axes,parking in approaches(self.p,self.t,self.r,self.e):
        corridor=LineString(points[:,:2]).buffer(7.58,quad_segs=2)
        if corridor.intersects(self.route):raise ValueError('Access ramp '+first)
        self.cityMask=self.cityMask.union(corridor)
        deck=self.part('Interchange ramps '+first,'World','Junctions')
        led=self.part('Ramp delineators '+first,'Light','Junctions')
        cells=[Local(p,t)for p,t in zip(points,axes)]
        for j,(a,b) in enumerate(zip(cells,cells[1:])):
            deck.face([a(-6.37,0,.46),a(6.37,0,.46),b(6.37,0,.46),b(-6.37,0,.46)],0x686969,hint=Z)
            deck.face([a(-6.37,0,-1.29),a(6.37,0,-1.29),b(6.37,0,-1.29),b(-6.37,0,-1.29)],0x73777b,hint=-Z)
            if j%3==0:
                deck.face([a(-.074,0,.47),a(.074,0,.47),b(.074,0,.47),b(-.074,0,.47)],0xe6e6d8,hint=Z)
            for sign in [-1,1]:
                out=sign*a.r
                sidepanel(deck,a(sign*6.37),b(sign*6.37),-1.29,-.31,0x7d9b9f,out)
                sidepanel(deck,a(sign*6.37),b(sign*6.37),-.31,1.54,0xc0bdb5,out)
                sidepanel(deck,a(sign*6.1),b(sign*6.1),.459,1.54,0xb7b7b2,-out)
                deck.beam(a(6.23*sign,0,1.517),b(6.23*sign,0,1.517),.318,.132,0x94958e)
                deck.beam(a(6.23*sign,0,1.998),b(6.23*sign,0,1.998),.151,.139,tin)
                if j%2==0:
                    a.box(deck,sign*6.24,0,1.73,.139,.15,.592,tin)
                    a.box(led,sign*6.391,0,1.,.08,.189,.135,0xf19d64)
            if j%9==1 and a.o.z>2:
                z=a.o.z
                a.box(deck,0,0,-z*.5-1.37,3.07,3.274,z+2.25,0xbcb7b0)
                a.box(deck,0,0,-1.93,11.66,3.36,1.32,0xa4a5a3)
                for d in [-1,1]:a.beam(deck,(1.36*d,0,-5.86),(5.11*d,0,-2.4),1.061,3.,0xa4a5a2)
            if j%9==3 and a.o.z>1:
                a.box(deck,-6.12,0,5.23,.124,.12,8.5,steel)
                a.beam(deck,(-6.12,0,9.48),(-3.62,0,9.82),.133,.16,tin)
                a.box(led,-3.53,0,9.74,1.01,.4,.137,0xfdd896)
        if parking:
            l=cells[-1]
            shape=rect(l(0,12),l.r*15.3,l.f*13.7)
            if shape.intersects(self.route):raise ValueError('Parking ramp '+first)
            self.cityMask=self.cityMask.union(shape)
            h=l.o.z+1.2
            floors=round(h/3.43)
            for k in range(floors+1):
                z=.46-h*k/floors
                l.box(deck,0,12,z-.316,29.12,24.54,.63,0xc2bbae)
                l.box(deck,0,12,z-1.93,26.67,22.16,3.14,0x383f45)
                if not k:continue
                l.box(deck,0,12,z+.423,28.84,24.38,.75,0xbab4a9)
                for side in [-1,1]:
                    l.box(led,side*13.84,12,z+2.413,.24,22.65,.092,0xb9ae85)
                    for y in [1,7,13,19,24]:l.box(deck,side*14.19,y,z+1.11,.458,.521,3.43,0xadacac)
            for x in [-10.7,10.7]:
                l.box(deck,x,11,.93,7.6,24,1.1,0xc0bdb6)
                l.box(deck,x,2,4.1,.274,.251,6.97,tin)
                l.box(deck,x,2,6.51,2.306,.336,2.306,0x075889)
                deck.label('P',l(x,1.801,6.51),l.r*1.5,Z*1.7,white)
            l.box(deck,0,24,3.31,28.9,.41,6.366,0xa9ada8)
            l.box(deck,0,12,6.34,29.37,25,.431,0xc4c3b6)
            for d in [-1,1]:
                for v in range(4):l.box(deck,14.24*d,1+7.41*v,3.21,.507,.62,6.137,0xbfbeb3)
            l.box(led,0,8,6.1,22,.735,.06,0xfadbb9)
        deck.bake();led.bake()
    shp.prepare(self.cityMask)

 def parks(self):
    # Street planting uses surveyed parks; ensure no tree is rooted through
    # the viaduct, its residential facades, or the west tunnel approach.
    rng=np.random.default_rng(1892)
    points=[]
    for patch in self.parkland:
        if patch.area<246:continue
        x,y,a,b=patch.bounds
        n=min(2600,int(patch.area/63))
        p=rng.uniform([x,y],[a,b],(n,2))
        points.extend(p[shp.contains_xy(patch,*p.T)])
    for a,b,side,d in [(747,914,-1,23),(1039,1693,1,26),(6022,6367,1,24),(5272,5554,-1,29),(5624,5872,-1,36)]:
        for i in range(a,b,11):
            points.append(self.p[i]+self.r[i]*side*(d+self.rng.uniform(-3.,5.)))
    zone=shp.unary_union([*self.envelopes,self.cityMask.buffer(6.32),self.cut])
    # Clearance is to the spread of a mature crown. Near the exit
    # portal a high street tree could otherwise reach a car from below.
    pts=np.array(points)
    pts=pts[~shp.contains_xy(zone,*pts.T)]
    dist,stations=self.tree.query(pts)
    pts=pts[(dist>23.7)|(self.e[stations]>19.5)]
    pts=pts[np.isfinite(pts).all(axis=1)&(np.max(abs(pts),axis=1)<1564)]
    self.plant(pts)
 def triangleHeight(self,q):return self.ground(q)

 def track(self):
    for step in [self.groundworks,self.paving,self.grids,self.deck,self.underpass,self.lighting,
                 self.marking,self.boards,self.paddock,self.tower,self.bypasses,self.architecture,self.parks]:
        print('Building',step.__name__,flush=True);step()
    link_textures()
    if inspect(self):raise RuntimeError('Check track and service clearance')
    bpy.context.scene['credit']='City © OpenStreetMap contributors, ODbL. Original closed course. See Docs/Sources.md.'
    bpy.context.scene['stationing']=self.n
    save(self.name,(*self.p[82],self.e[82]+1),286)

if __name__=='__main__':
    reset()
    Shiodome().track()

