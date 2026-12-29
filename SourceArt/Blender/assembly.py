"""Re-rig licensed artist geometry in Blender, using measured axle centres.

Run from the Unity project root with Blender's bpy Python environment.
SourceArt/Blender/assembly.py [name ...] regenerates selected .blend/.sgmesh
files. Registry holds public specifications, fitment holds artist conventions.
"""
from geometry import *
sys.path.insert(0,str(ROOT/'SourceArt/Vehicles'))
sys.path.append(str(ROOT/'SourceArt'))
from Registry import cars
import hashlib,json,detail,production,wetkit,wheeltravel
from production import CRED,CAR_TEX,normalized,geometry,make_mesh
from fitment import fits,classify
import paddock
from collections import defaultdict
from scipy.spatial import cKDTree
from components import Components
from roadparts import islands
from instruments import dial

META=ROOT/'SourceArt/Vehicles/Assembly.json'
def subset(data,mask):
    p,n,uv,idx,col=data
    ids,t=np.unique(idx[mask].ravel(),return_inverse=True)
    return p[ids],n[ids],uv[ids],t.reshape((-1,3)),col[ids]
def grouped(data,tags):
    for k in np.unique(tags):yield int(k),subset(data,tags==k)
def reindex_dense(g,kind):
    # The 919's original tessellation is sub-pixel even on the near LOD.
    # Collapse within a physical tolerance, constrain normals and UVs, and
    # pin extrema (including the measured shoulders and tyre envelopes).
    p,n,u,ix,c=g
    if len(ix)<3000:return g
    opt=detail.opt
    key=kind.split('@')[0]
    panel=key in ('Wrap','Paint','Glass','Roof','Factory')
    budget=.207 if panel else .081 if key=='Low' else .142
    distance=.00148 if panel or key=='Rubber' else .00294
    lock=np.zeros(len(p),dtype=np.uint8)
    shoulder=(p[:,2]>.293)&(p[:,2]<.75)
    lock[np.r_[p.argmin(axis=0),p.argmax(axis=0)]]=1
    if np.any(shoulder):
        ids=np.flatnonzero(shoulder)
        lock[ids[[p[ids,0].argmin(),p[ids,0].argmax()]]]=1
    v=np.ascontiguousarray(p,'f4')
    a=np.ascontiguousarray(np.hstack([n,u]) if '@' in kind else n,'f4')
    w=np.float32([.012 if panel else .008]*3+([.094]*2 if a.shape[1]>3 else []))
    src=np.ascontiguousarray(ix.ravel(),'u4')
    out=np.empty_like(src)
    count=opt.simplify_with_attributes(out,src,v,a,w,vertex_lock=lock,target_index_count=int(len(ix)*budget)*3,
            target_error=distance/max(.01,np.ptp(v,axis=0).max()),options=opt.SIMPLIFY_PRUNE)
    if not count:return g
    cached=np.empty(count,'u4')
    opt.optimize_vertex_cache(cached,out[:count],vertex_count=len(p))
    ids,ind,rev=np.unique(cached,return_index=True,return_inverse=True)
    order=np.argsort(ind);take=ids[order]
    return p[take],n[take],u[take],np.int32(np.argsort(order)[rev.ravel()].reshape(-1,3)),c[take]

def compact(g,kind,model=None):
    # Re-index heavily tessellated nuts, treads and trim for the close model.
    # Retain the artist's split normals and original UVs, including seams.
    p,n,u,f,c=g
    dense=kind=='Paint' and len(f)>280000
    if len(f)<1400 or (not dense and kind.split('@')[0] in ('Paint','Glass','Wrap','Rubber')):return g
    scalar=kind.split('@')[0]
    minimum=.656 if scalar in ('Paint','Glass','Cluster','Low') else .325 if scalar in ('Interior','Trim','Metal') else .225
    v=np.empty(len(p),dtype=detail.vertex)
    v['p']=p;v['n']=n;v['uv']=u
    v['rgba']=np.clip(c*255+.5,0,255)
    a,b=detail.reduce(v,np.uint32(f.ravel()),kind.encode(),False,True,model,True)
    if dense and len(b)<f.size*.37:return g
    if not dense and len(b)<minimum*f.size and scalar in ('Paint','Glass','Cluster','Low'):return g
    # A collapsed bumper tip moves the measured overhang. Keep the
    # source vertices of a piece when an extremum would be shortened.
    if np.max(abs(a['p'].min(axis=0)-p.min(axis=0)))>.00012 or np.max(abs(a['p'].max(axis=0)-p.max(axis=0)))>.00012:
        # Keep the original piece when it spans both overhangs.
        if np.ptp(p[:,1])>2.7 and np.max(abs(np.array([a['p'][:,1].min()-p[:,1].min(),a['p'][:,1].max()-p[:,1].max()])))>.00012:
            return g
    return a['p'].copy(),a['n'].copy(),a['uv'].copy(),np.int32(b.reshape((-1,3))),a['rgba'].astype('f4')/255
tints={'Carbon':0x24262a,'Signal':0xc71e24,'Trim':0x24262a,'DarkRoof':0x17191b,'Contrast':0x24252a,'Interior':0x26282b,'Rubber':0x292a2d,
    'Rim':0xb0b4bd,'Disc':0x8b8b8c,'Glass':0x566477,'Smoke':0x252931,'Bottom':0x15171b,
    'Seal':0x121418,'Metal':0xbfc2c7,'Hand':0x26282b,'Caliper':0xad3a26,'Indicator':0xd37e31,
    'Reflector':0x8f1012,'SideMirror':0x999b9f,'Cup':0xa9b3bf,'Stop':0xa90609,'Strip':0x8c0c09}
def import_source(name):
    if name=='SLS':
        import gullwing
        return gullwing.read(production.fetch(name),CAR_TEX)
    if name=='Altezza':
        import altezza_trd
        return altezza_trd.read(production.fetch(name),CAR_TEX)
    reset()
    file,textures=production.extract(name)
    assert hashlib.sha256(file.read_bytes()).hexdigest()==CRED[name]['sha256'],name
    bpy.ops.import_scene.gltf(filepath=str(file),import_pack_images=True,merge_vertices=False)
    cfg=fits[name]
    body=defaultdict(list);rolling=[]
    matrix=np.diag([cfg.axis,cfg.axis,1]) if abs(cfg.axis)==1 else np.array([[0,1,0],[-1,0,0],[0,0,1]])*np.array([1 if cfg.axis==-2 else -1]*2+[1])
    for ob in list(bpy.context.scene.objects):
        if ob.type!='MESH' or not len(ob.data.polygons):continue
        m=ob.data.materials[0].name if len(ob.data.materials) else 'material'
        family,k=classify(name,ob.name,m)
        if not k:continue
        # The G80 discs have tiled colour UVs but a separate full stamp.
        if name=='M3Comp' and m in ('3erg20_stitch_WHEEL.001_11','3erg20_stitch_WHEEL.001_10'):
            ob.data.uv_layers.active_index=1
        p,n,u,idx=geometry(ob)
        p=p@matrix.T;n=n@matrix.T
        key=k.split('@')[0];col=tints.get(key,0xffffff)
        if key=='Paint':col=cars[name].colour
        if k.endswith('@'):
            k=key
            if m in textures:
                label,ext,b=textures[m]
                path=CAR_TEX/(label+ext)
                if not path.exists() or path.stat().st_size!=len(b):path.write_bytes(b)
                k+='@'+label
                col=0xffffff
        c=np.tile(np.array(rgba(col),np.float32)/255,(len(p),1))
        if name=='EcoGT':
            attr=ob.data.color_attributes[0]
            rgb=np.empty((len(attr.data),4),'f4')
            attr.data.foreach_get('color',rgb.ravel())
            if attr.domain=='POINT':c[:]=rgb
            else:
                v=np.empty(len(ob.data.loops),'i4')
                ob.data.loops.foreach_get('vertex_index',v)
                c[v]=rgb
        data=(p,n,u,idx,c)
        for fam,mat,g in separate(name,ob.name,m,family,k,data):
            if fam=='Wheels':rolling.append((mat,g))
            else:body[(fam,mat)].append(g)
    if name=='M3Comp':
        from moulding import bonnet
        original,=body.pop(('Shell','BonnetStamp'))
        body['Shell','Trim'].append(bonnet(original,body['Shell','Carbon']))
    if name=='Fit':
        # This single-atlas export was split at the GLB index limit. Join
        # the streams before locating complete wheels and steering islands.
        source=body.pop(('Shell','Wrap@Fit_0'))
        p,n,u,f,c=zip(*source)
        elements=np.concatenate([ix+base for ix,base in zip(f,np.cumsum([0]+list(map(len,p)))[:-1])])
        packet=(np.concatenate(p),np.concatenate(n),np.concatenate(u),elements,np.concatenate(c))
        for fam,mat,g in jazz(packet):
            if fam=='Wheels':rolling.append((mat,g))
            else:body[(fam,mat)].append(g)
    reset()
    return body,rolling
def special(data,kind):
    p,n,u,f,c=data
    c[:]=np.array(rgba(tints.get(kind,0xffffff)),np.float32)[None,:]/255
    return p,n,u,f,c
from functools import lru_cache
@lru_cache(4)
def atlas(label):
    from PIL import Image
    with Image.open(next(f for f in CAR_TEX.glob(label+'.*') if f.suffix.lower() in ('.png','.jpg','.jpeg'))) as im:
        return np.asarray(im.convert('RGB'))

def colours(label,uv):
    a=atlas(label)
    u,v=(uv%1).T
    return a[np.int32((1-v)*(len(a)-1)+.5),np.int32(u*(a.shape[1]-1)+.5)].astype('f4')

def jazz(g):
    p,n,u,ix,c=g
    components,lo,hi=islands(p,ix)
    mid=(lo+hi)*.5
    tyre=(abs(mid[:,0])>33)&(hi[:,2]<-4.4)&(hi[:,1]-lo[:,1]<37)&(lo[:,2]>-43.5)&(hi[:,0]-lo[:,0]<14.5)
    tyre&=np.minimum(abs(mid[:,1]-64.3),abs(mid[:,1]+75))<18.7
    hub=(abs((hi+lo)*.5-[-20,28.6,4.75])<[12,7,10.5]).all(axis=1)&(lo[:,1]>18)&(hi[:,1]<40)&(hi[:,0]-lo[:,0]<27)
    x,y,z=p[ix].mean(axis=1).T
    x=abs(x)
    radial=np.hypot(np.where(y>0,y-64.27,y+75.0),np.where(y>0,z+24.49,z+23.53))
    from PIL import Image
    image=np.asarray(Image.open(CAR_TEX/'Fit_0.png'))
    a,b=(u[ix].mean(axis=1)%1).T
    rgba=image[np.int32((1-b)*1023+.5),np.int32(a*1023+.5)]
    masks=np.zeros(len(x),'u1')
    masks[(rgba[:,3]<121)&(z>7.6)&(x<43)]=1
    masks[(y>77)&(x>23)&(z>-8.4)&(z<10)&(rgba[:,3]<231)]=2
    masks[(y< -87)&(x>29)&(z>-.5)&(z<20)&(rgba[:,0]>108)&(rgba[:,2]<100)]=3
    masks[(x>46)&(y>30)&(y<34.87)&(z>12.6)&(z<21.3)&(rgba[:,0]>81)]=4
    masks[hub[components]]=5
    wheel=tyre[components]&(radial<18.7)
    masks[wheel]=6
    masks[wheel&(radial<12.96)]=7
    for tag,data in grouped(g,masks):
        kind=['Wrap@Fit_0','Glass','Low','Cluster','SideMirror','Hand@Fit_0','Rubber@Fit_0','Rim@Fit_0'][tag]
        if '@' not in kind:data=special(data,kind)
        yield 'Wheels' if tag>=6 else 'Steering' if tag==5 else 'Shell',kind,data

def separate(name,obj,src,family,k,g):
    p,n,u,ix,c=g
    if name in paddock.series:
        yield from paddock.separate(name,obj,src,family,k,g)
        return
    if name=='GRYaris':
        import grfour
        yield from grfour.separate(obj,src,g)
        return
    if name in ('Yaris','LC500'):
        import roadfleet
        yield from roadfleet.split(name,obj,src,family,k,g,subset,islands,tints,cars[name].colour)
        return
    if name in ('Carrera','Bug','Savanna'):
        # Classification uses the original islands, before the metric fit.
        import roadparts
        which=roadparts.assign(name,obj,k,g,islands)
        if which is not None:
            for (node,mat),mask in which:
                block=subset(g,mask)
                if mat in ('Paint','Factory'):block[4][:]=np.array(rgba(cars[name].colour))/255
                elif '@' not in mat:block=special(block,mat)
                yield node,mat,block
            return
    if name=='EcoGT':
        # This export uses vertex colours in a single material for twelve
        # submeshes. Preserve the authored islands across file boundaries.
        key=np.int32(np.rint(c[ix[:,0],:3]*255))
        groups=(key[:,0]*256+key[:,1])*256+key[:,2]
        lookup={0x293994:'Paint',0x181818:'Carbon',0x4a2900:'Rim',0:'Glass',
                0xbdb5b5:'Metal',0x9c9c9c:'Trim',0xe7e7e7:'Metal',0xc6c6c6:'Disc',
                0x212121:'Rubber',0x424242:'Low',0xefefef:'Cup',0x525252:'Cluster',
                0xff7300:'Indicator',0xbd3121:'Cluster'}
        for index,d in grouped(g,groups):
            # Blender may round a channel when importing as an sRGB byte.
            if index not in lookup:
                def delta(v):return sum(((index>>s&255)-(v>>s&255))**2 for s in (0,8,16))
                close=min(lookup,key=delta)
                assert delta(close)<16,(index,close)
                index=close
            key=lookup[index]
            if key=='Paint':d[4][:]=np.array(rgba(cars[name].colour))/255
            elif key!='Rim':d=special(d,key)
            yield ('Wheels' if key in ('Rim','Disc','Rubber') else 'Shell'),key,d
        return
    if name=='LMS' and src=='car_livery':
        ids,lo,hi=islands(p,ix)
        wing=(lo[:,2]>1.855)&(hi[:,1]<-3.)&(hi[:,2]>2.66)
        for move,d in grouped(g,wing[ids]):yield family,k.replace('Wrap','Factory') if move else k,d
        return
    if name=='GT1' and src in ('Interior','Glass','Exterior'):
        ids,lo,hi=islands(p,ix)
        centers=(lo+hi)*.5;span=hi-lo
        x,y,z=centers.T
        if src=='Interior':
            roll=(np.abs(x)>.646)&(span[:,0]<.407)&(lo[:,2]<.642)&(hi[:,2]<.699)&(np.minimum(np.abs(y-1.274),np.abs(y+1.442))<.33)
            wheel=(x>.17)&(x<.45)&(lo[:,1]>.506)&(hi[:,1]<.65)&(lo[:,2]>.515)&(hi[:,2]<.79)
            tags=np.select([wheel,roll&(span[:,2]>.65),roll&(span[:,2]<.34)&(abs(x)<.948),roll],[1,2,3,4],0)
            for t,d in grouped(g,tags[ids]):
                if t==0:yield family,k,d
                elif t==1:yield 'Steering',k.replace('Interior','Hand'),d
                else:yield 'Wheels',k.replace('Interior',{2:'Rubber',3:'Disc',4:'Rim'}[t]),d
        elif src=='Glass':
            for t,d in grouped(g,np.select([y>1.3,y< -1.7],[1,2],0)[ids]):
                key=['Glass','Low','Cluster'][t]
                yield family,key,special(d,key)
        else:
            wing=(hi[:,1]<-1.96)&(lo[:,2]>.81)&(span[:,0]>.46)
            # The artist also includes a fixed blade. Replace it with the race wiper.
            static=(lo[:,1]>.667)&(hi[:,1]<1.391)&(np.abs(x)<.096)&(lo[:,2]>.674)&(span[:,0]<.11)
            for t,d in grouped(g,np.select([wing,static],[1,2],0)[ids]):
                if t==2:continue
                yield family,k.replace('Wrap','Factory') if t else k,d
        return
    if name=='MR2' and (k in ('Rim','Paint','Trim','Low') or k.startswith('Decals')):
        # The SW20 has the complete pop-up assembly below its closed covers.
        ids,lo,hi=islands(p,ix)
        a=(lo+hi)*.5
        x,y,z=np.abs(a[:,0]),a[:,1],a[:,2]
        pop=(lo[:,1]>.98)&(hi[:,1]<1.287)&(x>.224)&(x<.469)&(z>.3)
        tags=np.where(pop,1,0)
        if k=='Low' or k.startswith('Decals'):
            tags=np.select([pop,(y<0)&(x<.137)&(z>.39),(y<0)&(z>.398)&(x>.152)&(x<.405),y>0],[2,3,4,5],0)
        for t,d in grouped(g,tags[ids]):
            if t==0:yield family,('Trim' if k=='Low' else k),d
            elif t==1:
                key='Cup' if k=='Rim' else k
                yield 'Lift',key,special(d,key) if k!=key else d
            elif t==2:yield 'Lift','Low',special(d,'Low')
            else:
                key={3:'Back',4:'Cluster',5:'Clear'}[t]
                yield 'Shell',key,special(d,key)
        return
    if name=='Hako' and src=='Bumper':
        # The source bakes magenta into a shared metal and aero map.
        ids,lo,hi=islands(p,ix)
        yy=(lo[:,1]+hi[:,1])*.5
        lip=(yy>106)&(hi[:,2]<14)
        arch=(np.abs((lo[:,0]+hi[:,0])*.5+1.135)>39)&(hi[:,2]-lo[:,2]>28)
        tail=(yy< -113)&(lo[:,2]>35)
        for tag,d in grouped(g,np.select([tail,arch|lip],[1,2],0)[ids]):
            if tag:
                key='Factory' if tag==1 else 'Contrast'
                yield 'Shell',key,special(d,key)
            else:yield family,k,d
        return
    if name=='Hako' and src=='Parts':
        ids,lo,hi=islands(p,ix)
        x,y,z=((lo+hi)*.5).T;x=np.abs(x+1.135)
        tags=np.select([(y>120)&(x>24)&(z>23)&(z<34)&(hi[:,0]-lo[:,0]<12.4),
                        (y< -127)&(x>18)&(z>23)&(z<35)&(hi[:,0]-lo[:,0]<13.6)],[1,2],0)
        for t,d in grouped(g,tags[ids]):
            if t:yield 'Shell','Low' if t==1 else 'Cluster',special(d,'Low' if t==1 else 'Cluster')
            else:yield family,k,d
        return
    if name=='Hako' and src=='Wheels':
        ids,lo,hi=islands(p,ix)
        for rim,d in grouped(g,((hi[:,2]-lo[:,2])<35)[ids]):
            yield family,k.replace('Rubber','Rim') if rim else k,d
        return
    if name=='Mustang' and k=='Low':
        for rev,d in grouped(g,p[ix,1].mean(axis=1)<0):yield family,('Back' if rev else 'Low'),d
        return
    if name=='City' and k in ('Telemetry','Mirror'):
        panel=p[:,[0,2]]
        u[:]=(panel-panel.min(axis=0))/np.maximum(1e-6,np.ptp(panel,axis=0))
    if name=='Abarth' and k=='Low':
        for tag,d in grouped(g,p[ix,1].mean(axis=1)>0):yield family,('Low' if tag else 'Clear'),d
        return
    if name=='Uno' and k.startswith('Rubber'):
        a=p[ix].mean(axis=1)
        dist=np.hypot(np.where(a[:,1]<-6.55,a[:,1]+7.413,a[:,1]+5.701),a[:,2]-.2127)
        for tag,d in grouped(g,dist<.14):yield 'Wheels',k.replace('Rubber','Rim') if tag else k,d
        return
    if name=='Quattro' and src=='lambert4':
        for tag,d in grouped(g,p[ix,1].mean(axis=1)>0):yield family,('Low' if tag else 'Cluster'),d
        return
    if name=='LeMans' and k.startswith('Wrap'):
        # Carbon surround, side glass and windscreen share one atlas.
        # Mark the neutral cabin glazing by the authored UV islands.
        a=p[ix].mean(axis=1)
        x,y,z=np.abs(a[:,0]),a[:,1],a[:,2]
        tx,ty=u[ix].mean(axis=1).T
        uv=np.column_stack((tx,1-ty))
        windshield=((uv[:,0]<.23)&(uv[:,0]>.012)&(abs(uv[:,1]-.5)<.15)&
                    (x<.481)&(z>.538)&(z<1.011)&(y>.08))
        cockpit=(x<.473)&(z>.536)&(z<.987)&(y>.117)&(y<1.342)
        back=(x>.783)&(y<-1.42)&(z>.585)&(z<.742)
        tags=np.where(cockpit & windshield,1,np.where(back,2,0))
        for tag,d in grouped(g,tags):
            if tag==0:yield family,k,d
            elif tag==1:yield family,'Brow@LeMans_0',d
            else:yield family,'Cluster',special(d,'Cluster')
        return
    if name=='LeMans' and k.startswith('Rubber'):
        mid=box(p)[0];yz=p[ix].mean(axis=1)[:,1:]-mid[1:]
        for tag,d in grouped(g,(yz**2).sum(axis=1)<.244**2):
            yield family,k.replace('Rubber','Rim') if tag else k,d
        return
    if name=='E36' and src=='Mirror':
        for tag,d in grouped(g,p[ix,1].mean(axis=1)>6):
            yield family,'Metal' if tag else k,d
        return
    if name=='Roadster' and src=='Material.012':
        for tag,d in grouped(g,p[ix,1].mean(axis=1)<0):
            yield family,k.replace('Decals','Cluster') if tag else k,d
        return
    if name=='Kenmeri' and src in ['LampCover','Lights']:
        for tag,d in grouped(g,p[ix,1].mean(axis=1)>0):
            yield family,('Low' if src=='LampCover' else 'Cup') if tag else k,d
        return
    if name=='Trueno' and src=='LampCovers' and family=='Shell':
        for tag,d in grouped(g,p[ix,1].mean(axis=1)>0):
            yield family,'Indicator' if tag else k,d
        return
    yield family,k,g

def cloud(body,surfaces=None,nodes=None):
    return np.concatenate([p for (node,surface),arr in body.items()
      if (nodes==None or node in nodes) and (surfaces==None or surface.split('@')[0] in surfaces) for p,*_ in arr])
def box(p):
    lo,hi=np.min(p,axis=0),np.max(p,axis=0)
    return (lo+hi)*.5,hi-lo
def spin(data,axis,angle):
    p,n,_,_,_=data
    m=np.array(Matrix.Rotation(math.radians(angle),3,'X'))
    p[:]=(p-axis)@m.T+axis;n[:]=n@m.T
def roll(body,rolling,name):
    # Keep the SLS source in the showroom. Its distance layers do the
    # simplification only once, preserving the shallow stamped details.
    reduce_piece=(lambda data,*args:data) if name=='SLS' else compact
    dims=cars[name].metres
    L,W,H,wb,tf,tr,rf,rr,wf,wr=dims
    cfg=fits[name]
    rubber=np.concatenate([data[0] for k,data in rolling if k.split('@')[0]=='Rubber'])
    mid=box(rubber)[0]
    grouped_wheels=[[] for i in range(4)]
    for k,data in rolling:
        a=data[0][data[3]].mean(axis=1)
        group=(a[:,0]>mid[0]).astype('i4')+2*(a[:,1]<mid[1])
        for i,p in grouped(data,group):grouped_wheels[i].append((k,p))
    if name in ('E30','SVJ'):
        # The artist posed the car with steering lock. Recover each axle
        # direction from the tyre covariance before applying the game rig.
        for wheel in grouped_wheels[:2]:
            verts=np.concatenate([g[0] for k,g in wheel if k.split('@')[0]=='Rubber'])
            _,basis=np.linalg.eigh(np.cov(verts.T))
            axis=basis[:,0]*np.sign(basis[0,0])
            if abs(axis[0])<.8:continue
            rot=np.array(Vector(axis).rotation_difference(Vector((1,0,0))).to_matrix())
            center=box(verts)[0]
            for k,(p,n,u,ix,c) in wheel:
                p[:]=(p-center)@rot.T+center
                n[:]=n@rot.T
    tires=[box(np.concatenate([g[0] for k,g in wheel if k.split('@')[0]=='Rubber'])) for wheel in grouped_wheels]
    front,rear=[.5*(tires[i][0][1]+tires[i+1][0][1]) for i in (0,2)]
    assert front>rear and (front-rear)>.34*np.ptp(rubber[:,1]),(name,tires)
    floor=min(point[2]-.5*scale[2] for point,scale in tires)
    points=cloud(body)
    panels=cloud(body,('Paint','Wrap'),['Shell'])
    roof=cfg.cap or (cloud(body,('Roof','DarkRoof'))[:,2].max() if name in ('Cooper','City') else cloud(body,('Signal',))[:,2].max() if name=='LMP' else max(panels[:,2].max(),cloud(body,('Roof',))[:,2].max()) if name=='Hybrid' else panels[:,2].max())
    factor=H/(roof-floor)
    shoulder=panels[((panels[:,2]-floor)*factor>.293)&((panels[:,2]-floor)*factor<.75)]
    assert len(shoulder)>0
    center=.5*(shoulder[:,0].min()+shoulder[:,0].max())
    transverse=W/(cfg.wide or np.ptp(shoulder[:,0]))
    lo,hi=points[:,1].min(),points[:,1].max()
    extent=cfg.nose or (hi-front)/(hi-front+rear-lo)*(L-wb)
    bumper=wb*.5+extent
    src=np.array([lo,rear,front,hi])
    end=np.array([bumper-L,-wb*.5,wb*.5,bumper])
    print('Rig',name,'bumpers',end[[0,3]].round(4),'axles',src.round(5),'tyres',np.array([q[1] for q in tires]).round(4),flush=True)
    def transform(p):
        return np.column_stack(((p[:,0]-center)*transverse,np.interp(p[:,1],src,end),(p[:,2]-floor)*factor))
    scale=np.diff(end)/np.diff(src)
    pivots={'Steering':np.array(cfg.cockpit[:3])}
    if cfg.lift:
        pivots['Lift']=transform(np.array([[center,*cfg.lift[:2]]]))[0]
        # Vertices are already in metres. Place the spindle BELOW the rear
        # edge. The visible painted edge is not the mechanical hinge. Keep
        # the closed pose unchanged and seat the lower bezel inside the lip.
        if name=='MR2':pivots['Lift']=np.array([0.,1.553,.655])
        if name=='NSX':pivots['Lift']=np.array([0.,1.537,.661])
    for (node,k),arr in list(body.items()):
        for i,data in enumerate(arr):
            p,n,u,ix,c=data
            n[:,1]/=scale[(p[:,1]>rear).astype(int)+(p[:,1]>front)]
            n[:,0]/=transverse;n[:,2]/=factor
            n[:]=normalized(n);p[:]=transform(p)
            if k=='Roof':c[:,:3]=[.931,.926,.906]
            if node=='Lift' and cfg.lift[2]:spin(data,pivots[node],cfg.lift[2])
            arr[i]=reduce_piece(data,k,name)
    for i,wheel in enumerate(grouped_wheels):
        point,size=tires[i]
        side=(-1,1)[i%2];tire=rf if i<2 else rr
        offset=np.array([side*(tf if i<2 else tr)*.5,wb*(.5 if i<2 else -.5),tire])
        key='OEM'+str(i);pivots[key]=offset
        s=np.array([wf if i<2 else wr,tire*2,tire*2])/size
        assert np.isfinite(s).all()
        for k,data in wheel:
            p,n,u,ix,c=data
            p[:]=(p-point)*s+offset;n[:]=normalized(n/s)
            body[(key,k)].append(reduce_piece(data,k))
    for (node,k),group in body.items():
        if node=='Shell':
            for p,n,uv,ix,c in group:wheeltravel.clear(name,cars[name].metres,p,n)
    if name in ('Hybrid','EcoGT'):
        for key in list(body):body[key]=[reindex_dense(d,key[1]) for d in body[key]]
    return pivots,bumper


def slice_glass(g,field):
    # Split material boundaries through existing triangles. Interpolate all
    # attributes on the same edge in each pass, sharing the boundary position.
    p,n,u,ix,c=g
    packed=np.column_stack((p,n,u,c))
    value=field(p)
    signs=value[ix]>=0
    mixed=signs.any(axis=1)&~signs.all(axis=1)
    for inside in (False,True):
        untouched=(signs==inside).all(axis=1)
        if untouched.any():yield inside,subset(g,untouched)
        verts=[];tris=[]
        for face in ix[mixed]:
            base=len(verts)
            for a,b in zip(face,np.roll(face,-1)):
                sa=value[a]>=0;sb=value[b]>=0
                if sa==inside:verts.append(packed[a])
                if sa!=sb:
                    lo,hi=sorted((a,b))
                    w=value[lo]/(value[lo]-value[hi])
                    verts.append(packed[lo]+w*(packed[hi]-packed[lo]))
            for j in range(base+1,len(verts)-1):
                tris.append([base,j,j+1])
        if tris:
            a=np.asarray(verts)
            yield inside,(a[:,:3],normalized(a[:,3:6]),a[:,6:8],np.int32(tris),a[:,8:].copy())

def canopy(body):
    # The original R18 atlas uses dark grey for glass and pure white on
    # adjacent panels. Triangles span the painted frame. Cut to the original
    # projected contours, preserving the carbon roof and both A-pillars.
    def boundary(p):
        x,y,z=np.abs(p[:,0]),p[:,1],p[:,2]
        front=np.minimum.reduce([z-(.589-.102*x),.795+.048*x-z,
                    y-(.831-.225*x),.417-x])
        side=np.minimum.reduce([y-.116,.616-.32*(z-.519)-y,.801-z,
                    z-.557,x-.309+.22*(y-.38)**2])
        return np.maximum(front,side)
    for g in body.pop(('Shell','Brow@LeMans_0')):
        for glass,d in slice_glass(g,boundary):
            if glass:body['Shell','Glass'].append(special(d,'Glass'))
            else:body['Shell','Wrap@LeMans_0'].append(d)

def rig_cabin(name,body):
    def isolate(node,predicate,newKey):
        if node not in body:return
        rest=[]
        for data in body[node]:
            p,n,u,ix,c=data
            idx,lo,hi=islands(p,ix)
            hit=predicate(lo,hi)[idx]
            if hit.any() and newKey is not None:body[newKey].append(subset(data,hit))
            if not hit.all():rest.append(subset(data,~hit) if hit.any() else data)
        if rest:body[node]=rest
        else:del body[node]
    if name=='Roadster':
        # Aim the round insert within its bucket rather than overextending
        # the lid and exposing the void behind the reflector.
        for key in (('Lift','Low'),('Lift','Cup')):
            for d in body.get(key,()):spin(d,np.array([0,1.644,.607]),13.)
    if name=='EcoGT':
        isolate(('Shell','Carbon'),lambda lo,hi:(lo[:,1]<-2.1)&(lo[:,2]>.945)&(hi[:,0]-lo[:,0]>1.),('Shell','FactoryBase'))
    if name=='Hybrid':
        # The exterior asset has a sealed tub. Open the horizontal bulkhead
        # below the real glazing without disturbing the prescribed silhouette.
        node=('Shell','Wrap@Hybrid_13')
        def opening(p):
            x,y,z=p.T
            return np.minimum.reduce((.438-abs(x),y+.076,1.104-y,z-.24))
        body[node]=[d for src in body[node] for inside,d in slice_glass(src,opening) if not inside]
    if name=='MR2':
        # The bucket liner sits flush with the inside rim of the closed
        # opening. Raising it with the pop-up obscures the upper lens.
        isolate(('Lift','Trim'),lambda lo,hi:hi[:,2]>.66,('Shell','Trim'))
        isolate(('Lift','Paint'),lambda lo,hi:hi[:,2]<.58,('Shell','Trim'))
        # The inner foot of each well shares the black frame's edge on
        # the low-poly SW20. An island split alone kept that foot on the
        # motor and made it project through the bonnet when raised.
        for i,d in enumerate(body['Lift','Trim']):
            p,n,u,ix,c=d
            tri=p[ix]
            foot=(np.abs(tri[:,:,0]).min(1)<.36)&(tri[:,:,2].max(1)<.49)
            if np.any(foot):
                body['Shell','Trim'].append(subset(d,foot))
                body['Lift','Trim'][i]=subset(d,~foot)
        isolate(('Shell','Trim'),lambda lo,hi:(lo[:,1]>-.84)&(hi[:,1]<1.15)&((hi[:,0]-lo[:,0])>1.1)&(hi[:,2]>1.02),('Shell','Interior'))
        isolate(('Shell','Paint'),lambda lo,hi:(lo[:,1]<-1.8)&(hi[:,1]<-1.38)&(lo[:,2]>.818),('Shell','Factory'))
    if name=='SVJ':
        def wing(lo,hi):return (hi[:,1]<-1.69)&(lo[:,2]>.803)&(hi[:,2]>1.015)
        isolate(('Shell','Paint'),wing,('Shell','Factory'))
        isolate(('Shell','Carbon@SVJ_0'),wing,('Shell','FactoryBase'))
        isolate(('Shell','Metal'),wing,('Shell','FactoryBase'))
    if name=='Hako':
        isolate(('Shell','Trim@Hako_4'),lambda lo,hi:(lo[:,1]>1.365)&(hi[:,1]<1.395)&(lo[:,2]>.836),('Shell','SideMirror'))
    if name=='E30':
        isolate(('Shell','Paint'),lambda lo,hi:(hi[:,1]<-1.8)&(lo[:,2]>.848)&(hi[:,2]>1),('Shell','Factory'))
        isolate(('Shell','Interior'),lambda lo,hi:(lo[:,0]>-.558)&(hi[:,0]<-.16)&(lo[:,1]>.282)&(hi[:,1]<.477)&(lo[:,2]>.617)&(hi[:,2]<1.0),('Steering','Hand'))
        assert ('Steering','Hand') in body
    if name in ('E36','Roadster'):
        centre=np.array(fits[name].cockpit[:3])
        def wheel(lo,hi):
            size=hi-lo
            return ((abs((lo+hi)/2-centre)<[.047,.06,.036]).all(axis=1)&
                (size[:,0]>.26)&(size[:,0]<.38)&(size[:,2]>.26))
        isolate(('Shell','Trim'),wheel,('Steering','Hand'))
        assert ('Steering','Hand') in body,name
    if name=='Uno':
        isolate(('Shell','Wrap@Uno_0'),lambda lo,hi:(np.abs(lo[:,0]+hi[:,0])>1.4)&(lo[:,2]>.9)&(hi[:,2]<1.033)&(hi[:,1]-lo[:,1]<.041),('Shell','SideMirror'))
    if name=='Golf':
        # Preserve the stock mirror body and split only its reflective face.
        src=body.pop(('Shell','Metal'))
        for g in src:
            p,n,u,ix,c=g
            loc=p[ix].mean(axis=1)
            mask=(abs(loc[:,0])>.704)&(loc[:,2]>.924)&(loc[:,1]<.582)&(n[ix].mean(axis=1)[:,1]<-.72)
            for flag,d in grouped(g,mask):
                body['Shell','SideMirror' if flag else 'Metal'].append(d)
    if name=='Abarth':
        isolate(('Shell','Trim'),lambda lo,hi:(lo[:,0]>-.50)&(hi[:,0]<-.188)&(lo[:,1]>.30)&(hi[:,1]<.565)&(lo[:,2]>.836)&(hi[:,2]<1.162),('Steering','Hand'))
        assert ('Steering','Hand') in body
    if name=='Quattro':
        # Retire the OE spoiler when an alternative is selected.
        isolate(('Shell','Wrap@Quattro_9'),lambda lo,hi:(hi[:,2]>1.06)&(lo[:,1]<-1.82)&(lo[:,2]>.97),
                ('Shell','Factory@Quattro_9'))
    if name=='FordGT':
        # The rim and the drilled spokes share a material with the dashboard.
        def column(lo,hi):
            centre=(lo+hi)*.5
            return ((abs(centre-[.455,.35,.594])<[.016,.04,.039]).all(axis=1)&
                    (lo[:,1]>.24)&(hi[:,1]<.46)&(hi[:,0]-lo[:,0]>.12))
        isolate(('Shell','Interior'),column,('Steering','Hand'))
        assert ('Steering','Hand') in body,name
    if name=='Kenmeri':
        # The black hull in this exterior-only model spans both seats.
        # Retain the recessed grille sections, remove the opaque shelf.
        isolate(('Shell','Interior'),lambda lo,hi:lo[:,1]<0,None)
    if name=='LeMans':
        canopy(body)
        assert ('Shell','Glass') in body
    if name=='Roadster':
        isolate(('Shell','Trim'),lambda lo,hi:(lo[:,2]>.82)&(hi[:,2]<.97)&(abs((lo[:,0]+hi[:,0])*.5)>.78),('Shell','SideMirror'))
    for (node,k),pieces in list(body.items()):
        if k!='SideMirror':continue
        for p,n,u,ix,c in pieces:
            for sign in (1,-1):
                side=p[:,0]*sign>0
                if not np.any(side):continue
                glass=p[side][:,[0,2]]
                u[side]=.024+.952*(glass-glass.min(axis=0))/np.maximum(.001,np.ptp(glass,axis=0))

def donor_parts(key):
    for ob,mat,org,v,idx in detail.load(key):
        yield ob.decode(),mat.decode(),(v['p'][:,[0,2,1]].copy(),v['n'][:,[0,2,1]].copy(),v['uv'].copy(),
             idx.reshape((-1,3))[:,[0,2,1]].astype('i4'),v['rgba'].astype('f4')/255)

def classic_glass(body):
    # The hardtop has rubber surrounds and no glazing. Register the glass
    # of the next generation to the four groups of window openings.
    for ob,k,d in donor_parts('Kenmeri'):
        if ob!='Shell Glass':continue
        p,n,u,ix,c=d
        ids,lo,hi=islands(p,ix)
        for i,v in grouped(d,ids):
            b,t=lo[i],hi[i]
            if b[0]<-.25 and t[0]>.25:
                lower,upper=([-.725,.191,.886],[.725,.715,1.313]) if t[1]>0 else ([-.675,-1.626,.926],[.675,-1.071,1.282])
            else:
                yl,yh=( -1.015,-.494) if t[1]<0 else (-.497,.527)
                lower,upper=([.622,yl,.881],[.744,yh,1.297]) if b[0]>0 else ([-.744,yl,.881],[-.622,yh,1.297])
            scale=(np.array(upper)-lower)/np.maximum(t-b,.00001)
            v[0][:]=(v[0]-b)*scale+lower;v[1][:]=normalized(v[1]/scale)
            body['Shell','Glass'].append(v)

def gt_cabin(name,body):
    # Only include parts behind the windscreen in the two exterior-only
    # supercars. Register around the steering column and retain the seats.
    cfg=fits[name]
    base=fits['FordGT'].cockpit
    target=np.array(cfg.cockpit[:3])
    for ob,k,d in donor_parts('FordGT'):
        if not (ob=='Shell Interior' or ob.startswith('Steering ')):continue
        p,n,u,ix,c=d
        steering=ob.startswith('Steering ')
        if steering:
            scale=cfg.cockpit[4]/base[4]
            p[:]=p*scale+target
        else:
            scale=np.array(cfg.room)*[-1,1,1]
            p[:]=(p-base[:3])*scale+target
            n[:]=normalized(n/scale)
            ix[:]=ix[:,::-1].copy()
            top=1.132 if name=='R8' else 1.006
            keep=(p[ix,2].max(axis=1)<top)&(np.abs(p[ix,0]).max(axis=1)<.869)
            d=subset(d,keep)
        body[('Steering' if steering else 'Shell',k)].append(d)

telemetry_mounts={
    # Position relative to the measured hub, face width and height. The
    # GT1 and its donor race wheels retain an unused blue screen recess.
    'LMP':(.0,-.023,.022,.147,.079),
    'GT1':(-.014,-.027,.055,.141,.075),
    'LMS':(-.015,-.029,.059,.152,.08),
    'Hybrid':(-.012,-.026,.049,.128,.071),
    'EcoGT':(-.015,-.029,.056,.144,.078)
}
def wheel_screen(name,body):
    x,y,z,w,h=telemetry_mounts[name]
    cfg=fits[name]
    for ob,k,d in donor_parts('City'):
        if k!='Telemetry':continue
        p,n,uv,ix,c=d
        hgt=h*(uv[:,1]-.5)
        p[:]=np.column_stack((x+w*(uv[:,0]-.5),y+hgt*cfg.cockpit[5],z+hgt))+cfg.cockpit[:3]
        body['Steering','Telemetry'].append(d)
        return
    raise ValueError('Missing digital display substrate')

def race_interior(name,body):
    # The GT1 artist rig contains a driver bucket and a wheel. Transfer
    # these parts only into the empty race shells, preserving the glazing.
    cfg=fits[name];orig=fits['GT1'].cockpit
    if name=='EcoGT':
        # Fit the credited Ford GT dashboard between the race car wheel
        # housings. Its single-material source had no instrument panel.
        for ob,k,d in donor_parts('FordGT'):
            if ob!='Shell Interior':continue
            p,n,u,ix,c=d
            ids,lo,hi=islands(p,ix)
            dash=(lo[:,1]>.31)&(hi[:,1]<1.01)&(hi[:,0]-lo[:,0]>.98)
            if not dash.any():continue
            p,n,u,ix,c=subset(d,dash[ids])
            scale=np.array([-1.052,1.31,1.147])
            p[:]=(p-[0,.354,.683])*scale+[0,.589,.686]
            body['Shell','Interior'].append((p,normalized(n/scale),u,ix[:,::-1].copy(),c))
            break
    column=np.array(cfg.cockpit[:3])
    for ob,k,d in donor_parts('GT1'):
        if ob!='Shell Interior@GT1_4' and not ob.startswith('Steering '):continue
        p,n,u,ix,c=d
        if ob.startswith('Steering '):
            p[:]=p*(cfg.cockpit[4]/orig[4])+column
            body['Steering',k].append(d)
            continue
        scale=np.array(cfg.room)*np.array([np.sign(column[0]),1,1])
        p[:]=(p-orig[:3])*scale+column
        n[:]=normalized(n/scale)
        if scale[0]<0:ix[:]=ix[:,::-1].copy()
        limit=.846 if name=='LMS' else .494
        cap=.84 if name=='LMS' else .685
        tri=p[ix]
        cut=(np.max(np.abs(tri[:,:,0]),axis=1)<limit)&(tri[:,:,2].max(axis=1)<cap)&(tri[:,:,1].max(axis=1)<1.03)
        # Keep the full driver's seat shell behind the harness.
        cut|=(np.abs(tri[:,:,0]-column[0]).max(axis=1)<.31)&(tri[:,:,1].max(axis=1)<column[1]-.16)&(tri[:,:,2].max(axis=1)<cap+.111)
        if name=='EcoGT':cut&=tri[:,:,1].max(axis=1)<.487
        if cut.any():
            # Remove donor branding from the co-driver side of the panel.
            tri=p[ix].mean(axis=1)
            panel=cut&(tri[:,1]>column[1]-.032)&(tri[:,2]>column[2]-.116)&(np.sign(column[0])*tri[:,0]<.102)
            if panel.any():body['Shell','Carbon'].append(special(subset(d,panel),'Carbon'))
            if (cut&~panel).any():body['Shell',k].append(subset(d,cut&~panel))

def transfer(name,body):
    # Source instrument board/steering assembly from the credited Trueno,
    # ONLY when the licensed exterior lacks it. Never change the car shell.
    cfg=fits[name]
    if name=='Hako':classic_glass(body)
    if not cfg.donor:return
    if cfg.donor=='GT':return gt_cabin(name,body)
    if cfg.donor=='Racing':return race_interior(name,body)
    column=np.array(cfg.cockpit[:3])
    old=np.array(fits['Trueno'].cockpit[:3])
    side=np.sign(column[0])
    for ob,mat,org,v,idx in detail.load('Trueno'):
        k=mat.decode()
        steering=ob.startswith(b'Steering ')
        if steering and cfg.donor=='Fascia':continue
        if not steering and not (cfg.donor in ('Cabin','Fascia') and k.startswith('Interior@Trueno_')):continue
        p=v['p'][:,[0,2,1]].copy()
        n=v['n'][:,[0,2,1]].copy()
        ix=idx.reshape((-1,3))[:,[0,2,1]].astype('i4')
        u=v['uv'].copy()
        c=v['rgba'].astype('f4')/255
        if steering:
            scale=cfg.cockpit[4]/fits['Trueno'].cockpit[4]
            p=p*scale+column
        else:
            # Keep the original seats, centre console and fascia below the
            # waistline. Exclude pillars, headliner and duplicate door shells.
            footwell=name in ('Uno','Golf','Abarth')
            cut=(np.max(p[ix,2],axis=1)<.942)&(np.min(p[ix,1],axis=1)>-1.14)&(np.max(p[ix,1],axis=1)<(.99 if footwell else .68))
            if cfg.donor=='Fascia':cut&=p[ix,1].max(axis=1)>.055
            if not cut.any():continue
            p,n,u,ix,c=subset((p,n,u,ix,c),cut)
            scale=np.array(cfg.room)*np.array([side,1,1])
            p=(p-old)*scale+column
            n=normalized(n/scale)
            if footwell:
                p[:,2]-=.072 if name=='Abarth' else .018
                p[:,2]-=.096*np.clip((p[:,1]-.754)/.20,0,1)
                p[:,1]=np.minimum(p[:,1],.799 if name=='Golf' else .874 if name=='Uno' else .994)
            if name in ('Quattro','Corolla'):
                # Extend the source fascia beneath the bottom windscreen seal.
                # Keep the seat and the face of the original cluster fixed.
                fade=np.clip((p[:,1]-.56)/.091,0,1)*np.clip((p[:,2]-.72)/.11,0,1)
                p[:,1]+=fade*(.151 if name=='Quattro' else .054)
                p[:,2]+=fade*(.033 if name=='Quattro' else .012)
                p[:,0]*=1+fade*.044
            if side<0:ix=ix[:,::-1]
        body[('Steering' if steering else 'Shell',k)].append((p,n,u,ix,c))

def lining(name,body):
    if name not in ('Golf','Uno','Abarth','MR2','Savanna','Bug'):return
    # The open shell has no firewall. Re-use the original undertray of the
    # licensed Honda, folded up behind the front fascia and ahead of the cabin.
    for ob,mat,org,v,idx in detail.load('City'):
        if ob!=b'Shell Bottom':continue
        p=v['p'][:,[0,2,1]].copy()
        n=v['n'][:,[0,2,1]].copy()
        ix=idx.reshape((-1,3))[:,[0,2,1]].astype('i4')
        c=v['rgba'].astype('f4')/255
        p[:,0]*=cars[name].metres[1]*.463/.868
        p[:,2]=.244+.133*(p[:,2]-.193)+.54*np.clip((p[:,1]-.688)/.68,0,1)
        p[:,1]=np.clip(p[:,1],-1.24,.854)
        if name=='MR2':p[:,1]=.772*p[:,1]-.014
        if name=='Bug':p[:,1]=.675*p[:,1]-.08
        body['Shell','Interior'].append((p,n,v['uv'].copy(),ix,c*np.array([.18,.18,.19,1])))
        break

def screen(name,body):
    # Fit an inclined fourth-order polynomial through the actual glass,
    # sampling across the faces as well as along the marked UV borders.
    cfg=fits[name];spec=cars[name]
    x,y,z,*_=cfg.cockpit
    if name=='LMP':
        # Open LMP bathtub. Keep the fixed-width record in the table,
        # do not attach a transparent panel or either screen wiper.
        return ((0.,0.,1.,0.),(0.,)*6,0.,(0.,)*4,(0.,)*4,(0.,)*4)
    angleP=[]
    for p,n,u,ix,col in body['Shell','Glass']:
        tri=p[ix];v=tri.mean(axis=1)
        normals=normalized(np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]))
        sel=(v[:,1]>y-.31)&(abs(normals[:,1])>.19)&(abs(normals[:,0])<.68)&(v[:,2]>z-.175)
        t=tri[sel]
        if len(t):angleP.append(t)
    assert angleP,name+' lacks a windscreen'
    t=np.concatenate(angleP)
    cloud=[]
    for a in np.linspace(0,1,9):
        for b in np.linspace(0,1.-a,max(1,round((1.-a)*8)+1)):
            cloud.append(t[:,0]*a+t[:,1]*b+t[:,2]*(1-a-b))
    p=np.concatenate(cloud)
    p=p[(abs(p[:,0])<.39*spec.metres[1])&(p[:,2]>z-.115)]
    center=p[abs(p[:,0])<.125]
    if not len(center):center=p[abs(p[:,0])<.34]
    ymin=np.percentile(center[:,2],1);ymax=np.percentile(center[:,2],99)
    bottom=center[center[:,2]<ymin+.011];top=center[center[:,2]>ymax-.011]
    z0=np.max(bottom[:,1]);y0=ymin
    rise=ymax-ymin;run=z0-np.max(top[:,1])
    diagonal=math.hypot(rise,run)
    assert .19<diagonal<1.38,(name,bottom[:2],top[:2])
    cs,sn=rise/diagonal,run/diagonal
    h=p[:,2]-y0;d=p[:,1]-z0;r=p[:,0]**2
    u=h*cs-d*sn;f=h*sn+d*cs
    a=np.column_stack((np.ones(len(u)),u,u*u,r,r*u,r*r))
    good=(np.abs(f)<.21)&(u>-.03)&(u<diagonal+.083)
    for tol in [.042,.019,.01,.007]:
        poly=np.linalg.solve(a[good].T@a[good]+np.diag([.1,.4,.55,.8,1.4,1.5]),a[good].T@f[good])
        good=good&(np.abs(a@poly-f)<tol)
    blade=min(.43*spec.metres[1],max(.462,diagonal*.972))
    m=spec.metres[1]*.279
    print('Pane',name,np.round([y0,z0,cs,sn,diagonal],3),'rms mm',round(1000*np.sqrt(np.mean((a[good]@poly-f[good])**2)),2),flush=True)
    item=((y0,z0,cs,sn),tuple(poly),1 if x>=0 else -1,(m,.027,.138,blade),(-.041,.003,.124,min(blade*.915,m+.097)),(.075,1.585,.245,1.839))
    return item
def equipment(name,body,bumper):
    cfg=fits[name];spec=cars[name]
    l,w,h,wb,*_=spec.metres
    st=Components()
    st.L=bumper-.099;st.W=w/2;st.wb=wb;st.style=0;st.color=spec.colour
    rear,deck,sill=cfg.kit;st.wingY=bumper-l+rear;st.wingHeight=deck;st.sill=sill
    st.wing1=Part('Spoiler','Paint','Kits')
    st.wing2=Part('Blade','Carbon','Kits')
    st.aero=Part('Splitter','Carbon','Kits')
    st.aerokit()
    make_dial=dial
    if name=='SLS':
        import gullwing
        gullwing.fit_aero(st)
        make_dial=gullwing.dial
    raceWing=next((k for group,k in body if group=='Shell' and k.startswith('Factory') and body[group,k]),None)
    if name in ('LeMans','LMP','GT1','LMS','Hybrid','EcoGT') or name in paddock.series:
        assert raceWing,name+' has no adjustable flap'
        # The endplates belong to the main body. Replace only the original
        # adjustable flap, rotating it about its forward chord line.
        for label,material,pitch,chord in [('Spoiler','Paint',-5,1.08),('Blade','Carbon',-12,1.23)]:
            parts=[]
            for data in body['Shell',raceWing]:
                copy=tuple(t.copy() for t in data)
                p,n,u,ix,c=copy
                pivot=np.array([0,p[:,1].max(),p[:,2].min()])
                p[:,1]=(p[:,1]-pivot[1])*chord+pivot[1]
                n[:,1]/=chord
                n[:]=normalized(n)
                spin(copy,pivot,pitch)
                c[:,:3]*=.184 if material=='Carbon' else 1.
                parts.append(copy)
            o=make_mesh(label,material,parts,(0,0,0),'Kits')
            o.hide_render=True;o.hide_set(True)
        extras=[st.aero]
    else:extras=[st.wing1,st.wing2,st.aero]
    for part in extras:
        o=part.bake();o.hide_render=True;o.hide_set(True)
    # The working movable instruments are modular workshop parts.
    x,y,z=cfg.cockpit[:3]
    m=Part('Dial bezels','Interior','Cabin');g=Part('Gauge printing','Dials','Cabin')
    speed=200 if spec.power[1]<170 else 260 if spec.power[1]<310 else 340
    if name in ('SLS','AMGGT','AMGGT16'):speed=360
    rpm=math.ceil(spec.power[5]/1000)+1
    if name=='City' or name in telemetry_mounts or ('Shell','Telemetry') in body:return speed,rpm*1000
    col=0xffb26f if name in ('E36','Kenmeri') else 0xe9ebdf
    depth,up={'Roadster':(.138,.082),'E36':(.119,.063),'Kenmeri':(.141,.097),
              'Abarth':(.127,.02),'Swift':(.12,.027),'Fit':(.14,.093),'Elise':(.092,.045),'Cooper':(.213,.047),'Corolla':(.221,.057),'Quattro':(.205,.067),
              'FordGT':(.154,.046),'LeMans':(.161,.038),
              'Hako':(.091,.061),'MR2':(.141,.02),'E30':(.156,.035),'Mustang':(.127,.003),
              'R8':(.114,.014),'SVJ':(.13,.011),'Carrera':(.201,.068),'Savanna':(.15,.047),'Bug':(.145,.046),
              'LMP':(.113,.018),'GT1':(.096,.043),'LMS':(.101,.036),'Hybrid':(.089,.039)}.get(name,(.169,.059))
    span=.071 if name=='Mustang' else .058
    if name in ('AMGGT','AMGGT16'):
        depth,up,span=.258,.0233,.1014
    for offset,title,maxVal in ((-span,'Speed',speed),(span,'Rev',rpm)):
        make_dial(m,g,Vector((x+offset,y+depth,z+up)),.0488 if name in ('AMGGT','AMGGT16') else .051,col,title,maxVal,(12 if speed==360 else 10) if title=='Speed' else rpm,spec.power[5]/1000)
    m.bake();g.bake()
    return speed,rpm*1000

def seat_lmp_lenses():
    # The four oblique end caps straddle the paint on the R8 LMP.
    # Seat their existing cylinders 4.2 mm farther back along the bore.
    # Keep the lamp centres, diameters, split normals and UVs intact.
    lens,=[ob for ob in bpy.context.scene.objects if ob.type=='MESH' and ob.get('surface')=='Cluster']
    mesh=lens.data
    p=np.empty((len(mesh.vertices),3),'f')
    mesh.vertices.foreach_get('co',p.ravel())
    offset=-2.108071-(p[:,1].min()+lens.location.y)
    assert -.005<offset<.00001 and p[:,1].max()<-1.9
    p[:,1]+=offset
    mesh.vertices.foreach_set('co',p.ravel())
    mesh.update()


def build_local(name,registry):
    # These GLBs need their own lamp, axle and cabin extraction. Assemble
    # in isolation so no temporary export path leaks into the next car.
    import geometry as G
    import tempfile,shutil
    original=G.SOURCE,G.DEST,production.CAR_TEX
    source=production.fetch(name)
    with tempfile.TemporaryDirectory(prefix='simgt-') as folder:
        out=Path(folder)
        try:
            if name=='AMGGT':
                import c190
                record=c190.build(source,out)
            elif name in ('Mazda787B','Ferrari499P','Porsche963'):
                import prototypes
                record=prototypes.build(name,source,out)
            elif name in ('Z432','Z240'):
                import fairlady
                record=fairlady.build(name,source,out)
            elif name in ('AZ1','Prius'):
                import compact_pair
                record=compact_pair.build(name,source,out)
            elif name in ('Evo3','Evo9','EvoX','Evo9Wide'):
                import evolution
                record=evolution.build(name,source,out)
            elif name=='GRSupra':
                import gr_supra
                record=gr_supra.build(source,out)
            else:
                if name=='Supra':
                    import supra_oem
                    supra_oem.build(source,out)
                elif name=='AMGGT16':
                    import amg2016,c190
                    cabin=production.fetch('AMGGT')
                    if not (production.CAR_TEX/'AMGGT_6.png').exists():
                        production.CAR_TEX=out/'CarMaps'
                        production.CAR_TEX.mkdir()
                        c190.textures(cabin,production.CAR_TEX)
                    amg2016.build(source,cabin,out)
                else:
                    raise KeyError(name)
                record=json.loads((out/'Assembly.json').read_text())
        finally:
            G.SOURCE,G.DEST,production.CAR_TEX=original
        copies=[(out/(name+'.blend'),G.SOURCE)]
        copies.extend((out/(name+suffix+'.sgmesh'),G.DEST) for suffix in ('',*detail.levels))
        copies.extend((file,production.CAR_TEX) for file in (out/'CarMaps').glob('*.png'))
        for file,where in copies:
            if not file.is_file():raise FileNotFoundError(file)
        for file,where in copies:
            where.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(file,where/file.name)
        registry[name]=record
        wetkit.glass[name]=record['pane']
        META.write_text(json.dumps(registry,indent=2,default=float)+'\n')

def build(name,registry):
    if name in ('AMGGT','AMGGT16','Supra','GRSupra','Evo3','Evo9','EvoX','Evo9Wide',
                'Mazda787B','Ferrari499P','Porsche963','Z432','Z240','AZ1','Prius'):
        return build_local(name,registry)
    spec=cars[name];cfg=fits[name]
    body,wheels=import_source(name)
    pivots,bumper=roll(body,wheels,name)
    if name=='GRYaris':
        import grfour
        grfour.prepare(body)
    rig_cabin(name,body)
    if name in ('Yaris','Altezza','LC500','Kenmeri'):
        import roadfleet
        roadfleet.finish(name,body,subset,islands,cfg)
    transfer(name,body)
    lining(name,body)
    if name in telemetry_mounts:wheel_screen(name,body)
    production.occlusion(body)
    for (node,k),parts in body.items():
        if not parts:continue
        kind=k.split('@')[0]
        coll='Body'
        if node.startswith('OEM'):coll='Road wheels'
        elif node=='Steering' or kind in ('Hand','Interior'):coll='Cabin'
        elif node=='Lift' or kind in ('Cluster','Low','Stop','Back','Strip','Cup','Position','Indicator','Clear'):coll='Lamps'
        elif kind=='Glass':coll='Glass'
        make_mesh(node+' '+k,k,parts,pivots.get(node,(0,0,0)),coll)
    pane=screen(name,body)
    speed,rpm=equipment(name,body,bumper)
    if name=='Trueno':
        import trueno_cooling
        trueno_cooling.fit()
    registry[name]=dict(bumper=round(bumper,6),pane=pane,speed=speed,rpm=rpm)
    wetkit.glass[name]=pane
    if name!='LMP':wetkit.build(name)
    scene=bpy.context.scene
    scene['reference_m']=list(spec.metres)
    scene['front_bumper']=bumper
    credit=bpy.data.texts.new('CREDITS')
    credits=[name]+(['GT1'] if cfg.donor=='Racing' else ['FordGT'] if cfg.donor=='GT' else ['Trueno'] if cfg.donor else ['Kenmeri'] if name=='Hako' else [])+(['City'] if name in ('Golf','Uno','Abarth','MR2','Savanna','Bug') else [])
    if name in telemetry_mounts:credits.append('City')
    if name=='EcoGT':credits.append('FordGT')
    for k in credits:
        credit.write(json.dumps(CRED[k],ensure_ascii=False,indent=2)+'\n')
    credit.write('Metric conversion, articulated parts and game material assignments for SimGT.\n')
    if cfg.donor:credit.write('Supplementary cabin parts adapted from '+credits[1]+'.\n')
    if name=='LMP':seat_lmp_lenses()
    from spindle import register
    register(name,spec.metres)
    save(name)
    detail.bake(name)
    META.write_text(json.dumps(registry,indent=2,default=float)+'\n')
def save_windows(registry):
    wetkit.save_windows(registry)
if __name__=='__main__':
    registry=json.loads(META.read_text()) if META.exists() else {}
    try:
        for name in sys.argv[1:] or cars:build(name,registry)
    finally:save_windows(registry)
