"""Check installed aero extensions against each original, unmodified shell.

    .work/py Tests/AeroKits.py [model file keys ...] > report.csv

Coordinates in mm. Negative arch clearance means a vertex overlaps the
longitudinal wheel sweep, but may still be on the inboard side. Pipe
clearance applies only to rear pieces. Edge hits verify that the kit fits
through the mounting surfaces on both sides. They are not a penetration
test. Loaded, lowered cars are checked separately by Unity's kitfit.
"""
from collections import defaultdict
import csv
from pathlib import Path
import sys
import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

ROOT=Path(__file__).resolve().parents[1]
sys.path[:0]=[str(ROOT/'SourceArt'/sub) for sub in ('Blender','Vehicles','.')]
import detail
from roadkits import chunks,design,dimensions


def shell(name):
    groups=[]
    for ob,mat,p,f in chunks(name):
        if ob.startswith(('OEM','Splitter','Spoiler','Blade','Hardtop','Steer','Cabin')):continue
        if mat.split('@',1)[0] in ('Interior','Factory','FactoryBase'):continue
        q=p[f]
        groups.append(q[q[:,:,1].min(1)<=.62])
    return np.concatenate(groups)


def audit(name,parts):
    assert sorted(k for k,*_ in parts)==[1,2,3,4,5,6],name
    _,width,_,base,_,_,rf,rr,wf,wr=dimensions[name]
    scene=rtcore_scene.EmbreeScene()
    mesh=TriangleMesh(scene,shell(name))
    for k,p,n,f in sorted(parts,key=lambda a:a[0]):
        assert np.isfinite(p).all() and np.isfinite(n).all(),(name,k)
        tri=p[f]
        e=np.stack((tri,np.roll(tri,-1,axis=1)),-2).reshape(-1,2,3)
        o=e[:,0]
        edge=e[:,1]-o
        length=np.linalg.norm(edge,axis=1)
        direction=edge/np.maximum(length[:,None],1.e-9)
        depth=scene.run(o.copy(),direction.copy(),query='DISTANCE')
        x=o[(depth<length)&(depth>=0),0]
        gap=np.max(abs(p[:,0]))-.5*width
        radius=np.where(p[:,2]>0,np.hypot(rf,.65*wf),np.hypot(rr,.65*wr))
        arch=np.abs(np.abs(p[:,2])-base*.5)-radius
        pipes=[]
        if k>=5:
            for off,w,lim in design[name].pipes:
                seat=p[abs(p[:,0]*1000-off)<w+1,1]
                if len(seat):pipes.append(lim-seat.max()*1000)
        area=np.linalg.norm(np.cross(tri[:,0]-tri[:,1],tri[:,0]-tri[:,2]),axis=1)
        yield (name,k,len(f),round(gap*1000),round(p[:,1].min()*1000),
               round(arch.min()*1000),round(min(pipes)) if pipes else '',
               int((x<0).sum()),int((x>0).sum()),round(np.linalg.norm(n,axis=1).min(),4),
               int((area<1.e-9).sum()))


def main():
    kits=defaultdict(list)
    for ob,mat,pivot,v,f in detail.load('RoadKits'):
        key,index=ob.decode().rsplit('-',1)
        kits[key].append((int(index),v['p']+np.float32(pivot),v['n'],f.reshape(-1,3)))
    report=csv.writer(sys.stdout,lineterminator='\n')
    report.writerow(('model','piece','triangles','outboard_mm','height_mm',
                     'arch_mm','pipe_mm','left_hits','right_hits','min_normal','degenerate'))
    for key in sys.argv[1:] or kits:
        assert key in kits and key in design,key
        report.writerows(audit(key,kits[key]))


if __name__=='__main__':main()
