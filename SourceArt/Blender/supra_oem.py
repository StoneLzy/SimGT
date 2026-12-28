"""Locally supplied 1997 A80 artist model to the existing JZA80 chassis.
Pooya_dh, CC BY-NC 4.0. See stage/Credit.json. No network access.
Run with .work/py SourceArt/Blender/supra_oem.py --out <staging folder>
after providing the license-recorded GLB in Downloads; do not publish the asset.
"""
import sys,struct,json,hashlib,argparse
from pathlib import Path
from collections import defaultdict
import numpy as np
from PIL import Image
from io import BytesIO
sys.path[:0]=['SourceArt/Blender','SourceArt','SourceArt/Vehicles']
import bpy,geometry as G,production as P,detail,coach_layers,assembly as A
import roadfleet,wetkit,spindle,fitment
from roadparts import islands
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S='Supra'
src=Path.home()/'Downloads'/'toyota_supra_mk4__supra_1997__free_download.glb'
signature='58a4eacc1bea14bf32c327d269fa5a5ea865f721ee684b051ed5e07dc50ca969'
D='0'
def load(path):
    assert hashlib.sha256(path.read_bytes()).hexdigest()==signature,'Use original artist GLB'
    G.reset()
    bpy.ops.import_scene.gltf(filepath=str(path.resolve()),import_pack_images=True,merge_vertices=False)
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert len(objects)==120
    geom={}
    for j,o in enumerate(objects):
        p,n,uv,ix=P.geometry(o)
        p[:,:2]*=-1;n[:,:2]*=-1
        geom[j]=(p,n,uv,ix,np.ones((len(p),4),np.float64))
    G.reset()
    return geom
def calibrate(geom):
    rubber=[A.box(geom[o][0]) for o in (53,67)]
    floor=min(v[2]-size[2]*.5 for v,size in rubber)
    B=2.233300
    L,W,H,wb,tf,tr,rf,rr,wf,wr=A.cars[S].metres
    src=np.array([geom[70][0][:,1].min(),rubber[1][0][1],rubber[0][0][1],geom[21][0][:,1].max()])
    dst=np.array([B-L,-wb*.5,wb*.5,B])
    long=np.diff(dst)/np.diff(src)
    z_scale=H/(geom[11][0][:,2].max()-floor)
    width=np.ptp(geom[11][0][:,0])
    mid=geom[11][0][:,0].max()-width*.5
    x_scale=W/width
    print('Axles',src.round(4),dst,'scales',long.round(4),x_scale,z_scale,'floor',floor)
    # The source's steering lock is neutral. Tyre centres define the pivots
    # for all coaxial rim, calliper and disc meshes. Preserve the user's
    # original 1993 wheelbase, tyre sizes, engine, bumper and track widths.
    for j,(p,n,_,i,c) in geom.items():
        if j in (47,48,52,53,72,73,54,55,66,67,85,86):continue
        scale=long[(p[:,1]>src[1]).astype(int)+(p[:,1]>src[2])]
        n[:,1]/=scale;n[:,0]/=x_scale;n[:,2]/=z_scale;n[:]=P.normalized(n)
        p[:,0]=(p[:,0]-mid)*x_scale
        p[:,1]=np.interp(p[:,1],src,dst)
        p[:,2]=(p[:,2]-floor)*z_scale
    return B

def mm(a):return ' '.join('%d'%x for x in np.round(a*1000))
def atlas(geom):
    for j,g in geom.items():
        p,n,u,i,c=g
        labels,lo,hi=islands(p,i)
        count=np.bincount(labels)
        print('INDEX',j,len(i),mm(p.min(0)),mm(p.max(0)),len(lo),'n',np.round(n.mean(0),2))
        for k in np.argsort(-count)[:18]:
            print(' ',k,int(count[k]),mm(lo[k]),mm(hi[k]))


# Positions from the transformed rim's least-squares plane. Eye is above
# the upper spoke arc; column and driver are both on the artist's left.
cockpit=(-.36328,.13788,.79710,1.039,.171,.255,.555)
kit=(.345,.903,.116)
front=(.549,.575,1.988,.041,.043)
tail=(.481,.807,-2.114,.275,.806)
twin=.376
plate=(587,324,145,-2240,0.,0)
types={
 'Bottom':[1,2,7,20,118,119],
 'Trim':[0,3,8,10,13,15,22,23,29,34,45,46,59,69,76,77,82,83,87,91,93,95,98],
 'Interior':[5,16,17,18,30,33,35,36,37,38,41,42,71,84,96,106,107,108,109,110,111,112,113,114,115,116,117],
 'Paint':[11,21,31,32,40,68,70,79],
 'Rubber':[53,67],
 'Caliper':[47,54,72,85],
 'Disc':[48,55,73,86],
 'Rim':[52,66],
 'Glass':[12,14,28,44,81,90],
 'SideMirror':[43,80],
 'Mirror':[39],
 'Indicator':[6,24,56],
 'Cup':[25,26,49,57,63,74],
 'Clear':[50,58,75],
 'Back':[60,61],
 'Cluster':[64,65],
 'Strip':[97],
 'Low':[51,78],
 'Exhaust':[19],
 'Metal':[27,94,99],
 'Hand':[88,89],
 'Position':[62],
}
# Replaced by the live swept wipers and working three-dial cluster below.
skip={4,9,100,101,102,103,104,105}
tints={'Interior':0x303236,'Paint':0xe4e3df,'Factory':0xe4e3df,'Trim':0x232528,'Bottom':0x14161a,
       'Exhaust':0xb1b0ab,'Cup':0x979c9f,'Indicator':0xcc7424,'Low':0xcecece,'Position':0xbdbdbd,
       'Clear':0xfcfcfc,'Back':0xc8c9ca,'Cluster':0xafabad,'Metal':0xc5c6c8,'Mirror':0xabafb4,
       'Hand':0x2f3134,'SideMirror':0x9b9ea2,'Strip':0xa9221a,'Glass':0x526175,'Rim':0xc3c5c8,
       'Disc':0x828381,'Rubber':0x25262a,'Caliper':0x97352a}
map_ids={16:0,17:3,18:4,35:0,36:4,41:0,42:7,84:7,88:7,89:0,
         106:0,107:0,109:11,111:12,112:13,113:14,115:7,116:7}
# Preserve the actual HVAC / clock / stereo artwork on the original UVs.
# Large repeating upholstery maps can be sampled in Blender instead of
# committing separate high-resolution textures and draw states.
in_game={11,12,13,14}
def textures(path,dst):
    f=path.open('rb');f.seek(12)
    j=json.loads(f.read(struct.unpack('<II',f.read(8))[0]));f.read(8);start=f.tell()
    meta=j['asset']['extras'].copy();meta.update(sha256=signature,localFile=P.CRED[S]['localFile'],
        file='',localOnly=True,origin=P.CRED[S]['origin'],
        adaptationLicense=P.CRED[S]['adaptationLicense'],changes=P.CRED[S]['changes'])
    (dst/'Credit.json').write_text(json.dumps(meta,indent=2)+'\n')
    out={}
    for k in sorted(set(map_ids.values())):
        image=j['images'][k];view=j['bufferViews'][image['bufferView']]
        f.seek(start+view.get('byteOffset',0))
        data=Image.open(BytesIO(f.read(view['byteLength']))).convert('RGB')
        if k in in_game:data.save(P.CAR_TEX/f'Supra_{k}.png',optimize=True)
        out[k]=np.float32(data)/255
    return out,meta

def colour(data,kind,j,atlas):
    p,n,u,f,c=data
    c[:,:]=np.array(G.rgba(tints[kind]))/255
    if j in map_ids:
        label=map_ids[j]
        if label in in_game:
            c[:,:3]=.93
            kind+='@Supra_'+str(label)
        else:
            tex=atlas[label]
            y,x=tex.shape[:2]
            sampled=tex[((1.-u[:,1])*y).astype(int)%y,(u[:,0]*x).astype(int)%x]
            if label==7:
                luma=sampled.mean(1,keepdims=True)
                c[:,:3]=np.clip(.079+luma*.18,.095,.224)
            elif label==4:
                luma=sampled.mean(1,keepdims=True)
                c[:,:3]=np.clip(.108+luma*.145,.08,.285)
            else:c[:,:3]=np.clip(.091+sampled*.61,.084,.285)
    if j in (76,77,59):c[:,:3]=[.115,.121,.134]
    if j in (23,20,1):c[:,:3]=[.061,.062,.068]
    if j in (43,80):
        x,y,z=p.T
        u[:]=np.column_stack(((x-x.min())/np.ptp(x),(z-z.min())/np.ptp(z)))
    if j==39:
        x,y,z=p.T
        u[:]=np.column_stack(((x-x.min())/np.ptp(x),(z-z.min())/np.ptp(z)))
    if j==62:
        # Glass diffuser inboard, smaller marker outboard. Preserve their
        # circular lens surfaces; tiny periodic grooves modulate the highlights.
        c[:,:3]*=(.74+.10*np.cos(p[:,2:3]*532.0))
    if j in (60,61,64,65):
        c[:,:3]*=(.92+.061*np.sin(p[:,0:1]*804.))
    return kind
def assemble(g,maps):
    body=defaultdict(list)
    def put(j,kind,part,node='Shell'):
        k=colour(part,kind,j,maps)
        body[node,k].append(part)
    names={no:label for label,ind in types.items() for no in ind if no<120}
    assert sorted(set(names)|skip|{92})==list(range(120))
    assert not (set(names)&skip)
    wheels=('Rim','Disc','Caliper','Rubber')
    for j,m in g.items():
        if j in skip:continue
        if j==92:
            v,lo,hi=islands(m[0],m[3])
            assert len(lo)==2
            fixed=(lo[:,1]<-2.14)&(hi[:,1]<-1.65)
            assert fixed.sum()==1
            for node,k in [(True,'Factory'),(False,'Paint')]:
                put(j,k,A.subset(m,fixed[v]==node))
            continue
        k=names[j]
        if k in wheels:continue
        if j in (51,78):
            v,lo,hi=islands(m[0],m[3])
            cluster=np.abs((lo[:,0]+hi[:,0])*.5)>.50
            assert cluster.sum()==1
            put(j,'Low',A.subset(m,cluster[v]))
            put(j,'Cup',A.subset(m,~cluster[v]))
            continue
        put(j,k,m,'Steering' if k=='Hand' else 'Shell')
    pivots={'Steering':np.array(cockpit[:3])}
    for wheel in range(4):
        side=-1 if wheel%2==0 else 1
        front_axle=wheel<2
        tire=53 if front_axle else 67
        *_,wb,tf,tr,rf,rr,wf,wr=A.cars[S].metres
        radius=rf if front_axle else rr
        width=wf if front_axle else wr
        track=tf if front_axle else tr
        pivot=np.array([side*track/2,wb*.5*(1 if front_axle else -1),radius])
        node='OEM'+str(wheel);pivots[node]=pivot
        def select(q):
            p,_,_,i,_=q
            return A.subset(q,p[i,0].mean(1)*side>0)
        q0=select(g[tire]);origin,size=A.box(q0[0])
        scale=np.array([width,radius*2,radius*2])/size
        disc=(48,73,55,86)[wheel]
        rim=(52,52,66,66)[wheel]
        fixed=A.box(g[disc][0])[0]
        for j in (tire,rim,disc,disc-1):
            part=select(g[j])
            p,n,u,i,c=part
            centre=origin.copy()
            if j in (disc,disc-1):centre[1:]=fixed[1:]
            p[:]=(p-centre)*scale+pivot;n[:]=P.normalized(n/scale)
            put(j,names[j],part,node)
    return body,pivots


def append_part(body,material,obj):
    c=np.array(obj.c,'f')/255
    temp=obj.bake()
    body['Shell',material].append((*P.geometry(temp),c))
    bpy.data.objects.remove(temp,do_unlink=True)


def finishing(g,body,pivots):
    # Stamp the artist's own rear roundel on the OEM snap-in centre caps.
    # Rotate with the actual wheel; the cap's 1.4 mm rise follows its crown.
    raw=g[94]
    ids,lo,hi=islands(raw[0],raw[3])
    crest=(lo[:,0]>-.053)&(hi[:,0]<.053)&(lo[:,1]<-2.145)&(hi[:,2]>.89)
    assert crest.sum()==1
    logo=A.subset(raw,crest[ids])
    for k in range(4):
        hub='OEM'+str(k);side=(-1,1)[k%2]
        rim=body[hub,'Rim'][0][0]
        centre=pivots[hub]
        r=np.linalg.norm(rim[:,1:]-centre[1:],axis=1)
        crown=(rim[r<.01,0]*side).max()
        p,n,u,ix,c=[a.copy() for a in logo]
        p-=A.box(p)[0]
        # The wheel and cap are one piece on the donor. Preserve the
        # periphery, darken the stamped relief with its own surface slope.
        depth=-p[:,1]/np.ptp(p[:,1])
        y=p[:,0]*.529; z=p[:,2]*.529
        x=crown-np.hypot(y,z)*.044+(.00135+.0024*depth)
        p[:]=np.column_stack((side*x,centre[1]+side*y,centre[2]+z))
        n[:]=P.normalized(np.column_stack((-side*n[:,1]*2,side*n[:,0],n[:,2])))
        c[:,:3]=np.clip(.35+.19*side*n[:,0:1],.17,.6)
        body[hub,'Rim'].append((p,n,u,ix,c))
    # Closely spaced cooling ribs follow the donor grill panel. Keep
    # contrast low and do not introduce isolated bright, subpixel wires.
    panel=g[22]; p=panel[0]; ix=panel[3]
    vst=p[ix];vst=vst[np.abs(vst[:,:,0]).max(1)<.5]
    segments=np.concatenate([vst[:,[j,(j+1)%3],:] for j in range(3)])
    fins=G.Part('Intake','Trim','Body')
    for z in np.linspace(.273,.367,9):
        edges=segments[(segments[:,0,2]<z)!=(segments[:,1,2]<z)]
        a,b=edges[:,0],edges[:,1]
        xy=a+(b-a)*((z-a[:,2])/(b[:,2]-a[:,2]))[:,None]
        xy=xy[xy[:,0].argsort()]
        x=np.linspace(xy[0,0]+.004,xy[-1,0]-.004,13)
        y=np.interp(x,xy[:,0],xy[:,1])+.0025
        line=[G.Vector((i,j,z)) for i,j in zip(x,y)]
        for u,v in zip(line,line[1:]):
            fins.face([u-G.Z*.0012,v-G.Z*.0012,v+G.Z*.0013,u+G.Z*.0013],0x383c40,hint=G.Y)
            fins.face([u+G.Z*.0013,v+G.Z*.0013,v+G.Z*.0025-G.Y*.004,u+G.Z*.0025-G.Y*.004],0x212327,hint=G.Z)
    append_part(body,'Trim',fins)


def optics(body):
    # The 1997 assembly has an inner wide reflector, a small outboard
    # parking cell and a tighter central dipped projector. Seat the
    # machined collars around those three donated glass profiles.
    cup=G.Part('A80 retainers','Cup','Lamps')
    trim=G.Part('A80 lip','Trim','Body')
    for s in (-1,1):
        for x,y,z,r in [(.423,1.943,.578,.064),(.549,1.968,.575,.039),(.656,1.890,.570,.035)]:
            start=G.Vector((x*s,y,z))
            cup.lathe(start,G.Y,[(-.008,r+.004),(.001,r+.004),(.004,r+.0025),(.005,r+.001),(.002,r),(-.006,r)],0xa4aaaf,46)
            trim.lathe(start,G.Y,[(-.012,r+.006),(-.003,r+.006),(.001,r+.005),(-.001,r+.003)],0x29292b,44)
    append_part(body,'Cup',cup);append_part(body,'Trim',trim)
    # The donor exhaust is open but polished all the way to the end tank.
    # Leave the existing rolled lip; only grade its recessed surfaces.
    for p,n,uv,ix,c in body['Shell','Exhaust']:
        radial=p-np.array([-.552,0,.2935])
        interior=(n[:,0]*radial[:,0]+n[:,2]*radial[:,2])<-.016
        c[interior,:3]=[.12,.114,.111]
    roadfleet.plate(body,'JZA 80',(plate[3]+11)*.001,plate[0]*.001,plate[1]*.001,plate[2]*.001,0)

def gauges(body,bumper):
    # Fit live instruments in the centres of the donor's metal bezels.
    # Skip the baked speed and RPM needles. The live game needles rotate
    # about local +Y and must clear the donor gauge glass throughout.
    A.fits[S]=fitment.Fit({},cockpit,kit,nose=bumper-1.275,axis=-1)
    base_dial=A.dial
    def aligned(m,g,p,r,colour,kind,maximum,steps,redline):
        if kind=='Speed':
            base_dial(m,g,Vector((-.258,.397,.781)),.040,0xffdfac,kind,maximum,steps,redline)
            base_dial(m,g,Vector((-.485,.397,.781)),.040,0xffdfac,'Fuel',1,4)
        else:
            base_dial(m,g,Vector((-.371,.419,.806)),.042,0xffdfac,kind,maximum,steps,redline)
    try:
        A.dial=aligned
        return A.equipment(S,body,bumper)
    finally:A.dial=base_dial
def build(path,out):
    out.mkdir(exist_ok=True,parents=True)
    G.DEST=G.SOURCE=out
    P.CAR_TEX=out/'CarMaps';P.CAR_TEX.mkdir(exist_ok=True)
    g=load(path)
    maps,credit=textures(path,out)
    bumper=calibrate(g)
    body,pivots=assemble(g,maps)
    finishing(g,body,pivots)
    optics(body)
    P.occlusion(body)
    for (node,k),parts in body.items():
        if not parts:continue
        typ=k.split('@')[0]
        section='Body'
        if node.startswith('OEM'):section='Road wheels'
        elif node=='Steering' or typ in ('Hand','Interior'):section='Cabin'
        elif typ in ('Cluster','Low','Stop','Back','Strip','Cup','Position','Indicator','Clear'):section='Lamps'
        elif typ=='Glass':section='Glass'
        P.make_mesh(node+' '+k,k,parts,pivots.get(node,(0,0,0)),section)
    speed,rpm=gauges(body,bumper)
    pane=A.screen(S,body)
    record=dict(bumper=round(bumper,6),pane=pane,speed=speed,rpm=rpm)
    (out/'Assembly.json').write_text(json.dumps(record,default=float,indent=2)+'\n')
    (out/'Rig.json').write_text(json.dumps(dict(cockpit=cockpit,kit=kit,low=front,tail=tail,twin=twin,plate=plate),indent=2)+'\n')
    wetkit.glass[S]=pane
    wetkit.build(S)
    scene=bpy.context.scene
    scene['reference_m']=list(A.cars[S].metres);scene['front_bumper']=bumper
    txt=bpy.data.texts.new('CREDITS');txt.write(json.dumps(credit,ensure_ascii=False,indent=2)+'\n')
    txt.write('CC BY-NC 4.0. Original 1997 A80 geometry by Pooya_dh. Recalibrated for the existing 1993 RZ chassis, left-hand cockpit, body and factory wing split, calibrated projectors and separate five-function glass lamps, live gauges and wipers, kit pivots and axles by SimGT.\n')
    spindle.register(S,A.cars[S].metres)
    G.save(S)
    coach_layers.bake(S,list(detail.load(S,out)),out)
    for suffix in ('',*detail.levels):
        parts=list(detail.load(S+suffix,out))
        for key,k,q,v,i in parts:
            assert np.isfinite(v['n']).all() and np.linalg.norm(v['n'],axis=1).min()>.9,(key,'normal')
            assert np.isfinite(v['p']).all() and i.max()<len(v),(key,'indices')
        print(suffix or 'High',len(parts),'parts')
if __name__=='__main__':
    opts=argparse.ArgumentParser()
    opts.add_argument('--out',required=True,type=Path)
    opts.add_argument('--source',default=src,type=Path)
    z=opts.parse_args()
    build(z.source,z.out.resolve())
