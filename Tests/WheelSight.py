"""Side-view visibility using the actual exported Unity coordinates + parts.
Run .work/py Tests/WheelSight.py [--baseline] [model ...]. No screenshots needed.
Look through the openings of the OEM and replacement rims at the near side
of the car. Do not treat the legitimate strip of daylight below the floor as
missing geometry. Catch light leaks before the ray crosses the centre plane.
"""
import sys, math, csv, gc
from pathlib import Path
import numpy as np
import bpy
from mathutils.bvhtree import BVHTree
from mathutils import Vector
root=Path(__file__).resolve().parents[1]
sys.path[:0]=[str(root/'SourceArt'/d) for d in ['Blender','Vehicles','.']]
from production import settings
from Registry import cars
import detail
models={**{k:x[0] for k,x in settings.items()},**{k:m.metres for k,m in cars.items()}}
def bvh(parts):
    verts=[];triangles=[]
    for p,ix in parts:
        # Reindex only the triangles likely to cover the ray grid.
        if not len(ix):continue
        pick,idx=np.unique(ix.ravel(),return_inverse=True)
        triangles.extend((idx.reshape(-1,3)+len(verts)).tolist());verts.extend(p[pick].tolist())
    return BVHTree.FromPolygons(verts,triangles,all_triangles=True) if verts else None

def trayHeight(name,parts,wb):
    mesh=[]
    for label,key,pivot,verts,indices in parts:
        if label.startswith((b'OEM',b'Blade',b'Splitter',b'Steering',b'Spoiler')):continue
        v=verts['p']+pivot
        mesh.append(v[np.abs(v[:,2])<.28*wb,1])
    return float(np.clip(min(np.min(m) for m in mesh if len(m))-.012,.074,.152))

def test(name,add,report):
    length,width,height,wb,tf,tr,rf,rr,wf,wr=models[name]
    parts=list(detail.load(name))
    normal=[];wheels=[[] for i in range(4)]
    lower=trayHeight(name,parts,wb)
    for label,material,p,v,indices in parts:
        label=label.decode();k=material.decode().split('@')[0]
        if label.startswith('OEM'):
            wheels[int(label[3])].append((v['p'],indices.reshape(-1,3)));continue
        if k in ['Glass','Clear','ClearRed','Hand','Suit','Telemetry'] or label.startswith(('Blade','Splitter','Spoiler','Roundel','Hardtop')):continue
        P=v['p']+p
        if P[:,1].min()>.90:continue
        idx=indices.reshape(-1,3)
        okay=(np.abs(P[:,2])>.5*wb-.92)&(P[:,1]<.92)
        normal.append((P,idx[okay[idx].any(axis=1)]))
    shell=bvh(normal)
    liner=bvh(add) if add else None
    wheelkit=list(detail.load('Wheel'))
    total=np.zeros(7,dtype=int)
    for i in range(4):
        sign=-1 if i%2==0 else 1
        x,y,z=sign*(tf if i<2 else tr)*.5,(rf if i<2 else rr),wb*(.5 if i<2 else -.5)
        hub=Vector((x,y,z));r=y
        w=(wf if i<2 else wr)
        # Normalised to a plane behind the assembly at steering lock.
        offset=max(w*.5+.054,(.84 if i<2 else .51)*r)
        for kind in ('oem','forged'):
            if kind=='oem':wheel=bvh(wheels[i])
            else:
                wheel=bvh([(v['p']*(sign*w/.248,r/.334,r/.334),ix.reshape(-1,3))
                    for ob,mat,p,v,ix in wheelkit if ob.startswith(b'Rim2') or not ob.startswith(b'Rim')])
            for yaw,elevation in [(0,1),(-22,3),(24,5),(-43,6),(47,9),(0,11)]:
                yaw=math.radians(yaw);elevation=math.radians(elevation)
                d=Vector((sign*math.cos(yaw),math.tan(elevation),math.sin(yaw))).normalized()
                result=np.zeros(7,dtype=int)
                for radius in (.36,.462,.52,.558,.60,.65,.69,.72,1.013,1.051,1.09):
                    for angle in range(0,360,6):
                        a=math.radians(angle)
                        p=Vector((w*.387*sign,r*radius*math.sin(a),r*radius*math.cos(a)))
                        test=p+hub
                        if test.y-(offset+.387*w)*abs(d.y/d.x)<lower+.016:continue
                        if wheel.ray_cast(p+d*1.0,-d,1.67)[0] is not None:continue
                        origin=test+d*1.0
                        limit=abs(origin.x/d.x)
                        hole=shell.ray_cast(origin,-d,limit)[0] is None
                        hit=liner.ray_cast(origin,-d,limit)[0] if liner else None
                        end=0 if radius<1 else 3
                        result[end]+=1
                        if hole:
                            result[end+1]+=1
                            if hit is None:result[end+2]+=1
                        if hit is not None and abs(hit.x)>width*.5-.003:result[6]+=1
                total+=result
                if report:report.writerow([name,i,kind,round(math.degrees(yaw)),round(math.degrees(elevation)),*result])
    print(f'{name:10} sill={lower*1000:3.0f}  spoke {total[1]:4} -> {total[2]:4} / {total[0]:4}    arch {total[4]:4} -> {total[5]:4} / {total[3]:4}    poke={total[6]}',flush=True)
    return total

if __name__=='__main__':
    original='--baseline' in sys.argv
    keys=[n for n in sys.argv[1:] if not n.startswith('--')]
    folder=root/'.work/qa/floor'
    folder.mkdir(parents=True,exist_ok=True)
    liners={} if original else {ob.decode():[(v['p'],ix.reshape(-1,3))] for ob,k,p,v,ix in detail.load('Wheelhouses')}
    t=np.zeros(7,dtype=int)
    with open(folder/('stock.csv' if original else 'fitted.csv'),'w') as f:
        report=csv.writer(f)
        report.writerow('model,wheel,rims,yaw,pitch,n,before,through,narch,archEmpty,archOpen,poke'.split(','))
        for name in keys or models:
            if not (detail.folder/(name+'.sgmesh')).exists():continue
            t+=test(name,liners.get(name),report)
            gc.collect()
    print('TOTAL',t)
    if not original:
        assert t[6]==0
        assert t[2]<max(5,t[1]*.08)
