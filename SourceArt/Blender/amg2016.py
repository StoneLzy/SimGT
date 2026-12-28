"""Private artist-supplied 2016 Mercedes-AMG GT to existing SimGT C190 rig.
Keep the 2016 exterior and unaltered cabin donor attribution. The separate
GT R cockpit module is required in addition to the user's exterior.
"""
from pathlib import Path
import sys,struct,json,hashlib,argparse
from collections import defaultdict
import numpy as np
sys.path[:0]=['SourceArt/Blender','SourceArt','SourceArt/Vehicles']
import bpy,geometry as G,production as P,detail,coach_layers as C,assembly as A
import roadfleet,wetkit,spindle,fitment
from roadparts import islands
from mathutils import Vector
S='AMGGT16'
src=Path.home()/'Downloads'/'mercedes-benz_amg_gt_2016.glb'
signature='d31c69b2dddc2c5fb607b94089cdc8f3075c2a74d8004baa96c1795755c551f5'
size=(4546,1939,1288,2630,1680,1651,331,344,255,295)
metres=np.array(size)/1000
L,W,H,WB,TF,TR,RF,RR,WF,WR=metres
cockpit=(-.4255,-.11945,.766,1.021,.181,.287,.530)
def load(path,cache=None):
    assert hashlib.sha256(path.read_bytes()).hexdigest()==signature,'Use original 2016 artist GLB'
    G.reset()
    if cache:
        def parts():
            for p in sorted(cache.glob('Object_*.npz')):
                z=np.load(p)
                yield int(p.stem.split('_')[-1]),z['p'],z['n'],z['uv'],z['i']
    else:
        bpy.ops.import_scene.gltf(filepath=str(path),import_pack_images=True,merge_vertices=False)
        bpy.context.view_layer.update()
        def parts():
            for o in bpy.context.scene.objects:
                if o.type=='MESH':yield int(o.name.split('_')[-1]),*P.geometry(o)
    geom={}
    for j,p,n,u,i in parts():
        p[:,:2]*=-1;n[:,:2]*=-1
        # Thirteen exterior view directions reveal reversed source winding
        # on the rear screen, grille star, rotor faces and LED inserts.
        # Correct normals *and* triangle facing for one-sided game passes.
        if j in (7,18,20,22,24,33,36,37,39,40,41,48,54,55,58,68,70,83,105,
                 123,127,128,132,133,134,135,139,143,144,148,149,150,151,
                 155,158,163,164,165,166,170,173,178,179,180,181):
            n*=-1;i=i[:,::-1].copy()
        geom[j]=(p,n,u,i,np.ones((len(p),4),np.float64))
    G.reset()
    return geom
def calibrate(geom):
    front,back=(np.mean([A.box(geom[j][0])[0] for j in pair],0) for pair in ((121,137),(153,168)))
    mid=(front+back)*.5
    shell=geom[4][0]
    centre=A.box(shell)[0][0]
    top=max(geom[k][0][:,2].max()for k in (4,95))
    scale=WB/(front[1]-back[1])
    # Measure the full-width edge at the kerb height of the rear shoulders.
    # Extrema at the sill and in the door shut line are not fender stations.
    w=W/np.ptp(shell[:,0])
    floor=np.mean([geom[k][0][:,2].min() for k in (130,146,161,176)])
    h=H/(top-floor)
    print('calibration',centre,mid,scale,w,h,floor)
    ymin=min(geom[k][0][:,1].min() for k in (4,97,28,34,43))
    ymax=max(geom[k][0][:,1].max() for k in (4,41,99))
    source=[ymin,back[1],front[1],ymax]
    bumper=(ymax-mid[1])*scale
    dest=[bumper-L,-WB*.5,WB*.5,bumper]
    slope=np.diff(dest)/np.diff(source)
    print('stations',source,dest,'scale',slope)
    for j,(p,n,u,i,c) in geom.items():
        # Zero-angle wheel groups are measured in source coordinates below.
        if j>119:continue
        sy=slope[(p[:,1]>back[1]).astype(int)+(p[:,1]>front[1])]
        p[:,0]=(p[:,0]-centre)*w;p[:,2]=(p[:,2]-floor)*h
        p[:,1]=np.interp(p[:,1],source,dest)
        n[:,0]/=w;n[:,1]/=sy;n[:,2]/=h
        n[:]=P.normalized(n)
    shoulder=shell[(shell[:,2]>.293)&(shell[:,2]<.75)]
    shift=(shoulder[:,0].max()+shoulder[:,0].min())*.5
    ratio=W/np.ptp(shoulder[:,0])
    for j,(p,n,u,i,c) in geom.items():
        if j<=119:
            p[:,0]=(p[:,0]-shift)*ratio
            n[:,0]/=ratio
            n[:]=P.normalized(n)
    return bumper
def atlas(g):
    def mm(v):return ' '.join(str(round(1000*x)) for x in v)
    for j in sorted(g):
        if j>119:continue
        p,n,u,i,c=g[j]
        v,lo,hi=islands(p,i);count=np.bincount(v)
        print('INDEX',j,len(i),mm(p.min(0)),mm(p.max(0)),len(lo))
        for k in np.argsort(-count)[:12]:print(' ',k,count[k],mm(lo[k]),mm(hi[k]))


kit=(.316,.873,.158)
low=(.742,.634,1.788,.031,.031)
tail=(.552,.752,-2.130,.426,.752)
plate=(446,327,127,-2289,.166,0)
nose_plate=(300,328,108,2209,0.,0)
types={
    'Paint':[4,5,14,16,81],'Bottom':[26],'DarkRoof':[95],
    'Metal':[7,9,12,18,20,22,24,31,33,34,36,37,39,41,101],
    'Exhaust':[43],'Reflector':[72],'Clear':[64,66,73,85],
    'Trim':[10,28,40,44,52,53,55,75,79,82,97,99,109,111,113,119],
    'Glass':[103,105,107],'SideMirror':[83],
    'Cup':[54,56,57,59,60,61,62,68,70],
    'Low':[69],'Position':[46,58],'Indicator':[87],
    'Strip':[48],'Cluster':[77],'Signal':[50],
}
skip={29,89,90,92,93,115,117}
tints={**A.tints,'Paint':0xe1dfd9,'Metal':0xc5c9cb,'Exhaust':0xbec0bd,'Rim':0xb9bdc6,
       'Cluster':0xa51f26,'Strip':0x90151c,'Low':0xd3d4d7,'Position':0xb3bac6,
       'Reflector':0x861827,'Cup':0xa0a7aa,'Clear':0xffffff,'Indicator':0xb4b4b3,
       'Bottom':0x16181b,'DarkRoof':0x222831,'Glass':0x455667,'Signal':0x862026}
custom={
    7:0xb9bcbf,10:0x1e1f20,18:0x868b92,20:0x858b91,22:0x868b92,24:0x858b91,
    37:0x545860,40:0x17191b,44:0x100f12,53:0x3f4548,54:0x7d8589,
    55:0x262728,56:0x525659,57:0x666970,58:0xb0b7bb,60:0x939b9e,61:0x303335,
    68:0x666a6e,75:0x21191a,79:0x292b2d,82:0x181b1e,87:0xafadab,97:0x171a1e,99:0x1b2024,
    109:0x101113,111:0x121318,113:0x1a1b1e,
}
def recolour(g,kind,col=None):
    g[4][:]=np.array(G.rgba(tints[kind] if col is None else col))/255

def reduce(g,kind,j,mm=None):
    p,n,uv,f,c=g
    if len(f)<1280 or kind in ('Low','Rubber','Disc','Clear','Position') or j in (33,34,36,37,39,40,41):return g
    panel=kind in ('Glass','Paint','DarkRoof')
    badge=j in (9,10,12,101)
    if panel:error,normal=.36,.12
    elif badge:error,normal=.14,.002
    elif kind=='Rim':error,normal=.385,.011
    elif kind=='Caliper':error,normal=.72,.0037
    elif kind=='Cluster' or j==48:error,normal=.52,.014
    elif j==79:error,normal=.32,.004
    elif j==68:error,normal=.68,.002
    elif kind=='Exhaust':error,normal=.41,.022
    else:error,normal=.69,.023
    if mm is not None:error=mm
    pos=np.ascontiguousarray(p,'f4')
    attrs=np.ascontiguousarray(n,'f4')
    weights=np.full(3,normal,'f4')
    lock=np.zeros(len(p),np.uint8)
    lock[np.r_[pos.argmin(axis=0),pos.argmax(axis=0)]]=C.FIX
    if kind=='Paint' and j==4:
        shoulder=np.flatnonzero((p[:,2]>.293)&(p[:,2]<.750))
        lock[shoulder[np.argmin(pos[shoulder,0])]]=C.FIX
        lock[shoulder[np.argmax(pos[shoulder,0])]]=C.FIX
    ix=np.ascontiguousarray(f.ravel(),np.uint32)
    # Real split outlines, no UV interpolation across a door or emblem.
    out=np.empty_like(ix)
    num=C.decimate(out,ix,pos,attrs,weights,lock,.001*error,False)
    if num<3 or num>=len(ix)*.955:return g
    ids,first,inv=np.unique(out[:num],return_index=True,return_inverse=True)
    order=np.argsort(first);k=ids[order]
    assert np.isfinite(n[k]).all()
    return p[k],n[k],uv[k],np.int32(np.argsort(order)[inv.ravel()].reshape(-1,3)),c[k]

def makebody(g,body):
    codes={j:kind for kind,keys in types.items() for j in keys}
    assert set(k for k in g if k<120)==set(codes)|skip
    for j in sorted(codes):
        kind=codes[j];raw=g[j]
        p,n,u,i,c=raw
        recolour(raw,kind,custom.get(j))
        if j==83:
            for sign in (-1,1):
                m=p[:,0]*sign>0
                uv=p[m][:,[0,2]]
                u[m]=(uv-uv.min(0))/np.ptp(uv,axis=0)
        elif j==43:
            # Keep rolled chrome lip and blacken only the inward-facing tube.
            x,y,z=p.T
            centre=np.column_stack((x-np.sign(x)*.564,z-.338))
            inside=(centre*n[:,[0,2]]).sum(1)<-.006
            c[inside,:3]*=.135
            c[y>-2.149,:3]*=.235
        elif j==77:
            # Upper and lower red guides frame the line of individual LEDs.
            # Keep the smoked reflector where the guide curves away laterally.
            z=p[:,2]
            mask=np.clip((np.abs(z-.752)-.008)/.012,0,1)
            c[:,:3]*=(.36+.64*mask)[:,None]
        elif j==68:
            # Thirty real pressings per projector. Preserve staggered annuli.
            c[:,:3]*=.79+.18*np.cos((p[:,1:2]-1.70)*1160)
        if j==10:c[:,:3]*=.63
        m=reduce(raw,kind,j)
        body['Shell',kind].append(m)
        print('part',j,kind,len(i),len(m[3]))

def wheels(g,body,pivots):
    used=set()
    for i,(rim,disc,tyre,cap) in enumerate([(121,123,130,132),(137,139,146,148),
                                             (168,170,176,178),(153,155,161,163)]):
        front=i<2;sgn=-1 if i%2==0 else 1
        radius,width,track=(RF,WF,TF) if front else (RR,WR,TR)
        pivot=np.array([sgn*track*.5,(1 if front else -1)*WB*.5,radius])
        name='OEM'+str(i)
        pivots[name]=pivot
        # The artist centres tyres, spokes and rotors at different origins.
        # Use bead radii and the wheel barrel for their own centreline.
        tyre_c,tyre_s=A.box(g[tyre][0])
        rim_c,rim_s=A.box(g[rim][0])
        rotor_c,rotor_s=A.box(g[disc][0])
        scale=2*radius/tyre_s
        scale[0]=width/tyre_s[0]
        def put(j,kind,col=None):
            raw=g[j];p,n,u,t,c=raw
            used.add(j)
            recolour(raw,kind,col)
            if j==tyre:
                p[:]=(p-tyre_c)*scale+pivot
                n[:]=P.normalized(n/scale)
                c[:,:3]*=(.94+.058*np.sin(np.arctan2(p[:,1:2]-pivot[1],p[:,2:3]-pivot[2])*120))
            else:
                # Keep the barrel close to the shoulder. Preserve the
                # width and depth of the brake caliper in the wheel well.
                centre=rim_c if kind=='Rim' else rotor_c
                sc=scale.copy()
                sc[0]=min(1.269,width*.935/rim_s[0])
                offset=np.array([sgn*(width*.5-rim_s[0]*sc[0]*.5-.004),0.,0.])
                p[:]=(p-rim_c)*sc+offset+pivot
                p[:,1:]+=(rim_c[1:]-centre[1:])*sc[1:]
                n[:]=P.normalized(n/sc)
            m=reduce(raw,kind,j)
            body[name,kind].append(m)
            print('part',j,kind,len(t),len(m[3]))
        put(rim,'Rim')
        put(tyre,'Rubber')
        put(disc,'Disc')
        put(disc+2,'Caliper',0xb83724)
        put(disc+3,'Caliper',0x363840)
        put(disc+4,'Caliper',0x777a7e)
        if front:put(disc+5,'Caliper',0x555760)
        for j,col in enumerate((0x333337,0xadb3b8,0x1b1b1f,0xcbced4)):put(cap+j,'Rim',col)
    assert set(k for k in g if k>119)==used


def credits(path):
    with path.open('rb') as f:
        f.seek(12)
        return json.loads(f.read(struct.unpack('<II',f.read(8))[0]))['asset']['extras'].copy()

def build(path,cabin,out,cache=None):
    import c190
    out.mkdir(exist_ok=True,parents=True)
    G.DEST=G.SOURCE=out
    assert cockpit==c190.COCKPIT
    g=load(path,cache)
    bumper=calibrate(g)
    donor=c190.original(cabin)
    body=c190.cockpit(donor)
    # Clearance for the frameless pre-facelift side panes. Only pull the
    # B-pillar liner inward, not the steering rack, door or seat bolsters.
    for p,n,u,i,c in body['Shell','Interior@AMGGT_6']:
        x,y,z=p.T
        def ramp(t):
            a=np.clip(t,0.,1.)
            return a*a*(3-2*a)
        w=ramp((np.abs(x)-.58)/.085)*ramp((z-.795)/.082)*ramp((-y-.03)/.27)*ramp((y+1.51)/.19)
        p[:,0]-=np.sign(x)*w*.023
    # Part 119 is the static windscreen scuttle between bonnet and
    # windscreen. Only articulated wipers 115/117 are replaced.

    pivots={'Steering':np.array(cockpit[:3])}
    makebody(g,body)
    wheels(g,body,pivots)
    roadfleet.plate(body,'GT',(plate[3]+11)*.001,plate[0]*.001,.324,.124,plate[4])
    roadfleet.plate(body,'GT',(nose_plate[3]-15)*.001,nose_plate[0]*.001,.325,.105,0,True)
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
    assert tuple(A.cars[S].size)==size
    A.fits[S]=fitment.Fit({},cockpit,kit,nose=bumper-WB/2,axis=-1)
    speed,rpm=A.equipment(S,body,bumper)
    # A forward glass screen fit should never ingest a sloped side window.
    pane=A.screen(S,{('Shell','Glass'):[body['Shell','Glass'][0]]})
    record=dict(bumper=round(bumper,6),pane=pane,speed=speed,rpm=rpm)
    (out/'Assembly.json').write_text(json.dumps(record,default=float,indent=2)+'\n')
    (out/'Rig.json').write_text(json.dumps(dict(cockpit=cockpit,kit=kit,low=low,tail=tail,plate=plate,front=nose_plate),indent=2)+'\n')
    wetkit.glass[S]=pane
    wetkit.build(S)
    scene=bpy.context.scene
    scene['reference_m']=list(metres);scene['front_bumper']=bumper
    ext,interior=credits(path),credits(cabin)
    ext.update(sha256=signature,localFile=P.CRED[S]['localFile'],file='',localOnly=True,
        origin=P.CRED[S]['origin'],
        adaptationLicense=P.CRED[S]['adaptationLicense'],changes=P.CRED[S]['changes'])
    (out/'Credit.json').write_text(json.dumps(ext,indent=2)+'\n')
    txt=bpy.data.texts.new('CREDITS')
    for item in (ext,interior):txt.write(json.dumps(item,ensure_ascii=False,indent=2)+'\n')
    scene['rolling_registration']='2016 AMG GT OEM axle references and individual centred hubs'
    G.save(S)
    C.bake(S,list(detail.load(S,out)),out)
    for suffix in ('',*detail.levels):
        parts=list(detail.load(S+suffix,out))
        for key,k,q,v,i in parts:
            assert np.isfinite(v['n']).all() and np.linalg.norm(v['n'],axis=1).min()>.9,(key,'normal')
            assert np.isfinite(v['p']).all() and i.max()<len(v),(key,'indices')
        print(suffix or 'High',len(parts),'parts')
if __name__=='__main__':
    opts=argparse.ArgumentParser()
    opts.add_argument('--out',required=True,type=Path)
    opts.add_argument('--maps',type=Path,default=P.CAR_TEX)
    opts.add_argument('--source',default=src,type=Path)
    opts.add_argument('--cabin',default=Path.home()/'Downloads'/'2017_mercedes-benz_amg_gt_r.glb',type=Path)
    z=opts.parse_args()
    P.CAR_TEX=z.maps.resolve()
    build(z.source,z.cabin,z.out.resolve())
