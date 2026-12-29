"""Rig the owner's three original closed-cockpit prototypes in Blender 4.5.

Run from the project root using .work/py SourceArt/Blender/prototypes.py
<model> --out <folder>. The original GLBs stay local. Embedded credits and
SHA-256 are preserved in the .blend and per-model Credit.json. The Porsche
adaptation retains CC BY-NC-SA 4.0. No texture or mesh is fetched online.
"""
import argparse,hashlib,json,sys,struct
from pathlib import Path
from collections import defaultdict
from types import SimpleNamespace
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
sys.path[:0]=['SourceArt/Blender','SourceArt','SourceArt/Vehicles']
import bpy, geometry as G, production as P, assembly as A, spindle
import detail,coach_layers,fitment
from roadparts import islands

sources={
'Mazda787B':('mazda_787b__www.vecarz.com.glb','9060f5dbc22ea4d15fd8a65e709d54d578872cd0a0a8af62327db604f284f7b9',
  'bdcfed4f59f54afebc817960312612c6',163,106918),
'Ferrari499P':('2024_ferrari_499p.glb','ea6bc2af40412a28f6f3de7143c63b1f6127aecc9969321df0e9ea47ed36ab8a',
  'bed18b70ae904a3792a316d9327d5942',160,464150),
'Porsche963':('2023_porsche_963_lmdh_racecar_no.5.glb','e1e4d26a2ba9c68581f5650c0e27e905f914886f908659c7b7b780193e88a7e7',
  '0b46fea1c4484a0c887bd0b9aac86f5d',39,339531)}
# Physical dimensions including the unloaded nominal slick. Steering pivots
# and tyre tracks are chassis-space measurements, not animation keyframes.
sizes={'Mazda787B':(4782,1994,1003,2662,1534,1504,320,355,300,355),
       'Ferrari499P':(5073,2000,1055,3148,1607,1621,355,355,310,340),
       'Porsche963':(5100,2000,1060,3148,1634,1613,355,355,310,340)}
tyres={'Mazda787B':(134,152,141,159),'Ferrari499P':(20,22,28,12),'Porsche963':(27,28,29,30)}
skin={'Mazda787B':(2,78,87,96,113),'Ferrari499P':(144,),'Porsche963':(19,)}
profiles={'Mazda787B':(.96, .792,.143,.177,.470, .295,.83,.069),
          'Ferrari499P':(.972,.734,.109,.005,.471, .176,.91,.073),
          'Porsche963':(1.115,.754,.116,.011,.456,.169,.90,.071)}
helm={'Mazda787B':(.15186,.82225,.56915),'Ferrari499P':(-.145,.613,.534),
      'Porsche963':(-.165,.647,.616)}
def original(name,path):
    raw=path.read_bytes()
    fn,digest,identifier,nobj,ntri=sources[name]
    if hashlib.sha256(raw).hexdigest()!=digest:raise ValueError('Wrong local original for '+name)
    length=struct.unpack_from('<I',raw,12)[0]
    meta=json.loads(raw[20:20+length])
    note=meta['asset']['extras'].copy()
    assert note['source'].endswith(identifier)
    note.update(localFile=fn,sha256=digest,localOnly=True,file='',
        origin='Supplied local GLB. Attribution and licence transcribed from asset.extras. Underlying model provenance is not verified. Local non-commercial preview only. Do not redistribute.',
        changes='Metric fitment, wheel hubs, slicks and static brake groups, material and UV separation, original mirror and lamp apertures, instrument screen, steering, wet-weather sweep, adjustable original rear wing, occlusion, Blender rebuild and four runtime levels.')
    note['adaptationLicense']=note['license'].split('(')[1].rstrip(')').replace('http://','https://')
    def maps(dest,labels):
        for j in sorted(labels):
            view=meta['bufferViews'][meta['images'][j]['bufferView']]
            start=28+length+view.get('byteOffset',0)
            payload=raw[start:start+view['byteLength']]
            assert payload.startswith(b'\x89PNG\r\n\x1a\n')
            (dest/(name+'_'+str(j)+'.png')).write_bytes(payload)
    return note,maps

def read(name,path):
    G.reset()
    bpy.context.preferences.filepaths.use_scripts_auto_execute=False
    bpy.ops.import_scene.gltf(filepath=str(path.resolve()),import_pack_images=True,merge_vertices=False)
    bpy.context.view_layer.update()
    pieces=[]
    for ob in bpy.context.scene.objects:
        if ob.type!='MESH':continue
        p,n,u,f=P.geometry(ob)
        # The three originals all point down the Blender -Y axis in 1/100 m.
        # Rotate about up. Never reflect: race numbers, pit markings and
        # steering controls must stay legible from their own side of the car.
        pieces.append((p*[-100.,-100.,100.],n*[-1,-1,1],u,f))
    G.reset()
    assert (len(pieces),sum(len(g[3])for g in pieces))==sources[name][-2:]
    return pieces

def smooth(x):
    t=np.clip(x,0.,1.);return t*t*(3-2*t)
def centre(p):return (p.min(0)+p.max(0))*.5
def clan(f):
    # Retain vertex splits along real seams. The Ferrari's inner and outer
    # windscreen sheets share a boundary but not a set of glTF vertices.
    a=f.ravel();b=f[:,[1,2,0]].ravel()
    _,labels=connected_components(coo_matrix((np.ones(len(a),bool),(a,b)),shape=(f.max()+1,)*2),directed=False)
    return labels[f[:,0]]
def uv_position(p,faces):
    # Project in the plane of each raked lens with the same U orientation
    # on both sides. The mirror shader owns the single rearward reversal.
    uv=np.empty((len(p),2),'f')
    for take in faces:
        x,y,z=(p[take]-p[take].mean(0)).T
        t=np.c_[x+y*np.dot(x,y)/max(1e-10,np.dot(x,x)),z]
        uv[take]=(t-t.min(0))/np.maximum(1e-7,np.ptp(t,axis=0))
    return uv

class Rig:
    def __init__(self,name,rows):
        self.name=name;self.rows=rows
        self.parts=defaultdict(list)
        size=self.size=np.asarray(sizes[name])*.001
        l,w,h,wb,*_=size
        overhang,*pose=profiles[name]
        self.bumper=.5*wb+overhang
        hubs=np.array([centre(rows[j][0])for j in tyres[name]])
        fy,ry=hubs[:2,1].mean(),hubs[2:,1].mean()
        shell={'Mazda787B':[*range(116),160,161,162],'Ferrari499P':range(33,160),'Porsche963':range(27)}[name]
        panels=np.vstack([rows[j][0]for j in skin[name]])
        source=np.vstack([rows[j][0]for j in shell])
        self.orig=np.array([source[:,1].min(),ry,fy,source[:,1].max()])
        self.dest=np.array([self.bumper-l,-wb*.5,wb*.5,self.bumper])
        self.scale=np.diff(self.dest)/np.diff(self.orig)
        # Unloaded contact from the tyre as supplied, not the low point
        # of the plank or the vertical tip of a radio antenna.
        self.floor=np.mean([rows[j][0][:,2].min()for j in tyres[name]])
        self.vertical=h/(panels[:,2].max()-self.floor)
        self.width=1;self.offset=0
        for _ in range(4):
            q=self.fit(panels)
            side=panels[(q[:,2]>.293)&(q[:,2]<.75),0]
            self.width=w/np.ptp(side)
            self.offset=(side.min()+side.max())*.5
        self.pivots={'Steering':self.fit(np.array([helm[name]]))[0]}
        self.cockpit=tuple(round(float(v),6)for v in (*self.pivots['Steering'],*pose[:4]))
        self.kit=tuple(pose[4:])
        print(name,'fit',self.orig,self.scale,self.width,self.floor,self.vertical,self.cockpit,flush=True)
    def fit(self,points):
        x,y,z=points.T
        y=np.interp(y,self.orig,self.dest)
        x=(x-self.offset)*self.width;z=(z-self.floor)*self.vertical
        # The originals have parked tyre camber / different overall scales.
        # Open the fender crowns after axle registration, with smooth returns
        # into the nose and shoulder. No cutting, stretching UVs or re-facing.
        front=y>=0
        dy=np.abs(np.abs(y)-.5*self.size[3])
        df,dr={'Mazda787B':(.021,.005),'Ferrari499P':(.112,.065),'Porsche963':(.076,.042)}[self.name]
        lift=np.where(front,df,dr)*smooth((abs(x)-.422)/.214)*smooth((z-.265)/.294)
        z+=lift*smooth((.970-z)/.205)*smooth((.64-dy)/.407)
        # Preserve the standard shoulder datum also at the outer floor lip
        # and the rear end fence. The two original glTF undertrays are wider
        # than the body. Taper the transition, never clamp a folded edge.
        if self.name=='Mazda787B':
            apron=.058*smooth((.279-z)/.194)
            plate=.034*smooth((-y-1.816)/.098)*smooth((z-.485)/.104)
            x*=1.-np.maximum(apron,plate)*smooth((abs(x)-.742)/.238)
        if self.name=='Ferrari499P':
            apron=.033*smooth((.293-z)/.131)
            x*=1.-apron*smooth((abs(x)-.766)/.209)
        return np.c_[x,y,z]
    def transform(self,p,n):
        q=self.fit(p)
        e=.000017
        # The Jacobian of the registration also transforms the donor's
        # split normals. Preserve foil highlights across paint boundaries.
        grad=[(self.fit(p+t)-self.fit(p-t))/(2*e)for t in np.eye(3)*e]
        # At the bumper the outermost sample is on a one-sided boundary.
        grad[1][:,1]=self.scale[np.searchsorted(self.orig[1:3],p[:,1])]
        basis=np.stack(grad,axis=1)
        assert np.linalg.det(basis).min()>.10
        r=np.linalg.solve(basis,n[:,:,None])[:,:,0]
        return q,P.normalized(r)
    def data(self,j,mask=None):
        p,n,u,f=self.rows[j]
        if mask is None:return p.copy(),n.copy(),u.copy(),f.copy()
        ids,rev=np.unique(f[mask],return_inverse=True)
        assert len(ids),(self.name,j)
        return p[ids],n[ids],u[ids],np.int32(rev.reshape(-1,3))
    def append(self,node,material,data,tint=None):
        p,n,u,f=data
        if isinstance(material,tuple):material=material[0]+'@'+self.name+'_'+str(material[1])
        if tint is None:tint=0xffffff if '@'in material else A.tints.get(material,0x343438)
        c=np.tile(np.asarray(G.rgba(tint),'f')/255.,(len(p),1))
        self.parts[node,material].append((p,n,u,f,c))
    def take(self,j,material,tint=None,mask=None,node='Shell',adjust=None):
        p,n,u,f=self.data(j,mask)
        p,n=self.transform(p,n)
        if adjust:adjust(p,n,u,f)
        if material in ('Mirror','SideMirror','Telemetry'):
            faces=[np.arange(len(p))] if material!='SideMirror'else [np.flatnonzero(p[:,0]*s>0)for s in (-1,1)]
            u=uv_position(p,faces)
            if material!='Telemetry':u=.024+.952*u
        self.append(node,material,(p,n,u,f),tint)
    def tags(self,j):
        p,_,_,f=self.rows[j]
        return islands(p,f)
    def split(self,j,picks,remaining):
        rest=np.ones(len(self.rows[j][3]),bool)
        for mask,kind in picks:
            assert not np.any(mask&~rest),(j,kind)
            rest&=~mask
            if not mask.any() or kind is None:continue
            tag=kind if isinstance(kind,dict)else {'material':kind}
            self.take(j,mask=mask,**tag)
        if rest.any() and remaining is not None:
            tag=remaining if isinstance(remaining,dict)else {'material':remaining}
            self.take(j,mask=rest,**tag)

    def wheels(self):
        l,w,h,wb,tf,tr,rf,rr,wf,wr=self.size
        for k,index in enumerate(tyres[self.name]):
            p,n,u,f=self.rows[index]
            sign=(-1,1)[k%2];front=k<2
            node='OEM'+str(k)
            radius=rf if front else rr
            pivot=np.array([sign*(tf if front else tr)*.5,wb*(.5 if front else -.5),radius])
            self.pivots[node]=pivot
            # The 499P and 963 were authored at up to three degrees of
            # static camber. Measure the bead and straighten the whole axle
            # with one affine map before applying the game's live alignment.
            raw=centre(p);local=(p-raw)*1000
            fit=spindle.fit(local,f)
            if fit is None:raise ValueError((self.name,k,'no complete beads'))
            frame=spindle.frame(local,fit)
            cx=centre(frame)[0]
            factor=radius/np.linalg.norm(frame[:,1:],axis=1).max()
            scale=np.array([(wf if front else wr)/np.ptp(frame[:,0]),factor,factor])
            shift=spindle.frame(np.zeros((1,3)),fit)[0]
            basis=(spindle.frame(np.eye(3),fit)-shift)*scale
            inv=np.linalg.inv(basis.T)
            def add(j,mat,tint=None,mask=None):
                a,b,t,faces=self.data(j,mask)
                v=(spindle.frame((a-raw)*1000,fit)-[cx,0,0])*scale
                self.append(node,mat,(v+pivot,P.normalized(b@inv),t,faces),tint)
            if self.name=='Mazda787B':
                code=(124,142,135,153)[k]
                add(index,('Rubber',60));add(code,('Disc',55))
                add((116,118,117,119)[k],('Caliper',53))
                for j in range(code+(4 if front else 2),index):
                    if j in (138,156):add(j,'Rim',0x9a948d)
                    else:add(j,('Rim',59))
            elif self.name=='Ferrari499P':
                # Index 13 repeats 10 to within a micron. Indices 8/9 etc.
                # are zero-opacity motion-blur proxies, not a second wheel.
                add(index,('Rubber',7));add((17,21,27,11)[k],('Disc',6))
                call=(4,6,2,0)[k]
                add(call,('Caliper',0));add(call+1,'FixedBobbins',0x25272b)
                for j in ((18,19),(23,26),(30,29),(10,14))[k]:add(j,('Rim',5))
            else:
                # The 963 uses a single welded wheel assembly and atlas.
                # Recover intact sidewall, tread and annulus charts before
                # assigning the rubber, spinning rim and braking surfaces.
                tag=clan(f)
                radial=np.linalg.norm(frame[:,1:],axis=1)
                rmax=np.zeros(tag.max()+1)
                np.maximum.at(rmax,tag,radial[f].max(1))
                tyre=rmax[tag]>290
                groups,lo,hi=islands(p,f)
                spread=(hi-lo)*1000
                plate=(spread[:,0]<.071*1000)&(spread[:,1]>230)&(spread[:,1]<400)
                rotor=plate[groups]
                assert not (tyre&rotor).any() and rotor.sum()>=300
                add(index,('Rubber',30),mask=tyre)
                add(index,('Rim',30),mask=~(tyre|rotor))
                add(index,('Disc',30),mask=rotor)
                add(32+k*2,'Caliper',0x5d5f66)
                # Keep the fine cutout letters on the matching fixed carrier.
                add(31+k*2,('Badges',33))
                self.parts[node+' Inscription',('Badges@'+self.name+'_33')]=self.parts.pop((node,'Badges@'+self.name+'_33'))
                self.pivots[node+' Inscription']=pivot
            self.recenter(node,pivot)
    def recenter(self,node,pivot):
        # The Mazda's left rear hub and the Ferrari's complete rim assemblies
        # were drawn off the tyre's axis. Register the measured bead circles
        # independently. Keep asymmetric valves and nut details untouched.
        groups=defaultdict(list)
        for (parent,surface),pieces in self.parts.items():
            if parent==node or parent==node+' Inscription':
                groups[surface.split('@')[0]].extend(pieces)
        def solve(items):
            q=np.vstack([p for p,*_ in items])
            offset=np.cumsum([0]+[len(p) for p,*_ in items])
            ix=np.vstack([entry[3]+d for entry,d in zip(items,offset)])
            fit=spindle.fit((q-pivot)*1000,ix)
            if fit is None:raise ValueError((self.name,node,'missing machined ring'))
            return fit
        def apply(items,fit):
            shift=spindle.frame(np.zeros((1,3)),fit)[0]
            basis=spindle.frame(np.eye(3),fit)-shift
            inv=np.linalg.inv(basis.T)
            for p,n,*_ in items:
                p[:]=pivot+spindle.frame((p-pivot)*1000,fit)*.001
                n[:]=P.normalized(n@inv)
        rim=groups['Rim']
        brake=[*groups['Disc'],*groups['Caliper'],*groups['FixedBobbins'],*groups['Badges']]
        bearing=solve(groups['Disc'])
        if self.name=='Mazda787B':
            if node=='OEM2':apply(rim+brake,bearing)
            return
        apply(rim,solve(rim))
        apply(brake,bearing)
    def red_lens(self,j,mask=None):
        # Only the exterior faces of the original red moulding. The backing
        # and lateral return must not be rendered as three superposed glazes.
        p,n,u,f=self.data(j,mask)
        a,b,c=p[f].transpose(1,0,2)
        normal=P.normalized(np.cross(b-a,c-a))
        sel=normal[:,1]<-.115
        assert sel.any()
        ids,tri=np.unique(f[sel],return_inverse=True)
        q,r=self.transform(p[ids],n[ids])
        q[:,1]-=.00165
        self.append('Shell','ClearRed',(q,r,u[ids],tri.reshape(-1,3)),0xa6191c)
    def mazda(self):
        t=self.take
        # 14-16 are unbuckled belt duplicates, 54-58 are equivalent inner
        # glazing and 61-77 are a second low-resolution cockpit.
        t(0,('Badges',0));t(1,('Trim',1))
        t(2,('Wrap',4));t(3,'Carbon',0x2a2d2e);t(4,('Trim',6))
        t(5,('Exhaust',1));t(6,('Trim',1));t(7,'Carbon',0x272728)
        t(8,'Clear',0xcbd9de);t(9,('Wrap',9));t(10,('Metal',1))
        t(11,'Bottom',0x212126);t(12,'Seal',0x16181a);t(13,('Wrap',9))
        for j in (17,20,27,28,29,30,31,32,34,39,40,41,42,43,44):t(j,('Interior',13))
        t(18,('Interior',16));t(19,('Interior',17))
        for j in (21,22,37,48,79,88):t(j,'Carbon',0x292b2e)
        for j in (23,25,45,46,49,80,89):t(j,'Interior',0x252729)
        t(24,('Interior',26));t(26,'Interior',0x3d5542)
        t(33,'Telemetry')
        t(35,('Interior',32));t(36,('Interior',34))
        for j in (38,47,50,51,52,53,82,84,91,93):t(j,('Trim',6))
        t(59,('Hand',40),node='Steering');t(60,('Hand',41),node='Steering')
        for j in (78,87,96,113):t(j,('Wrap',9))
        for j in (81,90):t(j,('Interior',44))
        for j in (83,92):t(j,('Trim',1))
        for j in (85,94,160):t(j,'Glass')
        for j in (86,95):t(j,'Seal',0x151619)
        for j in (97,98,99):t(j,('Indicator',47))
        t(100,'Stop',0xac1119)
        self.red_lens(100)
        for j in (101,104):t(j,'Low',0xe7d8ad)
        for j in (102,105,108):t(j,('Metal',47))
        for j in (103,106):t(j,'Low',0xf0ebe3)
        t(107,('Trim',52));t(109,'Back',0xe1dcd4)
        for j in (110,111):t(j,('Trim',47))
        t(112,'SideMirror')
        # The wing is a single mesh with separate UV seams for each plate.
        # Detach just the aerofoil and its trim without opening the end caps.
        wing=clan(self.rows[114][3])
        self.split(114,[(np.isin(wing,[2,3,4,6,7]),('Factory',9))],('Wrap',9))
        t(115,'FactoryBase',0x393939)
        for j in (120,121,122,123):t(j,('Trim',6))
        t(161,'Trim',0x252728);t(162,'SweepA',0x242529)
    def ferrari(self):
        t=self.take
        t(33,'Trim',0x28282b);t(34,'SweepA',0x262629)
        for j in (35,36):t(j,'Strip',0x931e19)
        # The telemetry substrate is attached to the actual steering mesh.
        # Leave the baked speed and gear overlays and second LOD stack out.
        for j,atlas in ((37,13),(38,14),(39,16),(40,18),(41,20),(42,22),(44,24)):
            t(j,('Hand',atlas),node='Steering')
        t(43,'Telemetry',node='Steering')
        for j in range(45,70):
            tag=(j in (47,59,63,65,66,67,68))
            t(j,'Hand',0x545761 if tag else 0x713625 if j in (58,60,61,62,69)else 0x306445,node='Steering')
        for j in (94,95):t(j,('Badges',31),node='Steering')
        t(96,('Interior',32))
        for j in range(97,102):t(j,'Interior',0x314f39)
        t(108,('Interior',35));t(109,'Carbon',0x212225)
        t(110,('Interior',36));t(111,'Carbon',0x292b2c)
        t(112,'Mirror')
        for j in (113,114):t(j,('Interior',30))
        for j in (134,136,137,143,144,146):t(j,('Wrap',39))
        # Keep the metallic rolled outlet on either side of the fin. Its
        # recessed inner sleeve and cap have dark, non-reflecting surfaces.
        p,n,u,f=self.rows[135]
        radial=np.c_[abs(p[:,0])-.19135,p[:,2]-(.451+.037*(p[:,1]+1.626))]
        facing=(radial*np.c_[n[:,0]*np.sign(p[:,0]),n[:,2]]).sum(1)
        shell=(facing[f].mean(1)>.004)|(np.linalg.norm(radial[f],axis=2).mean(1)>.0188)
        self.split(135,[(shell,('Exhaust',39))],('Trim',39))
        t(145,("Trim",39))
        t(138,('Cup',41))
        # 64 untextured packages. Fit the aperture coordinates individually
        # to the measured projected extent of each diode instead of forcing
        # the skewed banks into a shared square lattice. Preserve all vertices.
        def diode(p,n,u,f):
            faces,lo,hi=islands(p,f)
            assert np.all((hi-lo)[:,0]>.008)
            for k,(a,b) in enumerate(zip(lo,hi)):
                v=np.unique(f[faces==k])
                u[v]=((p[v]-a)/(b-a))[:,[0,2]]
        for j in (139,140,141,142):t(j,'Low',0xecf3fb,adjust=diode)
        tag,_,_=self.tags(147)
        self.split(147,[(tag==1,('Factory',39))],('Wrap',39))
        for j in (148,149,150,151,152,153,154):t(j,('Trim',43))
        for j in (155,156,157):
            # The glazing is a closed solid. SimGT shades both sides of its
            # thin exterior shell, so the inner return must not tint it again.
            exterior=clan(self.rows[j][3])%2==0
            t(j,'Clear'if j==155 else 'Glass',0xcfdbe5,mask=exterior)
            if j>155:
                # Original lettering and opaque rubber border. Use only
                # the correct outward UV chart and its actual cutout.
                def trim(p,n,u,f):p[:]+=n*.00062
                t(j,('Badges',45),mask=exterior,adjust=trim)
        tags,lo,hi=self.tags(158)
        stop=(lo[tags,1]+hi[tags,1])<0
        self.split(158,[(stop,'Cluster')],'Position')
        self.red_lens(158,stop)
        t(159,'SideMirror')
    def porsche(self):
        t=self.take
        # The wheel is embedded in five body meshes. Match entire original
        # islands, including the crest, paddles and switch lettering.
        for j,other,moving in ((0,('Badges',0),('Badges',0)),(1,'Bottom','Hand'),(3,'Carbon','Hand'),
                (11,('Interior',12),('Hand',12)),(16,('Interior',21),('Hand',21))):
            tag,lo,hi=self.tags(j);x,y,z=((lo+hi)*.5).T
            steer=(x>-.326)&(x<-.005)&(y>.601)&(y<.698)&(z>.520)&(z<.733)&((hi-lo)[:,1]<.088)
            self.split(j,[(steer[tag],dict(material=moving,node='Steering'))],other)
        for j in (2,4,5,6):t(j,('Carbon',2),0x999999)
        tag,lo,hi=self.tags(7)
        p,n,u,f=self.rows[7]
        door=np.isin(tag,(4,297))&(u[f,1].mean(1)>.30)
        assert door.sum()==58
        self.split(7,[(door,'SideMirror'),(tag==159,'Mirror'),(np.isin(tag,[109,178]),('Exhaust',4)),
                      (np.isin(tag,[153,155,156,158,162,163,164,165,166,168]),dict(material='SweepA',tint=0x232526))],('Trim',4))
        tag,lo,hi=self.tags(8)
        a,b,c=((lo+hi)*.5).T
        self.split(8,[((abs(a[tag])<.022)&(b[tag]>.94)&(c[tag]>.678),None)],('Badges',6))
        t(9,('Badges',8));t(10,('Trim',10));t(12,('Trim',14))
        for j in (13,14):t(j,'Interior',0x1d1e20)
        t(15,('Badges',19))
        tag,_,_=self.tags(17)
        self.split(17,[(tag==0,dict(material='Telemetry',node='Steering'))],('Interior',23))
        tag,lo,hi=self.tags(18)
        led=np.isin(tag,[26,46,57,13,28,15,44,59])
        self.split(18,[(led,'Low'),(np.isin(tag,[9,10]),'Cluster'),
                  (np.isin(tag,[4,69,3,68,5,70]),'Strip')],('Cup',24))
        t(19,('Wrap',26));t(20,('Interior',4))
        tag,_,_=self.tags(21)
        self.split(21,[(tag==7,('Factory',27))],('Trim',27))
        t(22,('Trim',28))
        tag,_,_=self.tags(24)
        self.split(24,[(np.isin(tag,[6,8,5]),'Glass')],'Clear')
        t(25,'ClearRed',0xa5161c)
        t(26,('Badges',29))

    def sweep(self):
        # Fit the actual donor centre blade to the moving rain film. A
        # disabled second blade also disables its wet-film erasure path.
        frame,poly,side,*_=A.screen(self.name,self.parts)
        y0,z0,cs,sn=frame
        x0,t,low,hi,t0,t1={
            'Mazda787B':(.026,-.064,.145,.595,.925,2.18),
            'Ferrari499P':(.000,-.094,.086,.434,.814,2.31),
            'Porsche963':(.000,-.015,.079,.423,.804,2.33)}[self.name]
        def spline(x,u):
            return poly[0]+u*(poly[1]+poly[2]*u)+x*x*(poly[3]+poly[4]*u+poly[5]*x*x)
        for p,n,u,f,c in self.parts['Shell','SweepA']:
            a,b,d=p.copy().T
            run=(d-y0)*cs-(b-z0)*sn
            h=(d-y0)*sn+(b-z0)*cs-spline(a,run)
            arm=run-t
            offset=side*a-x0
            press=.0045*smooth(arm/.088)
            x=side*(x0-arm*np.cos(t0)+offset*np.sin(t0))
            v=t+arm*np.sin(t0)+offset*np.cos(t0)
            z=spline(x,v)+h+press
            p[:]=np.c_[x,z0-sn*v+cs*z,y0+cs*v+sn*z]
        return frame,poly,side,(x0,t,low,hi),(0.,0.,0.,0.),(t0,t1,0.,0.)

    def addons(self):
        # Change incidence about the chord's actual attachment line,
        # keeping both supports and the separate endplates in place.
        for title,kind,degrees in [('Spoiler','Paint',-3.5),('Blade','Carbon',-8.)]:
            parts=[]
            for (node,key),entries in self.parts.items():
                if node!='Shell' or not key.startswith('Factory'):continue
                for data in entries:
                    copy=tuple(x.copy()for x in data)
                    pivot={'Mazda787B':(0,-2.154,.766),'Ferrari499P':(0,-2.405,.841),'Porsche963':(0,-2.306,.884)}[self.name]
                    A.spin(copy,np.asarray(pivot),degrees)
                    if kind=='Carbon':copy[4][:,:3]*=.177
                    parts.append(copy)
            item=P.make_mesh(title,kind,parts,(0,0,0),'Kits')
            item.hide_render=True;item.hide_set(True)
        # The fitted undertray comes from RoadKits. Keep the model's
        # compatibility slot mapped to its real lower front lip.
        src={'Mazda787B':11,'Ferrari499P':154,'Porsche963':2}[self.name]
        p,n,u,f=self.rows[src]
        sel=p[f,1].mean(1)>p[:,1].max()-.16
        p,n,u,f=self.data(src,sel)
        p,n=self.transform(p,n)
        item=P.make_mesh('Splitter','Carbon',[(p,n,u,f,np.tile([.167,.176,.18,1.],(len(p),1)))],(0,0,0),'Kits')
        item.hide_render=True;item.hide_set(True)

def build(name,source,out):
    out=Path(out)
    source=Path(source)
    out.mkdir(exist_ok=True,parents=True)
    G.DEST=G.SOURCE=out
    P.CAR_TEX=out/'CarMaps';P.CAR_TEX.mkdir(exist_ok=True)
    note,maps=original(name,source)
    rig=Rig(name,read(name,source))
    rig.wheels()
    {'Mazda787B':rig.mazda,'Ferrari499P':rig.ferrari,'Porsche963':rig.porsche}[name]()
    if name in A.cars:assert np.array_equal(A.cars[name].size,sizes[name]),(name,A.cars[name].size,sizes[name])
    else:A.cars[name]=SimpleNamespace(metres=rig.size)
    A.fits[name]=fitment.Fit({},rig.cockpit,rig.kit,nose=profiles[name][0])
    pane=rig.sweep()
    maps(P.CAR_TEX,{int(key.rsplit('_',1)[1])for _,key in rig.parts if '@'in key})
    P.occlusion(rig.parts)
    for (node,key),parts in rig.parts.items():
        assert parts,(node,key)
        label=node+' '+key
        kind=key.split('@')[0]
        group='Body'
        if node.startswith('OEM'):group='Road wheels'
        elif node=='Steering' or kind in ('Hand','Interior','Telemetry'):group='Cabin'
        elif kind in ('Cluster','Low','Stop','Back','Strip','Cup','Position','Indicator','Clear','ClearRed'):group='Lamps'
        elif kind in ('Glass','SweepA'):group='Windscreen'
        if node.endswith(' Inscription'):label=node+' Caliper'
        if kind=='SweepA':label='Wiper 1'
        P.make_mesh(label,key,parts,rig.pivots.get(node,(0,0,0)),group)
    rig.addons()
    record=dict(bumper=round(rig.bumper,6),pane=pane,speed=400,rpm={'Mazda787B':11000,'Ferrari499P':9000,'Porsche963':10000}[name])
    scene=bpy.context.scene;scene['reference_m']=rig.size.tolist()
    scene['front_bumper']=rig.bumper;scene['spindle_aligned']=True
    pack=lambda data:json.dumps(data,ensure_ascii=False,indent=2,default=float)+'\n'
    bpy.data.texts.new('CREDITS').write(pack(note))
    (out/'Assembly.json').write_text(pack(record))
    (out/'Credit.json').write_text(pack(note))
    (out/'Fit.json').write_text(pack(dict(cockpit=rig.cockpit,kit=rig.kit,nose=profiles[name][0])))
    G.save(name)
    coach_layers.bake(name,list(detail.load(name,out)),out)
    for suffix in ('',*detail.levels):
        for ob,key,pivot,v,ix in detail.load(name+suffix,out):
            assert np.isfinite(v['p']).all() and np.isfinite(v['n']).all() and ix.max()<len(v)
    return record

if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('name',choices=sources)
    ap.add_argument('--source',type=Path)
    ap.add_argument('--out',type=Path,required=True)
    opt=ap.parse_args()
    build(opt.name,opt.source or P.FOLDER/(opt.name+'.glb'),opt.out.resolve())
