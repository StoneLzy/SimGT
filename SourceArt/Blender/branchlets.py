"""Near-field branch atlas. Run .work/py SourceArt/Blender/branchlets.py [destination.png] [tile size].
Individual folded blades and needle fans, metres, base at 6% vertically. The
game's curved branch meshes provide orientation and the scene's sunlight.
SG_SAVE_BRANCHES=/path/to/master.blend retains the optional editable master.
"""
from geometry import *
import sprigs
from random import Random

# Diameter of the spray, height, blade length, blade width ratio, movement
# of young shoots, mature green and sun-facing growth. 8 x 4 in game UVs.
PROFILE=[
 ('Keyaki',.842,1.,.113,.51,.28,0x566d39,0x84a556),
 ('Maple',.973,.936,.121,.63,.18,0x596e30,0x90a045),
 ('Ginkgo',.791,.952,.101,.83,.56,0x587130,0x9aad49),
 ('Roadside plane',.893,.873,.133,.683,.364,0x485b31,0x8d9e48),
 ('Sugi narrow',.863,.984,.068,.372,.39,0x395439,0x71905a),
 ('Sugi young',.941,.991,.071,.377,.282,0x3c5639,0x7a9855),
 ('Sugi open',1.032,.961,.074,.352,.444,0x3f593c,0x809955),
 ('Sugi grove',.992,.923,.069,.358,.372,0x365037,0x6c8c54),
 ('Valley spruce',.911,1.02,.073,.33,.45,0x355039,0x759450),
 ('Alpine fir',1.034,.991,.064,.34,.12,0x314d39,0x65905b),
 ('Old spruce',1.036,.927,.081,.266,.159,0x3d5631,0x66884d),
 ('Mountain pine',.865,.957,.126,.151,.53,0x3b5731,0x76934d),
 ('Beech',.836,.966,.122,.547,.14,0x4d6730,0x88a74d),
 ('Chestnut',.873,.961,.151,.357,.31,0x4d6032,0x8e9a4a),
 ('Ash',.952,.883,.136,.388,.22,0x506129,0x839d42),
 ('Hornbeam',.874,.959,.106,.542,.094,0x49612f,0x799541),
 ('Valley oak',1.035,.853,.089,.64,.07,0x575e34,0x878c52),
 ('Live oak',.946,.883,.083,.56,.23,0x48573d,0x7b8249),
 ('Blue oak',.876,.874,.091,.53,.09,0x525d42,0x929152),
 ('Coast oak',1.064,.843,.102,.62,.14,0x5b6239,0x8e8d57),
 ('Moonah',.94,.837,.083,.44,-.15,0x445b45,0x94a45e),
 ('Coastal gum',.806,.966,.198,.203,-.95,0x385849,0x849a71),
 ('Tea tree',.919,.918,.098,.396,-.52,0x4e694b,0x7a914b),
 ('Windbreak',.966,.925,.152,.236,-.413,0x4a6244,0x779e67),
 ('Poplar',.714,1.0,.111,.73,.69,0x618144,0x939e48),
 ('Poplar avenue',.786,.951,.123,.719,.553,0x567a39,0x8ba24f),
 ('Lime',.842,.932,.108,.62,.47,0x5a702c,0x99a846),
 ('Alder',.817,.981,.116,.56,.312,0x547331,0x94ab50),
 ('Stone pine',.998,.862,.131,.163,.135,0x3a5733,0x69915a),
 ('Slash pine',.844,.997,.146,.148,.31,0x425339,0x78974d),
 ('Maritime pine',.982,.879,.111,.212,.172,0x4a633f,0x779a55),
 ('Red pine',.849,.984,.135,.181,.36,0x385431,0x7e9353)]
U=2.72


def leaf_fan(idx,base,twig,green,wood):
    name,width,rise,length,aspect,tilt,old,new=PROFILE[idx]
    rng=Random(947302+63*idx)
    u=rng.uniform
    bud=base+Vector((u(-.17,.17),u(-.21,.21),u(.47,.62)))
    oak=idx in (2,3,16,17,18,19,24,25,26)
    wood.pipe([base,(base+bud)*.5+X*.071,bud],lambda i:.021-.004*i,twig,7)
    # Successive shoots bend towards or away from the sun according to
    # their growth habit. Open up the spacing on smaller, round oak tips.
    stems=14 if oak else 13
    leaves=int(clamp(.057/(aspect*length*length),6,16))
    for j in range(stems):
        a=(j+u(-.24,.25))*2.39996
        radius=((j+.524)/stems)**.524
        x=.922*width*radius*cos(a)
        z=rise*(1.406+.743*radius*sin(a)+u(-.08,.08))
        point=base+Vector((x,u(-.496,.557),z))
        start=base.lerp(bud,u(.52,.95)) if j<4 else bud
        bend=start.lerp(point,u(.383,.683))+Vector((u(-.083,.083),u(-.12,.12),u(-.194,.03)))
        wood.pipe([start,bend,point],lambda i:.012-.004*i,tone(twig,u(.81,1.14)),5)
        colour=np.array(rgba(old)[:3])*u(.91,1.079)
        mixin=np.array(rgba(new)[:3])
        for k in range(9):
            az=a+k*2.4
            f=bend.lerp(point,u(.624,1.))
            dest=point+Vector((cos(az),u(-.95,.92),sin(az)))*u(.158,.294)
            wood.cyl(f,dest,.0041,twig,4,.00197,False)
            for q in range(4):
                phase=az+1.43*(q+u(-.48,.46))
                slope=norm(Vector((cos(phase),u(-1.2,1.04),sin(phase)+.35)))
                root=f.lerp(dest,u(.552,.92))
                end=dest+slope*u(.095,.213)
                wood.cyl(root,end,.00198,tone(twig,1.13),3,.00069,False)
                tint=u(.086,.626)
                for i in range(leaves):
                    t=(i+.37)/leaves
                    at=root.lerp(end,t)
                    angle=2.39996*i+u(0,1.309)
                    vec=norm(Vector((cos(angle),u(-1.,1.28),sin(angle)*.81+tilt+u(-.38,.55)))+slope*.763)
                    age=clamp(.235*t+tint+u(-.21,.085))
                    c=tuple((colour*(1-age)+mixin*age).round().astype(int))
                    shade=(.881+.21*(at.z-base.z)/U)*u(.878,1.141)
                    span=length*u(.697,1.32)
                    sprigs.blade(green,at,vec,span,span*aspect*u(.81,1.251),tone(c,shade),oak)


def needles(idx,base,twig,green,wood):
    name,width,rise,length,aspect,tilt,old,new=PROFILE[idx]
    rng=Random(417303+83*idx)
    u=rng.uniform
    phase=u(-3.,3.)
    def spine(t):
        return base+Vector((.163*(sin(t*4+phase)-sin(phase)),.233*sin(3.5*t),rise*2.303*t))
    wood.pipe([spine(t) for t in seq(0,1,15)],lambda i:.028-i*.00157,twig,7)
    for j in range(37):
        t=.131+.848*(j+u(.11,.9))/37
        a=j*2.4+phase
        # A vertical leader and ring of lateral shoots. Give each a row
        # of short sprays in opposed ranks with a folded needle silhouette.
        trunk=spine(t)
        run=width*(.883-.793*t**1.63+.146*sin(7*t+phase))*u(.715,1.446)
        reach=Vector((cos(a),sin(a),tilt+.332*t+u(-.24,.24)))*run
        def shoot(r):
            return trunk+reach*r-Z*(r*(1-r))*run*.623
        wood.pipe([shoot(r) for r in seq(0,1,4)],lambda i:.0092-.00186*i,twig,5)
        drift=norm(Vector((-sin(a),cos(a),u(-.226,.15))))
        axis=norm(reach)
        for k in range(14):
            r=(k+.16)/14
            p=shoot(r)
            spread=run*(.315-.149*r)*u(.738,1.307)+.043
            for sign in (-1,1):
                ray=norm(axis*(.489+.733*r)+drift*sign+Z*u(-.671,.489))
                tip=p+spread*ray
                core=p.lerp(tip,.48)-Z*spread*.16
                wood.pipe([p,core,tip],lambda i:.00354-.00147*i,tone(twig,.88),4)
                main=tone(rng.choice([old,new,old]),u(.92,1.177))
                for i in range(16):
                    side=(i+.39)/16.
                    at=p.lerp(tip,side)-Z*(side*(1-side)*.64*spread)
                    angle=2.4*i+u(-.424,.324)
                    pole=norm(Vector((cos(angle),sin(angle),u(-.86,.63)))+ray*(.63+.633*side))
                    span=length*u(.821,1.23)*(1-.214*side)
                    turn=norm(pole.cross(Vector((0,1,.351))))*span*aspect*.5
                    mid=at+pole*span*.414
                    green.face([at,mid-turn,at+pole*span,mid+turn],tone(main,u(.84,1.267)),hint=-Y)


def branch(idx):
    name=PROFILE[idx][0]
    wood=Part(name+' • shoots','Twig','Wood')
    green=Part(name+' • crown','Canopy','Blades')
    base=Vector((U*(idx%8-3.5),0,U*(idx//8-1.94)))
    tint=(0x5c5146,0x5d4d3b,0x645947)[idx%3]
    (needles if 4<=idx<12 or idx>=28 else leaf_fan)(idx,base,tint,green,wood)
    for part in [wood,green]:
        for i,(x,y,z) in enumerate(part.v):
            dx=(x-base.x)/U
            h=(z-base.z)/U
            if abs(dx)>.391:dx=math.copysign(.391+.081*math.tanh((abs(dx)-.391)/.081),dx)
            if h>.809:h=.809+.105*math.tanh((h-.809)/.105)
            if h<-.017:h=-.017+.024*math.tanh((h+.017)/.024)
            part.v[i]=(base.x+U*dx,y,base.z+U*h)
        print(part.name,len(part.v),flush=True)
        part.bake()


def bake(dest,pixels):
    reset()
    sprigs.rng.seed(79961)
    for idx in range(32):branch(idx)
    for name in ['Twig','Canopy']:sprigs.shader(name)
    sc=bpy.context.scene
    sc.cycles.samples=8;sc.cycles.use_denoising=False
    sc.cycles.max_bounces=2;sc.cycles.diffuse_bounces=1
    sc.render.resolution_x=pixels*8;sc.render.resolution_y=pixels*4
    sc.render.resolution_percentage=100
    sc.render.threads_mode='FIXED';sc.render.threads=int(os.environ.get('SG_ART_THREADS',3))
    sc.render.film_transparent=True
    sc.render.image_settings.file_format='PNG';sc.render.image_settings.color_mode='RGBA'
    sc.world.color=(1.068,1.088,1.03)
    bpy.ops.object.camera_add(location=(0,-12,0),rotation=(pi/2,0,0))
    sc.camera=bpy.context.object;sc.camera.data.type='ORTHO';sc.camera.data.ortho_scale=U*8
    sc.view_settings.view_transform='Standard'
    sc.render.filepath=str(dest.resolve())
    if os.getenv('SG_SAVE_BRANCHES'):
        bpy.ops.wm.save_as_mainfile(filepath=str(Path(os.environ['SG_SAVE_BRANCHES']).resolve()),compress=True,check_existing=False)
    bpy.ops.render.render(write_still=True)
if __name__=='__main__':
    bake(Path(sys.argv[1]) if len(sys.argv)>1 else ROOT/'Assets/Resources/Surface/CanopyGroveTips.png',
         int(sys.argv[2]) if len(sys.argv)>2 else 512)
