"""Spline-fit paired wiper arms for the six production windscreens.
Coordinates x and u run transversely and uphill in the inclined glass plane.
Normal height is a quartic fit to the outer glass from the actual car mesh.
"""
from geometry import *
from scipy.sparse.csgraph import connected_components
from scipy.sparse import coo_matrix

# Lower centre, projected cosine and sine. Six polynomial coefficients.
# Driver side, local radius and parking geometry, then the passenger side.
# Pivots use a driver-positive transverse coordinate to support both layouts.
glass={
 'FD':((.8012,.7487,.45252,.89176),(-.00094,.04456,-.05027,-.11365,-.08016,-.33861),1,
       (.484,.085,.169,.704),(-.058,.009,.127,.568),(.074,1.557,.331,1.815)),
 'Civic':((.882,.9144,.50926,.86061),(-.00159,-.00194,.00109,-.15353,-.02410,-.01880),-1,
       (.474,.025,.148,.678),(-.058,-.015,.103,.547),(.071,1.59,.21,1.861)),
 'R34':((.915,.9087,.48693,.87344),(-.00096,.06266,-.0773,-.11556,-.10827,-.15078),1,
       (.494,.053,.143,.69),(-.058,-.024,.116,.584),(.076,1.577,.233,1.846)),
 'Ferrari':((.8216,1.2892,.37158,.9284),(.00014,.06843,-.07480,-.25015,.11045,-.07290),-1,
       (.487,.062,.172,.787),(-.065,-.012,.115,.628),(.092,1.581,.382,1.833)),
 'Turbo':((.8966,.6199,.5988,.8009),(0,.01052,-.01655,-.09029,-.06293,-.63082),-1,
       (.406,.028,.167,.554),(-.105,-.019,.094,.47),(.074,1.724,.226,1.89)),
 'R35':((.9217,.9404,.44230,.89687),(.00224,.13805,-.16386,-.15716,.09764,-.12019),-1,
       (.523,.07,.161,.775),(-.068,-.019,.109,.614),(.082,1.552,.28,1.857))
}
def old(name,keep):
    # Remove only detached black trim islands at the original parked blades.
    limits={
      'FD':(.79,.862,.549,.805),'Civic':(.827,.914,.797,1.066),
      'R34':(.915,.998,.727,.975),'Ferrari':(.766,.84,1.034,1.426),
      'Turbo':(.88,.965,.399,.707),'R35':(.927,1.024,.717,.986)}
    a,b,c,d=limits[name]
    removed=0
    for (parent,kind),items in list(keep.items()):
        if parent!='Shell' or kind.split('@')[0]!='Trim':continue
        result=[]
        for p,n,uv,idx,tint in items:
            if p[:,2].max()<a or p[:,2].min()>b or p[:,1].max()<c or p[:,1].min()>d:
                result.append((p,n,uv,idx,tint));continue
            unique,inv=np.unique(p.round(4),axis=0,return_inverse=True)
            triangles=inv.reshape(-1)[idx]
            edges=np.concatenate((triangles[:,:2],triangles[:,1:]),axis=0)
            size,ids=connected_components(coo_matrix((np.ones(len(edges),bool),edges.T),shape=(len(unique),)*2),directed=False)
            lo=np.full((size,3),np.inf);hi=-lo.copy()
            np.minimum.at(lo,ids,unique);np.maximum.at(hi,ids,unique)
            x,y,z=((lo+hi)*.5).T
            mask=(abs(x)<.677)&(z>=a)&(z<=b)&(y>c)&(y<d)&((hi-lo)[:,0]<.698)&((hi-lo)[:,2]<.098)
            stay=~mask[ids[triangles[:,0]]]
            removed+=int((~stay).sum())
            if not stay.any():continue
            keys,faces=np.unique(idx[stay],return_inverse=True)
            result.append((p[keys],n[keys],uv[keys],faces.reshape(-1,3),tint[keys]))
        keep[(parent,kind)]=result
    print(name,'retired',removed,'fixed wiper faces',flush=True)

def build(name):
    frame,poly,side,A,B,angle=glass[name]
    y0,z0,cs,sn=frame
    q=poly
    def point(x,u,h):
        f=q[0]+u*(q[1]+q[2]*u)+x*x*(q[3]+q[4]*u+q[5]*x*x)+h
        return (x,z0-sn*u+cs*f,y0+cs*u+sn*f)
    base=Part('Scuttle pivots','Trim','Windscreen')
    for index,blade in enumerate([A,B]):
        a,t,lo,hi=blade
        x=side*a
        normal=Y*cs+Z*sn
        z=Vector(point(x,t,0))
        base.lathe(z,normal,[(-.031,.022),(.004,.021),(.009,.017),(.027,.016),(.032,.013)],0x212329,18)
        base.cyl(z+normal*.031,z+normal*.04,.0072,0x47494a,6)
        m=Part('Wiper '+str(index+1),'SweepA' if not index else 'SweepB','Windscreen')
        # Bare blade and flexible aerofoil, a sprung spine, yoke forks and
        # the pressed steel drive arm. Mesh starts in unfolded blade space.
        ink=0x17191d;steel=0x272a30
        for i in range(20):
            r0=mix(lo,hi,i/20);r1=mix(lo,hi,(i+1)/20)
            f=math.sin(math.pi*(i+.5)/20)
            h=.008+.0026*f
            m.box(((r0+r1)/2,0,h),(r1-r0+.00027,.0043,.0098),0x131418)
            m.box(((r0+r1)/2,0,h+.006),(r1-r0+.00021,.0123,.0048),ink)
            m.box(((r0+r1)/2,.002,h+.009),(r1-r0+.00021,.0084,.0062*f+.001),steel)
        r=(lo+hi)/2
        m.box((r,0,.027),(.069,.022,.019),ink)
        for u in (-1,1):
            loc=r+u*.215*(hi-lo)
            m.beam((r,0,.031),(loc,0,.024),.009,.006,steel)
            for j in (-1,1):
                m.beam((loc,0,.022),(loc+j*.142*(hi-lo),0,.013),.0084,.0061,ink)
            m.cyl((loc,-.009,.022),(loc,.009,.022),.0034,0x393c42,9)
        m.beam((0,0,.029),(.107,-.019,.034),.031,.018,steel)
        m.beam((.087,-.018,.035),(r-.04,-.022,.033),.014,.009,ink)
        m.beam((r-.041,-.022,.033),(r,.001,.033),.013,.009,ink)
        m.cyl((0,0,.022),(0,0,.043),.0166,ink,18)
        m.cyl((0,0,.041),(0,0,.046),.0081,0x434745,6)
        theta=angle[index*2]
        rest=[]
        for r,v,h in m.v:
            u=t+r*sin(theta)+v*cos(theta)
            x=side*(a-r*cos(theta)+v*sin(theta))
            rest.append(point(x,u,h))
        m.v=rest
        ob=m.bake();ob['sweep_radians']=angle[index*2:index*2+2];ob['blade_metres']=blade
    base.bake()
    if name in tuple(glass)[:6]:save_windows()

def save_windows(registry=None):
    # The six production models and the later assemblies are authored in
    # different Blender sessions. Neither may truncate the shared table.
    import json
    assets=ROOT/'SourceArt/Vehicles'
    if str(assets) not in sys.path:sys.path.insert(0,str(assets))
    from Registry import cars
    if registry is None:registry=json.loads((assets/'Assembly.json').read_text())
    order=[*list(glass.values())[:6],*(registry[name]['pane'] for name in cars)]
    payload=bytearray()
    for i,(frame,poly,side,a,b,angle) in enumerate(order):
        payload.extend(struct.pack('<24f',*frame,*poly,side,.129*i,*a,*b,*angle))
    path=DEST.parent/'Radiance/Glass.bytes'
    if path.exists() and path.read_bytes()==payload:return
    temp=path.with_suffix('.tmp-'+str(os.getpid()))
    temp.write_bytes(payload)
    temp.replace(path)
