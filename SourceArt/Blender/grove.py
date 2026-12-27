"""Grow branch systems and render cutout foliage cards in Blender Cycles."""
from geometry import *
from random import Random
rng=Random(51307)
u=rng.uniform

def tint(v):
    c=rng.choice([0x677542,0x748847,0x637341,0x596e36,0x667838,0x839247,0x919644,0x47562d])
    return tone(c,clamp(v,.41,1.37))
def leafspray(part,centre,r,shade,count):
    for i in range(count):
        ang=u(0,pi*2)
        distance=u(.16,1)**.46
        height=u(-1,1)
        p=centre+Vector((cos(ang)*distance,sin(ang)*distance,height*sqrt(1-distance**2)*.9))*r
        v=norm(Vector((cos(ang),sin(ang),u(-.8,.9))))
        w=v.cross(Z).normalized()
        size=u(.055,.148)*(.74+.31*r)
        v*=size
        w=(w+Z*u(-.27,.27))*size*u(.32,.63)
        b=Z*u(.006,.035)
        col=tint(shade*(1+.265*height+.17*distance))
        part.face([p-v,p-w+b,p+v,p+w+b],col,hint=Z)

def grow(tree,leaf,base,h,kind):
    bark=0x5e5043 if kind!=2 else 0x4c4641
    speed=(.19,.285,.39,.28)[kind]
    lean=u(-.061,.061)
    trunk=[base+Vector((lean*t*t+.057*sin(9*t),.096*t,t))*h for t in seq(0,.753,9)]
    tree.pipe(trunk,lambda j:(.022-.0021*j)*h,bark,9)
    for i in range(22):
        at=u(.19,.73)
        d=round(at/.753*9)
        theta=i*2.4
        rad=Vector((cos(theta),sin(theta),0))
        q=trunk[d];side=rad*h*speed*u(.47,1.12)
        if kind==0:side*=max(.325,1.28-at*1.34)
        if kind==2:side*=1.06
        b=q+side*.54+Z*h*u(.059,.18)
        end=q+side+Z*h*u(.091,.24)
        tree.pipe([q,b,end],lambda j:h*(.012-.0049*j),tone(bark,u(.71,1.18)),7)
        for j in range(5):
            angle=theta+u(-1.54,1.54)
            dst=end+Vector((cos(angle),sin(angle),u(.14,1.07)))*h*u(.035,.129)
            tree.cyl(b.lerp(end,u(.38,.96)),dst,h*.0031,bark,5,h*.0014)
            r=h*u(.074,.157)
            for t in range(3):
                pos=dst+Vector((u(-1,1),u(-1,1),u(-.5,.8)))*r*.59
                leafspray(leaf,pos,r*u(.43,.87),.58+.66*(pos.z-base.z)/h,335)
    for i in range(15):
        pos=trunk[-1]+Vector((u(-.108,.108),u(-.108,.108),u(.02,.127)))*h
        leafspray(leaf,pos,h*.074,1.16,370)

def make():
    reset()
    for i in range(4):
        t=Part('Tree '+str(i),'Wood','Canopy')
        l=Part('Fresh leaves '+str(i),'Foliage','Canopy')
        grow(t,l,Vector((12*(i-1.5),0,.05)),[10.8,9.73,8.17,10.2][i],i)
        t.bake();l.bake()
    for i in range(4):
        l=Part('Cluster '+str(i),'Foliage','Boughs')
        base=Vector((12*(i-1.5),0,-6.3))
        for j in range(38):
            a=u(0,pi*2);r=u(.15,3.79)
            c=base+Vector((cos(a)*r,u(-2.83,2.83),sin(a)*r*(.98 if i!=3 else .69)))
            leafspray(l,c,u(.93,2.04),.94+(c.z+6.3)*.088,1008)
        l.bake()
    sc=bpy.context.scene
    bpy.ops.object.camera_add(location=(0,-27,0),rotation=(pi/2,0,0))
    sc.camera=bpy.context.object;sc.camera.data.type='ORTHO';sc.camera.data.ortho_scale=48
    sc.cycles.samples=6;sc.cycles.use_denoising=False;sc.cycles.max_bounces=2;sc.cycles.diffuse_bounces=1
    sc.render.resolution_x=4096;sc.render.resolution_y=2048
    sc.render.film_transparent=True
    sc.world.color=(.885,.927,1.02)
    bpy.ops.object.light_add(type='SUN',location=(2,-4,10))
    light=bpy.context.object;light.data.energy=2.25;light.data.angle=.22
    light.rotation_euler=Vector((.5,.33,-1)).to_track_quat('-Z','Y').to_euler()
    sc.view_settings.view_transform='Standard'
    sc.render.filepath=str(ROOT/'Assets/Resources/Surface/Grove.png')
    bpy.ops.render.render(write_still=True)
if __name__=='__main__':make()
