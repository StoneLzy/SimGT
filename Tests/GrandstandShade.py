"""Identify long, continuously shadowed stretches alongside the grid.

References the camera-independent Blender geometry, the exported sun proxy
and the player's actual Metal depth readback. Run after -simSuite sunshadow:
.work/py Tests/GrandstandShade.py .work/QA282/sunshadow1600 --out spans.csv

Positive lateral offsets are to the driver's right. Station zero is the
timing line. A negative station is the approach on the previous lap.
"""
import argparse
import csv
from collections import Counter
from pathlib import Path
import numpy as np
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from SunCoverage import chunks, sites, dst, reduced, energy, IGNORE, lanes

STRUCTURES=('stand','bleach','canopy','roof','tribune','balcony','pavilion',
    'terrace','spectator','suite','rake','shade','sails','seating','tiers',
    'stadium','concourse','sky boxes','service bays','garage','pit building')
PARTS=('Dawn','Morning','Noon','Dusk')


def grid_suns(code):
    # Static start-of-race vectors in Weather.At and Atmosphere.Direction.
    light=np.fromfile(dst/'Light.bytes','<f4',count=201)
    for el,az,bank in [(3.13,3.121,1),(23.45,1.093,0),(47.87,0,0),(6.66,0,1)]:
        i=5+31*(code=='LS')+67*bank
        theta=np.arctan2(light[i+2],light[i])+az
        a=el*np.pi/180.
        yield [np.cos(theta)*np.cos(a),np.sin(a),np.sin(theta)*np.cos(a)]


def screen(code,folder,entries):
    if entries:
        n=int(entries[0]['count'])
        assert n%3==0
        direction=np.float32([[r[key] for key in 'xyz'] for r in entries])
        data=np.fromfile(folder/(code+'.bin'),'<f4')
        p=data[:n*3].reshape(-1,3)
        gpu=data[n*3:].reshape(len(entries),n,2)[:,:,0]
        uniq=np.unique(np.float32([r['time'] for r in entries]),return_index=True)[1]
        gpu=gpu[uniq]
        times=[float(entries[j]['time']) for j in uniq]
    else:
        p=lanes(code,.03)
        n=len(p)
        times=[]
        direction=np.empty((0,3),np.float32)
        uniq=[]
    count=len(times)
    sun=np.concatenate([direction[uniq],np.float32(list(grid_suns(code)))])
    structures=[];labels=[];counts=[]
    for name,kind,verts,faces in chunks(sites[code][0]):
        if kind in IGNORE or kind in ('Paddock','Asphalt','Field','Gravel','SafetySurface'):continue
        if not any(term in name.lower() for term in STRUCTURES):continue
        structures.append(verts[faces]);labels.append(name);counts.append(len(faces))
    if not structures:return
    solar=rtcore_scene.EmbreeScene()
    mesh=TriangleMesh(solar,np.ascontiguousarray(np.concatenate(structures),'f'))
    ids=np.stack([solar.run(p,np.tile(z,(n,1))) for z in sun])
    g=ids.reshape(len(sun),3,-1)
    blocked=g>=0
    proxy=energy(reduced(code),p,sun[count:]).reshape(4,3,-1)
    spacing=5
    grid=np.arange(-150,151)
    station=grid%(n//3)
    length=np.cumsum(counts)
    def name(group):
        parts=np.searchsorted(length,group[group>=0],side='right')
        return labels[Counter(parts).most_common(1)[0][0]]
    for i,part in enumerate(PARTS):
        for j,offset in enumerate([-3.75,0.,3.75]):
            cur=blocked[count+i,j,station]
            rises=np.flatnonzero(np.diff(np.r_[0,cur,0])>0)
            ends=np.flatnonzero(np.diff(np.r_[0,cur,0])<0)
            if not len(rises):continue
            k=(ends-rises).argmax()
            loc=np.arange(rises[k],ends[k])
            indices=station[loc]
            before,after=grid[loc[0]]*spacing,grid[loc[-1]]*spacing
            mask=g[count+i,j,indices]
            missed=(~proxy[i,j,indices]).sum()
            yield [code,part,offset,before,after,len(indices),int(missed),name(mask),'','']
    if not count:return
    # Largest average positive error in a 200 m window over all three
    # sampled lanes of a continuous day. Only count blocked source rays.
    def average(q):
        return sum(np.roll(q,k,axis=1) for k in range(-19,21))/40.
    expectation=blocked[:count].mean(1)
    shortfall=(1-gpu.reshape(count,3,-1))*blocked[:count]
    delta=average(shortfall.mean(1))
    i,j=np.unravel_index(np.argmax(delta),delta.shape)
    if delta[i,j]>0:
        a,b=j-20,j+19
        region=g[i,:,np.arange(a,b+1)%(n//3)]
        yield [code,'Cycle @ '+str(times[i]),'all',a*spacing,b*spacing,int((region>=0).sum()),'',
            name(region),round(100*average(expectation)[i,j],2),round(100*delta[i,j],2)]


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('folder',type=Path,nargs='?')
    parser.add_argument('--out',type=Path)
    opt=parser.parse_args()
    entries=[]
    if opt.folder:
        with (opt.folder/'occlusion.csv').open() as f:
            entries=list(csv.DictReader(f))
    rows=[]
    for code in sites:
        table=list(screen(code,opt.folder,[r for r in entries if r['venue']==code]))
        rows.extend(table)
        for r in table:
            if r[1] in PARTS and r[4]-r[3]>=300:print(*r,flush=True)
    if opt.out:
        with opt.out.open('w',newline='') as f:
            csv.writer(f).writerows([['site','sun','lateral_m','first_m','last_m','blocked_rays',
                'proxy_miss_rays','main_structure','window_shadow_pct','window_gpu_shortfall_pct'],*rows])
