"""Assemble the two supplied compact road cars. No downloads or shared tables are written.

From the project root run
    .work/py SourceArt/Blender/compact_pair.py --out .work/Compact/out [AZ1 Prius]
The Blender rig uses +Y forward and +Z up. geometry.export emits Unity X,Y,Z.
"""
import argparse
from collections import defaultdict
import hashlib
import json
from pathlib import Path
import struct
import sys
from types import SimpleNamespace
import numpy as np
from scipy.spatial.transform import Rotation

sys.path.extend(('SourceArt/Blender','SourceArt','SourceArt/Vehicles'))
import bpy
from mathutils import Vector
import geometry as G
import production as P
import assembly as A
import wetkit
import coach_layers
import detail
from fitment import Fit
from roadparts import islands
from instruments import dial

sources={
    'AZ1':('mazda_autozam_az-1__www.vecarz.com.glb','d0f479c7cabf63e4d11478075138d6f0f00787eda1b16775c9a5482f75121779'),
    'Prius':('toyota_prius_2012.glb','81aa100289ceb37d2d2c940f375c5e47a59f944723adb35f5d5098a791be3c85'),
}
dimensions={
    'AZ1':(3295,1395,1150,2235,1200,1195,266,266,155,155),
    'Prius':(4480,1745,1490,2700,1525,1520,317,317,195,195),
}
finish={'AZ1':0xdd2322,'Prius':0x92a4a2}
fit={
    'AZ1':Fit({},(.2514,.3365,.6423,.893,.130,.256,.470),(.227,.807,.139),nose=.568),
    'Prius':Fit({},(-.353,.440,.925,1.177,.177,.480,.570),(.254,1.153,.149),nose=.916),
}

def read(name,source,dest):
    raw=source.read_bytes()
    filename,digest=sources[name]
    if hashlib.sha256(raw).hexdigest()!=digest:raise ValueError('Unexpected GLB for '+name)
    size=struct.unpack_from('<I',raw,12)[0]
    doc=json.loads(raw[20:20+size])
    credit=doc['asset']['extras'].copy()
    credit.update(localFile=filename,sha256=digest,localOnly=True,file='',
        adaptationLicense=credit['license'].split('(')[1].strip(')').replace('http:','https:'),
        origin='Local user GLB. Keep embedded credit and terms. Component provenance not independently verified. Local use only.',
        changes='Adjusted proportions and wheelbase, re-rigged all four wheel assemblies, steering and mirror glass, fitted lamps, glazing, moving wipers, instruments and optional aero, baked shading and mesh detail levels.')
    G.reset()
    bpy.context.preferences.filepaths.use_scripts_auto_execute=False
    bpy.ops.import_scene.gltf(filepath=str(source.resolve()),import_pack_images=True,merge_vertices=False)
    bpy.context.view_layer.update()
    meshes=[obj for obj in bpy.context.scene.objects if obj.type=='MESH']
    # Resolve the imported primitive by its glTF node. Do not depend on the
    # order in which Blender happened to populate its object collection.
    byid={obj.name:obj for obj in meshes}
    ordered=sorted((node['mesh'],node['name']) for node in doc['nodes'] if 'mesh' in node)
    if all(label in byid for _,label in ordered):meshes=[byid[label] for _,label in ordered]
    assert len(meshes)==len(doc['meshes'])
    rows=[]
    for i,obj in enumerate(meshes):
        primitive=doc['meshes'][i]['primitives'][0]
        data=P.geometry(obj)
        assert data[3].size==doc['accessors'][primitive['indices']]['count'],(i,obj.name)
        rows.append(data)
    G.reset()
    def emit(index):
        view=doc['bufferViews'][doc['images'][index]['bufferView']]
        at=28+size+view.get('byteOffset',0)
        png=raw[at:at+view['byteLength']]
        assert png.startswith(b'\x89PNG')
        label=name+'_'+str(index)
        (dest/(label+'.png')).write_bytes(png)
        return label
    return rows,credit,emit

def section(g,mask):
    p,n,u,t=g
    take,ix=np.unique(t[mask].ravel(),return_inverse=True)
    return p[take],n[take],u[take],np.int32(ix.reshape(-1,3))

def mount(name,data,export):
    spec=A.cars[name]
    length,width,height,wb,tf,tr,rf,rr,wf,wr=spec.metres
    az=name=='AZ1'
    cfg=fit[name]
    body=defaultdict(list)
    pivots={'Steering':np.array(cfg.cockpit[:3])}
    bumper=wb/2+cfg.nose
    maps={}
    def keep(node,key,g,colour=None):
        p,n,u,t=g
        if not t.size:return
        base,_,image=key.partition('@')
        if image:
            if image not in maps:maps[image]=export(int(image))
            key=base+'@'+maps[image]
        if colour is None:
            if image:colour=0xffffff
            elif base in ('Paint','Factory'):colour=spec.colour
            elif base in ('Low','Clear','Back','Cluster','Position'):colour=0xc1c8d3
            else:colour=A.tints.get(base,0x313439)
        c=np.empty((len(p),4),np.float32)
        c[:]=np.asarray(G.rgba(colour),np.float32)/255
        item=(p.astype('f'),P.normalized(n).astype('f'),u,t,c)
        if az and len(t)>2500:item=A.reindex_dense(item,key)
        body[node,key].append(item)

    wheels=[[] for _ in range(4)]
    # The AZ-1 source has two exactly coincident tread copies on each axle.
    # Leave the duplicate out before estimating the wheel's local frame.
    if az:
        for start,j in ((64,3),(72,0),(80,1),(88,2)):
            pieces=data[start:start+8]
            # One full rubber surface per corner. The game paints the
            # selected tyre's sidewall and cuts its own tread in this space.
            keys=('Rim@2','Disc','Disc','Caliper','Rubber','Rim','Rubber',None)
            if start==88:keys=(None,'Rim@2','Disc','Disc','Caliper','Rubber','Rim','Rubber')
            for k,g in zip(keys,pieces):
                if k:wheels[j].append((k,g))
    else:
        for i,key in ((21,'Rim@3'),(22,'Rubber@8'),(23,'Rim@9')):
            p,n,u,t=data[i]
            center=p[t].mean(axis=1)
            rw=(center[:,0]>.2645).astype(int)+2*(center[:,1]<0)
            for j in range(4):
                mask=(rw==j)&(abs(center[:,0]-.2645)>2.45)
                wheels[j].append((key,section(data[i],mask)))
    for j,parts in enumerate(wheels):
        node='OEM'+str(j)
        front=j<2
        radius=rf if front else rr
        pivot=np.array([(-.5,.5)[j%2]*(tf if front else tr),(.5 if front else -.5)*wb,radius])
        pivots[node]=pivot
        # Remove the authored 4 and 5 degree stance on the Mazda. The game
        # applies alignment to the upright and spins around the true spindle.
        rot=np.eye(3)
        if az:
            lean=np.radians((4,-5,5,-4)[j])
            rot=np.diag([-1.,-1.,1.])@Rotation.from_rotvec([0,lean,0]).as_matrix()
        rubber=np.vstack([g[0]@rot for k,g in parts if k.startswith('Rubber')])
        hub,span=A.box(rubber)
        rad=np.linalg.norm((rubber-hub)[:,1:],axis=1).max()
        scale=np.array([(wf if front else wr)/span[0],radius/rad,radius/rad])
        print('Wheel',name,j,'raw origin',np.round(hub@rot.T,4),'width, radius',np.round([span[0],rad],4))
        for k,(p,n,u,t) in parts:
            pos=(p@rot-hub)*scale+pivot
            if az and k=='Rim':
                # The barrel is offset from the tyre in the donor mesh.
                # Fit its outer bead instead of the asymmetric valve stem.
                q=pos[:,1:]-pivot[1:]
                r=np.linalg.norm(q,axis=1)
                q=q[r>r.max()-.003]
                circle=np.column_stack([2*q,np.ones(len(q))])
                offset=np.linalg.lstsq(circle,(q*q).sum(1),rcond=None)[0][:2]
                assert np.linalg.norm(offset)<.002
                pos[:,1:]-=offset
            keep(node,k,(pos,n@rot/scale,u,t))

    # Fit overhangs independently. Scale the body at its doors and arches,
    # excluding mirror stalks and the Prius radio aerial from the measurement.
    if az:
        knots=[-1.679,-1.13104,1.30204,1.923]
        x0,z0,sx,sy,sz=0.,-.001,-width/1.55895,-1.,height/1.201
    else:
        knots=[-8.009,-4.3759,7.1598,11.022]
        x0,z0,sx,sy,sz=.2645,1.014,width/7.485,1.,height/6.397
    target=[bumper-length,-wb/2,wb/2,bumper]
    slopes=np.diff(target)/np.diff(knots)
    def place(g):
        p,n,u,t=g
        y=p[:,1]*sy
        pos=np.column_stack([(p[:,0]-x0)*sx,np.interp(y,knots,target),(p[:,2]-z0)*sz])
        norm=n.copy()
        norm[:,0]/=sx;norm[:,2]/=sz
        norm[:,1]/=sy*slopes[np.searchsorted(knots[1:3],y)]
        return pos,norm,u,t
    def panel(i,key,node='Shell',colour=None,mask=None):
        g=data[i] if mask is None else section(data[i],mask)
        p,n,u,t=place(g)
        if not len(t):return
        if key in ('Mirror','SideMirror'):
            u=u.copy()
            for side in ((-1,1) if key=='SideMirror' else (0,)):
                take=p[:,0]*side>=0
                pane=p[take][:,[0,2]]
                u[take]=.024+.952*(pane-pane.min(0))/np.maximum(.001,np.ptp(pane,axis=0))
        keep(node,key,(p,n,u,t),colour)

    if az:
        # The end-panel grilles, windscreen seals and parked wiper are
        # separate primitives in this GLB. The latter is replaced by wetkit.
        assign={
            'Paint':(0,19,20,49),'Trim':(1,2,21,24,50,51),'SideMirror':(3,),'DarkRoof':(10,),
            'Metal':(5,6,38,56,57),'Interior':(7,11,12,16,17,34,53),
            'Seal':(13,14,15,23,26,27),'Glass':(4,22,52),'Bottom':(47,),
            'Low':(29,),'Cup':(30,),'Stop':(31,),'Back':(33,),'Indicator':(32,41),
            'Mirror':(39,),'Exhaust':(48,),'Clear':(45,),'Interior@1':(42,),
        }
        for k,ids in assign.items():
            for i in ids:panel(i,k)
        for i in (8,9,35,36,37,54,55):panel(i,'Interior',colour=0xa3282b if i in (36,37) else 0xc22526)
        # Remove the punched AUTOZAM show tag, including each little island
        # inside its letters, while keeping the grille and rear bumper intact.
        p,_,_,t=place(data[18])
        ids,lo,hi=islands(p,t)
        x,y,z=((lo+hi)*.5)[ids].T
        tag=(abs(x)<.305)&(y<-1.557)&(z<.333)
        assert 800<np.count_nonzero(tag)<900
        panel(18,'Trim',colour=0x363941,mask=~tag)
        panel(25,'Metal',colour=0xbfc2c6)
        # Front and rear glass are closed shells. Retain a single view
        # surface so successive transparent layers cannot black out the view.
        for i,indices,k in ((40,[1,4],'Glass'),(28,[0,3],'Clear')):
            p,n,u,t=data[i]
            group,_,_=islands(place(data[i])[0],t)
            panel(i,k,mask=np.isin(group,indices))
        for i in range(58,64):panel(i,'Hand','Steering',0x393940 if i in (60,61) else 0x656569)
    else:
        for i,key in enumerate(('Indicator@1','Strip@1','Low@1','Position@1',None,None,'Bottom','Interior@6',
            'ClearRed','Clear','Cluster@1','Stop@1','Back@1','Mirror','Badges@0',None,'Paint','Trim@3',None,
            'Trim@3','SideMirror',None,None,None,'Glass')):
            if key:panel(i,key)
        for i in (5,15,18,23):
            p,n,u,t=place(data[i])
            ids,lo,hi=islands(p,t)
            x,y,z=((lo+hi)/2)[ids].T
            steering=(x>-.565)&(x<-.161)&(y>.34)&(y<.544)&(z>.753)&(z<1.118)
            if i==15:steering=ids==2
            if i==23:steering=(abs(x)<.55)
            if steering.any():panel(i,{5:'Badges@5',15:'Hand@2',18:'Hand@3',23:'Badges@9'}[i],'Steering',mask=steering)
            if i==23:continue
            if i==18:
                # Hide the fixed front blade under the two swept arms.
                blade=(y>1.175)&(y<1.59)&(z>.935)&(z<1.105)&((hi-lo)[ids,2]<.105)
                panel(i,'Trim@3',mask=~(steering|blade))
            else:panel(i,'Badges@5' if i==5 else 'Interior@2',mask=~steering)
        # Keep the original central hybrid diagram and legends. The open
        # area to its left receives only the live speed digits in Telemetry.
        x=np.array([-.255,-.161,-.161,-.255])
        z=np.array([1.012,1.012,1.060,1.060])
        y=.9655+.2532*(z-1.0356)
        p=np.column_stack([x,y,z])
        uv=np.float32([[.424,.602],[.865,.602],[.865,.956],[.424,.956]])
        keep('Shell','Telemetry',(p,np.tile([0.,-1.,.2532],(4,1)),uv,np.int32([[0,1,2],[0,2,3]])))
    return body,pivots,bumper

def cockpit(name,bumper):
    cfg=fit[name]
    length,width,_,wb,*_=A.cars[name].metres
    kit=A.Components()
    kit.L=bumper-.099;kit.W=width/2;kit.wb=wb;kit.style=0;kit.color=finish[name]
    rear,deck,sill=cfg.kit
    kit.wingY=bumper-length+rear;kit.wingHeight=deck;kit.sill=sill
    kit.wing1=G.Part('Spoiler','Paint','Kits')
    kit.wing2=G.Part('Blade','Carbon','Kits')
    kit.aero=G.Part('Splitter','Carbon','Kits')
    kit.aerokit()
    for part in (kit.wing1,kit.wing2,kit.aero):
        obj=part.bake();obj.hide_render=True;obj.hide_set(True)
    if name=='Prius':return 200,6000
    m=G.Part('Dial bezels','Interior','Cabin')
    g=G.Part('Gauge printing','Dials','Cabin')
    # Keep the two small factory gauges to the right of the moving pair.
    # Each pointer turns through the same 266 degrees as the engine dial.
    for x,r,z,role,limit,steps in ((.168,.0325,.750,'Speed',160,8),(.251,.045,.759,'Rev',10,10)):
        dial(m,g,Vector((x,.517,z)),r,0x1d2531,role,limit,steps,9,base=0xdddeda)
    m.bake();g.bake()
    return 160,10000

def retain_beads(name,out):
    # The Mazda's very thin barrel develops a measurable oval when a
    # second set of bead vertices collapses. Inherit its Tour ring at
    # Field distance, using the same SGD1 marker as coach_layers.bake.
    tour=list(detail.load(name+'Tour',out))
    field=list(detail.load(name+'Field',out))
    with (out/(name+'Field.sgmesh')).open('wb') as f:
        f.write(b'SGD1'+struct.pack('<i',len(field)))
        for old,(ob,mat,org,v,ix) in zip(tour,field):
            assert old[:3]==(ob,mat,org)
            for label in (ob,mat):f.write(struct.pack('<H',len(label))+label)
            f.write(struct.pack('<fff',*org))
            if (ob.startswith(b'OEM') and mat==b'Rim') or len(ix)==len(old[-1]):
                f.write(struct.pack('<ii',0,0))
            else:coach_layers.write_part(f,v,ix)

def build(name,source,out):
    source=Path(source);out=Path(out).resolve()
    out.mkdir(exist_ok=True,parents=True)
    maps=out/'CarMaps';maps.mkdir(exist_ok=True)
    G.DEST=G.SOURCE=out
    P.CAR_TEX=maps
    # Allow staging before the consolidated registry has been regenerated.
    if name in A.cars:assert A.cars[name].size==dimensions[name]
    else:A.cars[name]=SimpleNamespace(size=dimensions[name],metres=tuple(.001*x for x in dimensions[name]),colour=finish[name])
    A.fits[name]=fit[name]
    data,credit,export=read(name,source,maps)
    body,pivots,bumper=mount(name,data,export)
    P.occlusion(body)
    if name=='AZ1':
        import moulded
        moulded.sealed(body,name)
    if name=="Prius":
        import zvw30_optics
        zvw30_optics.refit(body)
        import zvw30_shells
        zvw30_shells.fit(body)
    for (node,key),items in body.items():
        if not items:continue
        category=key.split('@')[0]
        group='Body'
        if node.startswith('OEM'):group='Road wheels'
        elif node=='Steering' or category in ('Interior','Telemetry'):group='Cabin'
        elif category in ('Cluster','Low','Stop','Back','Strip','Cup','Position','Indicator','Clear','ClearRed','Pressed'):group='Lamps'
        elif category=='Glass':group='Glass'
        P.make_mesh(node+' '+key,key,items,pivots.get(node,(0,0,0)),group)
    speed,rpm=cockpit(name,bumper)
    pane=A.screen(name,body)
    wetkit.glass[name]=pane
    wetkit.build(name)
    record=dict(bumper=round(bumper,6),pane=pane,speed=speed,rpm=rpm)
    scene=bpy.context.scene
    scene['reference_m']=list(A.cars[name].metres)
    scene['front_bumper']=bumper
    scene['spindle_aligned']=True
    bpy.data.texts.new('CREDITS').write(json.dumps(credit,ensure_ascii=False,indent=2)+'\n')
    bpy.context.preferences.filepaths.save_version=0
    G.save(name)
    pieces=list(detail.load(name,out))
    coach_layers.bake(name,pieces,out)
    if name=='AZ1':retain_beads(name,out)
    for suffix in ('',*detail.levels):
        parts=list(detail.load(name+suffix,out))
        assert len(parts)==len(pieces)
        for node,key,pivot,v,ix in parts:
            assert np.isfinite(v['p']).all() and np.isfinite(v['n']).all() and ix.max()<len(v)
        print(name+suffix,len(parts),'parts',sum(len(row[4]) for row in parts)//3,'triangles')
    for title,content in (('Assembly',record),('Credit',credit)):
        (out/(title+'.json')).write_text(json.dumps(content,default=float,indent=2,ensure_ascii=False)+'\n')
    return record

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('models',nargs='*')
    parser.add_argument('--source',type=Path,default=Path.home()/'Downloads')
    parser.add_argument('--out',type=Path,required=True)
    args=parser.parse_args()
    for name in args.models or sources:build(name,args.source/sources[name][0],args.out/name)
