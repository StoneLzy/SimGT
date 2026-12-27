"""Read linear, pre-film mirror targets and check the effect of depth precision.

The rear lens excludes the player car. Its near-plane variant is a second
depth reference. The side lenses can include that car, so moving their near
plane can intentionally clip it. Report these rows separately.
"""
import argparse
import csv
from pathlib import Path
import numpy as np

STATES=('Original','Float','Reference','Near','Repeat')


def check(path):
    assert 'CHECK DRAINED 0' in (path/'player.log').read_text()
    groups={}
    with (path/'mirrors.csv').open() as f:
        for r in csv.DictReader(f):
            key=r['shot'],r['view']
            states=groups.setdefault(key,{})
            assert r['state'] not in states
            states[r['state']]=r
    assert {k[0] for k in groups if k[1]=='Rear'}=={'TK-rain','TK-night','FJ-wet','SP-clear'}
    for (shot,view),rows in groups.items():
        assert set(rows)==set(STATES),(shot,view,rows.keys())
        first=rows['Original']
        for k,v in rows.items():
            for field in ('time','station','width','height','color','far'):
                assert first[field]==v[field],(shot,view,field)
            expected=first['depth'] if k in ('Original','Repeat','Near') else 'D32_SFloat'
            assert v['depth']==expected,(shot,view,k,v['depth'],expected)
            assert v['near']==(rows['Near']['near'] if k in ('Reference','Near') else first['near'])
        fields=('x','y','z','qx','qy','qz','qw')
        poses=np.array([[float(v[key]) for key in fields] for v in rows.values()])
        assert np.max(np.ptp(poses,axis=0))<.0001,(shot,view,'camera drift')
        w,h=int(first['width']),int(first['height'])
        def load(key):
            raw=np.fromfile(path/(rows[key]['stem']+'.bin'),'<f2').reshape(h,w,4)
            assert np.isfinite(raw).all(),(shot,view,key)
            return raw[:,:,:3].astype('f')
        source,fine,reference,near,repeat=(load(k) for k in STATES)
        def diff(x,y):return np.abs(x-y).max(axis=2)
        mask=diff(source,fine)>.02
        a=diff(source,reference)
        b=diff(fine,reference)
        c=diff(near,reference)
        control=diff(repeat,source)
        assert source.max()>0 and fine.max()>0 and reference.max()>0
        results=dict(shot=shot,view=view,pixels=w*h,station=first['station'],native=first['depth'],
                     proposal=rows['Float']['depth'],near=first['near'],compare_near=rows['Reference']['near'],
                     changed_02=int(np.count_nonzero(mask)),
                     improved=int(np.count_nonzero(mask&(b<a))),
                     worsened=int(np.count_nonzero(mask&(b>a))),
                     lighter=int(np.count_nonzero(mask&(fine.mean(axis=2)>source.mean(axis=2)))))
        for label,delta in [('control',control),('native',a),('native_near',c),('float',b)]:
            results[label+'_mae']=round(float(delta.mean()),9)
            results[label+'_peak']=round(float(delta.max()),6)
            results[label+'_over_02']=int(np.count_nonzero(delta>.02))
        yield results


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('path',type=Path)
    cli.add_argument('--out',type=Path)
    cli.add_argument('--expect-native',choices=('D16_UNorm','D32_SFloat'),
                     help='Verify the production depth attachment before any test swap')
    args=cli.parse_args()
    rows=list(check(args.path))
    if args.expect_native:
        assert any(r['view'] in ('Right','Left') for r in rows),'missing door mirror'
        for r in rows:
            assert r['native']==args.expect_native,r
            assert r['control_over_02']==0,('unstable mirror repeat',r)
            if args.expect_native=='D32_SFloat':
                assert r['changed_02']==0,('production and recreated depth differ',r)
    if args.out:
        with args.out.open('w',newline='') as f:
            w=csv.DictWriter(f,fieldnames=rows[0])
            w.writeheader();w.writerows(rows)
    names='shot view native changed_02 improved worsened control_over_02 native_over_02 native_near_over_02 float_over_02'
    print(names)
    for r in rows:print(*(r[k] for k in names.split()))
