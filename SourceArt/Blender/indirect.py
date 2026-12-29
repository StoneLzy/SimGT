"""Multi-bounce diffuse light transport around each Blender circuit.

For each point near a driveable surface, trace the surroundings, then
trace the sun and the hemisphere above every hit. Save coefficients for
six receiving normals in linear scene units. They are relit in Unity.
Use .work/py SourceArt/Blender/indirect.py [TK YM ...]
"""
import argparse
import math
from pathlib import Path
import struct
import time
from uuid import uuid4
import zlib
import sys

import numpy as np
from scipy.stats import qmc
from scipy.spatial import cKDTree
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from circuitlight import sites, root, light_chunks, dst, light_sites, physical_course, eifel_codes, eifel_paths, eifel_ground
from broadcast import Director, folder, norm

sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
import sky_moments

# Directions stored as +X -X +Y -Y +Z -Z. Energy for a Lambertian
# receiver is an irradiance integral divided by pi.
axes=np.eye(3,dtype='f')
receivers=np.stack([axes,-axes],axis=1).reshape(6,3)
samples=256
max_depth=3
secondary=qmc.Sobol(d=2*max_depth,scramble=True,seed=61571).random_base2(8)
secondary=secondary.reshape(samples,max_depth,2).astype('f')
rays=np.arange(samples,dtype='f')+.5
up=1-2*rays/samples
theta=2.39996323*rays
radius=np.sqrt(1-up*up)
directions=np.stack([np.sin(theta)*radius,up,np.cos(theta)*radius],axis=1)
factors=np.maximum(0,directions@receivers.T)
factors/=factors.sum(axis=0)
weighted_directions=(factors[:,:,None]*sky_moments.factors(directions)[:,None,:]).reshape(samples,36).astype('f')
field_scale=np.array([.72,.92,.92,.92,.92,.38,.38],dtype='f')

def environment(code):
    ref=np.fromfile(dst/'Light.bytes',dtype='<f4',count=201).reshape(3,67)
    i=5+31*(code=='LS')
    noon,late=[np.arctan2(row[i+2],row[i]) for row in ref[:2]]
    def sun(az,altitude):
        a=np.deg2rad(altitude)
        return np.array([np.cos(az)*np.cos(a),np.sin(a),np.sin(az)*np.cos(a)],'f')
    return np.stack([sun(noon,47.),sun(noon+1.11,24.75),sun(late+3.13,4.84),sun(late,5.25)])

# Estimate broad reflectance of tiled texture sets. Model colours are
# not used as the texture twice. The wet response is evaluated in play.
surfaces={
    'Asphalt':(.050,.050,.051),'Paddock':(.149,.138,.127),
    'Gravel':(.386,.279,.163),'Field':(.133,.198,.065),
    'Strait':(.036,.077,.085),'Water':(.033,.061,.073),
    'Grove':(.043,.093,.028),'Branch':(.049,.094,.033),
    'Mesh':(.085,.086,.084),'Crowd':(.147,.125,.109),
    'Window':(.047,.067,.083),'SuiteGlass':(.071,.083,.101),
    'CurtainWall':(.073,.108,.129),'CityWall':(.198,.204,.203)}
emission={
    'CurtainWall':(.064,.057,.047),'CityWall':(.037,.029,.021),
    'Window':(.022,.019,.015),'SuiteGlass':(.068,.059,.043),
    'MetroPanel':(.091,.125,.097),'Landmark':(.33,.066,.009),
    'Lattice':(.081,.044,.15)}

def night_map(code):
    data=(folder/(code+'Night.bytes')).read_bytes()
    tag,n,k,m,x,z,scale=struct.unpack_from('<4s3i3f',data)
    offset=28+m*(48 if tag==b'SGN4' else 32)
    b=struct.unpack_from('<i',data,offset)[0]
    src=zlib.decompress(data[offset+4+b*32+k*k*4:],-15)
    maps=np.frombuffer(src,'u1').reshape(n,n,-1)
    def at(p,albedo,normal,dist):
        u,v=np.clip(((p[:,[0,2]]-[x,z])*(n*scale)).astype('i'),0,n-1).T
        image=maps[v,u].astype('f')/255.
        r,g=(1.82*image[:,:2]**2).T
        tube=image[:,2:3] if tag==b'SGN4' else np.zeros_like(r[:,None])
        if code=='TK':
            amber=np.where(tube>.01,.29,image[:,3:4])
            tint=np.float32([.836,.973,1.161])+np.float32([.68,-.191,-.906])*amber
        else:
            tint=np.float32([.917,.957,1.01])
        factor=.179+.646*np.clip(normal[:,1:],0,1)[:,:1]
        if tag==b'SGN5':
            # Directional lamp banks deposit more light on the face turned
            # towards the bank than on the opposite side of the same wall.
            vector=image[:,2:]*2.-1.
            moment=(normal[:,[0,2]]*vector).sum(axis=1)
            magnitude=(vector**2).sum(axis=1)
            angle=normal[:,1]+moment/np.sqrt(np.maximum(.411,1.-magnitude))
            width=.138+.204*np.clip(1.-magnitude,0.,1.)
            cosine=np.minimum(1.48,.5*(angle+np.sqrt(angle**2+width**2)))
            r*=np.maximum(.038,.179+.646*cosine)/factor[:,0]
        fall=1./(1.+(dist[:,None]/76.)**2)
        output=albedo*(tint*r[:,None]+np.float32([1.18,.878,.553])*g[:,None])*factor*fall
        nightly=output*(1.-tube*.752)
        fixed=output*tube*.572
        if tag==b'SGN5' and code=='YM':
            uv=(p[:,[0,2]]-[424.,-202.])*(320/96.)
            idx=np.nonzero((p[:,1]<1.04)&(p[:,1]>-7.4)&(uv>=0).all(axis=1)&(uv<320).all(axis=1))[0]
            if len(idx):
                q,s=uv[idx].astype(int).T
                slab=maps[s,q,2:].astype('f')/255.
                floor=slab[:,0]*8.-8.
                roof=slab[:,1]*np.clip((floor+4.32-p[idx,1])/.19,0.,1.)
                interior=1.82*(maps[s+320,q,2].astype('f')/255.)**2
                flux=albedo[idx]*np.float32([1.096,.985,.829])*fall[idx]*factor[idx]*interior[:,None]
                nightly[idx]+=(flux-nightly[idx])*roof[:,None]
                fixed[idx]=flux*roof[:,None]
        return nightly,fixed
    return at


class Bounce(Director):
    def __init__(self,code):
        code=physical_course(code)
        self.code=code
        path=folder/(code+'.bytes')
        h=np.fromfile(path,'<i4',count=8)
        self.n,self.side,self.entry,self.exit=map(int,h[1:5])
        self.data=np.fromfile(path,'<f4',offset=32,count=self.n*15).reshape(-1,15).astype(float)
        self.branch=None
        if h[0]==0x33544753:
            self.start,num=np.fromfile(path,'<i4',count=2,offset=32+60*self.n)
            if num>0:self.branch=np.fromfile(path,'<f4',count=4*num,offset=40+60*self.n).reshape(-1,4)
        name,self.corner,self.span,size,_=sites[code]
        self.sun=environment(code)
        # One sparse payload for the 3 layouts. Stay inside the existing
        # 1024^2 GPU allocation, edge fade is still measured in metres.
        self.width=1024 if code in eifel_codes else math.ceil((self.span/3.91)/16)*16
        self.step=self.span/self.width
        self.lighting=night_map(code)
        tris=[];albedo=[];emit=[];permanent=[];ground=[]
        for label,kind,p,f,rgb,uv in light_chunks(code,with_colours=True,with_uv=True):
            if kind in ('Uniform','Flag','CanopyAO','Ranges','Mark','Mesh','LampGlass'):continue
            if kind=='Light' and ('Guide markers' in label or 'Edge studs' in label):continue
            patch=p[f]
            tris.append(patch)
            if kind in ('Asphalt','Field','Gravel','Paddock','Kerb'):
                ground.append(patch)
            if kind in surfaces:
                tint=surfaces[kind]
                if kind=='Field' and code=='LS':tint=(.312,.202,.087)
                reflectance=np.broadcast_to(np.float32(tint),(len(f),3))
            else:
                reflectance=rgb[f].mean(axis=1)
                reflectance*=.74 if kind=='Concrete' else .83
            albedo.append(reflectance)
            lighting=np.broadcast_to(np.float32(emission.get(kind,(0,0,0))),(len(f),3))
            if code=='TK' and kind in ('CurtainWall','CityWall'):
                # The profile is stable across the triangles of a window.
                # Filter individual rooms to the bay scale. Residential
                # tungsten and low-duty industrial glazing share the shader's
                # occupancy scale. Keep the old untagged stock in Azabu.
                family=np.floor(uv[f,1].mean(1)/128).astype('i')
                home=(family==5)|(family==8)
                depot=family==6
                warmth=np.where(home,.20,0.).astype('f')
                gain=np.where(home,.87,np.where(depot,.68,1.)).astype('f')
                lighting=lighting*gain[:,None]*(1.+warmth[:,None]*np.float32([.452,-.151,-.603]))
                # The proportion of wall to glass follows the eight window
                # templates. Estimate reflected diffuse colour in linear RGB.
                room=np.float32([.465,.715,.603,.464,.375,.486,.338,.564,.266])
                ratio=room[np.clip(family,0,8),None]
                masonry=np.clip(rgb[f].mean(axis=1)*.93,.018,.63)
                glass=np.float32([.039,.050,.066])
                colour=masonry*(1.-ratio)+glass*ratio
                reflectance=reflectance*.41+colour*.59
                albedo[-1]=reflectance
            constant=np.zeros((len(f),3),'f')
            if kind=='Light':
                lighting=reflectance*.72
                constant=reflectance*.54
                if 'light guides' in label:
                    lighting=reflectance*1.29
                    constant=reflectance*2.06
            emit.append(lighting);permanent.append(constant)
        self.ground=rtcore_scene.EmbreeScene()
        self.surface=TriangleMesh(self.ground,np.concatenate(ground))
        self.scene=rtcore_scene.EmbreeScene()
        triangles=np.concatenate(tris)
        self.geometry=TriangleMesh(self.scene,triangles)
        normals=np.cross(triangles[:,1]-triangles[:,0],triangles[:,2]-triangles[:,0])
        self.normal=normals/np.maximum(.00001,norm(normals)[:,None])
        self.reflectance=np.clip(np.concatenate(albedo),.009,.849)
        self.window=np.concatenate(emit)
        self.fixed=np.concatenate(permanent)
        self.rays=0

    def nodes(self):
        road=self.data[:,[0,1]]
        s=np.arange(self.entry,self.exit+1)
        pit=self.service(s,self.lane(s),0.)[:,[0,2]]
        path=eifel_paths() if self.code in eifel_codes else np.concatenate((road,pit))
        j,i=np.mgrid[:self.width,:self.width]
        world=np.stack([i.ravel(),j.ravel()],axis=-1)
        planar=(world+.5)*self.step+self.corner
        dist,nearest=cKDTree(path).query(planar,distance_upper_bound=36.)
        active=dist<36.
        # A separate set under Suzuka's crossover reuses the empty corner
        # assigned to this deck by circuitlight.lower_deck.
        lower=np.zeros(len(planar),dtype=bool)
        if self.code=='SZ':
            q=world*self.step-134.4+self.step*.5
            lower=np.max(abs(q),axis=1)<46.
            assert not np.any(lower&active)
            active|=lower
            planar[lower]=q[lower]+[-301.1312,-159.1025]
            dist[lower]=6.
        px=world[active]
        p=planar[active]
        y=np.where(lower[active],32.53,427.)
        start=np.float32(np.column_stack([p[:,0],y,p[:,1]]))
        depth=self.ground.run(start,np.tile(np.float32([0,-1,0]),(len(p),1)),
                              np.full(len(p),600,'f'),query='DISTANCE')
        height=y-depth
        valid=(height> -90)&(height<194.)
        if self.code in eifel_codes:
            # Breidscheid sits below the old -90 m cutoff. DGM1 also
            # covers gaps in the verge meshes beyond the safety barriers.
            valid=np.isfinite(height)&(height> -144)&(height<272.)
            if not valid.all():
                height[~valid]=eifel_ground(p[~valid])
                valid=np.isfinite(height)&(height> -144)&(height<272.)
        w=np.clip((36.-dist[active])/10.,0,1)
        w=w*w*(3-2*w)
        start[:,1]=height+1.233
        px,start,w=px[valid],start[valid],w[valid]
        if self.code=='YM':
            # Keep the surface deck field intact. A 160 x 160 region in the
            # unused corner has 60 cm spacing in the curved service exit.
            # All points, including the two walls, are sampled from inside.
            from floodaim import service_section
            assert self.width==576 and self.start==292 and self.branch is not None
            assert not np.any((px<162).all(axis=1))
            v,u=np.mgrid[:160,:160]
            tile=np.column_stack((u.ravel(),v.ravel()))
            planar=(tile+.5)*.6+[424.,-202.]
            along,gap,level,cover,ribbon=service_section(self.branch,planar)
            keep=(along>=61.)&(along<=197.)&(gap<5.1)
            pos=np.column_stack([ribbon[:,0],level+1.233,ribbon[:,1]]).astype('f')
            self.lower=len(px)
            px=np.concatenate((px,tile[keep]))
            start=np.concatenate((start,pos[keep]))
            w=np.concatenate((w,np.ones(np.count_nonzero(keep),'f')))
        return px,start,w

    def trace(self,points,rng,depth=3,probe_energy=None,moments=None):
        """Path-space estimate of seven independently relightable bases.

        Every continuation uses a cosine density. At a diffuse hit the
        cosine, pi and sampling density therefore cancel, leaving RGB rho.
        The four sun samples are next-event estimates at each hit. Emitters
        carry the throughput of the *preceding* surfaces, never their own
        albedo. The open sky is kept separate for moving time and weather.
        """
        if not 1<=depth<=max_depth:raise ValueError('Invalid diffuse depth')
        count=len(points)*samples
        ray=np.tile(directions,(len(points),1))
        start=np.repeat(points,samples,axis=0)
        result=self.scene.run(start,ray,np.full(count,182,'f'),output=1)
        self.rays+=count
        idx=result['primID'];dist=result['tfar']
        hit=(idx>=0)&(dist<182.)
        unblocked=((~hit)&(ray[:,1]>0)).astype('f').reshape(-1,samples)
        sky=unblocked@factors
        if moments is not None:
            moments[:]=(unblocked@weighted_directions).reshape(-1,6,6)
        # Per-probe rotations break up the fixed low-discrepancy pattern
        # while keeping path samples stable if a wall elsewhere is edited.
        phase=rng.random((len(points),max_depth,2),dtype=np.float32)
        incoming=np.zeros((count,7,3),'f')
        valid=np.flatnonzero(hit)
        throughput=np.ones((len(valid),3),'f')
        path_length=dist[hit]
        for step in range(depth):
            if not len(valid):break
            ix=idx[hit]
            normal=self.normal[ix]
            direction=ray[hit]
            normal[np.sum(normal*direction,axis=1)>0]*=-1
            location=start[hit]+direction*(dist[hit,None]-.004)+normal*.012
            rho=self.reflectance[ix]
            lamp,fixed=self.lighting(location,rho,normal,path_length)
            local=np.zeros((len(valid),7,3),'f')
            local[:,5]=throughput*(self.window[ix]+lamp)
            local[:,6]=throughput*(self.fixed[ix]+fixed)
            throughput*=rho
            # Visibility is measured at every bounce. A sunlit wall can
            # colour the road beneath a bridge without lighting its roof.
            for k,solar in enumerate(self.sun):
                cosine=normal@solar
                ok=np.flatnonzero(cosine>.001)
                if not len(ok):continue
                clear=self.scene.run(location[ok],np.tile(solar,(len(ok),1)),
                                     np.full(len(ok),369,'f'))<0
                self.rays+=len(ok)
                picked=ok[clear]
                local[picked,k+1]=throughput[picked]*cosine[picked,None]
            # Normalising normal plus a uniform sphere gives a cosine
            # hemisphere. A ray that sees the dome contributes its actual
            # path throughput, including the tint of each wall it touched.
            uv=secondary[valid%samples,step]+phase[valid//samples,step]
            uv-=np.floor(uv)
            u=uv[:,0]*2.-1.
            phi=uv[:,1]*np.float32(2.*np.pi)
            r=np.sqrt(np.maximum(0,1.-u*u))
            ray=normal+np.stack([r*np.sin(phi),u,r*np.cos(phi)],axis=1)
            ray/=np.maximum(.000001,norm(ray)[:,None])
            start=location
            result=self.scene.run(start,ray,np.full(len(ray),148,'f'),output=1)
            self.rays+=len(ray)
            idx=result['primID'];dist=result['tfar']
            hit=(idx>=0)&(dist<148.)
            escaped=(~hit)&(ray[:,1]>0)
            local[escaped,0]=throughput[escaped]
            if probe_energy is not None:
                probe_energy[step]+=local.sum((0,2),dtype='d')
            incoming[valid]+=local
            if step+1==depth:break
            valid=valid[hit]
            path_length=path_length[hit]+dist[hit]
            throughput=throughput[hit]
        values=np.einsum('bsd,sc->bcd',incoming.reshape(len(points),samples,21),
                         factors,optimize=True).reshape(len(points),6,7,3)
        return values,sky

    def bake(self,output_dir=dst,depth=max_depth):
        px,points,gain=self.nodes()
        count=len(points)
        assert 256<count<180000
        print(self.code,len(points),'probes',self.width,'texels',flush=True)
        rng=np.random.default_rng(29913)
        audit=np.zeros((depth,7),dtype="d")
        values=np.empty((count,6,7,3),'f')
        visibility=np.empty((count,6),'f')
        moments=np.empty((count,6,6),'f')
        for i in range(0,count,512):
            sl=slice(i,i+512)
            values[sl],visibility[sl]=self.trace(points[sl],rng,depth,audit,moments[sl])
        # Filter probes over neighbouring cells, rejecting steep height
        # differences and the discontinuity under a bridge or tunnel.
        if self.code=='YM':
            lo=self.lower
            dark=visibility[lo:,2]<.075
            print("YM lower probes",count-lo,"sheltered",sum(dark),
                  "P50 sky/night/fixed",np.median(values[lo:][dark].mean((1,3))[:,[0,5,6]],axis=0),flush=True)
            assert np.count_nonzero(dark)>850
        ids={tuple(p):k for k,p in enumerate(px)}
        smooth=np.zeros_like(values);sums=np.zeros(len(points),'f')
        soft=np.zeros_like(visibility)
        direction=np.zeros_like(moments)
        q=points[:,1]
        for du in (-1,0,1):
            for dv in (-1,0,1):
                adjacent=np.array([ids.get(tuple(p),k) for k,p in enumerate(px+[du,dv])])
                slope=np.abs(q-q[adjacent])
                delta=np.abs(visibility[:,2]-visibility[adjacent,2])
                w=np.exp(-.998*(du*du+dv*dv)-.93*slope*slope-7.7*delta*delta)
                sums+=w
                smooth+=w[:,None,None,None]*values[adjacent]
                soft+=w[:,None]*visibility[adjacent]
                direction+=w[:,None,None]*moments[adjacent]
        smooth/=sums[:,None,None,None]
        soft/=sums[:,None]
        direction/=sums[:,None,None]
        # sqrt encoding retains faint reflected light at night.
        record=np.zeros((count,44),dtype='<u4')
        record[:,0]=px[:,0]|(px[:,1]<<16)
        raw=np.rint(255*np.sqrt(np.clip(smooth/field_scale[None,None,:,None],0.,1.))).astype('u1')
        payload=np.zeros((count,6,7,4),'u1')
        payload[:,:,:,:3]=raw
        payload[:,:,0,3]=np.rint(soft*255)
        payload[:,:,1:,3]=sky_moments.encode(direction,soft)
        record[:,2:]=payload.reshape(count,-1).view('<u4')
        factor=np.clip(gain,0,1).astype('<f4')
        record[:,1]=factor.view('<u4')
        assert np.isfinite(smooth).all() and (soft<1.001).all()
        compressor=zlib.compressobj(8,zlib.DEFLATED,-15)
        data=compressor.compress(record.tobytes())+compressor.flush()
        output_dir.mkdir(parents=True,exist_ok=True)
        for b,row in enumerate(audit):
            print(self.code,'depth',b+1,'sky/sun/night/permanent',
                  np.round(np.array([row[0],row[1:5].mean(),*row[5:]])/(3*count*samples),7),flush=True)
        output=output_dir/(self.code+'Bounce.bytes')
        header=struct.pack('<4sii',b'SGI1',self.width,count)
        tmp=output.with_suffix('.partial')
        tmp.write_bytes(header+self.sun.astype('<f4').tobytes()+data)
        tmp.replace(output)
        meta=Path(str(output)+'.meta')
        if output_dir==dst and not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid4().hex+'\n')
        print(self.code,self.rays,'paths',len(data)//1024,'KiB',
              'upward visibility',np.round(np.percentile(soft[:,2],[5,50,95]),3),
              'mean energy',np.round(np.mean(smooth,axis=(0,1,3)),4),flush=True)


if __name__=='__main__':
    args=argparse.ArgumentParser()
    args.add_argument('venues',nargs='*')
    args.add_argument('--out',type=Path,default=dst)
    args.add_argument('--depth',type=int,choices=range(1,max_depth+1),default=max_depth)
    options=args.parse_args()
    for venue in light_sites(options.venues or sites):
        start=time.time()
        Bounce(venue).bake(options.out,options.depth)
        print(f"{venue} {time.time()-start:.1f} s",flush=True)
