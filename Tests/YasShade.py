"""Compare upper and lower T1 receivers for direct and ambient light.

This reads the original sky occlusion atlas without changing it. It reports
the uncorrected upper-deck transfer as a diagnostic for the SGN5 mask.
"""
from pathlib import Path
import argparse
import csv
import numpy as np
from scipy.ndimage import map_coordinates
from PIL import Image

from DistrictViews import tape
from TokyoWest import root
from SunCoverage import reference,reduced,energy,dst
import circuitlight as sky


def inspect(check=False):
    code='YM'
    _,corner,span,n,(low,high)=sky.sites[code]
    path=tape(code)
    light=np.fromfile(dst/'Light.bytes','<f4',count=201).reshape(3,67)
    # Use all three supplied daylight directions, plus the sun transit
    # used for the global terrain occlusion check.
    h=np.linspace(5.55,18.45,17)
    a=np.deg2rad(2.07+49.7*np.maximum(0,np.cos((h-12)*np.pi/13.35)))
    az=np.arctan2(light[0,7],light[0,5])+(12-h)*np.pi/12.
    directions=np.vstack((light[:,5:8],np.stack((np.cos(az)*np.cos(a),np.sin(a),np.sin(az)*np.cos(a)),axis=1)))
    directions/=np.linalg.norm(directions,axis=1,keepdims=True)
    with Image.open(dst/'YMVault.png') as original:
        vault=np.asarray(original)[::-1]
        assert vault.shape==(n,n,4)
    stations=np.arange(357.25,485.,.5)
    s=np.tile(stations,5)
    shift=np.repeat([-2.8,-1.44,.0,1.44,2.8],len(stations))
    floor=path.service(s,path.lane(s)+shift,-.016).astype('f')
    uv=((floor[:,[0,2]]-corner)*(n/span)-.5)[:,::-1].T
    sampler=lambda k:map_coordinates(vault[:,:,k],uv,order=1,output='f')/255.
    extrapolated=low+(high-low)*sampler(3)
    cell=sampler(0)
    samples=np.concatenate([floor+[0,.11,0],floor+[0,1.21,0],floor+[0,2.91,0]]).astype('f')
    full=energy(reference(code),samples,directions)
    proxy=energy(reduced(code),samples,directions)
    sky.initialise(code)
    projection=sky.integrate(floor,.094,128,.319)[:,0]
    rows=[]
    for label,mask in [('entry',s<365),('interior',(s>=365)&(s<470)),
                       ('crossing',(s>=446)&(s<464)),('exit',s>=470)]:
        subset=np.tile(mask,3)
        angles=full[:,subset]
        row=[label,mask.sum(),angles.size,round(float((~angles).mean()*100),5),
             round(float((~proxy[:,subset]&angles).mean()*100),5),
             round(float((~angles&proxy[:,subset]).mean()*100),5),
             round(float(np.median(extrapolated[mask]-floor[mask,1])),4),
             round(float(np.median(cell[mask])),4),round(float(np.median(projection[mask])),4),
             round(float(np.max(np.abs(cell[mask]-projection[mask]))),4)]
        rows.append(row);print(*row)
        if check and label in ('interior','crossing'):
            assert row[3]<.05 and row[4]<.5 and row[8]>.91,row
    return rows


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--check',action='store_true')
    p.add_argument('--out',type=Path)
    args=p.parse_args()
    rows=inspect(args.check)
    if args.out:
        with args.out.open('w',newline='') as f:
            csv.writer(f).writerows([['region','floor_samples','direct_rays','open_pct','miss_pct',
                 'extra_pct','atlas_height_bias_m','atlas_block','actual_block','max_block_error'],*rows])
