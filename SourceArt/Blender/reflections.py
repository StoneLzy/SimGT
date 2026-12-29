"""Bake local-space SGR2 geometry for the secondary specular rays.

Run after Blender exports the source SGM3 files and Wheelhouses package:
    .work/py SourceArt/Blender/reflections.py [--out staged.bytes]
This uses the same metric meshes, pivots and axes as the visible cars.
Both Metal and the software traversal consume this file. No runtime fit.
"""
import argparse
import math
import struct
import sys
from pathlib import Path
import numpy as np
from geometry import ROOT,DEST
from production import settings as base
from mathutils.bvhtree import BVHTree
sys.path.insert(0,str(ROOT/'SourceArt/Vehicles'))
from Registry import cars
settings={**base,**{name:(car.metres,) for name,car in cars.items()}}
sys.path.append(str(ROOT/'SourceArt'))
import detail
import coach_layers as mesh

# Reflection material IDs and target triangles per exported part.
families={
    'DarkRoof':(6,194),'Roof':(7,214),'Paint':(1,3092),'Wrap':(1,2944),'Glass':(2,506),
    'Rubber':(3,240),'Rim':(4,170),'Metal':(5,237),'Trim':(6,320),'Lamp':(7,102),
    'Optic':(7,141),'LensMap':(7,137),'LED':(7,66),'Brake':(8,160),
    'Tail':(8,83),'ClearRed':(8,125),'Indicator':(9,49),'Caliper':(10,40),
    'Carbon':(11,245),'Factory':(1,215),'RoundStop':(8,144),'TurnDisc':(9,42),
    'Projector':(7,66),'Reverse':(5,38),'FogRear':(8,38),'TailClear':(5,55),
    'Cluster':(8,211),'Low':(7,144),'Back':(5,37),'Position':(7,85),
    'Strip':(8,41),'Stop':(8,186),'Contrast':(6,229),'Bottom':(6,60),
    'FactoryBase':(6,98),'StopBar':(8,78),'Interior':(6,186),
    'Reflector':(5,70),'Clear':(2,128),'SideMirror':(5,45),'Cup':(5,37),
    'Seal':(6,127),'Signal':(7,70),'Disc':(5,37),'Rotor':(5,37)}

# A large part of some outer shells is a separate material. Reserve extra
# triangles where the source splits off open bodywork or contrasting panels.
shell_budget={
    ('City','Contrast'):1730,('Ferrari','Interior'):2820,('Swift','Interior'):620,
    ('Elise','Trim'):1820,('Roadster','Trim'):830,('E36','Trim'):1060,
    ('Savanna','Trim'):830,('Turbo','Trim'):2740,('Stingray','Trim'):1200,
    ('Stingray','Seal'):510,('Bug','Metal'):850,('Cooper','Metal'):550,
    ('Turbo','Metal'):570,('GT1','Wrap'):4025,('Fit','Wrap'):4025,
    ('EcoGT','Carbon'):1650,('EcoGT','Paint'):5000,('SVJ','Carbon'):3890,
    ('Hybrid','Paint'):1543,('Hybrid','Wrap'):1469}


# Reflection geometry follows the visible material islands, not their
# names alone. On GT cars, several "Interior" groups include the exterior
# duct walls. A sparse cockpit budget leaves a hole through the car. Keep
# the actual thin grilles and diffuser faces, including the GT's undertray.
outer_panels={
    'Turbo':{'Trim':3540,'Paint':3900,'Metal':1320},
    'AMGGT':{'Trim':1250},'AMGGT16':{'Trim':2300,'Bottom':254},
    'GRYaris':{'Trim':1520},
    'Evo3':{'Trim':1160},'Evo9':{'Trim':830},'EvoX':{'Trim':1520},
    'Evo9Wide':{'Trim':1810,'Paint':3410,'Bottom':218},
    'GRSupra':{'Trim':1950,'Paint':3510,'Bottom':245},
    'MustangGT3':{'Wrap':4180,'Trim':520},
    'M4GT3':{'Wrap':3770,'Trim':1040,'Badges@M4GT3_39':150},
    'MaseratiGT3':{'Trim':1390,'Carbon':1540,'Badges@MaseratiGT3_42':320,'Paint':2890},
    'AMGGT3':{'Wrap':3830,'Trim':960},
    'SupraGT300':{'Interior@SupraGT300_8':780,'Interior@SupraGT300_3':770,
        'Interior@SupraGT300_9':570,'Trim':766},
    'CorvetteGT3':{'Trim':1780,'Interior@CorvetteGT3_12':1390,
        'Interior@CorvetteGT3_9':370,'Wrap':3410},
    'FerrariGT3':{'Trim@FerrariGT3_15':1360,'Wrap':3610},
    'GT3RS':{'Trim':2220,'Carbon':1900},
    'M3Comp':{'Trim':1500,'Carbon':5190,'Interior':620}
}


def policy(name,label,kind,n):
    s=kind.split('@')[0]
    if label.startswith(('Steer','Cabin','Mirror','Dial')):return
    if label.startswith(name+'-'):
        variant=int(label[-1])
        assert 1<=variant<=6 and kind=='Carbon'
        return 11,5+variant,(86,107,88,106,85,131)[variant-1]
    if s=='Exhaust':return 5,0,145
    if kind in ('Badges@Hybrid_21','Decals@Hybrid_16','Decals@Kenmeri_22'):
        return 1,0,303
    visible=outer_panels.get(name,{}) if label.startswith('Shell') else {}
    if s=='Badges' and kind in visible:return 6,0,visible[kind]
    if s not in families:return
    tag,budget=families[s]
    if label.startswith('OEM'):
        # The Ferrari disc was assigned the generic bare-metal finish.
        if s=='Metal' and name=='Ferrari':return 5,0,58
        if s=='Rubber':return 3,0,240
        if s=='Rim' and name=='GRSupra':return 4,0,160
        if s=='Rim':return 4,0,146 if name in ('Elise','Ferrari','Hybrid','GT1') else 107
        if s in ('Disc','Rotor'):return 5,0,45
        if s=='Caliper':return 10,0,27
        return
    if label.startswith('Hardtop '):
        return tag,5,{'Paint':379,'Interior':106,'Glass':118,'Trim':64}[s]
    if label in ('Spoiler','Blade','Splitter'):
        return tag,{'Spoiler':2,'Blade':3,'Splitter':4}[label],136
    if s=='Trim' and n>8000:budget+=min(680,n//96)
    if s=='Carbon' and n>4500:budget+=min(1290,n//48)
    if n>1900:budget=shell_budget.get((name,s),budget)
    if kind in visible:budget=visible[kind]
    elif n>1900 and s in visible:budget=visible[s]
    if label=='Plate':tag=12
    return tag,int(s in ('Factory','FactoryBase','StopBar')),budget


def simplify(p,ix,budget,tag):
    if len(ix)<=budget:return p[ix]
    # Weld seams for topology only. Keep one actual source vertex per bin.
    # Edge collapses must never supply a new, unconstrained point.
    epsilon=.0011 if tag in (1,2) else .0034
    grid=np.rint(p/epsilon).astype(np.int32)
    _,ids,rev=np.unique(grid,axis=0,return_index=True,return_inverse=True)
    p=np.ascontiguousarray(p[ids],'f')
    tri=np.ascontiguousarray(rev.ravel()[ix],'u4')
    # The reflective surfaces are double-sided. Some source models store
    # both windings. Retain a single triangle to avoid coincident hits.
    _,take=np.unique(np.sort(tri,axis=1).view('V12').ravel(),return_index=True)
    ix=np.ascontiguousarray(tri[np.sort(take)].ravel())
    lock=np.zeros(len(p),'u1')
    if tag==1:
        lock[p.argmin(axis=0)]=lock[p.argmax(axis=0)]=mesh.FIX
    if len(ix)<=3*budget:return p[ix.reshape(-1,3)]
    out=np.empty_like(ix)
    target=3*budget
    options=mesh.ABSOLUTE|mesh.PERMISSIVE|mesh.PRUNE
    count=mesh.simplifier()(out.ctypes.data,ix.ctypes.data,len(ix),p.ctypes.data,len(p),12,
        None,0,None,0,lock.ctypes.data,target,.68,options,None)
    # Very fragmented trim can exhaust all valid edges before the target.
    # The spatial fallback also returns indices into the original vertices.
    if count<target*.62 or count>target*1.35:
        alt=np.empty_like(ix)
        n=detail.opt.simplify_sloppy(alt,ix,p,target_index_count=target,target_error=1.)
        if abs(n-target)<abs(count-target):out,count=alt,n
    return p[out[:count].reshape(-1,3)]


def supported(faces,p,ix):
    # Three valid vertices can still bridge empty space. Reject a long
    # triangle when its centre or an edge midpoint floats over 46 mm from
    # this same part. Shorter faces are bounded by their corner distances.
    if not len(faces):return faces
    length=np.linalg.norm(faces-np.roll(faces,1,axis=1),axis=2)
    long=np.flatnonzero(length.max(axis=1)>.066)
    if not len(long):return faces
    tree=BVHTree.FromPolygons(p.tolist(),ix.tolist(),all_triangles=True)
    valid=np.ones(len(faces),bool)
    q=faces[long]
    samples=np.concatenate([q.mean(axis=1,keepdims=True),.5*(q+np.roll(q,1,axis=1))],axis=1)
    for i,row in zip(long,samples.tolist()):
        valid[i]=all(tree.find_nearest(point,.046)[0] is not None for point in row)
    return faces[valid]


def tyre(name,index,p):
    # Support directions select actual shoulder, tread and bead vertices.
    # The open centre lets the reduced OEM spokes, brakes and liner show.
    _,_,_,wb,tF,tR,rF,rR,wF,wR=settings[name][0]
    side=-1 if index%2==0 else 1
    front=index<2
    radius=rF if front else rR
    width=wF if front else wR
    pivot=np.float32([side*.5*(tF if front else tR),radius,wb*(.5 if front else -.5)])
    local=p-pivot
    a=np.arange(23)*np.float32(math.tau/23)
    radial=np.c_[np.cos(a),np.sin(a)].astype('f')
    h=local[:,1:]@radial.T
    x=(local[:,0]*side)[:,None]
    rings=[np.argmax(h+x*t,axis=0) for t in (-.62,-.1,.1,.62,2.)]
    weight=np.sum(local*local,axis=1)[:,None]
    rings.append(np.argmax(2*(h*radius*.638+x*width*.489)-weight,axis=0))
    strips=np.asarray(rings)
    other=np.roll(strips,-1,axis=1)
    i,j,k,l=strips[:-1],strips[1:],other[:-1],other[1:]
    ids=np.concatenate([np.stack([i,j,k],axis=2),np.stack([k,j,l],axis=2)]).reshape(-1,3)
    return p[ids]


def collect(name):
    tri=[];identifiers=[]
    hardware=(DEST/'RoadKits.sgmesh').exists()
    for source in ((name,'Wheelhouses','RoadKits') if hardware else (name,'Wheelhouses')):
        for label,kind,pivot,v,f in detail.load(source):
            label=label.decode();kind=kind.decode()
            if source=='Wheelhouses' and label!=name:continue
            if source=='RoadKits' and not label.startswith(name+'-'):continue
            if hardware and label=='Splitter':continue
            ix=f.reshape(-1,3)
            rule=policy(name,label,kind,len(ix))
            if not rule:continue
            tag,condition,budget=rule
            if source=='Wheelhouses':budget=265 if name in ('Elise','FordGT') else 105
            p=v['p']+np.asarray(pivot,'f')
            if label.startswith('OEM') and tag==3:
                a=tyre(name,int(label[3]),p)
            else:a=simplify(p,ix,budget,tag)
            area=np.linalg.norm(np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0]),axis=1)
            a=a[area>.000008];size=area[area>.000008]
            if len(a)>budget*1.45:
                a=a[np.argpartition(-size,budget)[:budget]]
            a=supported(a,p,ix)
            if len(a):
                tri.append(a)
                identifiers.extend([(tag,condition)]*len(a))
    if hardware:
        active={k for _,k in identifiers if k>=6}
        if active!=set(range(6,12)):raise RuntimeError((name,'Incomplete lower aero',active))
    return np.concatenate(tri),np.asarray(identifiers,dtype=np.int32)

nodes=[]
faces=[]
def encode(name):
    geometry,labels=collect(name)
    points=geometry.mean(axis=1)
    lows=geometry.min(axis=1)-.00042
    highs=geometry.max(axis=1)+.00042
    # Each internal node stores the first node after the entire subtree.
    # This fixed order lets the GPU traverse without a local stack.
    def split(ix):
        low=lows[ix].min(axis=0);high=highs[ix].max(axis=0)
        k=len(nodes);nodes.append(None)
        start=-1
        if len(ix)<=6:
            start=len(faces)*8+len(ix)
            for j in ix:
                tag,condition=labels[j]
                a,b,c=geometry[j]
                faces.append((*a,float(tag),*(b-a),float(condition),*(c-a),0))
        else:
            q=points[ix]
            # Offline SAH over all three axes. Bound the imbalance so
            # thin panels and wheels cannot produce very deep subtrees.
            def sa(d):return d[:,0]*d[:,1]+d[:,1]*d[:,2]+d[:,0]*d[:,2]
            n=len(ix)
            best=float('inf')
            mid=np.arange(max(2,n//8),min(n-1,n*7//8+1))
            for axis in (0,1,2):
                proposed=ix[np.argsort(q[:,axis],kind='stable')]
                lo=lows[proposed];hi=highs[proposed]
                left=sa(np.maximum.accumulate(hi)-np.minimum.accumulate(lo))
                right=sa(np.maximum.accumulate(hi[::-1])-np.minimum.accumulate(lo[::-1]))[::-1]
                cost=left[mid-1]*mid+right[mid]*(n-mid)
                index=np.argmin(cost)
                if cost[index]<best:
                    best=cost[index]
                    cut=mid[index]
                    ordered=proposed
            split(ordered[:cut]);split(ordered[cut:])
        nodes[k]=(*low,len(nodes),*high,start)
    start=len(nodes)
    split(np.arange(len(points)))
    print(name,len(nodes)-start,'nodes',len(geometry),'reflection triangles',flush=True)
    return start


def bake(path):
    nodes.clear();faces.clear()
    ready=[(DEST/(name+'.sgmesh')).exists() for name in settings]
    if ready!=sorted(ready,reverse=True):raise RuntimeError('Vehicle id gap before reflection bake')
    roots=[encode(name) for name,active in zip(settings,ready) if active]
    payload=struct.pack('<4sI'+'i'*(2+len(roots)),b'SGR2',len(roots),*roots,len(nodes),len(faces))
    records=struct.Struct('<3fi3fi')
    tree=b''.join(records.pack(*node) for node in nodes)
    path.write_bytes(payload+tree+np.asarray(faces,dtype='<f4').tobytes())


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out',type=Path,default=ROOT/'Assets/Resources/Radiance/VehicleRays.bytes')
    bake(parser.parse_args().out)
