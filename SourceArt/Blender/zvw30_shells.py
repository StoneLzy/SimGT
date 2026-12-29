"""ZVW30 optical housings, glass returns and recessed partitions in metres.

The production GLB has a 7 point turn lens, a 5-triangle side reflector and
large breaks in the backing. Use its own seam vertices as control points.
The glass has independent rolled edges. Each inner moulding is formed on the
original lens, so the pressed steps remain clear of the visible cover.
"""
import numpy as np
from roadparts import islands
from collections import defaultdict
from functools import lru_cache
from scipy.interpolate import PchipInterpolator

def unit(v):
    return v/np.maximum(1.e-15,np.linalg.norm(v,axis=-1,keepdims=True))
def dot(v,w):
    return np.sum(v*w,axis=-1,keepdims=True)

def subset(item,keep):
    p,n,u,t,c=item
    a,f=np.unique(t[keep].ravel(),return_inverse=True)
    return p[a].astype(float),n[a].astype(float),u[a],f.reshape(-1,3).astype('i'),c[a]

def tidy(p,n,u,tri,c):
    v=np.c_[p,n,u,c].astype('f')
    a,b,d=p[tri].transpose(1,0,2)
    keep=np.linalg.norm(np.cross(b-a,d-a),axis=-1)>1e-12
    assert np.isfinite(v).all()
    # Keep true UV and hard normal seams, merge coincident patch corners.
    _,first,same=np.unique(np.round(v,7),axis=0,return_index=True,return_inverse=True)
    v=v[first]
    return v[:,:3],v[:,3:6],v[:,6:8],same.ravel()[tri[keep]].astype('i'),v[:,8:]

@lru_cache(None)
def lattice(n):
    target=[];ix={};tri=[]
    for a in range(n+1):
        for b in range(n+1-a):
            ix[a,b]=len(target)
            target.append([n-a-b,a,b])
    for a in range(n):
        for b in range(n-a):
            tri.append([ix[a,b],ix[a+1,b],ix[a,b+1]])
            if a+b<n-1:tri.append([ix[a+1,b],ix[a+1,b+1],ix[a,b+1]])
    return np.float64(target)/n,np.int32(tri)

def skin(item,density,limit,soft=False):
    """Interpolate a curved patch, with a common edge at every UV split.

    Join normals over each rounded stamping, but keep the two faces of a
    pressed crease apart. Only the interior of a shell may leave the seam
    cage. Bound the deflection of long diagonals by their smaller altitude.
    """
    p,original,u,idx,col=item
    q=p[idx]
    normal=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0])
    area=np.linalg.norm(normal,axis=1)
    normal=unit(normal)
    _,nodes=np.unique(np.rint(p*1e6),axis=0,return_inverse=True)
    face=nodes.ravel()[idx]
    incident=defaultdict(list);edges=defaultdict(list)
    for f,vs in enumerate(face):
        for j,v in enumerate(vs):
            incident[v].append((f,j))
            edges[tuple(sorted([v,vs[(j+1)%3]]))].append((f,j))
    tangent=np.empty_like(q)
    for v,cluster in incident.items():
        a,b=np.array(cluster).T
        x=unit(q[a,(b+1)%3]-q[a,b])
        y=unit(q[a,(b+2)%3]-q[a,b])
        weight=np.arccos(np.clip(dot(x,y),-1,1))
        f=normal[a]
        active=(f@f.T>(.56 if soft else .72))
        smooth=unit(active.astype(float)@(f*weight))
        tangent[a,b]=unit(.11*original[idx[a,b]]+.89*smooth)
    control=np.zeros_like(q)
    for link in edges.values():
        if len(link)!=2:continue
        (a,j),(b,l)=link
        if normal[a]@normal[b]<.56:continue
        x=q[a,(j+1)%3]-q[a,j]
        length=np.linalg.norm(x)
        if length<.0001:continue
        left=unit(tangent[a,j]+tangent[b,(l+1)%3])
        right=unit(tangent[b,l]+tangent[a,(j+1)%3])
        sag=.5*((x@right)*right-(x@left)*left)
        cap=min(limit,.091*length,.164*min(area[a],area[b])/length)
        sag*=min(1.,4*cap/(1.e-12+np.linalg.norm(sag)))
        control[a,j]=control[b,l]=sag
    w,f=lattice(density)
    def blend(a):return (w@a).reshape(-1,a.shape[2])
    shaped=blend(q)+((w*np.roll(w,-1,axis=1))@control).reshape(-1,3)
    tri=(f[None]+len(w)*np.arange(len(q))[:,None,None]).reshape(-1,3)
    a,b,c=shaped[tri].transpose(1,0,2)
    test=dot(np.cross(b-a,c-a),np.repeat(normal,len(f),axis=0)).ravel()
    assert (test>=-1.e-11).all(),('inverted lamp facets',test.min())
    return tidy(shaped,unit(blend(tangent)),blend(u[idx]),tri,blend(col[idx]))

def edge(p,t):
    """The ordered boundary of an original clear aperture."""
    _,a,group=np.unique(np.rint(p*1.e6),axis=0,return_index=True,return_inverse=True)
    e=group.ravel()[t]
    links=np.stack([e.ravel(),np.roll(e,-1,axis=1).ravel()],axis=1)
    _,first,hits=np.unique(np.sort(links,axis=1),axis=0,return_index=True,return_counts=True)
    ring=links[first[hits==1]]
    nextPoint=dict(ring)
    line=[ring[0,0]]
    while len(line)<len(ring):line.append(nextPoint[line[-1]])
    assert nextPoint[line[-1]]==line[0] and len(set(line))==len(line)
    return a[line]

def loops(body):
    def grid(p,n,rgb,target='Cup',closed=True):
        a,b=p.shape[:2]
        ids=np.arange(a*b).reshape(a,b)
        corners=np.stack([ids[:-1],np.roll(ids,-1,axis=1)[:-1],np.roll(ids,-1,axis=1)[1:],ids[1:]],axis=-1)
        if not closed:corners=corners[:,:-1]
        t=corners[:,:,[0,1,2,0,2,3]].reshape(-1,3)
        v=p.reshape(-1,3);normal=unit(n.reshape(-1,3))
        x,y,z=v[t].transpose(1,0,2)
        flip=dot(np.cross(y-x,z-x),normal[t].sum(1)).ravel()<0
        t[flip]=t[flip,::-1]
        color=np.ones((len(v),4))
        color[:,:3]=np.broadcast_to(np.asarray(rgb),p.shape).reshape(-1,3)
        body['Shell',target].append(tidy(v,normal,np.zeros((len(v),2)),t,color))
    def seal(item,radius,depth,colour,count,crown):
        p,n,u,t,col=item
        i=edge(p,t)
        path=p[i];nor=n[i]
        a=np.roll(path,-1,axis=0)-path
        w=np.arange(count)[None,:,None]/count
        tangent=unit(unit(a)+unit(np.roll(a,1,axis=0)))
        shift=tangent*np.linalg.norm(a,axis=1,keepdims=True)
        shift2=np.roll(tangent,-1,axis=0)*np.linalg.norm(a,axis=1,keepdims=True)
        delta=(w*(1-w)**2)*(shift-a)[:,None]-(w*w*(1-w))*(shift2-a)[:,None]
        delta*=np.minimum(1.,crown/np.maximum(1.e-12,np.linalg.norm(delta,axis=-1,keepdims=True)))
        q=(path[:,None]+a[:,None]*w+delta).reshape(-1,3)
        d=unit((nor[:,None]*(1-w)+np.roll(nor,-1,axis=0)[:,None]*w).reshape(-1,3))
        pathT=unit(np.roll(q,-1,axis=0)-np.roll(q,1,axis=0))
        side=unit(np.cross(pathT,d))
        axis=unit(np.cross(side,pathT))
        angles=np.linspace(0,2*np.pi,8)[:,None,None]
        section=side*np.cos(angles)+axis*np.sin(angles)
        grid(q+depth*axis+radius*section,section,colour)
    return grid,seal

def cartridges(grid,count=64):
    """Turn the original lamp seats with their actual slant and stagger."""
    theta=np.arange(count)*(2*np.pi/count)
    for hand in (-1,1):
        radial=np.c_[hand*np.cos(theta),np.zeros(count),np.sin(theta)]
        axis=np.array([0.,1.,0.])
        def turn(C,profile,colour,lean=0.,oval=1.,target='Cup'):
            a,b,n=np.float64(profile).T
            n=np.deg2rad(n)[:,None,None]
            ring=radial*np.array([1.,0.,oval])+axis*radial[:,2:3]*lean
            shape=np.float64(C)+a[:,None,None]*ring+b[:,None,None]*axis
            norm=np.sin(n)*radial+np.cos(n)*unit(axis-[0.,0.,lean])
            grid(shape*.001,norm,colour,target)
        # Inboard high beam. The dark inner wall ends underneath a rolled
        # bright edge. Sloping axis follows the top and bottom casting.
        C=(hand*559.25,1957.5,719.9)
        turn(C,[(55.7,-1,-78),(55.1,2,-88),(55.2,8,-88),(56.3,12,-58),
                (57.4,12.7,-26),(58.4,12.5,33),(59.8,11,79),(60.8,5,83)],
             [.694,.734,.771],-.032,.99)
        turn(C,[(57.3,12.7,-43),(57.9,13.8,-29),(58.9,13.8,26),(59.5,12.3,61)],
             [.211,.227,.247],-.032,.99)
        turn(C,[(54.5,6.3,-83),(54.75,10.9,-76),(56.6,15.3,-33),(59.0,19.45,-18),
                (60.2,20.1,2),(61.55,19.23,55),(62.75,14.3,78)],
             [.753,.77,.804],-.032,.99,'Pressed')
        # Keep the actual LED optical elements. Their silver carriers open
        # into a dark thermal break, over a larger flared reflector sleeve.
        for x,y,z,r in ((656.9,1918.7,720.75,27.5),(722.9,1884.5,733.83,24.4)):
            C=(hand*x,y,z)
            turn(C,[(r+.45,-1.,-74),(r+1.1,3.6,-34),(r+1.8,6.75,-31),
                    (r+2.3,7.4,-19),(r+3.1,7.3,12),(r+3.95,5.8,48),(r+4.5,2,75)],
                    [.236,.255,.278])
            turn(C,[(r+3.7,5.4,-42),(r+4.4,6.12,-12),(r+5.3,5.98,34),
                    (r+6.1,4.1,67),(r+7.1,-5.1,83),(r+8.8,-19.,78),(r+10.3,-29.,82),
                    (r+11.7,-43.,82),(r+12.3,-51.,85)],
                    [.767,.79,.816],target='Pressed')

def transfer(item,tone):
    p,n,uv,faces,col=item
    tint=col.copy()
    tint[:,:3]*=tone
    return p,n,np.zeros_like(uv),faces,tint

def fit(body,quality=0):
    grid,seal=loops(body)
    poly=[]
    # Full surface, near trackside, replay and traffic all share these
    # stations and edge profiles. Only the tessellation density changes.
    heavy=(5,3,2,1)[quality]
    lining=(4,2,1,1)[quality]
    thin=(3,2,1,1)[quality]
    light=(6,3,2,1)[quality]
    edge_steps=(3,2,1,1)[quality]
    for tag in ('Clear','ClearRed','Trim@Prius_3','Cluster@Prius_1','Stop@Prius_1',
                'Low@Prius_1','Position@Prius_1','Indicator@Prius_1','Back@Prius_1'):
        key='Shell',tag
        rows=body[key]
        rebuild=[]
        for base in rows:
            p,n,uv,t,col=base
            g,lo,hi=islands(p,t)
            keep=np.ones(len(t),bool)
            for j,(a,b) in enumerate(zip(lo,hi)):
                x,y,z=(a+b)/2.
                dx,dy,dz=b-a
                x=abs(x)
                front=x>.449 and 1.54<y<2.115 and .608<z<.88 and dx<.398
                rear=x>.55 and -2.080<y<-1.749 and .736<z<1.215 and dx<.21
                if not(front or rear):continue
                count=np.count_nonzero(g==j)
                if tag=='Trim@Prius_3' and count not in (417,65,263):continue
                if tag=='Low@Prius_1' and count!=33:continue
                if tag=='Cluster@Prius_1' and count==16:continue
                keep[g==j]=False
                sub=subset(base,g==j)

                part=(tag,count)
                poly.append(part)
                if tag=='Clear' and count in (121,84):
                    # The clear main panes have 33 and 30 perimeter stations.
                    # Attach the rolled black urethane bead to that edge.
                    if quality<2:rebate(grid,sub,front)
                    smooth=skin(sub,heavy,.0034 if front else .0022,True)
                elif tag=='Trim@Prius_3':
                    # Transfer the silver reflector body out of the common
                    # door-trim atlas. Do not move the black inner hatch seal.
                    if count==417:
                        # The original 16-sided shoulders are now underneath
                        # the sleeves. Seat their edge behind the forward lip.
                        xyz=sub[0]
                        for cx,cy,cz,r in [(.6569,1.9187,.72075,.0275),(.7229,1.8845,.73383,.0244)]:
                            dx=np.abs(xyz[:,0])-cx
                            radius=np.hypot(dx,xyz[:,2]-cz)
                            frontRing=(radius>=r-.00115)&(radius<=r+.00545)&(xyz[:,1]>cy+.003)&(xyz[:,1]<cy+.0092)
                            xyz[frontRing,1]-=.00275
                    smooth=skin(sub,lining,.0028 if front else .00175)
                    if count!=65:
                        tint=[.757,.77,.786] if front else [.731,.753,.778]
                        body['Shell','Pressed'].append(transfer(smooth,tint))
                        continue
                elif tag=='Low@Prius_1':
                    smooth=skin(sub,heavy,.00305,True)
                elif tag=='ClearRed':
                    smooth=skin(sub,heavy,.0011,True)
                elif tag=='Stop@Prius_1':
                    # The lamps originally shared faces with their casting.
                    # A small positive stand-off removes cracks at the joins.
                    sub[0][:,1]-=.00094
                    smooth=skin(sub,thin,.00087,True)
                    if quality<2:seal(sub,.00086,.00039,[.37,.38,.394],edge_steps,.00053)
                elif tag in ('Back@Prius_1','Indicator@Prius_1'):
                    sub[0][:,1]-=.00072
                    smooth=skin(sub,light,.00111)
                    xyz,norm,mapUV,tri,tint=smooth
                    # Reuse the donor's full-size clear fluted insert for
                    # the indicator and keep the amber bulb inside the cup.
                    # The reverse socket has a separate electrical feed.
                    if tag=='Indicator@Prius_1':
                        uv=(mapUV-mapUV.min(0))/np.ptp(mapUV,axis=0)
                        printUV=(uv*[205,86]+[282,150])/512
                        bulb=np.exp(-8*np.sum((uv-[.471,.512])**2,axis=1))
                        tint[:,:3]*=1-bulb[:,None]*[.035,.541,.93]
                        smooth=xyz,norm,printUV.astype('f'),tri,tint
                    else:
                        # The reverse backing is procedural in FleetOptics.
                        # Turn a narrow prismatic groove into its face.
                        phase=(np.abs(xyz[:,0])-.603)*1328
                        xyz[:,1]-=.00031*(1+np.sin(phase))
                        norm[:,0]+=.103*np.cos(phase)*np.sign(xyz[:,0])
                        smooth=xyz,unit(norm).astype('f'),mapUV,tri,tint
                    if quality<2:seal(sub,.00087,.00039,[.64,.65,.68],edge_steps,.00059)
                elif tag=='Cluster@Prius_1' and count==15:
                    # A wrap-around shelf behind the position lamp used an
                    # 8 mm wide piece of a hammer-finish texture, stretched
                    # across 130 mm. Keep the shelf as a satin moulding.
                    smooth=skin(sub,lining,.00172)
                    body['Shell','Pressed'].append(transfer(smooth,[.59,.61,.63]))
                    continue
                elif tag=='Position@Prius_1':
                    # Stand the diffuser proud of the opaque backing rather
                    # than letting the two coincident faces flicker.
                    sub[0][:,1]+=.00128
                    sub[0][:,2]+=.00081
                    smooth=skin(sub,light,.00114,True)
                    if quality<2:seal(sub,.00134,.00081,[.685,.698,.713],edge_steps+1,.00088)
                elif tag=='Cluster@Prius_1' and count==5:
                    # The long front side marker and its wrapped retainer.
                    smooth=skin(sub,light,.00239,True)
                    if quality<2:seal(sub,.0017,.0006,[.43,.46,.52],edge_steps+1,.00101)
                else:
                    smooth=skin(sub,light if count<12 else thin,.00114)
                    if quality<2 and tag=='Clear' and count in (7,5):
                        seal(sub,.0012,.00068,[.708,.719,.735],edge_steps+1,.000864)
                rebuild.append(smooth)
            if keep.all():rebuild.append(base)
            elif keep.any():rebuild.append(subset(base,keep))
        assert rebuild
        rows[:]=rebuild
    assert poly.count(('Clear',121))==2 and poly.count(('Clear',84))==2
    assert poly.count(('Trim@Prius_3',417))==2 and poly.count(('Trim@Prius_3',263))==2
    cartridges(grid,(64,32,18,14)[quality])
    brow(grid,quality)
    scallops(grid,quality)
    from collections import Counter
    print('ZVW30 optical components',Counter(poly))

def scallops(grid,quality):
    """Round the thin seaming ridges rather than leaving flat white bands."""
    if quality>1:return
    def rib(samples,normal,width,dome,color,side,sides=7):
        # Fit the diffuser mould line in 3-D instead of offsetting it in
        # screen space. These are surveyed stations on the original shell.
        p=np.float64(samples)[:,[0,2,1]]*.001*[side,1.,1.]
        travel=np.r_[0,np.linalg.norm(np.diff(p,axis=0),axis=1).cumsum()]
        u=np.linspace(0,travel[-1],max(5,1+int(travel[-1]/(.006 if not quality else .014))))
        curve=PchipInterpolator(travel,p)
        tangent=unit(curve(u,1))
        outward=np.float64(normal)*[side,1,1]
        chord=unit(np.cross(tangent,outward))
        up=unit(np.cross(chord,tangent))
        a=np.linspace(-np.pi*.63,np.pi*.63,sides)[:,None]
        q=curve(u)[:,None]+width*.001*np.sin(a)*chord[:,None]+dome*.001*np.cos(a)*up[:,None]
        n=np.sin(a)*chord[:,None]+np.cos(a)*up[:,None]
        # Strips run along the part. Close the cross-section, not its length.
        grid(q,n,color,'Pressed')
    for side in (-1,1):
        satin=[.67,.70,.73]
        # Tall separator ribs bounded by the lower horizontal return
        # and the upper red canopy. Two curled edges and a spanning band.
        for samples in (
           [(601,961,-1998),(601,990,-1990),(602,1024,-1984),(602,1057,-1979),(601,1094,-1980),(601,1143,-1989)],
           [(637,961,-1981),(637,990,-1972),(637,1024,-1962),(637,1057,-1956),(637,1094,-1957),(637,1116,-1964)],
           [(672,961,-1964),(672,990,-1953),(672,1024,-1940),(672,1057,-1934),(672,1086,-1937)]):
            rib(samples,[.39,-1,0],2.48,1.8,satin,side)
        rib([(596,957,-1998),(637,959,-1982),(672,959,-1965),(710,960,-1947)],
            [.39,-1,0],1.68,1.46,satin,side)
        rib([(599,892,-2013),(636,892,-1996),(673,892,-1973),(711,892,-1958)],
            [.39,-1,0],1.28,1.19,satin,side)
        # The long narrow lip just below the upper light guide.
        rib([(541,788,1959),(583,789,1931),(653,817,1826),(669,830,1802)],
            [.69,.35,.1],2.05,1.805,satin,side)
        rib([(627,766,1882),(656,768,1851),(710,771,1821),(737,773,1811)],
            [.495,.865,.1],1.46,1.3,[.58,.605,.62],side)
        # Segmented light return in the triangular front side marker.
        # Vary the prism width as its aperture tapers into the wing.
        start=np.array([771.,821.,1623.])
        for i in range(11):
            t=(i+1.97)/13.6
            a=start*(1-t)+np.array([775.9,735.3,1832.5])*t
            b=start*(1-t)+np.array([766.5,796.,1793.])*t
            a0=a*.913+b*.087+[.27,0.,0.]
            b0=b*.888+a*.112+[.27,0.,0.]
            rib([a0,b0],[1.,.035,.17],.64,.97,[.461,.204,.079],side,5)

def rebate(grid,item,front):
    """Fold the cut edge under the surrounding sheet metal.

    Place the land inside the optical window. The outer flange is below
    the glass at all times and continues behind the wing and bumper.
    """
    p,n,uv,t,c=item
    idx=edge(p,t)
    ring=p[idx];norm=n[idx]
    e=unit(np.roll(ring,-1,axis=0)-ring)
    tangent=unit(e+np.roll(e,1,axis=0))
    cross=unit(np.cross(tangent,norm))
    axis=unit(np.cross(cross,tangent))
    # Edge winding follows the original housing triangles.
    a,b,d=p[t].transpose(1,0,2)
    if np.sum(dot(np.cross(b-a,d-a),n[t].sum(1)))<0:cross*=-1
    width=1. if front else .86
    shape=np.asarray([(-2.05,-2.7,-77),(-1.72,-.74,-51),(-.97,-.57,-2),(.6,-.73,27),
                      (2.7,-2.74,68),(4.5,-6.57,74)],float)
    span,depth,theta=shape[:,:,None,None].transpose(1,0,2,3)
    theta=np.radians(theta)
    pos=ring+(span*cross+depth*axis)*(.001*width)
    n=np.sin(theta)*cross+np.cos(theta)*axis
    grid(pos,n,[.136,.153,.168],'Pressed')

def brow(grid,quality):
    """Fold a narrow continuous ledge over the two dipped projectors.

    The horizontal and vertical sheets in the donor meet along a single
    diagonal. A rounded return hides that internal fold and follows the
    rising lower edge of the position lamp.
    """
    # Each support is: distance from centre, elevation and forward station.
    guide=np.array([[615,763,1891],[626,764.5,1890],[656,766.3,1867],
                    [710,769.3,1833],[737,771.4,1820],[755,773.7,1812]],float)
    for sign in (-1,1):
        travel=guide[:,0]
        x=np.linspace(travel[0],travel[-1],(46,28,16,10)[quality])
        curve=PchipInterpolator(travel,guide[:,[0,2,1]])
        samples=curve(x)
        tangent=unit(curve(x,1))
        higher=np.array([0,0,1.])
        normal=unit(np.cross(higher,tangent))
        profile=np.array([[-1.3,-1.8,-88],[.1,-.33,-54],[1.37,.98,-18],
                     [3.68,1.42,8],[6.39,-.32,34],[13.9,-2.7,7],
                     [22,-2.9,-1],[25.1,-2.58,-23],[27.5,-1,-6],[31,-4.1,68]],float)
        h,w,tilt=profile[:,:,None,None].transpose(1,0,2,3)
        width=.87+.15*(x-x.mean())/np.ptp(x)
        tangentNormal=normal*np.cos(np.deg2rad(tilt))+higher*np.sin(np.deg2rad(tilt))
        pos=samples+w*normal+h*higher*width[:,None]
        rgb=np.array([.49,.72,.74,.61,.445,.403,.445,.56,.69,.54])[:,None,None]*[.967,.993,1.03]
        grid(pos*[sign,1,1]*.001,tangentNormal*[sign,1,1],rgb,'Pressed',False)
