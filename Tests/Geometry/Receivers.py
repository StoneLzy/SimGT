"""Check matched near/far sunlight after changing the static draw partitions.

Consumes the grandlight player's packed receiver samples. Match position,
type and distance exactly. Measure normal drift separately from missing
geometry and light changes, including duplicate sample coordinates.
"""
import argparse
import csv
from pathlib import Path
import numpy as np


def sections(folder):
    assert 'CHECK DRAINED 0' in (folder/'player.log').read_text()
    with (folder/'receivers.csv').open() as f:
        rows=list(csv.DictReader(f))
    assert rows and len({q['frame'] for q in rows})==len(rows)
    return {q['frame']:q for q in rows}


def samples(folder,key,row):
    data=np.fromfile(folder/(key+'.bin'),'<f4').reshape(-1,16)
    assert len(data)==int(row['samples']) and np.isfinite(data).all()
    return data


def match(a,b):
    if len(a)==len(b) and np.array_equal(a[:,:4],b[:,:4]) and np.array_equal(a[:,7],b[:,7]):return a,b
    def identifiers(x):
        # Five float32 fields plus a duplicate counter. Signed zero may differ
        # on two arithmetic paths. Input order disambiguates repeated points.
        data=np.zeros((len(x),6),dtype='<f4')
        data[:,:4]=x[:,:4];data[:,4]=x[:,7]
        data[data==0]=0.
        keys=data.view('V24').ravel()
        order=np.argsort(keys,kind='stable')
        sorted_keys=keys[order]
        start=np.flatnonzero(np.r_[True,sorted_keys[:-1]!=sorted_keys[1:]]) if len(data) else np.array([],dtype=int)
        data[order,5]=np.arange(len(data))-np.repeat(start,np.diff(np.r_[start,len(data)]))
        return keys
    _,i,j=np.intersect1d(identifiers(a),identifiers(b),return_indices=True)
    return a[i],b[j]


def measure(item,a,b):
    if max(len(a),len(b))==0:return
    left,right=match(a,b)
    n=len(left)
    event=dict(**item,before=len(a),after=len(b),common=n,lost=len(a)-n,added=len(b)-n)
    delta=np.abs(left[:,4:7].astype('d')-right[:,4:7])
    event.update(different_normals=int(np.any(delta!=0,axis=1).sum()),
                 normal_mae=round(float(delta.mean()),9) if n else '',
                 normal_peak=round(float(delta.max()),9) if n else '')
    for k,index in [('pcf',8),('solar',9),('composite',10),('fade',11),('indirect',14),('cover',15)]:
        error=np.abs(left[:,index].astype('d')-right[:,index])
        event[k+'_mae']=round(float(error.mean()),9) if n else ''
        event[k+'_peak']=round(float(error.max()),9) if n else ''
        event[k+'_over_02']=int((error>.02).sum())
    return event


def compare(old,new):
    entries,other=sections(old),sections(new)
    assert entries.keys()==other.keys()
    for key,row in entries.items():
        assert all(col=='samples' or row[col]==other[key][col] for col in row),key
        a=samples(old,key,row);b=samples(new,key,other[key])
        limit=float(row['range'])
        def region(q,group):
            active=q[:,3]==group
            return active.astype('i')*(1+(q[:,7]>.72*limit).astype('i')+(q[:,7]>limit).astype('i'))
        for group,name in enumerate(('road','stands','buildings','barriers'),1):
            l=region(a,group);r=region(b,group)
            for phase,zone in enumerate(('near','fade','far'),1):
                item=dict(frame=key,receiver=name,zone=zone)
                event=measure(item,a[l==phase],b[r==phase])
                if event:yield event


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('before',type=Path)
    cli.add_argument('after',type=Path)
    cli.add_argument('--out',type=Path)
    args=cli.parse_args()
    results=list(compare(args.before,args.after))
    assert results
    if args.out:
        with args.out.open('w',newline='') as f:
            writer=csv.DictWriter(f,fieldnames=results[0])
            writer.writeheader();writer.writerows(results)
    for name in ['road','stands','buildings','barriers','all']:
        rows=[r for r in results if name=='all' or r['receiver']==name]
        if not rows:continue
        total=lambda k:sum(r[k] for r in rows)
        print(name,'matched',total('common'),'removed',total('lost'),'added',total('added'),
              'normals changed',total('different_normals'),'peak',max((r['normal_peak'] for r in rows if r['common']),default=0),
              'over .02',*(k+'='+str(total(k+'_over_02')) for k in ('pcf','solar','composite','fade','indirect','cover')))
        for zone in ('near','fade','far'):
            region=[r for r in rows if r['zone']==zone and r['common']]
            if not region:continue
            covered=sum(q['common'] for q in region)
            average=sum(q['composite_mae']*q['common'] for q in region)/covered
            print(' ',zone,covered,'composite MAE',round(average,8))
