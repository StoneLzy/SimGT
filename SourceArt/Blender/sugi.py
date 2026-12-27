"""Kitayama sugi — a radial spray model rendered orthographically in
Blender. Four different habits share the upper atlas. The lower half is
reserved for isolated sprays placed around the 3D near-field boughs.
"""
from geometry import *
from random import Random
rng=Random(85218)
u=rng.uniform
def fans(m,a,d,size,colour,level=0):
    # A flattened raceme. Lower needles hang, young tips turn up to the sun.
    side=norm(d.cross(Z))
    arc=norm(d)
    normal=norm(side.cross(arc))
    count=8 if level==0 else 12
    offset=u(-.13,.12)
    for j in range(count):
        t=(j+.5)/count
        anchor=a+d*t+Z*((t-.5)**2-.25)*d.length*.268
        for sign in [-1,1]:
            r=size*(1.-.7*t)*u(.71,1.31)
            f=(side*sign+normal*u(-1.,1.)+arc*(.46+t+offset))*r
            tip=anchor+f
            surf=norm(f.cross(normal))*r*u(.216,.52)
            nod=anchor.lerp(tip,.415)
            c=tone(colour,u(.79,1.22)*(.91+.18*t))
            m.face([anchor-arc*size*.41,nod-surf,tip,nod+surf],c,hint=normal)
            if level:
                other=norm(f.cross(side))*r*.37
                m.face([anchor,nod-other,tip,nod+other],tone(c,1.078),hint=-Y)
def limb(m,l,o,v,r,tint,level=0):
    side=norm(v.cross(Z));span=v.length
    arc=norm(v)
    def at(t):return o+v*t-Z*(t*(1-t))*span*u(.212,.299)
    m.pipe([at(t)for t in (0,.36,.68,1.)],lambda j:r*(1-j*.28),0x54412e,5)
    for j in range(8+4*level):
        t=(j+1)/(9+4*level)
        anchor=at(t)
        for sign in [-1,1]:
            turn=(.422+t)*arc+side*sign+Z*u(-.6,.13)
            d=norm(turn)*span*u(.20,.32)*(1.-.538*t)
            f=tone(tint,.864+.169*t+u(-.14,.163))
            if level:
                m.cyl(anchor,anchor+d,.048,0x68573c,4,.015)
                for k in range(6):
                    wing=side*sign*(-1 if k%2 else 1)+Z*u(-.49,.63)
                    r0=anchor+d*(k+.33)/6
                    end=norm(norm(d)*1.343+wing)*span*u(.062,.093)
                    fans(l,r0,end,span*.017,f,1)
            fans(l,anchor,d,span*(.073 if not level else .032),f,level)
    fans(l,at(.7),v*.338,span*.062,tone(tint,1.13),level)
def whole(m,l,base,idx):
    h=[18.9,19.2,18.42,18.9][idx]
    drift=Vector((u(-.034,.024),u(-.029,.029),0))
    def core(t):
        return base+h*(Z*t+drift*t*t+X*(.0045*sin(8*t+idx)))
    m.pipe([core(t)for t in seq(0,.995,11)],lambda k:.249-.021*k,0x665044,9)
    bottom=[.292,.467,.161,.332][idx]
    for j in range(218):
        t=bottom+(1-bottom)*(j+u(.03,.79))/218
        a=2.399959*j+u(-.43,.39)
        f=(t-bottom)/(1-bottom)
        span=([3.18,2.46,3.16,2.81][idx]*(1-f**[1.37,1.92,1.18,2.06][idx])**.94+.04)*u(.67,1.093)
        sweep=Vector((cos(a),sin(a),mix(-.022,.887,f)+u(-.159,.182)))*span
        col=tone(rng.choice([0x567246,0x5c7543,0x657e4a,0x537049,0x6b7e4b]),.813+.352*f)
        limb(m,l,core(t),sweep,.0134*span,col)
    for j in range(19):
        a=j*2.718
        t=u(.088,bottom)
        m.cyl(core(t),core(t)+Vector((cos(a),sin(a),u(-.21,.24)))*u(.12,.6),.043,0x55442f,5,.019)
def make():
    reset()
    for j in range(4):
        m=Part('Cedar '+str(j),'Wood','Seed trees')
        l=Part('Sugi crown '+str(j),'Foliage','Seed trees')
        base=Vector((10*(j-1.5),0,.085))
        whole(m,l,base,j)
        m.bake();l.bake()
        m=Part('Lateral '+str(j),'Wood','Sprays')
        l=Part('Sugi spray '+str(j),'Foliage','Sprays')
        angle=u(-.021,.021)
        # Vertical stem in atlas space. The mesh supplies its final angle.
        for k in range(4):
            a=base-Z*(19.76-.21*k)
            reach=[16.1,16.46,16.26,16.7][j]*u(.887,1.025)
            v=Vector((angle+u(-.039,.039),u(.196,.39),1))*reach
            limb(m,l,a,v,.172,0x617948,1)
        m.bake();l.bake()
    sc=bpy.context.scene
    bpy.ops.object.camera_add(location=(0,-43,0),rotation=(pi/2,0,0))
    sc.camera=bpy.context.object;sc.camera.data.type='ORTHO';sc.camera.data.ortho_scale=40
    sc.cycles.samples=6;sc.cycles.use_denoising=False
    sc.cycles.max_bounces=2;sc.cycles.diffuse_bounces=1
    sc.render.resolution_x=3072;sc.render.resolution_y=3072
    sc.render.film_transparent=True;sc.render.image_settings.color_mode='RGBA'
    sc.render.threads_mode='FIXED';sc.render.threads=5
    sc.world.color=(1.32,1.38,1.43)
    bpy.ops.object.light_add(type='SUN',location=(2,-4,10))
    light=bpy.context.object;light.data.energy=1.42;light.data.angle=.49
    light.rotation_euler=Vector((.29,.47,-1)).to_track_quat('-Z','Y').to_euler()
    sc.view_settings.view_transform='Standard'
    sc.render.filepath=str(ROOT/'Assets/Resources/Surface/SugiGrove.png')
    bpy.ops.render.render(write_still=True)
if __name__=='__main__':make()
