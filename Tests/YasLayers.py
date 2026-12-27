"""Measure the Yas T1 pit link and overhead deck in the shipped Blender meshes."""
import argparse
import csv
from pathlib import Path
import numpy as np
from scipy.spatial import cKDTree
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

from DistrictViews import tape
import circuitlight as sky


def inspect(check=False):
    path=tape('YM')
    assert path.branch is not None
    sky.initialise('YM')
    faces=[];beams=[];fixtures=[]
    for name,kind,p,ix in sky.chunks('Marina'):
        if name.endswith('retaining walls'):faces.append(p[ix])
        if name.endswith('portal and seams'):beams.append(p[ix])
        if name.endswith('recessed fluorescents'):fixtures.append(p.reshape(-1,24,3))
    tube=rtcore_scene.EmbreeScene()
    obstacles=rtcore_scene.EmbreeScene()
    ceiling=TriangleMesh(tube,np.ascontiguousarray(np.concatenate(faces),'f'))
    lining=TriangleMesh(obstacles,np.ascontiguousarray(np.concatenate(faces+beams),'f'))
    lights=np.concatenate(fixtures)
    light=lights.mean(axis=1)
    s=np.arange(path.start+65,path.start+193)+.5
    def line(station,d=.0):return path.service(station,path.lane(station)+d,.0)
    p=line(s);front=line(s+.5)-line(s-.5)
    front/=np.linalg.norm(front,axis=1)[:,None]
    def shoot(scene,src,up=True):
        d=np.zeros_like(src,dtype='f')
        d[:,1]=1. if up else -1.
        return scene.run(np.ascontiguousarray(src,'f'),d,np.full(len(src),160.,'f'),query='DISTANCE')
    # Start below all ceilings but above the service ribbon. The top
    # scene includes both paved surfaces, cut earth and the harbour.
    roof=p[:,1]+.5+shoot(tube,p+[0,.5,0.])
    lower=p[:,1]+.5-shoot(sky.base,p+[0,.5,0.],False)
    upper=p[:,1]+70.-shoot(sky.base,p+[0,70.,0.],False)
    free=np.min(np.stack([shoot(obstacles,line(s,d)+[0,.5,0.])+.5 for d in (-2.54,0,2.54)]),axis=0)
    gap,closest=cKDTree(path.data[:,:2]).query(p[:,[0,2]])
    v=p[:,[0,2]]-path.data[closest,:2]
    lateral=np.sum(v*path.data[closest,3:5][:,::-1]*[1.,-1.],axis=1)
    buried=upper>roof+.02
    lum=cKDTree(light[:,[0,2]]).query(p[:,[0,2]])[0]
    cross=gap.argmin()
    print(len(s),'cross sections,',len(light),'strip lights,',buried.sum(),'under upper terrain')
    print('Clearances',np.round([np.min(roof-lower),np.max(roof-lower),np.min(free)],4))
    print('Crossing',s[cross],closest[cross],np.round([*p[cross],*front[cross],lower[cross],roof[cross],upper[cross]],4))
    if check:
        assert len(lights)==48 and np.isfinite(light).all()
        assert np.max(np.abs(lower-p[:,1]+.016))<.036
        assert np.all((roof-lower>4.06)&(roof-lower<4.21)) and np.min(free)>3.69
        assert np.max(lum)<7.5
        # The approach earth tapers to the slab at the portal. Check the
        # wall cap thickness there and the full deck over the racing line.
        assert np.min(upper[buried]-roof[buried])>.17 and buried[cross]
        main=gap<=path.data[closest,6]
        assert np.min(upper[main]-lower[main])>5.4
        assert gap[cross]<.75
    report=np.column_stack((s,p,front,lower,roof,free,upper,closest,lateral,lum,buried.astype(int)))
    return np.round(report,4)


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--check',action='store_true')
    p.add_argument('--out',type=Path)
    args=p.parse_args()
    rows=inspect(args.check)
    if args.out:
        with args.out.open('w',newline='') as f:
            csv.writer(f).writerows([['service_m','x','y','z','forward_x','forward_y','forward_z',
                'floor_y','roof_y','min_clearance_m','ground_y','racing_station_m','racing_offset_m',
                'nearest_light_horizontal_m','beneath_upper'],*rows])
