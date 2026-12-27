"""Landmarks along the eastern circuits. Original display graphics."""
from grandstands import *
class Landmarks(Facilities):
 def ferris(self):
    o=next(item for item in self.data['objects'] if item['type']=='big_wheel')
    p=np.array(o['points'])*self.scale
    box=np.array(Polygon(p).minimum_rotated_rectangle.exterior.coords)[:4]
    a=box.mean(axis=0)
    site=self.triangleHeight(a[None])[0]
    l=Local((*a,float(site)),(.59695,-.802279))
    self.footprint(l,0,0,19.26,50.3)
    static=self.part('Circuit Wheel • footings','World','Park')
    signal=self.part('Circuit Wheel • hub','Light','Park')
    center=l(0,0,26.23)
    for k in [-1,1]:
        for end in [-1,1]:
            l.box(static,k*6.25,end*9.12,.099,3.86,4.63,3.71,0x868e8c)
            u=l(k*6.25,end*9.12,.29);v=l(k*2.76,0,26.23)
            static.cyl(u,v,.699,ivory,12,.471)
            static.cyl(u,u.lerp(v,.145),.754,0x327f92,12,.738)
        l.beam(static,(k*5.29,-6.18,8.76),(k*5.29,6.18,8.76),.288,.299,ivory)
        l.beam(static,(k*4.81,-4.916,12.29),(k*4.81,4.916,12.29),.311,.301,ivory)
        l.tube(static,(k*2.41,0,26.23),(k*3.37,0,26.23),2.96,ivory,46)
        l.tube(static,(k*3.36,0,26.23),(k*3.45,0,26.23),2.673,0xb32a35,46)
        static.label('SUZUKA',l(k*3.469,0,26.23),l.f*(4.468*k),Z*1.15,ivory,True)
        l.tube(signal,(k*3.378,0,28.71),(k*3.378,0,29.166),.17,0xe45239,7)
    l.box(static,0,0,-1.062,14.44,15.27,2.95,0x898e89)
    for k in [-1,1]:
        l.box(static,k*4.725,0,1.48,5.518,12.19,2.667,0xa2bdbe)
        l.box(static,k*4.721,0,3.171,6.859,13.281,.44,0x437b88)
        l.box(static,k*4.772,-6.111,2.193,4.829,.118,1.234,0x465861)
    static.bake();signal.bake()
    # One independent centre per cabin for gravity levelling in Unity.
    wheel=Part('Park • rotating wheel','World','Park',center)
    p=Local((0,0,0),l.f)
    def ring(angle,x=0,r=23.33):
        return p(x,sin(angle)*r,cos(angle)*r)
    wheel.cyl(-p.r*2.36,p.r*2.36,1.078,steel,34)
    for k in [-1,1]:
        wheel.cyl(p.r*k*1.38,p.r*k*1.66,2.254,0xbe2632,32)
        for r in [21.28,23.33]:
            wheel.pipe([ring(i*2*pi/80,k*1.55,r) for i in range(80)],.142,ivory if r<22 else 0xce3e3e,7,True)
    count=40
    for i in range(count):
        theta=i*2*pi/count
        for side in [-1,1]:
            x=side*1.55
            wheel.beam(ring(theta,x),ring(theta,x,21.28),.116,.149,ivory)
            wheel.beam(ring(theta,x),ring(theta+2*pi/count,x,21.28),.101,.103,ivory)
            wheel.beam(ring(theta,x,21.28),ring(theta-.179,x,1.61),.114,.116,0xe6e7d8)
            wheel.beam(ring(theta,x,21.28),ring(theta+.179,x,1.61),.071,.073,0xcf5451)
        wheel.beam(ring(theta,-1.66),ring(theta,1.66),.117,.123,0xd54337)
        wheel.beam(ring(theta,-1.55,21.28),ring(theta,1.55,21.28),.095,.09,steel)
        pivot=ring(theta)+center
        cabin=Part('Park • cabin %02d'%(i+1),'World','Park',pivot)
        color=(0xb6312b,0xd44232,0xbc292f,0xe45b36)[(i//4)%4]
        cabin.lathe(Vector((0,0,0)),Z,[(-2.56,.675),(-2.437,1.021),(-1.74,1.091)],color,10)
        cabin.lathe(Vector((0,0,0)),Z,[(-1.74,1.089),(-.783,1.022),(-.564,.894)],0x354d59,10)
        cabin.lathe(Vector((0,0,0)),Z,[(-.564,.945),(-.433,.786),(-.377,.25)],color,10)
        cabin.cyl(Z*-.426,Z*.006,.126,0x343941,8)
        cabin.cyl(Z*-2.591,Z*-2.526,.72,0x71322c,10)
        for k in range(6):
            v=p.f*cos(pi*k/3)+p.r*sin(pi*k/3)
            cabin.beam(v*1.08-Z*1.766,v*.937-Z*.541,.063,.067,ivory)
        cabin.bake()
    wheel.bake()
    print('Park • axis',list(l.r),'hub',list(center),flush=True)
 def utilities(self):
    m=self.part('Overhead lines','World','Infrastructure')
    station=self.part('Amusement park • elevated rail','World','Park')
    panels=self.part('Photovoltaic field','Window','Infrastructure')
    sills=self.part('Solar field • supports','World','Infrastructure')
    for obj in self.data['objects']:
        if obj['kind'] not in ('power','railway'):continue
        pts=np.array(obj['points'])*self.scale
        pts=pts[np.max(abs(pts),axis=1)<3570]
        if len(pts)<2:continue
        alt=self.triangleHeight(pts)
        if obj['kind']=='railway':
            rail=obj['type']=='monorail'
            for j in range(1,len(pts)):
                z=7.56 if rail else .192
                a=Vector((*pts[j-1],alt[j-1]+z));b=Vector((*pts[j],alt[j]+z))
                if length(pts[j]-pts[j-1])<.25:continue
                station.beam(a,b,1.338 if rail else 3.37,.811 if rail else .487,0xc3c5c0 if rail else carbon)
                t=norm((a-b).cross(Z))
                for k in [-1,1]:station.beam(a+t*k*.635+Z*.44,b+t*k*.635+Z*.44,.124,.157,0x477787)
                if rail:
                    station.cyl(a-Z*8.76,a-Z*.238,.41,0xabaca9,8)
            continue
        if obj['type']=='plant' and len(pts)>3:
            poly=Polygon(pts).buffer(0)
            a,b,c,d=poly.bounds
            if not np.isfinite(a) or max(c-a,d-b)>321:continue
            self.footprints.append(poly)
            xx=np.mgrid[a+3:c:6,b+2:d:4.9].reshape(2,-1).T
            xx=xx[contains_xy(poly,*xx.T)]
            dd,ids=self.tree.query(xx)
            xx=xx[dd>np.maximum(self.left[ids],self.right[ids])+7]
            h=self.triangleHeight(xx)
            for p,v in zip(xx,h):
                f=Local((*p,v),(0,1))
                f.beam(panels,(0,-1.543,.811),(0,1.543,1.942),5.948,.14,0x324e63)
                f.box(sills,0,0,.24,.089,.104,2.23,slate)
        if obj['type']!='line':continue
        prev=None;prevR=None
        for j,pt in enumerate(pts):
            d,i=self.tree.query(pt)
            if d<max(self.left[i],self.right[i])+8 or not np.isfinite(alt[j]):continue
            direction=pts[min(j+1,len(pts)-1)]-pts[max(0,j-1)]
            l=Local((*pt,alt[j]),direction)
            self.footprint(l,0,0,7,7)
            height=41.34
            for k in [-1,1]:
                for j2 in [-1,1]:
                    l.beam(m,(3.38*k,3.38*j2,-2),(.49*k,.49*j2,height),.253,.261,0x778084)
                    for i in range(10):
                        t=i*.1;w=mix(3.38,.49,t)
                        l.beam(m,(k*w,w*j2,height*t),(-k*(w-.289),j2*(w-.289),height*(t+.1)),.136,.099,0x8c9390)
            for row in [0,1,2]:
                w=[5.1,6.7,4.88][row];z=height-1.931-4.714*row
                l.box(m,0,0,z,2*w,.47,.312,steel)
                for k in [-1,1]:
                    l.beam(m,(k*w,0,z),(.72*k,0,z+1.53),.198,.166,0x6b7778)
                    l.tube(m,(k*w,0,z),(k*w,0,z-1.146),.197,0x47817b,7)
                    if prev:
                        a=l(k*w,0,z-1.14);b=prev(k*w,0,z-1.14)
                        m.pipe([a.lerp(b,t)-Z*(4*t*(1-t)*min(8.5,(b-a).length*.034)) for t in seq(0,1,9)],.034,0x545758,4)
            prev=l
    for ob in m,station,panels,sills:ob.bake()
 def signs(self):
    sz=self.suzuka
    corners=([(670,1,5),(1042,-1,2),(2221,1,4),(2407,1,2),(2866,-1,4),
              (3736,-1,4),(4911,-1,5),(5367,1,5)] if sz else
             [(704,1,6),(1273,-1,4),(1462,1,2),(1956,-1,4),(2808,1,6),
              (3088,1,2),(3390,-1,2),(3642,1,2)])
    if self.europe:corners=self.corners
    for i,(s0,direction,steps) in enumerate(corners):
        m=self.part('Distance plates','World','Race control')
        for j in range(1,steps+1):
            s=s0-j*50;side=-direction
            # Leave the whole pit strip clear even in a large runoff.
            if side==1 and abs(self.pit[s])>1.5:side=-1
            a=side*(self.w[s]+1.47)
            if not sz and i==0:a=side*(self.left[s]+.04)
            l=self.frame(s,a)
            y=1.154 if sz else 1.373
            l.box(m,0,0,.644,.126,.111,1.833,0x515961)
            l.sign(m,0,0,y,1.73,.974,str(j*50),ivory,0x222d39,False)
            l.box(m,0,-.086,y-.421,1.712,.011,.126,0xed3629 if j<3 else blue)
            if not sz and i==0:
                l.sign(m,0,0,4.41,2.19,1.31,str(j*50),0x182b45,ivory,False)
                l.box(m,0,0,2.561,.126,.13,5.127,grey)
        m.bake()
    bands=([(37,166,1),(196,315,1),(455,570,-1),(621,907,-1),(1016,1154,1),
        (1166,1285,-1),(1317,1422,1),(1504,1618,-1),(1700,1860,1),(1931,2029,1),
        (2150,2343,-1),(2367,2466,-1),(2631,2740,1),(2790,3004,1),(3078,3324,-1),
        (3587,3679,-1),(3741,4017,1),(4188,4322,-1),(4518,4648,1),(4746,4871,-1),
        (4953,5161,1),(5205,5302,1),(5342,5392,-1),(5482,5658,-1),(5706,5803,1)] if sz else
        [(35,292,-1),(54,319,1),(491,611,-1),(700,848,-1),(1032,1166,1),(1214,1382,1),
         (1410,1584,-1),(1619,1746,-1),(1849,2002,1),(2203,2403,-1),(2542,2728,-1),
         (2785,2843,-1),(2875,3011,1),(3052,3198,-1),(3270,3451,1),(3585,3734,-1),
         (3848,4011,-1),(4131,4292,-1),(4448,4561,-1)])
    if self.europe:bands=self.bands
    for ix,(a,b,side) in enumerate(bands):
        m=self.part('Trackside panels','World','Trackside')
        for j,s in enumerate(range(a,b,12)):
            if self.gap(s,side):continue
            p=self.point(s-6,self.wall(s-6,side));q=self.point(s+6,self.wall(s+6,side))
            span=length(np.array(p-q))
            if span<4.42:continue
            l=Local((p+q)*.5,q-p)
            title,bg,fg=logos[(ix+j//6)%len(logos)]
            wall=abs(self.wall(s,side))
            h=1.223 if wall<20 else 1.738
            if s<345 and side>0:
                l.panel(m,-.041,0,.581,-1,span-.026,.672,title,bg,fg)
            else:
                l.panel(m,-side*.376,0,1.2+h*.5,-side,span-.036,h,title,bg,fg)
                for k in [-1,1]:l.box(m,-side*.234,k*span*.377,1.082,.107,.112,3.094,slate)
        m.bake()
