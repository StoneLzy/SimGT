"""Component assignments for the owner's local, hash-verified GLBs only.

Source page and embedded notices in Vehicles/Credits.json. These derivatives
remain CC BY-NC-SA 4.0 for local use. Upstream provenance not established.
The visible car comes from the supplied geometry, including the steering
hardware, switchgear, quick releases, centre locks, light units and wings.
"""
import numpy as np

# A trailing @ preserves the source texture stream without re-atlasing it.
# Untextured interior fittings share one batch with per-vertex tints.
surfaces={
    'MustangGT3':{
        'Wheels Rubber@':'MI_Tyre_Flex_Dry_L',
        'Wheels Rim@':'EXT_RIM',
        'Wheels Disc@':'EXT_Disc',
        'Wheels Caliper':'EXT_Caliper',
        '-':'EXT_RIM_BLUR INT_GLASS LED_SAS SASPIT',
        'Exhaust@':'ESCAPAMENTO_GOLD ESCAPAMENTO_CHROME',
        'Glass':'EXT_GLASS',
        'Wrap@':'EXT_Carpaint_Inst',
        'SideMirror':'AR3DMat_Procedural_Realistic_Mirror MIRROR',
        'Trim@':'EXT_Mechanics PLASTIC_BODY EXT_ASSOALHO EXT_Banner RADIADOR',
        'Interior@':'INT_ELECTRONICS INT_DECALS BELT_Schroth INT_NET INT_ALCANTARA',
        'Badges@':'EXT_Decals EXT_Grid',
        'Interior':'INT_Carbon INT_Occlusion_Inst INT_CAB_PLASTIC INT_METALS AUX_LIGHT Light_grey_metallic_plastic Realistic_Carbon_Fiber INT_ELETRONICS_PLASTIC INT_FOAM INT_LED INT_MANGUEIRAS_BLACK INT_MANGUEIRA_METAL Grey_painted_metal INT_WELDING LUMIRANK Screen INT_Racelogic LED_GREEN LED_YELLOW LED_RED SAS_INFO INT_SAS DISPLAY_SAS',
        'Telemetry':'DISPLAY',
        'Steering Hand@':'INT_Steer STEER_BORRACHA',
        'Clear@':'EXT_LIGHTS_GLASS_FRONT EXT_LIGHTS_GLASS_REAR',
        'Low@':'EXT_Emissive_Light_Front',
        'Cluster@':'EXT_Emissive_Light_Rear',
        'Indicator':'LIGHTS_SETA_EMESSIVI',
    },
    'M4GT3':{
        '-':'NUMBERPLATE_2018_EMISSIVE_PRO RACE_LOGIC INT_Windows INT_Windshield TRANSPARENTE',
        'Steering Hand@':'BTN_STTER INT_Steer LED_STEER_0 INT_Steer_Carbon_Forged',
        'Wheels Rubber@':'EXT_Tyre',
        'Wheels Rim':'EXT_RIM',
        'Wheels Disc@':'EXT_Disc',
        'Interior':'INT_Occlusion_Inst INT_Dash_Alcantra LED_RPM carbon INT_Carbon INT_Eletronics_2 INT_Details_2 INT_Cage INT_LED INT_Glass LUMI AUX_LIGHT INT_Carbon_Kevlar INT_Banner INT_Seat plastics INT_ELECTRONICS_2 INT_Alcantra',
        'Interior@':'INT_DECALS BELT_Schroth INT_NET INT_ELECTRONICS',
        'Trim@':'EXT_Mechanics EXT_Radiator EXT_Banner',
        'SideMirror':'MIRROR',
        'Glass':'EXT_Windows',
        'Wrap@':'EXT_Carpaint_Inst',
        'Cluster@':'refractrear',
        'Telemetry':'DISPLAY',
        'Badges@':'EXT_Decals FUEL_LCD EXT_Grid',
        'Clear':'EXT_Glass_Emissive_Rear EXT_Glass_Emissive_Front refractrear.002',
        'Low@':'EXT_Emissive_Light_Front',
        'Exhaust':'EXT_EXAUTOR',
        'Strip':'EXT_Emissive_Light_Rear',
        'Cup':'refractrear.001 EXT_CHROME_LIGHTS',
    },
    'MaseratiGT3':{
        'Paint':'EXT_Carpaint_Inst',
        'Wheels Rubber@':'MI_Tyre_Flex_Dry_R',
        'Wheels Rim@':'EXT_RIM',
        'Wheels Disc@':'EXT_Disc',
        'Wheels Caliper':'EXT_Caliper',
        'Badges@':'EXT_Decals EXT_Grid',
        'Interior@':'BELT_SABELT_3 INT_NET INT_FABRIC INT_ELECTRONICS INT_DECALS',
        'Interior':'INT_Occlusion_Inst LIMIRANK INT_LED INT_Carbon_3 INT_WELDING INT_Racelogic INT_SAS INT_MANGUEIRAS INT_PLASTIC SAS_DISPLAY RACELOGIC_DISPLAY LEDGREEN LEDYELLOW LEDORANGE LEDRED RPMBAR SPARCO_ESPUMAS',
        'Steering Hand@':'INT_Steer_Carbon INT_Steer',
        '-':'TRANSPARENTE',
        'Telemetry':'DISPLAY',
        'SideMirror':'MIRROR',
        'Trim@':'EXT_Mechanics baked_EXT_Mechanics EXT_Banner RADIADOR ENGINE_V0 PLASTIC_LIGHTS',
        'Glass':'EXT_Windows',
        'Cluster@':'EXT_Emissive_Light_Rear',
        'Low@':'EXT_Emissive_Light_Front',
        'Clear':'EXT_Glass_Emissive_Rear',
        'Signal':'EXT_Belt',
        'Exhaust':'ESCAPAMENTO',
        'Contrast':'AUX_LIGHT',
    },
    'AMGGT3':{
        'Wrap@':'Radiators_0',
        'Trim@':'Radiators_1 Radiators_5',
        'Trim':'Radiators Radiators_10 Radiators_11 Radiators_15 Radiators_16 Radiators_17 Radiators_18 Radiators_19 Radiators_47',
        'Exhaust':'Radiators_9',
        'Badges@':'Radiators_3',
        'Cup@':'Radiators_4',
        'Clear':'Radiators_6 Radiators_7 Radiators_12',
        'Cup':'Radiators_13',
        'Glass':'Radiators_8',
        'Wheels Caliper':'Radiators_14',
        'Wheels Rubber@':'Radiators_44',
        'Wheels Rim':'Radiators_45',
        'Wheels Disc@':'Radiators_46',
        'Interior@':'Radiators_20 Radiators_21 Radiators_35 Radiators_36 Radiators_37 Radiators_41',
        'Interior':'Radiators_33 Radiators_34',
        'Telemetry':'Radiators_22',
        'Steering Hand@':'Radiators_43',
        'SideMirror':'Radiators_42',
        '-':'Radiators_2 Radiators_23 Radiators_24 Radiators_25 Radiators_26 Radiators_27 Radiators_28 Radiators_29 Radiators_30 Radiators_31 Radiators_32 Radiators_38 Radiators_39 Radiators_40',
    },
    'SupraGT300':{
        'Wrap@':'01_-_Default',
        'Trim@':'05_-_Default 04_-_Default 03_-_Default 08_-_Default',
        'Glass':'windows_int',
        'Clear':'06_-_Default',
        'Wheels Rim@':'rims_chromes',
        'Wheels Rubber@':'19_-_Default',
        'Wheels Disc@':'20_-_Default',
        'Interior@':'11_-_Default 09_-_Default 10_-_Default INT_DETAILS_PLASTIC_NM.001 INT_LED.001',
        'Telemetry':'INT_LCD.001',
        'SideMirror':'material_0',
    },
    'CorvetteGT3':{
        'Wrap@':'BODY',
        'Wheels Rim@':'WHEELFRONT WHEELREAR',
        'Wheels Rubber@':'TIRE',
        'Interior@':'COCKPIT INTERIOR',
        'Glass@':'GLASS',
        'Trim':'CHASSIS',
    },
    'FerrariGT3':{
        'Wrap@':'mat_220',
        'Glass':'Window',
        'Wheels Rim':'mat_75',
        'Wheels Rubber@':'mat_235',
        'Wheels Disc@':'mat_232',
        'Trim@':'mat_236 mat_219 mat_218 mat_262',
        'Interior@':'mat_45 mat_46 mat_47 mat_214 mat_223 mat_224',
        'Interior':'Light_grey_metallic_plastic Plastic_grey_material mat_221 mat_226 mat_227',
        'Steering Hand@':'mat_225',
        'Badges@':'mat_37 mat_73',
        'Cluster@':'mat_50',
        'Cup@':'mat_217',
        'SideMirror':'mat_228',
        'Trim':'mat_263',
        # Remove posed driver, duplicated blur planes and one-sided
        # artificial bloom cards. Keep original sockets and LED boards.
        '-':'mat_36 mat_57 mat_74 mat_211 mat_215 mat_216 mat_265 AR3DMat_PBR_Light_Cool_White',
    },
    'GT3RS':{
        'Exhaust':'Material.038_0',
        'Paint':'Material.043',
        'Signal':'Material.049',
        'Carbon':'Material.038_1',
        'Trim':'Material.038_2 Material.038_3 Material.023 Material.038_8 Material.038_9 Material.038_10 Material.013 Material.038_38 Material.038_40 Material.038_43 Material.038_44 Material.038_46 Material.038_50 Material.038_51 Material.038_55 Material.038',
        '-':'Material.038_63 material Material.038_27 Material.038_31 Material.038_32 Material.038_34 Material.038_35 Material.038_47 Material.038_53',
        'Interior':'Material.038_4 Material.038_11 Material.038_14 Material.038_16 Material.038_17 Material.038_19 Material.038_20 Material.038_22 Material.038_23 Material.038_25 Material.038_36 Material.038_39 orangetrans90_percent2_0 Material.038_41 Material.038_42 Material.038_57',
        'Interior@':'Material.038_5 Material.038_12 Material.038_13 Material.038_18 Material.038_21 Material.038_24 Material.038_26 Material.038_28 Material.038_29 Material.038_30',
        'Badges@':'Material.038_6 Material.038_65',
        'Badges':'Material.038_7',
        'Cluster':'orangetrans90_percent2 Material.038_56',
        'Clear':'Material.038_15 Material.038_48 Material.038_49',
        'Telemetry':'Material.038_33',
        'SideMirror':'Material.038_37',
        'Metal':'Material.035',
        'Cup':'orangetrans90_percent2_1',
        'Wheels Caliper':'Material.038_45 Material.038_52',
        'Indicator':'orangetrans90_percent2_2',
        'Back':'Material.038_54 orangetrans90_percent2_3',
        'Glass':'Material.038_64',
        'Wheels Rim':'Material.058 Material.038_59 Material.038_60 Material.038_61',
        'Wheels Rubber':'Material.038_58',
        'Wheels Disc@':'Material.038_62',
    },
    'M3Comp':{
        'Carbon':'3erg20_stitch_WHEEL.001 3erg20_stitch_WHEEL.001_0 3erg20_stitch_WHEEL.001_13 Material.001',
        'Trim':'3erg20_stitch_WHEEL.001_1 3erg20_screen2.001 3erg20_screen2.001_0 3erg20_stitch_WHEEL.001_7 3erg20_stitch_WHEEL.001_8 3erg20_stitch_WHEEL.001_9 3erg20_stitch_WHEEL.001_10 3erg20_stitch_WHEEL.001_11 3erg20_stitch_WHEEL.001_12 3erg20_stitch_WHEEL.001_29 3erg20_stitch_WHEEL.001_30 3erg20_stitch_WHEEL.001_33 3erg20_stitch_WHEEL.001_34 Material.061 Material.002 Material.067 Material.048 Material.049',
        'Interior':'3erg20_stitch_WHEEL.001_2 3erg20_stitch_WHEEL.001_3 3erg20_stitch_WHEEL.001_4 3erg20_stitch_WHEEL.001_5 Material.056 3erg20_stitch_WHEEL.001_14 Material.052 3erg20_stitch_WHEEL.001_15 Material.057 3erg20_stitch_WHEEL.001_23 3erg20_screen2.001_4 3erg20_screen2.001_8 3erg20_stitch_WHEEL.001_28 3erg20_stitch_WHEEL.001_31 Material.063 Material.064 3erg20_stitch_WHEEL.001_36 3erg20_stitch_WHEEL.001_37 3erg20_stitch_WHEEL.001_38 Material.055 Material.068 3erg20_stitch_WHEEL.001_40 3erg20_screen2.001_6',
        'Interior@':'3erg20_stitch_WHEEL.001_6 3erg20_stitch_WHEEL.001_16 3erg20_stitch_WHEEL.001_17 3erg20_stitch_WHEEL.001_18 3erg20_stitch_WHEEL.001_19 3erg20_stitch_WHEEL.001_20 3erg20_stitch_WHEEL.001_21 3erg20_stitch_WHEEL.001_22 3erg20_stitch_WHEEL.001_24 3erg20_stitch_WHEEL.001_25 3erg20_screen2.001_9 3erg20_stitch_WHEEL.001_26 3erg20_stitch_WHEEL.001_27 3erg20_stitch_WHEEL.001_39',
        'Paint':'Material.032',
        'Back':'3erg20_screen2.001_1',
        'Strip':'3erg20_screen2.001_2',
        'Mirror':'Material.058',
        'Telemetry':'3erg20_screen2.001_5',
        'SideMirror':'Material.060',
        'Contrast':'3erg20_screen2.001_10',
        '-':'3erg20_screen2.001_3 3erg20_screen2.001_7 material',
        'Low':'3erg20_screen2.001_11',
        'Cluster':'3erg20_screen2.001_12',
        'Glass':'Material.011',
        'Wheels Caliper':'Material.045',
        'Exhaust':'Material.051 3erg20_stitch_WHEEL.001_32',
        'Wheels Rubber':'3erg20_stitch_WHEEL.001_35',
        'Wheels Rim':'Material.028 Material.039',
        'Wheels Disc':'3erg20_stitch_WHEEL.001_41',
    },
}
series=tuple(surfaces)
grids=series[:7]
targets={name:{k:pair for pair,keys in groups.items() for k in keys.split()} for name,groups in surfaces.items()}

def classify(name,o,m):
    source=m.removesuffix('.001') if name=='MaseratiGT3' else m
    pair=targets[name][source]
    if pair=='-':return None,None
    if ' ' in pair:return pair.split(' ',1)
    return 'Shell',pair

def monitor(g):
    # Rear display images use the full rectangle. The source-car atlases
    # contain button labels and several unrelated displays on one sheet.
    p,n,uv,f,c=g
    plane=p[:,[0,2]]
    uv[:]=.018+.964*(plane-plane.min(0))/np.maximum(.0001,np.ptp(plane,axis=0))
    return 'Shell','Mirror',g

def mc20_aero(g):
    """Restore the dark duct, splitter, end plates and canards.

    The source joins them to the blue shell by position. Their original
    UV charts and hard edges still identify separate moulded pieces.
    """
    from scipy.sparse import csr_matrix
    from scipy.sparse.csgraph import connected_components
    from assembly import subset,special
    p,n,u,f,c=g
    edges=f[:,[0,1,1,2,2,0]].reshape(-1,2)
    graph=csr_matrix((np.ones(len(edges),bool),edges.T),shape=(len(p),len(p)))
    count,labels=connected_components(graph,directed=False)
    lo=np.full((count,3),np.inf);hi=-lo
    np.minimum.at(lo,labels,p);np.maximum.at(hi,labels,p)
    x,y,z=((lo+hi)*.5).T;x=abs(x)
    w,l,h=(hi-lo).T
    splitter=(y>1.6)&(z<.16)
    inlet=(y>1.82)&(z<.39)&(x<.724)&(w<1.47)
    diverter=(x>.871)&(y>1.71)&(y<1.937)&(z<.456)
    sill=(abs(y)<1.)&(x>.748)&(z<.233)
    tray=(y<-1.75)&(z<.41)
    end=(y<-2.047)&(x>.804)&(z>1.04)
    extractor=(abs(x-.185)<.068)&(y>1.66)&(y<1.917)&(z>.578)&(w<.47)
    dark=(splitter|inlet|diverter|sill|tray|end|extractor)[labels[f[:,0]]]
    assert dark.any() and not dark.all()
    return subset(g,~dark),special(subset(g,dark),'Carbon')

def separate(name,obj,src,family,k,g):
    from assembly import islands,subset
    i=int(obj.split('_')[-1].partition('.')[0])
    p,n,uv,f,c=g
    kind,_,texture=k.partition('@')
    ref='@'+texture if texture else ''
    if name=='AMGGT3':
        p*=100 # centimetre scale in the submitted Mercedes scene
    if name=='FerrariGT3':
        # The complete car was posed 142.7 degrees off-axis. Use the two
        # axle midpoints as a common orthonormal frame for *all* its parts.
        a,b=np.array([-2.116,-1.6118])/np.hypot(2.116,1.6118)
        frame=np.array([[a,b,0],[-b,a,0],[0,0,1]])
        p[:]=p@frame.T+[0,.67,.532]
        n[:]=n@frame.T
    if name in series[3:]:
        yield from endurance(name,i,src,family,k,kind,ref,g)
        return
    if name=='MustangGT3':
        if i in (351,455):return # duplicate rear and race displays
        if i==495:
            tags,lo,hi=islands(p,f)
            for j in range(len(lo)):yield monitor(subset(g,tags==j))
            return
    if name=='M4GT3' and i==470:
        tags,lo,hi=islands(p,f)
        for j in range(len(lo)):yield monitor(subset(g,tags==j))
        return
    if name=='MaseratiGT3':
        if i==103:
            tags,lo,hi=islands(p,f);x=.5*(lo[:,0]+hi[:,0])
            yield 'Shell','SideMirror',subset(g,(abs(x)>.52)[tags])
            yield monitor(subset(g,((abs(x)<.4)&((hi-lo)[:,0]>.16))[tags]))
            return
        if i==8:
            g,carbon=mc20_aero(g)
            p,n,uv,f,c=g
            yield 'Shell','Carbon',carbon
    if kind=='Telemetry':
        # Parameterise the actual LCD rather than parenting an unrelated
        # instrument to a steering wheel that has no screen.
        uv[:]=(p[:,[0,2]]-p[:,[0,2]].min(0))/np.maximum(1e-7,np.ptp(p[:,[0,2]],axis=0))
    if kind=='Rim' and not texture:c[:,:3]=[.38,.39,.41]
    if kind=='Interior':
        if not texture:
            shade=.458 if 'metal' in src.lower() or 'weld' in src.lower() else .233 if 'carbon' in src.lower() else .156
            c[:,:3]=[shade*.956,shade*.978,shade]
    if kind in ('Wrap','Paint'):
        tag,lo,hi=islands(p,f);x,y,z=((lo+hi)*.5).T
        q=.78 if name=='MustangGT3' else 1.
        flap=((y*q<-1.72)&(z*q>1.0)&((hi-lo)[:,0]*q>1.07))[tag]
        if flap.any():
            yield 'Shell','Factory'+ref,subset(g,flap)
            if not flap.all():yield family,k,subset(g,~flap)
            return
    if name=='MustangGT3':
        if i in (384,388,500):family='Steering';k='Hand'+ref
        if src=='LIGHTS_SETA_EMESSIVI':return # duplicated indicator skins over the actual light guides
        if i==573:k='Back'+ref
        if i in (569,581):k='Position'+ref
    if name=='M4GT3':
        if i in (32,35,164,170):family='Wheels';k='Caliper';c[:,:3]=[.31,.32,.34]
        if i==464:family='Steering';k='Hand'+ref
        if src=='refractrear':
            if p[:,1].min()>0:k='Cup'+ref
        if i==284:k='Cup'+ref
        if i in (209,323):k='Position'+ref
    if name=='MaseratiGT3':
        if kind=='Low':
            tag,lo,hi=islands(p,f);q=(lo+hi)*.5
            # Thin perimeter guides are independent of the optical cartridge.
            sel=(((hi-lo)[:,0]>.129)|(q[:,2]>.65)|(q[:,2]<.559))[tag]
            if sel.any():
                yield 'Shell','Position'+ref,subset(g,sel)
                if not sel.all():yield family,k,subset(g,~sel)
                return
        if i==52:
            tag,lo,hi=islands(p,f);q=(lo+hi)*.5
            sel=(np.max(abs(q-[-.319,.236,.741])/[.17,.078,.15],axis=1)<1)[tag]
            if sel.any():
                yield 'Steering','Hand'+ref,subset(g,sel)
                if not sel.all():yield family,k,subset(g,~sel)
                return
        if kind=='Cluster':
            tag,lo,hi=islands(p,f);q=(lo+hi)*.5
            # Only the achromatic reverse segments take the reverse signal.
            sel=((q[:,2]>.727)&(q[:,2]<.744))[tag]
            if sel.any():
                yield 'Shell','Back'+ref,subset(g,sel)
                if not sel.all():yield family,k,subset(g,~sel)
                return
    yield family,k,g

def endurance(name,i,src,family,k,kind,ref,g):
    """Keep every optical layer separate, even on a common UV sheet.

    Selections here are in the oriented source, before axle alignment.
    Whole welded islands follow their original normals and UV seams.
    """
    from assembly import subset,islands,special
    p,n,u,f,c=g
    def pieces():
        nonlocal tags
        tags,lo,hi=islands(p,f)
        x,y,z=((lo+hi)*.5).T
        w,l,h=(hi-lo).T
        return x,y,z,w,l,h
    def take(mask,mat,parent='Shell'):
        selections.append((mask[tags],parent,mat))
    tags=None
    selections=[]
    if name=='AMGGT3':
        # Discard only redundant cockpit proxy and lamp overlays. The
        # eleven status-only LCD planes share a single physical display.
        if i in (551,583,591,595,599,615,620,624,628,633,637,641,645,759,763,767,771,775):return
        if i in (177,186,195,204):family='Wheels';k='Caliper'+ref
        if i==148:
            x,y,z,w,l,h=pieces()
            take((y<-1.9)&(w>1.3)&(z>1.),'Factory'+ref)
        if i==72:
            x,y,z,w,l,h=pieces()
            take((z>.53)&(h>.042)&(w<.092),'Low'+ref)
            take((z>.44)&(z<.537)&(w<.09),'Cup'+ref)
            take((z<.425)&(h<.09),'Position'+ref)
        if i in (128,132):k='Position'+ref
        if i==136:k='Low'+ref
        if i==140:
            x,y,z,w,l,h=pieces()
            take(z>.438,'Cup'+ref)
            k='Position'+ref
        if i==80:k='Cup'+ref
        if i in (116,120,779,783):k='Cluster'+ref
        if i in (779,783):
            x,y,z,w,l,h=pieces()
            take(abs(x)<.437,'Back')
        if i==124:k='Strip'+ref
        if i in (475,479,483,487,491):family='Steering';k='Hand'+ref
        if i in (495,):family='Shell';k='Interior'+ref
        if i==466:k='Mirror'
    elif name=='SupraGT300':
        if i==12:
            x,y,z,w,l,h=pieces()
            take((y<-1.65)&(z>1.)&(w>1.05),'Factory'+ref)
        if i==16:
            # One isolated two-triangle shard sits 30 cm below the rim
            # and intersects the ground through a full rotation.
            x,y,z,w,l,h=pieces()
            take((w<.009)&(z<.094),None)
        if i==40:
            # Wishbones are fixed chassis parts, not rolling rotors.
            x,y,z,w,l,h=pieces()
            center=np.where(y>0,1.426,-1.205)
            take((abs(x)<.756)&(abs(y-center)<.064)&(abs(z-.36)<.066),'Trim'+ref)
            take((abs(x)<.68),'Trim'+ref)
            take((abs(y-center)>.016)|(abs(z-.36)>.016),'Caliper'+ref,'Wheels')
        if i==24:
            x,y,z,w,l,h=pieces()
            take(((z>.884)&(w>1.0)&(h>.22))|((z>.87)&(l>.92)&(abs(x)>.635)),'Glass')
            take((z>.56)&(y<-1.66)&(abs(x)>.26)&(w<.36),'Cluster'+ref)
            take((z>.48)&(y<-1.66)&(abs(x)>.26),'Cup'+ref)
            take((z>.28)&(z<.41)&(y>2.05)&(h>.08)&(abs(x)>.285),'Position'+ref)
            take((abs(x)<.092)&(abs(y)>1.945)&(z>.59),'Badges'+ref)
            take((abs(x)<.105)&(y<-1.795)&(z<.42),'Strip'+ref)
        if i==28:
            x,y,z,w,l,h=pieces()
            main=(z>.455)&(y>1.85)&(abs(x)>.399)
            take(main&(w>.052)&(w<.09)&(h<.065),'Low'+ref)
            take(main&(w>.42)&(w<.52),'Position'+ref)
            take(main,'Cup'+ref)
        if i==48:
            x,y,z,w,l,h=pieces()
            take((abs(x-.399)<.161)&(abs(y-.096)<.073)&(abs(z-.697)<.12)&(l<.118),'Hand'+ref,'Steering')
        if i==72:
            x,y,z,w,l,h=pieces()
            take(abs(x)<.455,'Mirror')
        if i in (76,80):return # glazing isolated on the outside of mat 04
    elif name=='CorvetteGT3':
        if i in (10,26,49,69):k='Disc'+ref
        if i in (13,29,52,72):k='Caliper'+ref
        if i in (89,98,122,125,134):family='Steering';k='Hand'+ref
        if i in (171,183):return  # duplicate inactive LCD fronts
        if i==174:
            p[:,1]-=.0016
            k='Telemetry'
        if i==250:k='Factory'+ref
        if i==260:
            x,y,z,w,l,h=pieces()
            take(y>1.33,'Clear')
            k='Glass'
        if i==269:k='Clear'
        if i==293:
            # The red boomerangs and the clear upper slits belong to two
            # different circuits. Recess their luminous faces just behind
            # the submitted outer lenses, maintaining the original contour.
            yield 'Shell','Clear',tuple(v.copy() for v in g)
            p[:,1]+=.0028
            k='Cluster'+ref
        if i in (263,266,287,296):return
        if i==272:k='Cup'+ref
        if i==275:k='Position'+ref
        if i==278:k='SideMirror'
        if i==281:
            x,y,z,w,l,h=pieces()
            take((y>1.)&(w<.078)&(w>.04),'Low'+ref)
            k='Cup'+ref
        if i==284:k='Strip'
        if i==290:
            x,y,z,w,l,h=pieces()
            take(abs(x)<.20,'Strip')
            k='Back'+ref
        if i in (312,336):k='Exhaust'
        if i==257:k='Trim'+ref
    elif name=='FerrariGT3':
        if i in (316,320,308,340):return
        if i==16:
            x,y,z,w,l,h=pieces()
            take(abs(y)>1.65,'Clear')
        if i==68:
            x,y,z,w,l,h=pieces()
            take((abs(x+.322)<.035)&(y>.71)&(z>.65),'Telemetry')
        if i==148:
            x,y,z,w,l,h=pieces()
            take((abs(x)>.686)&(y>1.7)&(w<.03),'Low'+ref)
            take((y>2.10)&(h<.044),'Position'+ref)
            take((y<-1.85)&(w>.18),None)
            take((y<-1.85)&(w<.18),'Back'+ref)
            take(abs(x)>.947,'Trim'+ref)
        if i==160:
            x,y,z,w,l,h=pieces()
            take((z>1.03)&(w>1.),'Factory'+ref)
        if i in (224,228,232,236):k='Caliper'+ref
        if i in (268,272,284,288):return # baked inboard brake blur masks
        if i==276:
            x,y,z,w,l,h=pieces()
            take((abs(x)<.365)&(y<-1.603)&(z>.52)&(z<.69),'Exhaust'+ref)
    elif name=='GT3RS':
        if i==23:
            # The 992 retains the original centre dial and separate
            # infotainment screen. Clip live telemetry to the actual dial.
            x,y,z,w,l,h=pieces()
            take(x<-.215,'Telemetry')
        if i==107:return
        if i==97:k='Interior'
        if i in (35,39,195,311,295,299):return # duplicate lens skins and plate advertising
        if i==11:k='Exhaust'
        if i==119:k='Mirror'
        if i==205:
            # 992 DRS element between original wing cheeks.
            x,y,z,w,l,h=pieces()
            take(w>1.3,'Factory')
        if i==203:family='Shell';k='Carbon'
        if 319<=i<=335:family='Steering';k='Hand'+ref
        if i in (484,486,585,587):
            # Two mirrored calipers and their script were exported with
            # a stray half turn about X, under the opposite wheel arch.
            p[:,1:]*=-1;n[:,1:]*=-1
        if i in (345,347,349,357,359,361):
            # Missing inner rim barrels on the right. Reflect the paired
            # left-hand elements, preserving winding and local normals.
            copy=tuple(a.copy() for a in g)
            copy[0][:,0]*=-1;copy[1][:,0]*=-1
            copy[3][:,[1,2]]=copy[3][:,[2,1]]
            copy[4][:,:3]=[.245,.223,.193] if i in (345,357) else [.412,.313,.177]
            yield 'Wheels','Rim',copy
        if i in (245,247,259,257):k='Cup'
        if i in (251,253):k='Low'
        if i in (263,265):k='Clear'
        if i==193:
            # Four distinct guide inserts. The lower serrations belong
            # to the refracting shroud and must not glow as a fifth DRL.
            x,y,z,w,l,h=pieces()
            take((z<.665)|(y>1.783),'Clear')
            k='Position'
        if i==265:
            # The four ribbed DRL windows sit ahead of the individual
            # reflector projectors in the area under the main lens.
            x,y,z,w,l,h=pieces()
            take((w>.034)&(w<.068)&(abs(z-.728)>.02)&(l>.039),'Position')
        if i in (283,287):k='Position'
        if i in (285,289,315,317):k='Back'
        if i==37:k='Strip'
        if i in (337,339,309):k='Cluster'
        if i in (239,241):return
        if i in (213,237):k='Reflector' if i==213 else 'Clear'
        if i in (297,293):k='Trim'
        if i==249:k='Clear'
    elif name=='M3Comp':
        # Separate the G80's actual quartet of projectors, surrounding
        # blade guides, transparent optical covers and rear light pipes.
        # The two multimedia overlays have constant UVs and unrelated
        # baked screens. Keep the actual bezel and the live cluster.
        if i in (45,50,46,51,79,80,81,157,158):return
        if i==61:
            x,y,z,w,l,h=pieces()
            take(z>.43,None)
        if i==75:p[:,1]-=.0017
        if i==76:k='Trim'
        if i==29:k='Interior' # unrelated tyre label from another car
        if i in (41,243,260,266,406,412):
            from moulding import cast
            node,ink=('Shell','Trim') if i==41 else ('Steering','Hand') if i==243 else ('Wheels','Rim')
            badge=cast(g,i in (406,412))
            yield node,ink,badge
            if i==41:yield 'Shell','BonnetStamp',badge
            return
        if i==37:k='Metal'
        if i==39:
            from moulding import cast
            yield 'Shell','Trim',cast(g,monogram=True)
            return
        if i in (392,393,394,395,397,398,399,400):
            p[:,1:]*=-1;n[:,1:]*=-1
        if i in (171,176,395,400):
            from moulding import cast
            yield 'Wheels','Caliper',cast(g,i in (395,400),True)
            return
        if i in (169,170,171,174,175,176,393,394,395,398,399,400):
            family='Wheels';k='Caliper'
        if i in (260,261,262,266,267,270,406,407,408,412,413,416):
            family='Wheels';k='Rim'
        if i==198:family='Shell';k='Trim'
        if i in (89,122):
            x,y,z,w,l,h=pieces()
            take((abs(x)<.71)|(y<.2),None)
        if i in (96,129):k='Indicator'
        if i==62:
            x,y,z,w,l,h=pieces()
            take(abs(x)>.28,'Interior')
        if i in (162,166,209,212,250,254):k='Clear'
        if i in (161,165):k='Position'
        if i in (201,202):k='Cup'
        if 233<=i<=246:family='Steering';k='Hand'+ref
        if ref in ('@M3Comp_30','@M3Comp_35'):
            # Both source maps are constant 4 by 4 swatches. Fold them
            # into the existing vertex tint without a second material.
            c[:,:3]=(8 if ref=='@M3Comp_30' else 205)/255.
            yield family,k.split('@',1)[0],g
            return
        if i in (382,383,385):
            x,y,z,w,l,h=pieces()
            take((w>1.)&(z>.80),'Factory')
            k='Carbon'
    def part(group,mat,packet):
        core=mat.split('@',1)[0]
        if core=='Mirror':return monitor(packet)
        if core=='Telemetry':
            v=packet[0][:,[0,2]]
            packet[2][:]=(v-v.min(0))/np.maximum(1e-7,np.ptp(v,axis=0))
        if '@' not in mat:
            special(packet,core)
            if core=='Rim':packet[4][:,:3]=[.354,.357,.363]
            if name=='GT3RS' and core=='Rim':
                packet[4][:,:3]=[.245,.223,.193] if i in (345,357) else [.412,.313,.177]
            if name=='GT3RS' and core=='Signal':packet[4][:,:3]=[.892,.303,.025]
            if name=='M3Comp' and core=='Rim' and i in (270,416):packet[4][:,:3]=[.42,.45,.49]
            if core=='Factory':packet[4][:,:3]=[.096,.111,.125]
            if core=='Interior':packet[4][:,:3]=[.146,.151,.158]
        return group,mat,packet
    rest=np.ones(len(f),bool)
    for sel,node,mat in selections:
        bit=rest&sel
        if bit.any():
            if mat:yield part(node,mat,subset(g,bit))
            rest[bit]=False
    if rest.any():yield part(family,k,g if rest.all() else subset(g,rest))
