"""Inspect decoded fields and secondary vehicle radiance, independent of SDR.

.work/py Tests/Indirect.py --out Docs/Tests/Indirect.csv [--previous DIR]
    [--captures .work/QA318/transport1600]
"""
import argparse
import csv
import struct
import zlib
from pathlib import Path

import numpy as np
from Radiance import dst, sites, light_sites, physical_course

# Independent decoder using the scale factors of RadianceField.compute.
scale=np.float32([.72,.92,.92,.92,.92,.38,.38])
def decode(path):
    data=path.read_bytes()
    sig,res,count=struct.unpack_from('<4sii',data)
    assert sig==b'SGI1' and 32<=res<=1024 and 1<count<180000
    raw=zlib.decompress(data[60:],-15)
    table=np.frombuffer(raw,'<u4').reshape(count,44)
    index=table[:,0]
    weights=table[:,1].copy().view('<f4')
    payload=table[:,2:].copy().view('u1').reshape(count,6,7,4)
    sky=payload[:,:,0,3]/255
    basis=(payload[:,:,:,:3].astype('f')/255)**2*scale[None,None,:,None]
    assert len(np.unique(index))==count and np.isfinite(weights).all()
    assert np.all((weights>=0)&(weights<=1)) and np.max(sky[:,2])>.65
    return res,index,weights,sky,basis,len(data)

def inspect(code,previous):
    path=dst/(physical_course(code)+'Bounce.bytes')
    res,ids,weight,sky,basis,size=decode(path)
    total=len(ids)
    lower=((ids&65535)<160)&((ids>>16)<160)&(code=='YM')
    shared=~lower
    near=shared&(weight>.99)
    assert near.sum()>200
    out=dict(track=code,probes=total,bytes=size,texels=res,full_weight=int(near.sum()),
             sheltered=int(np.sum((sky[:,2]<.08)&near)),extra_ym=int(lower.sum()))
    y=basis@np.float32([.2126,.7152,.0722])
    for i,name in enumerate(('dome','noon','low','dawn','dusk','night','permanent')):
        out[name+'_Y']=round(float(y[near,:,i].mean()),7)
    if code=='YM':
        covered=lower&(sky[:,2]<.08)
        assert covered.sum()>3000 and weight[lower].min()==1
        daylight=y[covered,:,0:5].mean()
        ceiling=np.median(y[covered,:,6].mean(axis=1))
        assert daylight<.01 and ceiling>.002 and np.max(sky[covered,3])<.04
        out.update(ym_interior=int(covered.sum()),ym_day_Y=round(float(daylight),7),
                   ym_strip_Y=round(float(ceiling),7))
    if previous:
        n,pi,pw,ps,old,s=decode(previous/path.name)
        common,ii,jj=np.intersect1d(ids,pi,return_indices=True)
        assert n==res and len(common)>.98*shared.sum()
        match=(weight[ii]>.99)&(pw[jj]>.99)
        a=basis[ii[match]]
        b=old[jj[match]]
        assert a.shape==b.shape and np.max(abs(a-b))>.01
        out.update(previous_bytes=s,paired=len(a),abs_change=round(float(abs(a-b).mean()),7),
                   p95_change=round(float(np.percentile(abs(a-b),95)),7))
    return out


def secondary(path):
    lines=(path/'player.log').read_text(errors='ignore').splitlines()
    keys={}
    for line in lines:
        if not line.startswith('SECONDARY '):continue
        tokens=line.split()
        track,kind=tokens[1].rsplit('-',1)
        keys.setdefault(track,{})[kind]={tokens[i]:float(tokens[i+1]) for i in range(2,len(tokens),2)}
    assert len(keys)==5,'Run the transport suite on a Metal ray tracing device'
    report=[]
    for name,pairs in sorted(keys.items()):
        base,flat,replay=(pairs[k] for k in ('Lit','Direct','Again'))
        for row in pairs.values():
            assert row['invalid']==row['moved']==0 and row['hits']==base['hits']>0
            assert row['pixels']==base['pixels'] and row['y']>0
        assert replay['max']<.0001 and replay['delta']<.001
        report.append(dict(shot=name,coverage=int(base['hits']),different=int(flat['changed']),
                           lit_Y=base['y'],flat_Y=flat['y'],peak_delta=flat['max'],
                           abs_delta=flat['delta'],repeat=round(replay['delta'],8)))
    assert sum(r['different'] for r in report)>100
    return report

def write(rows,path):
    if not path:return
    with path.open('w',newline='') as f:
        fields=dict.fromkeys(k for row in rows for k in row)
        dest=csv.DictWriter(f,fieldnames=list(fields))
        dest.writeheader()
        dest.writerows(rows)

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--previous',type=Path)
    parser.add_argument('--out',type=Path)
    parser.add_argument('--captures',type=Path)
    args=parser.parse_args()
    rows=[inspect(code,args.previous) for code in sorted(light_sites(sites))]
    write(rows,args.out)
    print(len(rows),'tracks',sum(x['probes'] for x in rows),'probes',
          round(sum(x['bytes'] for x in rows)/2**20,3),'MiB')
    print(next(x for x in rows if x['track']=='YM'))
    if args.captures:
        report=secondary(args.captures)
        for row in report:print(row)
        if args.out:write(report,args.out.with_name('Secondary.csv'))

if __name__=='__main__':main()
