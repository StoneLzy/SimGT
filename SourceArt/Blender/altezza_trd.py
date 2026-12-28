"""User-supplied Toyota Altezza TRD, adapted for non-commercial use under CC BY-NC 4.0.

Geometry by J5nnym1r™ / Wekfest23, Sketchfab 387db28067224e9e8417af4e4f363d86.
The upload identifies CC BY-NC 4.0, not independently verified upstream licences.
Never fetch or substitute a similarly named file. Requires Blender 4.5 LTS.
"""
from collections import defaultdict
import hashlib,json,struct
import numpy as np
from scipy.spatial.transform import Rotation

fingerprint='65432de28e37a0b1c309aedde9a750a6dc45970af3582fb140df09b17eb08f40'
# The artist's car is parked with nonzero lock, negative camber and unequal
# loading. Recover the common axes from the complete unlettered tyre rings.
# Its wheelbase, tyre size, trim and corner stance are then set by assembly.roll.
def unpose(parts):
    from assembly import box
    for tread,brake in ((209,153),(218,155),(227,154),(236,156)):
        points=parts[tread][0]
        axis=np.linalg.eigh(np.cov(np.unique(points.round(5),axis=0).T))[1][:,0]
        if axis[0]<0:axis=-axis
        assert axis[0]>.995
        rot=Rotation.align_vectors([[1,0,0]],[axis])[0].as_matrix()
        centre=box(points@rot.T)[0]
        ext=box(parts[tread-7][0]@rot.T)[0]-centre
        assert np.linalg.norm(ext[1:])<.001
        # Return bump travel to the factory stance. No rolled/posed geometry
        # survives, including the small offset on the right-front alloy.
        hub=centre@rot
        hub[2]=.016+.5*np.ptp((points@rot.T)[:,1])
        for i in [*range(tread-8,tread+1),brake]:
            p,n,u,f=parts[i]
            p[:]=p@rot.T-centre
            if i!=tread:p[:,1:]-=ext[1:]
            if i==tread-8:
                p[:,1:]-=box(p)[0][1:]
            p[:]+=hub;n[:]=n@rot.T
        if tread in (218,236):
            # On both rear wheels the caliper was placed over 30 mm outside
            # its rotor. The left one even passed through its moving spokes.
            # Re-seat it laterally across the disc, preserving the radial mount.
            pad=parts[brake][0]
            pad[:,0]+=box(parts[tread-8][0])[0][0]-box(pad)[0][0]

def read(file,texture_dir):
    import assembly as a
    raw=file.read_bytes()
    assert hashlib.sha256(raw).hexdigest()==fingerprint
    sz=struct.unpack_from('<I',raw,12)[0]
    data=json.loads(raw[20:20+sz]);offset=28+sz
    assert data['asset']['extras']['source'].endswith('387db28067224e9e8417af4e4f363d86')
    a.reset()
    a.bpy.context.preferences.filepaths.use_scripts_auto_execute=False
    a.bpy.ops.import_scene.gltf(filepath=str(file.resolve()),import_pack_images=True,merge_vertices=False)
    parts={}
    for obj in list(a.bpy.context.scene.objects):
        if obj.type!='MESH' or not len(obj.data.polygons):continue
        i=len(parts)
        p,n,u,f=a.geometry(obj)
        # Left and right are already correct after this 180 degree rotation.
        parts[i]=(p*np.array([-100.,-100.,100.]),n*np.array([-1.,-1.,1.]),u,f)
    assert len(parts)==237 and sum(len(g[3]) for g in parts.values())==405574
    # Fail early if a future exporter changes the node order.
    assert [len(parts[i][3]) for i in [0,50,59,76,166,192,209,236]]==[9000,20305,2464,448,5224,2466,2240,2240]
    a.reset()
    unpose(parts)
    body=defaultdict(list);wheels=[];used=set()
    def take(i,k,tint=None,node='Shell',mask=None):
        p,n,u,f=parts[i]
        if isinstance(k,tuple):
            k,img=k
            used.add(img);k+='@Altezza_'+str(img)
            if tint is None:tint=0xffffff
        if tint is None:tint=a.cars['Altezza'].colour if k in ('Paint','Factory') else a.tints.get(k,0xffffff)
        c=np.tile(np.asarray(a.rgba(tint),'f')/255.,(len(p),1))
        g=(p,n,u,f,c)
        if mask is not None:g=a.subset(g,mask)
        if node=='Wheels':wheels.append((k,g))
        else:body[node,k].append(g)
    # Keep the artist's actual Japanese right-hand-drive cabin, not the donor
    # interior. Only the wheel rotates. Replace fixed needles with live gauges.
    take(0,'Hand',0x8a4d29,'Steering')
    take(1,'Interior',0x262629)
    for i in [2,3]:take(i,('Badges',0))
    for i in [4,5,19,20,21,23,29,30,31,33,34,35,38]:take(i,'Interior',0x28272b)
    for i in [6,7,8,9,22,32]:take(i,'Interior',0x757678)
    take(24,'Interior',0x343435);take(25,('Badges',1))
    for i in [26,27,28,41]:take(i,'Interior',0x791e21)
    for i in [36,37]:take(i,'Interior',0x952227)
    for i in [39,40]:take(i,'SideMirror')
    for i in range(42,50):take(i,'Glass')
    # 52 is the stock RH rocker under both TRD rockers, 82 the coincident
    # inward duplicate of the windscreen, 66 the static parked wipers.
    for i in [50,51,53,54,55,165,166,176,177,185,186]:take(i,'Paint')
    take(192,'Factory')
    for i in [63,64,65,70,71,83,89,170,172,174,175,181,184,188,191,194,197]:take(i,'Trim')
    for i in [167,179,193,199,200]:take(i,'Carbon')
    for i in [67,68,69,85,86,91,162,163,164,187,198]:take(i,'Bottom')
    # Retain the exposed intake, horn pair and grille with their original
    # support parts. Omit the closed-bonnet engine internals and old plate.
    for i in [84,171,182,183,190,195]:take(i,'Metal')
    for i in [189,196]:take(i,'Trim',0xa42722)
    for i in [168,169]:take(i,('Metal',8))
    take(178,('Metal',9));take(180,'Exhaust',0xa9a8ad)
    # Reflectors and bulbs are physically separate from the outer clear covers.
    # The low-beam bowls are outboard; the inner lamps stay on their own circuit.
    for i in [56,74]:take(i,'Metal',0xb4b4b9)
    for i in [57,62]:take(i,('Indicator',4))
    for i in [58,60]:take(i,('Metal',5))
    p,_,_,f=parts[59];outer=np.abs(p[f,0].mean(1))>.546
    take(59,'Low',0xeaf3fb,mask=outer);take(59,'Cup',mask=~outer)
    take(61,'Trim',0x514743)
    for i in [72,73]:take(i,'Clear')
    take(75,('Metal',5));take(76,('Cluster',4))
    take(77,('Metal',4))
    for i in [78,79,81]:take(i,('Metal',5))
    take(80,('Back',4));take(173,('Position',5))
    for i in [153,154,155,156]:take(i,'Caliper',0xb42c22,'Wheels')
    for base in [201,210,219,228]:
        for j,(k,col) in enumerate([('Disc',None),('Rim',0x35383c),('Rim',0xb7bcc1),
                (('Rim',7),None),('Rim',0x797b7f),('Rim',0x6d7076),('Rim',0xbac0c5),
                ('Rim',0x32333a),('Rubber',None)]):
            take(base+j,k,col,'Wheels')
    texture_dir.mkdir(parents=True,exist_ok=True)
    for index in sorted(used):
        image=data['images'][index];assert image['mimeType']=='image/png'
        buf=data['bufferViews'][image['bufferView']]
        first=offset+buf.get('byteOffset',0)
        target=texture_dir/('Altezza_'+str(index)+'.png')
        payload=raw[first:first+buf['byteLength']]
        assert payload.startswith(b'\x89PNG\r\n\x1a\n')
        if not target.exists() or target.read_bytes()!=payload:target.write_bytes(payload)
    return body,wheels

def finish(body):
    from production import bpy
    from roadfleet import plate
    from assembly import subset
    # The artist's rolled lip and muffler are one stainless mesh.
    # Follow the actual canted tube. Only its inside is a sooty diffuse
    # surface. The original exterior, rounded return and weld all stay metal.
    g,=body['Shell','Exhaust']
    p,n,u,f,c=g
    axis=np.array([-.03291,.20299,-.00769])
    axis/=np.linalg.norm(axis)
    rel=p-[.48658,-2.27354,.27904]
    depth=rel@axis
    radius=np.linalg.norm(rel-depth[:,None]*axis,axis=1)
    inside=(radius[f].max(1)<.0545)&(depth[f].max(1)<.205)
    assert inside.sum()==80
    body['Shell','Exhaust']=[subset(g,~inside)]
    p,n,u,f,c=subset(g,inside)
    depth=(p-[.48658,-2.27354,.27904])@axis
    c[:,:3]=np.array([.16,.156,.15])-np.clip(depth/.2,0,1)[:,None]*.105
    # Use the existing inlet perimeter at the bottom of the pipe, 201 mm
    # inside the rolled lip. It used to look straight through the muffler
    # to its polished back. The baffle shares all original edge vertices.
    ring=np.flatnonzero(depth>.19)
    ring=ring[np.unique(np.rint(p[ring]*1e6),axis=0,return_index=True)[1]]
    assert len(ring)==40
    radial=p[ring]-p[ring].mean(0)
    ring=ring[np.argsort(np.arctan2(radial[:,2],radial[:,0]))]
    baffle=np.array([(ring[0],a,b) for a,b in zip(ring[1:-1],ring[2:])],f.dtype)
    body['Shell','Seal'].append((p,n,u,np.vstack((f,baffle)),c))
    # Keep the artist's backing frame but fit our live number panel to it.
    plate(body,'RS 200',-2.218,.756,.327,.146,0)
    # unpose has already set each wheel's axis using the actual tyre bore.
    # Do not resample this 80-segment tyre with the old Chai-specific routine.
    bpy.context.scene['spindle_aligned']=True
