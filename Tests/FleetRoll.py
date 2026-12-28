"""Validate every model, rim and phase in a wheelgrid player capture.

Run .work/py Tests/FleetRoll.py capture/wheelgrid1280 --out Docs/Tests/FleetRoll.csv.
The input has one row per window, with maxima over all four wheels.
The output keeps per-model fitted and stock figures separate.
"""
from argparse import ArgumentParser
from pathlib import Path
from math import isfinite
from Rolling import records,write,fleet

limits={'hub_mm':.02,'tyre_mm':.5,'rim_mm':.65,'axle_deg':.002,'upright_deg':.002,
        'caliper_deg':.002,'disc_deg':.002,'hub_contact_mm':.35,'rotation_deg':.002}
phases=('Launch','Fast','Turn')


def aggregate(rows):
    models=list(dict.fromkeys(row['model'] for row in rows))
    assert set(models)==set(fleet())
    expected={(model,str(fit),phase) for model in models for fit in range(5) for phase in phases}
    assert len(rows)==len(expected)
    assert {(r['model'],r['fit'],r['phase']) for r in rows}==expected
    for r in rows:
        for k,x in r.items():
            if k in ('pass','model','course','phase'):continue
            assert isfinite(float(x)) and float(x)>=0,(k,r)
        assert r['pass']=='True' and r['course']=='DY',r
        assert int(r['wheel_samples'])==340 and 0<int(r['sign_checks'])<=336,r
        assert int(r['reversed'])==int(r['binding_errors'])==0,r
        assert int(r['tiers'])==15 and int(r['switches'])==6,r
        assert all(float(r[k])<limit for k,limit in limits.items()),r
    for name in models:
        for fitted in (False,True):
            part=[r for r in rows if r['model']==name and (r['fit']!='0')==fitted]
            def peak(key):return max(float(r[key]) for r in part)
            def total(key):return sum(int(r[key]) for r in part)
            assert peak('speed_kmh')>55 and peak('steer_deg')>.05,(name,fitted)
            # Alternate rims share a single tuned trajectory. This allows
            # direct comparisons without any differences in simulation.
            for phase in phases:
                for key in ('start_s','speed_kmh','steer_deg','bank_deg'):
                    assert len({r[key] for r in part if r['phase']==phase})==1,(name,fitted,phase,key)
            row={'model':name,'setup':'tuned' if fitted else 'stock','rims':4 if fitted else 1}
            for k in ('speed_kmh','steer_deg','bank_deg',*limits,'rate_error_deg'):row[k]=peak(k)
            for k in ('wheel_samples','sign_checks','reversed','switches','binding_errors'):row[k]=total(k)
            yield row


if __name__=='__main__':
    ap=ArgumentParser(description=__doc__)
    ap.add_argument('capture',type=Path)
    ap.add_argument('--out',type=Path)
    args=ap.parse_args()
    result=list(aggregate(records(args.capture,'fleet.csv')))
    for key in ('speed_kmh','steer_deg','bank_deg',*limits,'rate_error_deg'):
        worst=max(result,key=lambda r:r[key])
        print(key,worst['model'],worst['setup'],worst[key])
    for key in ('wheel_samples','sign_checks','reversed','switches','binding_errors'):
        print(key,sum(r[key] for r in result))
    write(args.out,result)
