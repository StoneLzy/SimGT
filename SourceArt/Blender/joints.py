"""Recessed weather seals on the opening panels of the early R35.
Project cut lines from the coincident panel boundaries. Store strips in
ordinary mesh space so shadows and reflections don't move across a seam.
"""
from geometry import *
from mathutils.bvhtree import BVHTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.ndimage import gaussian_filter1d

def fit(paint,skin):
    p,n,_,f,_=paint
    pts,ix=np.unique(np.round(p,5),axis=0,return_inverse=True)
    ix=ix.ravel()
    a,b=ix[f[:,[0,1,1,2,2,0]]].reshape(-1,2).T
    _,ids=connected_components(coo_matrix((np.ones(len(a)),(a,b)),shape=(len(pts),)*2),False)
    label=ids[ix[f[:,0]]]
    hems=Part('R35 panel returns','Weatherstrip','Brightwork')
    # A cheap two-sided folded reveal. Broad strokes on the UV map would
    # follow the badging and metallic finish, giving a bright painted gap.
    count=0
    def strip(positions,axis,w):
        nonlocal count
        if len(positions)<3:return
        q=np.array(positions)
        # Follow projected edge noise by less than the 1.5 mm return.
        a=gaussian_filter1d(q,1,axis=0,mode='nearest')
        offset=a-q
        ps=[Vector(x) for x in q+offset*np.minimum(1,.00044/np.maximum(1.e-7,np.linalg.norm(offset,axis=1)))[:,None]]
        rows=[]
        for i,o in enumerate(ps):
            t=ps[min(i+1,len(ps)-1)]-ps[max(0,i-1)]
            b=axis.cross(t).normalized()
            radial=t.cross(b).normalized()
            rows.append([o+sign*w*b+radial*h for sign,h in [(-1.12,-.00065),(-.88,.00034),
                         (0.,.00038),(.88,.00034),(1.12,-.00065)]])
        hems.grid(rows,lambda j,i:[0x34363a,0x19191b,0x07080a,0x131618,0x2d3032][i])
        count+=1
    def find(tree,eye,axis,move,s,lo,hi,margin,threshold):
        def pick(t,tree=tree):
            return tree.ray_cast(eye+vec(s)+move*float(t),-axis)
        for j in range(11):
            c=(lo+hi)*.5
            r,normal,_,_=pick(c)
            if r is None or r.dot(axis)<threshold:hi=c
            else:lo=c
        a=pick(lo-margin,skin)[0]
        b=pick(lo+margin,skin)[0]
        if a is None or b is None or (a-b).length>.047:return None
        return (a+b)*.5+axis*.00026+move*.00055
    def edge(samples,axis,w):
        group=[]
        for o in samples:
            if o is None or group and (group[-1]-o).length>.035:
                strip(group,axis,w)
                group=[]
            if o is not None:group.append(o)
        strip(group,axis,w)
    def component(eye,direction):
        _,_,k,_=skin.ray_cast(eye,direction)
        return BVHTree.FromPolygons(p,f[label==label[k]],all_triangles=True)
    hood=component((0,1.4,1.9),-Z)
    for side in [-1,1]:
        axis=side*X
        door=component((1.3*side,0,.66),-axis)
        for toward in [-1,1]:
            edge([find(door,1.36*axis,axis,toward*Y,z*Z,.312,.712,.0041,.802)
                    for z in np.linspace(.273,.915,99)],axis,.00238)
        edge([find(hood,1.85*Z,Z,axis,y*Y,.445,.838,.0041,.643)
                for y in np.linspace(.808,2.111,127)],Z,.00205)
    edge([find(hood,1.85*Z,Z,Y,x*X,2.04,2.21,.004,.663) for x in np.linspace(-.473,.473,120)],Z,.00229)
    # Boot lid curves inwards just inside the round rear light clusters.
    def hatch(x,z):
        a=skin.ray_cast((x,-2.83,z),Y)[0]
        if a is None or a.y> -2.21:return None
        return a-.00061*Y
    edge([hatch(x,.7565+.003*(x/.365)**2) for x in np.linspace(-.37,.37,116)],-Y,.00203)
    for side in [-1,1]:
        edge([hatch(side*(.37+.014*(1.-math.exp(-(z-.758)*56))+.0023*(z-.76)/.16),z)
                for z in np.linspace(.758,.936,38)],-Y,.00196)
    hems.bake()
    print('Panel reveals',count,'pieces',flush=True)
