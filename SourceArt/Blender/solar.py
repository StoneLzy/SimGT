"""Make the distant sun caster from the same Blender export as the track.

Only the silhouette needs to survive. Near geometry, dynamic vehicles and
leaves with alpha cutouts use Unity's normal shadow cascades. This model is
also used by low-resolution reflection views. Run after exporting a venue:
    .work/py SourceArt/Blender/solar.py [TK SP ...]
"""
from collections import defaultdict
from pathlib import Path
import struct
import sys
from uuid import uuid4
import zlib
import meshoptimizer as mo
import numpy as np

from circuitlight import chunks, sites, dst, site_meshes, light_sites, physical_course, eifel_codes

IGNORE={"Light","Crowd","LampGlass","Uniform","Mesh","Mark","CanopyAO","Flag","Ranges",
        "Strait","Water","Lattice","MetroPanel","Safety","Kerb","Wood"}
LAND={"Field","Paddock","Asphalt","Gravel","SafetySurface"}
ARCH={"CityWall","CurtainWall","Window","SuiteGlass","Landmark"}


def weld(p, faces, cell):
    # Cluster only within a surface type, then strip degenerate and double
    # faces. The depth pass is two-sided and has no colour attributes.
    grid=np.rint(p/cell).astype(np.int64)
    key=grid[:,0]+(grid[:,1]<<20)+(grid[:,2]<<40)
    ids,take,inv=np.unique(key,return_index=True,return_inverse=True)
    points=p[take]
    f=inv.reshape(-1)[faces]
    f=f[(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,2]!=f[:,0])]
    a,b,c=points[f].transpose(1,0,2)
    n=np.cross(b-a,c-a)
    f=f[(n*n).sum(1)>.002]
    if not len(f):return points,np.empty(0,np.uint32)
    # Sort the deduplication keys only. Meshoptimizer needs consistent
    # winding even though the final depth rasterizer is double sided.
    pair=np.sort(f,axis=1)
    order=np.unique(pair[:,0]+(pair[:,1]<<21)+(pair[:,2]<<42),return_index=True)[1]
    return points,f[order].reshape(-1).astype('<u4')


def fit_hillside(vertices,indices,original,faces):
    """Keep broad simplified hills below the visible, unsimplified ground.

    A symmetric quadric tolerance can bridge a ravine with a shallow chord.
    Even a few decimetres above a sunlit slope are enough to cast isolated
    dark patches on the real terrain. Probe the original vertices, edges and
    face centres. For the offending samples find the smallest change to the
    three heights satisfying the barycentric constraint. Take the maximum
    change at shared vertices so none of the fixes cancel one another.
    The centimetre tolerance is inside the depth comparison allowance.
    """
    from embreex import rtcore_scene
    from embreex.mesh_construction import TriangleMesh
    cap=.062
    mesh=indices.reshape(-1,3)
    samples=original[faces]
    points=np.concatenate([original,samples.mean(axis=1),.5*(samples[:,0]+samples[:,1]),.5*(samples[:,0]+samples[:,2]),.5*(samples[:,1]+samples[:,2])])
    triangles=vertices[mesh]
    scene=rtcore_scene.EmbreeScene()
    shape=TriangleMesh(scene,np.ascontiguousarray(triangles,'f'))
    bias=np.zeros(len(vertices),'f')
    for i in range(0,len(points),120000):
        origins=points[i:i+120000].copy()
        origins[:,1]+=12.
        ray=np.zeros_like(origins);ray[:,1]=-1
        hit=scene.run(origins,ray,np.full(len(ray),13,dtype='f'),output=1)
        excess=12-hit['tfar']-cap
        active=(excess>0)&(hit['primID']>=0)
        if not active.any():continue
        u,v=hit['u'][active],hit['v'][active]
        w=np.stack((1.-u-v,u,v),axis=1)
        correction=w*(excess[active]/np.maximum(.3,(w*w).sum(axis=1)))[:,None]
        np.maximum.at(bias,mesh[hit['primID'][active]],correction)
    vertices[:,1]-=np.minimum(.91,bias)


def reduce_mesh(p,f,group):
    cell,limit,min_faces,error={
        'eifel_hills':(.086,.158,40000,.82),
        'trees':(.193,.924,30000,.136),'grove':(.12,1.,0,.0),'fringe':(.12,1.,0,.0),'land':(.084,.13,15000,.28),
        'hill':(.075,.129,11000,.226),'wards':(.117,.56,7800,.14),
        'deck':(.027,.296,13000,.014),'city':(.249,.55,21000,.196),'built':(.178,.315,43500,.188),'edge':(.083,.385,23000,.081)
    }[group]
    p,f=weld(p,f,cell)
    if not len(f):return p[:0],f
    target=max(min_faces,int(limit*len(f)/3))*3
    if target<len(f):
        tmp=np.empty_like(f)
        size=mo.simplify(tmp,f,p,target_index_count=target,target_error=error,
                         options=mo.SIMPLIFY_ERROR_ABSOLUTE|mo.SIMPLIFY_PRUNE)
        f=tmp[:size]
    budget={'eifel_hills':128000,'deck':34000,'built':139000,'land':32500,'hill':120000,'wards':24100,'trees':218000,'grove':165000,'fringe':54000,'city':27800,'edge':61000}[group]*3
    if len(f)>budget and group not in ('land','hill','eifel_hills','deck','edge'):
        # The sparse canopy cards and repeated armco structures are
        # disconnected. Collapse their projected footprints as clusters.
        tmp=np.empty_like(f)
        sz=mo.simplify_sloppy(tmp,f,p,target_index_count=budget,target_error=.009)
        if sz>0:f=tmp[:sz]
    used,remap=np.unique(f,return_inverse=True)
    return p[used],remap.ravel().astype('<u4')


def local_crowns(code,label,p):
    """A conifer casts a tapered shadow, never a rectangular billboard.

    Fit a profile to the occupied span of the Blender cedar and spruce
    atlas rows. Keep the serrated edge on the open flank near the driver.
    Beyond that distance a two-triangle silhouette protects the budget.
    Coordinates are fractions of the height about the card centre.
    """
    q=p.reshape(-1,4,3)
    mid=q.mean(axis=1)
    horizontal=q[:,1]-q[:,0]
    vertical=q[:,3]-q[:,0]
    alpine=label.startswith(('Mountain forest','Poplar avenue'))
    near=np.zeros(len(q),dtype=bool)
    if alpine:
        from scipy.spatial import cKDTree
        from broadcast import folder
        source=folder/(code+'.bytes')
        count=np.fromfile(source,'<i4',count=2)[1]
        road=np.fromfile(source,'<f4',count=count*15,offset=32).reshape(-1,15)
        near=cKDTree(road[::4,:2]).query(mid[:,[0,2]])[0]<489.
    # Broadleaf shrubs peak lower and wider than the tall conifers.
    if alpine:
        profile=[(0,-.415),(.225,-.174),(0,.456),(-.218,-.132)]
    else:
        profile=[(0,-.318),(.347,-.066),(.011,.371),(-.351,.04)]
    parts=[];faces=[];base=0
    def emit(choose,outline,cells):
        nonlocal base
        if not np.any(choose):return
        xy=np.float32(outline)
        v=mid[choose,None]+horizontal[choose,None]*xy[None,:,:1]+vertical[choose,None]*xy[None,:,1:]
        offsets=base+np.arange(len(v))*len(xy)
        f=offsets[:,None,None]+np.array(cells)[None,:,:]
        parts.append(v.reshape(-1,3));faces.append(f.reshape(-1,3))
        base+=v.shape[0]*v.shape[1]
    emit(~near,profile,[(0,1,2),(0,2,3)])
    spans=[(-.39,.021),(-.263,.209),(-.202,.143),(-.085,.184),(.007,.116),
           (.131,.149),(.264,.079),(.447,.009)]
    # Eight rows, two borders. The six internal strips soften the corners
    # between branches without requiring alpha sampling in the cache.
    border=[(side*w,y) for y,w in spans for side in (-1,1)]
    pairs=[face for j in range(0,len(border)-2,2) for face in ((j,j+1,j+2),(j+2,j+1,j+3))]
    emit(near,border,pairs)
    return np.concatenate(parts),np.concatenate(faces).astype('<u4')


def sunlight_sources(code):
    primary,secondary=site_meshes(code)
    yield from chunks(primary)
    # Keep the dark aggregate and the lighting test in sync with the
    # separate Blender layer loaded beside the base venue.
    if code in eifel_codes:
        for label,kind,p,f in chunks(secondary):
            if kind=='Grove':
                # The far firs and beeches are not rectangular blockers.
                # Retain the full crossed layout out to the last paired
                # billboard, then the single card drawn by the vegetation.
                cards=p.reshape(-1,4,3)
                mid=cards.mean(axis=1,keepdims=True)
                h=cards[:,1:2]-cards[:,0:1]
                v=cards[:,3:4]-cards[:,0:1]
                outline=([(0,-.415),(.225,-.174),(0,.456),(-.218,-.132)]
                         if label.startswith('Mountain forest') else
                         [(0,-.318),(.347,-.066),(.011,.371),(-.351,.04)])
                uv=np.float32(outline)
                p=(mid+h*uv[:,:1]+v*uv[:,1:]).reshape(-1,3)
                kind='EifelGrove'
            elif kind not in LAND and kind not in ('Branch','Wood'):
                label='Local • '+label
            yield label,kind,p,f
    elif code=='TK':yield from chunks(secondary)
    else:
        for label,kind,p,f in chunks(secondary):
            if kind=='Grove':
                p,f=local_crowns(code,label,p)
                kind='Fringe'
            yield 'Local • '+label,kind,p,f


def eifel_layers(p,f,group):
    # Scene-wide clustering on a 7 km site can erase the verge and
    # merge separate houses. Quantise locally inside 300 m cells; keep
    # the crossed tree cards nearest both sides of all three routes.
    from scipy.spatial import cKDTree
    from circuitlight import eifel_paths
    def compact(points,faces,budget):
        if len(faces)<=budget:return points,faces.ravel()
        ratio=budget/len(faces)
        centres=points[faces].mean(axis=1)
        key=np.floor(centres[:,0]/300.)+128*np.floor(centres[:,2]/300.)
        order=np.argsort(key,kind="stable")
        cuts=np.flatnonzero(np.diff(key[order]))+1
        # Only distant forest forms one continuous canopy. Keeping the
        # spatial sort also keeps triangles local inside the GPU index list.
        if group=='eifel_grove':cuts=[]
        verts=[];indices=[];base=0
        for ids in np.split(order,cuts):
            used,local=np.unique(faces[ids],return_inverse=True)
            q=points[used]
            tris=local.reshape(-1).astype('<u4')
            if len(tris)>24:
                out=np.empty_like(tris)
                n=mo.simplify_sloppy(out,tris,q,target_index_count=max(24,3*int(len(ids)*ratio)),target_error=.04)
                if n>0:
                    used,remap=np.unique(out[:n],return_inverse=True)
                    q,tris=q[used],remap.astype('<u4')
            verts.append(q);indices.append(tris+base);base+=len(q)
        return np.concatenate(verts),np.concatenate(indices)
    if group=='trees':return compact(p,f,86000)
    if group=='wards':
        p,f=weld(p,f,.154)
        return compact(p,f.reshape(-1,3),49500)
    cards=p.reshape(-1,4,3)
    mid=cards.mean(axis=1)
    tree=cKDTree(eifel_paths()[::4])
    near=tree.query(mid[:,[0,2]],distance_upper_bound=62)[0]<62
    assert len(p)==2*len(f) and np.array_equal(f[:2],f[-2:]-(len(p)-4))
    quad=np.arange(len(cards),dtype='<u4')[:,None,None]*4+f[:2]
    front=cards[near].reshape(-1,3)
    back=cards[~near].reshape(-1,3)
    faces=quad[:len(back)//4].reshape(-1,3)
    rear,idx=compact(back,faces,max(20000,238000-len(front)//2))
    count=len(front)//4
    return np.concatenate((front,rear)),np.concatenate((quad[:count].ravel(),idx+len(front))).astype('<u4')


def geometry(code):
    groups=defaultdict(list)
    totals=defaultdict(int)
    count=0
    for label,kind,p,f in sunlight_sources(code):
        count+=len(f)
        if kind in IGNORE or not len(f):continue
        if code=='TK' and label.startswith(('Azabu','Akabanebashi','Furukawa')) and kind!='Grove':group='wards'
        elif kind=='Fringe':group='fringe'
        elif kind=='EifelGrove':group='eifel_grove'
        elif label.startswith('Local • '):group='wards'
        elif kind=='Field' and label.endswith('Surrounding landscape'):
            group='eifel_hills' if code in eifel_codes else 'hill'
        elif kind in LAND:group='deck' if code=='DY' and kind in ('Paddock','Asphalt') else 'land'
        elif kind in ARCH:group='city'
        elif kind in ('Grove','Branch','Sugi','Spray'):
            group='trees'
            # Reduce the curved 3x3 alpha cards to their four corners.
            # Simplifying every leaf as disconnected triangles erases
            # whole rows of canopies, especially at Spa and Fuji.
            if kind=='Branch' and len(p)%9==0 and len(f)*9==len(p)*8:
                p=p.reshape(-1,9,3)[:,[0,2,6,8]].reshape(-1,3)
                f=(np.arange(len(p)//4,dtype='<u4')[:,None,None]*4+
                    np.uint32([[0,3,1],[0,2,3]])).reshape(-1,3)
            # Cross cards contain transparent sky at both sides and an
            # almost bare trunk. Only the canopy should obstruct the sun.
            if kind=='Grove' and len(p)%4==0 and len(f)*2==len(p):
                group='grove'
                q=p.reshape(-1,4,3)
                centre=q.mean(axis=1,keepdims=True)
                crown=np.ptp(q[:,:,1],axis=1)
                q[:]=centre+(q-centre)*np.float32([.536,.674,.536])
                q[:,:,1]+=crown[:,None]*.117
        else:
            group='built'
            close=code=='DY' and any(x in label for x in ('brackets','barrier','Rail and cables'))
            close|=code in eifel_codes and any(x in label for x in ('Zeitnahme','Haupttribuene','Boxengasse','Eifel crossing'))
            close|=code=='TK' and any(x in label for x in ('ramps','Upper level','gantries','podium'))
            close|=any(x in label for x in ('Pedestrian bridge','Lighting poles','Start bridge',
                                           'Trackside panels','Sabal palms','grid shell','Date palms'))
            if close:group='edge'
            # Fasteners, furniture, the narrow faces of a beam and trim.
            # Retain its two larger faces on opposite sides.
            a,b,c=p[f].transpose(1,0,2)
            n=np.cross(b-a,c-a)
            f=f[(n*n).sum(1)>(.0024 if close else .029)]
            if not len(f):continue
        groups[group].append((p,f+totals[group]))
        totals[group]+=len(p)
    out=[];faces=[];first=0
    for kind,parts in groups.items():
        vs,fs=map(np.concatenate,zip(*parts))
        if code in eifel_codes and kind in ('eifel_grove','trees','wards'):
            v,f=eifel_layers(vs,fs,kind)
        else:v,f=reduce_mesh(vs,fs,kind)
        if kind in ('hill','eifel_hills'):fit_hillside(v,f,vs,fs)
        print(code,kind,len(fs),len(f)//3,flush=True)
        out.append(v);faces.append(f+first);first+=len(v)
    vertices=np.concatenate(out)
    indices=np.concatenate(faces)
    print(code,count,'triangles to',len(indices)//3,'vertex count',len(vertices),flush=True)
    assert 500<len(vertices)<900000 and 2000<len(indices)<2030000 and indices.max()<len(vertices)
    return vertices,indices


def bake(code):
    code=physical_course(code)
    p,idx=geometry(code)
    lower=p.min(axis=0)
    scale=np.maximum(1.e-7,np.ptp(p,axis=0)/65534.)
    packed=np.uint16(np.rint((p-lower)/scale))
    error=np.max(np.abs(packed*scale+lower-p),axis=0)
    assert np.all(error<.178),(code,error)
    payload=packed.astype('<u2').tobytes()+idx.astype('<u4').tobytes()
    c=zlib.compressobj(7,zlib.DEFLATED,-15)
    header=struct.pack('<4sii6f',b'SGS1',len(p),len(idx),*lower,*scale)
    dest=dst/(code+'Solar.bytes')
    dest.write_bytes(header+c.compress(payload)+c.flush())
    meta=Path(str(dest)+'.meta')
    if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid4().hex+'\n')
    print(code,dest.stat().st_size//1024,'KiB max discretisation (cm)',np.round(error*100,3),flush=True)


if __name__=='__main__':
    for name in light_sites(sys.argv[1:] or sites):bake(name)

