"""Check every baked TV sightline for new scenery, without changing cameras.

Use the production Director probe generator and original TV table. Include
a conservative rotated envelope around every tree near the road. The LS
test also covers its two relocated maintenance buildings in the base file.
"""
import csv
from pathlib import Path
from argparse import ArgumentParser
import numpy as np
from scipy.spatial import cKDTree
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from TokyoWest import root,folder,pieces
from broadcast import Director,chunks

def tape(code):
    d=Director.__new__(Director)
    d.code=code
    path=folder/(code+'.bytes')
    h=np.fromfile(path,'<i4',count=8)
    d.n,d.side,d.entry,d.exit=h[1:5]
    d.data=np.fromfile(path,'<f4',offset=32,count=int(d.n)*15).reshape(-1,15).astype('d')
    d.branch=None
    if h[0]==0x33544753:
        d.start,num=np.fromfile(path,'<i4',count=2,offset=32+60*int(d.n))
        if num>0:d.branch=np.fromfile(path,'<f4',count=4*num,offset=40+60*int(d.n)).reshape(-1,4)
    d.angle=np.fromfile(folder/(code+'TV.bytes'),'<f4').reshape(3,d.n,4)
    return d

def cylinder(p,route):
    q=p.reshape(-1,4,3)
    center=q.mean(axis=1)
    keep=cKDTree(route[:,:2]).query(center[:,[0,2]])[0]<245.
    v=q[keep]
    radius=v[:,3,1]-v[:,0,1]
    # Octagon inradius >= 0.54h, expanded by 2% in height for wind.
    t=np.arange(8)*np.pi/4.
    axis=np.column_stack((.593*np.cos(t),np.full_like(t,.52),.593*np.sin(t)))
    circle=np.vstack((axis*[1,-1,1],axis))
    tubes=v.mean(axis=1)[:,None]+radius[:,None,None]*circle
    j=np.arange(8)
    k=(j+1)%8
    tri=np.concatenate((np.stack((j,k,j+8),axis=1),np.stack((j+8,k,k+8),axis=1)))
    caps=np.stack((np.zeros(6,int),np.arange(1,7),np.arange(2,8)),axis=1)
    return tubes[:,np.concatenate((tri,caps,caps+8))].reshape(-1,3,3)

def measure(code,models=root/'Assets/Resources/Models'):
    director=tape(code)
    groups=[];names=[]
    path=models/(code+'Surrounds.sgmesh')
    if path.exists():
        for name,kind,p,ix in pieces(path):
            tri=cylinder(p,director.data) if kind=='Grove' else p[ix]
            if len(tri):groups.append(tri);names.append(name)
    if code=='TK':
        # Main-package architecture and both sets of newly planted trees
        # must leave replay sightlines unobstructed just like the west wing.
        for label,kind,p,f in chunks('Shiodome'):
            if 'Ward ' not in label:continue
            tri=cylinder(p,director.data) if kind=='Grove' else p[f]
            if len(tri):groups.append(tri);names.append(label)
    if code=='LS':
        for label,kind,p,f in chunks('Laguna'):
            if label.endswith('Paddock buildings') or label.endswith('Paddock glass'):
                pairs=(15864,16680) if kind=='World' else (2448,2544)
                ix=f[(f.min(axis=1)>=pairs[0])&(f.max(axis=1)<pairs[1])]
                groups.append(p[ix]);names.append(label)
                q=p[pairs[0]:pairs[1]]
                d,i=cKDTree(director.data[:,:2]).query(q[:,[0,2]])
                assert np.min(d-director.data[i,10])>3.85
    director.scene=rtcore_scene.EmbreeScene()
    geometry=TriangleMesh(director.scene,np.ascontiguousarray(np.concatenate(groups),'f'))
    counts=np.cumsum([len(mesh) for mesh in groups])
    rays=received=lenses=0
    for l in range(3):
        camera=director.angle[l]
        step=np.any(camera!=np.roll(camera,1,axis=0),axis=1)
        cuts=np.flatnonzero(step)
        assert len(cuts)
        for a,b in zip(cuts,np.r_[cuts[1:],cuts[0]+director.n]):
            if camera[a,3]<1.:continue
            eye=camera[a,:3]
            if l==1 and a>=director.n/2:a-=director.n;b-=director.n
            samples=director.targets(a,b,pit=l==1,detailed=True)
            delta=(samples-eye).astype('f')
            d=np.linalg.norm(delta,axis=1)
            origin=np.ascontiguousarray(np.broadcast_to(eye,delta.shape),'f')
            info=director.scene.run(origin,delta/np.maximum(d,.001)[:,None],np.maximum(d-.047,.005),output=1)
            ids=info['primID'];positive=ids[ids>=0]
            lenses+=1;rays+=len(delta);received+=len(positive)
            if len(positive):
                labels=np.unique(np.searchsorted(counts,positive,side='right'))
                print(code,l,a,b,'occluded',len(positive),eye,[names[k] for k in labels])
    return [code,lenses,rays,received]

if __name__=='__main__':
    p=ArgumentParser()
    p.add_argument('codes',nargs='*')
    p.add_argument('--out',type=Path)
    p.add_argument('--check',action='store_true')
    p.add_argument('--models',type=Path,default=root/'Assets/Resources/Models')
    args=p.parse_args()
    codes=args.codes or sorted({'LS',*(q.name[:2] for q in args.models.glob('??Surrounds.sgmesh'))})
    results=[]
    for code in codes:
        results.append(measure(code,args.models));print(*results[-1],flush=True)
    if args.out:
        with args.out.open('w',newline='') as f:csv.writer(f).writerows([['code','lenses','rays','blocked_by_new_geometry'],*results])
    if args.check:assert results and all(r[1] and r[-1]==0 for r in results)

