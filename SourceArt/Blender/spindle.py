"""Register licensed wheel assemblies to their measured axle in Blender.

The wheel mesh spins about local X in the game. Object hubs already carry
wheelbase, track and ride height. Never use the middle of a loaded tyre's
bounding box, nor assume that a source car was presented with zero steer,
camber, tyre squash or uniform authoring scale.

All fits below use millimetres in game order (lateral, up, forward). Only
OEM wheel mesh vertices, split normals and brake assignments are touched.
The existing materials, UVs, baked colours and free-standing body stay put.
"""
from collections import defaultdict
import numpy as np
from scipy.spatial import ConvexHull
from scipy.ndimage import gaussian_filter1d
from scipy.optimize import linear_sum_assignment

# Audit each set separately. For example a static valve on an otherwise
# circular rim can give a false eccentricity from a simple outline gauge.
affected=('FD','E36','E30','Mustang','Golf','EcoGT','LMS','LMP','MR2','R35',
          'SVJ','Cooper','Civic','Hybrid','GT1','NSX','Swift','R8','Hako','Uno')
joint=('FD','E36','Golf','EcoGT','LMP','MR2','SVJ')


def plane(p,ix):
    """Find the dominant family of truly circumferential edges.

    Use the slope of the bead and sidewall planes, not mass covariance.
    Dense lettering and a tyre's tread pattern can upset a PCA alignment.
    """
    f=np.sort(np.vstack([ix[:,[0,1]],ix[:,[1,2]],ix[:,[2,0]]]),axis=1)
    f=f[np.unique(f[:,0]*len(p)+f[:,1],return_index=True)[1]]
    a,b=p[f].transpose((1,0,2))
    d=b-a;u=(a+b)*.5
    h=np.linalg.norm(d[:,1:],axis=1)
    r=np.linalg.norm(u[:,1:],axis=1)
    ok=(h>6)&(r>max(.2*r.max(),28))&(np.abs(np.einsum('ij,ij->i',d[:,1:],u[:,1:]))<.18*r*h)&(np.abs(d[:,0])<.16*h)
    if ok.sum()<14:return np.zeros(2)
    e=d[ok]/h[ok,None]
    n,w=e[:,1:],e[:,0]
    rng=np.random.default_rng(17)
    i,j=rng.integers(len(n),size=(2,80))
    area=n[i,0]*n[j,1]-n[i,1]*n[j,0]
    keep=np.abs(area)>.25;i=i[keep];j=j[keep];area=area[keep]
    v=np.c_[(w[i]*n[j,1]-w[j]*n[i,1])/area,(w[j]*n[i,0]-w[i]*n[j,0])/area]
    v=np.vstack([v,[0.,0.]])
    residual=np.minimum(np.abs(n@v.T-w[:,None]),.0002)
    v=v[np.argmin(residual.sum(0))]
    for threshold in [.004,.0005,.00005,.000008]:
        keep=np.abs(n@v-w)<threshold
        if keep.sum()>=16:v=np.linalg.lstsq(n[keep],w[keep],rcond=None)[0]
    return v


def ellipse(p):
    """Fit one concentric loop. Ignore spokes, a valve and flat patches."""
    p=np.unique(p,axis=0)
    if len(p)<14 or min(np.ptp(p,axis=0))<58:return
    p=p[ConvexHull(p).vertices]
    if len(p)<14:return
    y,z=p.T
    ang=np.sort(np.arctan2(y,z))
    if np.diff(np.r_[ang,ang[0]+2*np.pi]).max()>1.15:return
    g=np.c_[2*y*z,z*z,2*y,2*z,np.ones(len(p))];target=-y*y
    w=np.ones(len(p))
    for t in (64,12,5,2,.7,.3,.1,.03,.01,.004,.002):
        b,m,c,k,h=np.linalg.lstsq(g*w[:,None],target*w,rcond=None)[0]
        if m<.7 or m>1.3 or abs(b)>.2 or h>=0:return
        q=np.array([[1,b],[b,m]])
        centre=np.linalg.solve(q,[-c,-k])
        if np.linalg.norm(centre)>40:return
        r=np.sqrt(centre@q@centre-h)
        err=np.abs(np.linalg.norm((p-centre)@np.linalg.cholesky(q),axis=1)-r)
        w=t/np.maximum(t,err)
        if max(err)<.0005:break
    return r,*centre,b,m,np.median(err)


def rings(p,n):
    x=p[:,0]-p[:,1:]@n
    ids=np.argsort(x)
    cuts=np.flatnonzero(np.diff(x[ids])>.004)+1
    ring=[]
    for sel in np.split(ids,cuts):
        if len(sel)<14 or np.ptp(x[sel])>.15:continue
        a=ellipse(p[sel,1:])
        if a:ring.append([np.mean(x[sel]),*a])
    return np.asarray(ring)


def fit(p,ix,normal=None):
    tilt=plane(p,ix) if normal is None else normal
    table=rings(p,tilt)
    if not len(table):return
    best=table[table[:,1]>=.65*table[:,1].max()]
    if len(best)<2:best=table
    subset=best[best[:,6]<np.median(best[:,6])*1.8+.006]
    if np.ptp(subset[:,0])<4:subset=best
    b,m=np.median(subset[:,4:6],axis=0)
    # Under nonuniform scale the line of ring centres need not be the
    # normal to the planes. Fit both independently before removing them.
    if np.ptp(subset[:,0])>=10:
        c,k=np.linalg.lstsq(np.c_[np.ones(len(subset)),subset[:,0]],subset[:,2:4],rcond=None)[0]
    else:c,k=np.median(subset[:,2:4],axis=0),np.zeros(2)
    if np.linalg.norm(k)>.2:return
    return tilt,c,k,np.linalg.cholesky([[1,b],[b,m]])


def frame(p,data):
    a,c,k,m=data
    x=p[:,0]-p[:,1:]@a
    yz=(p[:,1:]-x[:,None]*k-c)@m
    return np.c_[x,yz]


def correct_contact(p):
    # The E30 contains a deformed flat patch complete with tread, wear
    # edges and lateral bulge. Recover smooth envelopes while preserving
    # the local pattern. Fade displacement toward the bead at the rim.
    y,z=p[:,1:].T
    n=88
    angle=(np.arctan2(z,y)*n/(2*np.pi))%n
    r=np.hypot(y,z)
    ids=np.rint(angle).astype(int)%n
    def curve(a):
        v=np.full(n,-np.inf)
        np.maximum.at(v,ids,a)
        if not np.isfinite(v).all():raise ValueError('Incomplete tread')
        return gaussian_filter1d(v,1.32,mode='wrap')
    crown=curve(r)
    shoulder=curve(np.abs(p[:,0]))
    target=np.median(crown)
    def contact(q):
        y,z=q[:,1:].T
        r=np.hypot(y,z)
        angle=np.arctan2(z,y)*n/(2*np.pi)
        def read(a):return np.interp(angle,np.arange(n),a,period=n)
        u=np.clip((r-228)/63.,0,1)
        height=(target-read(crown))*(.18+.82*u*u*(3-2*u))
        x=q[:,0]*np.median(shoulder)/read(shoulder)
        return np.c_[x,q[:,1:]*(1.+height/r)[:,None]]
    return contact


def relax_mustang(p):
    # The upper semicircle has the original shoulder and tread profiles.
    # Pair the original opposite vertices, including the bead, and remove
    # compression at the contact patch. Retain the original topology.
    q,rev=np.unique(p,axis=0,return_inverse=True)
    test=q*[1,-1,-1]
    weights=[1,.47,1]
    cost=np.sum(((q[:,None]-test[None])*weights)**2,axis=2)
    a,b=linear_sum_assignment(cost)
    swap=q[:,1]<-.54*np.hypot(q[:,1],q[:,2])
    q[swap]=test[b[swap]]
    return q[rev.ravel()]


def outer(p):
    # A welded cap may interrupt a planar loop on the R8. Fit the complete
    # barrel silhouette using the radial support function of a convex rim.
    a=np.arange(128)*(2*np.pi/128.)
    plane=np.c_[np.cos(a),np.sin(a)]
    dirs=np.c_[np.cos(2*a),np.sin(2*a)]
    h=(p[:,1:]@plane.T).max(0)
    c=h@plane/64
    x,y=h@dirs/(64*h.mean())
    return np.zeros(2),c,np.zeros(2),np.array([[1-x,-y],[-y,1+x]])


def centre(p):
    # Fallback for the rotor's annular casting if it has no plane of
    # complete triangles, e.g. a one-sided thin disc.
    yz=p[:,1:]
    ring=ellipse(yz)
    if ring is not None and ring[-1]<.5:return np.asarray(ring[1:3])
    return .5*(yz.max(axis=0)+yz.min(axis=0))


def pieces(p,ix):
    from roadparts import islands
    ids,lo,hi=islands(p*.001,ix)
    return ids,(lo+hi)*500,(hi-lo)*1000


def brakes(name,index,key,p,ix):
    if name=='Uno' and key in ('Rim','Rubber'):
        # The two parts share an atlas. A distance test in scene space
        # cut through the annular lip on both sides. Assign the complete
        # rings at the actual bead step, in hub-local space.
        r=np.linalg.norm(p[:,1:],axis=1)
        inside=(1 if index%2 else -1)*p[ix,0].mean(1)<0
        rubber=r[ix].max(1)>np.where(inside,184.6,182.3)
        return {key:f for key,f in [('Rubber',ix[rubber]),('Rim',ix[~rubber])] if len(f)}
    if name=='GT1' and key=='Disc':return {'Caliper':ix}
    if name in ('NSX','MR2') and key=='Disc':return {'Metal':ix}
    if name=='Swift' and key=='Disc' and index<2:
        group,c,s=pieces(p,ix)
        rotor=np.linalg.norm(c[:,1:],axis=1)<20
        assert np.count_nonzero(rotor)==1 and len(c)==3
        return {'Caliper':ix[~rotor[group]],'Disc':ix[rotor[group]]}
    if key=='Rim' and name in ('Civic','GT1','R8','Hako'):
        # These complete circular rotors share the wheel's material slot
        # in the artist source. Separate the actual annuli, not spokes.
        group,c,s=pieces(p,ix)
        lo,hi,hits={'Civic':(275,288,2),'GT1':(356,402,1),
                    'R8':(340,360,1),'Hako':(284,300,1)}[name]
        disc=(s[:,1]>lo)&(s[:,1]<hi)&(abs(s[:,2]-s[:,1])<8)&(np.linalg.norm(c[:,1:],axis=1)<14)
        if disc.sum()!=hits:raise ValueError((name,index,s[disc]))
        rim=~disc[group]
        parts={'Disc':ix[disc[group]]}
        if name=='Hako':
            # Small tread islands on the right rear wheel were grouped by
            # their height, confusing short patches of rubber with alloy.
            tread=np.linalg.norm(p[:,1:],axis=1)[ix].min(1)>280
            if np.any(tread):
                parts['Rubber']=ix[tread]
                rim&=~tread
        parts['Rim']=ix[rim]
        return parts
    return {key:ix}


def apply(p,n,fn):
    # Correct original split normals by the normal matrix of the fit.
    # A local Jacobian also handles the E30's varying deformation.
    original=p.copy()
    p[:]=fn(original)
    e=np.eye(3)*.0001
    jac=np.stack([(fn(original+d)-fn(original-d))/.0002 for d in e],axis=1)
    if np.min(np.linalg.det(jac))<.14:raise ValueError("Inverted wheel surface")
    n[:]=np.linalg.solve(jac,n[:,:,None])[:,:,0]
    n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-8)


def adjust(name,index,data,radius,width):
    # p and n have already been converted to axle coordinates. A separate
    # registration is used where the artist supplied different axle centres
    # for brakes, rims or tyres. Lock the stationary caliper to its disc.
    def find(kind):
        return next(((p,ix) for k,p,n,ix in data if k==kind),None)
    if name in ('GT1','Hako','Uno'):return
    tyre,faces=find('Rubber')
    hub,hf=find('Rim')
    base=None;rim=None;disc=None;contact=None
    if name in joint or name in ('Mustang','Civic','E30'):
        if name=='E30':
            base=fit(hub,hf)
            contact=correct_contact(frame(tyre,base))
        else:
            base=fit(tyre,faces)
        if base is None:raise ValueError((name,index,'tyre'))
    if name not in ('Swift','NSX'):
        rim=fit(hub,hf)
        if rim is None:raise ValueError((name,index,'rim'))
    if base and name in joint:
        # Keep the same cross-section and spindle for the front and rear
        # rim edges, with the independently measured centre of the rim.
        a,c,k,m=base
        rim=a,rim[1],k,m
    rotor=find('Disc') or find('Rotor')
    if rotor:
        p,ix=rotor
        disc=fit(p,ix)
        if name in ('E30','Mustang','LMP','Civic'):
            a,c,k,m=base
            disc=rim if name=='Civic' else (a,rim[1] if name=='E30' else disc[1],k,m)
        elif name in ('Cooper','Swift','R8','LMS','Hybrid'):
            disc=np.zeros(2),centre(p),np.zeros(2),np.eye(2)
        elif not disc:disc=base
    if name=='Mustang':
        a,c,k,m=base
        if index>=2:
            # The bead touches the separate lip and has a different
            # longitudinal centre. Use the actual outer tread rings.
            table=rings(tyre,a)
            c=np.median(table[table[:,1]>.99*table[:,1].max(),2:4],axis=0)
            k=np.zeros(2);base=a,c,k,m
        rim=a,rim[1],k,m
    if name in ('Swift','NSX'):
        # On these stamped barrels the spokes interrupt most coplanar
        # rings. Measure the mean of two opposed shoulders over a full
        # turn to recover the remaining axial slope.
        a=np.arange(144)*np.pi/72
        dirs=np.c_[np.cos(a),np.sin(a)]
        h=.59*hub[:,1:]@dirs.T
        plus=h+hub[:,:1];minus=h-hub[:,:1]
        sample=.5*(plus.max(0)-minus.max(0))
        q=.5*(hub[plus.argmax(0)]+hub[minus.argmax(0)])
        tilt=np.linalg.solve(dirs.T@q[:,1:],dirs.T@sample)
        rim=tilt,outer(hub)[1],np.zeros(2),np.eye(2)
        if name=='NSX':base=None
    if name=='R8':
        # Irregular spoke lips are not an ellipse. Align the barrel centre
        # without shearing the wheel according to an asymmetric logo.
        rim=outer(hub)
    def local(q,fit):
        return frame(q,fit) if fit else q
    t=local(tyre,base)
    if name=='Mustang':t=relax_mustang(t)
    if contact:t=contact(t)
    scale=1.;side=1.;mid=0.
    if base:
        mid=(t[:,0].min()+t[:,0].max())*.5
        side=width/np.ptp(t[:,0])
        scale=radius/np.linalg.norm(t[:,1:],axis=1).max()
    if not .91<scale<1.09 or not .89<side<1.34:raise ValueError((name,index,side,scale))
    def metric(q):
        return np.c_[(q[:,0]-mid)*side,q[:,1:]*scale]
    for key,p,n,ix in data:
        info=base if key=='Rubber' else disc if key in ('Disc','Rotor','Caliper','FixedBobbins') else rim
        if info is None:continue
        def move(q):
            z=frame(q,info)
            if key=='Rubber' and contact:z=contact(z)
            return metric(z)
        apply(p,n,move)
        if key=='Rubber' and name=='Mustang':p[:]=metric(t)
        if key=='Rim' and name=='Mustang':
            # Front and back lips, spokes and centre cap were posed
            # independently, up to 13 mm apart even after de-camber.
            ids,centres,_=pieces(p,ix)
            for j in range(len(centres)):
                sel=np.unique(ix[ids==j])
                p[sel,1:]-=centre(p[sel])


def register(name,dimensions):
    import bpy
    from production import make_mesh
    if name not in affected:return
    scene=bpy.context.scene
    if scene.get('spindle_aligned'):return
    sets=defaultdict(list)
    for ob in scene.objects:
        if ob.type=='MESH' and ob.get('sgName','').startswith('OEM'):
            sets[int(ob['sgName'][3])].append(ob)
    if len(sets)!=4:raise ValueError((name,sets.keys()))
    for i,objs in sets.items():
        target=defaultdict(list);working=[]
        loc=objs[0].location.copy()
        for ob in objs:
            assert (ob.location-loc).length<1e-6
            label=ob['surface'].split('@')[0]
            me=ob.data
            me.calc_loop_triangles()
            count=len(me.vertices)
            p=np.empty((count,3),'f');n=np.empty_like(p)
            me.vertices.foreach_get('co',p.ravel())
            me.attributes['Shading'].data.foreach_get('vector',n.ravel())
            ix=np.empty((len(me.loop_triangles),3),'i4')
            me.loop_triangles.foreach_get('vertices',ix.ravel())
            uv=np.zeros((count,2),'f');v=np.zeros((len(me.loops),2),'f')
            indices=np.empty(len(me.loops),'i4')
            me.loops.foreach_get('vertex_index',indices)
            me.uv_layers.active.data.foreach_get('uv',v.ravel());uv[indices]=v
            tint=np.empty((count,4),'f')
            me.color_attributes['Tint'].data.foreach_get('color',tint.ravel())
            p=p[:,[0,2,1]].astype(float)*1000;n=n[:,[0,2,1]].astype(float)
            pieces=brakes(name,i,label,p,ix)
            assert sum(len(val) for val in pieces.values())==len(ix)
            for k,f in pieces.items():
                sel=np.unique(f)
                remap=np.empty(len(p),np.int32);remap[sel]=np.arange(len(sel))
                q=p[sel];sn=n[sel];tri=remap[f]
                channel=ob['surface'].partition('@')[2]
                material=k+('@'+channel if channel else '')
                target[material].append((q,sn,uv[sel],tri,tint[sel]))
                working.append((k,q,sn,tri))
        adjust(name,i,working,dimensions[6+(i//2)]*1000,dimensions[8+(i//2)]*1000)
        for ob in objs:
            mesh=ob.data
            bpy.data.objects.remove(ob,do_unlink=True)
            if not mesh.users:bpy.data.meshes.remove(mesh)
        for material,parts in target.items():
            rows=[(q[:,[0,2,1]]*.001+np.array(loc),sn[:,[0,2,1]],uv,f,c) for q,sn,uv,f,c in parts]
            item=make_mesh('OEM'+str(i)+' '+material,material,rows,loc,'Road wheels')
            # A second float sRGB round trip can shift a baked AO channel
            # across an 8-bit boundary. Restore the original linear values.
            linear=np.ascontiguousarray(np.vstack([row[-1] for row in rows]),'f')
            item.data.color_attributes['Tint'].data.foreach_set('color',linear.ravel())
    scene['spindle_aligned']=True
