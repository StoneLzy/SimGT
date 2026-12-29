"""Bake the supplied VTX #69 livery into the existing 296's wrap UV set.

Use Blender Python from the project root. Only the team texture is retained.
Running an affine registration in model space before the closest-surface bake
avoids exchanging an entire car (or the driver's hands/glass) for a paint job.
"""
from pathlib import Path
import argparse,hashlib,struct,json,sys,tempfile
import numpy as np
import bpy
from mathutils.bvhtree import BVHTree
from scipy.ndimage import distance_transform_edt, map_coordinates
sys.path.extend(('SourceArt/Blender','SourceArt','SourceArt/Vehicles'))
import geometry as G,production as P,detail
from PIL import Image
NAME='FerrariGT3'
MAP='FerrariGT3_69'
SOURCE='ferrari_296_gt3_verstappen.com_racing.glb'
SHA='f27edefd0e8c30857b089b5fdfdaf38dff2714a5755c3576133bb4861e8bc850'

def donor(path):
    from io import BytesIO
    raw=path.read_bytes()
    if hashlib.sha256(raw).hexdigest()!=SHA:raise ValueError('Use the supplied VTX Verstappen.com Racing 296 GT3 GLB')
    length=struct.unpack_from('<I',raw,12)[0]
    j=json.loads(raw[20:20+length])
    credit=j['asset']['extras'].copy()
    credit.update(localFile=SOURCE,sha256=SHA,localOnly=True,texture=MAP,
                  adaptationLicense='https://creativecommons.org/licenses/by-nc-sa/4.0/',
                  changes='Reprojected exterior race livery onto the existing 296 GT3 wrap and rear wing. Local non-commercial use.')
    surface='EXT_Carpaint_Inst'
    m=next(x for x in j['materials'] if x['name']==surface)
    t=j['textures'][m['pbrMetallicRoughness']['baseColorTexture']['index']]['source']
    span=j['bufferViews'][j['images'][t]['bufferView']]
    offset=28+length+span.get('byteOffset',0)
    tex=np.asarray(Image.open(BytesIO(raw[offset:offset+span['byteLength']])).convert('RGB'))
    G.reset()
    bpy.context.preferences.filepaths.use_scripts_auto_execute=False
    bpy.ops.import_scene.gltf(filepath=str(path.resolve()),import_pack_images=True,merge_vertices=False)
    bpy.context.view_layer.update()
    verts=[];faces=[];uvs=[];base=0
    for o in bpy.context.scene.objects:
        if o.type!='MESH' or not o.material_slots or o.material_slots[0].material.name!=surface:continue
        p,n,u,f=P.geometry(o)
        verts.append(p);uvs.append(u);faces.append(f+base);base+=len(p)
    G.reset()
    faces=np.vstack(faces)
    assert len(faces)==78967
    # Trimmed least-squares registration of shell, wing and both doors.
    frame=np.array([[.997917,-.001452,.002310],[.001569,.982303,-.007073],[-.001868,.007247,1.030039]])
    verts=(np.vstack(verts)*[-100,-100,100])@frame+[.008182,.113038,.002199]
    return credit,tex,verts,np.vstack(uvs),faces

def rasterize(target,size):
    # Rasterize in the *receiver*'s UVs. Use triangle IDs and barycentrics,
    # so handles, doors and separate islands can cross the atlas boundaries.
    coords=np.empty((size,size,3),dtype=np.float32)
    live=np.zeros((size,size),dtype=bool)
    for o,m,p,v,f in detail.load(target):
        if m not in (b'Wrap@FerrariGT3_16',b'Factory@FerrariGT3_16'):continue
        uv=(v['uv'].astype('d')-[0.,1.])*[size,-size]+[-.5,size-.5]
        pos=v['p'][:,[0,2,1]]
        for t in f.reshape(-1,3):
            a,b,c=uv[t]
            x0=int(np.ceil(min(a[0],b[0],c[0])));y0=int(np.ceil(min(a[1],b[1],c[1])))
            x1=int(np.floor(max(a[0],b[0],c[0])));y1=int(np.floor(max(a[1],b[1],c[1])))
            if x0>x1 or y0>y1:continue
            u,vv=b-a,c-a
            det=u[0]*vv[1]-u[1]*vv[0]
            if abs(det)<1.e-9:continue
            x=np.arange(x0,x1+1)-a[0];y=np.arange(y0,y1+1)[:,None]-a[1]
            s=(x*vv[1]-y*vv[0])/det;w=(y*u[0]-x*u[1])/det
            yy,xx=np.nonzero((s>=0)&(w>=0)&(s+w<=1))
            if len(xx):
                A,B,C=pos[t]
                coords[yy+y0,xx+x0]=A+s[yy,xx,None]*(B-A)+w[yy,xx,None]*(C-A)
                live[yy+y0,xx+x0]=True
    assert live.mean()>.25
    return coords,live

def bake(path,dest,size):
    credit,image,p,uv,faces=donor(path)
    tree=BVHTree.FromPolygons(p.tolist(),faces.tolist(),all_triangles=True)
    coords,live=rasterize(NAME,size)
    tex=np.zeros((*live.shape,3),dtype='u1')
    # Sample artist UVs through the exact closest point on the donor triangle,
    # never by nearest vertex (which would smear text over large body panels).
    for y in range(0,size,64):
        block=slice(y,y+64);covered=live[block]
        if not covered.any():continue
        points=coords[block][covered]
        hits=[tree.find_nearest(t) for t in points.tolist()]
        q=np.array([h[0][:] for h in hits])
        idx=faces[[h[2] for h in hits]]
        a,b,c=p[idx].transpose(1,0,2)
        d,e=b-a,c-a
        n=np.cross(d,e);dot=lambda x,y:np.einsum('ij,ij->i',x,y)
        den=np.maximum(1.e-20,dot(n,n))
        s=dot(n,np.cross(q-a,e))/den
        w=dot(n,np.cross(d,q-a))/den
        A,B,C=uv[idx].transpose(1,0,2)
        v=(A+s[:,None]*(B-A)+w[:,None]*(C-A))%1.
        ij=[(1-v[:,1])*image.shape[0]-.5,v[:,0]*image.shape[1]-.5]
        tex[block][covered]=np.stack([map_coordinates(image[:,:,k],ij,order=1,mode='nearest') for k in range(3)],1)
        if y%512==0:print('Projected',y,'/',size,flush=True)
    # Extrude UV island boundaries for the trilinear racing mip chain.
    dist,near=distance_transform_edt(~live,return_indices=True)
    edge=(~live)&(dist<=size/180)
    tex[edge]=tex[tuple(near[:,edge])]
    dest.mkdir(exist_ok=True,parents=True)
    Image.fromarray(tex).save(dest/(MAP+'.png'))
    (dest.parent/(MAP+'.json')).write_text(json.dumps(credit,indent=2,ensure_ascii=False)+'\n')
if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source',type=Path,default=Path.home()/'Downloads'/SOURCE)
    parser.add_argument('--out',type=Path,required=True)
    parser.add_argument('--size',type=int,default=4096)
    args=parser.parse_args()
    bake(args.source,args.out,args.size)
