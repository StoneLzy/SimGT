"""Material and movement assignments for the CC BY cars in Vehicles/Registry.
Do not synthesise body panels. Retain the original UVs, mirrors, badges, lamp
shapes, interior surfaces and wheel assemblies where they exist. All positions
below use the artist file after rotating the nose to Blender +Y.
"""
from dataclasses import dataclass
import paddock
@dataclass
class Fit:
    parts:dict
    cockpit:tuple   # column x, y, z / eye z / wheel radius / rake / eye-to-column
    kit:tuple       # distance from rear bumper, deck, sill height
    nose:float=0    # optional target front overhang from axle
    lift:tuple=()   # axis fraction (y,z) in source space, angle to close/open
    axis:int=-1
    donor:str=''    # source for missing cabin parts
    room:tuple=(1,1,1)
    cap:float=0     # roof reference in source units
    wide:float=0

def parts(**groups):
    d={}
    for k,items in groups.items():
        for label in items.split():
            if label in d:raise ValueError(label)
            d[label]=k.replace('_','@')
    return d

fits={
'Trueno':Fit(parts(
    Interior_='Seatbelt InteriorPlastic2 InteriorPlastic Interior',Hand_='SteeringWheel',
    Trim_='Trim2',Cluster_='LampCovers',Trim='TailightFrame Trim1',Metal='Reflector Trueno',
    Glass='Windows',Paint='Primary',Contrast='Secondary',SideMirror='Mirror',Decals_='LicensePlate',
    Disc_='Brake_Disc',Rubber_='TireMaterial',Rim_='RimMaterial',Caliper='BrakeCaliper'),
    (.362,.266,.788,1.055,.168,.319,.546),(.34,.818,.15),lift=(178.2,73.48,-63.6,63.6)),
'Roadster':Fit(parts(
    Paint='Material.002',Trim='Material.001 Material.005',Decals_='Material.012',
    Metal='Material.013',Glass='Material.010',Cover='Material.004',
    Low='Material.008',Cup='Material.009',Rim='Material.015',Rubber='Material.014',Disc='Material.017'),
    (-.395,.096,.759,.998,.161,.225,.502),(.307,.722,.14),lift=(190.5,93.6,0,36),
    room=(.94,.9,.91)),
'NSX':Fit(parts(
    Paint='Material.003',Glass='Material.004',Smoke='Material.005',Trim='Material.006 Material.010 Material.002 Material.013',
    Cluster_='Material.009',Low='Material.007',Cup='Material.008',Rubber_='Material.011',
    Disc='Material.018 Material.021',Rim='Material.023',SideMirror='Material.001',Metal='Material.017',
    Decals_='Material.016',Interior='Material.012',Indicator='Material.014 material_0'),
    (.334,.375,.683,.942,.167,.266,.526),(.314,.774,.129),lift=(1.923,.985,0,23.8),
    donor='Cabin',room=(1.035,.87,.87)),
'E36':Fit(parts(
    Low_='HeadLights',Cup='Light',Decals_='LicencePlate',SideMirror='Mirror',
    Rubber_='Tire.001',Rim='SeconadryColor.001 MainColor.001',Disc_='Textures.001',Cluster_='RearLights',
    Trim='Cover Plastic',Paint='CarPaint',Metal='Exhaust',Glass='Windows'),
    (-.325,.449,.853,1.092,.154,.219,.531),(.314,.855,.143),room=(1.012,1,1)),
'Kenmeri':Fit(parts(
    Rim_='Primary_Color',Rim='Secondary_Color',Rubber='Tire',Disc_='Brake',
    Paint='Paint',Trim_='Plastic',Metal='Chrome',Decals_='GT-R_Logo GasCap Stickers',Exhaust_='Exhaust',
    Interior='InsideMaterial',Cluster_='LampCover',Cup_='Lights',SideMirror='Mirror1',
    Glass='Windows'),
    (.346,.182,.789,1.089,.174,.337,.552),(.321,.831,.16),axis=1,donor='Cabin',room=(1,1,1.02)),
'Stingray':Fit(parts(
    Rim='material Lug_Nuts',Decals_='CorvetteWingEmblem License_Plate',Disc_='Brake_Disc',Rubber_='TireMaterial',
    Caliper='Brake_Caliper',Trim='Glossy_Plastic Plastic Mesh Exhaust_Housing LicensePlate_Frame',Seal='Rubber WindowBorder',
    Metal='Chrome Reflectors',SideMirror='Side_Mirrors',Back='Tail_Lights_White_Cover',Stop='Tail_Lights_Red_Cover',
    Position='Daylight_Cover',Strip='Spoiler_Light_Cover',Low='Main_Headlight_Lens',Indicator='Blinker_Glass_Cover',
    Reflector='Tail_Lights_Red_Cover_2 Side_Reflectors_Cover',Glass='Windows',Clear='Headlight_Cover',Metal_='Exhaust',
    Interior='Interior',Paint='Car_Paint Car_Paint_2',Bottom='Undercarriage'),
    (-.381,.041,.732,1.014,.17,.264,.528),(.329,.91,.123),donor='Cabin',room=(1.097,.962,.93))
}

def classify(name,o,m):
    if name in paddock.series:return paddock.classify(name,o,m)
    if name=='GRYaris':
        from grfour import classify as gr
        return gr(o,m)
    if name in ('Yaris','LC500'):
        from roadfleet import classify as series
        return series(name,o,m)
    if name=='Swift':return swift(o,m)
    if name=='LMP':
        if o.startswith('Cube.013'):return 'Steering','Hand'
        if o=='Cube.005_0':return 'Shell','Factory'
        if o.startswith('Cylinder.001_1'):return 'Shell','Cup'
        if o.startswith(('Cylinder.003_1','Cylinder.009_1','Cylinder.017_1','Cylinder.010_1','Cylinder.006_1','Cylinder.000_1')):return 'Wheels','Rim'
        if o.startswith('Cube.009_'):return 'Shell','Trim'
    if name=='Hybrid':
        if o=='Object_255':return 'Shell','Factory@'
        if o=='Object_263':return 'Shell','Strip'
    k=fits[name].parts.get(m)
    if k is None:return None,None
    family='Shell'
    if k.split('@')[0] in ('Rubber','Rim','Caliper','Disc'):family='Wheels'
    if k.startswith('Hand'):family='Steering'
    if name=='Savanna':
        if o=='Object_14':return 'Lift','Low'
        if o=='Object_13':return 'Lift','Paint'
        if o=='Object_15':return 'Lift','Trim'
        if o=='Object_16':return 'Lift','Cup'
        if o=='Object_17':return 'Lift','Cup'
    if name=='R8':
        if o.startswith(('break_lights','back_roof_lights')):return 'Shell','Strip'
        if o.startswith(('bottom_back_lights','back_bottom_light')):return 'Shell','Reflector'
    if name=='E30':
        if o.startswith('wheel_rb'):return 'Wheels','Rubber'
        if o.startswith('wipers'):return None,None
    if name=='Mustang':
        if o.startswith(('Torus.001_Interior','Cube.009_Interior')):return 'Steering','Hand'
        if o.startswith(('AxleRear','PetrolCap')):return 'Shell','Metal'
        if o.startswith('Wiper'):return None,None
    if name=='Trueno':
        if o.startswith('Headlights'):
            family='Lift'
            if m=='LampCovers':k='Low'
            if m=='Reflector':k='Cup'
    if name=='NSX':
        if o in ('Object_11','Object_12','Object_13','Object_14','Object_15'):family='Lift'
        if o=='Object_33':return None,None
    if name=='Roadster':
        if o.startswith('Cube.007'):family='Lift'
        if m=='Material.004':return None,None
    if name=='Stingray':
        if o.startswith('Rim '):family='Wheels'
        if m=='Interior':return None,None
    if name=='Cooper':
        code=int(o.split('_')[1].split('.')[0])
        if code in (142,144,146,147,149,151,153,154):return 'Wheels','Rim'
        if code==10:return 'Wheels','Disc'
        if k=='Low' and code!=21:return 'Shell','Cup'
        if code==68:return 'Steering','Metal'
    if name=='Corolla':
        if o.startswith('Object001_'):return 'Wheels','Rim'
        if o=='Plane009__0':return 'Shell','Trim'
        if o.startswith('Plane008_'):return 'Shell','Low@'
        if o.startswith('Object007_'):return 'Shell','Indicator'
        if k=='Low':return 'Shell','Clear'
        if 'seat' in o.lower() or 'interior' in o.lower():return None,None
    if name=='Quattro':
        if m in ('Chair','Inside_Metal'):return None,None
    if name=='Elise':
        layer=int(o.split('Layer')[1].split('_')[0])
        if layer in (2,16,17,18):
            return 'Wheels',{'CAR.black':'Rubber','CAR.logo':'Decals@'}.get(m,'Rim')
        if layer==12:return 'Steering','Hand' if m=='CAR.black' else 'Metal'
        if layer==11:return None,None # antenna
        if layer==5 and k=='Glass':return 'Shell','Trim'
        if layer==10 and k=='SideMirror':return 'Shell','Mirror'
    if name=='FordGT':
        if m=='steel' and int(o.split('_')[1])>=94:return 'Wheels','Rim'
        if o=='Object_45':return 'Shell','Bottom'
    if name=='Uno':
        if o.startswith('Plano.032_'):return 'Shell','Cluster'
        if o.startswith('Plano.036_'):return 'Shell','Cup'
    if name=='Abarth':
        if o.startswith('Tergicristalli_Anteriori'):return None,None
        if o.startswith('Specchietti_Chrome'):return 'Shell','SideMirror'
    if name=='Abarth' and m=='Glass' and o.startswith('Fari_Anteriori'):return 'Shell','Cup'
    if name=='City':
        if o.startswith('CristalRetrovisorCentral'):return 'Shell','Mirror'
        if m=='CenterBigScreen':return None,None
        if o.startswith('Plane.040_'):return 'Shell','Telemetry'
        if o.startswith('Plane.024_'):return 'Shell','Dials@'
        if o.startswith(('Llanta','TaponLlanta','TornillosLlanta','HondaLogosRuedas')):return 'Wheels','Rim'
        if o.startswith('HondaLogoVolante'):return 'Steering','Metal'
        if o.startswith('Chassis_Techo'):return 'Shell','DarkRoof'
        if o.startswith(('Intermitentes','BolaIntermitentes')):return 'Shell','Interior'
        if m=='Cristal' and not o.startswith(('CristalLateral','FrontWindshield')):return 'Shell','Clear'
    if name=='LeMans':
        if o.startswith('Wheel') and m=='Texture':return 'Wheels','Rubber@'
        if o.startswith('Spoiler'):return 'Shell','Factory@'
        if o.startswith('Phares'):return 'Shell','Low'
    return family,k


fits.update({
'Cooper':Fit(parts(
    Caliper='brake-caliper-paint',Disc='Brake_Disc',
    Metal='MetalStainlessSteelBrushedElongated005_2K MetalStainlessSteelBrushedElongated005_2K.002 MetalStainlessSteelBrushedElongated005_2K.001 Metal_-_Chrome Metal_-_Chrome_-_Rough_0.2 Metal_-_Chrome_-_Dark Alu_ext Alu_int',
    Low='Glass_-_Clear_-_Ridged_-_UV',Indicator='Glass_-_Orange_-_Bump',Cup='Glass_-_Clear_-_Ridged_-_Auxiliar_light',
    Interior='Internals Leather_BK_glossy-black Leather_BK_glossy Headlining Plastic_gauge_bck',
    Paint='Car_Paint_-_All_Colors',Roof='roof-paint',Hand_='WoodFineDark004_2K',SideMirror='Mirror',
    Cluster='Glass_-_Red_-_Ridged',Reflector='Glass_-_Red_-_Rough_0.4',
    Trim='black-diffuse Plastic_ext_matt Plastic_ext_gloss',Rubber='tire-low-texture',Glass='Glass_ext'),
    (.316,.38,.813,1.078,.17,.751,.529),(.227,.867,.123)),
'Corolla':Fit(parts(
    Paint='Material_83',Trim='Acrylic_Opaque_Black',Low='Glass_Clear',Metal='Aluminium_Brushed_Distorted',
    Indicator='Material_57',Rubber='Plane007__0',SideMirror='Material_55',
    Glass='Material_53',Cluster_='Material_54',Seal='Material_56'),
    (.336,.291,.79,1.089,.169,.395,.548),(.326,.792,.151),axis=1,donor='Cabin',room=(.972,.962,.988)),
'Quattro':Fit(parts(
    Glass='Glass',Interior='Chair Inside_Metal',Trim='lambert1 Plastic BlackPaint',
    Back='lambert5',Indicator='Orange',Low='lambert4',Decals_='AudiLogo',Cluster='material',
    Metal='Exhaust SilverPaint',Reflector='RedPaint',Wrap_='Metal',Rubber_='Rubber',Rim_='Rims',Bottom='Under'),
    (-.338,.273,.79,1.061,.16,.298,.551),(.336,.811,.155),donor='Cabin',room=(1,.927,.978)),
'Elise':Fit(parts(
    Trim='CAR.black',Strip='CAR.feu',Paint='CAR.carros',Interior='CAR.gris',
    Metal='CAR.chrome',Decals_='CAR.logo CAR.ecusson CAR.plaque',
    Glass='CAR.verre',Indicator='CAR.feu-2 CAR.lamp-arr-orange',Back='CAR.lamp-arr-bas',
    Stop='CAR.lamp-arr-rouge',Cup='CAR.lamp-avant-bas CAR.lamp-avant-milieu',
    Low='CAR.lamp-avant-haut',SideMirror='CAR.mirroir'),
    (-.282,.428,.666,.907,.142,.284,.493),(.308,.756,.121),axis=1),
'FordGT':Fit(parts(
    Paint='car_body',Low='Material.003',Cluster='Material.002',Glass='glass',
    Clear='glass.001',Metal='steel steel.001',Interior='material_0',Trim='Material Material.001',
    SideMirror='mirror',Rubber='tires'),
    (.455,.355,.6,.826,.152,.482,.483),(.375,.714,.113)),
'LeMans':Fit(parts(
    Wrap_='Texture',Disc='Disque_de_Frein'),
    (.164,.706,.492,.674,.124,.254,.46),(.375,.845,.079),donor='Cabin',room=(.494,.83,.71))
})


fits.update({
'Fit':Fit(parts(Wrap_='material'),(-.355,.548,.846,1.133,.181,.419,.563),(.27,1.225,.173),axis=1),
'Golf':Fit(parts(Paint='phong4SG',Glass='phong1SG',Metal='initialShadingGroup',Trim='lambert2SG lambert4SG lambert5SG',
    Low='phongE1SG',Cluster='phong5SG',Indicator='phong6SG',Back='phong7SG',Rubber='diskphongE1SG',
    Rim='diskphong1SG diskstandardSurface1SG diskstandardSurface2SG'),
    (-.341,.361,.816,1.082,.176,.34,.564),(.32,1.161,.135),donor='Cabin',room=(.983,.97,1)),
'Uno':Fit(parts(Wrap_='Material.004',Low='Material.002',Glass='Material.006',Rubber_='Wheel'),
    (-.312,.42,.847,1.121,.171,.424,.54),(.215,1.25,.17),donor='Cabin',room=(.923,.939,.969)),
'Swift':Fit({},(-.322,.341,.96,1.191,.166,.42,.534),(.306,1.252,.164)),
'Abarth':Fit(parts(Wrap_='Car_Paint',Metal='Chrome Logo500_Back',Decals_='Abarth_Logo',
    Trim='Black_plastic Black_Diffuse',Glass='Glass_Windscreen',Low='Glass',
    ClearRed='Glass_Red',Cluster='Red_Chrome',Cup='Satin_Metal',Interior='Seat',
    Rim='Rims_Secondary Rims_Main LockNut Cerchi_Main_CapNut',Rubber='Tyre',Disc='Brakedisc'),
    (-.343,.394,1.0,1.206,.134,.414,.528),(.239,1.311,.13),donor='Fascia',room=(.953,1.207,1)),
'City':Fit(parts(Paint='CarPaintWhite',Rubber_='Pneumatic',Metal='FullChrome Chrome15 WhiteMetalShiny',
    Contrast='CarPaintBlack BlackPlasticShiny',Glass='Cristal CristalTintado',Cup='ChromedReflectors',
    Trim='Plastic25 CameraPlasticMaterial1 CameraPlasticMaterial2 CameraLens_BlackShiny Rubber BlackNoSplecular',
    Seal='WindowsBlackSticker',Clear='HeadLampGlasses RearLampGlasses CamerasCristal',
    Cluster='LedRearLight',Low='LedFrontLight',Bottom='CarUnderBlack',Decals_='Matricula',
    Reflector='BackRedReflectors',Mirror='RetroGlass',SideMirror='RetroScreens',
    Interior_='WhiteClothCouches GrayClothCouches InteriorWood Buttons-Detailtext RoofCloth ScreenTexture',
    Interior='Plastic45 Sews DashPatternPlastic SpeakerRack SeatBelt InteriorFloor Pedales CenterBigScreen',
    Decals='BlueDetailLogos WhitePlastic RoofLights',Hand_='SteeringWheel'),
    (-.334,.323,.985,1.203,.171,.374,.552),(.35,1.284,.121),axis=-2)
})
def swift(o,m):
    if not o.startswith('Mesh'):return None,None
    index=int(o.split('_')[0][4:])
    if 'PARTS_WIPER' in m:return None,None
    if index in (153,155,156):return 'Wheels','Rubber'
    if index in (3,4,8):return 'Wheels','Disc'
    if index in (5,6,7,9):return 'Wheels','Rim'
    if index in (84,86,90,111,113,114,138,139,145):return 'Steering','Hand'
    if m.endswith('Interior'):return 'Shell','Interior'
    for material,part in [('Pearl_Ablaze_Red','Paint'),('PARTS_MIRROR','SideMirror'),('PARTS_GLASS','Glass'),
        ('LIGHTS_HEADLIGHT_GLASS','Clear'),('READ_GLASS','ClearRed'),('LIGHTS_TAILLIGHT_READGLASS','Cluster'),
        ('TAILLIGHT_WHITE','Back'),('HEADLIGHT_HALOGEN','Low'),('HEADLIGHT_LED','Position'),
        ('ORRANGE','Indicator'),('BREAKLIGHT','Strip'),('REFLECTORS','Reflector'),('CHROME','Metal'),
        ('License_Plate','Decals@')]:
        if material in m:return 'Shell',part
    return 'Shell','Trim'

fits.update({
'Hako':Fit(parts(
    Paint='Body',Metal_='Bumper',Trim_='Parts',Interior_='Doors Rear_Seat Floor_Fire Seats Roll_Cage material Body_Inside Interior_Parts Dash',
    Hand_='Steering_Wheels',Rubber_='Wheels',Metal='Coilover'),
    (.370,.337,.733,1.019,.166,.371,.522),(.37,.797,.131),axis=-1),
'MR2':Fit(parts(
    Paint='body_paint',Glass='Material.001',Trim='Material.003 Material.015',Metal='Material.006 Material.010 Material.012',
    Cluster='Material.007',Low='Material.004',SideMirror='Material.018',Decals_='Material.017',Rim='Material.005 Material.014',
    Rubber_='Material.016',Disc='Material.019',Hand='Material.002'),
    (.339,.101,.762,.955,.168,.312,.489),(.225,.846,.151),axis=-2,lift=(1.043,.449,0,34.5),donor='Fascia',room=(.991,1.16,.935)),
'E30':Fit(parts(
    Trim='rubber black_plastic glass_window_trim door_handle metal_black',Paint='body',SideMirror='mirror',
    Rim='wheel_rim',Disc='wheel_brake_disc',Metal='metal_gray chrome exhaust',Bottom='bottom',Interior='heater interior dashbard',
    Glass='glass_window_back glass_window',Cup='light_inner',Clear='glass_light_number emission_number',
    Decals_='number_plate bmw_logo',Back='glass_light_back',Cluster='red_light_glass emission_back',
    Indicator='orange_glass_light_back orange_glass_light_front',Low='glass_light',Caliper='wheel_caliper',
    Trim_='red_plastic blue_plastic cyan_plastic'),
    (-.372,.375,.814,1.051,.157,.334,.506),(.27,.866,.111)),
'Mustang':Fit(parts(
    Glass='Glass',Interior='Interior',Disc='BrakeDiscInner BrakeDisc',Metal='Chrome ChromeFlat Material Material.001 Material.002',
    Trim='Rubber NumberPlate BlackPolished Material.005 Material.004',SideMirror='Mirror',Clear='GlassYellow GlassBlue',
    Low='GlassHeadlight Emissive01',Cluster='TailLightInsideDark TailLightInside Glass_TailLight EmissiveRed',
    Rubber='Tread SideWall',Rim='Wheel',Caliper_='BrakeCaliber',Paint='Paint',Trim_='Mesh'),
    (-.353,.088,.855,1.084,.149,.43,.512),(.298,.843,.155)),
'R8':Fit(parts(
    Glass='glass',Trim='rubber Material.008 Material.011',Paint='material',Rubber_='Material.002',Rim='tyre_rin tyre_rin_bolts',
    Metal='Material.007 Material.012',Decals_='license_plate',SideMirror='mirror',Cup='Material.005 Material.004',Position='Material.009',
    Low='Material.003 glass_lights',Cluster='backlight back_lights.001 BACK_LIGHTS_BACK back_lights back_lights.002 backlight.002 backlight.001',
    Clear='Material.001'),
    (-.402,.518,.739,.943,.161,.36,.492),(.332,.83,.124),donor='GT',room=(.91,1.11,1.079)),
'SVJ':Fit(parts(
    Paint='CARROSSERIE',Carbon_='CARBONE',Trim='MetalDark ExteriorDetailTex Material.001 Material.002 Material.003',
    Metal='Chrome MetalExhaustTextured MetalGoldenLogo Aluminum',Clear='GlassLights',Bottom='Undercarriage',
    Cup='intPlasticDkPlain intAlcantara',Interior='intTexButtonsGlossy',Glass='GLASS',Low='HdLightsLens',
    Position='LightEmissiveWhite',Rim='WheelMetalBlack',Rubber='WheelTireBump',Disc='Material.006 Material.005',
    Caliper='Material.004 MetalRedEngine material_0',Cluster='GlassRedLights GLS_MR',Indicator='GlassOrangeLights',Back='GlassWhite'),
    (-.435,.574,.634,.828,.153,.38,.459),(.413,.822,.105),donor='GT',room=(.98,1.199,1.017))
})


# Endurance cars. Exterior meshes from the artists, not generated shells.
fits.update({
'LMP':Fit(parts(
    Paint='Material.001',Trim='Material Material.007',Signal='Material.002',Interior='Material.013 Material.014',
    Clear='Material.003',Low='Material.004 Material.006',Rim='Material.005',SideMirror='Material.008',
    Rubber='Material.010',Disc='Material.011',Cluster='Material.012',Metal='Material.015'),
    (-.212,.508,.618,.806,.111,.108,.428),(.196,.899,.073),cap=.73628),
'GT1':Fit(parts(
    Wrap_='Exterior',Glass='Glass',Clear='Traslucent',Interior_='Interior'),
    (.317,.653,.655,.831,.139,.26,.469),(.261,.907,.069),nose=1.165),
'LMS':Fit(parts(
    Wrap_='car_livery',Trim='black lambert1',Carbon='carbon',Signal='tow_hook',Glass='windows',SideMirror='phong1',
    Cluster='red_lights',Low='front_light',Clear='glass',Caliper='brakes',Rim='rims',Rubber='tyres',Disc='brake_discs'),
    (-.376,.537,.708,.916,.15,.246,.46),(.204,.94,.094),axis=-2,donor='Racing',room=(1.133,1.035,1.063)),
'Hybrid':Fit(parts(
    Wrap_='Front Rear Body Cockpit_IMPROVED',Carbon_='carbonFiber',Trim='black2 big_Antenna Black3matte_ish Black1',
    Metal='exhaust Shiny_Metal',Disc_='Brake_Disc',Caliper_='MetalSpottyDiscoloration001_3K',
    Paint='Glossy_Top White_2 material_0',Roof='Glossy_White',Glass='Cockpit_Glass',Clear='Glass',Trim_='grill',
    Rim='Wheel_Material Lug_Nut material_55',Rubber_='Tire',Low='Headlights Photon',Signal='FULL_RED',Cluster='Rear_Lights',
    Decals_='material_40',Badges_='adidas-9 chopard.Black dhl-logo dmg-mori-2_White dmg-mori-2.001 HYBRID-removebg-preview michelin-6-removebg-preview-removebg-preview p1_1 material_43 porsche-6-removebg-preview porsche-removebg-preview Porsche_Letters-removebg-preview wec-world-endurance-championship Porsche_Letters-removebg-preview_1'),
    (.218,.712,.549,.711,.123,.25,.437),(.23,.928,.058),donor='Racing',room=(.712,.83,.872))
})


fits['EcoGT']=Fit(parts(Palette='Scene_-_Root'),(-.386,.501,.647,.871,.144,.213,.464),(.215,.89,.079),
    donor='Racing',room=(1.108,.963,.967))

# The C4S and Type 1 are single-atlas exports. Resolve their shared
# materials by surface connectivity in roadparts before re-rigging.
fits.update({
    'Carrera':Fit(parts(BodyMap_='Porsche_911_C4S_2020_Aerokit glass'),
        (-.396,.469,.799,1.061,.174,.492,.552),(.285,.889,.119),nose=.99),
    'Savanna':Fit(parts(Paint='Material',Glass='Material.002',Trim='Material.004 Material.001',
        Cluster='Material.015',Decals='Material.011',Clear='Material.012',Metal='Material.021',
        Rim='Material.005',Rubber='Material.006',Low='Material.013',Cup='Material.014'),
        (.347,.263,.758,1.02,.162,.304,.531),(.315,.848,.136),
        lift=(1.668,1.738,0,44.6),donor='Cabin',room=(1.0,1.03,.978)),
    'Bug':Fit(parts(BodyMap='Beetle_Mat'),
        (-.328,.213,.853,1.173,.184,.374,.536),(.323,.827,.198),donor='Cabin',room=(.875,1.01,1.072))
})

# Preserve the source interiors and steering handedness. The exterior-only
# SXE10 requires the separately credited donor cabin and instruments.
fits.update({
    'Yaris':Fit({},(.33932,.43609,.92384,1.164,.182,.429,.562),(.274,1.026,.180),axis=-1),
    'Supra':Fit({},(-.36328,.13788,.79710,1.039,.171,.255,.555),(.345,.903,.116),axis=-1,nose=.9583),
    'Altezza':Fit({},(.35091,.2671,.88828,1.133,.163,.376,.543),(.273,1.001,.157),nose=.74844),
    'AMGGT':Fit({},(-.4255,-.11945,.766,1.021,.181,.287,.530),(.301,.885,.125),axis=-1,nose=.9036),
    'LC500':Fit({},(-.30703,.33046,.77664,1.025,.181,.253,.553),(.37,.887,.139),axis=-1,cap=412.8382),
    'GRYaris':Fit({},(.33503,.43821,.95496,1.161,.155,.283,.548),(.255,1.261,.165),
        axis=-2,cap=15.110),
})

# Local-only, SHA-256 pinned sources. Display names follow physical geometry.
fits.update({
    'MustangGT3':Fit({},(-.315,.018,.752,.967,.151,.25,.507),(.315,1.17,.093),axis=-1),
    'M4GT3':Fit({},(-.310,-.073,.764,.965,.151,.157,.533),(.318,1.15,.083),axis=-1,cap=1.307),
    'MaseratiGT3':Fit({},(-.319,.313,.738,.891,.145,.22,.502),(.322,1.15,.097),axis=-1),
})

# Local-only, SHA-256 pinned sources. Display names follow physical geometry.
fits.update({
    'AMGGT3':Fit({},(-.403,-.198,.751,.966,.145,.186,.503),(.304,1.121,.084),axis=-1,cap=1.202),
    'SupraGT300':Fit({},(.391,-.008,.637,.858,.154,.171,.501),(.255,1.033,.063),axis=-1,cap=1.207),
    'CorvetteGT3':Fit({},(-.327,.273,.681,.909,.161,.225,.515),(.254,1.064,.057),axis=-1,cap=1.153,wide=2.047),
    'FerrariGT3':Fit({},(-.317,.455,.676,.890,.154,.145,.492),(.288,1.115,.074),axis=1,cap=1.158,wide=2.055),
})

# Local-only, SHA-256 pinned sources. Display names follow physical geometry.
fits.update({
    'GT3RS':Fit({},(-.34,.230,.796,1.046,.179,.274,.558),(.208,1.197,.111),axis=1,cap=1.357,wide=1.990),
    'M3Comp':Fit({},(-.361,.280,.846,1.117,.176,.245,.551),(.348,1.056,.119),axis=1,cap=.956,wide=1.835),
})

fits.update({
    'SLS':Fit({},(-.42934,-.1594,.76074,1.012,.1655,.3071,.535),(.356,.837,.171),axis=-1,nose=.935116),
    'AMGGT16':Fit({},(-.4255,-.11945,.766,1.021,.181,.287,.530),(.316,.873,.158),axis=-1,nose=.887588),
})

fits.update({
    'GRSupra':Fit({},(.3763,-.0019,.8164,1.019,.155,.292,.5121),(.277,.985,.145),axis=-1,nose=.956),
})

fits.update({
    'Evo3':Fit({},(.313,.366,.813,1.094,.18,.327,.587),(.295,.972,.153),nose=.846),
    'Evo9':Fit({},(.387,.392,.860,1.111,.177,.31,.565),(.301,1.005,.163),nose=.916),
    'EvoX':Fit({},(.349,.380,.895,1.132,.174,.304,.566),(.287,1.077,.149),nose=.946),
    'Evo9Wide':Fit({},(.373,.427,.758,1.017,.171,.304,.564),(.251,.953,.103),nose=1.017),
})
fits.update({
    'Mazda787B':Fit({},(0.158633, 0.63557, 0.552796, 0.792, 0.143, 0.177, 0.47),(0.295, 0.83, 0.069),axis=-1,nose=0.96),
    'Ferrari499P':Fit({},(-0.145578, 0.67211, 0.534985, 0.734, 0.109, 0.005, 0.471),(0.176, 0.91, 0.073),axis=-1,nose=0.972),
    'Porsche963':Fit({},(-0.165329, 0.787251, 0.568331, 0.754, 0.116, 0.011, 0.456),(0.169, 0.9, 0.071),axis=-1,nose=1.115),
    'Z432':Fit({},(.364,-.094,.769,1.025,.18,.298,.500),(.218,.849,.161),nose=.891),
    'Z240':Fit({},(.401,-.046,.717,.984,.184,.427,.495),(.220,.823,.123),nose=.909),
    'AZ1':Fit({},(.2514,.3365,.6423,.893,.130,.256,.470),(.227,.807,.139),nose=.568),
    'Prius':Fit({},(-.353,.440,.925,1.177,.177,.480,.570),(.254,1.153,.149),nose=.916),
})
