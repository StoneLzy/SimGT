"""Read the relief mould of the local G80 and cut it into its original caps.

The supplied colour layer of the five discs is black. The maker's foil
is recorded in normal image 17, TEXCOORD_1. The handwheel uses the same
stamping in TEXCOORD_0. Resolve it once at build time so the active wheel
and steering pivots retain the marks. No new texture, atlas or draw call.
"""
from functools import lru_cache
from io import BytesIO
import json,struct
import numpy as np
from PIL import Image
import shapely as sh
from scipy.ndimage import label


def surface(index):
    from production import fetch
    with fetch('M3Comp').open('rb') as f:
        f.seek(12)
        data=json.loads(f.read(struct.unpack('<II',f.read(8))[0]))
        f.read(8)
        img=data['images'][data['textures'][index]['source']]
        block=data['bufferViews'][img['bufferView']]
        f.seek(block.get('byteOffset',0),1)
        return np.asarray(Image.open(BytesIO(f.read(block['byteLength']))).convert('RGB'),float)


def contours(mask,min_area):
    labels,count=label(mask)
    sizes=np.bincount(labels.ravel())
    segments=[]
    for y,row in enumerate((sizes[labels]>=min_area)&mask):
        edges=np.diff(np.r_[0,row,0])
        for i,j in zip(np.flatnonzero(edges>0),np.flatnonzero(edges<0)):
            segments.append(sh.box(i,len(mask)-y-1,j,len(mask)-y))
    united=sh.simplify(sh.union_all(segments),1.24,preserve_topology=True)
    return sh.transform(united,lambda v:v/np.array(mask.shape[::-1]))


@lru_cache(1)
def foil():
    tex=surface(17)
    # Integrate the supplied relief's two gradient components. The periodic
    # DC value is immaterial; only a single contour level is used.
    gy,gx=np.meshgrid(np.fft.fftfreq(len(tex)),np.fft.fftfreq(tex.shape[1]),indexing='ij')
    h=(np.fft.fft2(tex[:,:,0])*gx+np.fft.fft2(tex[:,:,1])*gy)*1j
    height=np.fft.ifft2(h/(2*np.pi*np.maximum(1.e-7,gx*gx+gy*gy))).real
    y,x=np.indices(height.shape)
    radius=np.hypot(x+.5-256,y+.5-256)
    lettering=contours((height<18.)&(radius>=165)&(radius<244)&(y<177),70)
    assert len(sh.get_parts(lettering))==3
    centre=sh.Point(.5,.5)
    disc=sh.buffer(centre,.313,quad_segs=10)
    blue=sh.union(sh.box(0,.5,.5,1),sh.box(.5,0,1,.5))
    black=sh.buffer(centre,.482,quad_segs=12)-sh.buffer(centre,.322,quad_segs=10)-lettering
    return [(disc&blue,0x1175bd),(disc-blue,0xf1f3f6),(black,0x101319)],0xcdd2d8


@lru_cache(1)
def tricolour():
    r,g,b=np.moveaxis(surface(59),2,0)
    return [(contours((b>150)&(r<152)&(g>92),25),0x509bc7),
            (contours((b<160)&(r<115)&(g<92),25),0x0c3562),
            (contours((r>145)&(b<106),25),0xcd1428),
            (contours((r>=142)&(r<239)&(abs(r-b)<14),25),0xe0e4e6)],0x24272b


def cast(g,reverse=False,monogram=False):
    p,n,uv,tri,c=g
    uv=uv.astype('f8')
    if reverse:uv[:,0]=1.-uv[:,0]
    forms,default=tricolour() if monogram else foil()
    chunks=[]
    def emit(code,polygon,lookup,points,normals):
        for t in sh.get_parts(sh.constrained_delaunay_triangles(polygon)):
            if t.area<1.e-9:continue
            a=np.asarray(t.exterior.coords[:3])
            b=np.column_stack((a,np.ones(3)))@lookup
            if np.linalg.det(b)<0:a=a[::-1];b=b[::-1]
            P=b@points
            N=b@normals
            N/=np.maximum(1.e-8,np.linalg.norm(N,axis=1,keepdims=True))
            rgba=np.array([code>>16,(code>>8)&255,code&255,255])/255.
            chunks.append(np.column_stack([P,N,a,np.tile(rgba,(3,1))]))
    for t in tri:
        poly=sh.Polygon(uv[t])
        if poly.area<1.e-10:continue
        lookup=np.linalg.inv(np.column_stack([uv[t],np.ones(3)]))
        for shape,colour in forms:
            if not sh.intersects(poly,shape):continue
            emit(colour,poly&shape,lookup,p[t],n[t])
            poly=poly-shape
            if poly.is_empty:break
        if not poly.is_empty:emit(default,poly,lookup,p[t],n[t])
    # Remove redundant vertices within a single plating or enamel patch.
    a,ix=np.unique(np.vstack(chunks).round(8),axis=0,return_inverse=True)
    return a[:,:3],a[:,3:6],a[:,6:8],ix.reshape(-1,3).astype('i4'),a[:,8:].astype('f4')


def bonnet(foil,panels):
    """Seat a second instance of the rear stamp on the supplied G80 hood.

    In source space the hood has a central recess of nearly 4 mm. A flat
    quad either cuts through the two folds or floats above the middle.
    Re-use the actual crest and project each cap corner down to its seat.
    """
    from embreex import rtcore_scene
    from embreex.mesh_construction import TriangleMesh
    p,n,uv,tri,c=(a.copy() for a in foil)
    world=rtcore_scene.EmbreeScene()
    shell=np.vstack([v[f] for v,_,_,f,_ in panels]).astype('f4')
    geometry=TriangleMesh(world,shell)
    # Oriented outward, read upright from the front of the car.
    a=uv[:,0]-.5;b=uv[:,1]-.5
    p[:,0]=-.0784*a
    p[:,1]=1.801-.071*b
    p[:,2]=.86
    depth=world.run(np.ascontiguousarray(p,'f4'),np.tile(np.float32([[0,0,-1]]),(len(p),1)),query='DISTANCE')
    assert np.all((depth>.44)&(depth<.53)),'G80 hood moved'
    p[:,2]-=depth
    p[:,2]+=.0019+.0014*(1.-4.*(a*a+b*b))
    n[:,0]=-.11*a
    n[:,1]=.425-.112*b
    n[:,2]=1.
    n/=np.linalg.norm(n,axis=1,keepdims=True)
    return p,n,uv,tri,c
