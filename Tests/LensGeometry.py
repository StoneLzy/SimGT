"""Measure projected lamp apertures on all SGM3 and SGD1 derivatives.

4 mm orthographic grid from both sides, on-axis and 29 degrees oblique.
Keep the aperture carrier and the exterior transparent cover separate.
This checks geometry, not emissive brightness. Some shader-defined optical
parts use only a subset of that carrier, while other models have additional
emission from the clear cover. Compare the actual output via LensFleet.py.
UV errors are Euclidean displacements on a normalised 1024-square chart.
Only compare surfaces visible on both meshes and using the same texture.
"""
import argparse,re
from pathlib import Path
import numpy as np
from CoachOutline import load,levels,rtcore_scene,TriangleMesh
from CoachRays import settings
from Rolling import write
from PIL import Image

root=Path(__file__).resolve().parents[1]
lamps=(root/'Assets/Scripts/View/VehicleLights.cs').read_text()
pool=(root/'Assets/Scripts/Simulation/MotorPool.cs').read_text()
def table(code,label):
    values=code.split(label+'={',1)[1].split('};',1)[0]
    return np.array([float(v) for v in re.findall(r'-?(?:\d*\.)?\d+',values)])
def positions(legacy,current):
    a=table(lamps,legacy).reshape(6,3)
    b=np.array([table(pool,current+k) for k in 'XYZ']).T
    return np.vstack([a,b])
front=positions('low','Beam')
rear=positions('stop','Tail')
lift=np.r_[[31,0,0,0,0,0],table(pool,'Raise')]
names=list(settings)

def group(c,mat):
    if mat==b'Low' or mat==b'PopLamp' or mat==b'Cup' and c==30:return 1
    if c==1 and mat==b'Clear':return 1
    if mat in (b'Lamp',b'LED',b'Projector',b'Optic'):return 1
    if mat in (b'Brake',b'Tail',b'RoundStop',b'Cluster',b'Stop',b'LensMap'):return 2
    if mat in (b'Clear',b'ClearRed'):return 3
    return 0

def static_parts(c,tier,base,package=None):
    parts=base if not tier else load(names[c],tier,package)
    angle=np.deg2rad(-lift[c]);s=np.sin(angle);cosa=np.cos(angle)
    rot=np.float32([[1,0,0],[0,cosa,-s],[0,s,cosa]])
    assert len(parts)==len(base)
    for j,(ob,mat,org,v,f) in enumerate(parts):
        assert (ob,mat,org)==base[j][:3]
        if ob in (b'Roundel',b'Blade',b'Spoiler',b'Splitter') or ob.startswith(b'Hardtop '):continue
        key=mat.split(b'@')[0]
        if key in (b'SweepA',b'SweepB',b'Glass',b'Telemetry',b'Dials') or ob.endswith(b'Needle'):continue
        if len(base[j][3])<85:v,f=base[j][3:]
        g=group(c,key)
        if g and (b'@' in mat or key==b'RoundStop'):
            # Indexed texture corners and the procedural R34 radial UV
            # must retain their source positions and the correct UV island.
            def corners(vertices):
                u=np.rint(vertices['uv']*65535).astype('f')
                return np.ascontiguousarray(np.hstack([vertices['p'],u]),'f').view('V20').ravel()
            assert np.isin(corners(v),corners(base[j][3])).all(),(names[c],mat,tier)
        p=v['p']
        if ob.startswith(b'Lift'):p=p@rot.T
        p=p+np.float32(org)
        if not g and p[:,2].max()<front[c,2]-.4 and p[:,2].min()>rear[c,2]+.4:continue
        # A correct vertex UV is not sufficient. Coarse geometry can expose
        # a second layer within one texture atlas. Sample the first visible
        # triangle barycentrically through the same sight lines as the cover.
        indexed=g and (b'@' in mat or key==b'RoundStop')
        yield g,p[f.reshape(-1,3)],mat,v['uv'][f.reshape(-1,3)] if indexed else None

def makeScene(triangles):
    if not len(triangles):return None
    world=rtcore_scene.EmbreeScene()
    m=TriangleMesh(world,np.ascontiguousarray(triangles,'f'))
    return world,m

def rays(c,side):
    center=front[c] if side==1 else rear[c]
    xy=np.indices((101,69),dtype='f').reshape(2,-1).T
    xy=(xy-[50,34])*.004
    o=[];d=[]
    for direction in (1,-1):
        for angle in (0,29):
            a=np.deg2rad(angle)
            eye=np.array([np.sin(a)*direction,.035,np.cos(a)*(1 if side==1 else -1)])
            eye/=np.linalg.norm(eye)
            u=np.array([np.cos(a),0.,-direction*np.sin(a)*(1 if side==1 else -1)])
            v=np.cross(u,eye)
            p=center*np.array([direction,1,1])+eye*1.2
            o.append(p+xy[:,0:1]*u+xy[:,1:2]*v)
            d.append(np.tile(-eye,(len(xy),1)))
    return np.ascontiguousarray(np.concatenate(o),'f'),np.ascontiguousarray(np.concatenate(d),'f'),xy

def audit(c,parts,r):
    allFaces=[[],[],[],[]]
    atlases=[[],[],[]]
    maps=set()
    for k,f,mat,uv in parts:
        if k in (1,2) and uv is not None:
            first=sum(len(item) for item in allFaces[k])
            atlases[k].append((mat,first,uv))
        allFaces[k].append(f)
        if not k:continue
        if b'@' in mat:
            texture=mat.split(b'@')[1].decode()
            maps.add(texture)
            matches=[p for p in (root/'Assets/Resources/CarMaps').glob(texture+'.*') if p.suffix!='.meta']
            assert len(matches)==1,(texture,matches)
            path=matches[0]
            assert np.isfinite(uv).all()
            with Image.open(path) as im:
                assert min(im.size)>1
                im.verify()
    solids=[];idx=[]
    for k in range(3):
        if not allFaces[k]:continue
        objects=np.concatenate(allFaces[k])
        solids.append(objects);idx.extend([k]*len(objects))
    opaque=makeScene(np.concatenate(solids))
    codes=np.asarray(idx,'i')
    covers=makeScene(np.concatenate(allFaces[3])) if allFaces[3] else None
    for k in (1,2):
        o,d,xy=r[k-1]
        hit=opaque[0].run(o,d,output=1)
        idx=hit['primID']
        seen=(idx>=0)&(codes[idx]==k)&(hit['tfar']<1.62)
        lens=np.zeros(len(d),'f')
        if covers:
            t=covers[0].run(o,d,query='DISTANCE')
            lens[seen]=np.maximum(0,hit['tfar'][seen]-t[seen])
        chart={}
        if atlases[k]:
            local=idx-np.count_nonzero(codes<k)
            for mat,first,corners in atlases[k]:
                values=chart.setdefault(mat,np.full((len(d),2),np.nan,'f'))
                take=seen&(local>=first)&(local<first+len(corners))
                uu=hit['u'][take];vv=hit['v'][take]
                bary=np.column_stack([1-uu-vv,uu,vv])
                values[take]=(corners[local[take]-first]*bary[:,:,None]).sum(axis=1)
        yield seen.reshape(4,-1),lens.reshape(4,-1),xy,','.join(sorted(maps)),chart

def run(c,package=None):
    name=names[c];base=load(name,'',package)
    r=(rays(c,1),rays(c,2))
    ref=[]
    for tier in levels:
        data=static_parts(c,tier,base,package)
        for groupID,(seen,lens,xy,textures,chart) in enumerate(audit(c,data,r)):
            if not tier:ref.append((seen,chart))
            baseline,refchart=ref[groupID]
            assert chart.keys()==refchart.keys()
            diffs=[]
            for mat,here in chart.items():
                same=np.isfinite(here[:,0])&np.isfinite(refchart[mat][:,0])
                diffs.extend(np.linalg.norm(here[same]-refchart[mat][same],axis=1)*1024)
            denom=np.maximum(1,baseline.sum(1))
            panel='Front' if groupID==0 else 'Tail'
            min_mm=np.sqrt((xy*xy).sum(1))
            miss=max(np.min(min_mm[h],initial=.3) for h in seen[[0,2]])
            cover=lens[lens>.0002]
            yield dict(model=name,side=panel,level=tier or 'Original',coverage_1=int(seen[0].sum()),coverage_2=int(seen[2].sum()),
                 oblique_1=int(seen[1].sum()),oblique_2=int(seen[3].sum()),axis_nearest_mm=round(1000*miss,2),
                 through_cover_pct=round(100*len(cover)/max(1,seen.sum()),1),separation_mm=round(float(np.median(cover))*1000,2) if len(cover) else 0,
                 lost_pct=round(100*((baseline&~seen).sum(1)/denom).max(),2),added_pct=round(100*((seen&~baseline).sum(1)/denom).max(),2),
                 uv_count=len(diffs),uv_90_in_1024=round(float(np.percentile(diffs,90)),3) if diffs else '',
                 uv_jump_pct=round(100*float(np.mean(np.asarray(diffs)>20)),3) if diffs else '',
                 maps=textures)


def comparison(before,after):
    assert len(before)==len(after)
    for prev,current in zip(before,after):
        record={}
        for key,value in current.items():
            if key in ('model','side','level','maps'):
                assert prev[key]==value
                record[key]=value
            else:
                record['prior_'+key]=prev[key]
                record['current_'+key]=value
        yield record

if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('models',nargs='*')
    ap.add_argument('--package',type=Path)
    ap.add_argument('--prior-package',type=Path)
    ap.add_argument('--out',type=Path)
    ap.add_argument('--check',action='store_true')
    args=ap.parse_args()
    rows=[]
    for name in args.models or names:
        data=list(run(names.index(name),args.package))
        rows+=data
        print(name,'maximum lost %',max(q['lost_pct'] for q in data),flush=True)
    if args.prior_package:
        previous=[row for name in args.models or names for row in run(names.index(name),args.prior_package)]
        write(args.out,list(comparison(previous,rows)))
    else:write(args.out,rows)
    if args.check:
        for row in rows:
            assert min(row[k] for k in ('coverage_1','coverage_2','oblique_1','oblique_2'))>0,row
            assert max(row['lost_pct'],row['added_pct'])<10,row
            if row['uv_count']:
                assert row['uv_90_in_1024']<=20 and row['uv_jump_pct']<5,row
