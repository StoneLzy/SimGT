"""Read only: inspect the built stadium light grid on both sides of the wall.

Use the same finite aperture as afterdark but trace from the actual surface,
including high seating and water below the racing deck. Test against the
base venue and its supplementary Blender geometry. Flux values represent
the red (pole) transfer channel before material response or the BRDF.
The optional wall audit applies only the directional diffuse response of
opaque concrete, at unit white with equal pole gain. Compare both normals
at one point to isolate direction from sampling the other side of a wall.
"""
from pathlib import Path
import argparse
import csv
import struct
import zlib

import numpy as np
from scipy.ndimage import map_coordinates
from scipy.spatial import cKDTree
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from DistrictViews import tape
from TokyoWest import root,folder
import circuitlight as sky
from floodaim import ground


def smooth(a,b,t):
    u=np.clip((t-a)/(b-a),0.,1.)
    return u*u*(3.-2.*u)


class Transfer:
    def __init__(self,code,files):
        raw=(files/(code+'Night.bytes')).read_bytes()
        tag,n,k,m,x,z,scale=struct.unpack_from('<4s3i3f',raw)
        assert tag in (b'SGN2',b'SGN5')
        self.code=code
        self.aimed=tag==b'SGN5'
        self.tag=tag.decode()
        self.lamps=np.frombuffer(raw,'<f4',m*4,28).reshape(m,4)[:,:3]
        offset=28+32*m
        bars=struct.unpack_from('<i',raw,offset)[0]
        decoded=zlib.decompress(raw[offset+4+32*bars+4*k*k:],-15)
        self.field=np.frombuffer(decoded,'u1').reshape(n,n,4 if self.aimed else 2).astype('f')/255.
        self.lower=self.aimed and code=='YM'
        self.corner=np.array([x,z])
        self.scale=n*scale
        if self.lower:
            assert n==1536 and not self.field[:640,:320,:2].any()
        if self.aimed:
            v=self.field[:,:,2:4]*2.-1.
            if self.lower:v[:640,:320]=0.
            assert np.max(np.linalg.norm(v,axis=2))<1.012

    def read(self,u,channel):
        return map_coordinates(self.field[:,:,channel],u[:,::-1].T,order=1,mode='nearest')

    def outdoor(self,p):
        u=(p[:,[0,2]]-self.corner)*self.scale-.5
        a=self.read(u,0)
        return 1.82*a*a

    def moment(self,p):
        if not self.aimed:return np.zeros((len(p),2))
        u=(p[:,[0,2]]-self.corner)*self.scale-.5
        return np.stack([self.read(u,2),self.read(u,3)],axis=1)*2.-1.

    def cover(self,p):
        # Bilinear at half-pixel centres, matching the SGN5 Metal path.
        xy=(p[:,[0,2]]-[424.,-202.])/.3-.5
        active=(p[:,1] > -7.4)&(p[:,1]<1.04)&(np.abs(p[:,[0,2]]-[472.,-154.])<47.7).all(axis=1)
        gate=np.zeros(len(p),'f')
        level=gate.copy();roof=gate.copy();source=gate.copy()
        if self.lower and active.any():
            part=xy[active]
            level[active]=self.read(part,2)*8.-8.
            height=p[active,1]-level[active]
            gate[active]=self.read(part,3)*(1.-smooth(4.13,4.32,height))
            part[:,1]+=320.
            source[active]=self.read(part,2)**2*1.82
            roof[active]=self.read(part,3)*3.-2.
        return gate,source,level,roof

    def wall(self,p,n):
        energy=self(p)
        up=np.clip(n[:,1],0.,1.)
        base=.095+.166*up
        if not self.aimed:return energy*base,energy*base
        mean=self.moment(p)
        horizontal=np.sum(mean*mean,axis=1)
        along=np.sum(n[:,[0,2]]*mean,axis=1)
        side=n[:,1]+along/np.sqrt(np.maximum(.411,1.-horizontal))
        spread=.138+.204*np.clip(1.-horizontal,0.,1.)
        angle=np.minimum(1.48,.5*(side+np.sqrt(side*side+spread*spread)))
        return energy*base,energy*(base+.229*angle-.041-.14*up)

    def __call__(self,p):
        energy=self.outdoor(p)
        if self.lower:energy*=1.-self.cover(p)[0]
        return energy


def passage(director,light,check,output):
    # Probe 2.8 m either side of the pit line as well as the driver's
    # eye and the underside of the ceiling. Never test just the lane axis.
    rows=[]
    station=np.arange(357.,485.01,.25)
    core=(station>=358)&(station<=484)
    for shift in (-2.8,-1.44,.0,1.44,2.8):
        p=director.service(station,director.lane(station)+shift,.0)
        q=p+[0,.106,0.]
        gate,power,h,roof=light.cover(q)
        target=p[:,1]+4.12+.03*np.cos((station-director.start)*.064)
        eye=light.cover(p+[0,1.271,0.])[0]
        arch=light.cover(p+[0,3.947,0.])[0]
        above=light.cover(p+[0,4.47,0.])[0]
        surface=ground(sky,p[:,[0,2]])
        deck=light.cover(surface)[0]
        exterior=light.outdoor(q)
        leak=light(q)
        inside=gate*power
        if light.lower:
            miss=np.abs(h-p[:,1]);slab=np.abs(roof-target)
            high=(surface[:,1]-p[:,1])>4.4
            if check:
                assert np.max(miss[core])<.046 and np.max(slab[core])<.046
                assert min(gate[core].min(),eye[core].min(),arch[core].min())>.992
                assert max(above.max(),deck[high].max())<.008
                assert np.max(leak[core])<.003
                assert np.percentile(inside[core],10)>.04
            rows.append([shift,int(core.sum()),np.max(miss[core]),np.max(slab[core]),gate[core].min(),
                         eye[core].min(),arch[core].min(),above.max(),deck[high].max(),
                         np.max(exterior[core]),np.max(leak[core]),*np.percentile(inside[core],[5,50,95])])
    if not light.lower:return
    print('YM local field at five offsets (peak mask and outside, then P05–P95)',flush=True)
    print(np.round(rows,5),flush=True)
    if output:
        with output.open('w',newline='') as stream:
            csv.writer(stream).writerows([['offset_m','samples','floor_error_max_m','roof_error_max_m',
                'gate_floor_min','gate_eye_min','gate_ceiling_min','gate_overhead_max','gate_on_course_max',
                'pole_before_max','pole_remaining_max','interior_p05','interior_p50','interior_p95'],*np.round(rows,6)])


def lining(director,light,check,output):
    """Probe the faces from gulf.py at 5 cm intervals, including the kick plate."""
    s=np.arange(366.,475.,.05)
    rows=[]
    for name,d,h in [('floor',2.68,.058),('kick',3.09-.119,.18),('lining',3.09,1.97)]:
        for side in (-1,1):
            p=director.service(s,director.lane(s)+d*side,h)
            gate,lamp,_,_=light.cover(p)
            power=gate*lamp
            step=np.abs(np.diff(power))
            values=[gate.min(),*np.percentile(power,[0,5,50,95,100]),*np.percentile(step,[95,99,100])]
            rows.append([name,d*side,len(s),*np.round(values,6)])
            if check:
                assert gate.min()>.999 and np.percentile(power,5)>.09,rows[-1]
                assert np.percentile(step,99)<.026 and step.max()<.051,rows[-1]
    print('YM lower wall (power, then 5 cm step)',flush=True)
    for row in rows:print(*row,flush=True)
    with output.open('w',newline='') as stream:
        csv.writer(stream).writerows([['zone','offset_m','samples','gate_min','power_min',
            'power_p05','power_p50','power_p95','power_peak','delta_p95','delta_p99','delta_peak'],*rows])


def probe(code,check=False,files=folder,output=None,walls=None,trim=None):
    light=Transfer(code,files)
    lamps=light.lamps
    director=tape(code)
    sky.initialise(code)
    r=director.data
    road=cKDTree(r[:,:2])
    boxes=cKDTree(lamps[:,[0,2]])
    radius,heads=(121.,4) if code=='YM' else (97.,5)
    extra=[]
    for name,kind,p,f in sky.chunks(code+'Surrounds'):
        if kind not in ('Grove','Crowd','Light','Flag','Mesh','LampGlass','Paddock','Field','Gravel'):
            extra.append(p[f])
    supplements=rtcore_scene.EmbreeScene()
    model=TriangleMesh(supplements,np.ascontiguousarray(np.concatenate(extra),'f'))
    rows=[]
    def examine(label,points,stations=None):
        p=np.ascontiguousarray(points,'f')
        d,k=boxes.query(p[:,[0,2]],k=heads,distance_upper_bound=radius)
        close=d[:,0]<radius
        p=p[close];d=d[close];k=k[close]
        if not len(p):return
        idx,j=np.nonzero(k<len(lamps))
        start=p[idx]
        a=lamps[k[idx,j]]-start
        mask=(a[:,1]>.14)&(a[:,1]<39)
        idx=idx[mask];start=start[mask];a=a[mask]
        eligible=np.zeros(len(p),bool)
        open0=np.zeros(len(p),bool);open1=open0.copy()
        eligible[idx]=True
        for side in (-1,1):
            delta=a+np.float32([side*.445,.0,-side*.24])
            length=np.linalg.norm(delta,axis=1)
            ray=delta/length[:,None]
            hit=sky.scene.run(start.copy(),ray.copy(),length-.11)
            free=(hit<0)|(hit>=sky.canopy)
            hit=supplements.run(start.copy(),ray.copy(),length-.11)
            open0[idx[free]]=True
            open1[idx[free&(hit<0)]]=True
        energy=light(p)
        for reason,active in [('all',eligible),('blocked',eligible&~open1),
                              ('new_block',open0&~open1)]:
            if not active.any():continue
            current=energy[active]
            high=int(np.argmax(current))
            point=p[active][high]
            peak=round(float(current[high]/lane),3)
            reference=int(road.query(point[[0,2]])[1])
            actual=round(float(stations[close][active][high]),2) if stations is not None else ''
            rows.append([code,label,reason,len(current),*np.round(np.percentile(current,[50,95,99,100]),6),
                         round(100.*np.mean(current>lane*.2),3),peak,reference,actual,*np.round(point,2)])
            print(*rows[-1],flush=True)
    station=np.arange(director.n)
    ribbon=director.point(station,np.zeros(director.n),.106)
    lane=float(np.median(light(ribbon)))
    assert lane>0
    examine('centre',ribbon)
    station=np.arange(director.entry,director.exit+.01,.5)
    pits=director.service(station,director.lane(station),.106)
    examine('pit',pits,station)
    if code=='YM':
        lower=(station>=357.)&(station<485.)
        examine('underpass',pits[lower],station[lower])
        passage(director,light,check,output)
        if trim and light.lower:lining(director,light,check,trim)
    # Actual ground, 8 to 120 m beyond the barrier. Do not classify the
    # next turn as outfield when it doubles back across these samples.
    xz=[]
    for side in (-1,1):
        xz.append(r[::3,None,:2]+side*r[::3,None,3:5][:,:,::-1]*[1,-1]*(
            r[::3,None,9 if side<0 else 10,None]+np.arange(8.,121.,3.)[None,:,None]))
    p=np.concatenate(xz).reshape(-1,2)
    gap,i=road.query(p)
    within=(gap>np.maximum(r[i,9],r[i,10])+5.)&(cKDTree(pits[:,[0,2]]).query(p)[0]>16.)
    terrain=ground(sky,p[within])
    examine('exterior',terrain[terrain[:,1]>-20.])
    panels=[];water=[]
    for name,kind,p,f in sky.chunks(sky.sites[code][0]):
        if kind=='Water':water.append(p[f])
        if kind=='World' and ('Grandstand' in name or 'Stadium concourse' in name or 'Stadium entrances' in name):
            panels.append(p[f])
    def samples(tris,n):
        faces=np.concatenate(tris)
        direction=np.cross(faces[:,1]-faces[:,0],faces[:,2]-faces[:,0])
        area=np.linalg.norm(direction,axis=1).astype('d')
        rng=np.random.default_rng(327)
        j=rng.choice(len(area),n,p=area/area.sum())
        a,b,c=faces[j].transpose(1,0,2)
        uv=rng.random((len(j),2),dtype='f')
        uv=np.where(uv.sum(axis=1,keepdims=True)>1.,1.-uv,uv)
        return a+(b-a)*uv[:,:1]+(c-a)*uv[:,1:],direction[j]/area[j,None]
    p,normal=samples(panels,47000)
    gap,i=road.query(p[:,[0,2]])
    side=p[:,[0,2]]-r[i,:2]
    side/=np.maximum(.01,gap[:,None])
    # Test the side facing away from the course. Sign from the external
    # road axis makes this independent of the package winding order.
    fac=np.sum(normal[:,[0,2]]*side,axis=1)
    upright=(np.abs(normal[:,1])<.36)&(np.abs(fac)>.64)
    outward=normal*np.sign(fac)[:,None]
    rear=p+outward*.086
    examine('stand_back',rear[upright])
    wall=gap>(62. if code=='DY' else 46.)
    examine('stand_exterior',rear[upright&wall])
    if walls is not None:
        for label,mask in [('outer',wall),('inner',~wall)]:
            use=upright&mask
            face=rear[use]
            n=outward[use]
            old,new=light.wall(face,n)
            _,back=light.wall(face,-n)
            values=[*np.percentile(old,[50,95,99,100]),*np.percentile(new,[50,95,99,100]),
                    *np.percentile(back,[50,95,99,100])]
            walls.append([code,label,len(face),*np.round(values,7)])
            print('wall transfer',*walls[-1],flush=True)
            if check:
                assert np.isfinite(values).all() and min(values)>=0 and len(face)>100
                if label=='outer':assert np.percentile(new,95)<.003
    p,normal=samples(water,181000)
    exposed=ground(sky,p[:,[0,2]])
    p=p[np.abs(exposed[:,1]-p[:,1]-.106)<.178]
    examine('water',p+[0,.11,0])
    if code=='DY':
        _,idx=road.query(p[:,[0,2]])
        offset=np.sum((p[:,[0,2]]-r[idx,:2])*r[idx,3:5][:,::-1]*[1,-1],axis=1)
        examine('lake',p[offset<0]+[0,.11,0])
    if check:
        assert {'stand_back','water','exterior','centre','pit'}<=set(r[1] for r in rows)
        assert sum(r[3] for r in rows if r[1]=='centre' and r[2]=='all')==director.n
    return [row+[light.tag] for row in rows]


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('--check',action='store_true')
    cli.add_argument('--out',type=Path)
    cli.add_argument('--layers',type=Path)
    cli.add_argument('--walls',type=Path)
    cli.add_argument('--lining',type=Path)
    cli.add_argument('--fields',type=Path,default=folder)
    args=cli.parse_args()
    walls=[] if args.walls else None
    records=sum([probe(code,args.check,args.fields,args.layers,walls,args.lining) for code in ('YM','DY')],[])
    if args.walls:
        headers=[name+'_'+stat for name in ('flat','outward','reverse') for stat in ('p50','p95','p99','peak')]
        with args.walls.open('w',newline='') as stream:
            csv.writer(stream).writerows([['code','zone','samples',*headers],*walls])
    if args.out:
        with args.out.open('w',newline='') as stream:
            csv.writer(stream).writerows([['code','zone','visibility','samples','p50','p95','p99','peak',
                'above_20pct_lane_pct','peak_vs_lane','peak_station_m','service_m','x','y','z','field'],*records])
