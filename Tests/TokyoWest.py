"""Locate missing scenery on the fixed HUD, then check clearance and coverage.

Run from the project root with .work/py Tests/TokyoWest.py --check
Use --supplement .work/treesFix/TKSurrounds.sgmesh for the pre-import check.
The percentages are upward-facing ray coverage, not visible screen areas.
"""
import argparse,csv,sys,struct
from pathlib import Path
import numpy as np
from scipy.spatial import cKDTree
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'SourceArt/Blender'))
import circuitlight
from broadcast import folder


def pieces(path):
    with path.open('rb') as f:
        def read(fmt):return struct.unpack('<'+fmt,f.read(struct.calcsize('<'+fmt)))
        def word():return f.read(read('H')[0]).decode()
        assert f.read(4)==b'SGM3'
        for j in range(read('i')[0]):
            name,kind=word(),word()
            x,y,z,n,m=read('fffii')
            p=np.frombuffer(f.read(n*36),'<f4').reshape(n,9)[:,:3]+np.float32([x,y,z])
            ix=np.frombuffer(f.read(m*12),'<u4').reshape(-1,3)
            assert ix.min()>=0 and ix.max()<n and np.isfinite(p).all(),name
            yield name,kind,p,ix


def mesh(rows):
    valid=[]
    for name,kind,p,f in rows:
        if kind in ('Grove','Branch','Flag','Mesh','Uniform','LampGlass','Wood','Crowd','Light','Mark','Kerb'):continue
        valid.append(p[f])
    tri=np.ascontiguousarray(np.concatenate(valid),'f')
    scene=rtcore_scene.EmbreeScene()
    shape=TriangleMesh(scene,tri)
    def query(eye,v,limit):
        return scene.run(np.ascontiguousarray(eye,'f'),np.ascontiguousarray(v,'f'),
                         np.full(len(v),limit,dtype='f'),query='DISTANCE')
    return query


def rear(route,s,old,new):
    # Match the stop at the right barrier and the 68° Shift camera in Director.
    a=route[s];b=route[(s+1)%len(route)];off=a[10]-1.02
    def point(p):
        return p[[0,2,1]]+off*np.array([p[4],-p[7],-p[3]])
    def unit(v):return v/np.linalg.norm(v)
    forward=unit(point(b)-point(a))
    up=np.array([0.,1.,0.])
    right=unit(np.cross(up,forward))
    vertical=np.cross(forward,right)
    eye=point(a)+vertical*1.045-forward*1.43
    backward=unit(-forward-vertical*.041)
    upper=np.cross(backward,-right)
    x,y=np.meshgrid(np.linspace(-.995,-.08,76),np.linspace(.04,.833,49))
    d=backward+np.tan(np.deg2rad(34))*(upper*y.ravel()[:,None]-right*x.ravel()[:,None]*(16/9))
    d=d/np.linalg.norm(d,axis=1,keepdims=True)
    origin=np.broadcast_to(eye,d.shape)
    before=old(origin,d,2300.);after=np.minimum(before,new(origin,d,2300.))
    return [round(float(100*np.mean((v<2290)&(v>9))),3) for v in (before,after)]


def analyse(appendix,lap=False):
    raw=folder/'TK.bytes'
    n=int(np.fromfile(raw,'<i4',count=2)[1])
    route=np.fromfile(raw,'<f4',count=n*15,offset=32).reshape(-1,15)
    angle=np.deg2rad(-29.)
    u=route[:,0]*np.cos(angle)-route[:,1]*np.sin(angle)
    left=np.argmin(u)
    print('HUD minimum',left)
    old=mesh(circuitlight.chunks('Shiodome'))
    new=mesh(pieces(appendix))
    road=cKDTree(route[:,:2])
    clearance=np.inf
    for name,kind,p,f in pieces(appendix):
        if kind not in ('CityWall','CurtainWall','Grove'):continue
        dist,i=road.query(p[:,[0,2]])
        clearance=min(clearance,np.min(dist-route[i,6]))
    print('urban envelope outside asphalt',round(float(clearance),2),'m')
    misses=[]
    for offset in np.linspace(-1.06,1.06,11):
        side=offset*route[:,6]
        origins=route[:,[0,2,1]]+np.stack((side*route[:,4],-.3-route[:,7]*side,-side*route[:,3]),axis=1)
        collisions=new(origins,np.tile([0.,1.,0.],(n,1)),8.1)
        misses.extend(np.nonzero(collisions<8.)[0].tolist())
    print('clearance obstructions',len(misses))
    rows=[]
    for s in (range(0,n,5) if lap else range(5300,6401,5)):
        station=route[s]
        origin=station[[0,2,1]]+np.array([0.,1.57,0.])
        front=station[[3,4]];right=front[::-1]*np.array([1,-1])
        yaw,pitch=np.meshgrid(np.deg2rad(np.arange(-36,131,1)),np.deg2rad([1.,2.5,4.,7.,11.,17.]))
        y=yaw.ravel();z=pitch.ravel()
        xz=(front*np.cos(y)[:,None]+right*np.sin(y)[:,None])*np.cos(z)[:,None]
        ray=np.column_stack((xz[:,0],np.sin(z),xz[:,1]))
        eye=np.broadcast_to(origin,ray.shape).copy()
        before=old(eye,ray,2300.)
        extra=new(eye,ray,2300.)
        # Ignore guard rails inside the focus area. Additional geometry
        # cannot enter that volume due to the clearance test above.
        a=(before<2290)&(before>14.)
        b=(np.minimum(before,extra)<2290)&(np.minimum(before,extra)>14.)
        forward=y<np.deg2rad(34.)
        right=(y>np.deg2rad(35.))&(y<np.deg2rad(111.))
        mid=right&(z<np.deg2rad(8.))
        def pct(q):return round(100*np.mean(q),3)
        rows.append([s,round(float((u[s]-u.min())/np.ptp(u)),5),pct(a[forward]),pct(b[forward]),
                     pct(a[right]),pct(b[right]),pct(a[mid]),pct(b[mid]),*rear(route,s,old,new)])
    target=np.array([r for r in rows if 5570<=r[0]<=5810])
    print('5570–5810m forward, right, low-right, before/after',np.round(target[:,2:8].mean(axis=0),2))
    print('lowest revised low-right sample',target[np.argmin(target[:,7])])
    print('5716m Shift, upper left, before/after',rear(route,5716,old,new))
    return rows,len(misses),clearance,target


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--supplement',type=Path,default=root/'Assets/Resources/Models/TKSurrounds.sgmesh')
    p.add_argument('--out',type=Path)
    p.add_argument('--lap',action='store_true')
    p.add_argument('--check',action='store_true')
    args=p.parse_args()
    rows,count,clearance,target=analyse(args.supplement,args.lap)
    if args.out:
        with args.out.open('w',newline='') as f:
            csv.writer(f).writerows([['station','map_x','before_front','after_front','before_right','after_right',
                                      'before_right_1_to_7deg','after_right_1_to_7deg','before_shift_left','after_shift_left'],*rows])
    if args.check:
        assert count==0
        assert clearance>2.
        assert target[:,7].mean()>65. and target[:,7].min()>31.
        assert target[:,5].mean()>target[:,4].mean()+35.
