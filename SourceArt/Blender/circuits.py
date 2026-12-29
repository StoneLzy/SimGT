"""Build the two race weekends. Unit metre, positive lateral distance to right."""
from geometry import *
sys.path.insert(0,str(ROOT/'SourceArt'))
from survey import Circuit, SRC, RegularGridInterpolator, cKDTree, length
from scipy.spatial import Delaunay
from random import Random

black=0x171b21;carbon=0x22282f;white=0xf2f3ee;ivory=0xe8e7df;grey=0x878a87;slate=0x48535b;steel=0xa6acb3
blue=0x16568e;cyan=0x207b84;red=0xd32621;yellow=0xfab922;orange=0xfc5826;lime=0xd6fb4b
fleet=[0x899396,0xb84436,0x475061,0xcaccc9,0xededed,0x2b4c77,0x46464b,0x747372,0x434548,0xb1b5af,0xf9faff]
crowd=[0xdad8d4,0xebe2c8,0xeac137,0xd54827,0xc73038,0x33474d,0x61858b,0x324d7d,0x4c70a5,0x345078,0x20212a,0x9caaa8,0x717466,0xf1e3d7]
glass=0x597584
logos=[('MERIDIAN',black,lime),('KESSEN',red,white),('ACUITY',white,0x234890),('TANDEM',0x184696,white),('FORMA',yellow,black),('VECTOR',black,white),('KAIYO',ivory,red),('NORTHSTAR',0x254a62,white)]
def grid(x0,x1,spacing):
    return seq(x0,x1,max(1,round((x1-x0)/spacing)))
def shade(color,intensity):return tone(color,clamp(intensity,.2,1.3))

TRAPS={
 'SZ':([(632,945),(1166,1299),(1493,1704),(2237,2473),(3012,3440),(5354,5403)],
       [(1004,1168),(1292,1441),(1712,2052),(2816,3004),(3695,4149),(4933,5242),(5413,5482)]),
 'FJ':([(659,861),(1450,1883),(2162,2608),(2779,2852),(3036,3199),(3618,3836)],
       [(1190,1365),(1871,2058),(2861,2989),(3296,3491)])
}

class Local:
    def __init__(self,origin,fwd):
        self.o=vec(origin)
        self.f=norm(Vector((fwd[0],fwd[1],0)))
        self.r=self.f.cross(Z)
        self.axes=(self.r,self.f,Z)
    def __call__(self,x=0,y=0,z=0):
        return self.o+self.r*float(x)+self.f*float(y)+Z*float(z)
    def box(self,m,x,y,z,w,l,h,c,shade=.23):
        m.box(self(x,y,z),(w,l,h),c,self.axes,shade)
    def beam(self,m,a,b,w,h,c):m.beam(self(*a),self(*b),w,h,c)
    def panel(self,m,x,y,z,side,width,height,title,bg,fg,italic=True):
        self.box(m,x,y,z,.106,width,height,bg,.08)
        m.label(title,self(x+side*.058,y,z),self.f*(width*.829*side),Z*(height*.59),fg,italic)
    def sign(self,m,x,y,z,width,height,title,bg,fg,italic=True):
        self.box(m,x,y,z,width,.156,height,bg,.06)
        m.label(title,self(x,y-.081,z),self.r*(width*.835),Z*(height*.599),fg,italic)
    def tube(self,m,a,b,r,c,n=8):m.cyl(self(*a),self(*b),r,c,n)

class Weekend(Circuit):
 def __init__(self,code):
    super().__init__(code)
    self.rng=Random(124321+(13 if self.tc else 0))
    self.name={'TC':'Tsukuba','LS':'Laguna','SZ':'Suzuka','FJ':'Fuji','BH':'Brands','MN':'Monza','SP':'Spa','RB':'Spielberg','IM':'Imola','YM':'Marina','TK':'Shiodome','PI':'Island','DY':'Speedway','NN':'Eifel','NG':'Eifel','NE':'Eifel'}[code]
    self.europe=code in ('BH','MN','SP','RB','IM','YM','TK','PI','DY','NN','NG','NE')
    self.east=self.europe or code in ('SZ','FJ')
    self.suzuka=code=='SZ'
    self.gridLine={'SZ':300,'FJ':307,'MN':309,'SP':124,'RB':121,'IM':218,'YM':115,'TK':82,'PI':88,'NN':104,'NG':260,'NE':260}.get(code,0)
    self.gridPitch={'SZ':8,'FJ':8.05,'MN':8,'SP':8,'RB':8,'IM':8,'YM':8,'TK':8,'PI':8,'DY':8.7,'NN':8,'NG':8,'NE':8}.get(code,8.7)
    self.i=0
    from pitgates import GATES
    self.gaps=GATES[code]
    self.ridge=[]
    self.footprints=[]
    self.positions=[]
    self.maps=[]
    if not self.tc and code not in ('YM','TK','PI','DY','NN','NG','NE'):
        for z in ([14,12] if self.europe else [15,13]):
            f=np.load(SRC/f'{code}{z}.npz')
            self.maps.append(RegularGridInterpolator((f['x'],f['x']),f['e'].T/(8 if self.europe else 1),bounds_error=False,fill_value=216))
 def part(self,name,surface='World',group='Facilities'):
    self.i+=1
    return Part(f'{self.i:04}  '+name,surface,group)
 def point(self,s,a=0,h=0):return Vector(self.pos(s,a,h))
 def frame(self,s,a=0,h=0,reverse=False):
    i=round(s)%self.n;f=self.t[i]
    return Local(self.point(s,a,h),f*(-1 if reverse else 1))
 def wall(self,s,sign):return float((self.left if sign<0 else self.right)[int(round(s))%self.n])*sign
 def stall(self,i):
    if self.east:return self.box+((i+1)//2)*(1 if i%2==0 else -1)*26
    if not self.tc:return self.box+([0,-24,25][i] if i<3 else -24*(i-1))
    return self.box+((i+1)//2)*(1 if i%2==0 else -1)*20.8
 def apron(self,s,stall=None):
    def ease(x):
        t=np.clip(x,0,1);return (3-2*t)*t*t
    lane=np.interp(s,self.s,self.pit,period=self.n)
    if self.tc:
        blend=ease((s+104)/34)*ease((111-s)/16)
        fast=lane+blend*(12.91+.23*ease((s-31)/52)-lane)
    else:fast=lane
    if stall is None:return fast
    t=np.clip((17.4-np.abs(s-stall))/16.5,0,1)
    return fast+((16.196 if self.tc else lane+self.pitSide*3.7)-fast)*t*t*t*(10+t*(-15+6*t))
 def sideAt(self,s):
    return -1 if self.code=='YM' and self.signed(s)>=420 else self.pitSide
 def gap(self,s,sign):return sign==self.sideAt(s) and any(i<self.signed(s)<j for i,j in self.gaps)
 def signed(self,s):return (s+self.n*.5)%self.n-self.n*.5
 def gravel(self,i,dir):
    i%=self.n
    if self.east:
        if self.europe:return abs(self.verges[i,int(dir>0)])<100
        a=TRAPS[self.code][int(dir>0)]
        return any(x<=i<y for x,y in a)
    if not self.tc:return abs(self.wall(i,dir))>16
    return (dir<0 and (1670<i<1898 or 168<i<302 or 1114<i<1275)) or (dir>0 and 568<i<690)
 def curbs(self,i,dir):
    k=self.k;n=self.n
    return k[i%n]*dir>.0075 or k[(i-22)%n]*dir<-.0115 or k[(i+20)%n]*dir<-.012
 def ground(self,pts):
    pts=np.asarray(pts);dist,idx=self.tree.query(pts)
    a=(np.sum((pts-self.p[idx])*self.r[idx],axis=1))
    edge=np.where(a<0,self.left[idx],self.right[idx])
    rim=np.maximum(edge+1,np.where((a*self.pitSide>0)&(np.abs(self.pit[idx])>3),np.abs(self.pit[idx])+6,0))
    if self.tc:
        hh=.86+.61*np.sin(pts[:,0]/46)+.39*np.cos(pts[:,1]/52)
        blend=np.clip((dist-rim)/18,0,1)
    else:
        near=self.maps[0](pts/self.scale)-229
        far=self.maps[1](pts/self.scale)-229
        m=np.clip((np.max(np.abs(pts),axis=1)-754)/154,0,1)
        hh=near+(far-near)*m
        blend=np.clip((dist-rim)/np.where(dist<70,24,42),0,1)
        blend=np.maximum(blend,np.clip((dist-53)/37,0,1))
    blend=blend*blend*(3-2*blend)
    road=self.e[idx]-self.bank[idx]*np.clip(a,-rim,rim)-.225
    h=road+(hh-road)*blend
    if self.tc:
        # flat Kanto plain, with a distant two-summit profile to the east
        radius=length(pts);az=np.arctan2(pts[:,1],pts[:,0])
        shape=89+41*np.sin(az*7)+26*np.cos(az*15)+16*np.cos(az*39)
        shape+=168*np.exp(-((az-.08)/.094)**2)+145*np.exp(-((az-.194)/.074)**2)
        h+=shape*np.clip((radius-1100)/2350,0,1)
    return h
 def terrain(self):
    # Nested irregular sampling keeps the paddock and near slopes detailed.
    rng=np.random.default_rng(1357)
    pts=[]
    limits=([560,1140,2050,3430,4750] if self.tc else [630,950,1700,2980,4950])
    prev=0
    spacing=[5.4,28,84,96,135] if self.tc else [5.6,11,25,49,91]
    if self.east:
        limits=[1240 if self.suzuka else 815,1450,2070,2960,4380]
        spacing=[8.4 if self.suzuka else 6.75,13,27,47,84]
        if self.europe:
            limits=[1270,1500,2010,2490];spacing=[8.3,14,21,47]
            if hasattr(self,'link'):
                for a in (-4.,0.,4.):pts.append(self.link[:,:2]+self.linkRight*a)
        # Add constrained samples between both retaining walls. A regular
        # terrain mesh cannot separate the two decks of a figure eight.
        for side in [-1,1]:
            for edge in [self.w+1.1,self.w+3.48,np.maximum(self.w+4.,(self.left if side<0 else self.right)-2.4)]:
                pts.append(self.p[::3]+self.r[::3]*side*edge[::3,None])
        pts.append(self.p[::2]+self.r[::2]*(self.pit[::2]+self.pitSide*5.)[:,None])
        if self.suzuka:
            grid0=np.mgrid[-42:42:1.84,-37:37:1.87].reshape(2,-1).T
            pts.append(self.p[2534]+grid0@np.stack([self.r[2534],self.t[2534]]))
    for end,delta in zip(limits,spacing):
        x=np.arange(-end,end+1,delta)
        g=np.stack(np.meshgrid(x,x),axis=-1).reshape(-1,2)
        if prev:g=g[np.max(abs(g),axis=1)>prev-1.1*delta]
        g=g+(rng.random(g.shape)-.5)*delta*.61
        pts.append(g)
        prev=end
    for edge in [-self.left,self.right,self.pit]:
        pts.append(self.p[::3]+self.r[::3]*edge[::3,None])
    pts.append(self.p[::4])
    pts=np.unique(np.vstack(pts).round(3),axis=0)
    h=self.ground(pts)
    dist,idx=self.tree.query(pts)
    # Depress the terrain hidden under the track to avoid coplanar pieces.
    h-=np.clip((self.w[idx]+2-dist)/3,0,1)*.8
    xyz=np.c_[pts,h]
    mesh=Delaunay(pts)
    # The height under a trunk must agree with the triangles exported to
    # Unity, even across the very steep bowl around the Corkscrew.
    from scipy.interpolate import LinearNDInterpolator
    self.triangleHeight=LinearNDInterpolator(mesh,h)
    tri=mesh.simplices
    m=self.part('Surrounding landscape','Field','Environment')
    col=np.ones((len(pts),4))
    if self.east:
        streaks=np.sin(pts[:,1]*.011+1.5*np.sin(pts[:,0]*.031))
        col[:,:3]=np.array([.946,.901,.686] if self.code=="PI" else [.807,.952,.744])
        col[:,:3]*=(.871+.071*streaks+rng.random(len(pts))*.109)[:,None]
    elif not self.tc:
        slope=np.array([np.sin(pts[:,1]*.018+np.cos(pts[:,0]*.012))]).T
        col[:,:3]=np.array([1,.965,.827])
        col[:,:3]*=(.907+slope*.066+rng.random(slope.shape)*.095)
    else:
        col[:,:3]=np.array([.888,1,.798])
        col[:,:3]*=(.87+rng.random((len(pts),1))*.126)
    if self.east:
        # Fade the local mesh under the heightfield rather than drawing
        # both out to 5 km with different atmospheric depth functions.
        radius=length(pts)
        xyz[:,2]-=np.clip((radius-1940.)/345.,0,1)**2*122.
        tri=tri[np.min(radius[tri],axis=1)<2375]
    m.v=xyz.tolist();m.uv=(pts/6).tolist();m.f=tri.tolist();m.c=(col*255).astype(int).tolist();m.bake()
    # Low farm plots and service tracks outside the circuit boundaries.
    if self.east:
        self.backroads()
        return
    m=self.part('Access roads','Paddock','Environment')
    lake=self.part('Retention ponds','Water','Environment')
    for item in self.data['objects']:
        p=np.array(item['points'])*self.scale
        if item['kind']=='natural' and item['type']=='water':
            if len(p)<4:continue
            h=np.median(self.ground(p))+.09
            lake.face([(*v,h) for v in p[:-1]],0x394f53,hint=Z)
        elif item['kind']=='highway':
            width=4 if item['type']=='raceway' else 2.6
            pts=[]
            for a,b in zip(p,p[1:]):
                for t in np.linspace(0,1,max(1,int(length(b-a)/5)),endpoint=False):pts.append(a+t*(b-a))
            pts=np.asarray(pts+[p[-1]])
            dist,index=self.tree.query(pts)
            h=self.ground(pts)
            for j in range(1,len(pts)):
                if min(dist[j],dist[j-1])<max(self.left[index[j]],self.right[index[j]],abs(self.pit[index[j]])+3)+width:continue
                p1=Vector((*pts[j-1],h[j-1]+.047));p2=Vector((*pts[j],h[j]+.047))
                if (p1-p2).length<.02:continue
                u=norm((p2-p1).cross(Z))*width
                m.face([p1-u,p1+u,p2+u,p2-u],0xbebbb6,hint=Z)
    m.bake();lake.bake()
 def stripe(self,m,start,end,off,width,col,h=.016,delta=2):
    ps=[]
    tex=[]
    for s in grid(start,end,delta):
        a=off(s) if callable(off) else off
        ps.append([self.point(s,a-width*.5,h),self.point(s,a+width*.5,h)])
        tex.append([(a+d*width*.5-self.line[round(s)%self.n],s%self.n if start<0 and end<=0 else s) for d in (-1,1)])
    m.grid(ps,col,lambda j,k:tex[j][k],hint=Z)
 def paving(self):
    # Arc-length coordinates flow continuously through the asphalt material.
    for start in range(0,self.n,160):
        end=min(self.n,start+160)
        road=self.part('Race surface','Asphalt','Course')
        paint=self.part('Thermoplastic','Mark','Course')
        grass=self.part('Runoff turf','Field','Course')
        sand=self.part('Gravel trap','Gravel','Course')
        kerb=self.part('Sawtooth kerbs','Kerb','Course')
        edge=self.part('Apron','Paddock','Course')
        yy=list(range(start,end+1))
        rows=[[self.point(i,sign*self.w[i%self.n]) for sign in (-1,1)] for i in yy]
        road.grid(rows,0xffffff,lambda j,k:((2*k-1)*self.w[yy[j]%self.n]-self.line[yy[j]%self.n],yy[j]),hint=Z)
        for sign in (-1,1):
            self.stripe(paint,start,end,lambda s:sign*(self.w[round(s)%self.n]-.156),.154,0xeeeae1,.015,1)
            for s in range(start,end):
                sec=s%self.n;sec1=(s+1)%self.n
                w=self.w[sec];w2=self.w[sec1]
                b=abs(self.wall(s,sign));b2=abs(self.wall(s+1,sign))
                iskerb=self.curbs(s,sign) and b-w>1.16
                ispit=self.gap(s,sign) or (sign==self.sideAt(s) and abs(self.pit[sec])>1)
                if self.code=='SP' and 337<=s<450:ispit=False
                if self.code=='YM' and 345<=s<704:ispit=False
                if ispit:iskerb=False
                def block(m,d1,d2,t1,t2,h1,h2,col):
                    a,bp,c,d=[self.point(si,sign*dist,h) for si,dist,h in ((s,d1,h1),(s,d2,h2),(s+1,t2,h2),(s+1,t1,h1))]
                    tex=[(sign*dist-self.line[si%self.n],si) for si,dist in ((s,d1),(s,d2),(s+1,t2),(s+1,t1))]
                    m.face([a,bp,c,d],col,tex,hint=Z)
                if iskerb:
                    # Carry the underlying surface under the complete kerb,
                    # including its join with the verge on a banked corner.
                    outer=min(w+2.53,b+.26);outer2=min(w2+2.53,b2+.26)
                    block(edge,w,outer,w2,outer2,-.006,-.032,0xaea9a1)
                    col=(0xcf3727 if self.tc else 0xcc2b25) if s//2%2==0 else 0xe6e4da
                    if self.code=='PI':col=0x3c92bf if s//2%2==0 else 0xefece5
                    if self.code=='SP':col=0xc92921 if s//2%2==0 else 0xf4bf28
                    for a0,a1,h0,h1 in [(0,.14,.002,.041),(.14,.97,.041,.047),(.97,1.13,.047,.002)]:
                        block(kerb,w+a0,w+a1,w2+a0,w2+a1,h0,h1,shade(col,.978 if s%2 else 1))
                    w+=1.13;w2+=1.13
                    if min(b-w,b2-w2)>1.58:
                        block(kerb,w,w+1.35,w2,w2+1.35,.004,.004,0x289588 if self.code=="PI" else 0x19a7bc if self.code=="YM" else 0x277454 if self.east else 0x417d68 if self.tc else (0x487d9e if not (2430<s<2573) else 0xe7b32b))
                        w+=1.35;w2+=1.35
                kind=edge if ispit or b-w<1.23 else sand if self.gravel(s,sign) else grass
                if self.east:
                    self.runoff(block,kind,w,w2,b,b2,s,sign,edge,grass,kerb)
                else:
                    block(kind,w,b+.294,w2,b2+.294,0,-.012,0xf2f2ef)
        for o in (road,paint,grass,sand,kerb,edge):o.bake()
    self.pitLane()
 def pitLane(self):
    surf=self.part('Fast and service lanes','Paddock','Pit lane')
    mark=self.part('Pit markings','Mark','Pit lane')
    side=self.pitSide
    fast=np.abs(self.apron(np.arange(self.entry-2,self.exit+3)))
    for s in range(self.entry-2,self.exit+2):
        if hasattr(self,'link') and self.linkStart<=s<self.linkEnd:continue
        side=self.sideAt(s)
        def limit(i):
            i0=i%self.n
            a=abs(self.pit[i0]);w=abs(self.wall(i,side))
            half=3.1 if self.tc else 4.17
            outer=max(w+1.7,a+half)
            if self.tc and -67<i<121:outer=max(outer,19.4)
            if self.code=='LS' and -269<i<82:outer=max(outer,36.9)
            if self.suzuka and -41<i<338:outer=max(outer,25.75)
            if self.code=='FJ' and -46<i<436:outer=max(outer,25.37 if i<=311 else 34.24)
            if self.europe and self.stall(7)-16<i<self.stall(6)+16:outer=max(outer,a+7.67)
            return w,outer
        w,a=limit(s);w2,b=limit(s+1)
        surf.face([self.point(s,side*w,-.014),self.point(s,side*a,-.016),self.point(s+1,side*b,-.016),self.point(s+1,side*w2,-.014)],0xfcfaf5,hint=Z)
        lane,lane2=fast[s-self.entry+2:s-self.entry+4]
        if lane>.01:
            for k in [1,-1]:
                l0=lane+k*(1.38 if self.tc else 1.94);l1=lane2+k*(1.38 if self.tc else 1.94)
                if l0<self.w[s%self.n]+.26 and k==-1:continue
                col=0xf4f2de if k==-1 else 0xffc334
                if self.code=="PI" and -337<s<32:
                    if k==1 and s%4>=2:continue
                    col=0xf4f2de if k==1 else 0xffc334
                self.stripe(mark,s,s+1,lambda i:side*(l1 if i>s else l0),.133,col,.017)
    if hasattr(self,'link'):self.pitShortcut(surf,mark)
    for slot in range(8):
        d0=self.stall(slot)
        d=self.apron(d0,d0)
        for k in (-1,1):
            self.stripe(mark,d0-3.19,d0+3.19,d+1.53*k,.12,white,.021)
            self.stripe(mark,d0+3.16*k-.063,d0+3.16*k+.063,d,3.16,white,.021)
        self.stripe(mark,d0+1.31,d0+1.55,d,2.76,yellow,.02)
        axes=self.frame(d0)
        mark.label('%02d'%(slot+1),self.point(d0-4.97,d,.023),axes.r*1.45,axes.f*1.69,ivory)
        for x in [-1,1]:
            for s in [d0-2.21,d0+2.21]:
                self.stripe(mark,s-.286,s+.286,d+x*1.146,.11,yellow,.022)
    side=self.pitSide
    from pitmarkers import cones
    for s,margin,drop in cones(self.code,self.entry):
        p=self.point(s,side*(self.w[round(s)%self.n]+margin),drop)
        for j,col in enumerate([orange,white,orange]):mark.cyl(p+Z*(.137*j),p+Z*(.137*(j+1)),.156-j*.036,col,8,.121-j*.036)
    surf.bake();mark.bake()
 def grids(self):
    mark=self.part('Starting grid','Mark','Course')
    w=self.w[0]-.14
    for i in range(3):
        for k in range(35):
            t=.41*i-.51
            a=(k-17)*2*w/35
            self.stripe(mark,t,t+.41,a,2*w/35,0xf6f4e9 if (k+i)%2 else 0x303235,.019)
    if self.gridLine:
        self.stripe(mark,self.gridLine-.18,self.gridLine+.18,0,self.w[self.gridLine]*2-.12,ivory,.018)
    for i in range(20 if self.code=='BH' else 34 if self.east else 19):
        a=(1 if i%2 else -1)*2.25;s=self.gridLine-7-i*self.gridPitch
        self.stripe(mark,s+2.2,s+2.32,a,2.92,ivory,.019)
        self.stripe(mark,s+1.27,s+1.39,a,1.78,yellow,.02)
        for side in (-1,1):self.stripe(mark,s-2.5,s+2.2,a+side*1.39,.085,ivory,.018)
        pos=self.point(s+.45,a+2.04*(1 if a>0 else -1),.021)
        l=self.frame(s)
        mark.label(str(i+1).zfill(2),pos,l.r*.496,l.f*.965+Z*float(self.gradient[round(s)%self.n]),ivory)
    mark.bake()
 def barriers(self):
    # Every collision rail and service opening uses the same signed offset as
    # the simulation. Geometric corrugations are visible from bumper height.
    for start in range(0,self.n,184):
        end=min(self.n,start+184)
        rail=self.part('Armco and walls','World','Course')
        wall=self.part('Cast concrete','Concrete','Course')
        fence=self.part('Catch fencing','Mesh','Course')
        trim=self.part('Impact absorbers','Safety','Course')
        for side in [-1,1]:
            for i in range(start,end,2):
                j=min(i+2,end)
                if self.gap((i+j)*.5,side):continue
                s=self.signed(i)
                pit=side==self.pitSide and self.entry+44<s<self.exit-42
                straight=(-133<s<156 if self.tc else -290<s<275)
                concrete=straight or pit or not self.tc
                protected=not pit and ((self.tc and side<0 and (174<i<313 or 788<i<933 or 1164<i<1263 or 1685<i<1954)) or (self.tc and side>0 and (394<i<693 or 917<i<1095)) or (not self.tc and ((abs(self.wall(i,side))>23 and i<3200) or 2422<i<2522)))
                full=not pit and (self.tc or straight or 352<i<598 or 984<i<1315 or 2350<i<2650 or i%945<355)
                if self.east:
                    straight=-186<s<(451 if self.suzuka else 483)
                    concrete=straight or pit or (not self.suzuka and side<0 and (527<i<1260 or 2190<i<2790)) or (self.suzuka and (2500<i<2570 or 4860<i<4950))
                    protected=not pit and self.gravel(i,side) and abs(self.wall(i,side))>16 and not (self.code=='FJ' and 2640<i<3020)
                    full=not pit and (straight or protected or (not self.suzuka and 480<i<2190) or (self.suzuka and (461<i<2079 or 4876<i<5750 or 2691<i<3231)) or i%742<262)
                if self.europe:
                    straight=self.entry+96<s<self.exit-89
                    concrete=straight or pit or self.code=='SP' and (752<i<1510 or 6600<i)
                    full=not pit and (straight or protected or (i*3)%457<241)
                if self.code=='PI':
                    straight=-391<s<190
                    full=not pit and not (222<s<862 or 971<s<1777 or 2050<s<2350) and (straight or protected or i%735<186)
                if self.code=='YM':
                    pit=side>0 and -128<s<342 or side<0 and 454<s<710
                    straight=-162<s<370
                    concrete=True
                    protected=False
                    full=not pit and not (side<0 and 327<i<462) and not (side>0 and 4431<i<4665)
                p=self.point(i,self.wall(i,side));q=self.point(j,self.wall(j,side))
                axis=q-p;u=norm(axis.cross(Z))*side
                def vtx(v,a,h):return v+u*a+Z*h
                if concrete:
                    height=1.06 if not pit else .962
                    pr=[(.02,-.25),(.02,.16),(.123,.386),(.15,height-.045),(.18,height),(.498,height),(.52,.943),(.57,-.36)]
                    wall.grid([[vtx(v,a,h) for a,h in pr] for v in [p,q]],lambda b,k:shade(0xc6c4b9,[.36,.68,.81,.956,1,1,.82,.54][k]),lambda b,k:((j if b else i)+side*6.324,pr[k][1]),hint=-u)
                    if i%6==0:
                        rail.beam(p+u*.112+Z*.33,p+u*.146+Z*.96,.012,.009,0x77766d,u)
                    if self.tc and not pit:
                        col=(0xf8f7ee,0x1867a0,0xf4c928,0x17619b)[(i//8)%4]
                        wall.face([vtx(p,.107,.335),vtx(q,.107,.335),vtx(q,.139,.935),vtx(p,.139,.935)],col,[(i,.335),(j,.335),(j,.935),(i,.935)],hint=-u)
                else:
                    for h in [.29,.601]:
                        pr=[(.088,h-.158),(.021,h-.11),(.02,h-.026),(.08,h+.012),(.056,h+.05),(.012,h+.093),(.013,h+.136),(.089,h+.16)]
                        rail.grid([[vtx(v,a,z) for a,z in pr] for v in (p,q)],lambda b,k:shade(steel,[.54,.77,.83,1,.65,.7,.93,1][k]),hint=-u)
                    rail.beam(p+u*.158-Z*.31,p+u*.158+Z*.78,.134,.141,grey,u)
                    height=.78
                if protected:
                    c=([0x285994,0xf1efd5,0x295a91,0xf1ba29] if self.tc else [0x24303a,0x26313b,0x1a2129,0x1d2530])[(i//8)%4]
                    if self.east:
                        palette=([0x328856,0xf0efe0,0xbc2b27] if self.suzuka else [0x415262,0x425261,0x384857,0x374552])
                        if self.europe:palette={'PI':[0xfaf5e9,0xdce1d8,0x3b83a5,0xf3f0e8],'IM':[0x0e754b,0xf0efe8,0xc3252b,0x34755b],'RB':[0xcd1931,0xf0ece6,0xc31a26,0xf2f2ed],'SP':[0xbc211f,0xf0b925],'BH':[0x292e34,0x202528,0xb82d26,0xe6e0d2],'MN':[0x167048,0x286f4b,0x236749,0x246a3f]}[self.code]
                        c=palette[(i//8)%len(palette)]
                    a=p-u*.113;b=q-u*.113
                    trim.beam(a+Z*.478,b+Z*.478,.518,.992,c)
                    trim.beam(a+Z*.986,b+Z*.986,.538,.058,tone(c,1.17))
                    for k in (.12,.38,.65,.91):
                        pos=a.lerp(b,k)+Z*1.03
                        trim.lathe(pos,Z,[(-.083,.235),(-.014,.241),(.0,.214),(0,.128),(-.055,.128)],black,10)
                if not full:continue
                hook=3.54 if straight else 2.91 if self.tc else 3.94
                shift=.627 if protected else .47
                i0=vtx(p,shift,height-.167);i1=vtx(q,shift,height-.167)
                t0=vtx(p,shift,hook);t1=vtx(q,shift,hook)
                a0=vtx(p,shift-.524,hook+.64);a1=vtx(q,shift-.524,hook+.64)
                width=axis.length
                fence.face([i0,i1,t1,t0],0x788084,[(0,0),(width,0),(width,hook-height+.167),(0,hook-height+.167)])
                fence.face([t0,t1,a1,a0],0x727b83,[(0,0),(width,0),(width,.8),(0,.8)])
                rail.beam(t0,t1,.036,.034,slate)
                rail.beam(a0,a1,.032,.032,grey)
                if i%4==0:
                    rail.beam(i0-Z*.285,t0,.082,.083,slate,u)
                    rail.beam(t0,a0,.082,.078,slate,u)
                    if i%16==0 and i+4<end:
                        ext=self.point(i+4,self.wall(i+4,side),hook)+u*shift
                        rail.beam(i0,ext,.051,.053,slate)
        for ob in rail,wall,trim,fence:ob.bake()
 def signage(self):
    m=self.part('Braking boards','World','Race control')
    corners=([(196,1),(582,-1),(794,1),(1163,1),(1713,1)] if self.tc else [(418,-1),(742,1),(1017,1),(1492,-1),(1916,-1),(2440,-1),(2731,-1),(2961,1),(3254,-1)])
    for ix,(corner,direction) in enumerate(corners):
        for n in range(1,4 if self.tc else 5):
            s=corner-n*(50 if self.tc else 30.48)
            if self.tc and ix in (2,3) and n==3:continue
            side=-direction
            off=(self.w[int(s)%self.n]+1.4)*side
            if self.gap(s,side) or abs(self.pit[int(s)%self.n])>3 and side==self.pitSide:side*=-1;off*=-1
            f=self.frame(s,off)
            h=1.13 if self.tc else .74
            title=str(n*50) if self.tc else str(n)
            f.box(m,0,0,h*.47,.076,.1,h+.232,grey)
            f.sign(m,0,0,h,1.36 if self.tc else .88,.844,title,white,0x171e22,False)
            f.box(m,0,-.084,h-.348,1.334 if self.tc else .876,.008,.093,red if n==1 else blue)
        # Entry boards, warnings and marshal location boards
        if not self.tc:
            turn=[2,3,4,5,6,8,9,10,11][ix]
            s=corner-8;d=self.wall(s,-direction)
            f=self.frame(s,d+direction*.43)
            f.box(m,0,0,1.85,.081,.081,2.62,grey)
            f.sign(m,0,0,2.63,2.01,.91,'TURN '+str(turn),black,white)
    m.bake()
    # Sponsors are original graphics for this game.
    for section,(start,end,side) in enumerate(([(61,158,-1),(224,286,-1),(596,682,1),(795,881,-1),(1070,1150,-1),(1188,1260,-1),(1370,1532,1),(1512,1694,-1),(1735,1934,-1),(1952,2012,-1)] if self.tc else [(20,157,1),(438,562,1),(720,808,-1),(1030,1125,-1),(1460,1586,1),(1820,1980,1),(2180,2359,1),(2520,2560,-1),(2710,2790,1),(3000,3060,-1),(3248,3299,1),(3340,3461,1)])):
        m=self.part('Circuit advertising','World','Trackside')
        for j,s in enumerate(range(start,end,12)):
            if self.gap(s,side):continue
            x=self.wall(s,side)
            p=self.point(s-5,self.wall(s-5,side));q=self.point(s+5,self.wall(s+5,side))
            width=min(13.3,(q-p).length*1.16)
            l=Local((p+q)*.5,q-p)
            name,bg,fg=logos[(section+j//3)%len(logos)]
            h=1.27 if section%3 else 1.96
            l.panel(m,-.276*side,0,1.27+h*.5,-side,width,h,name,bg,fg)
            for k in [-1,1]:l.box(m,side*.05,k*width*.373,1.414,.116,.095,2.89,slate)
        m.bake()
 def bridge(self,s,title,bg,fg,height=6.55,depth=3.6,finish=False,openframe=False):
    m=self.part('Start bridge' if finish else 'Pedestrian bridge','World','Trackside')
    l=self.frame(s)
    left=-abs(self.wall(s,-1))-1.06;right=abs(self.wall(s,1))+1.07
    if finish:
        if self.east:right=abs(self.wall(s,1))+.24
        elif self.tc:right=19.52
        else:left=-28
    mid=(right+left)*.5;w=right-left;z=height
    for x in (left,right):
        base=l(x,0,0);t=l(x,0,z)
        if not openframe:
            l.box(m,x,0,z*.5,.892,depth*.81,z+1.1,0xb2afa4)
            l.box(m,x,0,z-.46,1.38,depth+.14,.523,0x878884)
            d=1 if x>0 else -1
            for j in range(21):
                l.box(m,x+d*2.3,-.38*j,z-.21-j*.307,3.4,.491,.308,steel)
            for a in [1.01,3.65]:
                l.beam(m,(x+a*d,0,z+1.23),(x+a*d,-8.13,.73),.088,.072,grey)
        else:
            for j in [-.6,.6]:
                l.box(m,x,j,z*.5,.24,.238,z+1.5,steel)
                for k in range(6):l.beam(m,(x,j,k*1.18),(x,-j,k*1.18+1.18),.063,.062,white)
    if openframe:
        for dz in [0,.866,1.696]:
            for y in [-.6,.6]:l.box(m,mid,y,z+dz,w,.132,.132,steel)
        for x in np.arange(left,right-1,1.78):
            l.beam(m,(x,.49,z),(x+1.78,.49,z+1.68),.086,.092,white)
            l.beam(m,(x,-.49,z+1.68),(x+1.78,-.49,z),.086,.092,white)
    else:
        l.box(m,mid,0,z,w+1,depth,.529,0x949188)
        l.box(m,mid,0,z+1.21,w+.36,depth-.192,2.04,0x303941)
        l.box(m,mid,0,z+2.47,w+1.46,depth+.87,.23,ivory)
        for k in seq(left,right,round(w/1.65)):
            l.box(m,k,-depth*.49,z+1.3,.115,.111,2.296,0x505561)
    signH=1.83 if openframe else 2.46
    y=-depth*.5-.14
    l.box(m,mid,y,z+.926,w+.31,.194,signH,bg)
    signX=0 if finish else mid
    size=min(w*.808,len(title)*1.28)
    m.label(title,l(signX,y-.104,z+.926),l.r*size,Z*signH*.57,fg,True)
    l.box(m,mid,y-.103,z+.926-signH*.46,w+.268,.013,.103,red if bg!=red else white)
    if finish:
        for x in [left+2.508,right-2.56]:
            for ix in range(6):
                for iy in range(3):
                    if (ix+iy)%2==0:l.box(m,x+.39*(ix-3),y-.111,z+.976+.39*(iy-1),.391,.014,.391,fg)
        l.box(m,0,-.533,z-.536,5.3,1.05,.914,black)
        for x in seq(-2.217,2.217,4):
            for dz in [-.204,.204]:l.tube(m,(x,-1.08,z-.55+dz),(x,-1.18,z-.55+dz),.179,0x430e0e,14)
    m.bake()
 def tyreArch(self):
    l=self.frame(874);m=self.part('Rubber arch','World','Trackside')
    def point(a,d,y):return l(cos(a)*d,y,sin(a)*d+.25)
    ring=seq(0,pi,54)
    rows=[]
    for a in ring:
        rows.append([point(a,q,y) for q,y in [(9.3,-1.2),(9.5,-1.54),(11.23,-1.54),(11.57,-1.32),(11.77,-.99),(11.77,.998),(11.58,1.33),(11.23,1.54),(9.5,1.54),(9.3,1.21),(9.3,-1.2)]])
    m.grid(rows,0x242628,flip=True)
    for a in ring:
        m.beam(point(a,11.786,-1.18),point(a+.021,11.78,1.1),.072,.151,black)
    for j,ch in enumerate('MERIDIAN'):
        a=pi*.5+(3.5-j)*.124
        tangent=l.r*sin(a)-Z*cos(a);rad=l.r*cos(a)+Z*sin(a)
        m.label(ch,point(a,10.39,-1.559),tangent*1.017,rad*1.154,0xf4f2e6,True)
    for a in (.57,pi-.57):
        m.beam(point(a-.142,10.431,-1.55),point(a+.142,10.431,-1.55),.563,.042,yellow,l.f)
    m.bake()
