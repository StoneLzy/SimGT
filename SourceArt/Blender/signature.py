"""Vector branding & race-number decal strip. Blender 4.5 LTS / Cycles."""
import bpy, math
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
s.render.engine='CYCLES'
s.cycles.samples=3
s.cycles.use_denoising=False
s.cycles.use_adaptive_sampling=False
s.render.resolution_percentage=100
s.render.film_transparent=True
s.render.image_settings.file_format='PNG'
s.render.image_settings.color_mode='RGBA'
s.view_settings.view_transform='Standard'
c=bpy.data.cameras.new('Graphic lens')
cam=bpy.data.objects.new('Print',c)
s.collection.objects.link(cam)
cam.location=(0,0,8)
s.camera=cam
c.type='ORTHO'
font=bpy.data.fonts.load(str(ROOT/'Assets/Resources/Style/BarlowCondensed-BoldItalic.ttf'))
font.pack()
def color(name,rgb):
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    co=[int(rgb[2*i:2*i+2],16)/255 for i in range(3)]
    n=m.node_tree.nodes.new('ShaderNodeEmission')
    n.inputs[0].default_value=tuple(v/12.92 if v<.04045 else ((v+.055)/1.055)**2.4 for v in co)+(1,)
    m.node_tree.links.new(n.outputs[0],m.node_tree.nodes.get('Material Output').inputs[0])
    return m
white=color('Chalk','f5f5f2')
black=color('Onyx','0c1016')
sulfur=color('Acid','dbfd4e')
def glyph(body,center,w,h,mtl):
    d=bpy.data.curves.new('Typography','FONT')
    d.body=body;d.font=font
    ob=bpy.data.objects.new(body,d);s.collection.objects.link(ob)
    ob.data.materials.append(mtl);d.resolution_u=17
    bpy.context.view_layer.update()
    ob.scale.x=w/ob.dimensions.x
    ob.scale.y=h/ob.dimensions.y
    bb=ob.bound_box
    ob.location.x=center[0]-(bb[0][0]+bb[6][0])*.5*ob.scale.x
    ob.location.y=center[1]-(bb[0][1]+bb[6][1])*.5*ob.scale.y
    return ob
def render(file,width,height,span):
    c.ortho_scale=span
    s.render.resolution_x=width;s.render.resolution_y=height
    s.render.filepath=str(ROOT/file)
    (ROOT/file).parent.mkdir(parents=True,exist_ok=True)
    bpy.ops.render.render(write_still=True)
digits=[glyph(str(i),(i-4.5,.03),.534 if i==1 else .724,1.05,white) for i in range(10)]
render('Assets/Resources/Surface/Numbers.png',2000,298,10)
for ob in digits:ob.hide_render=True
def flat(name,xy,z,m):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata([(x,y,z) for x,y in xy],[],[tuple(range(len(xy)))])
    mesh.materials.append(m)
    ob=bpy.data.objects.new(name,mesh);s.collection.objects.link(ob)
    return ob
xy=[]
for i,(x,y) in enumerate([(.59,.59),(-.59,.59),(-.59,-.59),(.59,-.59)]):
    for j in range(37):
        a=math.pi*.5*(i+j/36)
        xy.append((x+.293*math.cos(a),y+.293*math.sin(a)))
flat('Enamel',xy,-.15,black)
for i in range(3):
    a=-.688+i*.114
    flat('Speed',[(a,-.367),(a+.084,-.367),(a+.377,.323),(a+.291,.323)],-.05,sulfur)
glyph('S',(-.096,-.022),.546,.711,white).location.z=.012
glyph('G',(.409,-.022),.539,.711,sulfur)
render('Assets/Art/SimGT.png',1024,1024,2)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'SourceArt/Blender/Identity.blend'),compress=True)
