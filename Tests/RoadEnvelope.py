"""Sweep the packaged race and service surfaces in Unity coordinates.
Unlike the Blender corridor check, this includes the shell of the road,
terrain, markings and pit floor, using the exported interchange triangles.
Use .work/py Tests/RoadEnvelope.py YM TK PI DY from the project root.
"""
from pathlib import Path
import sys
import numpy as np
root=Path(__file__).resolve().parents[1]
sys.path[:0]=[str(root/'SourceArt'),str(root/'SourceArt/Blender')]
from survey import Circuit,unit,right
from europe import service_position
from circuitlight import sites,chunks
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

def check(code):
    c=Circuit(code)
    scene=rtcore_scene.EmbreeScene()
    triangles=[];parts=[];end=0
    for name,kind,vertices,indices in chunks(sites[code][0]):
        if kind in ('CanopyAO','Ranges','Crowd','Branch','Grove'):continue
        triangles.append(vertices[indices])
        end+=len(indices)
        parts.append((end,name))
    data=np.ascontiguousarray(np.concatenate(triangles),dtype=np.float32)
    mesh=TriangleMesh(scene,data)
    total=failed=0
    def sweep(path,station,p):
        nonlocal total,failed
        floor=p[:,[0,2,1]].astype('f').copy(order='C')
        source=floor.copy();source[:,1]+=2.055
        direction=np.zeros_like(source);direction[:,1]=-1
        hit=scene.run(source,direction,np.full(len(source),3,'f'),output=1)
        error=2.055-hit['tfar']
        bad=(hit['primID']<0)|(error<-.063)|(error>.083)
        # Test the entire interior and the roof up to two metres from
        # below, so a legitimate overhead bridge is not a false alarm.
        origin=floor.copy();origin[:,1]+=.112
        collision=scene.run(origin,-direction,np.full(len(source),1.94,'f'),output=1)
        bad|=collision['primID']>=0
        total+=len(p)
        if bad.any():
            print(code,path,'blocked or missing',int(bad.sum()),end=' ')
            ids=np.where(bad)[0];failed+=len(ids)
            for group in np.split(ids,np.where(np.diff(ids)>2)[0]+1)[:6]:
                j=group[0];index=hit['primID'][j];name=next(name for bound,name in parts if index<bound)
                print(f"{station[j]:.1f}-{station[group[-1]]:.1f} {error[j]:.3f}m {name if index>=0 else 'no surface'}",end=', ')
            print()
    s=np.arange(0,c.n,.5)
    width=np.interp(s,c.s,c.w,period=c.n)
    for k in [-1.,-.5,0.,.5,1.]:
        sweep('track '+str(k),s,c.pos(s,k*(width-.095)))
    s=np.arange(c.entry,c.exit,.25)
    d=np.interp(s,c.s,c.pit,period=c.n)
    lane=service_position(c,s,d)
    axis=right(unit(np.gradient(lane[:,:2],axis=0)))
    bank=np.interp(s,c.s,c.bank,period=c.n)
    if code=='DY':bank*=np.clip(1+(d+np.interp(s,c.s,c.w,period=c.n))/1.24,0,1)
    if hasattr(c,'link'):
        span=(s>=c.linkStart)&(s<=c.linkEnd)
        bank[span]=np.interp(s[span]-c.linkStart,np.arange(len(c.link)),c.link[:,3])
    for k in [-1.09,0.,1.09]:
        sweep('pits '+str(k),s,lane+np.c_[axis,-bank]*k)
    print(code,total,'vertical tests,',failed,'exceptions')
    return failed

if __name__=='__main__':
    sys.exit(int(sum(check(code)for code in sys.argv[1:])!=0))
