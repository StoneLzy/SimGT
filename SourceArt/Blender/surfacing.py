"""Curvature reconstruction for the large painted and glazing panels.

The separate hand-modelled panels include duplicated vertex rings, very
long narrow triangles and several small return lips. A straight average of
normals would wipe out these creases. Fit each smooth sheet in its own
tangent frame from positions and artist gradients. Reject contributions
across a fold, through a panel gap or on the reverse side of the sheet.
The assembly stays editable in Blender and requires no per-frame compute.
"""
import numpy as np
from scipy.spatial import cKDTree

def dot(a,b):return (a*b).sum(axis=-1)
def length(v):return np.sqrt(dot(v,v))
def unit(v):return v/np.maximum(length(v)[...,None],1.e-12)
def smooth(v):
    t=np.clip(v,0,1)
    return (3-2*t)*t*t

def area_weight(p,f):
    a,b,c=p[f].transpose(1,0,2)
    area=length(np.cross(b-a,c-a))*.5
    return np.bincount(f.ravel(),np.repeat(area/3,3),minlength=len(p))

def field(p,n,f,glass):
    # A roughly uniform sampling in position/normal space keeps the many
    # vertices of window seals, letterforms and edge bevels from outweighing
    # the exterior. Use original positions even for a second fit.
    A=area_weight(p,f)
    good=np.flatnonzero(A>1.e-6)
    q=np.column_stack((p[good]*180,n[good]*32))
    _,unique=np.unique(np.rint(q),axis=0,return_index=True)
    source=good[unique]
    tree=cKDTree(p[source])
    mass=np.clip(A[source]/.0014,.16,2.4)**.573
    smoothN=n.copy()
    large=np.flatnonzero((A>2.5e-6)&(p[:,2]>.14))
    radius=.157 if glass else .103
    scale=1/radius
    for start in range(0,len(large),1024):
        k=large[start:start+1024]
        normal=n[k]
        u=unit(np.cross(normal,np.where((abs(normal[:,2])<.62)[:,None],[0,0,1],[1,0,0])))
        v=np.cross(normal,u)
        d,idx=tree.query(p[k],k=min(80,len(source)))
        near=source[idx]
        delta=(p[near]-p[k,None,:])*scale
        nn=n[near]
        x,y,z=[dot(delta,a[:,None,:]) for a in (u,v,normal)]
        axis=dot(nn,normal[:,None,:])
        gx,gy=[-dot(nn,a[:,None,:])/np.maximum(.71,axis) for a in (u,v)]
        dist=d*scale
        # On a smooth quadratic patch the displacement equals the average
        # tangent at the end points. Use this as a gap/crease detector.
        departure=np.abs(z-.5*(gx*x+gy*y))
        tol=(.0055+.017*dist+.006*dist*dist)
        w=mass[idx]*np.exp(-.929*dist*dist)*smooth((axis-.929)/.06)*smooth((1.92-dist)/.99)
        w*=1./(1+(departure/tol)**4)
        w*=smooth(d/.005)
        # Height h = a*u+b*v+(c*u²+e*v²)/2+d*u*v in this tangent frame.
        one=np.ones_like(x);zero=np.zeros_like(x)
        du=np.stack((one,zero,x,y,zero),axis=-1)
        dv=np.stack((zero,one,zero,x,y),axis=-1)
        H=np.stack((x,y,.5*x*x,x*y,.5*y*y),axis=-1)
        confidence=smooth((w.sum(axis=1)-.34)/2.53)
        wh=2.27*w/np.maximum(.092,dist*dist)
        mat=np.zeros((len(k),5,5));rhs=np.zeros((len(k),5,1))
        for F,t,factor in [(du,gx,w),(dv,gy,w),(H,z,wh)]:
            B=(factor[:,:,None]*F).transpose(0,2,1)
            mat+=B@F
            rhs+=B@t[:,:,None]
        mat+=np.diag([.412,.412,.051,.058,.051])[None,:,:]
        grad=np.linalg.solve(mat,rhs)[:,:2,0]
        correction=grad[:,0,None]*u+grad[:,1,None]*v
        # Limit changes at the transition to a tight fillet.
        limit=.069 if glass else .078
        correction*=np.minimum(1.,limit/np.maximum(.00001,length(correction)))[:,None]
        target=unit(normal-(.966*confidence)[:,None]*correction)
        smoothN[k]=target
    return smoothN

def split(p,n,uv,f,c,limit):
    # Share midpoint positions at welded seams while retaining UV islands
    # and separate normals. Split all incident triangles on the same pass.
    edge=np.sort(f[:,[0,1,1,2,2,0]].reshape(-1,2),axis=1)
    unique,remap=np.unique(edge,axis=0,return_inverse=True)
    remap=remap.ravel()
    a,b=unique.T
    L=length(p[b]-p[a])
    use=np.flatnonzero((L>limit)&(np.maximum(p[a,2],p[b,2])>.17))
    if not len(use):return p,n,uv,f,c
    a,b=unique[use].T
    dp=p[b]-p[a]
    normal=unit(n[a]+n[b])
    # Cubic Hermite midpoint of the curve through the two tangent planes.
    # Leave a multiple normal edge straight so both sides agree exactly.
    point=.5*(p[a]+p[b])
    tangent=dot(dp,n[b]-n[a])/8
    agreement=abs(dot(dp,normal))/np.maximum(1.e-6,L[use])
    sag=np.clip(tangent,-.00124,.00124)*smooth((.095-agreement)/.067)*smooth((dot(n[a],n[b])-.72)/.212)
    # Also recognise the opposite winding at an index-split seam.
    _,key=np.unique(np.rint(p*100000),axis=0,return_inverse=True)
    _,seam=np.unique(np.sort(key.ravel()[unique[use]],axis=1),axis=0,return_inverse=True)
    seam=seam.ravel()
    sag[np.bincount(seam)[seam]>1]=0
    # Never open a gap at a boundary that meets another material, e.g.
    # a bezel or weather seal. Leave long creases at their measured height.
    sag[np.bincount(remap)[use]!=2]=0
    fitted=np.clip(point+normal*(sag*.647)[:,None],p.min(0),p.max(0))
    ref=np.full(len(unique),-1,dtype=np.int32)
    ref[use]=len(p)+np.arange(len(use))
    mid=ref[remap].reshape(-1,3)
    ring=np.column_stack((f,mid))
    # Negative midpoint IDs identify unsplit sides. Rotate each triangle
    # to one of two asymmetric split templates, preserving winding.
    groups=[f[(mid<0).all(1)]]
    full=ring[(mid>=0).all(1)]
    for t in [[0,3,5],[3,1,4],[5,4,2],[3,4,5]]:groups.append(full[:,t])
    for i in range(3):
        j=(i+1)%3;k=(i+2)%3
        poly=ring[(mid[:,i]>=0)&(mid[:,j]<0)&(mid[:,k]<0)]
        groups.extend([poly[:,[i,i+3,k]],poly[:,[i+3,j,k]]])
        poly=ring[(mid[:,i]>=0)&(mid[:,j]>=0)&(mid[:,k]<0)]
        groups.extend([poly[:,[i+3,j,j+3]],poly[:,[i,i+3,j+3]],poly[:,[i,j+3,k]]])
    def blend(a0):return np.vstack((a0,(a0[a]+a0[b])*.5))
    return (np.vstack((p,fitted)),np.vstack((n,normal)),
            blend(uv),np.vstack(groups).astype(np.int32),blend(c))

def restore(keep):
    for kind in ['Paint','Glass','Factory']:
        source=keep.get(('Shell',kind),[])
        if not source:continue
        total=0;indices=[]
        for xyz,normal,uv,f,colors in source:
            indices.append(f+total);total+=len(xyz)
        p,n,uv,_,c=[np.vstack(items) for items in zip(*source)]
        f=np.vstack(indices).astype(np.int32)
        initial=len(f)
        glass=kind=='Glass'
        n0=field(p,n,f,glass)
        difference=np.rad2deg(np.arccos(np.clip(dot(n,n0),-1,1)))
        original=area_weight(p,f)
        weighted=np.sqrt((difference**2*original).sum()/original.sum())
        n=unit(n*.288+n0*.712)
        for length_limit in [.122,.082,.059]:
            p,n,uv,f,c=split(p,n,uv,f,c,length_limit)
        corrected=field(p,n,f,glass)
        n=unit(n*.46+corrected*.54)
        if glass:
            # Closed laminated glass. Its inner shell is visible on the
            # opposite side of the car, through the near pane. Preserve far
            # before near after retessellation, regardless of chunk order.
            vector=p*np.array([1.,.164,1.])-np.array([0.,0.,.825])
            outer=dot(n,vector)
            f=f[np.argsort(outer[f].mean(axis=1)>0,kind='stable')]
        keep[('Shell',kind)]=[(p,n,uv,f,c)]
        print(kind,initial,'->',len(f),'curvature fit RMS (degrees):',round(weighted,3),flush=True)
