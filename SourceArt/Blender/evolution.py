"""Assemble four user-supplied Lancers in Blender. No online fetch.
.work/py SourceArt/Blender/evolution.py --out .work/Evo/live [model ...]
The GLB digests protect the per-part rig and the original author credits.
"""
import argparse,hashlib,json,struct,sys
from pathlib import Path
from collections import defaultdict
import numpy as np
sys.path.extend(('SourceArt/Blender','SourceArt','SourceArt/Vehicles'))
import bpy, geometry as G, production as P, assembly as A
import wetkit, detail, coach_layers
from roadparts import islands
from scipy.spatial.transform import Rotation

sources={
    'Evo3':('1995_mitsubishi_lancer_evolution_iii_gsr_edition.glb','252a16ea5d55b77ba906758e27c828f42371dbbc6f8043f0c3ec87d53dd09c4f'),
    'Evo9':('2006_mitsubishi_lancer_evolution_ix_mr.glb','9af948b923ec6d985696ebe94533152430057fc8192b03dcbd3416253c000f78'),
    'EvoX':('2015_mitsubishi_lancer_evolution_final_edition.glb','cb2e05ef9248015ba496d4d869a081b4474b45d937e27677824a13e40c43ede3'),
    'Evo9Wide':('mitsubushi_lancer_evo_ix_widebody.glb','55e69f654f53d279112c93920cfaf341722ee97e98cf48c4304aa9c85f041d3e'),
}
# Rows are indexed by material's first appearance in the Blender scene.
# The suffix after @ is the colour map in the original GLB, not a generated decal.
mapping={
 'Evo3':('Trim@0','Interior@1','Interior@4','Interior@1','Glass','SideMirror','Interior@1','Paint',
         'Interior@6','Interior@8','Badges@9','Interior@6','Caliper@10','Badges@13','Clear','Cluster@15',
         'Badges@17','Rubber@19','Rim@21'),
 'Evo9':('Rubber@0','Rim@3','Rim','Rim','Caliper@6','Caliper','Trim','Glass','Interior@8',
         'Interior@10','Metal','Seal','Paint','Bottom','Trim@12','Paint','Seal','Carbon@14','Mirror',
         'Cluster@16','ClearRed','Badges@17','Trim','Exhaust','Seal','Clear','Indicator','SideMirror','Stop',None),
 'EvoX':('Rubber@0','Rim','Trim@4','Trim@6','Trim@8','Interior','Interior@11','Interior@13',
         'Badges@15','Bottom','Carbon@17','Trim@19','Metal','Badges@21','Trim@23','Trim@25','Cluster@27',
         None,'Paint','DarkRoof','Indicator',None,'Stop','Glass','Seal','Clear','Caliper','Caliper','Caliper@31',None),
 'Evo9Wide':('Badges@0','Trim@2','Trim@8','Trim@3','Bottom','Carbon','Stop','Trim@5','Trim@7','Interior@15',
             'Trim@10','Trim@12','Trim@14',None,None,'Interior','Glass',None,'Trim','Trim','Stop','Back',
             'Rim','Paint','Disc@20','Rubber@21','Rim','Exhaust','Rubber@24','Indicator'),
}
def read(name,path,dest):
    raw=path.read_bytes();filename,sha=sources[name]
    if hashlib.sha256(raw).hexdigest()!=sha:raise ValueError('Unexpected source for '+name)
    length=struct.unpack_from('<I',raw,12)[0]
    doc=json.loads(raw[20:20+length])
    credit=doc['asset']['extras'].copy()
    credit.update(localFile=filename,sha256=sha,localOnly=True,file='',
         adaptationLicense=credit['license'].split('(')[1].strip(')').replace('http:','https:'),
         origin='Local user GLB. Keep embedded credit and terms. Component provenance not independently verified. Local use only.',
         changes='Scale and register body to axles, remove display stands and show plates, rig wheels, brake assemblies, driver controls and lights, tune glass and instrument positions, shade and simplify for SimGT.')
    G.reset()
    bpy.context.preferences.filepaths.use_scripts_auto_execute=False
    bpy.ops.import_scene.gltf(filepath=str(path.resolve()),import_pack_images=True,merge_vertices=False)
    bpy.context.view_layer.update()
    groups={};rows=[]
    for obj in bpy.context.scene.objects:
        if obj.type!='MESH':continue
        mat=obj.material_slots[0].material.name if obj.material_slots else 'None'
        mid=groups.setdefault(mat,len(groups))
        g=P.geometry(obj)
        if name!='Evo9Wide':
            g[0][:]*=[-100,-100,100]
            g[1][:]*=[-1,-1,1]
        rows.append((mid,g))
    assert len(groups)==len(mapping[name]),(name,groups)
    G.reset()
    def export(i):
        view=doc['bufferViews'][doc['images'][i]['bufferView']]
        a=28+length+view.get('byteOffset',0)
        payload=raw[a:a+view['byteLength']]
        assert payload.startswith(b'\x89PNG')
        label=name+'_'+str(i)
        (dest/(label+'.png')).write_bytes(payload)
        return label
    return rows,credit,export

def wheelkey(name,i,m):
    if name=='Evo3':
        if m==12:return 'Disc@10' if 36<=i<=39 or i>=74 else 'Caliper@10'
        if m>=17:return mapping[name][m]
    if name=='Evo9' and m<=5:return mapping[name][m]
    if name=='EvoX' and (m<2 or m>=26 and m<=28):return mapping[name][m]
    if name=='Evo9Wide' and m in (22,24,25,26,28):return mapping[name][m]
    return None

def frame(name,index,tyre):
    # Poses measured from the axle-normal faces on the GLB rim/barrel.
    # Remove their toe/camber before rolling. Runtime alignment is applied
    # once at the non-spinning upright. Do not infer tilt from tread relief.
    degree={'Evo3':(0,0),'Evo9':(1,1.5),'EvoX':(1,1),'Evo9Wide':(3,3)}[name][index//2]
    angle=np.radians(degree)*(-1 if index%2==0 else 1)
    rot=Rotation.from_rotvec([0,angle,0]).as_matrix().T
    p=tyre@rot
    centre=(p.min(0)+p.max(0))*.5
    q=p-centre
    return centre@rot.T,rot,np.ptp(q[:,0]),np.linalg.norm(q[:,1:],axis=1).max()

def prepare(name,rows):
    wheels=[[] for _ in range(4)]
    panels=[]
    for i,(m,g) in enumerate(rows):
        key=mapping[name][m]
        if not key:continue
        p,n,u,f=g
        wheel=wheelkey(name,i,m)
        if wheel is None:
            panels.append((i,m,g,key));continue
        c=p[f].mean(axis=1)
        roll=(c[:,0]>0).astype(int)+2*(c[:,1]<0)
        for index in np.unique(roll):
            q=A.subset((*g,np.zeros((len(p),4))),roll==index)
            wheels[index].append((wheel,q[:4]))
    return panels,wheels

def ix_projectors(source):
    """Fit the submitted IX MR lamp assemblies to the IX time-attack nose."""
    # The widebody has taped-over race blanks. Its opening is narrower
    # than the road car's, and raked further back at the top. Transform
    # the buckets, seals, indicators and glass in the SAME local frame.
    mat=np.array([[.9445,0,0],[0,1,-.106],[0,0,.966]])
    for i in range(418,428):
        m,(p,n,u,f)=source[i]
        v=p@mat.T+[0,.104,-.1445]
        yield i,m,(v,n@np.linalg.inv(mat),u,f)

def mirror_faces(name,p,f):
    # In the Final Edition and widebody sources the three reflectors
    # share a material with their bezels. Split along the fitted planes,
    # without changing the housing or the physical silhouette.
    t=p[f]
    x,y,z=t.mean(axis=1).T
    n=P.normalized(np.cross(t[:,1]-t[:,0],t[:,2]-t[:,1]))
    if name=='EvoX':
        side=(abs(abs(x)-.92)<.101)&(abs(z-1.025)<.069)&(abs(y+.303*(abs(x)-.92)-.636)<.0035)
        side&=(n[:,1]<-.9)&(abs(n[:,2])<.09)
        h,offset,tilt=1.27,.362,.08
    else:
        side=(abs(abs(x)-.86)<.09)&(abs(z-.819)<.05)&(abs(y-.72)<.002)&(n[:,1]<-.98)
        h,offset,tilt=1.074,.3665,.18
    middle=(abs(x)<.125)&(abs(z-h)<.039)&(abs(y-.215*x+tilt*(z-h)-offset)<.0035)
    middle&=(n[:,1]<-.9)&(abs(n[:,2]+tilt)<.065)
    assert middle.any() and (side&(x<0)).any() and (side&(x>0)).any()
    return side,middle

def adapt(name,rows,export,road_ix=None):
    spec=A.cars[name];cfg=A.fits[name]
    l,w,h,wb,tf,tr,rf,rr,wf,wr=spec.metres
    body=defaultdict(list);pivots={'Steering':np.array(cfg.cockpit[:3])}
    maps={}
    def keep(node,key,g,col=None):
        base,_,index=key.partition('@')
        if index:
            if index not in maps:maps[index]=export(int(index))
            key=base+'@'+maps[index]
        p,n,u,f=g[:4]
        if not len(f):return
        if col is None:
            col=0xffffff if index else spec.colour if key in ('Paint','Factory') else A.tints.get(key,0xadb7c6 if key in ('Clear','Cluster','Low','Position') else 0x292b2e)
        c=np.empty((len(p),4),'f')
        c[:]=np.asarray(G.rgba(col),'f')/255.
        body[node,key].append((p.astype('f'),P.normalized(n).astype('f'),u,f,c))
    panels,wheels=prepare(name,rows)
    hubs=[]
    for j,items in enumerate(wheels):
        front=j<2;node='OEM'+str(j)
        rad=rf if front else rr
        pivot=np.array([(-.5,.5)[j%2]*(tf if front else tr),wb*(.5 if front else -.5),rad])
        pivots[node]=pivot
        tyre=np.vstack([g[0] for k,g in items if k.startswith('Rubber')])
        centre,rot,width,radius=frame(name,j,tyre)
        hubs.append(centre)
        print('Hub',name,j,'(mm)',np.rint(1000*centre),round(width*1000),round(radius*1000),'axis',rot[:,0].round(4))
        scale=[(wf if front else wr)/width,rad/radius,rad/radius]
        for key,(p,n,u,f) in items:
            pos=(p-centre)@rot*scale
            normals=n@rot/scale
            if name in ('Evo9','EvoX') and key=='Rubber@0':
                # Disc and tread share an atlas, even though their shaders and
                # temperature response must remain independent.
                disc=np.linalg.norm(pos[:,1:],axis=1)[f].max(axis=1)<rad*.616
                for mask,finish in ((disc,'Disc@0'),(~disc,key)):
                    if mask.any():keep(node,finish,A.subset((pos+pivot,normals,u,f,np.zeros((len(p),4))),mask))
                continue
            if name=='Evo9Wide' and key=='Rim':col=0xb6b9bf if len(f)>10000 else 0x888e98
            else:col=None
            keep(node,key,(pos+pivot,normals,u,f),col)
    # Scale overhangs separately. A single uniform scale moves the tyres
    # away from the wheel openings, especially on the extended diffuser.
    hubs=np.array(hubs)
    shell=np.vstack([g[0] for _,_,g,k in panels])
    rear=hubs[2:,1].mean();front=hubs[:2,1].mean()
    src=np.array([shell[:,1].min(),rear,front,shell[:,1].max()])
    bumper=wb*.5+cfg.nose
    dst=np.array([bumper-l,-.5*wb,.5*wb,bumper])
    slope=np.diff(dst)/np.diff(src)
    z0={'Evo3':.019,'Evo9':-.006,'EvoX':.003,'Evo9Wide':-.071}[name]
    roof={'Evo3':1.435,'Evo9':1.450,'EvoX':1.479,'Evo9Wide':1.289}[name]
    sx=w/{'Evo3':1.715,'Evo9':1.805,'EvoX':1.823,'Evo9Wide':2.058}[name]
    sz=h/(roof-z0)
    print('Shell',name,src,dst,sx,sz,flush=True)
    def emit(i,m,g,key,node='Shell',tint=None):
        p,n,u,f=g[:4]
        # Only the IX MR and Final Edition sources have left-hand cabins.
        # Mirror those interior groups about the console, never the emblems.
        # The centre glass can share a material with the door panes. It must
        # follow the right-hand-drive bezel, while both door panes stay put.
        cabin=(name=='Evo9' and (m in (8,9,17) or key=='Mirror')) or (
               name=='EvoX' and (m in (5,6,7) or key=='Mirror'))
        tx=-sx if cabin else sx
        a=p.copy();a[:,0]*=tx;a[:,1]=np.interp(p[:,1],src,dst);a[:,2]=(p[:,2]-z0)*sz
        v=n.copy();v[:,0]/=tx;v[:,2]/=sz
        v[:,1]/=slope[(p[:,1]>rear).astype(int)+(p[:,1]>front)]
        if cabin:f=f[:,::-1].copy()
        if key in ('SideMirror','Mirror'):
            # Each rear camera fills a whole piece of glass. UVs in the
            # source paint atlas can cover as little as 0.4% of a frame.
            u=u.copy()
            for sign in ((-1,1) if key=='SideMirror' else (0,)):
                side=a[:,0]*sign>=0
                if not side.any():continue
                pane=a[side][:,[0,2]]
                u[side]=.024+.952*(pane-pane.min(0))/np.maximum(.001,np.ptp(pane,axis=0))
        keep(node,key,(a,v,u,f),tint)
    for i,m,g,key in panels:
        p,n,u,f=g
        if (name,i) in (('EvoX',18),('Evo9Wide',1)):
            side,middle=mirror_faces(name,p,f)
            for mask,surface in ((side,'SideMirror'),(middle,'Mirror'),(~(side|middle),key)):
                emit(i,m,A.subset((*g,np.zeros((len(p),4))),mask),surface)
            continue
        # Select complete disconnected optics and controls when possible.
        # Never split a particular triangle between two materials.
        def classify(fn):
            part,lo,hi=islands(p,f)
            bins=defaultdict(list)
            for j,(xyz,ext) in enumerate(zip((lo+hi)*.5,hi-lo)):
                k=fn(*xyz,*ext)
                if k:bins[k if isinstance(k,tuple) else (k,)].append(j)
            for args,ids in bins.items():
                pick=np.isin(part,ids)
                if pick.any():emit(i,m,A.subset((*g,np.zeros((len(p),4))),pick),*args)
        if name=='Evo3':
            if i in (5,88,95,103,111):continue
            if i in (1,2,3):
                emit(i,m,g,key.replace('Interior','Hand'),'Steering');continue
            if i==6:key='Mirror'
            if i==142:
                emit(i,m,g,'Factory',tint=spec.colour);continue
            if i in (118,143):key='Clear'
            if i==119:key='Indicator'
            if i==144:key='Strip'
            if i==127:key='Stop@15'
            if i==147:key='Back@15'
            if i==130:
                classify(lambda x,y,z,dx,dy,dz: 'Low@15' if .523<abs(x)<.59 else 'Position@15' if .45<abs(x)<.48 else 'Cluster@15')
                continue
            if i==22 or i==23:
                key='Trim@6'
        elif name=='Evo9':
            if i in (370,371):
                emit(i,m,g,key.replace('Interior','Hand'),'Steering');continue
            if i==447:key='FactoryBase'
            if i==448:
                emit(i,m,g,'Factory',tint=spec.colour);continue
            if i in (420,425,453,460,399,404,393):key='Clear'
            if i in (419,424):
                classify(lambda x,y,z,dx,dy,dz:'Low@16' if .55<abs(x)<.62 and dx<.18 else 'Position@16' if .68<abs(x)<.74 else 'Cluster@16')
                continue
            if i in (455,462):key='Stop'
            if i in (454,461):key='Back@16'
            if i in (377,376):key='Strip'
            if i in (402,407):key='Indicator'
        elif name=='EvoX':
            if i==12:
                classify(lambda x,y,z,dx,dy,dz:('Hand@11','Steering') if -.54<x<-.17 and .265<y<.455 and .695<z<1.10 and dx<.39 else key)
                continue
            if i==23:
                def optic(x,y,z,dx,dy,dz):
                    if y>1.6 and z>.55:
                        if .644<abs(x)<.749 and .05<dx<.178:return 'Low@27'
                        if abs(x)<.61 and dx<.08:return 'Position@27'
                    if y<-1.7 and .80<z<1.04 and .32<abs(x)<.57:return 'Back@27'
                    return 'Cluster@27'
                classify(optic);continue
            if i==30:
                classify(lambda x,y,z,dx,dy,dz:'Clear' if abs(y)>1.73 or abs(x)>.85 else 'Glass')
                continue
            if i==31:key='Reflector'
            if i==38:
                classify(lambda x,y,z,*_:'FactoryBase' if z>1.025 else key)
                continue
            if i==39:
                classify(lambda x,y,z,*_:'Factory' if z>1.025 else 'Paint')
                continue
        else:
            if i==11:
                classify(lambda x,y,z,dx,dy,dz:('Hand@15','Steering') if .20<x<.56 and .337<y<.507 and .49<z<.88 and dx<.39 else key)
                continue
            if i==18:
                classify(lambda x,y,z,dx,dy,dz:'Clear' if y< -1.795 else 'Glass');continue
            if i==22:
                classify(lambda x,y,z,*_:'FactoryBase' if z>.95 else key);continue
            if i==28:continue
            if i==31:
                classify(lambda x,y,z,*_: 'Stop' if abs(x)>.35 else 'FogRear');continue
            if i==32:
                classify(lambda x,y,z,*_:None if y>0 else 'Back');continue
            if i==50:
                classify(lambda x,y,z,*_:None if y>0 else 'Indicator');continue
            if i==48:key='FactoryBase'
        emit(i,m,g,key)
    if name=='Evo9Wide':
        for i,m,g in ix_projectors(road_ix):
            p,n,u,f=g
            if i in (419,424):
                classify(lambda x,y,z,dx,*_:'Low@16' if .513<abs(x)<.59 and dx<.18 else
                         'Position@16' if .634<abs(x)<.691 else 'Cluster@16')
            else:
                emit(i,m,g,'Seal' if i in (418,423) else 'Indicator' if i in (422,427) else 'Clear')
    return body,pivots,bumper

def build(name,path,out):
    out.mkdir(exist_ok=True,parents=True)
    G.DEST=G.SOURCE=out
    P.CAR_TEX=out/'CarMaps';P.CAR_TEX.mkdir(exist_ok=True)
    rows,credit,export=read(name,path,P.CAR_TEX)
    road_ix=None
    if name=='Evo9Wide':
        donor=path.with_name(sources['Evo9'][0])
        road_ix,ix_credit,ix_export=read('Evo9',donor if donor.exists() else P.fetch('Evo9'),P.CAR_TEX)
        wide_export=export
        def export(i):
            return ix_export(i) if i==16 else wide_export(i)
        credit['additionalCredit']='Headlamp assemblies adapted from the 2006 IX MR by '+ix_credit['author']+'. '+ix_credit['source']+' '+ix_credit['license']+'.'
        credit['adaptationLicense']=ix_credit['adaptationLicense']
    (out/(name+'.credit.json')).write_text(json.dumps(credit,ensure_ascii=False,indent=2)+'\n')
    body,pivots,bumper=adapt(name,rows,export,road_ix)
    for (node,key),parts in body.items():
        for j,g in enumerate(parts):
            if len(g[3])>3500 and key.split('@')[0] in ('Interior','Trim','Rim','Bottom','Exhaust','Metal','Caliper','Disc'):
                parts[j]=A.compact(g,key,name)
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
    speed,rpm=A.equipment(name,body,bumper)
    pane=A.screen(name,body)
    record=dict(bumper=round(bumper,6),pane=pane,speed=speed,rpm=rpm)
    (out/(name+'.assembly.json')).write_text(json.dumps(record,default=float,indent=2)+'\n')
    wetkit.glass[name]=pane
    wetkit.build(name)
    scene=bpy.context.scene
    scene['reference_m']=list(A.cars[name].metres);scene['front_bumper']=bumper
    scene['spindle_aligned']=True
    bpy.data.texts.new('CREDITS').write(json.dumps(credit,ensure_ascii=False,indent=2)+'\n')
    G.save(name)
    coach_layers.bake(name,list(detail.load(name,out)),out)
    for suffix in ('',*detail.levels):
        pieces=list(detail.load(name+suffix,out))
        for ob,key,pivot,v,ix in pieces:
            assert np.isfinite(v['p']).all() and np.isfinite(v['n']).all() and ix.max()<len(v)
        print(name+suffix,len(pieces),'parts',sum(len(row[4]) for row in pieces)//3,'triangles',flush=True)
    return record

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('models',nargs='*')
    parser.add_argument('--source',type=Path,default=Path.home()/'Downloads')
    parser.add_argument('--out',type=Path,required=True)
    args=parser.parse_args()
    for name in args.models or sources:build(name,args.source/sources[name][0],args.out.resolve())
