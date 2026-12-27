"""Survey the Shiodome city from one driver's eye every eight metres.

Only report distances to the actual street blocks, not trees, rails or road
signs. A miss is a view corridor between buildings. It need not be bare sky.
Use separate sectors because a garden and a downtown street should not have
the same distribution. Include the western supplement in both comparisons.
"""
import argparse
import csv
import struct
from pathlib import Path

from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
import numpy as np
from scipy.spatial import cKDTree

from DistrictViews import tape
from TokyoWest import root,pieces

models=root/'Assets/Resources/Models'
zones={'Takeshiba':(0,950),'Hama':(950,2100),'Ginza':(2100,3100),
       'Shinbashi':(3100,3830),'Atago':(3830,4490),'Shiba':(5186,6784),'All':(0,6784)}
def dist(scene,p,direction,maximum):
    return scene.run(np.array(p,dtype='f',order='C',copy=True),np.array(direction,dtype='f',order='C',copy=True),
                     np.array(np.broadcast_to(maximum,(len(p),)),dtype='f',order='C',copy=True),query='DISTANCE')


def surfaces(package):
    with package.open('rb') as f:
        def take(fmt):return struct.unpack('<'+fmt,f.read(struct.calcsize('<'+fmt)))
        def string():return f.read(take('H')[0]).decode()
        assert f.read(4)==b'SGM3'
        for _ in range(take('i')[0]):
            name,kind=string(),string()
            x,y,z,n,m=take('fffii')
            if kind not in ('CityWall','CurtainWall') or 'Ward ' not in name:
                f.seek(36*n+12*m,1)
                continue
            raw=np.frombuffer(f.read(36*n),'<f4').reshape(-1,4,9)
            assert np.isfinite(raw[:,:,:6]).all() and np.isfinite(raw[:,:,7:]).all()
            f.seek(m*12,1)
            colours=raw[:,0,6].copy().view('<u4')&0xffffff
            uv=raw[:,:,7:]
            bands=np.floor(uv[:,:,1]/128.).astype(int)
            assert not np.any(np.ptp(bands,axis=1)),name
            tags=bands[:,0]
            assert np.all((tags>=0)&(tags<=8))
            assert np.all((tags==0)|((tags<=2)==(kind=='CurtainWall')))
            span=np.ptp(uv,axis=1)
            if tags.any():
                assert tags.min()>0 and np.allclose(uv,np.rint(uv),atol=.00001,rtol=0.)
                assert np.all(span>=1.) and np.all(span[:,1]<=118)
                assert np.all(uv[:,:,1].min(axis=1)==128.*tags+2.)
            p=raw[:,:,:3].mean(axis=1)+[x,y,z]
            bay=np.linalg.norm(raw[:,1,:3]-raw[:,0,:3],axis=1)/np.maximum(span[:,0],.01)
            height=np.ptp(raw[:,:,1],axis=1)/np.maximum(span[:,1],.01)
            for c,w,h,q,family in zip(colours,bay,height,p,tags):
                yield int(c),round(float(w),1),round(float(h),1),q[0],q[2],int(family)


def supports(scene,items,strict,out):
    # Full-height columns also catch an entire pole contained inside
    # a building. Horizontal rays test each corner, not its local pivot.
    rows=[]
    for key,parts in items.items():
        p=np.unique(np.concatenate(parts),axis=0)
        d=np.array([dist(scene,p,np.broadcast_to(axis,p.shape),250.)
                    for axis in np.vstack([np.eye(3),-np.eye(3)])])
        near=d.min(axis=0)
        roof=int((d[1]<249.999).sum())
        tight=int((near<.82).sum())
        if strict:assert roof==tight==0,(key,roof,tight,p[near.argmin()])
        rows.append([key,len(p),roof,tight,round(float(near.min()),4)])
    print('Support vertices',sum(r[1] for r in rows),'overhead hits',sum(r[2] for r in rows),
          'close contacts',sum(r[3] for r in rows),'smallest axis clearance',min(r[4] for r in rows))
    if out:
        with out.open('w',newline='') as f:
            csv.writer(f).writerows([['structure','unique_samples','above_250m_hits','within_82cm','axis_margin_m'],*rows])


def check(package,strict,hardware=None):
    road=tape('TK')
    r=road.data;tree=cKDTree(r[:,:2])
    tri=[];sections=0;courts=0
    parts={k:[] for k in ('Viaduct gantry lamps','Upper level','Bridge markers','Interchange ramps',
                          'Ramp delineators','Viaduct LED banks','Metro gantries','Guide markers',
                          'Park tunnel','Viaduct • columns','Tokyo Tower')}
    for name,kind,v,f in pieces(package):
        if 'Ward ' not in name:
            for label in parts:
                if label in name:parts[label].append(v)
            continue
        sections+=1;courts+=len(f)
        if kind in ('World','CityWall','CurtainWall','MetroPanel'):
            tri.append(v[f])
    for name,kind,v,f in pieces(models/'TKSurrounds.sgmesh'):
        if kind in ('CityWall','CurtainWall','World','MetroPanel'):tri.append(v[f])
    scene=rtcore_scene.EmbreeScene()
    keep=TriangleMesh(scene,np.ascontiguousarray(np.concatenate(tri),'f'))
    supports(scene,parts,strict,hardware)
    margin=[]
    for pit in (False,True):
        s=np.arange(road.entry,road.exit,.47) if pit else np.arange(0,road.n,.47)
        lane=road.lane(s) if pit else np.zeros(len(s))
        for sign in (.0,-1.,1.):
            off=sign*(2.85 if pit else road.node(s)[:,6]+.81)
            origin=(road.service if pit else road.point)(s,lane+off,-.26)
            height=dist(scene,origin,np.broadcast_to([0.,1.,0.],origin.shape),9.1)
            margin.extend(height[height<9.099])
    print('Ward groups',sections,'triangles',courts,'road',len(margin))
    if strict:
        assert not margin
    # 256 forward and flank rays per station between 1 and 32 degrees
    # above the horizontal. Exclude the underground part only.
    station=np.arange(0,road.n,8)
    station=station[(station<4490)|(station>=5186)]
    yaw,pitch=np.meshgrid(np.deg2rad(np.arange(-94.5,96.,3.)),
                           np.deg2rad([1.35,6.,15.,31.]))
    n=yaw.size
    s=np.repeat(station,n)
    yaw=np.tile(yaw.ravel(),len(station));pitch=np.tile(pitch.ravel(),len(station))
    p=road.point(s,np.zeros(len(s)),1.55)
    axis=r[s,3:5]
    forward=np.cos(yaw[:,None])*axis+np.sin(yaw[:,None])*axis[:,::-1]*[1.,-1.]
    direction=np.column_stack((forward[:,0]*np.cos(pitch),np.sin(pitch),forward[:,1]*np.cos(pitch)))
    distance=dist(scene,p,direction,890.)
    shape=distance.reshape(len(station),-1)
    walls=list(surfaces(package))
    colours=np.asarray([w[:3] for w in walls])
    centres=np.asarray([w[3:5] for w in walls])
    masks=np.bincount([w[5] for w in walls],minlength=9)
    print('Facade panels per class, including legacy',masks.tolist())
    if strict and masks[0]!=len(walls):
        assert masks[0]==0 and masks[1:].min()>0
        assert np.min(colours[:,1:])>0
    gap,place=tree.query(centres)
    rows=[]
    for zone,(a,b) in zones.items():
        relevant=(s>=a)&(s<b)
        d=distance[relevant]
        near=(place>=a)&(place<b)&(gap<=135.)
        fronts=colours[near]
        hues=len(np.unique(fronts[:,0]))
        grids,counts=np.unique(fronts[:,1:],axis=0,return_counts=True)
        repeat=100.*counts.max()/len(fronts)
        dense=np.mean(shape[(station>=a)&(station<b)]<42.,axis=1)
        vals=[100.*np.mean(d<32),100.*np.mean(d<75),100.*np.mean(d>=890.),
              100.*np.mean(dense>.48),repeat]
        result=[zone,a,b,len(d),len(fronts),hues,len(grids),*np.round(vals,3)]
        rows.append(result);print(*result,flush=True)
    return rows


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('--base',type=Path,default=models/'Shiodome.sgmesh')
    cli.add_argument('--out',type=Path)
    cli.add_argument('--structures',type=Path)
    cli.add_argument('--check',action='store_true')
    args=cli.parse_args()
    rows=check(args.base,args.check,args.structures)
    if args.out:
        with args.out.open('w',newline='') as f:
            csv.writer(f).writerows([['zone','from_m','to_m','rays','panels_under_135m','colours','grid_types',
             'hits_32m_pct','hits_75m_pct','open_890m_pct','dense_42m_pct','common_grid_pct'],*rows])
