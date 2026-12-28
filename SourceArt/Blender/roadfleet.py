"""Per-part assignments and bodywork tools for imported road cars.

The source GLBs are hash-checked by assembly.py. Bounds below are in each
artist's native units, after turning the nose to Blender +Y. Split complete
islands at UV seams so a spoke, a lamp or a paddle never tears off its mount.
"""
import numpy as np


def yaris(o,m):
    # Remove display props, emergency beacons and the two static wipers.
    # Wetkit fits moving blades to the measured production windscreen.
    if o.startswith(('wiper_', 'Smith & Wesson','grille_siren','Cube.003_')):
        return None
    if o.startswith('steering'):
        return 'Hand@' if m=='Material.058' else 'Hand'
    if o.startswith('mmGroup215_'):return 'Caliper'
    if m in ('default_12','Material.049'):return 'Disc'
    if m=='Material.050':return 'Caliper'
    if m.startswith('object_'):return 'Rubber' if m=='object_9.001' else 'Rim'
    if m=='default_1':return 'Paint'
    if m in ('default_2','default_6'):return 'Metal'
    if m=='irvm__0':return 'SideMirror'
    if m=='default':
        # Dashboard, seat bolsters, switchgear and carpet share the same
        # source material as the exterior grille and window rubbers.
        if o.startswith('mmGroup'):
            group=int(o[7:].split('_')[0])
            if group in (188,180,179,172,95,93,92,87,84,81,70,64,61,58,57,56,55,52,16,13,2):
                return 'Interior'
        return 'Trim'
    if m=='default_4':return 'Clear'
    if m=='Material__25.001':return 'Interior@'
    if m in ('default_11','default_9','seatbelt'):return 'Interior'
    if m.startswith('Material.'):
        i=int(m[9:])
        if i in (5,7):return 'Glass'
        if i in (6,8):return None
        if i in (22,34):return 'ClearRed'
        if i in (25,42,54,55):return 'Indicator'
        if i==26:return 'Back'
        if i==3:return 'Metal'
        if i in (30,51,52,53):return 'Cluster'
        if i in (46,48):return 'Position'
        if i==47:return 'Low'
        if i==43:return 'Cup'
        if i==4:return 'Metal'
        if i==64:return 'Trim'
        if i in (56,70,71):return 'Interior@'
        if i==60:return 'Decals@'
        if i in (27,61):return None
        if i in (1,2,23,24,28,29,31,32,33,35,36,37,41,44,45,59,62,63,66,67):return 'Interior'
    raise KeyError((o,m))


lexus={
    'black1':'Interior','FrontColor':'Trim','Color_B03_1':'Trim','body':'Paint',
    'material':'Metal','material_0':'Glass','TRIMB':'Trim','hw11111110':'Metal',
    'material_8':'Carbon','material_9':'SideMirror','hlgl':'Clear','trimbl':'Trim',
    'material_12':'Low','hlmat':'Cup','under':'Bottom','material_15':'Cluster',
    'signal':'Indicator','material_17':'Cluster','tlgl':'ClearRed','Color_B03_2':'Metal',
    'exh1':'Exhaust','exh2':'Trim','exhw':'Metal','roof':'DarkRoof','material_24':'Metal',
    'auto_14':'Trim','frbmp':'Metal','ln_1':'Rim','wheel_bl':'Rim','rotor_face':'Disc',
    # The raised silver type belongs to the fixed caliper. The two tiny
    # centre medallions, unlike that type, follow the rim and hub.
    'material_30':'FixedBobbins','caliper_1':'Caliper','caliper_2':'Caliper','material_33':'Rim',
    'material_34':'Rim','material_35':'Rim','generic_tyre3':'Rubber','generic_tread2':'Rubber',
    'material_38':'Rim','material_39':'Rim','material_40':'Rim'
}


def classify(name,o,m):
    if name=='Yaris':k=yaris(o,m)
    elif name=='LC500':k=lexus[m]
    else:raise KeyError(name)
    if not k:return None,None
    if k in ('Rubber','Rim','Disc','Caliper','FixedBobbins'):return 'Wheels',k
    if k.startswith('Hand'):return 'Steering',k
    return 'Shell',k


def split(name,obj,src,family,k,g,subset,islands,tints,paint):
    p,n,uv,ix,c=g
    tags=None
    states=[]
    def set_as(mask,surface,node='Shell',col=None):
        nonlocal tags
        if tags is None:tags=np.zeros(len(ix),np.int32)
        states.append((node,surface,col))
        tags[mask]=len(states)
    def tone(v,rgb):
        v[:,:3]=np.array([(rgb>>j)&255 for j in (16,8,0)])/255.
    if name=='Yaris':
        if src in ('Material.004','Material.046','Material.047','Material.051','irvm__0'):
            ids,lo,hi=islands(p,ix)
            x,y,z=((lo+hi)[ids]*.5).T
            if src=='irvm__0':set_as(abs(x)<.3,'Mirror')
            if src=='Material.004':set_as(y<1,'Interior')
            if src=='Material.046':set_as(y<1,'Interior')
            if src=='Material.047':
                set_as(y<0,'Reflector')
                set_as((y>0)&(z<.55),'Cup')
            if src=='Material.051':set_as(abs(x)<.2,'Strip')
        if src in ('Material.023','Material.024','Material.032','Material.033','Material.037'):
            tone(c,0x9b8e7e)
        if src=='Material.041':tone(c,0xcccac1)
    elif name=='LC500':
        if src=='material_30':tone(c,0xdedfdc)
        if src=='material_33':tone(c,0x303338)
        if src=='material_34':tone(c,0xe4e7e8)
        if src in ('black1','material_9','hlmat','material_12'):
            ids,lo,hi=islands(p,ix)
            x,y,z=((lo+hi)[ids]*.5).T
            if src=='black1':
                set_as((abs(x+71.31)<62)&(abs(y-200)<24)&(abs(z-237.8)<57),'Hand','Steering')
            if src=='material_9':set_as(abs(x-36.15)<170,'Mirror')
            if src=='material_12':set_as((hi-lo)[ids,0]>50,'Position')
    if tags is None:
        yield family,k,g
        return
    for label,(node,mat,colour) in enumerate([(family,k,None),*states]):
        mask=tags==label
        if not mask.any():continue
        part=subset(g,mask)
        if label:tone(part[4],colour or (paint if mat in ('Paint','Factory') else tints.get(mat,0xffffff)))
        yield node,mat,part


def refine(g,limit):
    """Interpolate the author's smooth patches. Do not round off creases.

    At the midpoint of a cubic point-normal edge the tangent correction
    is one eighth the difference of its projected normals. Pin the open
    seams, the ends of sharp edges, and every original corner. Bound the
    displacement by both incident altitudes and the source extrema.
    """
    p,n,uv,ix,c=g
    edges=np.vstack((ix[:,[0,1]],ix[:,[1,2]],ix[:,[2,0]]))
    ends,inv,num=np.unique(np.sort(edges,axis=1),axis=0,return_inverse=True,return_counts=True)
    inv=inv.ravel()
    a,b=ends.T
    v=p[b]-p[a]
    h=np.maximum(np.linalg.norm(v,axis=1),1e-8)
    pa,pb=[np.sum(n[j]*v,axis=1) for j in (a,b)]
    dots=np.sum(n[a]*n[b],axis=1)
    strength=np.clip((dots-.45)/.45,0,1)*np.clip(1.6-3*np.maximum(abs(pa),abs(pb))/h,0,1)
    correction=(n[b]*pb[:,None]-n[a]*pa[:,None])*(strength*(num==2)*.125)[:,None]
    tri=p[ix]
    areas=np.linalg.norm(np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]),axis=1)
    low=np.full(len(a),np.inf)
    np.minimum.at(low,inv,np.tile(areas,3))
    cap=np.minimum(np.minimum(low/h*.10,h*.061),limit)
    correction*=np.minimum(1,cap/np.maximum(np.linalg.norm(correction,axis=1),1e-8))[:,None]
    def extend(q,extra=0):
        value=np.clip(.5*(q[a]+q[b])+extra,q.min(0),q.max(0))
        return np.vstack((q,value)).astype(q.dtype)
    normals=extend(n)
    normals[len(n):]/=np.maximum(np.linalg.norm(normals[len(n):],axis=1,keepdims=True),1e-9)
    keep=np.flatnonzero(np.linalg.norm(normals[len(n):],axis=1)<.5)
    normals[len(n)+keep]=n[a[keep]]
    i,j,k=ix.T
    ab,bc,ca=(len(p)+inv).reshape(3,-1)
    faces=np.array(((i,ab,ca),(ab,j,bc),(ca,bc,k),(ab,bc,ca)),dtype='i').transpose(0,2,1)
    return extend(p,correction),normals,extend(uv),faces.reshape(-1,3),extend(c)


def cap(edge,centre,curvature):
    """Glazed optical face bounded by the supplied mechanical seat (+Y)."""
    steps=len(edge)
    vertices=[centre+np.array((0,curvature,0))]
    faces=[]
    for j,r in enumerate((.225,.49,.71,.876,.96,1.)):
        current=len(vertices)
        vertices.extend(centre+r*(edge-centre)+[0,curvature*(1.-r*r),0])
        for i in range(steps):
            a=current+i;b=current+(i+1)%steps
            if not j:faces.append((0,b,a))
            else:faces.extend(((a-steps,b,a),(a-steps,b-steps,b)))
    p=np.array(vertices);f=np.int32(faces)
    tri=p[f]
    n=np.zeros_like(p)
    weighted=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    for j in range(3):np.add.at(n,f[:,j],weighted)
    n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-10)
    uv=(p[:,[0,2]]-p[:,[0,2]].min(0))/np.maximum(np.ptp(p[:,[0,2]],axis=0),1e-6)
    return p,n,uv,f,np.ones((len(p),4),'f')


def projector(body,x,y,z,width,height,rake,bulge):
    # These source projectors terminate in an annular lip. Seat a separate
    # convex inner optic inside it, tilted with the actual machined rim.
    t=np.arange(32)*(np.pi/16.)
    for sign in (-1,1):
        c=np.array([sign*x,y,z])
        edge=c+np.column_stack((width*np.cos(t),-sign*rake*width*np.cos(t),height*np.sin(t)))
        body['Shell','Low'].append(cap(edge,c,bulge))


def backlight(body,x,y,z,width,height,rake):
    """A recessed clear reverse optic, a separate circuit from the LEDs."""
    for sign in (-1,1):
        centre=np.asarray([sign*x,y,z])
        t=np.arange(24)*(-np.pi/12.)
        dx=width*.5*np.sign(np.cos(t))*np.abs(np.cos(t))**.45
        dz=height*.5*np.sign(np.sin(t))*np.abs(np.sin(t))**.45
        edge=centre+np.column_stack((dx,sign*rake*dx,dz))
        body['Shell','Back'].append(cap(edge,centre,-.0025))


def kenmeri(body,subset,islands):
    # Only the four round front lamps are sealed beams. The small lenses
    # below them and the two side markers were grouped with the headlamps.
    for g in body.pop(('Shell','Low')):
        p,n,uv,ix,c=g
        ids,lo,hi=islands(p,ix)
        x,y,z=((lo+hi)[ids]*.5).T
        beam=(abs(x)<.750)&(z>.54)&(z<.71)
        for mask,k in ((beam,'Low'),(~beam&(abs(x)<.592),'Position'),
                       (~beam&(abs(x)>=.592),'Indicator')):
            if not mask.any():continue
            packet=subset(g,mask)
            if k=='Low':
                cover=tuple(a.copy() for a in packet)
                # Retain the original moulded outer surface. Recess the
                # internal reflector more at the centre than at the lip.
                v=packet[0]
                radius=np.hypot(np.minimum(abs(abs(v[:,0])-.661),abs(abs(v[:,0])-.492)),v[:,2]-.622)
                v[:,1]-=.0017+.008*np.clip(1-(radius/.065)**2,0,1)
                body['Shell','Clear'].append(cover)
            if k=='Indicator':packet[4][:,:3]=[.857,.369,.095]
            body['Shell',k].append(packet)
    # The original rear lenses are close enough to their backing to cause
    # depth fights in a long-lens replay. Move only the hidden backing.
    for p,*_ in body['Shell','Cup@Kenmeri_15']:p[:,1]+=.0048
    for g in body['Shell','Cluster@Kenmeri_12']:
        cover=tuple(a.copy() for a in g)
        cover[0][:,1]-=.0018
        body['Shell','Clear'].append(cover)


def plate(body,title,y,z,w,h,rake,front=False):
    """Type the plate as vectors, with a fitted rim and two bolt heads."""
    from geometry import X,Y,Z,Part,Vector
    from production import bpy,geometry
    up=(Z-Y*rake).normalized()
    right=-X if front else X
    outward=right.cross(up)
    axes=(right,-outward,up)
    centre=Vector((0,y,z))
    panel=Part('Plate','Decals','Brightwork')
    panel.rounded(centre,(w+.009,.010,h+.009),.004,0x202125,axes,2)
    panel.rounded(centre+outward*.005,(w,.002,h),.00098,0xe5e3d4,axes,1)
    panel.label(title,centre+outward*.007,right*(w*.71),up*min(w*.217,h*.63),0x181b20,True)
    for k in (-1,1):
        p=centre+right*(k*w*.407)+up*(h*.316)
        panel.cyl(p,p+outward*.008,.0041,0x515358,12)
    c=np.array(panel.c,'f')/255.
    temp=panel.bake()
    body['Shell','Decals'].append((*geometry(temp),c))
    bpy.data.objects.remove(temp,do_unlink=True)


def finish(name,body,subset,islands,cfg):
    if name=='GRYaris':
        import grfour
        grfour.prepare(body)
    # Called after the axle and metre conversion, before material batching.
    if name=='Altezza':
        import altezza_trd
        altezza_trd.finish(body)
        return
    if name=='Kenmeri':kenmeri(body,subset,islands)
    if name=='LC500':
        plate(body,'LC 500',-2.326,.490,.324,.144,-.158)
        backlight(body,.562,-2.097,.828,.127,.014,.359)
        for x,y,z in [(.649,1.873,.643),(.709,1.873,.631),(.715,1.822,.675)]:
            projector(body,x,y,z,.020,.013,.257,.0065)
        # Body scale is anisotropic. Return the original elliptical grip to
        # a circular section about the steering axis without shifting its hub.
        centre=np.asarray(cfg.cockpit[:3])
        angle=cfg.cockpit[5]
        up=np.array([0,np.sin(angle),np.cos(angle)])
        T=np.diag([.966,1.,1.])-.122*np.outer(up,up)
        for p,n,*_ in body['Steering','Hand']:
            p[:]=(p-centre)@T+centre
            n[:]=n@np.linalg.inv(T)
            n[:]/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-8)
