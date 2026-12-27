"""Check Blender supplements against road width, banking and pit positions.
Run .work/py Tests/Districts.py --out Docs/Tests/Districts.csv --check
"""
from argparse import ArgumentParser
from pathlib import Path
import csv
import numpy as np
from scipy.spatial import cKDTree
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from TokyoWest import pieces,root
from DistrictViews import tape

def check(code,directory=root/'Assets/Resources/Models'):
    path=directory/(code+'Surrounds.sgmesh')
    director=tape(code)
    route=director.data
    road=cKDTree(route[:,:2])
    blocks=[];count=faces=stems=0
    margin=10000.;largest=0;nearest=10000.
    for label,kind,p,ix in pieces(path):
        count+=1;faces+=len(ix)
        if kind=='Grove':
            assert len(p)%4==0 and len(ix)*2==len(p)
            q=p.reshape(-1,4,3)
            centre=q.mean(axis=1)
            h=q[:,3,1]-q[:,0,1]
            assert np.min(h)>1 and np.max(h)<66,label
            stems+=len(q);largest=max(largest,len(q))
            dist,i=road.query(centre[:,[0,2]])
            nearest=min(nearest,float(np.min(dist-route[i,6])))
            # A fully turned plane with wind and azimuth motion.
            margin=min(margin,float(np.min(dist-route[i,6]-h*.55)))
        blocks.append(p[ix])
    scene=rtcore_scene.EmbreeScene()
    shape=TriangleMesh(scene,np.ascontiguousarray(np.concatenate(blocks),'f'))
    obstructions=0;nr=0;pit=0
    station=np.arange(director.n)
    for d in np.linspace(-1.03,1.03,17):
        origin=director.point(station,d*route[:,6],-.17)
        nr+=len(origin)
        cast=np.tile(np.array([0.,1.,0.],'f'),(len(origin),1))
        distance=scene.run(np.ascontiguousarray(origin,'f'),cast,np.full(len(origin),7.99,'f'),query='DISTANCE')
        obstructions+=int(np.sum(distance<7.98))
    # Spielberg, Spa and Yas have separate service lanes including a tunnel.
    # Their actual branch elevation is not the adjacent racing surface.
    station=np.arange(director.entry,director.exit+.01,.5)
    lane=director.lane(station)
    for d in (-1.61,-.895,0.,.895,1.61):
        origin=director.service(station,lane+d,-.17)
        if not len(origin):continue
        nr+=len(origin)
        cast=np.tile(np.array([0.,1.,0.],'f'),(len(origin),1))
        distance=scene.run(np.ascontiguousarray(origin,'f'),cast,np.full(len(origin),5.,'f'),query='DISTANCE')
        pit+=int(np.sum(distance<4.99))
    return [code,path.stat().st_size,count,faces,stems,largest,round(nearest,3),round(margin,3),nr,obstructions,pit]

if __name__=='__main__':
    parser=ArgumentParser()
    parser.add_argument('sites',nargs='*')
    parser.add_argument('--out',type=Path)
    parser.add_argument('--models',type=Path,default=root/'Assets/Resources/Models')
    parser.add_argument('--check',action='store_true')
    args=parser.parse_args()
    rows=[]
    for code in args.sites or sorted(p.name[:2] for p in args.models.glob('??Surrounds.sgmesh')):
        result=check(code,args.models)
        print(*result,flush=True)
        rows.append(result)
    if args.out:
        with args.out.open('w',newline='') as stream:
            csv.writer(stream).writerows([['site','bytes','components','faces','stems','max_stems_per_mesh',
                'stem_asphalt_m','crown_clearance_m','probes','road_blocks','pit_blocks'],*rows])
    if args.check:
        assert rows
        assert all(r[-2]==r[-1]==0 and r[5]<=16383 and r[7]>0 for r in rows)

