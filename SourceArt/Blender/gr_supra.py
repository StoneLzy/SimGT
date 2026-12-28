"""Adapt the user's road Supra A90 GLB in Blender. Local non-commercial build.
Thelightning, Toyota GR Supra, CC BY 4.0. See the embedded source credit.
From the project root, run .work/py SourceArt/Blender/gr_supra.py --out <folder>.
No network requests, donor game assets or substituted car parts.
"""
from pathlib import Path
from collections import defaultdict
import argparse, hashlib, json, struct, sys
import numpy as np
sys.path.extend(('SourceArt/Blender','SourceArt','SourceArt/Vehicles'))
import bpy, geometry as G, production as P, assembly as A
import wetkit, detail, coach_layers
from roadparts import islands
from mathutils import Vector

NAME='GRSupra'
SRC=Path('.work/vehicles/GRSupra.glb')
DIGEST='ec855d484d9ea3fbdbf63cdd51c2d48e36f5b5c68d244de00ae3bc8c393dcee4'
def original(path,dest):
    raw=path.read_bytes()
    if hashlib.sha256(raw).hexdigest()!=DIGEST:raise ValueError('The original Toyota GR Supra GLB is required')
    length=struct.unpack_from('<I',raw,12)[0]
    meta=json.loads(raw[20:20+length])
    note=meta['asset']['extras'].copy()
    assert note['source'].endswith('9231f2d5e71a43dd87603dc0b339d99d')
    note.update(localFile='toyota_gr_supra.glb',sha256=DIGEST,localOnly=True,file='',
        origin='Local user original. Artist credit and CC BY 4.0 as embedded. Underlying component provenance unconfirmed. Do not distribute.',
        changes='Metric road-going Japan RZ fitment, right-hand-drive cabin, steering and gauges, rotating hubs and brake assembly, individual dipped beams, signal and tail channels, wipers, window return separation, exhaust bores, wheelhouses, registration support, separate bolt-on wing, shading and four mesh resolutions for SimGT.')
    for j in (0,3,4,6):
        m=meta['images'][j];buf=meta['bufferViews'][m['bufferView']]
        a=28+length+buf.get('byteOffset',0)
        payload=raw[a:a+buf['byteLength']]
        assert payload.startswith(b'\x89PNG\r\n\x1a\n')
        (dest/(NAME+'_'+str(j)+'.png')).write_bytes(payload)
    return note

def source(path):
    G.reset()
    bpy.context.preferences.filepaths.use_scripts_auto_execute=False
    bpy.ops.import_scene.gltf(filepath=str(path.resolve()),import_pack_images=True,merge_vertices=False)
    bpy.context.view_layer.update()
    rows=[P.geometry(o) for o in bpy.context.scene.objects if o.type=='MESH']
    G.reset()
    assert len(rows)==93 and sum(len(g[3])for g in rows)==1443636
    assert [len(rows[j][3])for j in (0,9,18,27,39,41,52,59,68,74,90)]==[47998]*4+[62351,117339,17654,7535,31024,2592,4096]
    return rows

def colour(c):
    return np.asarray(G.rgba(c),'f4')/255.

def scale_data(rows):
    l,w,h,wb,*_=A.cars[NAME].metres
    hubs=np.array([A.box(rows[i][0])[0] for i in range(0,36,9)])
    # The tips and side skirts are factory pieces. Mirrors and lamps are
    # excluded from the measured painted shoulder and roof respectively.
    floor=min(rows[i][0][:,2].min()for i in range(0,36,9))
    scale_z=h/(rows[43][0][:,2].max()-floor)
    panels=np.vstack([rows[j][0]for j in (41,42,43,44,88)])
    height=(panels[:,2]-floor)*scale_z
    shoulder=panels[(height>.293)&(height<.750),0]
    scale_x=w/np.ptp(shoulder);centre=.5*(shoulder.min()+shoulder.max())
    front=-hubs[:2,1].mean();rear=-hubs[2:,1].mean()
    orig=np.array([-max(p[:,1].max()for p,*_ in rows[36:]),rear,front,
                   -min(p[:,1].min()for p,*_ in rows[36:])])
    bumper=wb*.5+A.fits[NAME].nose
    target=np.array([bumper-l,-wb*.5,wb*.5,bumper])
    step=np.diff(target)/np.diff(orig)
    print('Factory registration',orig,step,scale_x,scale_z,floor)
    def transform(g,interior=False):
        p,n,uv,f,c=g
        # Match the Japanese right-hand cabin. Flip only the real cockpit,
        # and keep exterior badges and lettering the same way round.
        sx=scale_x if interior else -scale_x
        pos=-p[:,1]
        idx=(pos>rear).astype(int)+(pos>front)
        n[:,0]/=sx;n[:,1]/=-step[idx];n[:,2]/=scale_z
        p[:,0]=(p[:,0]-centre)*sx;p[:,2]=(p[:,2]-floor)*scale_z
        p[:,1]=np.interp(pos,orig,target)
        return p,P.normalized(n),uv,f[:,::-1].copy() if interior else f,c
    return bumper,transform,hubs

def wheelset(body,rows,hubs,pivots):
    _,_,_,wb,tf,tr,rf,rr,wf,wr=A.cars[NAME].metres
    for index,hub in enumerate(hubs):
        side=(-1,1)[index%2]
        front=index<2
        node='OEM'+str(index)
        radius=rf if front else rr
        pivot=np.array([side*(tf if front else tr)*.5,wb*(.5 if front else -.5),radius])
        pivots[node]=pivot
        tyre=rows[9*index][0]
        # Scale each axle isotropically in its own rolling plane. The tyre
        # groove can sit at any phase. Neither the valve nor tread AABB sets
        # the rolling radius. Rotor and hub rims are concentric with that hub.
        ring=tyre[:,1:]-hub[1:]
        rolling=radius/np.linalg.norm(ring,axis=1).max()
        scales=np.array([-(wf if front else wr)/np.ptp(tyre[:,0]),-rolling,rolling])
        for j,(key,tint) in enumerate((('Rubber',0x2a292a),('Disc@GRSupra_0',0xd4d4d5),
                  ('Rim',0xb5b9bf),('Rim',0x313439),('Rim',0xc8cbd0),('Rim',0x222325),
                  ('Caliper',0xbe1415),('Caliper',0x292628),('Caliper',0xb28644))):
            p,n,u,f=rows[9*index+j]
            origin=hub.copy()
            if j in (1,3,4):origin[1:]=A.box(p)[0][1:]
            p=(p-origin)*scales+pivot
            n=P.normalized(n/scales)
            c=np.tile(colour(tint),(len(p),1))
            body[node,key].append((p,n,u,f,c))

def split_glass(g):
    # Use only the donor's outside sheet. The shader already draws both
    # sides. The folded return behind every pane belongs to the frame.
    p,n,u,f,c=g
    tag,lo,hi=islands(p,f)
    centre=(lo+hi)*.5
    side=np.abs(centre[:,0])>.5
    axis=np.zeros_like(centre)
    axis[:,0]=np.where(side,np.sign(centre[:,0]),0)
    axis[:,1]=np.where(side,0.,np.where(centre[:,1]>0,.54,-.41))
    axis[:,2]=np.where(side,.32,.87)
    tri=p[f]
    normals=P.normalized(np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]))
    facing=(normals*P.normalized(axis)[tag]).sum(1)
    pane=facing>.61
    assert len(lo)==6 and pane.sum()>8500,(len(lo),pane.sum())
    return A.subset(g,pane)

def assembly(rows):
    bumper,transform,hubs=scale_data(rows)
    body=defaultdict(list)
    pivots={'Steering':np.array(A.fits[NAME].cockpit[:3])}
    wheelset(body,rows,hubs,pivots)
    def take(j,k,tint=None,inside=False,node='Shell',pick=None):
        p,n,u,f=rows[j]
        if tint is None:tint=0xffffff if '@' in k else A.cars[NAME].colour if k=='Paint' else A.tints.get(k,0x292a2c)
        c=np.tile(colour(tint),(len(p),1))
        if pick is None:g=p.copy(),n.copy(),u.copy(),f.copy(),c
        else:
            if not np.any(pick):return
            g=A.subset((p,n,u,f,c),pick)
        g=transform(g,inside)
        if k=='Glass':g=split_glass(g)
        # Keep the driver's digital-panel support behind the game needles.
        # Its baked speed and rev indications must not remain visible.
        if j==61 and k=='Interior':g[0][:,1]+=.002
        if inside and '@GRSupra_3' in k:
            # Reflect each glyph around its own atlas bounds, not the entire
            # texture. Controls and display graphics remain readable in RHD.
            pp,nn,uv,idx,cc=g
            labels,_,_=islands(pp,idx)
            order=np.argsort(labels)
            for group in np.split(order,np.flatnonzero(np.diff(labels[order]))+1):
                use=np.unique(idx[group])
                uv[use,0]=uv[use,0].min()+uv[use,0].max()-uv[use,0]
        body[node,k].append(g)
    def classify(j,fn):
        p,n,u,f=rows[j]
        tag,lo,hi=islands(p,f)
        dest=defaultdict(list)
        for i,(m,M) in enumerate(zip(lo,hi)):
            result=fn(*((m+M)*.5),*(M-m))
            if result:dest[result if isinstance(result,tuple) else (result,)].append(i)
        for params,ids in dest.items():take(j,*params,pick=np.isin(tag,ids))
    def helm(j,k,tint=None):
        def select(x,y,z,dx,dy,dz):
            turn=.265<x<.63 and -.234<y<-.06 and .72<z<1.155
            return (('Hand' if k=='Interior' else k),tint,True,'Steering') if turn else (k,tint,True)
        classify(j,select)
    for j in (41,42,43,44,78):take(j,'Paint')
    # The GLB supplies an optional A80-style bridge on top of the RZ's
    # complete ducktail. Keep that exact bridge for the painted upgrade.
    take(88,'Paint',node='Bridge')
    for j in (37,38):take(j,'Trim',0x27282a)
    def bright(x,y,z,dx,dy,dz):
        if y>2 and z<.4:return 'Exhaust',0x9f9993
        if y>2.3 or y< -2:return 'Metal',0xd7d7d8
        if .25<x<.65 and -.23<y<0:return 'Metal',0xc5c6c8,True,'Steering'
        return 'Metal',0x939494
    classify(39,bright)
    def piano(x,y,z,dx,dy,dz):
        if .3<x<.60 and -.2<y<0:return 'Hand',0x252629,True,'Steering'
        if abs(x)<.70 and y<1.:return 'Interior',0x18191c,True
        return 'Trim',0x191b1e
    classify(40,piano)
    for j in (45,46,47):helm(j,'Interior@GRSupra_3')
    take(48,'Interior',0x1e1f21,True)
    helm(49,'Interior',0x24262a)
    take(50,'Trim',0xa60f1c)
    take(51,'Interior',0x191b1e,True)
    classify(52,lambda x,y,z,*_:('Clear',0xdee8f0)if y< -2 or abs(x)>1 else ('Interior',0x3c4247,True))
    take(53,'Interior',0x29292b,True)
    classify(54,lambda x,y,z,*_:('Indicator',0xcf6117)if y<0 else ('Reflector',0x9b1518))
    take(55,'Clear',0xdde4e7)
    take(36,'Back',0xaca9a7)
    helm(56,'Interior',0x232529)
    helm(57,'Metal',0x8c9096)
    take(58,'Interior',0x2c2d2e,True)
    take(59,'Hand@GRSupra_4',0xdbd6c9,True,'Steering')
    classify(60,lambda x,y,z,*_:('Position',0xe7ecf3)if y< -1.8 else ('Indicator',0xcf7015)if y>2 else ('Metal',0x85888a))
    classify(61,lambda x,y,z,*_:('Interior@GRSupra_3',0xffffff,True)if x<.2 else ('Interior',0x111214,True))
    def matte(x,y,z,dx,dy,dz):
        # Only the old parked pair of wiper assemblies and their pivots.
        if -1.<y<-.72 and .99<z<1.09 and dx<.72:return None
        if abs(x)<.73 and y<1:return 'Interior',0x1b1d20,True
        return 'Trim',0x242527
    classify(62,matte)
    # Black backing faces beneath the front/rear and quarter panes would
    # make the cockpit opaque. Retain only the floor and grille backing.
    classify(63,lambda x,y,z,*_:'Bottom'if z<.85 else None)
    take(64,'Interior',0xb1a79c,True)
    take(65,'Interior',0x26262a,True)
    take(66,'ClearRed',0x751119)
    take(67,'Interior',0x27292b,True)
    take(68,'Glass')
    take(69,'Carbon',0x2b2d30,True)
    take(70,'Cup',0xbcbfc2)
    take(71,'Interior',0xc3c0b4,True)
    classify(72,lambda x,y,z,*_:('Stop',0xbf1923)if y>1.9 else ('Interior',0x9d1017,True))
    helm(73,'Interior',0x29292a)
    # The blackened inner pipes run into the metal muffler. Keep the
    # chromed rolled edge and all exposed stainless exterior surfaces.
    for g in body.pop(('Shell','Exhaust')):
        p,n,u,f,c=g
        r=np.hypot(abs(p[:,0])-.52159,p[:,2]-.24720)
        core=r[f].max(1)<.039
        assert 100<core.sum()<len(f)
        body['Shell','Exhaust'].append(A.subset(g,~core))
        inside=A.subset(g,core)
        inside[4][:,:3]=np.array([.115,.107,.095])
        body['Shell','Seal'].append(inside)
    classify(74,lambda x,y,z,*_:('Bottom',0x161618)if abs(x)>.55 else ('Metal',0x49484a))
    helm(75,'Interior',0x8a171a)
    classify(76,lambda x,y,z,*_:('Indicator',0xd1dae0) if abs(x)>1.1 else ('Reflector',0x7d1518)if y>0 else ('Indicator',0xbc5816))
    take(77,'SideMirror',0x777b82)
    take(79,'Trim',0x212327)
    take(80,'Interior',0x252629,True)
    take(81,'Trim',0x191b1f)
    # 82 is the studio's promotional number board. Live plates use the
    # original bumper recess. The metal Supra script and GR crest are 39/85.
    # The inner red return is a passive reflector. Only the source's
    # moulded LED guide and its recessed red emitter carry current.
    take(83,'Reflector',0x79121b)
    take(84,'Interior',0xc3bc99,True)
    # The red backing of the GR crest in the source floats one letter
    # above its chrome surround. Seat it behind the existing R, keeping
    # the stamp and separating plane from the body panel.
    rows[85][0][:,2]-=.0364
    rows[85][0][:,1]-=.00165
    take(85,'Trim',0xd11619)
    take(86,'Cluster@GRSupra_6')
    take(87,'Interior@GRSupra_3',0xe3e4e5,True)
    take(89,'Mirror',0x878e94,True)
    # Position carries the two white front guides. Strip belongs to
    # the isolated high-mounted red stop circuit on other cars.
    take(90,'Position',0xdce9f1)
    take(91,'Seal',0x101013)
    take(92,'Low',0xdde5ef)
    return bumper,body,pivots

def match_wings(bridge,panels):
    from mathutils.bvhtree import BVHTree
    # A90 wing 0 = original factory hatch, 1 = the artist's bolt-on
    # painted bridge, 2 = the adjustable carbon blade. Never stack them.
    lip,=[o for o in bpy.context.scene.objects if o.get('sgName')=='Spoiler']
    bpy.data.objects.remove(lip,do_unlink=True)
    wing=P.make_mesh('Spoiler','Paint',bridge,(0,0,0),'Kits')
    wing.hide_set(True);wing.hide_render=True
    # The standard support feet assume a flat deck. Seat each real foot
    # on its curved shoulder, inset 12 mm for the coarser racing meshes.
    tri=np.concatenate([p[ix] for p,n,u,ix,c in panels])
    tri=tri[(tri[:,:,1].min(1)<-1.695)&(tri[:,:,2].max(1)>.76)]
    tree=BVHTree.FromPolygons(tri.reshape(-1,3).tolist(),np.arange(tri.size//3).reshape(-1,3).tolist(),all_triangles=True)
    blade,=[o for o in bpy.context.scene.objects if o.get('sgName')=='Blade']
    count=0
    for vertex in blade.data.vertices:
        x,y,z=vertex.co
        if z>=1.015:continue
        foot=tree.ray_cast((x,y,1.5),(0,0,-1),.8)[0]
        assert foot is not None and .80<foot.z<.95,(x,y,z,foot)
        vertex.co.z=foot.z-.012
        count+=1
    assert count>=16
    blade.data.update()

def gauges(body,bumper):
    original=A.dial
    def dial(m,g,p,r,colour,kind,maximum,steps,redline):
        x=.3763
        # Use a central tachometer under the instrument cowl and a small
        # secondary speedometer alongside it. Both use the stock live needles.
        if kind=='Rev':
            original(m,g,Vector((x+.021,.230,.855)),.049,0xeeeeee,kind,maximum,steps,redline)
        else:
            original(m,g,Vector((x-.079,.226,.852)),.038,0xe6ebec,kind,maximum,steps,redline)
    A.dial=dial
    try:return A.equipment(NAME,body,bumper)
    finally:A.dial=original

def build(path,out):
    out.mkdir(exist_ok=True,parents=True)
    G.DEST=G.SOURCE=out
    P.CAR_TEX=out/'CarMaps';P.CAR_TEX.mkdir(exist_ok=True)
    credit=original(path,P.CAR_TEX)
    (out/'Credit.json').write_text(json.dumps(credit,ensure_ascii=False,indent=2)+'\n')
    bumper,body,pivots=assembly(source(path))
    for (node,kind),parts in body.items():
        for j,g in enumerate(parts):
            p,n,u,f,c=g
            # The donor contains fully de-indexed clusters. Weld attributes
            # together, never across a normal split or a true texture seam.
            if len(p)<900:continue
            b=np.ascontiguousarray(np.hstack((p,n,u,c)),'f')
            _,used,rev=np.unique(b.view('V'+str(b.strides[0])).ravel(),return_index=True,return_inverse=True)
            q=p[used],n[used],u[used],np.int32(rev.ravel()[f]),c[used]
            if kind in ('Interior','Metal','Trim','Rim','Bottom') and len(f)>2800:
                q=A.compact(q,kind,NAME)
            parts[j]=q
    bridge=body.pop(('Bridge','Paint'))
    P.occlusion(body)
    for (node,key),items in body.items():
        if not items:continue
        typ=key.split('@')[0]
        group='Body'
        if node.startswith('OEM'):group='Road wheels'
        elif node=='Steering' or typ in ('Hand','Interior'):group='Cabin'
        elif typ in ('Cluster','Low','Stop','Back','Strip','Cup','Position','Indicator','Clear','ClearRed'):group='Lamps'
        elif typ=='Glass':group='Glass'
        P.make_mesh(node+' '+key,key,items,pivots.get(node,(0,0,0)),group)
    speed,rpm=gauges(body,bumper)
    match_wings(bridge,body['Shell','Paint'])
    pane=A.screen(NAME,body)
    record=dict(bumper=round(bumper,6),pane=pane,speed=speed,rpm=rpm)
    (out/'Assembly.json').write_text(json.dumps(record,default=float,indent=2)+'\n')
    wetkit.glass[NAME]=pane
    wetkit.build(NAME)
    scene=bpy.context.scene
    scene['reference_m']=list(A.cars[NAME].metres);scene['front_bumper']=bumper
    scene['spindle_aligned']=True
    bpy.data.texts.new('CREDITS').write(json.dumps(credit,ensure_ascii=False,indent=2)+'\n')
    G.save(NAME)
    coach_layers.bake(NAME,list(detail.load(NAME,out)),out)
    for suffix in ('',*detail.levels):
        pieces=list(detail.load(NAME+suffix,out))
        for ob,key,pivot,v,ix in pieces:
            assert np.isfinite(v['p']).all() and np.isfinite(v['n']).all() and ix.max()<len(v)
        print(suffix or 'Full',len(pieces),'parts')
    return record
if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source',type=Path,default=SRC)
    parser.add_argument('--out',type=Path,required=True)
    args=parser.parse_args()
    build(args.source,args.out.resolve())
