"""Lighting, architectural materials and offline Cycles camera for Koyo Bay."""
from baybase import *
def paint(key):
    m=material(key)
    tree=m.node_tree
    nodes=tree.nodes
    s=nodes['Principled BSDF']
    link=tree.links.new
    def n(kind,x,y):
        a=nodes.new('ShaderNode'+kind);a.location=(x,y);return a
    vertex=next(v for v in nodes if v.type=='VERTEX_COLOR')
    vertex.location=(-820,440)
    vector=n('NewGeometry',-1340,-10).outputs['Position']
    def noise(scale,detail=4,rough=.53,y=-190):
        a=n('TexNoise',-1070,y)
        a.inputs['Scale'].default_value=scale
        a.inputs['Detail'].default_value=detail
        a.inputs['Roughness'].default_value=rough
        link(vector,a.inputs['Vector']);return a.outputs['Fac']
    def relief(v,strength,distance):
        a=n('Bump',-274,-462);a.inputs['Strength'].default_value=strength
        a.inputs['Distance'].default_value=distance;link(v,a.inputs['Height'])
        link(a.outputs[0],s.inputs['Normal'])
    def tint(f,k,l):
        node=n('MapRange',-812,110)
        node.inputs['From Min'].default_value=.17;node.inputs['From Max'].default_value=.84
        node.inputs['To Min'].default_value=k;node.inputs['To Max'].default_value=l
        link(f,node.inputs[0])
        a=n('MixRGB',-580,360);a.blend_type='MULTIPLY';a.inputs[0].default_value=1.
        link(vertex.outputs[0],a.inputs[1]);link(node.outputs[0],a.inputs[2])
        link(a.outputs[0],s.inputs['Base Color'])
    def colour_ramp(f,colours):
        r=n('ValToRGB',-658,215)
        els=r.color_ramp.elements
        els.remove(els[1])
        for j,(k,col) in enumerate(colours):
            e=els[0] if not j else els.new(k)
            e.position=k;e.color=tuple((c/255)**2.22 for c in rgba(col)[:3])+(1.,)
        link(f,r.inputs['Fac']);link(r.outputs[0],s.inputs['Base Color'])
    def prop(metal,rough):
        s.inputs['Metallic'].default_value=metal;s.inputs['Roughness'].default_value=rough
    if key=='Water':
        prop(.18,.154)
        colour_ramp(noise(.0062,5,.55),[(.13,0x064a65),(.43,0x07677c),(.66,0x148e97),(.81,0x45b9b4)])
        a=n('VectorMath',-1150,-490);a.operation='MULTIPLY';a.inputs[1].default_value=(1.33,3.8,1.)
        link(vector,a.inputs[0]);vector=a.outputs[0]
        relief(noise(.54,3,.48,-691),.32,.129)
        s.inputs['IOR'].default_value=1.33
        s.inputs['Coat Weight'].default_value=.36
        s.inputs['Coat Roughness'].default_value=.085
        link(s.inputs['Normal'].links[0].from_socket,s.inputs['Coat Normal'])
    elif key=='Cladding':
        prop(.56,.31);tint(noise(.45,2),.77,1.07)
    elif key=='Windows':
        prop(.58,.13)
        s.inputs['Coat Weight'].default_value=.41
    elif key=='Porcelain':
        prop(.12,.24)
        s.inputs['Coat Weight'].default_value=.34
    elif key=='Foliage':
        prop(0.,.89)
        f=noise(1.6,3,.58);tint(f,.35,1.24)
        relief(f,.42,.48)
        s.inputs['Specular IOR Level'].default_value=.21
        s.inputs['Subsurface Weight'].default_value=.0
    elif key=='Garden':
        prop(.01,.92)
        f=noise(.085,5,.61);tint(f,.4,1.15);relief(noise(.5,4,.57,-495),.32,.42)
    elif key=='Mountains':
        prop(0.,1.)
        f=noise(.007,6,.621)
        tint(f,.38,1.32);relief(noise(.022,5,.58,-492),.57,28.)
    elif key=='Paving':
        prop(.01,.84);tint(noise(.21,4),.719,1.028)
    elif key in ['Headlights','Signals','Backlit','Warm','Arc']:
        prop(.06,.19)
        link(vertex.outputs[0],s.inputs['Emission Color'])
        s.inputs['Emission Strength'].default_value=dict(Headlights=1.7,Signals=1.25,Backlit=.148,Warm=.073,Arc=.158)[key]
    elif key=='Cliffs':
        prop(0.,.94)
        f=noise(.28,6,.62);tint(f,.38,1.36);relief(f,.6,3)
    else:prop(.045,.48)

def setup(sunset=False):
    scene=bpy.context.scene
    world=scene.world;world.use_nodes=True
    bg=world.node_tree.nodes.get('Background')
    env=world.node_tree.nodes.new('ShaderNodeTexSky');env.sky_type='NISHITA';env.location=(-370,48)
    env.sun_disc=False
    env.sun_elevation=math.radians(7.4 if sunset else 32.)
    env.sun_rotation=math.radians(78.5);env.altitude=140;env.air_density=1.15
    env.dust_density=1.81 if sunset else 1.1
    bg.inputs[1].default_value=.158 if sunset else .067
    world.node_tree.links.new(env.outputs[0],bg.inputs[0])
    sun=bpy.data.lights.new('Pacific sun','SUN');sun.energy=2.4 if sunset else 6.73
    sun.color=(1,.49,.232) if sunset else (1.,.856,.699)
    sun.angle=.037 if not sunset else .026
    light=bpy.data.objects.new('Pacific sun',sun);collection('Rig').objects.link(light)
    light.rotation_euler=Vector((1.,-.34,-(.217 if sunset else .83))).to_track_quat('-Z','Y').to_euler()
    late='--gold' in sys.argv
    if late:
        env.sun_elevation=math.radians(18.7);env.sun_rotation=math.radians(45.9)
        env.dust_density=1.23;bg.inputs[1].default_value=.087
        sun.energy=6.4;sun.color=(1.,.73,.443)
        light.rotation_euler=Vector((1.07,-1.045,-.641)).to_track_quat('-Z','Y').to_euler()
    for m in ['Enamel','Windows','Cladding','Water','Paving','Foliage','Garden','Mountains',
              'Porcelain','Headlights','Signals','Warm','Backlit','Arc','Cliffs']:paint(m)
    world.mist_settings.use_mist=True
    world.mist_settings.start=435.;world.mist_settings.depth=7340 if not sunset else 4420.
    world.mist_settings.falloff='LINEAR'
    bpy.context.view_layer.use_pass_mist=True
    scene.use_nodes=True
    nodes=scene.node_tree.nodes;link=scene.node_tree.links.new
    nodes.clear()
    def n(kind,x,y):
        a=nodes.new('CompositorNode'+kind);a.location=(x,y);return a
    layers=n('RLayers',-666,329)
    mist=n('Math',-407,-45);mist.operation='POWER';mist.inputs[1].default_value=1.02
    link(layers.outputs['Mist'],mist.inputs[0])
    fade=n('Math',-190,-42);fade.operation='MULTIPLY';fade.inputs[1].default_value=.797
    link(mist.outputs[0],fade.inputs[0])
    compose=n('MixRGB',125,311)
    link(fade.outputs[0],compose.inputs[0])
    link(layers.outputs['Image'],compose.inputs[1])
    compose.inputs[2].default_value=(.877,.485,.39,1.) if sunset else (.395,.657,.941,1.)
    if late:
        compose.inputs[2].default_value=(.47,.613,.816,1.)
        world.mist_settings.depth=7050
        mist.inputs[1].default_value=.936
    dest=n('Composite',422,330);link(compose.outputs[0],dest.inputs[0])
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    scene.view_settings.exposure=.22 if not sunset else .91
    if late:scene.view_settings.exposure=.528
    configure_camera()

def render(target,width=1152,samples=6,device='CPU',save=False):
    t=time.monotonic()
    scene=bpy.context.scene
    scene.render.engine='CYCLES'
    if device=='METAL':
        prefs=bpy.context.preferences.addons['cycles'].preferences
        prefs.compute_device_type='METAL'
        prefs.refresh_devices()
        for a in prefs.devices:a.use=a.type=='METAL'
        scene.cycles.device='GPU'
    scene.render.threads_mode='FIXED';scene.render.threads=int(os.environ.get('SG_ART_THREADS','4'))
    scene.render.resolution_x=width;scene.render.resolution_y=round(width*9/16)
    scene.render.resolution_percentage=100
    scene.cycles.samples=samples
    scene.cycles.use_denoising=True
    scene.cycles.max_bounces=5 if samples>20 else 3
    scene.cycles.diffuse_bounces=2;scene.cycles.glossy_bounces=2;scene.cycles.transparent_max_bounces=2
    scene.cycles.sample_clamp_indirect=3
    scene.cycles.use_adaptive_sampling=samples>10
    scene.cycles.adaptive_threshold=.022 if samples>64 else .038
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGB'
    scene.render.filepath=str(target)
    export_depth='--depth' in sys.argv or save
    if export_depth:
        # Preserve first-hit distances separately from the beauty. A negative
        # signed distance is water. No resizing of the colour render at runtime.
        bpy.context.view_layer.use_pass_z=True
        bpy.context.view_layer.use_pass_material_index=True
        material('Water').pass_index=1
        tree=scene.node_tree
        layers=next(n for n in tree.nodes if n.type=='R_LAYERS')
        combine=tree.nodes.new('CompositorNodeCombRGBA')
        combine.location=(155,-239)
        tree.links.new(layers.outputs['Depth'],combine.inputs['R'])
        tree.links.new(layers.outputs['IndexMA'],combine.inputs['G'])
        folder=ROOT/'.work/Bay'
        folder.mkdir(exist_ok=True,parents=True)
        output=tree.nodes.new('CompositorNodeOutputFile')
        output.location=(492,-256);output.base_path=str(folder)
        output.format.file_format='OPEN_EXR';output.format.color_depth='32'
        output.file_slots[0].path='HarbourZ####'
        tree.links.new(combine.outputs[0],output.inputs[0])
    if save:bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'Koyo Bay.blend'),compress=True)
    print('Map camera •',width,samples,device,len(scene.objects),'objects',flush=True)
    bpy.ops.render.render(write_still=True)
    if export_depth:
        image=bpy.data.images.load(str(folder/'HarbourZ0001.exr'))
        image.colorspace_settings.name='Non-Color'
        w,h=image.size
        raw=np.zeros(w*h*4,'f');image.pixels.foreach_get(raw)
        raw=raw.reshape(h,w,4)
        signed=np.minimum(32000,raw[:,:,0])*np.where(raw[:,:,1]>.5,-1.,1.)
        print('Harbour distance',signed.shape,signed.min(),signed[h//2,w//2],signed.max(),np.mean(signed<0),flush=True)
        signed.astype('<f2').tofile(target.with_name('HarbourDepth.bytes'))
    print('Cycles •',round(time.monotonic()-t,1),'seconds',flush=True)

