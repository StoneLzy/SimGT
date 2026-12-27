"""Landscape for the two GP weekends. Metric GSI elevation fields, OSM
land cover and independently authored bridge. Blender XY is east/north.
出典：国土地理院。地理院タイル（標高タイル）を加工して作成。
"""
from surroundings import *
from scipy.interpolate import LinearNDInterpolator
from scipy.ndimage import gaussian_filter
from shapely.geometry import LineString

def ramp(x):
    a=np.clip(x,0.,1.)
    return a*a*(3.-2.*a)

class Island(Event):
 def __init__(self,code):
    super().__init__(code)
    self.datum=16 if self.suzuka else 543
    self.mainBuilt=set()
    # The area around the foot of the lower passage needs a local nearest
    # point query. The other branch is six metres above this terrain.
    if self.suzuka:self.lowTree=cKDTree(self.p[2440:2640])
 def ground(self,pts):
    pts=np.asarray(pts)
    dist,idx=self.tree.query(pts)
    along=np.sum((pts-self.p[idx])*self.r[idx],axis=1)
    edge=np.where(along<0,self.left[idx],self.right[idx])
    rim=np.maximum(edge+1,np.where((along>0)&(self.pit[idx]>3),self.pit[idx]+6,0))
    near=self.maps[0](pts/self.scale)-self.datum
    far=self.maps[1](pts/self.scale)-self.datum
    m=ramp((np.max(np.abs(pts),axis=1)-1143)/133)
    raw=near+(far-near)*m
    # Maintain the surveyed height of each verge before transitioning
    # into the ungraded earth. A hard ramp creates ugly vertical cliffs.
    blend=ramp((dist-rim)/np.clip(rim*.76,16,46))
    road=self.e[idx]-self.bank[idx]*np.clip(along,-rim,rim)-.238
    h=road+(raw-road)*blend
    if self.suzuka:
        inside=length(pts-self.p[2534])<90.
        here=pts[inside]
        ld,li=self.lowTree.query(here);li+=2440
        dy=li-2534
        dx=np.sum((here-self.p[li])*self.r[li],axis=1)
        floor=self.e[li]-self.bank[li]*np.clip(dx,-11,11)-.275
        tunnel=ramp((np.maximum(13,24-np.abs(dy)*.08)-np.abs(dx))/9)
        shoulder=ramp((83-np.abs(dy))/17)
        # Keep the ground below both paved surfaces. Walls close the gap
        # to the bridge above. Only the lower road bears soil underneath.
        h[inside]=np.minimum(h[inside],floor+np.maximum(0,1-tunnel*shoulder)*12.5)
        h[inside]=np.minimum(h[inside],floor+np.clip((np.abs(dx)-12)*.725,0,10)+12*(1-shoulder))
    return h
 def runoff(self,block,kind,a,a1,b,b1,s,sign,edge,grass,kerb):
    room=min(b-a,b1-a1)
    if room>5 and kind.surface=='Gravel':
        # A strip of short turf, or the wide paved brakes-and-escape
        # area at Fuji, sits in front of the aggregate.
        band=min(room*.49,2.41 if self.suzuka else 11.67)
        col=0xeef2e9 if self.suzuka else 0xc0c0bb
        block(grass if self.suzuka else edge,a,a+band,a1,a1+band,0,-.007,col)
        if not self.suzuka:
            for k in range(3):
                x=band*(.18+k*.199);w=band*.132
                block(kerb,a+x,a+x+w,a1+x,a1+x+w,.003,.003,[0x235d88,0x9cacb8,0x1c4c71][k])
        a+=band;a1+=band
    # Wide gravel traps follow the banking. Split radial spans before
    # triangulation to keep the inner edge in contact with the kerb.
    n=max(1,int(max(b-a,b1-a1)/7.55+.5))
    for j in range(n):
        i=j/n;k=(j+1)/n
        block(kind,mix(a,b+.294,i),mix(a,b+.294,k),mix(a1,b1+.294,i),mix(a1,b1+.294,k),
              -.007-i*.021,-.007-k*.021,0xf3f2e9)
 def backroads(self):
    m=self.part('Access roads','Paddock','Environment')
    water=self.part('Retention ponds','Water','Environment')
    arm=self.part('Karting perimeter','World','Environment')
    for item in self.data['objects']:
        if self.code=='MN' and item['id'] in (19982933,725687995,725687994,34404729,34404730):continue
        p=np.array(item['points'])*self.scale
        what=item['type']
        if what=='water' and len(p)>3:
            h=np.median(self.triangleHeight(p))+.067
            water.face([(*v,h) for v in p[:-1]],0x345553,hint=Z)
            continue
        if item['kind']!='highway' or what in ('steps','footway','path'):continue
        kart=what=='raceway'
        width=4.65 if kart else 2.32 if what=='service' else 1.27 if what=='track' else 3.89
        ds=np.r_[0,np.cumsum(length(np.diff(p,axis=0)))]
        if ds[-1]<3:continue
        arc=np.linspace(0,ds[-1],int(ds[-1]/(3.7 if kart else 6.5))+2)
        xy=np.array([np.interp(arc,ds,v) for v in p.T]).T
        dist,idx=self.tree.query(xy)
        across=np.sum((xy-self.p[idx])*self.r[idx],axis=1)
        limit=np.where(across<0,np.maximum(self.left[idx],-self.pit[idx]+4.19),np.maximum(self.right[idx],self.pit[idx]+4.19))
        okay=dist>limit+width+.7
        if not okay.any():continue
        t=np.gradient(xy,axis=0);t/=np.maximum(.001,length(t)[:,None])
        right=np.c_[t[:,1],-t[:,0]]
        sides=xy[:,None]+width*np.array([-1.,1.])[None,:,None]*right[:,None]
        z=self.triangleHeight(sides.reshape(-1,2)).reshape(len(xy),2)
        good=okay[:-1]&okay[1:]&np.isfinite(z[:-1]+z[1:]).all(axis=1)
        for i in np.nonzero(good)[0]:
            face=[Vector((*sides[k,j],z[k,j]+.061)) for k,j in [(i,0),(i,1),(i+1,1),(i+1,0)]]
            m.face(face,0xbfbfb8 if kart else 0xbabab1,[(s*width,arc[k]) for s,k in [(-1,i),(1,i),(1,i+1),(-1,i+1)]],hint=Z)
            if kart and dist[i]<380 and i%6<4:
                x=0 if i%18<9 else 1
                arm.beam(face[x]+Z*.263,face[3-x]+Z*.263,.55,.543,0xcd362d if (i//2)%2 else ivory)
    m.bake();water.bake();arm.bake()
 def crossover(self):
    """Skew bridge on the approach to 130R, modelled as two independent
    road meshes. The abutments are parallel to the lower road. The steel
    beams and girders follow the upper road and meet them obliquely."""
    steelwork=self.part('Overpass • girders','World','West overpass')
    masonry=self.part('Overpass • abutments','Concrete','West overpass')
    mesh=self.part('Overpass • debris screens','Mesh','West overpass')
    sign=self.part('Overpass • fascia','World','West overpass')
    blueGrey=0x668285
    l=self.frame(2534)
    for side in [-1,1]:
        x=11.75*side
        # Staggered retaining slabs follow the terrain beyond both portals.
        for j in range(-8,9):
            h=5.793-max(0,abs(j)-4)*1.12
            y=j*4.13
            l.box(masonry,x,y,h*.5-.65,1.16,4.14,h+1.2,0xb7b9b5,.32)
            l.box(steelwork,x-side*.585,y+2.04,h*.51,.029,.041,h+.47,0x727672)
            l.box(masonry,x,y,h-.093,1.396,4.129,.224,0xbab4a7)
            for k in (1.15,2.73,4.53):
                if k>h-.1:continue
                l.tube(steelwork,(x-side*.572,y,k),(x-side*.59,y,k),.064,0x565c5c,7)
        for y in [-18,18]:
            l.tube(steelwork,(x-.663*side,y,.04),(x-.663*side,y,5.25),.098,0x777a75)
    # An offset skirt closes the outside half metre below the upper rails.
    for s in range(4882,4948):
        e=s+1
        lo=self.wall(s,-1)-.69;hi=self.wall(s,1)+.69
        lo1=self.wall(e,-1)-.69;hi1=self.wall(e,1)+.69
        ends=[self.point(s,lo,-.33),self.point(s,hi,-.33),self.point(e,hi1,-.33),self.point(e,lo1,-.33)]
        masonry.face(ends,0x989c99,[(s,lo),(s,hi),(e,hi1),(e,lo1)],hint=-Z)
        for side in [-1,1]:
            d=self.wall(s,side)+side*.69;d1=self.wall(e,side)+side*.69
            p=self.point(s,d);q=self.point(e,d1)
            lat=norm((q-p).cross(Z))*side
            masonry.face([p-Z*.38,q-Z*.38,q+Z*.074,p+Z*.074],0xc3c3ba,[(s,0),(e,0),(e,.45),(s,.45)],hint=lat)
            steelwork.beam(p-Z*.725,q-Z*.725,.208,.829,blueGrey)
            steelwork.beam(p-Z*1.102,q-Z*1.102,.442,.058,0x688185)
            if s%2==0:steelwork.beam(p-Z*1.096,p-Z*.312,.428,.071,blueGrey,lat)
            steelwork.beam(p+Z*.066,q+Z*.066,.408,.142,0xbebab5)
            if s%4==0:steelwork.beam(p,p+Z*2.87,.092,.092,0x707777,lat)
            mesh.face([p,q,q+Z*2.91,p+Z*2.91],0x7b8080,[(0,0),(1,0),(1,2.91),(0,2.91)])
    for a in np.arange(-10.5,11.7,1.84):
        for j in range(4891,4939,4):
            p=self.point(j,a,-.382)
            q=self.point(j+4,a,-.382)
            steelwork.beam(p-Z*.334,q-Z*.334,.112,.705,0x4a656a)
            steelwork.beam(p-Z*.698,q-Z*.698,.456,.077,0x637b7b)
            steelwork.beam(p-Z*.04,q-Z*.04,.424,.086,0x485962)
            steelwork.beam(p-Z*.09,p-Z*.688,.432,.046,0x607173,X)
            if a<9:
                for dt in (0,1):
                    steelwork.beam(p-Z*(.126+.46*dt),self.point(j,a+1.84,-.964+.46*dt),.056,.064,0x4f6d74)
    for side in [-1,1]:
        # Follow the widening runoff at *each* end of each panel. Using a
        # single nominal rail offset hid half the name behind the parapet.
        for j,s in enumerate((4899,4915,4931)):
            edge=[self.point(i,self.wall(i,side)+side*1.013) for i in range(s-8,s+9)]
            frame=Local((edge[0]+edge[-1])*.5,edge[-1]-edge[0])
            bias=max((q-frame.o).dot(frame.r)*side for q in edge)
            frame.o+=frame.r*(side*bias)
            span=(edge[-1]-edge[0]).dot(frame.f)-.062
            col=0x194973 if j==1 else 0x2d5c72
            frame.panel(sign,0,0,.488,side,span,1.863,'SUZUKA  CIRCUIT' if j==1 else 'MERIDIAN',col,ivory)
            frame.box(sign,side*.073,0,-.365,.058,span,.092,0x52afae)
            for k in [-7,-2,2,7]:
                p=edge[k+8]-Z*.247
                q=frame(0,(p-frame.o).dot(frame.f),-.247)
                steelwork.beam(p-frame.r*side*.42,q,.084,.081,blueGrey)
    for ob in [steelwork,masonry,mesh,sign]:ob.bake()
 def ranges(self):
    # Keep real azimuth, angular height and relative parallax. A custom
    # vertex pass compresses only the final depth, beyond the local terrain.
    data=np.load(SRC/(self.code+('10' if self.suzuka or self.europe else '11')+'.npz'))
    x=data['x']
    dem=RegularGridInterpolator((x,x),data['e'].T/(8. if self.europe else 1),bounds_error=False,fill_value=self.datum)
    # Use finer azimuthal samples around the flanks of Mount Fuji.
    angles=np.arange(768)*2*pi/768
    if not self.suzuka and not self.europe:angles=np.unique(np.r_[angles,np.arange(pi-.455,pi+.555,.00243)])
    radius=np.r_[np.arange(1672.,4570.,37.),np.geomspace(4580,25200 if self.suzuka else 29800,47)]
    if not self.suzuka and not self.europe:radius=np.unique(np.r_[radius,np.arange(14350,21200,141)])
    v=np.stack((np.cos(angles),np.sin(angles)),axis=1)
    xy=radius[:,None,None]*v
    flat=xy.reshape(-1,2)
    z=dem(flat).reshape(len(radius),-1)
    if not self.suzuka and not self.europe:
        peak=np.load(SRC/'FJPeak.npz')
        topo=RegularGridInterpolator((peak['x'],peak['x']),peak['e'].T,bounds_error=False,fill_value=0)
        uv=flat-peak['center']
        mix=ramp((8680.-np.max(abs(uv),axis=1))/1000.).reshape(z.shape)
        z+=mix*(topo(uv).reshape(z.shape)-z)
    local=self.maps[1](flat).reshape(z.shape)
    z=local+(z-local)*ramp((radius[:,None]-3030)/1800)
    z-=self.datum
    # Duplicate a short apron in the near field so no sky is visible at
    # the transition when seen from a raised grandstand camera.
    z-=39.*ramp((2020.-radius[:,None])/348.)
    # Forested flanks follow the surveyed terrain. Give the lower
    # ridgelines a crown layer; it falls away above the tree line.
    forest=np.random.default_rng(9861)
    canopy=(6.92+forest.normal(0,1.91,z.shape))
    z+=canopy*ramp((radius[:,None]-1870.)/350.)*ramp((9400.-radius[:,None])/4700.)
    nn=len(angles)
    it=np.arange((len(radius)-1)*nn)
    nxt=np.where((it+1)%nn==0,it+1-nn,it+1)
    tri=np.vstack((np.c_[it,it+nn,nxt],np.c_[nxt,it+nn,nxt+nn]))
    # Store physical vertices in Blender. Unity renders the same directions
    # on a varying depth shell to retain cockpit precision at the near plane.
    m=self.part('Distant ranges • actual elevation','Ranges','Environment')
    m.v=np.c_[flat,z.ravel()].tolist()
    m.f=tri.tolist()
    m.uv=(flat/800).tolist()
    m.c=np.full((len(flat),4),255).tolist()
    m.bake()
    print('Range vertices',len(flat),'summit ASL',round(self.datum+np.max(z),2),flush=True)
