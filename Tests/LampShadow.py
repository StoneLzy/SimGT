"""Compare the GPU floodlight silhouettes to full Blender render geometry.

The lighting bake and test use the same asset declarations, but project in
entirely different ways. The oracle traces centre rays directly against the
original triangles, without constructing a volume or a shadow proxy.
"""
import csv, sys, argparse
from pathlib import Path
from collections import defaultdict
import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'SourceArt/Blender'))
import lampbody

def check(where,out):
    lamps=np.array([[-2,5.75,4],[-11,9,17],[0,21,-5],[12,5,4]],'f')
    z,x=np.mgrid[:160,:128]
    p=np.column_stack((x.ravel()-63.5,np.zeros(x.size),z.ravel()-79.5)).astype('f')*.08
    delta=lamps[:,None,:]-p
    directions=delta/np.linalg.norm(delta,axis=2,keepdims=True)
    models=lampbody.garage()
    gpu=np.fromfile(where/'flood.bin','u1').reshape(len(models),3,4,len(p))/255.
    table=[]
    byModel=defaultdict(list)
    for slot,name in enumerate(models):
        roof=slot==len(models)-1
        parts=lampbody.meshes(name,roof)
        scene=rtcore_scene.EmbreeScene()
        ob=TriangleMesh(scene,parts[0])
        def trace(a):
            return np.stack([a.run(p,d,np.full(len(p),60,'f'))>=0 for d in directions])
        base=trace(scene)
        for wing in range(3):
            truth=base.copy()
            if len(parts[wing+1]):
                ss=rtcore_scene.EmbreeScene()
                ctrl=TriangleMesh(ss,parts[wing+1])
                truth|=trace(ss)
            for j in range(4):
                pixel=gpu[slot,wing,j]
                result=pixel>=.5
                hit=truth[j]
                combined=hit|result
                overlap=(hit&result).sum()/combined.sum()
                area=result.sum()/hit.sum()
                bias=(pixel.sum()-hit.sum())/hit.sum()
                mean=np.abs(pixel-hit).sum()/hit.sum()
                table.append([name,slot,int(roof),wing,j,len(hit),hit.sum(),result.sum(),round(overlap,6),round(area,6),round(bias,6),round(mean,6)])
                byModel[name].append(overlap)
    if out:
        with open(out,'w',newline='') as stream:
            w=csv.writer(stream)
            w.writerow('name slot roof wing lamp samples hit mask overlap ratio flux_bias l1'.split())
            w.writerows(table)
    print(len(table),'casts against',len(p)*len(table),'rays')
    for i in [8,9,10,11]:
        v=np.array([r[i] for r in table])
        print('overlap area bias error'.split()[i-8],np.round(np.percentile(v,[0,5,50,95,100]),4),'mean',np.round(v.mean(),4))
    for row in sorted(table,key=lambda a:a[8])[:5]:print(row)
    assert min(x[8] for x in table)>.84
    assert np.mean([x[8] for x in table])>.925

if __name__=='__main__':
    a=argparse.ArgumentParser()
    a.add_argument('folder',type=Path)
    a.add_argument('--out',type=Path)
    args=a.parse_args()
    check(args.folder,args.out)
