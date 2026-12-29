"""Fit cutting points to actual unobstructed sight lines along steep, fenced straights."""
import numpy as np
from functools import lru_cache

def masts(track,u):
    """Low and high arm positions on the two verges and the timing gantry."""
    nodes = track.node(u)
    width = nodes[:,6]
    bank = nodes[:,7]
    high = nodes[:,2]+abs(bank)*width
    options = []
    for side in (-1,1):
        gap = nodes[:,9 if side<0 else 10] - width
        d = side*(width+np.clip(gap*.52,.7,2.65))
        off = abs(d-track.lane(u))<3.6
        post = track.point(u,d,0.)
        for h in (1.8,3.12,4.8,6.7,10.8):
            post[:,1] = high + np.where(off,max(h,5.8),h)
            options.append(post.copy())
        post = track.point(u,side*width*.68,0.)
        for h in (3.18,4.43,5.65,8.7,13.4):
            post[:,1] = high + h
            options.append(post.copy())
    post = track.point(u,0,0.)
    for h in (3.18,4.43,5.65,8.7,13.4):
        post[:,1] = high+h
        options.append(post.copy())
    return np.stack(options,axis=1).astype('<f4')


def arcs(track,u):
    nodes=track.node(u)
    high=nodes[:,2]+abs(nodes[:,7])*nodes[:,6]
    options=[]
    for sign in (-1,1):
        for gap in (5.,12.,24.,41.,62.):
            d = sign*(nodes[:,6]+gap)
            post=track.point(u,d,0.)
            for h in (5.1+gap*.14,8.+gap*.43,10.+gap*.69):
                post[:,1]=high+h
                options.append(post.copy())
    return np.stack(options,1).astype('f')

def extra(track,u):
    nodes = track.node(u)
    high = nodes[:,2]+np.abs(nodes[:,7])*nodes[:,6]
    choices=[]
    for sign in (-1,1):
        width=nodes[:,6]
        wall=nodes[:,9 if sign<0 else 10]
        for gap in (.14,1.04,wall-width-.78):
            d=sign*(width+gap)
            post = track.point(u,d,0.)
            for h in (2.2,3.7,5.3,7.58,10.2,14.25):
                post[:,1] = high+h
                choices.append(post.copy())
        for gap,h in ((2.1,3.8),(3.15,4.76),(4.68,7.73),(7.25,10.26),(9.3,12.8),(11.4,17.94),(16.,21.7),(24.8,28.)):
            post=track.point(u,sign*(width+gap),0.)
            post[:,1]=high+h
            choices.append(post)
    return np.stack(choices,1).astype('f')


def sight(track,first,at,step=2):
    n=len(at)
    # Protect interval endpoints at the north end of a timing loop.
    t=np.arange(-120,n+120)
    s=first+6*t
    s[120+n-1:]-=6*(n-1)-track.n
    nodes=track.node(s)
    speed=track.speed[s%track.n]
    roof=nodes[:,2]+abs(nodes[:,7])*nodes[:,6]+1.63
    centre=track.point(s,nodes[:,13],.76).astype('f')
    targets=[track.point(s,side*(nodes[:,6]+.115),.207).astype('f') for side in (-1,1)]
    total=[]
    m=np.arange(-84,85)
    for p in range(-20,n+20,step*12):
        origin=np.arange(p,min(p+step*12,n+20),step)
        pos=np.concatenate([func(track,s[120+origin]) for func in (masts,arcs,extra)],axis=1)
        rep=np.repeat(origin,pos.shape[1])
        eyes=pos.reshape(-1,3)
        far=rep[:,None]+m
        q=far+120
        delta=eyes[:,None,:]-centre[q]
        dist=np.maximum(.01,np.linalg.norm(delta,axis=2))
        pitch=np.arcsin(np.clip(delta[:,:,1]/dist,-1.,1.))*57.29578
        rate=np.abs(delta[:,:,0]*nodes[q,4]-delta[:,:,2]*nodes[q,3])*speed[q]/dist**2
        valid=((roof[q]<eyes[:,None,1])&(pitch<44.)&(dist>9.)&(far>=0)&(far<n)&(rate<2.5))
        for side in targets:
            a,b=np.nonzero(valid)
            v=side[q[a,b]]-eyes[a]
            length=np.linalg.norm(v,axis=1)
            mask=length<7.7
            hit=track.scene.run(eyes[a],v/length[:,None],length-.023,output=1)['primID']>=0
            mask |= hit
            valid[a[mask],b[mask]]=False
        on,off=np.nonzero(np.diff(np.pad(valid.astype('i1'),((0,0),(1,1))),axis=1))
        rows=on[::2]
        starts=off[::2];stops=off[1::2]-1
        keep=(stops-starts>=10)
        if not keep.any():continue
        rows=rows[keep]; starts=starts[keep]; stops=stops[keep]
        sums=np.c_[np.zeros(len(eyes)),np.cumsum(pitch,1)]
        means=(sums[rows,stops+1]-sums[rows,starts])/(stops+1-starts)
        total.append(np.c_[rep[rows]+m[starts],rep[rows]+m[stops],means,eyes[rows]])
    return np.vstack(total)


def masks(intervals,n):
    result=np.full((n,6),n,dtype=int)
    begin,end,angle=intervals[:,:3].T
    for j,limit in enumerate((4.85,6.3,8.3,11.2,16.6,55.)):
        idx=angle<limit
        np.minimum.at(result[:,j],end[idx].astype(int),begin[idx].astype(int))
    return np.minimum.accumulate(result[::-1],0)[::-1]


@lru_cache(maxsize=2)
def atlas_profiles(filename,near):
    """Conservative horizontal alpha spans for the camera-facing tree shader.

    Rings overshoot the opaque pixels, plus the per-vertex lean in Leaves.
    Shape, not merely rectangle size, matters near the trees by pit exit.
    """
    from PIL import Image
    alpha = np.asarray(Image.open(filename).getchannel('A'))[::-1]
    width = alpha.shape[1]//8
    assert alpha.shape[0]==4*width
    atlas = alpha.reshape(4,width,8,width).transpose(0,2,1,3).reshape(32,width,width)
    occupied = np.max((atlas>=30)*np.abs((np.arange(width)+.5)/width-.5),axis=2)
    cuts = np.array([0,.095,.17,.238,.316,.4,.5,.67,.82,1.]) if near else np.array([0.,1.])
    limits = []
    for lo,hi in zip(cuts,cuts[1:]):
        bounds = occupied[:,max(0,int(lo*width)-3):int(hi*width)+4].max(axis=1)
        limits.append(bounds*1.025+.028*hi+.004)
    # At each ring use the larger adjacent radius, so the sloped surface
    # encloses the alpha span throughout the whole intervening band.
    radius = np.maximum([limits[0],*limits],[*limits,limits[-1]]).T
    cuts[0],cuts[-1] = -.014,1.014
    theta = np.arange(8)*np.pi/4
    ring = np.stack([np.cos(theta),np.zeros(8),np.sin(theta)],axis=1)/np.cos(np.pi/8)
    faces = []
    for i in range(8):
        j=(i+1)%8
        for q in range(0,8*(len(cuts)-1),8):
            faces += [[i+q,j+q,i+8+q],[j+q,j+8+q,i+8+q]]
        if 0<i<7:
            faces += [[0,i,j],[q+8,q+8+i,q+8+j]]
    return cuts-.5,radius,ring,np.asarray(faces)


def crowns(atlas,network,name,p,rgb,uv):
    # Reconstruct the exact per-stem id used by Canopy.Plant and
    # canopyAddress. The source reader returns linear colours; the GPU
    # receives the stored 8-bit vertex tint. Keep a single card per stem.
    cards=p.reshape(-1,4,3)
    centres=.5*(cards[:,0]+cards[:,2])
    heights=cards[:,3,1]-cards[:,0,1]
    dist=network.query(centres[:,[0,2]],distance_upper_bound=260.)[0]
    keep=dist<260.
    keep[1:] &= np.linalg.norm(np.diff(centres,axis=0),axis=1)>.01
    colour=rgb[::4]
    byte=np.rint(255*np.where(colour<=.0031308,colour*12.92,1.055*colour**(1/2.4)-.055)).astype('u4')
    quadrant=np.floor(uv[::4,0]*4.).astype('u4')
    seed=byte[:,0]|(byte[:,1]<<8)|(byte[:,2]<<16)|(quadrant<<24)
    seed ^= seed>>16
    seed *= np.uint32(0x7feb352d)
    seed ^= seed>>15
    palette = ((2,2,2,2,2,2,7,3) if name.startswith('Mountain forest') else
               (4,4,4,4,3,4,5,0) if name.startswith('Shrub edge') else
               (2,2,3,3,22,2,3,0))
    group = np.asarray(palette)[seed&7]
    variant = np.where(group<8,group*4+((seed>>3)&3),group-8)
    for near in (False,True):
        k = np.flatnonzero(keep&((dist<30.)==near))
        if not len(k):continue
        levels,radii,ring,faces=atlas_profiles(atlas,near)
        radius = radii[variant[k]]*heights[k,None] + .14*np.clip(levels+.5,.1,1.)
        boxes = radius[:,:,None,None]*ring
        boxes[:,:,:,1] = heights[k,None,None]*levels[None,:,None]
        boxes += centres[k,None,None,:]
        yield boxes.reshape(len(k),-1,3)[:,faces].reshape(-1,3,3).astype('f')
