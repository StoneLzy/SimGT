"""Check actual Blender cone geometry against the 3D racing and service paths."""
import argparse
import csv
from pathlib import Path
import sys
import numpy as np
from scipy.spatial import cKDTree
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from DistrictViews import tape
from TokyoWest import root,pieces
from circuitlight import sites

sys.path.insert(0,str(root/'SourceArt'))
from pitmarkers import cones,TAPER
from pitgates import GATES


def read(path):
    for name,kind,p,ix in pieces(path):
        if kind=='Mark' and name.endswith('Pit markings'):
            # Each of three 8-sided cylinders has two wall rings and two
            # separate cap rings. Use the foot ring, not a bounding box.
            parts=p[-11*96:].reshape(11,96,3)
            assert np.allclose(np.ptp(parts[:,:,1],axis=1),.411,atol=.0002),name
            ring=parts[:,:8]
            centre=np.mean(ring,axis=1,dtype='d')
            assert np.allclose(np.linalg.norm(ring-centre[:,None,:],axis=2),.156,atol=.0003)
            return name,ring,centre
    raise ValueError('pit markings missing in '+str(path))


def check(code,path,strict):
    d=tape(code)
    label,foot,centres=read(path)
    s,m,drop=np.asarray(list(cones(code,d.entry))).T
    target=d.point(s,d.side*(d.data[np.rint(s).astype(int)%d.n,6]+m),drop)
    a,b=GATES[code][0]
    q=np.arange(a-30,b+52,.018)
    lane=d.service(q,d.lane(q),.0)
    gap,idx=cKDTree(lane[:,[0,2]]).query(centres[:,[0,2]])
    route=d.node(q)
    delta,j=cKDTree(route[:,:2]).query(centres[:,[0,2]])
    edge=delta-route[j,6]
    p=foot.reshape(-1,3)
    lo=p.min(axis=0)-[.45,.6,.45]
    hi=p.max(axis=0)+[.45,.6,.45]
    land=[];structures=[]
    for name,kind,v,f in pieces(path):
        if kind in ('Grove','Branch','Mark','Uniform','Flag','Crowd','Mesh'):continue
        if (v.max(axis=0)<lo).any() or (v.min(axis=0)>hi).any():continue
        triangles=v[f]
        take=triangles[(triangles.max(axis=1)>=lo).all(axis=1)&(triangles.min(axis=1)<=hi).all(axis=1)]
        if not len(take):continue
        if kind in ('Field','Gravel','Paddock','Asphalt','Kerb','SafetySurface'):land.append(take)
        else:structures.append(take)
    def test(rows):
        if not rows:return np.full(len(p),2.)
        scene=rtcore_scene.EmbreeScene()
        geom=TriangleMesh(scene,np.ascontiguousarray(np.concatenate(rows),'f'))
        origin=np.ascontiguousarray(p+[0,.6,0],'f')
        down=np.repeat(np.float32([[0,-1,0]]),len(p),axis=0)
        return scene.run(origin,down,np.float32(1.2),query='DISTANCE')
    height=test(land)-.6
    blocked=int(np.sum(test(structures)<.76))
    error=np.max(np.linalg.norm(centres-target,axis=1))
    if strict:
        assert error<.002,code
        assert q[j].min()>a and q[j].max()<b-1.75,code
        assert np.all(np.diff(q[j])>1.2),code
        assert edge.min()>1.28 and gap.min()>1.98,code
        assert height.min()>-.045 and height.max()<.0007 and not blocked,code
    return [code,label[:4],len(centres),round(q[j].min(),3),round(q[j].max(),3),
            round(q[idx[np.argmin(gap)]],3),round(gap.min(),4),round(edge.min(),4),
            round(height.min(),5),round(height.max(),5),len(p),blocked]


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('codes',nargs='*')
    cli.add_argument('--check',action='store_true')
    cli.add_argument('--models',type=Path,default=root/'Assets/Resources/Models')
    cli.add_argument('--out',type=Path)
    args=cli.parse_args()
    rows=[]
    for code in args.codes or sorted(TAPER):
        row=check(code,args.models/(sites[code][0]+'.sgmesh'),args.check)
        rows.append(row)
        print(*row,flush=True)
    if args.out:
        with args.out.open('w',newline='') as f:
            csv.writer(f).writerows([['site','part','cones','first_m','last_m','nearest_service_m',
                'min_lane_distance_m','min_edge_distance_m','base_gap_min_m','base_gap_max_m',
                'foot_samples','blocked'],*rows])
