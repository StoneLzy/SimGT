"""Exercise SGR2 skip links from nine viewpoints using external vehicle rays.

Compare the driver's software path with an independent Embree traversal.
--base accepts an older package with identical geometry for paired counts.
--bounce shoots one secondary reflection from each visible specular part.
"""
import argparse
from pathlib import Path
import numpy as np
from CoachOutline import load,sample,scene as mesh_scene,shoot,views
from CoachOptions import decode,out,read,rtcore_scene,sweep,TriangleMesh,write


def reflected(name,o,d):
    parts=load(name,'')
    body=mesh_scene(name,parts,'')
    hit,z,idx,normal=shoot(body,o,d)
    # CoachPaint.Reflective. Use dry split normals before any optional
    # surface relief, wiper, machined rim and water perturbations.
    mats={b'Paint',b'Factory',b'Wrap',b'Glass',b'Carbon',b'FactoryBase',b'Clear',
          b'Metal',b'Tool',b'Mirror',b'Rim',b'SideMirror',b'Cup'}
    panels=np.array([row[1].split(b'@')[0] in mats for row in parts])
    dot=np.sum(d*normal,axis=1)
    take=hit&panels[idx]&(dot<0)
    n=normal[take]
    ray=d[take]-2*dot[take,None]*n
    p=o[take]+z[take,None]*d[take]+.009*n+.004*ray
    return p,ray


def trace(path,budget,bounce):
    roots,box,tri=read(path)
    enabled=tri[:,7]<=1
    grid=(np.indices((62,38),dtype='f').reshape(2,-1).T+np.float32([.17,.37]))/10-np.float32([3.1,1.9])
    rays=[sample(grid,az,el) for az,el in views]
    eye=np.concatenate([a for a,b in rays]);direction=np.concatenate([b for a,b in rays])
    near=.047 if bounce else .008
    for k,(name,nodes,faces,tags,option) in enumerate(decode(path)):
        o,d=reflected(name,eye,direction) if bounce else (eye,direction)
        scene=rtcore_scene.EmbreeScene()
        mesh=TriangleMesh(scene,np.ascontiguousarray(faces[option<=1],'f'))
        ref=scene.run(o+near*d,d,query='DISTANCE')+near if bounce else scene.run(o,d,query='DISTANCE')
        hit=ref<26
        stats={}
        distance,peak=sweep(roots[k],box,tri,o,d,enabled,budget,stats,near)
        stats.update(peak=peak,missed=int((hit^(distance<26)).sum()),
                     wrong_10mm=int((hit&(abs(distance-ref)>.01)).sum()))
        yield dict(model=name,rays=len(o),hits=int(hit.sum())),stats


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('package',type=Path,nargs='?',default=out)
    parser.add_argument('--base',type=Path)
    parser.add_argument('--base-budget',type=int,default=270)
    parser.add_argument('--bounce',action='store_true')
    parser.add_argument('--out',type=Path)
    parser.add_argument('--check',action='store_true')
    args=parser.parse_args()
    baseline=list(trace(args.base,args.base_budget,args.bounce)) if args.base else []
    rows=[]
    if baseline:
        def ordered(path):
            return np.sort(read(path)[2].view('V48').ravel())
        assert np.array_equal(ordered(args.base),ordered(args.package))
    for index,(row,counters) in enumerate(trace(args.package,384,args.bounce)):
        if baseline:
            before,prior=baseline[index]
            assert before==row
            row.update(('before_'+k,v) for k,v in prior.items())
        if args.check:
            assert counters['unfinished']==counters['missed']==counters['wrong_10mm']==0,(row,counters)
        row.update(counters)
        rows.append(row)
    n=sum(r['rays'] for r in rows)
    print(len(rows),'models',n,'rays',sum(r['hits'] for r in rows),'hits')
    for prefix in (['before_',''] if baseline else ['']):
        for k in counters:
            nums=[r[prefix+k] for r in rows]
            value=max(nums) if k=='peak' else sum(nums)
            print(prefix+k,value,round(value/n,4) if k in ('nodes','triangles') else '')
    write(args.out,rows)


if __name__=='__main__':main()
