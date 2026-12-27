"""Local vegetation and landmarks supplement the existing Blender venues.

Run in Blender 4.5's Python environment. The supplements use the same
metre coordinates as the main track and read the exported ground triangles,
not a second approximation to the terrain. No physics or road mesh changes.

    .work/py SourceArt/Blender/districts.py RB SP FJ
    SG_DISTRICT_DIR=.work/treesFix .work/py SourceArt/Blender/districts.py RB

Set SG_DISTRICT_BLEND=1 to retain the editable supplement as a .blend.
"""
import os
import sys
from pathlib import Path
from uuid import uuid4
from random import Random
from collections import defaultdict
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
import numpy as np
import geometry as geo
from geometry import *
from circuits import Local,Circuit
from circuitlight import sites,chunks
from scipy.spatial import cKDTree

INK=0x252e34
DULL=0x5e696b
PAPER=0xdeddd0
ALLOY=0x9ba2a1
SCARLET=0xb83327
WOOD=0x77583b
IRON=0x485355

class Ground:
    def __init__(self,code):
        self.code=code
        self.road=Circuit(code)
        self.random=Random(112+sum(ord(c) for c in code))
        self.rng=np.random.default_rng(25091+self.road.n)
        self.parts={}
        soil=[];obstacles=[];crowns=[]
        for label,kind,p,f in chunks(sites[code][0]):
            if (kind=='Field' and label.endswith(('Surrounding landscape','Volusia field')) or
                kind=='Gravel' and label.endswith('Island • dressed fill')):
                soil.append(p[f])
            elif kind=='Grove':
                crowns.append(p.reshape(-1,4,3)[:,:2,[0,2]].mean(axis=1))
            elif kind not in ('Mark','Branch','Grove','Wood','Mesh','Crowd','Flag',
                               'Light','LampGlass','Uniform','Ranges','Strait','Lattice','CanopyAO'):
                if kind not in ('Field','Asphalt','Kerb','Gravel') and len(p):
                    obstacles.append(p[f])
        self.trees=cKDTree(np.vstack(crowns)) if crowns else None
        self.ground=rtcore_scene.EmbreeScene()
        self.obstacles=rtcore_scene.EmbreeScene()
        self.meshes=[]
        if soil:self.meshes.append(TriangleMesh(self.ground,np.concatenate(soil)))
        if obstacles:self.meshes.append(TriangleMesh(self.obstacles,np.concatenate(obstacles)))
        self.soil=bool(soil)
        self.avoid=[]
        self.number=0

    def part(self,name,kind='World'):
        if name not in self.parts:self.parts[name]=Part(name,kind,'Setting')
        return self.parts[name]

    def altitude(self,p,blocking=False):
        eye=np.empty((len(p),3),'f')
        eye[:,0]=p[:,0];eye[:,2]=p[:,1];eye[:,1]=1400.
        down=np.zeros_like(eye);down[:,1]=-1
        scene=self.obstacles if blocking else self.ground
        return 1400.-scene.run(eye,down,np.full(len(p),3100,dtype='f'),query='DISTANCE')

    def place(self,s,d,dz=0.,grade=True):
        i=round(s)%self.road.n
        xy=self.road.p[i]+d*self.road.r[i]
        z=self.altitude(xy[None])[0] if grade else self.road.pos(s,d,0)[2]
        return Local((*xy,z+dz),self.road.t[i])

    def rooted(self,x,y,orientation):
        z=self.altitude(np.asarray([[x,y]]))[0]
        return Local((x,y,z),orientation)

    def clear(self,q,h,inset,away):
        gap,j=self.road.tree.query(q)
        side=((q-self.road.p[j])*self.road.r[j]).sum(axis=1)
        radius=np.where(side<0,self.road.left[j],self.road.right[j])
        radius=np.where(side*self.road.pit[j]>0,np.maximum(radius,abs(self.road.pit[j])+5.),radius)
        ok=(gap>radius+inset)&(h>-200)&(h<680)
        if self.trees is not None:ok&=self.trees.query(q)[0]>away
        # Test the centre and cardinal limits. Protect access roads and
        # real silhouettes, including the hotels and terraces added here.
        for dx,dy in ((0,0),(.67,0),(-.67,0),(0,.67),(0,-.67)):
            ok&=self.altitude(q+np.asarray([dx,dy])*away,True)<-500.
        for x,y,r in self.avoid:ok&=(q[:,0]-x)**2+(q[:,1]-y)**2>r*r
        return ok

    def stand(self,label,q,h,size,colour,ground=.045):
        # The shader orients a single stem around its base for each eye.
        # Authoring a second or third card here would only waste disk space.
        if not len(q):return
        angle=self.rng.uniform(-pi,pi,len(q))
        vector=np.c_[np.cos(angle),np.sin(angle),np.zeros(len(q))]
        base=np.c_[q,h-ground*size]
        lower=base-size[:,None]*.5*vector
        upper=base+size[:,None]*.5*vector
        dz=np.c_[np.zeros((len(q),2)),size]
        pos=np.stack([lower,upper,upper+dz,lower+dz],axis=1)
        cell=self.rng.integers(0,4,len(q))
        uv=np.broadcast_to([[.0004,.502],[.2496,.502],[.2496,.999],[.0004,.999]],(len(q),4,2)).copy()
        uv[:,:,0]+=cell[:,None]*.25
        variation=self.rng.uniform(.795,1.078,(len(q),1))
        tint=np.asarray([rgba(k)[:3] for k in colour])[self.rng.integers(0,len(colour),len(q))]
        rgb=np.clip(np.rint(variation*tint),0,255).astype('i')
        paint=np.c_[rgb,np.full(len(q),255)]
        m=self.part(label,'Grove')
        baseIndex=len(m.v)
        m.v.extend(pos.reshape(-1,3).tolist());m.uv.extend(uv.reshape(-1,2).tolist())
        m.c.extend(np.repeat(paint,4,axis=0).tolist())
        m.f.extend((baseIndex+np.arange(len(q)*4)).reshape(-1,4).tolist())
        self.number+=len(q)

    def upland(self,name,box,spacing,low,height,tones):
        x,y,r,t=box
        points=np.stack(np.meshgrid(np.arange(x,r,spacing),np.arange(y,t,spacing)),axis=-1).reshape(-1,2)
        points+=self.rng.uniform(-.442,.442,points.shape)*spacing
        h=self.altitude(points)
        x,y=points.T
        # Glades and timber runs follow the terrain. Two scales of
        # disturbance stop regular rows forming on the skyline.
        edge=.42*np.sin(.0161*x+.0067*y)+.34*np.sin(.037*y-.024*x)+.24*np.sin(.047*x+.021*y)
        alt=low+37*edge+18*np.sin(y*.0117+x*.00512)
        keep=(h>alt)&(np.linalg.norm(points,axis=1)<1935)
        keep&=self.rng.random(len(h))<np.clip(.73-.43*edge+.0031*(h-alt),.27,.976)
        if self.code=='FJ':
            keep&=~((x<-658)&(abs(y+398)<174))
        if self.code=='SP':
            keep&=~((x<-531)&(y>210)&(h<102))
        q,h=points[keep],h[keep]
        keep=self.clear(q,h,39.,4.15)
        q,h=q[keep],h[keep]
        size=self.rng.uniform(*height,len(q))
        self.stand(name,q,h,size,tones,.063)
        print(name,len(q),flush=True)

    def bank(self,name,spans,scale=1.,tints=(0xacc197,0xb5c4a4,0xc9ca93,0xc5cdac)):
        points=[];heights=[]
        for start,end,side,offset,width,spacing,low,high in spans:
            count=int((end-start)/spacing)
            s=start+(np.arange(count)+self.rng.uniform(.13,.87,count))*spacing
            j=s.astype(int)%self.road.n
            station=self.road.p[j]+self.road.t[j]*(s%1)[:,None]
            reach=self.road.left[j] if side<0 else self.road.right[j]
            off=(offset+self.rng.uniform(0,width,count))+reach
            xy=station+self.road.r[j]*(side*off[:,None])
            gaps=.57+.255*np.cos(.099*s+7*side)+.172*np.cos(.29*s)
            active=self.rng.random(count)<gaps
            points.append(xy[active]);heights.append(self.rng.uniform(low,high,count)[active])
        q=np.concatenate(points);size=np.concatenate(heights)*scale;h=self.altitude(q)
        good=self.clear(q,h,3.9,1.14)
        self.stand(name,q[good],h[good],size[good],tints,.202)

    def export(self):
        for m in self.parts.values():
            if len(m.v):m.bake()
        name=self.code+'Surrounds'
        print(self.code,'additional stems',self.number,flush=True)
        if os.environ.get('SG_DISTRICT_BLEND')=='1':geo.save(name,distance=1000)
        else:geo.export(name)
        file=geo.DEST/(name+'.sgmesh')
        meta=Path(str(file)+'.meta')
        if not meta.exists() and geo.DEST==geo.ROOT/'Assets/Resources/Models':
            template=(geo.DEST/'Spielberg.sgmesh.meta').read_text().splitlines(keepends=True)
            template[1]='guid: '+uuid4().hex+'\n';meta.write_text(''.join(template))

    def create(self):
        self.local()
        if self.code=='RB':
            self.upland('Mountain forest • Styria',(-1730.,330.,830.,1670.),12.1,98,(17.6,26.7),
                        (0xa7c5bf,0xb2c6c3,0xc4cfb8,0xadc0ab))
            self.bank('Shrub edge • pasture',[(527,872,-1,4,6,1.24,1.6,3.6),(908,1288,1,4,12,1.37,1.7,4.4),
                       (1485,2070,-1,5.,6.,1.43,1.85,4.2),(1430,1860,-1,51.,14.,2.15,3.6,7.3),(3247,3750,1,3.8,9.,1.1,1.7,4.)])
        elif self.code=='SP':
            for name,rect in [('Ardennes north',(-1680.,507.,1485.,1740.)),
                              ('Ardennes south',(-1550.,-1790.,1520.,-723.))]:
                self.upland('Mountain forest • '+name,rect,14.86,86.,(15.5,24.7),
                            (0x9ab3b5,0xb7c0b3,0x98bcac,0xaeccac))
            self.bank('Shrub edge • valley',[(625,936,-1,4.6,12,1.4,1.7,4.3),
                       (1400,1880,-1,4.4,10,1.38,2.,5.),(1350,1940,1,4.,6.8,1.8,2.,5.2),
                       (3439,3864,1,5.,11.,2.,2.45,6.2),(5211,5510,-1,5.,12.,2.,2.2,5.6),
                       (6170,6572,-1,4.,8.,.765,2.,6.),(6140,6580,-1,13.,16.,.86,3.,7.2),
                       (6260,6650,-1,14.,25.,.51,2.33,6.2),(6190,6630,-1,24.,29.,1.79,5.3,9.2)])
        elif self.code=='FJ':
            self.upland('Mountain forest • Tanzawa',(-1650.,-822.,1517.,1520.),13.43,76.,(14.6,24.2),
                        (0xb5c7aa,0xc6d5c5,0xd4d5bf,0xb6c398))
            self.bank('Shrub edge • cedar',[(7,490,-1,4.,13.,1.57,2.6,5.2),(460,726,1,7.,11.,1.3,1.8,5.8),
                       (861,1283,-1,5.,11.,1.34,2.6,5.2),(1297,1730,1,7.,8.,1.44,2.5,5.7),
                       (2100,2460,-1,7.,11.,1.92,1.7,4.42),(3166,3576,1,6.,11.,1.5,2.,6.)])
        self.export()

    def local(self):
        if self.code=='TK':
            from azabu import azabu
            azabu(self)
        elif self.code in ("RB","SP","FJ"):
            from foothills import foothills
            foothills(self)
        else:
            from outfields import outfields
            outfields[self.code](self)

if __name__=='__main__':
    if os.environ.get('SG_DISTRICT_DIR'):geo.DEST=Path(os.environ['SG_DISTRICT_DIR']).resolve()
    for name in sys.argv[1:] or sites:
        geo.reset()
        Ground(name).create()
