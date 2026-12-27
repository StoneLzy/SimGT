"""Individual sprays of leaves. Build and shade all eight variations in Blender.
The branch leaves are real folded blades on tertiary and quaternary shoots.
Projection is orthographic, in metres. Each base is 6% up from the lower edge.
Run with the Blender 4.5 Python module. The .blend keeps both material passes.
"""
from geometry import *
from random import Random
rng=Random(79961)
u=rng.uniform
TILE=2.72
KANTO=(0x66833f,0x708442,0x596d36,0x69863b,0x66763a,0x78884d,0x6c8347)
COAST=(0x535e3a,0x5d6a40,0x687049,0x74764a,0x646c44,0x545f42,0x727c48)

def position(p,q,t):
    return p*(1-t)+q*t
def blade(m,p,axis,l,width,c,oak):
    f=norm(axis)
    mid=norm(f.cross(Vector((u(-.4,.4),u(-.4,.4),1))))*width*.5
    bend=norm(mid.cross(f))*l*u(.047,.203)
    # Folded, slightly rolled midrib. Broad elliptical lobes on the oak.
    q=p+f*l
    a=p+f*l*(.158 if oak else .232)
    b=p+f*l*(.71 if oak else .57)
    r=.83 if oak else .59
    ids=[m.vertex(v,tone(c,k))for v,k in ((p,.83),(a+mid*r,.97),(b+mid,1.06),
            (q+Z*l*u(-.127,.065),1.13),(b-mid,1.03),(a-mid*r,.88),
            (a+bend,.98),(b+bend,1.03))]
    for face in ((0,1,6),(1,2,7,6),(2,3,7),(0,6,5),(5,6,7,4),(4,7,3)):
        m.f.append(tuple(ids[k] for k in face))

def fill(tile):
    oak=tile>=4
    tonebase=COAST if oak else KANTO
    base=Vector((TILE*(tile%4-1.5),0,TILE*((1 if oak else 0)-.94)))
    wood=Part('Tip wood '+str(tile),'Twig','Boughs')
    green=Part('Foliage '+str(tile),'Canopy','Foliage')
    kind=tile%4
    bark=rng.choice([0x4b4339,0x50483b,0x675542,0x544837])
    bud=base+Vector((u(-.069,.069),u(-.172,.172),u(.42,.56)))
    width=(1.,.752,.968,.88)[kind]
    rise=(.94,1.,.77,.912)[kind]-(.064 if oak else 0)
    # Small secondary branches form irregular islands with open sky between.
    wood.pipe([base,(base+bud)*.5+X*.054,bud],lambda i:.023-.0042*i,bark,7)
    for j in range(15 if oak else 14):
        start=position(base,bud,u(.35,.94)) if j<5 else bud
        angle=(j+u(-.29,.29))*2.39996
        r=pow((j+.54)/15,.5)
        xx=width*.853*r*cos(angle)+(.14 if kind==2 else -.08 if kind==3 else 0)
        zz=rise*(1.409+.737*r*sin(angle)+u(-.08,.08))
        spl=base+Vector((xx,u(-.51,.56),zz))
        junc=start.lerp(spl,u(.39,.69))+Vector((u(-.09,.09),u(-.14,.14),u(-.16,.006)))
        wood.pipe([start,junc,spl],lambda i:.011-.0038*i,tone(bark,u(.79,1.12)),5)
        main=tone(rng.choice(tonebase),u(.92,1.08))
        for k in range(9):
            az=k*2.4+angle
            hand=Vector((cos(az),u(-.93,.93),sin(az)))
            here=junc.lerp(spl,u(.674,1.))
            dest=spl+hand*u(.154,.304)
            wood.cyl(here,dest,.0041,bark,4,.0019,False)
            hue=tone(main,u(.91,1.103))
            for t in range(4):
                a=az+1.39*(t+u(-.5,.5))
                outward=norm(Vector((cos(a),u(-1.02,.9),sin(a)+.33)))
                f=here.lerp(dest,u(.52,1))
                end=dest+outward*u(.076,.208)
                wood.cyl(f,end,.00197,tone(bark,1.18),3,.00074,False)
                for idx in range(12 if oak else 9):
                    v=f.lerp(end,(idx+.42)/(12 if oak else 9))
                    leaf=2.4*idx+u(0,1.55)
                    aim=norm(Vector((cos(leaf),u(-1.3,1.23),sin(leaf)*.83+u(-.45,.78)))+outward*.734)
                    size=u(.063,.098) if oak else u(.077,.151)
                    col=tone(hue,u(.92,1.14)*(.85+.223*(v.z-base.z)/TILE))
                    if rng.random()<.062:col=tone(rng.choice(tonebase),1.28)
                    blade(green,v,aim,size,size*u(.414,.722),col,oak)
    for part in [wood,green]:
        if any(abs(x-base.x)>TILE*.483 or z-base.z>TILE*.917 for x,y,z in part.v):
            for i,(x,y,z) in enumerate(part.v):
                h=abs(x-base.x)/TILE
                dx=(x-base.x)
                if h>.388:dx=(1 if dx>0 else -1)*TILE*(.388+.088*math.tanh((h-.388)/.088))
                v=(z-base.z)/TILE
                if v>.81:z=base.z+TILE*(.81+.105*math.tanh((v-.81)/.105))
                part.v[i]=(base.x+dx,y,z)
        print('Variation',tile,part.name,len(part.v),'points',flush=True)
        part.bake()

def shader(name):
    tree=bpy.data.materials[name].node_tree
    n=tree.nodes;link=tree.links.new
    a=next(v for v in n if v.type=='VERTEX_COLOR')
    out=next(v for v in n if v.type=='OUTPUT_MATERIAL')
    # Retain a low multiple-scattering floor in the interior. Sun direction
    # and transmitted light are evaluated at runtime, not burned in.
    shader=next(v for v in n if v.type=='BSDF_PRINCIPLED')
    shader.inputs['Roughness'].default_value=.84
    shader.inputs['Emission Strength'].default_value=.286 if name=='Canopy' else .102
    link(a.outputs['Color'],shader.inputs['Emission Color'])
    return out

def bake():
    reset()
    for i in range(8):fill(i)
    for name in ['Twig','Canopy']:shader(name)
    sc=bpy.context.scene
    sc.cycles.samples=8;sc.cycles.use_denoising=False;sc.cycles.max_bounces=2;sc.cycles.diffuse_bounces=1
    sc.render.resolution_x=3072;sc.render.resolution_y=1536
    # 768 px per variation. Sizes are stored without power-of-two rounding.
    sc.render.resolution_percentage=100
    sc.render.threads_mode='FIXED';sc.render.threads=int(os.environ.get("SG_ART_THREADS",4))
    sc.render.film_transparent=True
    sc.render.image_settings.file_format='PNG';sc.render.image_settings.color_mode='RGBA'
    sc.world.color=(1.068,1.088,1.03)
    bpy.ops.object.camera_add(location=(0,-12,0),rotation=(pi/2,0,0))
    sc.camera=bpy.context.object;sc.camera.data.type='ORTHO';sc.camera.data.ortho_scale=TILE*4
    sc.view_settings.view_transform='Standard'
    sc.render.filepath=str(ROOT/'Assets/Resources/Surface/GroveTips.png')
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'Twigs.blend'),compress=True,check_existing=False)
    bpy.ops.render.render(write_still=True)
if __name__=='__main__':bake()
