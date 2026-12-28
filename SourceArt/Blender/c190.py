"""Metric conversion for the privately supplied GT R. See Vehicles/Credits.json.

The pre-facelift GT and R share the C190 interior, never the exterior or axles.
Use the original Blender objects and split the physical lenses, optics and rims.
"""
import hashlib,json,sys,struct
from pathlib import Path
from collections import defaultdict
from io import BytesIO
import numpy as np
from PIL import Image
import bpy
import geometry as G, production as P, assembly as A
import roadfleet,wetkit,detail
from roadparts import islands

S='AMGGT'
COCKPIT=(-.4255,-.11945,.766,1.021,.181,.287,.530)
signature='7b1a197813bfab7a9d9afb9682d8fc86970192af31a827c523606600f310b088'

def original(path):
    if hashlib.sha256(path.read_bytes()).hexdigest()!=signature:
        raise ValueError('AMGGT needs the matching original GLB in the local vehicle archive')
    G.reset()
    bpy.ops.import_scene.gltf(filepath=str(path.resolve()),import_pack_images=True,merge_vertices=False)
    bpy.context.view_layer.update()
    parts=[P.geometry(o) for o in bpy.context.scene.objects if o.type=='MESH' and not o.name.startswith('Icosphere')]
    assert len(parts)==40
    G.reset()
    def load(j):
        p,n,u,i=parts[j]
        return p*[-100,-100,100]-[0,.030,0],n*[-1,-1,1],u.copy(),i.copy()
    return load

def push(body,data,kind,col=0xffffff,mask=None,node='Shell'):
    p,n,u,i=data[:4]
    tint=np.ones((len(p),4),np.float32)
    tint[:,:3]=np.array([col>>16,col>>8&255,col&255])/255.
    g=p,n,u,i,tint
    if mask is not None:
        if not np.any(mask):return
        g=A.subset(g,mask)
    body[node,kind].append(g)

def cockpit(load=None):
    """Return unoccluded packets in metric, axle-centred coordinates, before rigging."""
    if load is None:load=original(P.fetch(S))
    body=defaultdict(list)
    g=load(19)
    labels,lo,hi=islands(g[0],g[3])
    # The leather hoop, buttons and spokes turn together. Column stalks and
    # the wiper / lighting controls stay fixed on the binnacle.
    is_wheel=(lo[:,0]>-.64)&(hi[:,0]<-.21)&(lo[:,1]>-.25)&(hi[:,1]<-.040)&(lo[:,2]>.54)&(hi[:,2]<.97)
    is_wheel|=(lo[:,0]>-.62)&(hi[:,0]<-.235)&(lo[:,1]<-.18)&(lo[:,2]>.59)&(hi[:,2]>.93)&(hi[:,1]<0.)
    assert 4500 < is_wheel[labels].sum() < 6500
    push(body,g,'Hand@AMGGT_6',0xfafafa,is_wheel[labels],'Steering')
    # The imported cluster contains printed needles. Keep its binnacle,
    # replace only the two dial faces with the animated metric instruments.
    pt=g[0][g[3]].mean(1)
    centres=np.abs(np.abs(pt[:,0]+.425)-.1014)
    uv=g[2][g[3]].mean(1)*256
    screen=(np.hypot(centres,pt[:,2]-.7893)<.053)&(pt[:,1]>.145)&(pt[:,1]<.18)
    screen&=(np.minimum(abs(uv[:,0]-41.),abs(uv[:,0]-140.))**2+(uv[:,1]-39.)**2 < 34**2)
    push(body,g,'Interior',0x111319,screen)
    push(body,g,'Interior@AMGGT_6',0xf5f5f5,~(is_wheel[labels]|screen))
    push(body,load(35),'Interior',0x423833)
    g=load(36)
    push(body,g,'Carbon',0x36383c,g[0][g[3],1].mean(1)<.4)
    return body

def textures(path,dst):
    # Only diffuse maps used by the exported packets. Chrome and paint are
    # classified by the material lookup atlas and shaded in the player.
    raw=path.read_bytes()
    size=struct.unpack_from('<I',raw,12)[0]
    glb=json.loads(raw[20:20+size])
    maps={}
    for k in (0,3,6,8,12,14,16,18,20,22,24,26):
        v=glb['bufferViews'][glb['images'][k]['bufferView']]
        pos=size+28+v.get('byteOffset',0)
        im=Image.open(BytesIO(raw[pos:pos+v['byteLength']])).convert('RGBA')
        maps[k]=np.asarray(im)
        if k!=22:im.save(dst/f'AMGGT_{k}.png',optimize=True)
    return maps

def sample(im,uv):
    h,w=im.shape[:2]
    return im[((1.-uv[:,1])%1*h).astype(int).clip(0,h-1),(uv[:,0]%1*w).astype(int).clip(0,w-1),:3]

def optics(body,load,maps):
    # Keep the emitting facets behind their *respective* shaped outer lenses.
    # The stock mesh has a second, inward-facing set of windows. One pane in
    # the two-sided shader already handles the interior view.
    g=load(17)
    group,lo,hi=islands(g[0],g[3])
    centre=(lo+hi)*.5
    main=(centre[:,1]>1.2)&(np.abs(centre[:,0])>.5)
    tail=(centre[:,1]<-1.55)&(centre[:,2]>.7)
    signal=np.abs(centre[:,0])>.9
    cabin=(centre[:,2]>.9)&~signal
    push(body,g,'Glass',0x91a1ac,cabin[group])
    push(body,g,'Clear',0xf2f8ff,(main|signal)[group])
    push(body,g,'ClearRed',0xcd2022,tail[group])
    # The front grille badge has its own clear resin cover.
    push(body,g,'Clear',0xcbd2db,(centre[:,1]>2.16)[group])
    push(body,load(18),'ClearRed',0xbd1920)
    push(body,load(30),'Indicator',0xcd6419)

    g=load(20)
    p,n,u,i=g
    tag,lo,hi=islands(p,i)
    centres=(lo+hi)*.5
    size=hi-lo
    x,y,z=centres[tag].T
    dx,dy,dz=size[tag].T
    st=u[i].mean(1)*512.
    # The two original glass pupils share a UV patch on the lamp atlas.
    low=(y>1.45)&(dx>.10)&(dx<.14)&(z>.591)&(st[:,0]>300)
    running=(y>1.45)&(z>.599)&(dx<.026)&(x*x<.656)
    lower=(y>1.45)&(z<.543)&(dx>.037)&(dx<.055)&(dy<.04)
    strip=(y<-1.95)&(np.abs(x)<.09)&(z>.85)
    indicator=(np.abs(x)>.88)
    back=(y<-1.7)&(z>.72)&(z<.78)&(dx>.021)&(dx<.045)&(np.abs(x)>.765)
    lit=low|running|lower|strip|indicator|back
    # The red lens material in this source is one continuous inner cover.
    # Drive only the long sections over the stock two light-guide channels.
    guiding=(y<-1.5)&(dx>.43)&(st[:,1]<181)
    push(body,g,'Low',0xe2e7f1,low)
    push(body,g,'Position',0xd6e2f3,running|lower)
    push(body,g,'Strip',0xc8281b,strip)
    push(body,g,'Indicator',0xff8a25,indicator)
    push(body,g,'Back',0xcfd5d3,back)
    push(body,g,'Cluster@AMGGT_8',0xe83933,guiding)
    push(body,g,'Cup@AMGGT_8',0xbbbec4,(~lit)&(~guiding)&(y>1.4))
    push(body,g,'Trim@AMGGT_8',0x9a2d27,(~lit)&(~guiding)&(y<=1.4))
    push(body,load(21),'Cup',0x595e64)
    assert body['Shell','Low'] and body['Shell','Position']

def assemble(load,maps):
    from amg_axles import make
    body=cockpit(load)
    pivots=make(body,load)
    pivots['Steering']=np.array(COCKPIT[:3])
    optics(body,load,maps)
    # Source plate faces and the dealer sticker are deliberately not merged
    # into the shell. The SIM-GT registration fills the actual rear pocket.
    push(body,load(22),'Carbon',0x33363a)
    g=load(23)
    push(body,g,'Badges@AMGGT_12',0xffffff)
    g=load(24)
    idx,lo,hi=islands(g[0],g[3])
    push(body,g,'Trim',0x191a1c,(lo[:,2]<.6)[idx])
    for j,t in [(25,14),(26,16),(27,18),(34,20),(38,24),(39,26)]:
        push(body,load(j),'Trim@AMGGT_'+str(t),0x9a9a9a if j==25 else 0x7b7f83)
    g=load(31)
    push(body,g,'Paint',A.cars[S].colour)
    g=load(32)
    group,lo,hi=islands(g[0],g[3])
    wing=((lo[:,2]>.924)&(hi[:,1]<-1.78))[group]
    push(body,g,'FactoryBase',0x333537,wing)
    push(body,g,'Trim',0x26292e,~wing)
    push(body,load(33),'DarkRoof',0x282a2d)
    g=load(36)
    push(body,g,'Carbon',0x282a2d,g[0][g[3],1].mean(1)>=.4)

    g=load(37)
    p,n,u,i=g
    group,lo,hi=islands(p,i)
    mid=(lo+hi)[group]*.5
    x,y,z=mid.T
    dx,dy,dz=(hi-lo)[group].T
    wing=(hi[group,1]<-1.8)&(lo[group,2]>.922)
    mirror=(np.abs(x)>.88)&(dx<.173)&(dx>.126)&(z>.9)
    exhaust=(y<-2.045)&(dx>.315)&(dx<.39)&(z<.37)
    c=sample(maps[22],u[i].mean(1))
    silver=(c.mean(1)>116)&(~wing)&(~mirror)&(~exhaust)
    trim=~(silver|wing|mirror|exhaust)
    push(body,g,'FactoryBase',0x33373d,wing)
    push(body,g,'SideMirror',0xd6deea,mirror)
    push(body,g,'Exhaust',0x78777a,exhaust)
    # The GT R's central outlet tapers to two deep bores. Its rolled
    # stainless lip follows the rake of the valance, not a flat Z plane.
    # Tint the throat progressively with depth, keeping the original
    # lip and the divider continuous and leaving the exterior untouched.
    pos,normal,_,_,ink=body['Shell','Exhaust'][-1]
    sx,sy,sz=pos.T
    depth=sy+2.2483+.39*(sz-.290)-.21*sx*sx
    inner=np.clip((depth-.012)/.055,0.,1.)
    inner=inner*inner*(3.-2.*inner)
    ink[:,:3]*=1.-inner[:,None]*np.array([.82,.83,.84])
    push(body,g,'Metal',0xc9cbd0,silver)
    push(body,g,'Trim',0x2b2d30,trim)
    assert body['Shell','SideMirror'] and body['Shell','Exhaust']
    # Cubic point-normal interpolation for the long hood and shoulders,
    # respecting the actual seams and gap widths of the artist mesh.
    for label,amount in [('Paint',.0038),('Glass',.0024),('Clear',.0017),('ClearRed',.0014)]:
        packets=body['Shell',label]
        for k,g in enumerate(packets):packets[k]=roadfleet.refine(g,amount)
    # Do not scale the wheels, steering or seat reference. Bind the skin to
    # the registered shoulders, overhang and crown. Use smooth falloffs into
    # the rigid cabin so the doors and window bevels remain coincident.
    def ramp(t):
        a=np.clip(t,0.,1.)
        return a*a*(3.-2.*a)
    for (name,kind),pieces in body.items():
        if name!='Shell':continue
        for p,n,u,f,c in pieces:
            x,y,z=p.T
            x+=np.sign(x)*.005536*ramp((np.abs(x)-.715)/.275)
            y-=.001727*ramp((-y-1.315)/1.013)
            z-=.004984*ramp((z-1.030)/.250)
    return body,pivots

def build(path,out):
    import coach_layers
    G.DEST=G.SOURCE=out
    P.CAR_TEX=out/'CarMaps'
    P.CAR_TEX.mkdir(exist_ok=True,parents=True)
    load=original(path)
    maps=textures(path,P.CAR_TEX)
    body,pivots=assemble(load,maps)
    P.occlusion(body)
    for (node,k),parts in body.items():
        if not parts:continue
        kind=k.split('@')[0]
        collection='Body'
        if node.startswith('OEM'):collection='Road wheels'
        elif node=='Steering' or kind in ('Hand','Interior'):collection='Cabin'
        elif kind in ('Cluster','Low','Stop','Back','Strip','Cup','Position','Indicator','Clear','ClearRed'):collection='Lamps'
        elif kind=='Glass':collection='Glass'
        o=P.make_mesh(node+' '+k,k,parts,pivots.get(node,(0,0,0)),collection)
        if node.startswith('OEM') and k=='Badges@AMGGT_3':o['sgName']=node+' Inscription Caliper'
    bumper=2.2186
    pane=A.screen(S,body)
    speed,rpm=A.equipment(S,body,bumper)
    record=dict(bumper=bumper,pane=pane,speed=speed,rpm=rpm)
    wetkit.glass[S]=pane
    wetkit.build(S)
    bpy.context.scene['reference_m']=list(A.cars[S].metres)
    bpy.context.scene['front_bumper']=bumper
    txt=bpy.data.texts.new('CREDITS')
    txt.write(json.dumps(P.CRED[S],ensure_ascii=False,indent=2)+'\n')
    G.save(S)
    coach_layers.bake(S,list(detail.load(S,out)),out)
    return record
