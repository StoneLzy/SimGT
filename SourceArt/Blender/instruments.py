"""Island-level cockpit rigs; dashboard artwork in actual physical units."""
from geometry import *
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.ndimage import minimum,maximum
wheelbase={
    'R34':(.312,.263,.804),
    'Civic':(-.317,.352,.828),
    'R35':(-.414,.209,.841),
    'Ferrari':(-.343,.528,.783)}
def extract_steering(name,keep):
    if name not in ('R34','Civic','R35'):return
    q=np.array(wheelbase[name])
    for (base,surf),data in list(keep.items()):
        if base!='Shell' or surf.split('@')[0] not in ('Interior','Metal','Trim','Carbon','Wrap','Brake'):continue
        for ind,(p,n,uv,tri,tint) in enumerate(list(data)):
            # AABB coarse cull, then island bounds in calibrated body space.
            if any((p.max(axis=0)<q-[.2,.16,.2])|(p.min(axis=0)>q+[.2,.13,.2])):continue
            u,inverse=np.unique(p.round(5),axis=0,return_inverse=True)
            ix=inverse[tri];e=np.vstack([ix[:,[0,1]],ix[:,[1,2]]])
            count,ids=connected_components(coo_matrix((np.ones(len(e),bool),e.T),shape=(len(u),len(u))),directed=False)
            lo=np.array([minimum(x,ids,index=range(count)) for x in u.T]).T
            hi=np.array([maximum(x,ids,index=range(count)) for x in u.T]).T
            x,y,z=((lo+hi)*.5-q).T
            w,d,h=(hi-lo).T
            mask=(abs(x)<.19)&(abs(z)<.205)&(y<.052)&(y>-.124)&(w<.39)&(h<.422)&(d<.237)
            if not mask.any():continue
            chosen=mask[ids[ix[:,0]]]
            if not chosen.any():continue
            def group(subset):
                keys,ix1=np.unique(tri[subset],return_inverse=True)
                return (p[keys],n[keys],uv[keys],ix1.reshape(-1,3),tint[keys])
            keep[('Steering',surf)].append(group(chosen))
            data[ind]=group(~chosen) if (~chosen).any() else None
        keep[(base,surf)]=[group for group in data if group is not None]
        if not keep[(base,surf)]:del keep[(base,surf)]
    print('Steering polygons',name,sum(len(p[3]) for (base,s),data in keep.items() if base=='Steering' for p in data),flush=True)
def dial(m,g,p,r,colour,kind,maximum,steps=10,redline=8,base=0x161a20):
    ink=0x181d21
    # Dial face with outer bezel, calibrated tick marks and unit labels.
    m.lathe(p,-Y,[(-.014,r+.003),(-.001,r+.004),(.0035,r+.003),(.005,r+.0018),(.005,r),(.002,r-.001)],0x494c54,56)
    m.cyl(p,p-Y*.003,r,base,54)
    m.lathe(p,-Y,[(.004,r+.0018),(.006,r+.0011),(.004,r+.0005)],0x848589,56)
    p=p-Y*.0033
    for j in range(steps*4+1):
        a=(2*pi*j/(steps*4)) if kind=='Lap' else mix(-2.321,2.321,j/(steps*4))
        t=Z*cos(a)+X*sin(a)
        length=r*(.159 if j%4==0 else .09 if j%2==0 else .055)
        col=colour if kind!='Rev' or j<redline*4 else 0xf34419
        g.beam(p+t*(r-.002),p+t*(r-.002-length),.0014 if j%4==0 else .0006,.0009,col,Y)
        if j%4==0:
            val=str(round(maximum*j/(steps*4))) if kind!='Fuel' else ('E' if j==0 else 'F' if j==steps*4 else '')
            if kind=='Lap' and j==steps*4:val=''
            if val:
                h=r*.143
                g.label(val,p+t*r*.631-Y*.0004,X*h*(.53*len(val)),Z*h,col)
    u={'Rev':'x1000 rpm','Speed':'km/h','Fuel':'FUEL','Boost':'BOOST %','Lap':'LAP S'}[kind]
    g.label(u,p-Z*r*.363-Y*.0005,X*(.612*r),Z*(.106*r),colour,True)
    nd=Part(kind+'Needle','Dials','Cabin',p-Y*.0019)
    nd.face([(-.0016,0,-.01),(.0016,0,-.01),(.0008,0,r*.814),(-.0008,0,r*.814)],0xff431a,hint=-Y)
    nd.cyl(-Y*.001,-Y*.004,.0043,0x303234,14)
    nd.bake()
def production_dials(name):
    if name not in wheelbase:return
    x,y,z=wheelbase[name]
    g=Part('Gauge printing','Dials','Cabin')
    m=Part('Dial bezels','Interior','Cabin')
    if name in ['R34','Civic']:
        center=Vector((x,.462 if name=='R34' else .507,.854 if name=='R34' else .879))
        col=0xf2efe8 if name=='R34' else 0xefa132
        for d,rad,kind,mx,n in [(-.109,.043,'Speed',240,8),(0,.058,'Rev',10,10),(.105,.036,'Fuel',1,4)]:
            dial(m,g,center+X*d,rad,col,kind,mx,n)
    if name=='Ferrari':
        dial(m,g,Vector((x,.683,.869)),.069,0x252523,'Rev',10,10,9,0xf7b719)
    if name=='R35':
        for d,rad,kind,mx,n in [(-.098,.043,'Speed',340,10),(0,.053,'Rev',8,8),(.096,.03,'Fuel',1,4)]:
            dial(m,g,Vector((x+d,.348,.924 if d<.067 else .908)),rad,0xf1efe9,kind,mx,n,7)
    m.bake();g.bake()
