"""Bake side-wall and overhead returns from exported circuit meshes.

Run with .work/py SourceArt/Blender/acoustics.py [TK YM ...] after Blender export.
One eight-byte record per metre. First the racing line, then the pit route.
No runtime scene queries or pre-recorded reverb. Geometry is measured in
metres, the partial absorption of each material is an artistic estimate.
"""
import sys
import numpy as np
from scipy.ndimage import gaussian_filter1d
from broadcast import Director, norm, xyz, sites, chunks, folder, rtcore_scene, TriangleMesh
from circuitlight import site_meshes,eifel_codes
from itertools import chain

# Keep mesh fences acoustically transparent, including the mesh extension
# above a short concrete barrier. Grass and distant hills are not mirrors.
surfaces={'World':.83,'Concrete':.94,'Safety':.73,'Paddock':.79,
          'Window':.89,'SuiteGlass':.91,'CityWall':.88,'Landmark':.82,
          'MetroPanel':.91,'CurtainWall':.9,'Crowd':.37,'Lattice':.3}

class Impulse(Director):
    def __init__(self,code):
        self.code=code
        path=folder/(code+'.bytes')
        h=np.fromfile(path,'<i4',count=8)
        self.n,self.side,self.entry,self.exit=map(int,h[1:5])
        self.data=np.fromfile(path,'<f4',offset=32,count=self.n*15).reshape(-1,15).astype(float)
        self.branch=None
        if h[0]==0x33544753:
            self.start,num=np.fromfile(path,'<i4',count=2,offset=32+60*self.n)
            if num>0:self.branch=np.fromfile(path,'<f4',count=4*num,offset=40+60*self.n).reshape(-1,4)
        tris=[]; material=[]
        # The shared Eifel supplement contains hard-sided buildings (T13,
        # overbridges and villages), not just the forest and rolling terrain.
        names=site_meshes(code) if code in eifel_codes else (sites[code][0],)
        for label,kind,p,f in chain.from_iterable(map(chunks,names)):
            if code in eifel_codes and label.startswith('@'):
                if not int(label[1]) & {'NN':1,'NG':2,'NE':4}[code]:continue
            if kind not in surfaces or label.startswith('Park • cabin '):continue
            tris.append(p[f])
            material.append(np.full(len(f),surfaces[kind],np.float32))
        mesh=np.ascontiguousarray(np.concatenate(tris),dtype=np.float32)
        self.scene=rtcore_scene.EmbreeScene()
        self.mesh=TriangleMesh(self.scene,mesh)
        self.material=np.concatenate(material)
        normal=np.cross(mesh[:,1]-mesh[:,0],mesh[:,2]-mesh[:,0])
        self.normal=normal/np.maximum(norm(normal)[:,None],1e-7)

    def cast(self,p,ray,r):
        vec=ray/norm(ray)[:,None]
        result=self.scene.run(p.astype('f'),vec.astype('f'),np.full(len(p),r,'f'),output=1)
        idx=result['primID'];d=np.where(idx<0,r,result['tfar'])
        cosine=abs((vec*self.normal[idx]).sum(axis=1))
        hit=(idx>=0)&(d>.49)&(d<r)
        return d,np.where(hit,self.material[idx]*(.22+.78*cosine),0.)

    def profile(self,pit):
        s=np.arange(self.entry,self.exit+1) if pit else np.arange(self.n)
        p=self.service(s,self.lane(s),0.) if pit else self.point(s,0.,0.)
        v=np.gradient(p,axis=0) if pit else np.roll(p,-1,axis=0)-np.roll(p,1,axis=0)
        f=v/np.maximum(.01,norm(v))[:,None]
        bank=self.node(s)[:,7]
        if pit and self.code=='DY':bank[:]=0.
        if pit and self.branch is not None:
            i=s-self.start;valid=(i>=0)&(i<len(self.branch))
            bank[valid]=self.branch[i[valid],3]
        x=xyz(f[:,2],-bank,-f[:,0])
        y=xyz(np.zeros(len(s)),1.,0.)
        def blur(a,spread=3.2):return gaussian_filter1d(a,spread,mode='nearest' if pit else 'wrap')
        rows=[]
        for side in (-1,1):
            coverage=area=weight=depth=surface=0.
            for aim in (-.38,0.,.38):
                for h,e,a in ((.56,0.,.34),(1.31,.012,.24),(1.2,.152,.21),(1.2,.45,.14),(1.2,.94,.07)):
                    ray=side*x+aim*f+e*y
                    d,r=self.cast(p+y*h,ray,60.)
                    # Do not average a distant hotel roof and a close pit
                    # wall as two equally strong first returns.
                    d/=norm(ray)
                    m=a*(1 if aim==0 else .47)
                    r*=m*np.clip(1-(d/60)**2,0.,1.)
                    w=r/(2+d)**1.8
                    weight+=w;depth+=d*w;coverage+=r
                    area+=r/(1+d*.037)*(1 if e>.01 else .21)
                    surface+=m
            d=blur(depth)/np.maximum(blur(weight),1e-9)
            a=np.clip(blur(coverage)/surface*1.23,0.,1.)
            r=np.clip(blur(area,6.2)/surface*2.,0.,1.)
            rows.extend([np.clip(d,1.,63.75)*4,255*a,255*r])
        cover=depth=0.
        for aim in (-1.2,-.4,0.,.4,1.2):
            for lateral in (-.56,0.,.56):
                ray=y+aim*f+lateral*x
                d,r=self.cast(p+y,ray,25.)
                r*=np.clip(1-(d/25)**2,0.,1.)
                cover+=r;depth+=r*d/norm(ray)
        rows.extend([np.clip(blur(depth)/np.maximum(blur(cover),1e-9),1.,31.875)*8,
                     255*np.clip(blur(cover,3.9)/9.,0.,1.)])
        a=np.stack(rows,axis=1)
        assert np.isfinite(a).all() and a.min()>=0 and a.max()<=255
        return np.rint(a).astype('u1')

def bake(code):
    track=Impulse(code)
    v=track.profile(False);service=track.profile(True)
    out=np.vstack([v,service])
    out.tofile(folder/(code+'Space.bytes'))
    print(code,len(out),'samples, mean side strength',v[:,[1,4]].mean(axis=0).round(1),
          'roof > 50% for',np.count_nonzero(v[:,7]>127),'m / pit',np.count_nonzero(service[:,7]>127),'m')
    if code=='TK':
        for s in [0,1250,3400,4450,4490,4510,4720,5182,5240]:print('  road',s,v[s])
    if code=='YM':
        for s in [0,350,360,420,468,510]:print('  pit',s,service[s-track.entry])
if __name__=='__main__':
    for name in (sys.argv[1:] or sites):bake(name)
