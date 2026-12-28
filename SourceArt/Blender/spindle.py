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
          'SVJ','Cooper','Civic','Hybrid','GT1','NSX','Swift','R8','Hako','Uno',
          'Yaris','Supra','Altezza','AMGGT','LC500','GRYaris')
joint=('FD','E36','Golf','EcoGT','LMP','MR2','SVJ','Supra','Altezza','AMGGT','LC500','GRYaris')
local_rigs=('MustangGT3', 'M4GT3', 'MaseratiGT3', 'SLS')
affected+=local_rigs
joint+=local_rigs
local_rigs=('AMGGT3', 'SupraGT300', 'CorvetteGT3', 'FerrariGT3')
affected+=local_rigs
joint+=local_rigs
local_rigs=('GT3RS', 'M3Comp')
affected+=local_rigs
joint+=local_rigs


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


def rotor_axis(p,ix):
    # The Supra GT300 has a separate 4.3 degree steering pose on the
    # front discs. Use the two complete circular end plates, never the
    # barrel, bolt heads or the diagonal slots between the annuli.
    ids,ctr,ext=pieces(p,ix)
    faces=np.bincount(ids)
    caps=np.flatnonzero((faces==18)&(ext[:,1:].min(1)>280))
    assert len(caps)==2
    sides=[p[np.unique(ix[ids==j])] for j in caps]
    assert all(len(face)==20 for face in sides)
    mean=np.array([q.mean(0) for q in sides])
    edges=np.vstack([q-c for q,c in zip(sides,mean)])
    normal=np.linalg.lstsq(edges[:,1:],edges[:,0],rcond=None)[0]
    x=mean[:,0]-mean[:,1:]@normal
    center,slope=np.linalg.solve(np.c_[np.ones(2),x],mean[:,1:])
    b,m=np.mean([ellipse(q[:,1:])[3:5] for q in sides],axis=0)
    return normal,center,slope,np.linalg.cholesky([[1,b],[b,m]])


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


def shoulders(p):
    # A cast or densely tessellated surface seldom supplies complete
    # planar loops. Use opposed contact planes to measure its axial skew,
    # independently of the width, then centre and round the envelope.
    a=np.arange(288)*np.pi/144
    dirs=np.c_[np.cos(a),np.sin(a)]
    h=.59*p[:,1:]@dirs.T
    plus=h+p[:,:1];minus=h-p[:,:1]
    sample=.5*(plus.max(0)-minus.max(0))
    q=.5*(p[plus.argmax(0)]+p[minus.argmax(0)])
    tilt=np.linalg.solve(dirs.T@q[:,1:],dirs.T@sample)
    return (tilt,*outer(p)[1:])


def unloaded_section(p,n,uv,f,tint,count=24,rows=14):
    # The SXE10 and 296 have a baked flat contact patch and a large
    # sidewall bulge. A rotating tyre needs the unloaded section. Walk
    # the original bead-to-bead contours (not just a bounding cylinder)
    # so the tread, shoulders, sidewall folds and UV seams stay intact.
    step=2*np.pi/count
    q,rev=np.unique(np.round(p,2),axis=0,return_inverse=True)
    rev=rev.ravel()
    a=np.arctan2(q[:,2],q[:,1])
    offset=np.angle(np.mean(np.exp(1j*a*count)))/count if count!=24 else 0.
    sector=np.rint((a-offset)/step).astype(int)%count
    edges=rev[f[:,[0,1,1,2,2,0]].reshape(-1,2)]
    g=np.zeros((len(q),len(q)),bool)
    g[edges[:,0],edges[:,1]]=True
    g=g|g.T
    row=np.full(len(q),-1)
    for j in range(count):
        ids=np.flatnonzero(sector==j)
        ends=ids[g[ids][:,ids].sum(1)==1]
        assert len(ends)==2 and len(ids)==rows,(count,j,len(ids),len(ends))
        k=ends[np.argmin(q[ends,0])]
        for r in range(len(ids)):
            row[k]=r
            nxt=ids[g[k,ids]&(row[ids]<0)]
            if r+1<len(ids):
                assert len(nxt)==1
                k=nxt[0]
    assert row.min()==0
    row=row[rev];sector=sector[rev]
    theta=np.arctan2(p[:,2],p[:,1])
    phase=np.median(np.angle(np.exp(1j*(theta-step*sector))))
    contour=np.c_[p[:,0],np.linalg.norm(p[:,1:],axis=1)]
    profile=np.array([np.median(contour[row==i],axis=0) for i in range(rows)])
    if count==70:
        # Preserve the loaded assembly's nominal exterior radius. A few
        # raised vertices next to the deformed footprint otherwise bias it.
        profile[:,1]*=np.max(contour[:,1])/np.max(profile[:,1])
    # Keep the lips seated as supplied. The width nominal on the
    # sidewall applies to the section, not to the rim channel.
    lateral=profile[:,0];mx=np.where(lateral<0,-lateral.min(),lateral.max())
    k=np.clip((profile[:,1]-256.)/25,0,1)
    lateral*=1+k*k*(3-2*k)*(np.ptp(p[:,0])*.5/mx-1)
    # The original normal at the former footprint also reflects this
    # flattening. Match the undistorted cross-section at each split.
    def rotate(v,b):
        c=np.cos(b);s=np.sin(b)
        return np.c_[v[:,0],c*v[:,1]-s*v[:,2],s*v[:,1]+c*v[:,2]]
    normals=rotate(n,-theta)
    good=abs(theta)<1.9
    for r in range(rows):
        a0=np.flatnonzero((row==r)&good)
        a1=np.flatnonzero((row==r)&~good)
        normals[a1]=normals[a0[(normals[a1]@normals[a0].T).argmax(1)]]
    if count==70:
        # Every 296 sector already has 35 vertices around the section.
        # Only remove the pose, with no new geometry or texture seams.
        az=step*sector+phase
        return rotate(np.c_[profile[row],theta*0],az),rotate(normals,az),uv,f,tint
    # Insert exactly three intermediate angular sections per source
    # strip. Linear chord error at the crown drops from 2.68 to 0.17 mm.
    source=np.c_[profile[row],theta*0,step*sector+phase,normals,uv,tint]
    data=list(source);tri=[];shared={}
    for pair in f.reshape(-1,2,3):
        quad=np.unique(pair)
        assert len(quad)==4 and len(np.unique(row[quad]))==2
        first=sector[quad[0]]
        if np.any(sector[quad]==(first-1)%count):first=(first-1)%count
        side=((sector[quad]-first)%count).astype(int)
        assert side.max()==1 and side.sum()==2
        edge=quad[np.argsort(2*(row[quad]-row[quad].min())+side)].reshape(2,2)
        strips=[edge[:,0]]
        for j in range(1,4):
            middle=[]
            for u,v in edge:
                key=u,v,j
                if key not in shared:
                    shared[key]=len(data)
                    t=(source[u]*(4-j)+source[v]*j)*.25
                    t[3]=source[u,3]+j*.25*step
                    data.append(t)
                middle.append(shared[key])
            strips.append(middle)
        strips.append(edge[:,1])
        # Original triangle winding and diagonal, including mirrored wheels.
        for lo,hi in zip(strips,strips[1:]):
            lookup=dict(zip(edge.ravel(),np.c_[lo,hi].ravel()))
            tri.extend([[lookup[k] for k in face] for face in pair])
    data=np.asarray(data)
    p=rotate(data[:,:3],data[:,3]);n=rotate(data[:,4:7],data[:,3])
    n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-8)
    return p,n,data[:,7:9],np.asarray(tri,'i4'),data[:,9:]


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
    # On this M4 the tyre is square to the axle, but the wheel and disc
    # have their own toe and inclination. Fit their annular edges separately.
    if base and name in joint and name!='M4GT3':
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
        elif name=='Yaris':
            disc=shoulders(p)
        elif name=='SupraGT300':
            disc=rotor_axis(p,ix)
        elif name in ('Cooper','Swift','R8','LMS','Hybrid'):
            disc=np.zeros(2),centre(p),np.zeros(2),np.eye(2)
        elif not disc:disc=base
    if name=='Yaris':base=shoulders(tyre)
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


def _register(name,dimensions):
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
            if name=='Altezza' and material.split('@')[0]=='Rubber':
                parts=[unloaded_section(*part) for part in parts]
            if name=='FerrariGT3' and material.split('@')[0]=='Rubber':
                parts=[unloaded_section(*part,count=70,rows=35) for part in parts]
            rows=[(q[:,[0,2,1]]*.001+np.array(loc),sn[:,[0,2,1]],uv,f,c) for q,sn,uv,f,c in parts]
            item=make_mesh('OEM'+str(i)+' '+material,material,rows,loc,'Road wheels')
            # A second float sRGB round trip can shift a baked AO channel
            # across an 8-bit boundary. Restore the original linear values.
            linear=np.ascontiguousarray(np.vstack([row[-1] for row in rows]),'f')
            item.data.color_attributes['Tint'].data.foreach_set('color',linear.ravel())
    scene['spindle_aligned']=True


# Measured on the actual bead, barrel and brake annulus. Do not try to
# centre a valve stem, tyre lettering, a keyed cap or caliper by AABB.
# The lists below intentionally exclude asymmetric components such as
# the R8 lip and the race prototypes' off-centre cooling hardware.
balance_parts={
    'Ferrari':('Rim','Rubber'),'R35':('Rubber',),'NSX':('Rubber',),
    'Cooper':('Rim',),'Elise':('Rim',),'LeMans':('Disc',),
    'Fit':('Rim','Rubber'),'Swift':('Rubber',),'City':('Rubber','Rim'),
    'Hako':('Rubber','Rim','Disc'),'SVJ':('Rubber',),'E30':('Rubber',),
    'Carrera':('Disc','Rim'),'Supra':('Rim',),'LC500':('Disc',),
    'GRYaris':('Rim',),
}


def brake_458(scene):
    # This older source uses "Metal" for the vented rotor AND one
    # centre-cap layer. Two surfaces share a draw but not their centre.
    # The neighbouring "Interior" material carries the emblem and nuts.
    # Correct the logo and nuts around the same centre as the bright cap.
    if scene.get('disc_register_458'):return
    for i in range(4):
        parts={}
        for ob in scene.objects:
            if ob.type!='MESH' or not ob.get('sgName','').startswith('OEM'+str(i)):continue
            key=ob['surface']
            if key not in ('Metal','Interior'):continue
            me=ob.data
            p=np.empty((len(me.vertices),3),'f');n=np.empty_like(p)
            me.vertices.foreach_get('co',p.ravel())
            me.attributes['Shading'].data.foreach_get('vector',n.ravel())
            parts[key]=(me,p[:,[0,2,1]].astype(float)*1000,n[:,[0,2,1]].astype(float))
        me,p,n=parts['Metal']
        cap=np.abs(p[:,0])>60.
        assert cap.any() and np.linalg.norm(p[cap,1:],axis=1).max()<42.
        data=outer(p[~cap])
        ring=ellipse(p[~cap,1:])
        assert ring and ring[-1]<.06 and np.linalg.norm(np.array(ring[1:3])-data[1])<.08
        circle=outer(p[cap])
        for key,(me,p,n) in parts.items():
            close=np.abs(p[:,0])>60.
            for selection,fitting in ((close,circle),(~close,data)):
                if not selection.any():continue
                q=p[selection];sn=n[selection]
                apply(q,sn,lambda x:frame(x,fitting))
                assert np.max(np.linalg.norm(q-p[selection],axis=1))<1.86
                p[selection],n[selection]=q,sn
            me.vertices.foreach_set('co',np.ascontiguousarray(p[:,[0,2,1]]*.001,'f').ravel())
            me.attributes['Shading'].data.foreach_set('vector',np.ascontiguousarray(n[:,[0,2,1]],'f').ravel())
            me.update()
    scene['disc_register_458']=True


def balance(name):
    """Remove verified residual eccentricity without moving any hub.

    The first fit uses section planes. A final radial measurement at the
    outer lip catches wheels whose barrel, spoke and lip were authored
    around slightly different axes. Apply one common affine correction
    per moving assembly to keep seams and per-material parts together.
    Discard axial slope unless the actual bead planes confirm it.
    """
    import bpy
    scene=bpy.context.scene
    if name=='Ferrari':brake_458(scene)
    if name not in balance_parts or scene.get('rolling_balance_2'):return
    groups=defaultdict(list)
    for ob in scene.objects:
        node=ob.get('sgName','')
        if ob.type!='MESH' or not node.startswith('OEM'):continue
        key=ob['surface'].partition('@')[0]
        if key not in balance_parts[name]:continue
        me=ob.data
        p=np.empty((len(me.vertices),3),'f');n=np.empty_like(p)
        me.vertices.foreach_get('co',p.ravel())
        me.attributes['Shading'].data.foreach_get('vector',n.ravel())
        groups[node[:4],key].append((me,p[:,[0,2,1]].astype(float)*1000,n[:,[0,2,1]].astype(float)))
    assert len(groups)==4*len(balance_parts[name]),(name,groups.keys())
    for (node,key),parts in groups.items():
        p=np.vstack([v for me,v,n in parts])
        radial=p[:,1:]
        hull=p[ConvexHull(radial).vertices]
        _,offset,_,metric=outer(hull)
        # On the NSX the embossed bead carries the only remaining axial
        # inclination. Keep other already square mounting faces untouched.
        slope=shoulders(p)[0] if name=='NSX' else np.zeros(2)
        # Compare the fixed support gauge against an independent ellipse
        # on the outer contour before correcting the rolling centre.
        ring=ellipse(radial)
        if ring is not None and ring[-1]<.1:
            if np.linalg.norm(np.array(ring[1:3])-offset)>.135:
                raise ValueError((name,node,key,'ambiguous axis'))
        if key=='Rubber':
            before=np.linalg.norm(radial,axis=1).max()
            after=np.linalg.norm((radial-offset)@metric,axis=1).max()
            metric*=before/after
        transform=slope,offset,np.zeros(2),metric
        for me,v,n in parts:
            old=v.copy()
            apply(v,n,lambda q:frame(q,transform))
            if np.linalg.norm(old-v,axis=1).max()>1.35:
                raise ValueError((name,node,key,'excess movement'))
            me.vertices.foreach_set('co',np.ascontiguousarray(v[:,[0,2,1]]*.001,'f').ravel())
            me.attributes['Shading'].data.foreach_set('vector',np.ascontiguousarray(n[:,[0,2,1]],'f').ravel())
            me.update()
    scene['rolling_balance_2']=True


def calibrated_tread(name,dimensions):
    """Set the unloaded rolling radius without moving the bead or hub.

    On these two sources, a footprint scaled to a standing bounding box
    left 0.66-0.82 mm of excess throughout a full turn. Keep every groove
    and the local axis, blending the correction out above the rim.
    """
    if name not in ('Ferrari','Fit'):return
    import bpy
    seen=set()
    for ob in bpy.context.scene.objects:
        node=ob.get('sgName','')
        if not node.startswith('OEM') or ob.get('surface','').partition('@')[0]!='Rubber':continue
        index=int(node[3])
        assert index not in seen
        seen.add(index)
        radius=dimensions[6+index//2]*1000
        mesh=ob.data
        p=np.empty((len(mesh.vertices),3),'f')
        normal=np.empty_like(p)
        mesh.vertices.foreach_get('co',p.ravel())
        shading=mesh.attributes['Shading'].data
        shading.foreach_get('vector',normal.ravel())
        # X is the axle in both DCC and game coordinates.
        r=np.linalg.norm(p[:,1:].astype(float),axis=1)*1000
        excess=r.max()-radius
        if abs(excess)<.001:continue
        if not 0 < excess < 1:raise ValueError((name,index,'unexpected tread radius',excess))
        def contour(q):
            length=np.linalg.norm(q[:,1:],axis=1)
            t=np.clip((length/radius-.90)/.09,0,1)
            blend=t*t*(3-2*t)
            return np.c_[q[:,0],q[:,1:]*(1-excess*blend/length)[:,None]]
        moving=r>.90*radius
        q=p[moving].astype(float)*1000
        n=normal[moving].astype(float)
        apply(q,n,contour)
        p[moving]=q*.001
        normal[moving]=n
        mesh.vertices.foreach_set('co',p.ravel())
        shading.foreach_set('vector',normal.ravel())
        mesh.update()
    assert seen==set(range(4)),(name,seen)


def register(name,dimensions):
    _register(name,dimensions)
    balance(name)
    calibrated_tread(name,dimensions)
