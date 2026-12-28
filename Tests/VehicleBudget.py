"""Count source geometry and predicted stock one-pass submissions without Unity.

Run .work/py Tests/VehicleBudget.py [file keys ...] to produce CSV.
Each tier is forced for all portions, with close-up protection as in
RoadCar.PreserveClose. Chase estimates the normal player chase selection.
Wheels, lit pieces, generic seals, cabin instruments and the wheelhouse floor
are included if drawn from the model package. Runtime driver, dirt, brake,
contact decals, cast shadows, additional cameras, culling and state batching
make Unity frame draw counts differ from this single-pass renderer count.
"""
from pathlib import Path
import struct,csv,sys
import numpy as np
root=Path(__file__).resolve().parents[1]
data=root/'Assets/Resources/Models'
def records(name,old=None):
    with (data/(name+'.sgmesh')).open('rb') as f:
        magic=f.read(4); assert magic in (b'SGM3',b'SGD1')
        def get(fmt):return struct.unpack('<'+fmt,f.read(struct.calcsize('<'+fmt)))
        def label():return f.read(get('H')[0]).decode()
        for i in range(get('i')[0]):
            ob,m=label(),label()
            *pivot,v,t=get('fffii')
            if old is not None:
                x,y,location,base,prims=old[i]
                assert (ob,m,pivot)==(x,y,location)
            if magic==b'SGM3':f.seek(v*36+t*12,1)
            elif not v and not t:v,t=base,prims
            else:
                size=(28 if get('I')[0]==1 else 32)
                f.seek(v*size+t*(6 if v<=65535 else 12),1)
            yield ob,m,pivot,v,t
        assert not f.read(1)

lights=set("Badges Insignia StopBar Lamp LED Stop Brake TailClear Tail ClearRed Clear Indicator Signal FogRear Position PopLamp Cluster RoundStop Reverse Low LensMap Optic Reflector Cup Seal Projector Decals Strip".split())
limits=(35000,48000,32000,8000)
wells={r[0]:r for r in records('Wheelhouses')}


def band(name,ob,key):
    if ob.startswith('OEM'):return 2
    if ob.startswith(('Steering','Cabin')) or key=='Interior' and name!='Ferrari':return 3
    if key in ('Wrap','Factory','FactoryBase','Paint','Glass','Roof','DarkRoof','Contrast'):return 0
    return 1


def preserve(ob,key,total):
    if key in lights:return total<=14000
    if key in ('Metal','Chrome') and not ob.startswith(('OEM','Steering')):return total<=92000
    return total<={'Rim':9500,'Factory':21000}.get(key,0)


def stock(name):
    prior=None
    layers=[]
    size=0
    for suffix in ('','Close','Tour','Field'):
        items=list(records(name+suffix,prior))
        if prior is not None:assert len(items)==len(prior),name
        size+=(data/(name+suffix+'.sgmesh')).stat().st_size
        layers.append(items)
        prior=items
    sums=np.zeros((4,4),int)
    visible=[]
    instruments=0
    for base,near,tour,far in zip(*layers):
        ob,m,_,v,n=base
        if ob in ('Spoiler','Blade','Splitter','Roundel') or ob.startswith('Hardtop '):continue
        key=m.split('@',1)[0]
        assert min(n,near[4],tour[4],far[4])>0,(name,ob,m)
        visible.append(m)
        group=band(name,ob,key)
        fixed=m in ('Dials','Telemetry','SweepA','SweepB') or ob.endswith('Needle')
        if fixed:instruments+=1
        raw=tuple(item[4] for item in (base,near,tour,far))
        if fixed or v<85:raw=(n,n,n,0 if fixed else n)
        elif preserve(ob,key,n):raw=(n,n,raw[2],raw[3])
        sums[group]+=raw
    if name in wells:
        sums[1]+=wells[name][4]
        visible.append(wells[name][1])
    save=sums[:,0]-sums[:,1]
    chase=np.where(save>=limits,sums[:,1],sums[:,0]).sum()
    return (*sums.sum(0),chase,len(visible),len(visible)-instruments,len(set(visible)),size//1024)


def main():
    names=sys.argv[1:] or list(wells)
    assert len(set(names))==len(names) and names
    writer=csv.writer(sys.stdout,lineterminator='\n')
    writer.writerow(('model','Master','Close','Tour','Field','Chase','Renderers','FieldRenderers','Materials','PackKiB'))
    rows=[stock(n) for n in names]
    writer.writerows((n,*row) for n,row in zip(names,rows))
    for percentile in (50,75,90,100):
        writer.writerow(('P'+str(percentile),*map(round,np.percentile(rows,percentile,axis=0))))


if __name__=='__main__':main()
