"""Probe upper earth faces and overhangs in the complete service corridors.

Service stations use the driving lane, including detached curves and Daytona
banking. The inner sweep represents the space around a driver's car. The
outer sweep records nearby ground surfaces in the field of view, which need
individual inspection if a narrow pit exit legitimately skirts a hillside.
"""
from pathlib import Path
import argparse
import csv
import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from DistrictViews import tape
from TokyoWest import pieces,root
from circuitlight import sites

EARTH={'Field','Gravel','Paddock','Water','Asphalt','SafetySurface'}
SKIP={'Grove','Branch','Uniform','Crowd','Flag','Mesh','Ranges','Strait'}


def sweep(code,models,report,checks):
    director=tape(code)
    lane=np.arange(director.entry+.03,director.exit,.137)
    mid=director.service(lane,director.lane(lane),.0)
    lo=mid.min(axis=0)-[6.,.5,6.]
    hi=mid.max(axis=0)+[6.,5.5,6.]
    parts=[];names=[];labels=[]
    for model in (sites[code][0],code+'Surrounds'):
        for name,kind,v,f in pieces(models/(model+'.sgmesh')):
            if kind in SKIP or (v.max(axis=0)<lo).any() or (v.min(axis=0)>hi).any():continue
            face=v[f]
            near=face[(face.max(axis=1)>=lo).all(axis=1)&(face.min(axis=1)<=hi).all(axis=1)]
            if not len(near):continue
            labels.append(np.full(len(near),len(names),np.int32))
            names.append((name,kind))
            parts.append(near)
    labels=np.concatenate(labels)
    earth=np.array([kind in EARTH for _,kind in names])[labels]
    triangles=np.concatenate(parts)
    def measure(label,mask,width,ceiling,spacing,scope):
        scene=rtcore_scene.EmbreeScene()
        model=TriangleMesh(scene,np.ascontiguousarray(triangles[mask],'f'))
        group=labels[mask]
        count=hits=0
        def cast(src,dir,dist,stations,side):
            nonlocal count,hits
            count+=len(src)
            hit=scene.run(np.ascontiguousarray(src,'f'),np.ascontiguousarray(dir,'f'),
                          np.ascontiguousarray(dist,'f'))
            index=np.nonzero(hit>=0)[0]
            if not len(index):return
            hits+=len(index)
            table=group[hit[index]]
            for k in np.unique(table):
                at=index[table==k]
                grid=stations[at]
                report.append([code,label,side,*names[k],len(grid),round(grid.min(),2),round(grid.max(),2)])
        stations=np.arange(*scope,spacing)
        d=director.lane(stations)
        left=director.service(stations,d-width,.0)
        right=director.service(stations,d+width,.0)
        origin=director.service(stations,d,.0)
        # Cast across wall boundaries and upwards. Heights on the opposite
        # side of a bank use the road profile at the corresponding offset.
        h=np.arange(.112,ceiling,.137)
        for side,edge in [('left',left),('right',right)]:
            p=np.repeat(origin,len(h),axis=0)
            p[:,1]+=np.tile(h,len(origin))
            ray=np.repeat(edge-origin,len(h),axis=0)
            length=np.linalg.norm(ray,axis=1)
            cast(p,ray/length[:,None],length,np.repeat(stations,len(h)),side)
        offsets=np.linspace(-width,width,int(np.ceil(2*width/.131))+1)
        u=np.repeat(stations,len(offsets))
        p=director.service(u,director.lane(u)+np.tile(offsets,len(d)),.112)
        cast(p,np.broadcast_to([0,1,0],p.shape),np.full(len(p),ceiling-.112),u,'up')
        return [count,hits]
    span=(director.entry+.16,director.exit-.14)
    body=measure('body',np.ones(len(labels),bool),1.09,1.81,.137,span)
    side=measure('verge',earth,2.855,3.76,.137,span)
    if checks:
        assert not body[1] and not side[1],report[-6:]
    if code=='YM':
        portal=measure('portal',earth,2.855,3.86,.059,(294.,687.))
        if checks:assert not portal[1],report[-5:]
    else:portal=['','']
    print(code,director.entry,director.exit,body,side,portal,flush=True)
    return [code,director.entry,director.exit,*body,*side,*portal]


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('codes',nargs='*')
    cli.add_argument('--models',type=Path,default=root/'Assets/Resources/Models')
    cli.add_argument('--check',action='store_true')
    cli.add_argument('--out',type=Path)
    cli.add_argument('--detail',type=Path)
    args=cli.parse_args()
    report=[]
    rows=[sweep(code,args.models,report,args.check) for code in args.codes or sorted(sites)]
    if args.out:
        with args.out.open('w',newline='') as f:
            csv.writer(f).writerows([['course','entry','exit','body_rays','body_hits','nearby_rays','nearby_hits',
                                       'YM_portal_rays','YM_portal_hits'],*rows])
    if args.detail:
        with args.detail.open('w',newline='') as f:
            csv.writer(f).writerows([['course','test','direction','piece','kind','hits','start','end'],*report])
