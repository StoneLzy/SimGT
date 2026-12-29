"""Rig the two local S30 models in Blender. Inputs stay on the owner's machine.
.work/py SourceArt/Blender/fairlady.py --out .work/Nissan/out [Z432 Z240]

Use the exact supplied GLBs. The node numbers refer to the mesh objects in
the approved files, so a visually similar re-export needs a new calibration.
All measurements here are in Blender, nose +Y, height +Z and driver on +X.
"""
from pathlib import Path
import argparse, hashlib, io, json, math, struct, sys
from collections import defaultdict

import numpy as np
from PIL import Image
sys.path.extend(('SourceArt/Blender','SourceArt','SourceArt/Vehicles'))
import bpy, geometry as G, production as P, assembly as A
import wetkit, detail, coach_layers
from roadparts import islands
from components import Components
from instruments import dial

sources={
    'Z432':('1969_nissan_fairlady_z_432.glb','3c329427add633f295587c2e7437828d3fffe4ad0d3039f2b0e5d404be927791'),
    'Z240':('nissan_fairlady_z_s30240z_1978.glb','50a69b24421280aab9bf2ec1074caac86aafa76a63a90f17ce4177da493fac8f'),
}

def write_json(path,obj):
    path.write_text(json.dumps(obj,default=float,ensure_ascii=False,indent=2)+'\n')

def read(name,path,out):
    filename,digest=sources[name]
    raw=path.read_bytes()
    if hashlib.sha256(raw).hexdigest()!=digest:
        raise ValueError('Unexpected source geometry for '+name)
    size=struct.unpack_from('<I',raw,12)[0]
    doc=json.loads(raw[20:20+size])
    credit=doc['asset']['extras'].copy()
    credit.update(localFile=filename,sha256=digest,localOnly=True,file='',
        adaptationLicense=credit['license'].split('(')[1].strip(')').replace('http:','https:'),
        origin='Local user GLB. Keep embedded credit and terms. Component provenance not independently verified. Local use only.',
        changes='Register shell to axles, rig wheels, brakes, steering and gauges. Separate paint, glass, mirrors, lamps and spoiler. Replace fixed wipers with working blades and bake lower detail meshes. '+
        ('Remove overlapping illuminated lamp states.' if name=='Z432' else 'Remove both display plates for in-game plates. Retain modified fenders, spoiler, roll cage and wheels.'))
    G.reset()
    bpy.context.preferences.filepaths.use_scripts_auto_execute=False
    bpy.ops.import_scene.gltf(filepath=str(path.resolve()),import_pack_images=True,merge_vertices=False)
    bpy.context.view_layer.update()
    # Remove the OBJ scene offset on the modified car. The artist wheelbase
    # is used only for a first metric pass. Each hub is fitted exactly below.
    origin,scale=([0,-.01394,.0001],2.305/2.3159) if name=='Z432' else ([1.48122,-.73293,.5053],2.305/1.57797)
    rows=[]
    for ob in bpy.context.scene.objects:
        if ob.type!='MESH':continue
        p,n,u,f=P.geometry(ob)
        rows.append(((p-origin)*[-scale,-scale,scale],n*[-1,-1,1],u,f))
    assert len(rows)==(63 if name=='Z432' else 44)
    G.reset()
    def texture(i):
        view=doc['bufferViews'][doc['images'][i]['bufferView']]
        a=28+size+view.get('byteOffset',0)
        data=raw[a:a+view['byteLength']]
        key=name+'_'+str(i)
        dst=out/(key+'.png')
        if name=='Z240' and i==5:
            # The script badge is supplied as a monochrome coverage mask,
            # without an alpha channel. Bind it as coverage on the brightwork.
            mask=Image.open(io.BytesIO(data)).convert('L')
            tex=Image.new('RGBA',mask.size,(219,221,223,255))
            tex.putalpha(mask)
            tex.save(dst)
        elif data.startswith(b'\x89PNG'):dst.write_bytes(data)
        else:Image.open(io.BytesIO(data)).save(dst)
        return key
    return rows,credit,texture

def subset(g,mask):
    p,n,u,f=g
    ids,ix=np.unique(f[mask].ravel(),return_inverse=True)
    return p[ids],n[ids],u[ids],ix.reshape((-1,3))

def lens_split(g,border):
    """Intersect the lower lens triangles with the amber/white mould line.
    The two functions share an atlas and in places even share a triangle.
    Retain the boundary on both meshes so the reversing light cannot bleed.
    """
    p,n,u,f=g
    data=np.column_stack((p,n,u))
    for side in (-1,1):
        keep=(u[:,0]-border)*side>=0
        inside=keep[f].sum(axis=1)
        points=[];tri=[]
        for face in f[inside>0]:
            ring=[]
            for a,b in zip(face[[2,0,1]],face):
                if keep[a]!=keep[b]:
                    t=(border-u[a,0])/(u[b,0]-u[a,0])
                    ring.append(data[a]+t*(data[b]-data[a]))
                if keep[b]:ring.append(data[b])
            k=len(points)
            points.extend(ring)
            tri.extend((k,k+j,k+j+1) for j in range(1,len(ring)-1))
        v,reverse=np.unique(np.asarray(points),axis=0,return_inverse=True)
        ix=reverse.ravel()[np.asarray(tri)]
        ix=ix[(np.diff(np.sort(ix,axis=1),axis=1)>0).all(axis=1)]
        yield v[:,:3],P.normalized(v[:,3:6]),v[:,6:].astype('f'),ix

def wheels(name,rows,pivots,keep):
    # Each tuple lists the wheel's material, then its source mesh numbers.
    # The 240 centre and barrel use separate finishes and the four rotors
    # share two meshes. The upright turns, but only its disc spins.
    if name=='Z432':
        groups={'Caliper@0':(0,4,8,33),'Disc@1':(1,5,9,34),
                'Rim@2':(2,6,10,35),'Rubber@3':(3,7,11,36)}
    else:
        groups={'Rubber':(22,23,24,25),'Rim':(28,29,30,31),'RimDark':(21,),
                'RimTrim':(27,32,33),'Disc':(40,41,43),'Caliper':(42,)}
    corners=[{} for _ in range(4)]
    used=set()
    for key,indices in groups.items():
        for i in indices:
            g=rows[i];used.add(i)
            x,y,_=g[0][g[3]].mean(axis=1).T
            ids=(x>0).astype(int)+2*(y<0)
            for j in np.unique(ids):
                corners[j].setdefault(key,[]).append(subset(g,ids==j))
    l,w,h,wb,tf,tr,rf,rr,wf,wr=A.cars[name].metres
    for j,corner in enumerate(corners):
        tyre,=[g[0] for key,items in corner.items() if key.startswith('Rubber') for g in items]
        node='OEM'+str(j)
        r,width,track=(rf,wf,tf) if j<2 else (rr,wr,tr)
        hub=np.array([(j%2-.5)*track,(.5 if j<2 else -.5)*wb,r])
        pivots[node]=hub
        centre=(tyre.min(0)+tyre.max(0))*.5
        radius=np.linalg.norm(tyre[:,1:]-centre[1:],axis=1).max()
        scale=np.array([width/np.ptp(tyre[:,0]),r/radius,r/radius])
        for key,items in corner.items():
            surface,tone={'RimDark':('Rim',0x44474b),'RimTrim':('Rim',0xb4b3ae),
                          'Rim':('Rim',0xdee0e2)}.get(key,(key,None))
            for p,n,u,f in items:
                keep(surface,((p-centre)*scale+hub,n/scale,u,f),node,tone)
    return used

def true_rotation(parts,hub):
    # Some centres and brake rotors in the OBJ are up to 1.9 mm off the
    # spindle. Fit the support envelope of each spinning assembly after
    # simplifying. Moving spokes independently would shear the split rim.
    angle=np.arange(72)*(math.pi/36)
    axes=np.stack([np.cos(angle),np.sin(angle)])
    points=np.vstack([part[0][:,1:] for part in parts])-hub[1:]
    offset=np.max(points@axes,axis=0)@axes.T/36.
    for p,*_ in parts:
        p[:,1:]-=offset

def seat_scripts(body):
    # The modified car uses a repeated, gently curved decal mesh that
    # sinks into the right fender and the three-piece spoiler at the edges.
    # Adapt its supports to the actual panels, retaining the original UVs.
    from embreex import rtcore_scene
    from embreex.mesh_construction import TriangleMesh
    for node,target,axis,sign in (('Shell','Paint',0,-1),('Shell','Paint',0,1),
                                  ('Wing badge','FactoryBase',1,-1)):
        world=rtcore_scene.EmbreeScene()
        mesh=TriangleMesh(world,np.vstack([p[ix] for p,n,u,ix,c in body['Shell',target]]))
        for p,n,u,ix,c in body[node,'Badges@Z240_5']:
            mask=p[:,axis]*sign>.7
            a=p[mask].copy()
            a[:,axis]+=.04*sign
            d=np.zeros_like(a);d[:,axis]=-sign
            t=world.run(a,d,query='DISTANCE')
            assert np.all((t>.018)&(t<.070)),(target,t.min(),t.max())
            p[mask,axis]=a[:,axis]-sign*(t-.0024)

def separate(name,i,g,emit,cut):
    """Break out only the moving pieces or independent optical surfaces."""
    p,n,u,f=g
    if name=='Z432':
        if i in (14,61):return  # lit duplicate of the original top row
        if i==12:return emit('Hand@4',g,'Steering')
        if i in (13,23,37,42,48,60):return emit('Badges@5',g)
        if i==57:
            script=islands(p,f)[0]!=0
            emit('Badges@5',subset(g,script),'Wing badge')
            return emit('Badges@5',subset(g,~script))
        if i in (15,21,27,40,52,55):return emit('Glass',g)
        if i in (44,51):return emit('Clear',g)
        if i in (16,41):return emit('Interior@4',g)
        if i in (17,43,49,58):return emit('Metal',g)
        if i in (18,19,20,25,30):return emit('Paint',g)
        if i in (22,24,26,39,53,56,59,62):return emit('Trim@0',g)
        if i in (28,50):return emit('SideMirror',g)
        if i in (45,47):return emit('Bottom@8',g)
        if i==46:return emit('Exhaust',g,tone=0xaeb0b4)
        if i in (38,54):
            top=p[f,2].mean(1)>.63
            emit('Stop@6',subset(g,top))
            return cut(subset(g,~top),.4004,'6')
        if i==29:
            piece,lo,hi=islands(p,f)
            uv=u[f].mean(axis=1)
            # The "lights" atlas is also used by the window surrounds,
            # antenna, fixed blades, lens retaining rings and chrome trim.
            lamp=np.isin(piece,[3,24])&(uv[:,0]>.65)
            amber=(np.isin(piece,[4,21])&(uv[:,1]<.25))|np.isin(piece,[0,27])
            discard=np.isin(piece,[10,14,16,17])
            emit('Low@6',subset(g,lamp))
            emit('Indicator@6',subset(g,amber))
            return emit('Metal',subset(g,~(discard|lamp|amber)))
        if i==31:
            piece,lo,hi=islands(p,f)
            face=p[f]
            normal=P.normalized(np.cross(face[:,1]-face[:,0],face[:,2]-face[:,0]))
            mirror=(piece==5)&(normal[:,1]<-.9)
            emit('Mirror',subset(g,mirror))
            return emit('Interior@4',subset(g,~mirror))
        if i==32:
            piece=islands(p,f)[0]
            emit('FactoryBase',subset(g,piece==0),tone=0x292929)
            return emit('Trim@0',subset(g,piece!=0))
    else:
        if i==13:return  # both embossed display plates
        if i in (0,2):return emit('Trim',g)
        if i==1:return emit('Low@0',g)
        if i in (3,4,5):return emit({3:'Interior@3',4:'Interior@4',5:'Interior@1'}[i],g)
        if i in (6,34):return emit('Interior',g)
        if i==7:return emit('Bottom',g)
        if i==8:return emit('Interior',g,tone=0x195838)
        if i==9:return emit('Interior',g,tone=0x991420)
        if i==10:return emit('Metal',g,tone=0x74777c)
        if i in (11,12):
            # Retain the three auxiliary dials, retire both static main
            # needles and markings beneath the movable analogue instruments.
            return emit('Interior',subset(g,p[f,0].mean(1)<.2),tone=0xff6234 if i==11 else 0xdddcc9)
        if i in (14,15):return emit('Paint',g)
        if i==16:return emit('Glass',subset(g,p[f,2].mean(1)>.78))
        if i==37:return emit('Metal@6',g)
        if i==38:
            script=islands(p,f)[0]==2
            emit('Badges@5',subset(g,script),'Wing badge')
            return emit('Badges@5',subset(g,~script))
        if i==39:return emit('Cup',g)
        piece=islands(p,f)[0]
        if i==17:
            wing=np.isin(piece,[7,9,29])
            emit('FactoryBase',subset(g,wing),tone=0x27272a)
            return emit('Trim',subset(g,~wing))
        if i==18:return emit('Trim',g)
        if i==19:
            emit('Stop@0',subset(g,np.isin(piece,[3,5])))
            emit('Indicator@0',subset(g,np.isin(piece,[0,1,6,7])))
            return cut(subset(g,np.isin(piece,[2,4])),.505,'0')
        if i==20:
            emit('Metal',subset(g,piece==5),'Steering',0xbdbcc0)
            emit('Exhaust',subset(g,piece<2),tone=0xb6b7bb)
            return emit('Metal',subset(g,(piece>=2)&(piece!=5)))
        if i==26:
            wheel=np.isin(piece,[39,41])
            emit('Hand',subset(g,wheel),'Steering')
            return emit('Interior',subset(g,~wheel))
        if i==35:
            side=np.isin(piece,[0,19])
            emit('SideMirror',subset(g,side))
            return emit('Metal',subset(g,~side))
        if i==36:
            emit('Mirror',subset(g,piece==22))
            return emit('Metal',subset(g,~np.isin(piece,[19,21,22,23,24])))
    raise ValueError((name,i))

def adapt(name,rows,texture):
    spec=A.cars[name];cfg=A.fits[name]
    l,w,h,wb,*_=spec.metres
    body=defaultdict(list);maps={}
    pivots={'Steering':np.array(cfg.cockpit[:3])}
    def keep(key,g,node='Shell',tone=None):
        p,n,u,f=g
        if not len(f):raise ValueError((name,key,'empty part'))
        base,_,index=key.partition('@')
        if index:
            if index not in maps:maps[index]=texture(int(index))
            key=base+'@'+maps[index]
        if tone is None:
            tone=0xffffff if index else spec.colour if base=='Paint' else A.tints.get(base,0xafb6bd)
        cols=np.empty((len(p),4),'f')
        cols[:]=np.asarray(G.rgba(tone),'f')/255
        body[node,key].append((p.astype('f'),P.normalized(n).astype('f'),u,f,cols))
    used=wheels(name,rows,pivots,keep)
    # Measure width at the original fenders and height at the roof skin.
    # The whip antenna and rear-view mirrors may extend beyond the body.
    if name=='Z432':roof,shoulders=20,20
    else:roof,shoulders=15,17
    shell=np.vstack([g[0] for i,g in enumerate(rows) if i not in used and not (name=='Z240' and i==13)])
    bumper=wb*.5+cfg.nose
    src=np.array([shell[:,1].min(),-wb*.5,wb*.5,shell[:,1].max()])
    dst=np.array([bumper-l,-wb*.5,wb*.5,bumper])
    slope=np.diff(dst)/np.diff(src)
    sx=w/np.ptp(rows[shoulders][0][:,0])
    sz=h/rows[roof][0][:,2].max()
    def emit(key,g,node='Shell',tone=None):
        p,n,u,f=g
        a=p.copy();a[:,0]*=sx;a[:,2]*=sz
        a[:,1]=np.interp(p[:,1],src,dst)
        v=n.copy();v[:,0]/=sx;v[:,2]/=sz
        v[:,1]/=slope[(p[:,1]>src[1]).astype(int)+(p[:,1]>src[2])]
        if key in ('SideMirror','Mirror'):
            u=u.copy()
            for sign in ((-1,1) if key=='SideMirror' else (0,)):
                mask=a[:,0]*sign>=0
                if not mask.any():continue
                q=a[mask][:,[0,2]]
                u[mask]=.018+.964*(q-q.min(0))/np.ptp(q,axis=0)
        if name=='Z240' and key=='Exhaust':
            # The S30 donor has two tubes and real, slant-cut rolled tips.
            # Only the 32 mm inner walls and the recessed stops collect soot.
            # Keep the end rings and all 38 mm outer walls in polished metal.
            r=a[f]
            x=r[:,:,0]+.5534
            y=r[:,:,2]-np.where(r[:,:,2].mean(1)<.220,.17955,.26115)[:,None]
            inner=(np.max(x*x+(.952*y)**2,axis=1)<.035**2)
            assert inner.sum()==92, 'Z240 exhaust bore measurement changed'
            tube=(a,v,u,f)
            keep('Exhaust',subset(tube,~inner),tone=tone)
            return keep('Trim',subset(tube,inner),tone=0x201e1a)
        keep(key,(a,v,u,f),node,tone)
    def cut(g,border,index):
        signal,reverse=lens_split(g,border)
        emit('Indicator@'+index,signal)
        emit('Back@'+index,reverse)
    for i,g in enumerate(rows):
        if i not in used:separate(name,i,g,emit,cut)
    if name=='Z240':seat_scripts(body)
    return body,pivots,bumper

def equipment(name,bumper):
    spec=A.cars[name];cfg=A.fits[name]
    l,w,h,wb,*_=spec.metres
    st=Components()
    st.L=bumper-.099;st.W=w/2;st.wb=wb;st.style=0;st.color=spec.colour
    rear,deck,st.sill=cfg.kit
    st.wingY=bumper-l+rear;st.wingHeight=deck
    st.wing1=G.Part('Spoiler','Paint','Kits')
    st.wing2=G.Part('Blade','Carbon','Kits')
    st.aero=G.Part('Splitter','Carbon','Kits')
    st.aerokit()
    for part in (st.wing1,st.wing2,st.aero):
        ob=part.bake();ob.hide_render=True;ob.hide_set(True)
    # Each face fits inside its original recessed binnacle. The modified
    # car's two main gauge openings have different diameters.
    m=G.Part('Dial bezels','Interior','Cabin')
    printing=G.Part('Gauge printing','Dials','Cabin')
    if name=='Z432':centres=((.289,.032,.813,.060),(.451,.032,.813,.060))
    else:centres=((.317,.138,.737,.061),(.491,.138,.737,.057))
    rpm=math.ceil(spec.power[5]/1000)+1
    speed=240
    for (x,y,z,r),title,maximum,steps in zip(centres,('Speed','Rev'),(speed,rpm),(12,rpm)):
        dial(m,printing,G.Vector((x,y,z)),r,0xe5e5ce,title,maximum,steps,spec.power[5]/1000)
    m.bake();printing.bake()
    return speed,rpm*1000

def build(name,source,out):
    out.mkdir(exist_ok=True,parents=True)
    G.DEST=G.SOURCE=out
    P.CAR_TEX=out/'CarMaps'
    P.CAR_TEX.mkdir(exist_ok=True)
    rows,credit,texture=read(name,source,P.CAR_TEX)
    body,pivots,bumper=adapt(name,rows,texture)
    for (node,key),parts in body.items():
        if key.split('@')[0] in ('Interior','Trim','Rim','Metal','Caliper','Disc'):
            for j,g in enumerate(parts):
                if len(g[3])>3500:parts[j]=A.compact(g,key,name)
        if node.startswith('OEM') and not key.startswith('Caliper'):
            true_rotation(parts,pivots[node])
    P.occlusion(body)
    if name=='Z240':
        import moulded
        moulded.sealed(body,name)
    for (node,key),items in body.items():
        typ=key.split('@')[0]
        group='Body'
        if node.startswith('OEM'):group='Road wheels'
        elif node=='Steering' or typ in ('Hand','Interior','Mirror'):group='Cabin'
        elif typ in ('Low','Stop','Back','Cup','Indicator','Clear'):group='Lamps'
        elif typ=='Glass':group='Glass'
        label=node if node=='Wing badge' else node+' '+key
        P.make_mesh(label,key,items,pivots.get(node,(0,0,0)),group)
    speed,rpm=equipment(name,bumper)
    pane=A.screen(name,body)
    record=dict(bumper=round(bumper,6),pane=pane,speed=speed,rpm=rpm)
    wetkit.glass[name]=pane
    wetkit.build(name)
    scene=bpy.context.scene
    scene['reference_m']=list(A.cars[name].metres)
    scene['front_bumper']=bumper
    scene['spindle_aligned']=True
    bpy.data.texts.new('CREDITS').write(json.dumps(credit,ensure_ascii=False,indent=2)+'\n')
    G.save(name)
    # Keep chrome from closing over the recessed headlight at field LOD.
    coach_layers.LENS_PARTS.setdefault(name,(b'Low',b'Stop',b'Back',b'Indicator'))
    coach_layers.BEZELS.setdefault(name,((b'Metal',b'Trim',b'Paint'),.024,.003))
    coach_layers.bake(name,list(detail.load(name,out)),out)
    for suffix in ('',*detail.levels):
        pieces=list(detail.load(name+suffix,out))
        for ob,key,pivot,v,ix in pieces:
            assert np.isfinite(v['p']).all() and np.isfinite(v['n']).all() and ix.max()<len(v)
        print(name+suffix,len(pieces),'parts',sum(len(row[4]) for row in pieces)//3,'triangles',flush=True)
    write_json(out/'Assembly.json',record)
    write_json(out/'Credit.json',credit)
    return record

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('models',nargs='*')
    parser.add_argument('--source',type=Path,default=Path.home()/'Downloads')
    parser.add_argument('--out',type=Path,required=True)
    args=parser.parse_args()
    for name in args.models or sources:
        build(name,args.source/sources[name][0],args.out.resolve()/name)
