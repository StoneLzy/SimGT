"""C190 original forged wheels and fixed carbon-ceramic calipers.

Metric Blender axes, for the matching private 2017 GT R GLB only. The donor
has a baked 1° / 1.5° camber, 12-section tyres and an atlas shared by a wheel,
barrel, tyre and rotor. Recover all four axes before applying live suspension.
The parent exports Badges@AMGGT_3 as 'OEMn Inscription Caliper' (fixed).
"""
import numpy as np
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial.transform import Rotation


def charts(uv, faces):
    # Connected UV islands, ordered by their lower-left atlas coordinate.
    v, ids = np.unique(uv.round(5), axis=0, return_inverse=True)
    t = ids.ravel()[faces]
    graph = csr_matrix((np.ones(t.size), (t.ravel(), np.roll(t, 1, axis=1).ravel())), shape=(len(v),)*2)
    _, labels = connected_components(graph, directed=False)
    chart = labels[t[:, 0]]
    assert np.array_equal(np.bincount(chart)[:8], [20, 332, 60, 4, 45, 520, 380, 112])
    return chart


def arc_corners(data, kind):
    # Retain the donor topology between spokes and across the entire tyre
    # section. Restore the circular interpolation on long chords of the
    # shoulder and the 15/30-sided brake plane. Preserve hard UV boundaries.
    p, n, u, f, c = data
    rows = np.column_stack((p, n, u, c))
    for _ in range(2):
        if kind == 'Rim' and _:break
        edges = np.sort(np.stack((f,np.roll(f,-1,axis=1)),axis=2).reshape(-1,2),axis=1)
        edges, back = np.unique(edges,axis=0,return_inverse=True)
        a,b=edges.T
        yz=rows[:,1:3]
        r=np.linalg.norm(yz,axis=1)
        cos=(yz[a]*yz[b]).sum(1)/np.maximum(r[a]*r[b],1e-10)
        threshold={'Rubber':.244,'Rim':.242,'Disc':.161}[kind]
        sel=(np.minimum(r[a],r[b])>threshold)&(cos<.996)&(cos>.857)
        if kind=='Rim':sel&=np.abs(r[a]-r[b])<.0085
        if not sel.any():break
        refs=np.full(len(a),-1,'i')
        refs[sel]=np.arange(len(rows),len(rows)+np.count_nonzero(sel))
        a,b=a[sel],b[sel]
        mid=.5*(rows[a]+rows[b])
        mid[:,1:3]*=(.5*(r[a]+r[b])/np.linalg.norm(mid[:,1:3],axis=1))[:,None]
        mid[:,3:6]/=np.maximum(np.linalg.norm(mid[:,3:6],axis=1)[:,None],1e-9)
        if kind=='Disc':
            # Do not compress the holes stamped close to the outer edge.
            flat=(np.abs(rows[a,0]-rows[b,0])<.001)&(mid[:,7]>.10)
            mid[flat,6:8]=.5+(mid[flat,6:8]-.5)*np.sqrt(2/(1+cos[sel][flat]))[:,None]
        rows=np.vstack((rows,mid))
        cut=refs[back].reshape(-1,3)
        new=[]
        for (i,j,k),(ij,jk,ki) in zip(f,cut):
            num=int(ij>=0)+int(jk>=0)+int(ki>=0)
            if num==3:
                new.extend(((i,ij,ki),(j,jk,ij),(k,ki,jk),(ij,jk,ki)))
            elif num==0:new.append((i,j,k))
            else:
                # Rotate to place a divided edge at ij and a whole one at ki.
                while ij<0 or ki>=0:
                    i,j,k=j,k,i;ij,jk,ki=jk,ki,ij
                new.append((i,ij,k))
                if num==1:new.append((ij,j,k))
                else:new.extend(((ij,j,jk),(ij,jk,k)))
        f=np.asarray(new,'i')
    return rows[:,:3],rows[:,3:6],rows[:,6:8],f,rows[:,8:]



def cap_maps():
    # These two channels are data maps, not extra game textures. The base
    # colour is deliberately flat; the inlay is in metalness B and normal XY.
    from production import fetch
    from io import BytesIO
    from PIL import Image
    import hashlib,struct,json
    raw=fetch('AMGGT').read_bytes()
    assert hashlib.sha256(raw).hexdigest()=='7b1a197813bfab7a9d9afb9682d8fc86970192af31a827c523606600f310b088'
    n=struct.unpack_from('<I',raw,12)[0]
    meta=json.loads(raw[20:20+n])
    def read(index):
        v=meta['bufferViews'][meta['images'][index]['bufferView']]
        start=28+n+v.get('byteOffset',0)
        im=Image.open(BytesIO(raw[start:start+v['byteLength']]))
        assert im.size==(512,512)
        return np.asarray(im.convert('RGB'),dtype='f')
    return read(1)[:,:,2],read(2)


def inlay(data, maps, side):
    # Re-tessellate only the original cap chart and keep its perimeter and
    # every original hard edge. Sample the actual metalness boundary along
    # each fan spoke. Use the embedded tangent normals on the raised faces.
    from scipy.ndimage import map_coordinates
    from production import normalized
    p,n,u,f,c=data;metal,normal=maps
    centre=np.argmax(np.bincount(f.ravel()))
    assert len(p)==21 and np.sum(f==centre)==20
    e=np.delete(np.arange(len(p)),centre)
    uv=u[e]-u[centre]
    e=e[np.argsort(np.arctan2(uv[:,1],uv[:,0]))]
    def rays(arr):
        t=np.linspace(0,1,48,endpoint=False)[None,:,None]
        return (arr[e,None]*(1.-t)+arr[np.roll(e,-1),None]*t).reshape(-1,arr.shape[1])
    def lookup(layer,uv):
        return map_coordinates(layer,[(1.-uv[...,1])*512-.5,uv[...,0]*512-.5],order=1)
    b=rays(u);xy=rays(p)
    radii=np.linspace(0,1,129)
    ink=lookup(metal,u[centre]+(b[:,None]-u[centre])*radii[None,:,None])
    void=ink<144
    ring=np.max(radii*void,axis=1)
    inner=np.where(void.any(axis=1),np.argmax(void,axis=1)/128.,1.)
    # Concentrate samples next to the three narrow tips. The 20 authored
    # boundary points remain a subset of this denser set of spokes.
    index=np.arange(len(inner))
    keep=(index%16==0)|((inner>.44)&(index%8==0))|((inner>.79)&(index%3==0))
    xy=xy[keep];b=b[keep]
    ring=np.clip(ring[keep],.853,.924)
    star=np.clip(inner[keep],.06,ring-.038)
    assert np.mean(star)>.16 and np.mean(star)<.55
    T=len(ring)
    # The cap itself was pared back to a 20-gon. Restore the arcs between
    # its measured corners, tapering back into the existing border.
    bound=np.linalg.norm(xy[:,1:]-p[centre,1:],axis=1)
    smooth=rays(np.linalg.norm(p[:,1:]-p[centre,1:],axis=1)[:,None])[keep,0]
    xy[:,1:]=p[centre,1:]+(xy[:,1:]-p[centre,1:])*(smooth/bound)[:,None]
    # Bronze-black enamel between polished inserts. Keep a shallow shoulder
    # under the outer rim and a smooth bevel rather than a floating decal.
    R=np.array([.59*star,star-.012,star+.008,ring-.009,ring+.009,(1.+ring)*.5,ring*0+1.])
    lift=np.asarray([.00174,.00040,0.,0.,.00027,.00118,0.])
    x=p[centre]+(xy-p[centre])[None,:,:]*R[:,:,None]
    x[:,:,0]+=side*lift[:,None]
    tx=u[centre]+(b-u[centre])[None,:,:]*R[:,:,None]
    x=np.vstack((p[[centre]],x.reshape(-1,3)));x[0,0]+=side*.00218
    tx=np.vstack((u[[centre]],tx.reshape(-1,2)))
    tangent=np.linalg.lstsq(np.c_[u,np.ones(len(u))],p,rcond=None)[0][:2]
    tangent[:,0]=0;tangent=normalized(tangent)
    maps=np.column_stack([lookup(normal[:,:,i],tx) for i in range(3)])
    local=maps/127.5-1.
    # Handedness of this source normal atlas is Y-down.
    N=normalized(local[:,0:1]*tangent[0]-local[:,1:2]*tangent[1]+local[:,2:3]*[side,0,0])
    N[0]=[side,0,0]
    # The enamel uses the same contour as the clear-coat / forged-metal mask.
    C=np.tile(np.float32([.885,.889,.893,1.]),(len(x),1))
    enamel=C[1+2*T:1+4*T,:3].reshape(2,T,3)
    enamel[:,inner[keep]<.84,:]=[.131,.141,.151]
    faces=[]
    for i in range(T):
        a=1+i;b=1+(i+1)%T
        faces.append((0,b,a))
        for r in range(len(R)-1):
            faces.extend(((a,b,a+T),(b,b+T,a+T)))
            a+=T;b+=T
    f=np.asarray(faces,'i')
    return x,N,tx,f,C

def make(body,load):
    from Registry import cars
    from geometry import rgba
    from production import normalized
    from assembly import subset
    L,W,H,wb,tf,tr,rf,rr,wf,wr=cars['AMGGT'].metres
    pivots={}
    maps=cap_maps()
    for j in range(4):
        node='OEM'+str(j)
        front=j<2;side=1 if j%2 else -1
        radius=rf if front else rr
        width=wf if front else wr
        hub=np.array([side*.5*(tf if front else tr),wb*(.5 if front else -.5),radius])
        pivots[node]=hub
        p,n,u,f=load(j)
        chart=charts(u,f)
        tyre=np.isin(chart,(1,5,7));rotor=np.isin(chart,(2,4))
        rim=~(tyre|rotor|(chart==0))
        # The rotor's rolled edge is a complete cylindrical reference. Its
        # unbalanced back face and the tyre's overlapping UVs are not.
        rim_ids=np.unique(f[chart==2])
        v=p[rim_ids]
        axis=np.linalg.eigh(np.cov(v.T))[1][:,0]
        axis*=np.sign(axis[0])
        assert axis[0]>.999 and abs(axis[1])<.00001
        rot=Rotation.align_vectors([[1.,0.,0.]],[axis])[0].as_matrix()
        q=p@rot.T
        a=q[rim_ids,1:]
        centre=np.linalg.lstsq(np.c_[np.ones(len(a)),2*a],(a*a).sum(1),rcond=None)[0][1:]
        t=np.unique(f[tyre])
        origin=np.r_[.5*(q[t,0].max()+q[t,0].min()),centre]
        q-=origin
        r=np.linalg.norm(q[:,1:],axis=1)
        # The inboard cover was exported as a coarser, oversized polygon.
        ring=np.unique(f[chart==4])
        ring=ring[r[ring]>.001]
        true_r=np.median(r[rim_ids])
        q[ring,1:]*=(true_r/r[ring])[:,None]
        # Remove only the small eccentricity of the twelve measured rings,
        # leaving the bead shape, lettering and sidewall bulge untouched.
        x=q[:,0].copy()
        bands=t[np.argsort(x[t])]
        crown=0.;count=0
        for band in np.split(bands,np.flatnonzero(np.diff(x[bands])>.0005)+1):
            ids=band[np.argsort(r[band])]
            for ring in np.split(ids,np.flatnonzero(np.diff(r[ids])>.003)+1):
                axial=np.median(x[ring]);radial=np.median(r[ring])
                assert len(ring)>12 and np.ptp(r[ring])<.002
                pick=(np.abs(x-axial)<.00032)&(np.abs(r-radial)<.0014)
                assert np.all(pick[ring]),(j,count,axial,radial,np.max(np.abs(x[ring]-axial)),np.max(np.abs(r[ring]-radial)))
                q[pick,0]=axial
                q[pick,1:]*=(radial/r[pick])[:,None]
                crown=max(crown,radial);count+=1
        assert count==12
        scale=np.array([width/np.ptp(q[t,0]),radius/crown,radius/crown])
        def lifted(a):return normalized((a@rot.T)/scale)
        def tint(col,size):return np.tile(np.array(rgba(col),'f')/255.,(size,1))
        shared=(q*scale,lifted(n),u,f,tint(0xffffff,len(u)))
        a,b,m,i,col=inlay(subset(shared,chart==0),maps,side)
        body[node,'Metal'].append((a+hub,b,m,i,col))
        for kind,mask in [('Disc',rotor),('Rubber',tyre),('Rim',rim)]:
            a,b,m,i,col=subset(shared,mask)
            if kind=='Rim':
                # Satin twin spokes, black barrel, turned rim edge and the
                # original AMG strip and three-pointed star in their own UVs.
                x=a[:,0]*side;radius_at=np.linalg.norm(a[:,1:],axis=1)
                col[:]=tint(0x898d94,1)
                col[x<width*.25]=tint(0x515357,1)
                col[(x>width*.448)&(radius_at>.254*(1 if front else 1.042))]=tint(0xefefec,1)
                col[radius_at<.041]=tint(0xdfdfde,1)
            a,b,m,i,col=arc_corners((a,b,m,i,col),kind)
            body[node,kind+'@AMGGT_0'].append((a+hub,b,m,i,col))
        for offset,kind,tone in [(0,'Badges@AMGGT_3',0xffffff),(1,'FixedBobbins',0x3c3c40),(2,'Caliper',0xefa52a)]:
            v,vn,uv,idx=load(4+3*j+offset)
            # Mirrored FR and RL brake solids in the source have inward
            # polygon order despite valid outward normals. Their labels do not.
            if j in (1,2) and offset:idx=idx[:,::-1].copy()
            body[node,kind].append(((v@rot.T-origin)*scale+hub,lifted(vn),uv,idx,tint(tone,len(v))))
    return pivots
