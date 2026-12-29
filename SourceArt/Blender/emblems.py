"""Restore small fittings on the supplied vehicles (see Vehicles/Credits.json).
Use --public to omit all local-only adaptations from both outputs. The private
AMGGT3 casting retains its donor's CC BY-NC-SA 4.0 licence and attribution.

Rebuild with .work/py SourceArt/Blender/emblems.py after changing a source
body. Reads only the metre-scale Blender exports. Never mutates, scales or
resamples the donor images. Each headlamp retainer shares its actual lifting
bucket's pivot and the underlying lamp keeps its factory optical material.
"""
from geometry import *
import json
import shapely as sh
from shapely.geometry import Polygon,box
from mathutils.bvhtree import BVHTree
sys.path.insert(0,str(ROOT/'SourceArt'))
import detail

SILVER=0xc5c9ce
CHROME=0xadb2b8
RECESS=0x111419
NICKEL=0x69737c
BLACK=0x08090b
RUBBER=0x1d2024

def piece(name,p):
    return name.decode(),p[:,[0,2,1]].astype('f8')

def shape(m,form,at,c):
    """Triangulate each cap with constrained edges, preserving counters."""
    polys=sh.get_parts(sh.make_valid(form))
    for polygon in polys:
        if polygon.geom_type!='Polygon' or polygon.area<1e-10:continue
        triangles=sh.constrained_delaunay_triangles(polygon)
        for t in sh.get_parts(triangles):
            if t.area>1e-11:
                f=sh.orient_polygons(t)
                m.face([at(x,y) for x,y in list(f.exterior.coords)[:3]],c)

def relief(m,form,at,h=.0015,c=SILVER,base=0.,bevel=.00036):
    """Inset metallic face over a shadow edge with a shallow rolled bevel.
    at uses right and up in the observer's plane and positive depth outward.
    """
    shape(m,form,lambda u,v:at(u,v,h+base),c)
    for poly in sh.get_parts(sh.orient_polygons(form)):
        if poly.geom_type!='Polygon' or poly.area<1e-10:continue
        for path in [poly.exterior,*poly.interiors]:
            p=np.array(path.coords[:-1])
            edge=np.roll(p,-1,0)-p
            unit=edge[:,[1,0]]*[1,-1]/np.maximum(.0000001,np.linalg.norm(edge,axis=1)[:,None])
            direction=(np.roll(unit,1,0)+unit)*.5
            outside=direction/np.maximum(.39,(direction*direction).sum(1))[:,None]
            steps=[(1.,0.),(1.,.48),(.77,.778),(0.,1.)]
            rows=[[at(*q,h*z+base) for q in p+bevel*outside*b] for b,z in steps]
            m.grid(rows,lambda j,i: [RECESS,NICKEL,CHROME,c][j],loop=True)

def rounded(x,y,w,h,r):
    return box(x-w*.5+r,y-h*.5+r,x+w*.5-r,y+h*.5-r).buffer(r,quad_segs=6)

def oval_shape(x,z,w,h,n=48):
    return Polygon([(x+w*.5*cos(i*2*pi/n),z+h*.5*sin(i*2*pi/n)) for i in range(n)])

class Source:
    """Coordinates are in Blender space, preserving split UV vertices."""
    def __init__(self,key):
        self.key=key
        self.parts=[]
        for name,tag,pivot,v,f in detail.load(key):
            if name.startswith((b'OEM',b'Steering',b'Sweep',b'Wiper')):continue
            obj,p=piece(name,v['p'])
            self.parts.append((obj,tag.decode().split('@')[0],Vector((pivot[0],pivot[2],pivot[1])),
                p,f.reshape(-1,3)[:,[0,2,1]],v['uv']))
        self.body=Part(key,'Pressed','Emblems')
    def skin(self,name):
        return next(i for i in self.parts if i[0]==name)

def die(m,src,x0,x1,y0,y1,z0,z1,c=SILVER,bevel=.00036):
    """Use the stamped glyph boundaries on the source metalwork itself.
    The overlay rises less than two millimetres above the supplied letter."""
    _,_,base,p,f,_=src
    xyz=p[f]+np.array(base)
    lo,hi=xyz.min(1),xyz.max(1)
    mask=(lo[:,0]>x0)&(hi[:,0]<x1)&(lo[:,1]>y0)&(hi[:,1]<y1)&(lo[:,2]>z0)&(hi[:,2]<z1)
    face=xyz[mask]
    side=1 if y0>0 else -1
    assert len(face)
    normal=np.cross(face[:,1]-face[:,0],face[:,2]-face[:,0])
    face=face[normal[:,1]*side>np.linalg.norm(normal,axis=1)*.78]
    # Keep the projecting face, excluding the deeper returns of each stroke.
    # On the FC the sloping nose also curves away toward the outer wing.
    pts=np.unique(face.reshape(-1,3),axis=0)
    def terms(x,z):return np.array([x,z,x*x,x*z,z*z,1.])
    basis=np.array([terms(x,z) for x,y,z in pts])
    coeff=np.linalg.lstsq(basis,pts[:,1],rcond=None)[0]
    up=max(side*(pts[:,1]-basis@coeff))
    rings=sh.polygons(face[:,:,[0,2]]*[-side,1])
    silhouette=sh.union_all(rings[sh.area(rings)>1e-10],grid_size=2e-5)
    silhouette=silhouette.buffer(.00023,quad_segs=2).buffer(-.00022,quad_segs=2).simplify(.00012)
    def put(u,z,h):
        x=-u*side
        return Vector((x,terms(x,z)@coeff+side*(up+h-.00032),z))
    relief(m,silhouette,put,c=c,bevel=bevel)
    return silhouette

def toyota(source):
    # The original six die-cast front capitals are each only a few
    # triangles. Keep their exact widths, gaps, crosses and perspective.
    m=source.body
    die(m,source.skin('Shell Metal'),-.075,.075,2.030,2.038,.478,.517)
    # The white rear wordmark occupies only 81 x 12 texels of the shared
    # trim atlas (Trueno_15). Recut the six strokes at the same coordinates.
    # Die-space units match that source lettering, in reading order.
    t=sh.union_all([box(0,8.86,12,11.4),box(4.5,0,7.5,10)])
    o=oval_shape(0,5.7,13.1,11.4,36)-oval_shape(0,5.7,6.86,7.04,28)
    y=Polygon(((0,11.4),(3.45,11.4),(6.1,7.04),(8.75,11.4),(12.2,11.4),(7.58,4.83),
        (7.58,0),(4.64,0),(4.64,4.83)))
    a=Polygon(((0,0),(4.81,11.4),(8.27,11.4),(13.23,0),(9.8,0),(8.97,2.18),
        (4.12,2.18),(3.26,0)),[[(4.97,4.44),(8.12,4.44),(6.55,8.79)]])
    from shapely.affinity import scale,translate
    forms=[translate(form,xoff=offset) for form,offset in
        [(t,0),(o,19.06),(y,27.13),(o,46.69),(t,54.36),(a,67.65)]]
    raw=sh.union_all(forms)
    letters=scale(translate(raw,-40.44,-5.7),.001309,.001497,origin=(0,0))
    def at(u,v,h):
        z=.8016+v
        return Vector((u,-2.05846+v*.316+.006*u*u-h,z))
    shape(m,rounded(0,0,.1165,.0235,.003),lambda u,v:at(u,v,.00064),0x1b1b1b)
    relief(m,letters,at,.00117,0xc0c6cb,.00059,.00024)

def honda(m,at,w,d,backing):
    """Recessed H insignia measured from the artist's H and outer bezel."""
    rail=rounded(0,0,.999,1.,.166)-rounded(0,0,.912,.908,.121)
    left=np.array([[-.332,.361],[-.265,.364],[-.201,.198],[-.173,.133],[-.14,.102],
        [-.082,.084],[.0,.081],[.0,-.028],[-.089,-.029],[-.143,-.042],[-.171,-.085],
        [-.202,-.18],[-.246,-.373],[-.311,-.373]])
    glyph=sh.union_all([Polygon(left),Polygon(left*[-1,1])]).buffer(.01,quad_segs=2).buffer(-.01,quad_segs=2)
    from shapely.affinity import scale
    def scaled(poly):return scale(poly,w,d,origin=(0,0))
    if backing:
        relief(m,rounded(0,0,w+.004,d+.003,.011),at,.00064,backing,0,.00034)
    relief(m,scaled(rail),at,.00112,SILVER,.00064,.00025)
    relief(m,scaled(glyph),at,.0013,0xd5d7d8,.00064,.00032)

def nsx(source):
    # Original H covers 30 x 43 texels in NSX_0. Its metallic frame
    # stands proud of the continuous, red rear light moulding.
    def at(x,z,h):return Vector((x,-2.15505-.052*z+1.08*x*x-h,.7464+z))
    honda(source.body,at,.069,.058,0x241112)

def mr2(source):
    die(source.body,source.skin('Shell Metal'),-.063,.063,-2.023,-2.012,.681,.724,0xc6c8cd,.00029)

def savanna(source):
    die(source.body,source.skin('Shell Metal'),-.385,-.187,2.091,2.136,.529,.563,0xc2c7ce,.00032)

# Width and height come from the same stop datum as the dipped beam,
# not the projected bounds of a closed hood. A few old apertures have
# asymmetric side walls so the retainer follows their measured ellipse.
def bowl(m,at):
    # The Golf's grille crossed both original glass dishes and the KE70
    # used one flat rectangle over two round reflectors. Seat separate
    # shallow lens caps in front of the grille at the surveyed centres.
    angles=np.linspace(0,2*pi,48,endpoint=False)
    rings=[]
    for radius in (.36,.688,.876,.995):
        rings.append([at(cos(t)*radius,sin(t)*radius) for t in angles])
    m.grid(rings,0xffffff,loop=True)
    centre=at(0,0)
    for i,v in enumerate(rings[0]):
        m.face([centre,v,rings[0][i-1]])

def bucket(source):
    from fitment import fits
    sys.path.insert(0,str(ROOT/'SourceArt/Vehicles'))
    from Handling import handling
    key=source.key
    moving=key not in ('Corolla','Golf')
    fd=key=='FD'
    angle=31 if fd else fits[key].lift[3] if moving else 0
    x,z,y,w,h=(.592,.672,1.792,.094,.051) if fd else handling[key].low
    shell=next(s for s in source.parts if s[1] in ('Low','PopLamp'))
    _,_,hinge,p,indices,_=shell
    spin=Matrix.Rotation(math.radians(angle),3,'X')
    back=spin.transposed()
    v=p@np.array(spin).T+np.array(hinge)
    tree=BVHTree.FromPolygons(v,indices,all_triangles=True)
    m=Part(key+' lift','Pressed','Retainers',hinge) if moving else source.body
    if not moving:glass=Part(key+' glass','Low','Lenses')
    lights=[(x,z,w,h)]
    if key=='Corolla':lights.append((.442,.662,.061,.062))
    if key=='Golf':lights.append((.337,.624,.061,.062))
    for number,(x,z,w,h) in enumerate(lights):
        if key=='Savanna':z,w,h=.716,.101,.065
        if key=='MR2':w,h=.087,.055
        if key=='Trueno':z,h=.7335,.0685
        circular=key in ('Roadster','Golf','Corolla')
        for side in (-1,1):
            def height(u,v):
                slope=-.0146*side*u*.5*(v+1.) if key=='Savanna' else 0.
                if key=='MR2':slope=.0047*max(0.,-side*u)*.5*(1.-v)
                return z+h*v+slope
            # Fit a smooth seat to the original cap, independently for
            # each lens. Thin UV-split islands are not a reliable silhouette.
            samples=[]
            for u in seq(-.92,.92,15):
                for v0 in seq(-.89,.89,11):
                    if circular and u*u+v0*v0>.94:continue
                    spot=tree.ray_cast((x*side+w*u,3.,height(u,v0)),-Y)[0]
                    if spot is not None:samples.append((u,v0,spot.y))
            assert len(samples)>86,(key,side,len(samples))
            a,b,d=np.array(samples).T
            basis=np.array([np.ones_like(a),a,b,a*a,a*b,b*b]).T
            fit=np.linalg.lstsq(basis,d,rcond=None)[0]
            def at(u,v,h0=0):
                if key=='Golf':
                    seat=.009 if number else .013
                    depth=(1.932 if number else 1.9415)-seat*v+.014*(1.-u*u-v*v)
                elif key=='Corolla':
                    depth=(1.8188 if number else 1.8089)-side*u*.0048+.006*(1.-u*u-v*v)
                else:depth=np.dot(fit,[1.,u,v,u*u,u*v,v*v])
                return Vector((side*x+w*u,depth+h0,height(u,v)))
            if not moving:bowl(glass,at)
            # A rolled stainless retainer is set into a dark compressible
            # seal. It surrounds rather than replaces the machined lamp face.
            if circular:
                loop=lambda u,v:[(u*cos(t),v*sin(t)) for t in np.linspace(0,2*pi,56,endpoint=False)]
            else:
                def loop(u,v):
                    r=.0119 if fd else .0137 if key=='MR2' else .0152
                    pts=[]
                    for j in range(4):
                        tx=1 if j in (0,3) else -1
                        tz=1 if j in (0,1) else -1
                        for t in seq(j*pi*.5,(j+1)*pi*.5,6):
                            pts.append((tx*(u-r/w)+cos(t)*r/w,tz*(v-r/h)+sin(t)*r/h))
                        a,b=pts[-1]
                        if j%2==0:pts.extend((a*(1-k*.25),b) for k in range(1,8))
                        else:pts.extend((a,b*(1-k*.4)) for k in range(1,5))
                    return pts
            # Offsets are metres, even on the small inboard lamps.
            rim=[(-.0037,-.005,BLACK),(-.0037,.0004,RUBBER),(-.0027,.0015,NICKEL),
                (-.0016,.0016,CHROME),(-.0009,.00085,NICKEL),(-.0006,.0001,BLACK),
                (.0007,.0001,RUBBER),(.0025,-.0006,RECESS),(.0025,-.010 if moving else -.034,BLACK)]
            # Follow the measured sag at the bright edge of the bezel.
            # Sparse source meshes need a low-pass correction to avoid
            # reproducing every triangle as a kink in the stainless lip.
            line=loop(1-.0016/w,1-.0016/h)
            offset=np.full(len(line),.0011)
            if moving:
                for j,(u,v) in enumerate(line):
                    p=at(u,v)
                    q=tree.ray_cast((p.x,3.,p.z),-Y)[0]
                    if q is None:q=tree.find_nearest(p,.009)[0]
                    if q is not None:offset[j]+=clamp(q.y-p.y,-.006,.006)
                offset=.64*offset+.18*(np.roll(offset,-1)+np.roll(offset,1))
            rows=[[at(u,v,dh+off) for (u,v),off in zip(loop(1+dw/w,1+dw/h),offset)] for dw,dh,c in rim]
            m.grid(rows,lambda j,i:rim[j][2],loop=True)
            # Small glass alignment lugs, flush with the retaining ring.
            for degrees in ([90,210,330] if circular else [49,131,229,311]):
                t=math.radians(degrees)
                u=cos(t)*.974;v0=sin(t)*.972
                if not circular:u*=1.2;v0=math.copysign(.968,v0)
                k=min(range(len(line)),key=lambda j:(line[j][0]-u)**2+(line[j][1]-v0)**2)
                u,v0=line[k]
                origin=rows[3][k]
                normal=norm((at(u,v0+.01)-at(u,v0)).cross(at(u+.01,v0)-at(u,v0)))
                m.cyl(origin-normal*.0024,origin+normal*.00079,.00175,NICKEL,10)
                m.cyl(origin+normal*.00075,origin+normal*.00091,.00084,BLACK,6)
    if moving:
        m.v=[back@(Vector(t)-hinge) for t in m.v]
        m.bake()
    else:glass.bake()

def brightwork(s,name,centre,width,axis,depth,race=False):
    """Coin a thin polished lip on the actual connected casting. Do not
    span the three apertures or back the badge with a floating flat disc."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    _,_,origin,p,f,_=s.skin(name)
    p=p+np.asarray(origin)
    points,weld=np.unique(np.round(p,6),axis=0,return_inverse=True)
    a,b,c=weld[f].T
    graph=coo_matrix((np.ones(len(f)*2),(np.r_[a,b],np.r_[b,c])),shape=(len(points),)*2)
    _,islands=connected_components(graph,directed=False)
    anchor=np.argmin(np.linalg.norm(points-np.asarray(centre),axis=1))
    tri=weld[f[islands[a]==islands[anchor]]]
    face=points[tri]
    assert abs(np.ptp(face[:,:,0])-width)<.001,(s.key,centre,'check badge casting')
    forward=np.asarray(axis,dtype=float)
    forward/=np.linalg.norm(forward)
    normal=np.cross(face[:,1]-face[:,0],face[:,2]-face[:,0])
    normal/=np.maximum(np.linalg.norm(normal,axis=1)[:,None],1e-12)
    keep=normal@forward>.147
    tri=tri[keep]
    normal=normal[keep]
    # Keep each ridge sharp. Only the edges at the open boundary return
    # to the mould. In particular, the ribs of the grille stay untouched.
    rim={}
    for i,j,k in tri:
        for u,v in ((i,j),(j,k),(k,i)):
            if (v,u) in rim:del rim[v,u]
            else:rim[u,v]=True
    assert len(rim)>12
    top=points+depth*forward
    foot=points-.00023*forward
    # Form a narrow chamfer between the original edge and the upper face.
    inward=np.zeros_like(points)
    for u,v in rim:
        t=np.cross(forward,points[v]-points[u])
        t/=max(np.linalg.norm(t),1e-9)
        inward[u]+=t;inward[v]+=t
    shoulder=points+depth*.42*forward
    top+=depth*.47*inward
    m=s.body
    for (i,j,k),n in zip(tri,normal):
        shade=clamp(.67+.28*float(n@forward)+.16*n[0]+.12*n[2])
        m.face((top[i],top[j],top[k]),tone(0xb4bdc8 if race else 0xe8ebef,shade))
    for u,v in rim:
        m.face((foot[u],foot[v],shoulder[v],shoulder[u]),NICKEL)
        m.face((shoulder[u],shoulder[v],top[v],top[u]),SILVER)

def c190(s):
    # Mounts in the two source cars differ in diameter, rake and finish.
    if s.key=='AMGGT3':
        brightwork(s,'Shell Trim',(0,2.217,.406),.21072,(0,1,-.05),.00088,True)
    else:
        # The R casting consists of two independent parts on each face.
        # Seat the bevel on the actual star and outer ring independently.
        brightwork(s,'Shell Metal',(0,2.213,.462),.164804,(0,1,0),.00065)
        brightwork(s,'Shell Metal',(.10088,2.21,.462),.201513,(0,1,0),.00059)
        brightwork(s,'Shell Metal',(0,-2.243,.814),.087732,(0,-1,1.03),.00053)
        brightwork(s,'Shell Metal',(.0539,-2.239,.817),.106139,(0,-1,1.03),.00047)


def main():
    reset()
    models=('FD','Trueno','Roadster','NSX','MR2','Savanna','Corolla','Golf','AMGGT','AMGGT3','Evo9')
    sources=json.loads((ROOT/'SourceArt/Vehicles/Credits.json').read_text())
    if '--public' in sys.argv:
        models=tuple(k for k in models if k in sources and not sources[k].get('localOnly'))
    for key in models:
        s=Source(key)
        if key=='Trueno':toyota(s)
        if key=='NSX':nsx(s)
        if key=='MR2':mr2(s)
        if key=='Savanna':savanna(s)
        if key=='Evo9':
            # Fold over the two original die-cut CT9A emblems. Their
            # identical atlas is registered to differently raked surfaces.
            stamp=s.skin('Shell Badges@Evo9_17')
            die(s.body,stamp,-.051,.051,2.093,2.124,.522,.605,bevel=.00055)
            die(s.body,stamp,-.051,.051,-2.135,-2.103,.884,.966,bevel=.00055)
        elif key in ('AMGGT','AMGGT3'):c190(s)
        else:bucket(s)
        s.body.bake()
    credits=bpy.data.texts.new('CREDITS')
    credits.write(json.dumps({k:sources[k] for k in models},indent=2,ensure_ascii=False))
    credits.write('\nMoulded lettering and lamp fittings adapted for SimGT. Third-party marks belong to their respective owners.\n')
    save('Emblems',(0,0,.75),4.25)

if __name__=='__main__':main()
