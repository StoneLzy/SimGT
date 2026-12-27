from production import *
def proof(name,rear,n=6,width=992):
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE/(name+'.blend')))
    sc=bpy.context.scene
    bpy.ops.mesh.primitive_plane_add(size=200)
    ob=bpy.context.object
    mat=bpy.data.materials.new('Ground');mat.diffuse_color=(.105,.108,.12,1);ob.data.materials.append(mat)
    bpy.ops.object.camera_add()
    cam=bpy.context.object;sc.camera=cam;cam.data.lens=58
    sc.render.resolution_x=width;sc.render.resolution_y=round(width*.574)
    sc.cycles.samples=n;sc.cycles.use_denoising=True;sc.cycles.max_bounces=4
    sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
    sc.world.color=(.253,.293,.366)
    for pos,size,h,power in [((3,-2,5),6,.7,450),((-5,1,4),5,2,673),((2,5,3),4,1,360),((0,0,6),7,2,371),((-3,-5,2),5,2,380)]:
        bpy.ops.object.light_add(type='AREA',location=pos)
        ob=bpy.context.object;ob.data.shape='RECTANGLE';ob.data.size=size;ob.data.size_y=h
        ob.data.energy=power;ob.rotation_euler=(-ob.location).to_track_quat('-Z','Y').to_euler()
    cam.location=Vector((5.54,-6.52 if rear else 6.52,2.197))
    cam.rotation_euler=(Vector((0,0,.569))-cam.location).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath=str(ROOT/'.work'/('Car'+name+str(int(rear))+'.png'))
    bpy.ops.render.render(write_still=True)
if __name__=='__main__':
    for name in (sys.argv[1:] or settings.keys()):
        for rear in [False,True]:proof(name,rear)
