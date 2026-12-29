"""Projection and clearance on the actual three exported Eifel layouts."""
from pathlib import Path
import numpy as np,sys
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
base=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(base/'SourceArt/Blender'),str(base/'SourceArt')]
from circuitlight import chunks
from eifel import carousel

def read(code):
    path=base/f'Assets/Resources/Courses/{code}.bytes'
    _,n,_,a,b,box,s1,s2=np.fromfile(path,'<i4',count=8)
    t=np.fromfile(path,'<f4',offset=32,count=n*15).reshape(-1,15)
    return t,n,a,b,box

def verify(id,code):
    t,n,start,end,box=read(code)
    tri=[];labels=[];obstacles=[];obNames=[]
    for obj in ['Eifel','EifelSurrounds']:
        for label,surface,p,f in chunks(obj):
            if label.startswith('@') and not (int(label[1])&(1<<id)):continue
            if surface in ('Field','Concrete','World','Safety','Mesh','Window','Wood','Paddock','SuiteGlass','Landmark','Crowd','Glass','Light','Uniform','CurtainWall','Lattice'):
                obstacles.append(p[f]);obNames.append(label)
            if surface in ('Asphalt','Paddock','Kerb','Mark'):
                tri.append(p[f]);labels.append(label)
    def scene(buf):
        bvh=rtcore_scene.EmbreeScene()
        objects=TriangleMesh(bvh,np.ascontiguousarray(np.concatenate(buf),dtype=np.float32))
        return bvh,objects,np.cumsum([len(f) for f in buf])
    surf,meshes,spans=scene(tri)
    ob,mesh2,limits=scene(obstacles)
    samples=[];badHeights=0;surfacePoints=0;peak=0
    for s in (np.arange(0,n,.75),np.arange(start,end,.5)):
        r=s%n;j=r.astype(int);u=(r-j)[:,None]
        frame=t[j]*(1-u)+t[(j+1)%n]*u
        pit=s[0]<0
        for side in ([frame[:,11]+x for x in (-.92,0,.92)] if pit else [frame[:,6]*x for x in (-.953,-.5,0,.5,.953)]):
            h=frame[:,2]-frame[:,7]*side+carousel(frame[:,7],side)
            q=np.column_stack((frame[:,0]+frame[:,4]*side,h,frame[:,1]-frame[:,3]*side)).astype('f')
            v=np.tile([0,-1.,0],(len(q),1)).astype('f')
            out=surf.run(q+[np.float32(0),np.float32(.33),np.float32(0)],v,output=1)
            delta=.33-out['tfar']
            bad=abs(delta)>.061
            badHeights+=int(bad.sum())
            surfacePoints+=len(delta)
            peak=max(peak,np.max(abs(delta)))
            if bad.any():print(code,'road height',len(s),pit,bad.sum(),s[bad][:8],np.round(delta[bad][:8],3),flush=True)
            out=ob.run(q+v*-.063,-v,np.full(len(q),2.51,'f'),output=1)
            mask=(out['primID']>=0)&(out['tfar']<2.5)
            for i in np.flatnonzero(mask):
                label=obNames[np.searchsorted(limits,out['primID'][i],side='right')]
                samples.append((label,pit,s[i],side[i],out['tfar'][i]))
    from collections import Counter
    print(code,'occlusions',len(samples),Counter(x[0] for x in samples).most_common(8))
    for label,_ in Counter(x[0] for x in samples).most_common(5):print(next(x for x in samples if x[0]==label))
    print(code,surfacePoints,'samples, largest surface discrepancy incl. markings',round(float(peak)*1000,1),'mm',flush=True)
    return len(samples)+badHeights
if __name__=='__main__':
    failures=sum(verify(i,code) for i,code in enumerate(['NN','NG','NE']))
    if failures:raise SystemExit(f'{failures} failed samples')
