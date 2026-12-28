"""Rebuild the road cars with Blender 4.5 LTS. See Vehicles/Credits.json.

Real-car surfaces from credited CC BY artists. Re-rig metric suspension,
split static and moving parts, re-author paint, lenses, UVs, brakes, interiors,
optional aero and axle locations. Do not run any scripts embedded in an asset.
"""
from geometry import *
from components import Components
import wetkit,cabintrim,retractable,surfacing,gtr
from instruments import extract_steering,wheelbase,production_dials
from brightwork import details,HINGE
from mirrors import extract_mirrors,mirror_fit
from collections import defaultdict
from types import SimpleNamespace
import json,subprocess
from scipy.ndimage import gaussian_filter,map_coordinates
from scipy.spatial import cKDTree
from mathutils import Matrix
from mathutils.bvhtree import BVHTree

CRED=json.loads((ROOT/'SourceArt/Vehicles/Credits.json').read_text())
FOLDER=ROOT/'.work/vehicles'
CAR_TEX=ROOT/'Assets/Resources/CarMaps'
# length/width/height/wheelbase, front/rear track, two rolling radii, two tyre widths.
# Then source-space axle centres, ground and roof, and per-car cabin data.
settings={
 'FD':((4.285,1.760,1.230,2.425,1.460,1.460,.313,.316,.235,.255),(-1,0,-6.437,-.229,1.770,5.021,4.57),(.333,.721,-1.827,.805,.145,0xd02b23,'RX-7')),
 'Civic':((4.180,1.695,1.36,2.620,1.480,1.480,.298,.298,.195,.195),(-1,.001,-1.241,1.237,.002,1.279,1.652),(.352,.767,-1.313,1.19,.139,0xeee9db,'TYPE R')),
 'R34':((4.60,1.78,1.36,2.665,1.480,1.490,.326,.326,.245,.245),(-1,0,-2.86,2.47,-.013,2.657,3.678),(.351,.79,-1.983,.971,.12,0x1548bc,'GT-R')),
 'Ferrari':((4.527,1.937,1.211,2.650,1.672,1.606,.336,.357,.235,.295),(1,-.003,1.155,-1.496,0,1.236,1.94),(-.345,.756,-1.824,.893,.136,0xc91718,'458')),
 'Turbo':((4.291,1.775,1.320,2.272,1.431,1.501,.312,.317,.205,.225),(-1,0,-1.604,.982,.095,1.531,2.155),(-.36,.762,-1.632,.774,.139,0x76a2a0,'930')),
 'R35':((4.655,1.895,1.37,2.78,1.590,1.600,.356,.354,.255,.285),(-1,-2.1425,-2.25,.455,-.324,1.021,1.832),(-.386,.791,-1.943,1.003,.133,0xb9babe,'GT-R'))
}
white=0xffffff;alum=0xaeb4bd;metal=0xc7cbd1;smoke=0x435366;dark=0x17191c;matte=0x31363e;red=0xe31314
def fetch(name):
    FOLDER.mkdir(parents=True,exist_ok=True)
    f=FOLDER/(name+'.glb')
    if CRED[name].get('localFile'):
        # The release includes adapted runtime data. Raw originals stay local.
        # Never substitute a web mirror or silently fetch another version.
        import hashlib
        info=CRED[name]
        if not f.is_file() or hashlib.sha256(f.read_bytes()).hexdigest()!=info['sha256']:
            raise FileNotFoundError('Supply the credited local original '+info['localFile']+' as '+str(f))
        return f
    if not f.exists():subprocess.run(['curl','-fsSL','--retry','3',CRED[name]['file'],'-o',str(f)],check=True)
    return f
def extract(name):
    filename=fetch(name)
    with open(filename,'rb') as f:
        f.seek(12)
        size=struct.unpack('<II',f.read(8))[0]
        g=json.loads(f.read(size));f.read(8);origin=f.tell()
        maps={}
        for mat in g['materials']:
            tex=mat.get('pbrMetallicRoughness',{}).get('baseColorTexture',{}).get('index')
            if tex is None:
                pbr=mat.get('extensions',{}).get('KHR_materials_pbrSpecularGlossiness',{})
                tex=pbr.get('diffuseTexture',{}).get('index')
            if tex is None:continue
            im=g['images'][g['textures'][tex]['source']]
            block=g['bufferViews'][im['bufferView']]
            f.seek(origin+block.get('byteOffset',0))
            ext='.png' if im['mimeType']=='image/png' else '.jpg'
            maps[mat['name']]=(name+'_'+str(tex),ext,f.read(block['byteLength']))
        return filename,maps
def normalized(v):return v/np.maximum(1e-7,np.linalg.norm(v,axis=1,keepdims=True))
def classify(name,o,m):
    # Surface family, sRGB base colour, optional base-colour texture.
    if name=='FD':
        if m=='Pure_Black' and o.startswith(('Torus','Cube.004','Cube.003')):return None
        if m=='Car_body':return ('Factory' if o.startswith('Cube_') else 'Paint',white)
        if m=='wheel':return ('WheelSkin',white,True)
        if m=='Headlight_textures':return ('LensMap',white,True)
        if m=='Glasswindow':return ('Clear',0xb1cadc) if 'ase' in o else ('Glass',smoke)
        return {'Chrome_Parts':('Metal',metal),'Pure_Black':('Interior',0x101316),'intercooler':('Metal',0x6f7478)}.get(m,('Trim',dark))
    if name=='Civic':
        if o.startswith('Wheel_'):return ('Rubber',0x474849,True) if m=='Tire_MAT' else ('Rim',0xdfdfdf)
        return {'Silver_MAT':('Metal',alum),'Mirror_MAT':('Metal',0xa0b1c1),'Body_MAT':('Wrap',white,True),
                'Glass_MAT':('Glass',smoke),'Glass_02_MAT':('Indicator',0xe24419)}.get(m,('Trim',dark))
    if name=='R34':
        n=int(o.split('_')[1].split('.')[0])
        if n<=64 or n in [157,159,161,163,165,167,170,172,180,181,183]:return None
        if m=='Main' or n==124:return ('Paint',white)
        if m.startswith('Crabon'):return ('Factory' if n==132 else 'Carbon',0x272b33)
        if m=='Windshield':return ('Glass',smoke)
        if n==79:return None # buried duplicate boot cylinder
        if n==91:return ('RoundStop',0xb50b12)
        if n==98:return ('FogRear',0xa90509)
        if n==99:return ('Reverse',0xb3b6ba)
        if n==92:return ('TurnDisc',0xfc7214)
        if n in [94,96]:return ('Indicator',0xf57916)
        if n in [89,105]:return ('Clear',0xb3cee0)
        if n==102:return ('Projector',0x8494af)
        if n==109:return ('Insignia',red)
        if n==107:return ('Metal',0x424549)
        if n in [75,77,79,101,107,134,151,153] or m in ['Material.012','Material.025','Material.005','Material.010']:return ('Metal',metal)
        if n in [175,177,178]:return None
        if m in ['Tire','Nismo_alloy','Disc_normal','Disc_Spiral','material01','material','material.001']:return None
        return ('Trim',0x14171a)
    if name=='Ferrari':
        if m=='Tires' and o.startswith('tire'):return ('Rubber',0x202226)
        if o.startswith(('wheel','rim_')):return ('Rim',metal)
        if o=='brakes':return ('Brake',0xf40d08)
        if o.startswith('brake.'):return ('Metal',0x8b8584)
        if o=='brake':return ('Metal',0x8b8584)
        return {'Body_Color':('Paint',white),'Leather_red':('Interior',0x942b25),'metal_gray':('Metal',0x626267),
                'metal_chrome':('Metal',0xb7bcc7),'Glass_Gray':('Glass',smoke),'Taillight_Glass':('Tail',0xbe090a),
                'Ferrari_Yellow':('Metal',0xffcb27),'Projector_Glass':('Lamp',0xcadfff),'Turn_Signal_LED':('LED',0xdbe5fa),
                'Carbon_Fiber':('Carbon',0x303439),'Interior_light':('Interior',0x464448),'Leather':('Interior',0x202127),
                'Tires':('Trim',0x101215)}.get(m,('Interior',dark))
    if name=='Turbo':
        if m in ('material_0','coat','930_lights_refraction','930_wunderbaum') or o in ('Object_120','Object_55'):return None
        if o=='Object_130':return ('Optic',white,True)
        return {'paint':('Paint',white),'930_rim':('Rim',white,True),'930_tire':('Rubber',0x999999,True),
                '930_plastics':('Trim',0xf1f1f1,True),'930_chromes':('Metal',white,True),
                '930_lights':('LensMap',white,True),'930_stickers':('Badges',white,True),'plate':('Trim',white,True),
                'glass':('Glass',smoke)}.get(m,('Trim',0x111315))
    if name=='R35':
        if o in ['defaultMaterial.031','defaultMaterial.037']:return ('Factory',white)
        if o=='defaultMaterial.030':return ('StopBar',red)
        if o in ['defaultMaterial.032','defaultMaterial.038']:return ('FactoryBase',dark)
        if m.startswith('aluminium_engine') and m!='aluminium_engine_2':return None
        if m.startswith('adadasd'):return ('Interior',0x363c41,True)
        if m=='Glass':return ('Clear',0xadc5d1) if o=='defaultMaterial.125' else ('Glass',smoke)
        return {'lambert1':('Paint',white),'bottomBumpers':('Carbon',0x242831),'plastic':('Trim',dark),'dark_glassw':('Glass',smoke),
                'chrome':('Metal',metal),'RedightGlass':('ClearRed',red),'chrome_light':('Lamp',0xdde8ff,True),'RedMet':('Metal',red),
                'RedLights':('Brake',red),'WhiteLightGlass':('TailClear',alum),'stop_red':('Caliper',0xe03619),'aluminium':('Metal',0x848791),
                'symbol_Gray':('Metal',0x94989a),'symbol_red':('Metal',red),'tire':('Rubber',0x9799a0,True),'wheel':('Rim',metal,True),
                'side_light':('Indicator',0xeb804a),'mirror':('Metal',0xbabfd0),'leather':('Interior',0xcbc6c5,True),
                'interier_plastic':('Interior',0x666968,True),'interier1':('Interior',0x242526),'carbon':('Carbon',0x242628),
                'symbol_white':('Metal',metal)}.get(m,('Trim',matte))
    raise ValueError(name)

def geometry(ob):
    me=ob.data
    A=np.asarray(ob.matrix_world)
    p=np.empty((len(me.vertices),3),np.float32)
    me.vertices.foreach_get('co',p.ravel())
    p=p@A[:3,:3].T+A[:3,3]
    # A glTF vertex is already split at each hard edge and UV seam. Preserve
    # artist normals after the metric transform, including mirrored islands.
    normals=np.empty((len(me.loops),3),np.float32)
    me.corner_normals.foreach_get('vector',normals.ravel())
    idx=np.empty(len(me.loops),np.int32)
    me.loops.foreach_get('vertex_index',idx)
    n=np.zeros_like(p)
    n[idx]=normals
    n=normalized(n@np.linalg.inv(A[:3,:3]))
    uv=np.zeros((len(p),2),np.float32)
    if len(me.uv_layers):
        u=np.empty((len(idx),2),np.float32);me.uv_layers.active.data.foreach_get('uv',u.ravel());uv[idx]=u
    tri=np.empty((len(me.loop_triangles),3),np.int32)
    me.loop_triangles.foreach_get('vertices',tri.ravel())
    if np.linalg.det(A[:3,:3])<0:tri=tri[:,::-1]
    return p,n,uv,tri
def make_mesh(name,kind,parts,pivot,group='Road car'):
    count=0;verts=[];normals=[];uvs=[];tris=[];tints=[]
    for p,n,uv,ix,c in parts:
        verts.append(p);normals.append(n);uvs.append(uv);tris.append(ix+count)
        tints.append(c);count+=len(p)
    p=np.ascontiguousarray(np.vstack(verts)-pivot,dtype=np.float32)
    n=np.ascontiguousarray(np.vstack(normals),dtype=np.float32)
    uv=np.vstack(uvs);tri=np.ascontiguousarray(np.vstack(tris),dtype=np.int32)
    col=np.ascontiguousarray(np.vstack(tints),dtype=np.float32)
    me=bpy.data.meshes.new(name)
    me.vertices.add(len(p));me.vertices.foreach_set('co',p.ravel())
    me.loops.add(tri.size);me.loops.foreach_set('vertex_index',tri.ravel())
    me.polygons.add(len(tri));me.polygons.foreach_set('loop_start',np.arange(0,tri.size,3,dtype=np.int32))
    me.polygons.foreach_set('use_smooth',np.ones(len(tri),dtype=bool))
    me.update(calc_edges=True)
    attr=me.attributes.new('Shading','FLOAT_VECTOR','POINT')
    attr.data.foreach_set('vector',n.ravel())
    me.normals_split_custom_set_from_vertices(n)
    me.uv_layers.new(name='Surface').data.foreach_set('uv',np.ascontiguousarray(uv[tri].ravel(),dtype=np.float32))
    me.color_attributes.new(name='Tint',type='FLOAT_COLOR',domain='POINT').data.foreach_set('color_srgb',col.ravel())
    ob=bpy.data.objects.new(name,me);ob.location=tuple(pivot)
    ob['surface']=kind;ob['sgName']=name
    collection(group).objects.link(ob)
    mat=material(kind)
    me.materials.append(mat)
    if mat.users==1:
        label=kind.split('@')[0];nt=mat.node_tree;shader=nt.nodes.get('Principled BSDF')
        if label in ['Paint','Wrap','Factory','Rim','Metal','Glass','Clear','LensMap','Optic','Brake','Tail']:
            shader.inputs['Metallic'].default_value=.38 if label!='Metal' else .84
            shader.inputs['Roughness'].default_value=.191 if label not in ['Glass','Clear'] else .083
            shader.inputs['Coat Weight'].default_value=.82
        if label in ['Glass','Clear','ClearRed']:
            shader.inputs['Alpha'].default_value=.364 if label=='Glass' else .175
        if '@' in kind:
            fn=next(CAR_TEX.glob(kind.split('@')[1]+'.*'))
            img=bpy.data.images.load(str(fn));img.pack()
            tex=nt.nodes.new('ShaderNodeTexImage');tex.image=img;tex.location=(-583,-131)
            colour=tex.outputs['Color']
            if label=='Optic':
                ramp=nt.nodes.new('ShaderNodeGamma');ramp.inputs['Gamma'].default_value=.31
                nt.links.new(colour,ramp.inputs['Color'])
                colour=ramp.outputs['Color']
            nt.links.new(colour,shader.inputs['Base Color'])
            if label=='Badges':nt.links.new(tex.outputs['Alpha'],shader.inputs['Alpha'])
    return ob

def wheels(name,o,m,parent):
    if name=='Civic':return o.startswith('Wheel')
    if name=='FD':return m=='wheel'
    if name=='R35':
        return m in ['tire','wheel'] or o.rsplit('.',1)[-1] in ['070','071','072','073','077','078','082','083','084','085']
    if name=='Ferrari':return parent.startswith('wheel_')
    if name=='Turbo':return m in ['930_tire','930_rim']
    return False
def stack_lamps(keep,p,n,uv,ix):
    # The three-colour taillight lens shares a single curved face strip.
    # Clip its actual triangles so the parting lines are continuous.
    def clip(poly,z,sign):
        out=[]
        for a,b in zip(poly,poly[1:]+poly[:1]):
            d=(a[2]-z)*sign;e=(b[2]-z)*sign
            if d>=0:out.append(a)
            if (d>=0)!=(e>=0):out.append(a+(b-a)*(d/(d-e)))
        return out
    verts=np.column_stack([p,n,uv])
    for bottom,top,kind,col in [(.0,.731,'Brake',0xa60912),(.731,.806,'TailClear',0xd2d1cb),(.806,2,'Brake',0xb31018)]:
        ps=[];fs=[]
        for face in ix:
            poly=clip(clip(list(verts[face]),bottom,1),top,-1)
            for i in range(1,len(poly)-1):fs.append((len(ps),len(ps)+i,len(ps)+i+1))
            ps.extend(poly)
        if not fs:continue
        v=np.asarray(ps)
        c=np.tile(np.array(rgba(col),np.float32)/255,(len(ps),1))
        keep[('Shell',kind)].append((v[:,:3],normalized(v[:,3:6]),v[:,6:8],np.asarray(fs),c))
def patch(name,parts):
    # Read poses from actual tyre centres. Static steering present in two
    # artist scenes is removed so runtime Ackermann steering starts at zero.
    dims,location,cockpit=settings[name]
    L,W,H,wb,tf,tr,rf,rr,wf,wr=dims
    sign,cx,front,rear,floor,roof,width=location
    body=[];tyres=[[] for _ in range(4)]
    for surf,o,m,parent,p,n,uv,ix,colour in parts:
        if wheels(name,o,m,parent):
            centers=np.mean(p[ix],axis=1)
            ids=((centers[:,0]-cx)*sign>0).astype(int)+(centers[:,1]*sign<(front+rear)*sign/2).astype(int)*2
            for i in np.unique(ids):
                face=ix[ids==i];keys,face=np.unique(face.ravel(),return_inverse=True)
                tyres[i].append((surf,p[keys],n[keys],uv[keys],face.reshape(-1,3),colour))
        else:
            body.append((surf,o,p,n,uv,ix,colour))
    sample=np.concatenate([q[2] for q in body if not q[0].startswith(('Interior','Metal','Glass'))])
    lo,hi=min(sign*sample[:,1]),max(sign*sample[:,1])
    a,b=sign*rear,sign*front
    dist=L-wb;overhang=dist/(hi-b+a-lo)
    target=np.array([-wb*.5-(a-lo)*overhang,-wb*.5,wb*.5,wb*.5+(hi-b)*overhang])
    keep=defaultdict(list)
    print(name,'front bumper %.3f rear bumper %.3f'% (target[3],target[0]),flush=True)
    for surface,o,p,n,uv,ix,colour in body:
        p[:,0]=(p[:,0]-cx)*sign*(W/width)
        p[:,1]=np.interp(p[:,1]*sign,[lo,a,b,hi],target)
        p[:,2]=(p[:,2]-floor)*H/(roof-floor)
        n=normalized(n/(np.array([sign*W/width,sign*wb/(b-a),H/(roof-floor)])))
        tint=np.tile(np.array(rgba(colour),dtype=np.float32)/255,(len(p),1))
        parent='Steering' if name=='Ferrari' and o.startswith('steering_') and o!='steering_column' else 'Shell'
        if name=='FD' and o.startswith('Plane.003_Car'):parent='Lift'
        if name=='R34':
            # The original source has an off-centre trunk roundel. Re-seat
            # it and place the matching cast grille script on the boot lid.
            if o=='Object_189':
                p[:,0]-=.0444;p[:,1]-=.0024
            if o in ('Object_107','Object_108','Object_109'):
                clone=(p-[-.0091,2.189,.5987])*[-1.095,-.587,1.095]
                clone[:,1]+=.079*clone[:,0]+.142*clone[:,2]
                clone+=[.257,-2.264,.826]
                keep[(parent,surface)].append((clone,n*[-1,-1,1],uv.copy(),ix.copy(),tint.copy()))
            if surface in ('RoundStop','TurnDisc'):
                # Orthographic lens coordinates along the inclined panel.
                # Keep them independent of the source's body UV layout.
                big=abs(p[:,0])>.497
                uv[:,0]=(abs(p[:,0])-np.where(big,.6001,.4196))/np.where(big,.09755,.06585)
                uv[:,1]=(p[:,2]-np.where(big,.8528,.8283))/np.where(big,.10445,.0689)
                if surface=='TurnDisc':uv*=1.70
            if surface in ('FogRear','Reverse'):
                uv[:,0]=(abs(p[:,0])-.2545)/.06215
                uv[:,1]=(p[:,2]-.5507)/.0382
        if name=='Civic' and surface in ['Glass','Indicator']:
            center=p[ix].mean(axis=1)
            x,y,z=center.T
            rear=(y<-1.48)&(abs(x)>.48)&(z<.979)
            front=(y>1.48)&(z<.778)
            labels=np.full(len(ix),surface,dtype='U12')
            labels[front]='Clear'
            stack_lamps(keep,p,n,uv,ix[rear])
            for s in np.unique(labels[~rear]):
                keys,faces=np.unique(ix[(labels==s)&~rear],return_inverse=True)
                c={'Brake':0xb90810,'TailClear':0xd4d7ca,'Clear':0xb7cee3}.get(str(s),colour)
                v=np.tile(np.array(rgba(c),np.float32)/255,(len(keys),1))
                keep[(parent,str(s))].append((p[keys],n[keys],uv[keys],faces.reshape(-1,3),v))
        else:
            keep[(parent,surface)].append((p,n,uv,ix,tint))
    for i,ty in enumerate(tyres):
        if not ty:continue
        side=-1 if i%2==0 else 1;front=i<2;radius=rf if front else rr
        pivot=(side*.5*(tf if front else tr),(.5 if front else -.5)*wb,radius)
        allp=np.vstack([q[1] for q in ty if q[0].split('@')[0] in ('Rubber','WheelSkin')])
        centre=(allp.max(axis=0)+allp.min(axis=0))*.5
        cov=np.cov(allp.T)
        _,basis=np.linalg.eigh(cov)
        axis=basis[:,0]*np.sign(basis[0,0]);axis[2]=0
        yaw=math.atan2(axis[1],axis[0])
        matrix=np.array([[cos(yaw),sin(yaw),0],[-sin(yaw),cos(yaw),0],[0,0,1]])
        x=(allp-centre)@matrix.T
        delta=(x.min(axis=0)+x.max(axis=0))*.5
        scale=np.array([(wf if front else wr),radius*2,radius*2])/np.ptp(x,axis=0)
        for surface,p,n,uv,ix,colour in ty:
            v=((p-centre)@matrix.T-delta)*scale
            v[:,:2]*=sign
            v+=pivot
            n=normalized((n@matrix.T)/scale)
            n[:,:2]*=sign
            tint=np.tile(np.array(rgba(colour),dtype=np.float32)/255,(len(v),1))
            if name=='FD' and surface.startswith('WheelSkin@'):
                # This atlas covers moving and stationary parts. Separate
                # the connected castings in metric space before baking AO,
                # so the brake pads never revolve with the spokes.
                from roadparts import islands
                ids,lo,hi=islands(v-pivot,ix)
                size=hi-lo
                radius=np.linalg.norm((lo+hi)[:,1:]*.5,axis=1)
                kind=np.full(len(lo),'Rim',dtype='U10')
                kind[size[:,1]>.55]='Rubber'
                kind[(size[:,1]>.254)&(size[:,1]<.314)]='Disc'
                kind[(radius>.071)&(size[:,1]<.254)]='Caliper'
                assert set(kind)=={'Rubber','Rim','Caliper','Disc'}, (name,i,size)
                # Centre on the rubber, not the outermost forged lip.
                envelope=v[np.unique(ix[kind[ids]=='Rubber'])]
                v+=pivot-(envelope.min(0)+envelope.max(0))*.5
                tones={'Rim':0xb0b4bd,'Disc':0x8b8b8c,'Caliper':0xd79a2c,'Rubber':0xffffff}
                for key,col in tones.items():
                    mask=kind[ids]==key
                    points,tri=np.unique(ix[mask],return_inverse=True)
                    t=np.tile(np.array(rgba(col),np.float32)/255,(len(points),1))
                    label=key+surface[surface.index('@'):] if key=='Rubber' else key
                    keep[('OEM'+str(i),label)].append((v[points],n[points],uv[points],tri.reshape((-1,3)),t))
            else:keep[('OEM'+str(i),surface)].append((v,n,uv,ix,tint))
    return keep
def calibrate(keep,dims):
    # The artist body width includes mirror stalks in some files. Use the
    # actual outside of the pressed wings as the transverse reference,
    # preserving the axle centres, seats, glass centreline and sill gaps.
    panels=np.vstack([a[0] for (base,s),items in keep.items()
                      if base=='Shell' and s.split('@')[0] in ('Paint','Wrap') for a in items])
    target=dims[1]*.5
    body=panels[(panels[:,2]>.293)&(panels[:,2]<.75),0]
    dleft=-target-body.min();dright=target-body.max()
    vertical=dims[2]/panels[:,2].max()
    for (base,surf),groups in keep.items():
        if base.startswith('OEM'):continue
        for p,n,uv,ix,tint in groups:
            x=p[:,0]
            u=np.clip((np.abs(x)-.505)/.255,0,1)
            offset=np.where(x>=0,dright,dleft)
            n[:,0]/=1.+6.*np.sign(x)*offset*u*(1.-u)/.255
            p[:,0]+=offset*u*u*(3.-2.*u)
            p[:,2]*=vertical
            n[:,2]/=vertical
            n[:]=normalized(n)
    print('Outer panel correction (mm)',round(dleft*1000,2),round(dright*1000,2),flush=True)
def occlusion(items):
    # Two-scale outward voxel cones bake local ambient occlusion into vertex
    # tint. This survives wheel changes, colour edits and daylight transitions.
    arrays=[v[0] for (_,kind),parts in items.items() for v in parts if kind.split('@')[0] not in ('Clear','Glass','ClearRed')]
    src=np.vstack(arrays)
    base=src.min(axis=0)-.25;step=.019
    grid=np.zeros(np.maximum(1,np.ceil((src.max(axis=0)-base+.25)/step).astype(int)),np.float32)
    grid[tuple(((src-base)/step).astype(int).T)]=1
    close=gaussian_filter(grid,1.68)
    far=gaussian_filter(grid,4.6)
    for (name,label),pieces in items.items():
        for p,n,uv,tri,tint in pieces:
            x=(p-base)/step
            a=map_coordinates(close,(x+1.78*n).T,order=1)
            b=map_coordinates(far,(x+4.41*n).T,order=1)
            light=np.clip(1.079-.47*a-1.17*b,.58,1)
            if name=='Shell':light*=np.clip(.717+p[:,2]*.63,.70,1)
            tint[:,:3]*=light[:,None]
def additional(name,keep):
    details(name)
    if name=='R35':gtr.bodywork(keep)
    cabintrim.interior(name)
    wetkit.build(name)
    mirror_fit(name)
    dims,loc,c=settings[name]
    L,W,H,wb,tf,tr,rf,rr,wf,wr=dims
    components=Components()
    components.style=['FD','Civic','R34','Ferrari','Turbo','R35'].index(name)
    components.driverX,components.dashHeight,components.wingY,components.wingHeight,components.sill,components.color,components.badge=c
    components.L=L*.5;components.W=W*.5;components.width=W;components.roof=H;components.wb=wb
    components.inner=Part('Cabin','Interior','Cabin')
    components.dash=Part('Instruments','Dials','Cabin')
    components.detail=Part('Mirror bezel','Trim','Cabin')
    components.aero=Part('Splitter','Carbon','Kits')
    components.wing1=Part('Spoiler','Paint','Kits')
    components.wing2=Part('Blade','Carbon','Kits')
    if name in ('FD','R34','R35','Ferrari'):
        # Rear plate and mounting flange sit in the actual bumper recess.
        y,z,w,h,a={
            'FD':(-2.184,.437,.314,.157,.130),'R34':(-2.281,.481,.320,.153,.069),
            'R35':(-2.3398,.662,.369,.145,-.135),'Ferrari':(-2.056,.593,.409,.101,-.359)}[name]
        a=math.atan(a)
        q=Vector((0,y,z));up=Z*cos(a)-Y*sin(a);back=-Y*cos(a)-Z*sin(a)
        m=Part('Plate','Trim','Brightwork')
        m.rounded(q,(w+.013,.023,h+.013),.006,0x191a1e,(X,-back,up),3)
        m.rounded(q+back*.012,(w,.004,h),.002,0xe7e6d8,(X,-back,up),2)
        m.label('SIM GT',q+back*.015,X*(w*.76),up*h*.579,0x17191f,True)
        for k in [-1,1]:
            p=q+X*(k*w*.398)+up*(h*.375)
            m.cyl(p,p+back*.016,.0041,0x62666c,12)
        m.bake()
    if name=='R34':
        m=Part('Exhaust rolled lips','Metal','Brightwork')
        core=Part('Soot and inner baffles','Interior','Brightwork')
        for x in (-.4365,-.3346):
            q=Vector((x,-2.3247,.3568))
            m.lathe(q,-Y,[(-.067,.0455),(-.0045,.0463),(.0009,.046),(.0026,.044),(.0023,.042),(.0003,.0406),(-.0026,.0401),(-.009,.0399)],0xbbbbbd,56)
            core.lathe(q,-Y,[(-.006,.04),(-.012,.0398),(-.019,.0398),(-.064,.0367),(-.096,.001)],lambda j,i:[0x473f37,0x2e2b26,0x191a19,0x07080a,0x030304][j],56)
        m.bake();core.bake()
        # Subtle recessed trunk stamping follows the arc of the lid.
        m=Part('Stamped boot trim','Trim','Brightwork')
        for i,ch in enumerate('SKYLINE'):
            x=(i-3)*.0661
            q=Vector((x,-2.2866+.123*x*x,.708))
            u=(X+Y*(.246*x))*(.041 if ch!='I' else .009)
            m.label(ch,q-Z*.0008,u,Z*.0288+Y*.003,0x99a2ac)
            m.label(ch,q-Y*.0008+Z*.0003,u,Z*.0288+Y*.003,0x252b36)
        m.bake()
        m=Part('Bumper bezels','Trim','Lamps')
        for side in [-1,1]:
            ax=norm(X+side*.065*Y)
            q=Vector((side*.2545,-2.3332,.5507))
            for s in [-1,1]:
                m.rounded(q+Z*(s*.0379),(.129,.012,.005),.0024,0x121518,(ax,Z.cross(ax),Z))
                m.rounded(q+ax*(s*.062),(.005,.012,.076),.0024,0x121518,(ax,Z.cross(ax),Z))
        m.bake()
    if name in ('FD','Turbo'):
        components.interior()
    else:production_dials(name)
    pts=np.vstack([items[0] for (node,surf),parts in keep.items() if node=='Shell' and surf.split('@')[0] in ['Paint','Wrap','Carbon','Trim'] for items in parts])
    components.L=pts[:,1].max()-.097
    components.aerokit()
    for part in vars(components).values():
        if isinstance(part,Part):
            ob=part.bake()
            if ob and part.group=='Kits':ob.hide_render=True;ob.hide_set(True)
    # Match the conformal racing roundel to actual door contours.
    signPart=Part('Roundel','Number','Kits')
    for k in [-1,1]:
        side=pts[(pts[:,0]*k>W*.403)&(abs(pts[:,1])<.789)&(pts[:,2]>.26)&(pts[:,2]<.908)]
        if len(side)<6:continue
        t=cKDTree(side[:,1:])
        rows=[]
        for h in seq(.328,.754 if name!='Ferrari' else .714,16):
            row=[]
            for y in seq(-.153,.272,18):
                d,ix=t.query([y*k,h],k=min(5,len(side)))
                x=np.average(side[ix,0],weights=1/(.003+d**2))
                row.append(Vector((x+k*.011,y*k,h)))
            rows.append(row)
        signPart.grid(rows,white,hint=k*X)
    ob=signPart.bake()
    if ob:ob.hide_render=True;ob.hide_set(True)
    # Six-spoke forged wheel and brake assembly with straightened pivots.
    if name=='R34':
        with bpy.data.libraries.load(str(SOURCE/'Wheel.blend')) as (src,dst):
            dst.objects=[s for s in src.objects if not s.startswith('Rim') or s=='Rim1']
        for i in range(4):
            h=-1 if i%2==0 else 1
            radius=rf if i<2 else rr
            pivot=(h*(tf if i<2 else tr)*.5,wb*(.5 if i<2 else -.5),radius)
            for part in dst.objects:
                q=part.copy();q.data=part.data.copy()
                mx=Matrix.Diagonal((h*(wf if i<2 else wr)/.248,radius/.334,radius/.334,1))
                q.data.transform(mx)
                if h<0:q.data.flip_normals()
                q.location=pivot;q['sgName']='OEM'+str(i)+' '+part.name
                q.name=q['sgName'];collection('Road wheels').objects.link(q)

def prepare(name):
    reset()
    filename,maps=extract(name)
    CAR_TEX.mkdir(parents=True,exist_ok=True)
    bpy.ops.import_scene.gltf(filepath=str(filename),import_pack_images=True,merge_vertices=False)
    parts=[]
    for ob in list(bpy.context.scene.objects):
        if ob.type!='MESH' or not len(ob.data.polygons):continue
        m=ob.data.materials[0].name;o=ob.name
        item=classify(name,o,m)
        if item is None:continue
        surf,colour=item[:2]
        if surf in ['Paint','Factory']:colour=settings[name][2][5]
        if len(item)>2 and item[2] and m in maps:
            label,ext,b=maps[m]
            (CAR_TEX/(label+ext)).write_bytes(b);surf+='@'+label
        parent=ob.parent.name if ob.parent else ''
        parts.append((surf,o,m,parent,*geometry(ob),colour))
    reset()
    dims=settings[name][0]
    L,W,H,wb,tf,tr,rf,rr,wf,wr=dims
    keep=patch(name,parts)
    calibrate(keep,dims)
    if name=="Ferrari":retractable.register(keep)
    extract_steering(name,keep)
    extract_mirrors(name,keep)
    wetkit.old(name,keep)
    cabintrim.retrim(name,keep)
    if name=='R35':
        surfacing.restore(keep)
        gtr.shoulders(keep)
        gtr.crown(keep)
        gtr.brakes(keep,dims)
    occlusion(keep)
    for (base,surface),groups in keep.items():
        pivot=(0,0,0);family='Body'
        if base.startswith('OEM'):
            i=int(base[-1]);pivot=((1 if i%2 else -1)*(tf if i<2 else tr)*.5,wb*(.5 if i<2 else -.5),rf if i<2 else rr)
            family='Road wheels'
        if base=='Steering':pivot=wheelbase[name];family='Cabin'
        if base=='Lift':pivot=HINGE;family='Lamps'
        if surface.split('@')[0] in ('LensMap','Tail','Lamp','Clear','ClearRed','Brake','Indicator'):family='Lamps'
        if surface=='Glass':family='Glass'
        title=base+' '+surface
        if surface=='Factory':title='Factory'
        make_mesh(title,surface,groups,pivot,family)
    additional(name,keep)
    if name=="Ferrari":retractable.build()
    credit=bpy.data.texts.new('CREDITS')
    credit.write(json.dumps(CRED[name],indent=2)+'\nAdapted for SimGT. Dimensions and rigging in metres. Third-party designs and trademarks remain with the respective owners.\n')
    bpy.context.scene['reference_m']=list(dims)
    from spindle import register
    register(name,dims)
    save(name)
if __name__=='__main__':
    for name in (sys.argv[1:] or settings.keys()):prepare(name)
