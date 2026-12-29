"""Shared Blender authoring tools. Blender units are metres, +Y forward, +Z up.

Every package is saved as an editable .blend.  The lightweight .sgmesh
interchange keeps vertex colours, UVs, typed parts, smooth surfaces and pivots
without a dependency on a particular FBX importer or an installed Blender.
"""
from pathlib import Path
import math,struct,sys,os,functools
from math import pi,cos,sin,sqrt
import numpy as np
import bpy
from normals import restore as restore_normals
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'SourceArt/Blender'
DEST=ROOT/'Assets/Resources/Models'
STYLE=ROOT/'Assets/Resources/Style'
X=Vector((1,0,0));Y=Vector((0,1,0));Z=Vector((0,0,1));O=Vector((0,0,0))
def vec(p):return p if isinstance(p,Vector) else Vector(p)
def mix(a,b,k):return a+(b-a)*k
def seq(a,b,n):return [mix(a,b,i/n) for i in range(n+1)]
def norm(p):return vec(p).normalized()
def clamp(x,lo=0,hi=1):return max(lo,min(x,hi))
def smoothstep(x):v=clamp(x);return (3-2*v)*v*v
@functools.lru_cache(None)
def rgba(c):
    if isinstance(c,str):c=int(c.lstrip('#'),16)
    if type(c)==tuple:return (*c,255) if len(c)==3 else c
    return (c>>16&255,c>>8&255,c&255,255)
def tone(c,f):return tuple(int(clamp(x*f,0,255)+.5) for x in rgba(c)[:3])+(rgba(c)[3],)
def basis(forward,up=Z):
    y=norm(forward);x=y.cross(up).normalized()
    if x.length<.01:x=y.cross(X).normalized()
    return x,y,x.cross(y)
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system='METRIC'
    bpy.context.scene.render.engine='CYCLES'
    bpy.context.scene.render.resolution_x=1920;bpy.context.scene.render.resolution_y=1080
    bpy.context.scene.world=bpy.data.worlds.new('Open sky')
    bpy.context.scene.world.color=(.32,.4,.54)
    bpy.context.preferences.filepaths.save_version=0
    _fonts.clear();_text.clear()
def collection(name):
    if name in bpy.data.collections:return bpy.data.collections[name]
    c=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(c)
    return c
def material(name):
    if name in bpy.data.materials:return bpy.data.materials[name]
    m=bpy.data.materials.new(name);m.use_nodes=True
    s=m.node_tree.nodes.get("Principled BSDF")
    a=m.node_tree.nodes.new('ShaderNodeVertexColor');a.layer_name='Tint';a.location=(-470,220)
    m.node_tree.links.new(a.outputs['Color'],s.inputs['Base Color'])
    if name in ('Paint','Metal','Rim','Chrome','Glass','Window','Mirror'):
        s.inputs['Metallic'].default_value=.58 if name!='Glass' else .26
        s.inputs['Roughness'].default_value=.18
        s.inputs['Coat Weight'].default_value=.8
    if name in ('Lamp','Light','LED'):
        m.node_tree.links.new(a.outputs['Color'],s.inputs['Emission Color'])
        s.inputs['Emission Strength'].default_value=2.5
    return m

_fonts={};_text={}
def letters(title,italic):
    key=(title,italic)
    if key in _text:return _text[key]
    if italic not in _fonts:
        font='BarlowCondensed-BoldItalic.ttf' if italic else 'BarlowCondensed-SemiBold.ttf'
        _fonts[italic]=bpy.data.fonts.load(str(STYLE/font))
    cr=bpy.data.curves.new('layout','FONT');cr.body=title;cr.font=_fonts[italic]
    cr.resolution_u=3;cr.fill_mode='BOTH';cr.align_x='CENTER'
    ob=bpy.data.objects.new('typeset',cr)
    bpy.context.scene.collection.objects.link(ob)
    me=ob.to_mesh()
    ps=np.array([v.co[:] for v in me.vertices])
    faces=[tuple(p.vertices) for p in me.polygons if p.normal.z>0]
    if len(ps):
        ps=ps[:,:2]
        ps-=.5*(np.min(ps,axis=0)+np.max(ps,axis=0))
        ps/=np.maximum(np.ptp(ps,axis=0),.0001)
    result=(ps,faces)
    ob.to_mesh_clear();bpy.data.objects.remove(ob,do_unlink=True);bpy.data.curves.remove(cr)
    _text[key]=result
    return result

class Part:
 def __init__(self,name,surface='World',group='Body',pivot=(0,0,0)):
    self.name=name;self.surface=surface;self.group=group;self.pivot=vec(pivot)
    self.v=[];self.uv=[];self.c=[];self.f=[]
 def vertex(self,p,c=0xffffff,uv=(0,0)):
    self.v.append(tuple(p));self.c.append(rgba(c));self.uv.append(uv)
    return len(self.v)-1
 def face(self,pts,c=0xffffff,uv=None,hint=None):
    if len(pts)<3:return
    if uv is None:uv=((0.,0.),(1.,0.),(1.,1.),(0.,1.)) if len(pts)<=4 else [(0.,0.)]*len(pts)
    if not isinstance(c,list):c=[c]*len(pts)
    q=tuple(self.vertex(p,co,u) for p,co,u in zip(pts,c,uv))
    if hint is not None and (vec(pts[1])-vec(pts[0])).cross(vec(pts[-1])-vec(pts[0])).dot(vec(hint))<0:q=q[::-1]
    self.f.append(q)
 def plane(self,p,u,v,c,uv=None):
    p,u,v=vec(p),vec(u)*.5,vec(v)*.5
    self.face((p-u-v,p+u-v,p+u+v,p-u+v),c,uv)
 def grid(self,ps,c=0xffffff,uv=None,flip=False,loop=False,hint=None):
    # Rows along v, columns along u. Surface normal = u cross v.
    rows=[]
    for j,row in enumerate(ps):
        ids=[]
        for i,p in enumerate(row):
            tint=c(j,i) if callable(c) else c
            tex=uv(j,i) if uv is not None else (i/max(1,len(row)-1),j/max(1,len(ps)-1))
            ids.append(self.vertex(p,tint,tex))
        rows.append(ids)
    if hint is not None:
        j=(len(ps)-1)//2;i=(len(ps[0])-1)//2
        a=vec(ps[j][i]);b=vec(ps[j][i+1]);d=vec(ps[j+1][i])
        flip=(b-a).cross(d-a).dot(vec(hint))<0
    for row,nxt in zip(rows,rows[1:]):
        for i in range(len(row) if loop else len(row)-1):
            k=(i+1)%len(row)
            f=(row[i],row[k],nxt[k],nxt[i])
            self.f.append(f[::-1] if flip else f)
    return rows
 def box(self,p,dims,c,axes=(X,Y,Z),shade=0):
    p=vec(p); a,b,d=(vec(q)*(.5*w) for q,w in zip(axes,dims))
    v=(p-a-b-d,p+a-b-d,p+a+b-d,p-a+b-d,p-a-b+d,p+a-b+d,p+a+b+d,p-a+b+d)
    rev=a.cross(b).dot(d)<0
    for j,ids in enumerate(((0,3,2,1),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7))):
        col=c if not shade else tone(c,1-shade*(1 if j==0 else .28 if j<5 else 0))
        self.face([v[i] for i in (ids[::-1] if rev else ids)],col)
 def rounded(self,p,dims,r,c,axes=(X,Y,Z),steps=3):
    p=vec(p); ax=[vec(a) for a in axes]
    d=np.array(dims)*.5;r=min(r,min(d)*.998)
    # Share vertices across the six rounded face patches.
    cache={};coords=[]
    for m in d:
        coords.append([-m+i*r/steps for i in range(steps+1)]+[m-r+i*r/steps for i in range(steps+1)])
    rev=ax[0].cross(ax[1]).dot(ax[2])<0
    for j in range(3):
        k=(j+1)%3; l=(j+2)%3
        for sign in (-1,1):
            rows=[]
            for v in range(len(coords[l])):
                ids=[]
                for u in range(len(coords[k])):
                    order=[0]*3;order[k]=u;order[l]=v;order[j]=0 if sign<0 else len(coords[j])-1
                    key=tuple(order)
                    if key not in cache:
                        q=Vector(tuple(coords[i][order[i]] for i in range(3)))
                        t=Vector(tuple(clamp(q[i],-d[i]+r,d[i]-r) for i in range(3)))
                        q=t+(q-t).normalized()*r
                        cache[key]=self.vertex(p+q.x*ax[0]+q.y*ax[1]+q.z*ax[2],c)
                    ids.append(cache[key])
                rows.append(ids)
            for a,b in zip(rows,rows[1:]):
                for i in range(len(a)-1):
                    t=(a[i],a[i+1],b[i+1],b[i])
                    self.f.append(t[::-1] if (sign<0)!=rev else t)
 def beam(self,a,b,w,h,c,up=Z):
    a,b=vec(a),vec(b);self.box((a+b)*.5,(w,(b-a).length,h),c,basis(b-a,up))
 def lathe(self,p,axis,profile,c,n=32,start=0,end=2*pi,close=True):
    # (axial height, radius) pairs. Increasing height produces an outside wall.
    a=norm(axis);u=basis(a)[0];v=a.cross(u);p=vec(p)
    dirs=[u*cos(t)+v*sin(t) for t in np.linspace(start,end,n+int(not close),endpoint=not close)]
    self.grid([[p+a*z+d*r for d in dirs] for z,r in profile],c,loop=close)
 def cyl(self,a,b,r,c,n=12,r2=None,caps=True):
    a,b=vec(a),vec(b)
    if r2 is None:r2=r
    axis=norm(b-a);u=basis(axis)[0];v=axis.cross(u)
    dirs=[u*cos(2*pi*i/n)+v*sin(2*pi*i/n) for i in range(n)]
    bot=[a+d*r for d in dirs];top=[b+d*r2 for d in dirs]
    self.grid([bot,top],c,loop=True)
    if caps:
        if r>0:self.face(bot[::-1],c)
        if r2>0:self.face(top,c)
 def pipe(self,path,r,c,n=8,loop=False):
    ps=[vec(q) for q in path]
    if len(ps)<2:return
    rows=[];last=None
    for i,p in enumerate(ps):
        a=norm(ps[(i+1)%len(ps)]-ps[(i-1)%len(ps)] if loop else ps[min(len(ps)-1,i+1)]-ps[max(i-1,0)])
        u=basis(a)[0] if last is None or abs(last.dot(a))>.998 else norm(last-a*last.dot(a))
        v=a.cross(u);last=u
        rr=r(i) if callable(r) else r
        rows.append([p+rr*(u*cos(2*pi*k/n)+v*sin(2*pi*k/n)) for k in range(n)])
    if loop:rows.append(rows[0])
    self.grid(rows,c,loop=True)
 def oval(self,p,axes,dims,c,n=18,m=10):
    a,b,z=[vec(ax)*d*.5 for ax,d in zip(axes,dims)]
    ring=[a*cos(i*2*pi/n)+b*sin(i*2*pi/n) for i in range(n)]
    self.grid([[vec(p)+z*sin(t)+r*cos(t) for r in ring] for t in np.linspace(-1.569,1.569,m+1)],c,flip=a.cross(b).dot(z)<0,loop=True)
 def label(self,title,p,u,v,c=0xffffff,italic=False):
    # u and v are full baseline and cap-height vectors as seen by the viewer.
    ps,faces=letters(title,italic)
    p=vec(p);u=vec(u);v=vec(v)
    base=len(self.v)
    for x,y in ps:self.vertex(p+u*float(x)+v*float(y),c)
    self.f.extend(tuple(base+i for i in f) for f in faces)
 def bake(self):
    if not self.f:return None
    me=bpy.data.meshes.new(self.name)
    me.from_pydata(self.v,[],self.f,shade_flat=False)
    me.update()
    if len(me.polygons)==0:raise ValueError(self.name)
    uvlayer=me.uv_layers.new(name='Surface')
    li=np.empty(len(me.loops),np.int32)
    me.loops.foreach_get('vertex_index',li)
    uvlayer.data.foreach_set('uv',np.asarray(self.uv,np.float32)[li].ravel())
    attr=me.color_attributes.new(name='Tint',type='FLOAT_COLOR',domain='POINT')
    attr.data.foreach_set('color_srgb',(np.asarray(self.c,np.float32)/255).ravel())
    ob=bpy.data.objects.new(self.name,me);ob.location=self.pivot
    ob['surface']=self.surface;ob['sgName']=self.name
    collection(self.group).objects.link(ob)
    me.materials.append(material(self.surface))
    self.v.clear();self.c.clear();self.f.clear();self.uv.clear()
    return ob

def write_string(f,s):
    b=s.encode('utf-8');f.write(struct.pack('<H',len(b)));f.write(b)
def export(dest):
    objects=sorted([ob for ob in bpy.context.scene.objects if ob.type=='MESH' and 'surface' in ob],key=lambda ob:ob.name)
    ntris=0;verts=0
    with open(DEST/(dest+'.sgmesh'),'wb') as f:
        f.write(b'SGM3')
        f.write(struct.pack('<i',len(objects)))
        for obj in objects:
            me=obj.data
            me.calc_loop_triangles()
            n=len(me.vertices);m=len(me.loop_triangles)
            ntris+=m;verts+=n
            p=np.empty((n,3),'<f4');normal=np.empty_like(p);idx=np.empty((m,3),'<u4')
            me.vertices.foreach_get('co',p.ravel());me.vertices.foreach_get('normal',normal.ravel())
            me.loop_triangles.foreach_get('vertices',idx.ravel())
            li=np.empty(len(me.loops),np.int32);me.loops.foreach_get('vertex_index',li)
            uv=np.zeros((n,2),'<f4');uvl=np.zeros((len(li),2),'<f4')
            if 'Shading' in me.attributes:
                me.attributes['Shading'].data.foreach_get('vector',normal.ravel())
            restore_normals(p,normal,idx)
            if me.uv_layers:
                me.uv_layers.active.data.foreach_get('uv',uvl.ravel())
                uv[li]=uvl
            color=np.ones((n,4),'<f4')
            if 'Tint' in me.color_attributes:me.color_attributes['Tint'].data.foreach_get('color_srgb',color.ravel())
            pos=obj.location
            write_string(f,obj['sgName']);write_string(f,obj['surface'])
            f.write(struct.pack('<fffii',pos.x,pos.z,pos.y,n,m))
            dt=np.dtype([('p','<f4',3),('n','<f4',3),('color','u1',4),('uv','<f4',2)])
            v=np.empty(n,dtype=dt)
            v['p']=p[:,[0,2,1]];v['n']=normal[:,[0,2,1]];v['color']=np.clip(np.rint(color*255),0,255).astype('u1')
            v['uv']=uv
            f.write(v.tobytes());f.write(idx[:,[0,2,1]].tobytes())
    from mirror_panes import MODELS as mirror_models
    if dest in mirror_models:
        from mirror_panes import migrate
        migrate(dest,DEST,DEST)
    if dest in ('Civic','Fit','E36','Kenmeri'):
        sys.path.insert(0,str(ROOT/'SourceArt'))
        from plate_faces import export as export_tags
        export_tags(dest,DEST)
    print(dest,'objects',len(objects),'vertices',verts,'triangles',ntris,flush=True)
def save(dest,focus=(0,0,.7),distance=6):
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            a=area.spaces.active
            a.region_3d.view_distance=distance;a.region_3d.view_location=focus
            a.region_3d.view_rotation=Vector((-3,-4,-1.8)).to_track_quat('-Z','Y')
            a.clip_end=16000;a.clip_start=.02 if distance<60 else .45
            a.shading.color_type='VERTEX';a.overlay.show_overlays=False
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/(dest+'.blend')),compress=True,check_existing=False)
    export(dest)
