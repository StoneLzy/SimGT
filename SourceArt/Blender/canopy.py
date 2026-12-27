"""Blender foliage atlas for the pre-existing Grove meshes.

Run .work/py SourceArt/Blender/canopy.py [destination.png] [resolution]
Optional SG_SAVE_TREES writes a full editable Blender master. Every seed
tree is an independent tapered branch system carrying individual blades.
Diffuse sky only. The game supplies the lamp, solar and cloud terms.
"""
from geometry import *
from random import Random

# Width, top, crown seat, main stem departure, curvature of shoots, species
# greens (new leaves / old), bark. Axes in a 16 metre nursery square.
PLANTS=[
 ("Keyaki",.77,.927,.38,.05,.42,0x759348,0x496332,0x74604d),
 ("Maple",.68,.881,.33,.037,.39,0x8c9e49,0x61783c,0x525048),
 ("Ginkgo",.56,.931,.31,.018,.47,0x90a853,0x627c3a,0x736754),
 ("Roadside plane",.775,.914,.40,.046,.27,0x819c45,0x536d36,0x938374),
 ("Sugi narrow",.31,.964,.32,.012,.41,0x597f4e,0x384e3b,0x5c493a),
 ("Sugi young",.357,.948,.139,.016,.66,0x65854c,0x405a38,0x5d4534),
 ("Sugi open",.315,.965,.419,.012,.41,0x799745,0x384e36,0x714d33),
 ("Sugi grove",.411,.953,.252,.025,.57,0x5b7943,0x374d37,0x664a35),
 ("Valley spruce",.416,.948,.148,.021,.65,0x507846,0x324837,0x655647),
 ("Alpine fir",.372,.961,.122,.016,.91,0x56794b,0x3e5a39,0x725e4f),
 ("Old spruce",.445,.950,.219,.031,.44,0x5c844d,0x3a513b,0x736355),
 ("Mountain pine",.387,.969,.245,.019,.77,0x68844b,0x435e39,0x846451),
 ("Beech",.882,.90,.27,.023,.31,0x83974c,0x4e6635,0x776753),
 ("Chestnut",.76,.947,.311,.019,.25,0x768f42,0x51692e,0x62564a),
 ("Ash",.736,.96,.41,.056,.35,0x85944a,0x5b753f,0x7e6f55),
 ("Hornbeam",.597,.947,.291,.031,.395,0x728f40,0x556934,0x62594e),
 ("Valley oak",.908,.794,.222,.073,.157,0x8d9053,0x565e36,0x5d5146),
 ("Live oak",.922,.748,.267,.066,.18,0x7c884d,0x565d38,0x51473d),
 ("Blue oak",.842,.79,.311,.045,.28,0x838c5b,0x505f42,0x766555),
 ("Coast oak",.839,.714,.255,.097,.203,0x8a9259,0x595e36,0x665748),
 ("Moonah",.902,.718,.211,.101,.29,0x839469,0x4f6947,0x76604a),
 ("Coastal gum",.684,.879,.472,.118,.41,0x819c66,0x4d684d,0xab977e),
 ("Tea tree",.857,.734,.171,.11,.37,0x7e965f,0x566a47,0x685641),
 ("Windbreak",.721,.84,.198,.061,.28,0x6d8055,0x485f46,0x79624b),
 ("Poplar",.341,.963,.193,.028,.61,0x83a452,0x557136,0x807662),
 ("Poplar avenue",.405,.953,.293,.019,.58,0x8ca14d,0x536c3d,0x856d56),
 ("Lime",.579,.927,.284,.039,.411,0x96a751,0x6d813a,0x715a45),
 ("Alder",.627,.891,.336,.025,.38,0x869e47,0x587133,0x6a5e4c),
 ("Stone pine",.818,.886,.591,.054,.162,0x647c4f,0x405438,0x755646),
 ("Slash pine",.496,.948,.539,.031,.336,0x798f4d,0x465e3f,0x826148),
 ("Maritime pine",.841,.858,.46,.048,.204,0x798e4b,0x415737,0x71543c),
 ("Red pine",.499,.95,.492,.069,.264,0x72894c,0x465a36,0x8e6f51)
]
TILE=16.
def rgb(code):return np.array(rgba(code)[:3],np.float32)

def unit(x):return x/np.maximum(1e-6,np.linalg.norm(x,axis=-1,keepdims=True))

# Vectorise foliage to avoid keeping several million Python face objects.
def blades(label,pts,hues):
    me=bpy.data.meshes.new(label)
    count=len(pts)
    n=count*4
    me.vertices.add(n);me.vertices.foreach_set('co',np.ascontiguousarray(pts,np.float32).ravel())
    me.loops.add(n);me.loops.foreach_set('vertex_index',np.arange(n,dtype=np.int32))
    me.polygons.add(count);me.polygons.foreach_set('loop_start',np.arange(0,n,4,dtype=np.int32))
    me.update(calc_edges=True)
    layer=me.color_attributes.new(name='Tint',domain='POINT',type='BYTE_COLOR')
    rgba=np.ones((count,4,4),np.float32)
    rgba[:,:,:3]=np.clip(hues[:,None,:]*(np.float32([.88,.95,1.085,1.025])[None,:,None]/255.),0,1)
    layer.data.foreach_set('color_srgb',rgba.ravel())
    obj=bpy.data.objects.new(label,me)
    collection('Sprays').objects.link(obj)
    me.materials.append(material('Blade'))
    return obj

def grow(idx):
    name,width,height,base,drift,curl,sun,shade,bark=PLANTS[idx]
    rng=Random(81982+56897*idx)
    u=rng.uniform
    conifer=4<=idx<12
    if conifer:width*=1.125 if idx>=8 else 1.055
    old=16<=idx<24
    column=idx in (24,25)
    pine=idx>=28
    if not conifer:width=min(.927,width*(1.138 if column or pine else 1.089))
    h=TILE*height
    g=np.random.default_rng(idx+82563)
    phase=u(0,2*pi);hand=1 if idx%3 else -1
    # Start exactly on the root of the crossed planes; first fork can be
    # several metres from that point on windswept and spreading forms.
    def core(t):
        offset=math.sin(t*6+phase)-math.sin(phase)
        return h*(Z*t+X*(drift*(.288*offset+.92*hand*t))+Y*(drift*sin(10*t)*.34))
    trunk=Part(name+' bole','Bole','Stems')
    top=.998 if conifer else .809 if old or pine else .913
    radius=h*(.00974 if conifer else .024 if old else .0133 if column else .017)
    stem=[core(t) for t in seq(0,top,18)]
    trunk.pipe(stem,lambda j:radius*(1-j/18)**.888+.0065,bark,9)
    # (point, main axis, transverse axis, three radii, tint and size)
    tips=[]
    def plume(p,ax,span,colour,needle=False):
        x=norm(ax)
        y=norm(x.cross(Z+X*.084))
        z=norm(x.cross(y))
        a=span*u(.708,1.137)
        b=span*u(.408,.839)
        c=span*u(.573,.889)
        if needle:b*=.72;c*=.54
        tips.append((p,x*a,y*b,z*c,rgb(tone(colour,u(.833,1.141)))))
    n=(196 if idx<8 else 143) if conifer else 38 if column else 30 if old else 27 if pine else 36
    for j in range(n):
        t=(j+u(.06,.925))/n
        theta=phase+j*2.3999632+u(-.283,.286)
        axis=Vector((cos(theta),sin(theta),0.))
        across=Z.cross(axis)
        pos=mix(base,top,t)
        # Whorled fir branches sag in shelves below the current year's growth.
        if conifer and idx>=8:
            pos+=.0137*sin(2*pi*(10+idx%4)*t)
        root=core(pos)
        spread=sin(pi*(.153+.818*t))**.49
        if idx in (2,15,24,25):spread*=1.17-.645*t
        if idx in (0,1,16,17,18,19,20,22,28):spread*=.751+.629*t
        if conifer:spread=(1-t)**curl*(.871+.178*cos((11+idx%3)*2*pi*t+phase))
        if conifer and idx<8:spread*=.944+.123*sin(t*3.8)
        if pine:spread*=.85+.226*sin(8*t+phase)
        reach=TILE*width*.428*spread*u(.504 if not conifer else .755,1.116)
        rise=reach*curl*u(-.341,.21)+reach*t*.58 if conifer else h*(curl*u(.348,.761)*(.827-.448*t))
        if old:rise+=.028*h
        if conifer and idx>=8:rise-=reach*(1-t)*.143
        end=root+axis*reach+Z*rise
        bend=root.lerp(end,u(.37,.621))+across*reach*u(-.142,.157)-Z*reach*u(.047,.178)
        if conifer:
            bend-=Z*(reach*u(.031,.102))
        limb=radius*(u(.071,.113) if conifer else u(.247,.481))*(1-.598*t)
        trunk.pipe([root,bend,end],lambda i:limb*(1.-.377*i),tone(bark,u(.79,1.18)),5)
        tint=mix(rgb(shade),rgb(sun),clamp(.244+.62*t+u(-.173,.271)))*u(.84,1.17)
        tint=tuple(tint.astype(int))
        if conifer:
            # Stacked whorls of drooping sprays. Narrow trees hang their
            # laterals close to the shaft, mature spruces leave gaps.
            r=min(h*.0365,.209*reach+.056)
            for k in range(7):
                f=(k+u(.19,.972))/7
                start=root.lerp(bend,f*2) if f<.5 else bend.lerp(end,f*2-1.)
                side=across*((-1 if k%2 else 1)*u(.49,.99))
                dir=norm(axis+side+Z*(t*.51-u(.78,1.168)))
                extent=r*(1.-.355*f)*u(.757,1.18)
                q=start+dir*extent
                plume(q,dir,extent*1.38,tint,True)
            plume(end,axis+Z*(.851*t-.29),r*.914,tint,True)
        else:
            r=h*u(.047,.081) if not old else h*u(.056,.098)
            if column:r*=.795
            if pine:r*=.811
            for k in range(8 if old else 7):
                start=bend.lerp(end,u(-.066,.987))
                side=(-1 if k%2 else 1)
                v=norm(across*(side*u(.145,.987))+axis*u(.206,.741)+Z*u(.131,1.146))
                if idx in (0,1,16,17,18,19,23,28,30):v.z*=.618
                if column:v=norm(v*.44+Z*.89)
                if idx==21:v.z-=.754
                tip=start+v*r*u(.884,2.169)
                middle=start.lerp(tip,.58)+across*r*u(-.262,.231)-Z*.062
                trunk.pipe([start,middle,tip],lambda i:limb*(.316-.116*i),tone(bark,u(.837,1.179)),4)
                plume(tip,v,r,tint)
                v2=norm(v*.5+across*side*.704+Z*u(-.87,.637))
                fork=tip+v2*r*u(.54,1.071)
                trunk.cyl(middle,fork,limb*.123,bark,4,limb*.043,False)
                plume(fork,v2,r*u(.454,.744),tint)
    # A density proportional to cross-section keeps thin crowns open at
    # their tips without making the centre a constant dark silhouette.
    reps=(38 if idx<8 else 34) if conifer else 93 if column else 112 if old else 87 if idx in (0,3,14,21,27,31) else 109
    piv,a,b,c,colors=[v.astype('f').repeat(reps,axis=0) for v in np.asarray(tips,dtype='f').transpose((1,0,2))]
    count=len(a)
    u=g.uniform
    cloud=unit(g.normal(0,1,(count,3)))*u(.01,1.,(count,1))**.394
    i,j,k=np.split(cloud,3,axis=1)
    p=piv+i*a+j*b+k*c
    aim=unit(g.normal(0,1,(count,3))+unit(a)*(.749 if not conifer else 1.519))
    transverse=unit(np.cross(aim,g.normal(0.,1.,(count,3))))
    l=u(.063,.164,(count,1))
    v=aim*l
    w=transverse*l*u(.288,.727,(count,1))*(.818 if conifer else 1.)
    p0=p-.934*v;p2=p+v
    crease=np.cross(aim,transverse)*l*u(-.165,.154,(count,1))
    points=np.stack((p0,p-w+crease,p2,p+w+crease),axis=1)
    tint=colors*u(.834,1.191,(count,1))*np.clip(.918+.174*cloud[:,2:3]+.162*i,.784,1.29)
    # Fit the complete tree including every blade with no edge clipping.
    stem=np.asarray(trunk.v,np.float32)
    above=max(points[:,:,2].max(),stem[:,2].max())
    left=max(abs(points[:,:,0].min()),abs(stem[:,0].min()))
    right=max(points[:,:,0].max(),stem[:,0].max())
    sx=TILE*width*.5/max(left,right)
    sy=sz=TILE*(height-.012)/above
    offset=np.array([(idx%8-3.5)*TILE,0,(idx//8-2.+.012)*TILE])
    scale=np.array([sx,sy,sz])
    trunk.v=[tuple(v) for v in stem*scale+offset]
    trunk.bake()
    blades(name+' needles' if conifer else name+' leaves',points*scale+offset,tint)
    print(f'{idx:2} {name:20} scales {sx:.3f} {sz:.3f}, blades {count:6}',flush=True)
    return count

def bake(path,pixels):
    reset()
    count=sum(grow(i) for i in range(32))
    # The small self-light represents light transmitted from the far
    # side of a blade. The texture contains no directional sun beam.
    for key,fill in [('Blade',.276),('Bole',.193)]:
        mat=material(key)
        p=mat.node_tree.nodes.get('Principled BSDF')
        p.inputs['Roughness'].default_value=.94
        p.inputs['Specular IOR Level'].default_value=.107
        a=next(v for v in mat.node_tree.nodes if v.type=='VERTEX_COLOR')
        mat.node_tree.links.new(a.outputs['Color'],p.inputs['Emission Color'])
        p.inputs['Emission Strength'].default_value=fill
    sc=bpy.context.scene
    bpy.ops.object.camera_add(location=(0,-51,0),rotation=(pi/2,0,0))
    sc.camera=bpy.context.object;sc.camera.data.type='ORTHO';sc.camera.data.ortho_scale=TILE*8
    sc.cycles.samples=int(os.getenv('SG_CANOPY_SAMPLES','16'))
    sc.cycles.use_denoising=False;sc.cycles.max_bounces=2;sc.cycles.diffuse_bounces=1
    sc.render.threads_mode='FIXED';sc.render.threads=int(os.getenv('SG_ART_THREADS','3'))
    sc.render.resolution_x=pixels;sc.render.resolution_y=pixels//2
    sc.render.resolution_percentage=100
    sc.render.film_transparent=True;sc.render.image_settings.color_mode='RGBA'
    sc.world.color=(1.12,1.158,1.19)
    sc.view_settings.view_transform='Standard'
    sc.render.filepath=str(path.resolve())
    print(f'Blender canopy: {count:,} leaves, {pixels}x{pixels//2} px',flush=True)
    if os.getenv('SG_SAVE_TREES'):
        bpy.ops.wm.save_as_mainfile(filepath=str(Path(os.environ['SG_SAVE_TREES']).resolve()),compress=True,check_existing=False)
    bpy.ops.render.render(write_still=True)

if __name__=='__main__':
    bake(Path(sys.argv[1]) if len(sys.argv)>1 else ROOT/'Assets/Resources/Surface/CanopyGrove.png',
         int(sys.argv[2]) if len(sys.argv)>2 else 4096)

