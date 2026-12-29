"""Check each Blender crossed-plane group against its Unity stand selection.

Read only the original package attributes, artist profile and image statistics.
No need to start Unity. .work/py Tests/MixedForest.py --out Docs/Tests/Planting.csv
"""
from pathlib import Path
import argparse
import struct
import csv
import re
import sys
from PIL import Image
import numpy as np

root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'SourceArt/Blender'))
from circuitlight import sites,site_meshes,eifel_codes,light_sites
profiles=(root/'Assets/Scripts/View/Canopy.cs').read_text()
families=['roadside','cedar','alpine','park','oak','coastal','avenue','pine']


def stand(code,title):
    prefix='case "'+code+'":' if code!='YM' else 'default:'
    if title.startswith('Mountain forest'):
        prefix='if(code=="FJ")' if code=='FJ' else 'else '
    elif title.startswith('Shrub edge'):
        prefix='if(stand=="Scrub"){'
    elif title.startswith('Poplar avenue'):
        prefix='if(stand=="Poplar"){'
    values=re.search(re.escape(prefix)+r'(?:\s*case "[A-Z]+":)*\s*Stand\(mat,new\(([^)]*)\),new\(([^)]*)\)',profiles)
    if not values:raise ValueError(code)
    bands=np.int32([int(q) for group in values.groups() for q in group.split(',')])
    assert bands.shape==(8,)
    return bands


def species(uv,rgb,code,title=''):
    # Integer arithmetic matches Canopy.cginc. Float hashes created from
    # large world coordinates would split corners as the camera moves.
    u=rgb.astype('u4')
    old=np.floor(uv[:,0]*4).astype('u4')
    key=u[:,0]|(u[:,1]<<8)|(u[:,2]<<16)|(old<<24)
    key^=key>>16
    key*=np.uint32(0x7feb352d)
    key^=key>>15
    group=stand(code,title)[key&7]
    return np.where(group<8,group*4+((key>>3)&3),group-8).astype('i')


def sprays(code):
    spec=re.search('"'+code+r'"(?:\s+or\s+"[A-Z]+")*\s*=>new\(([^)]*)\)',profiles)
    choices=np.int32([int(i) for i in spec.group(1).split(',')])
    assert len(set(choices))==4
    return choices


def site(code,track):
    path=root/'Assets/Resources/Models'/(track+'.sgmesh')
    added=track.endswith('Surrounds')
    total=twigs=palms=0
    forms=[];branches=[]
    with path.open('rb') as f:
        def read(fmt):return struct.unpack('<'+fmt,f.read(struct.calcsize('<'+fmt)))
        def word():return f.read(read('H')[0]).decode()
        assert f.read(4)==b'SGM3'
        for _ in range(read('i')[0]):
            title,kind=word(),word()
            *_,n,m=read('fffii')
            if kind=='World' and 'palms' in title.lower():palms+=m
            if kind not in ('Grove','Branch'):
                f.seek(n*36+m*12,1)
                continue
            data=np.frombuffer(f.read(n*36),dtype=np.dtype([
                ('p','<f4',3),('nor','<f4',3),('col','u1',4),('uv','<f4',2)]))
            f.seek(m*12,1)
            if kind=='Branch':
                assert n%9==0 and n*8==9*m
                twigs+=n//9
                choices=sprays(code)
                uv=data['uv'].reshape(-1,9,2)
                old=np.floor(uv[:,:,0]*4).astype(int)
                assert np.all(old==old[:,:1]) and old.min()>=0 and old.max()<4
                assert np.max(np.abs(np.ptp(uv,axis=1)-[.246,.5]))<.00002
                alpha=data['col'][:,3].reshape(-1,9)
                assert np.all(alpha==np.repeat([0,127,255],3))
                assert np.all(np.abs(uv[:,:,1]-.5*(code=='LS')-np.round(alpha/127.5)*.25)<.00002)
                branches.extend(choices[old[:,0]].tolist())
                continue
            assert n%4==0 and n==2*m
            total+=n//4
            pos=data['p'].reshape(-1,4,3)
            uv=data['uv']
            col=data['col'][:,:3]
            idx=species(uv,col,code,title).reshape(-1,4)
            assert np.all((idx>=0)&(idx<32)) and not np.any(idx!=idx[:,:1])
            assert np.all(np.abs(np.ptp(uv.reshape(-1,4,2),axis=1)-[.2492,.497])<.00002)
            centre=.5*(pos[:,0]+pos[:,2])
            rise=(pos[:,3]-pos[:,0])[:,1]
            assert rise.min()>1 and rise.max()<=66,(code,title,rise.min(),rise.max())
            width=np.linalg.norm(pos[:,1]-pos[:,0],axis=1)
            assert np.max(abs(width/rise-1))<.005,(code,title,np.percentile(width/rise,[0,50,100]))
            breaks=np.r_[True,np.abs(np.diff(centre,axis=0)).max(axis=1)>.002]
            assert np.all(breaks[1:]==(np.linalg.norm(np.diff(centre,axis=0),axis=1)>=.01))
            assert int(breaks.sum())<=16383
            length=np.diff(np.r_[np.flatnonzero(breaks),len(centre)])
            # The two new Tokyo plantings use the same single-card
            # camera-facing stems as the venue supplements.
            rooftop=code=='TK' and title in ('Ward • Takeshiba planted terraces','Ward • Tsukiji canal trees')
            if track=='EifelSurrounds':
                # Near stems use two source quads to request a six-vertex
                # crown at import. All other stems remain single quads.
                assert np.all((length==1)|(length==2)),(code,title)
                assert len(length)*4+2*np.count_nonzero(length==2)<=65535
            elif added or rooftop:assert np.all(length==1),(code,title)
            else:assert np.all((length==2)|(length==3))
            assert np.all(np.repeat(idx[breaks,0],length)==idx[:,0])
            forms.extend(idx[breaks,0].tolist())
        assert not f.read(1)
    pattern=np.bincount(forms,minlength=32)
    if track=='Eifel':assert total==twigs==palms==0  # all trees in EifelSurrounds
    elif code=='YM' and not added:assert total==0 and palms>0
    else:assert total>0 and np.count_nonzero(pattern)>4
    used=sorted(set(branches))
    if twigs:assert len(used)==4
    return [code,len(forms),total,twigs,palms,np.count_nonzero(pattern),*pattern.reshape(-1,4).sum(axis=1)],used


def check_image(name):
    with Image.open(root/'Assets/Resources/Surface'/(name+'.png')) as im:
        assert im.size==(4096,2048) and im.mode=='RGBA'
        alpha=np.asarray(im)[:,:,3]
    atlas=alpha.reshape(4,512,8,512).transpose(0,2,1,3)
    # The outer pixel must be empty. One partial MSAA sample in the second
    # stem row can fall under the texture filter on a slanted bole.
    assert atlas[:,:,0,:].max()==0 and atlas[:,:,-1,:].max()==0
    assert atlas[:,:,:2,:].max()<=16 and atlas[:,:,-2:,:].max()<=16
    assert atlas[:,:,:,:2].max()==0 and atlas[:,:,:,-2:].max()==0
    sizes=(atlas>=116).mean(axis=(2,3))
    assert sizes.min()>.08 and sizes.max()<.47


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--out',type=Path)
    p.add_argument('--surrounds',action='store_true')
    opt=p.parse_args()
    check_image('CanopyGrove');check_image('CanopyGroveTips')
    rows=[];used=set()
    for code in light_sites(sites):
        # Count physical stems once, even when three routes share a forest.
        row,branches=site(code,site_meshes(code)[int(opt.surrounds)])
        if code in eifel_codes:
            row[0]='Eifel'
            if opt.surrounds:
                assert row[1]<row[2]<2*row[1] and branches==[9,11,14,15]
                assert all(np.array_equal(sprays(route),sprays(code)) for route in eifel_codes)
                for title in ('Beech and birch','Mountain forest','Shrub edge'):
                    assert all(np.array_equal(stand(route,title),stand(code,title)) for route in eifel_codes)
        else:used.update(branches)
        rows.append(row);print(*row,flush=True)
    if opt.surrounds:assert not used
    else:assert used==set(range(32))
    print('Total',*np.asarray([r[1:] for r in rows]).sum(0))
    if opt.out:
        with opt.out.open('w',newline='') as f:
            csv.writer(f).writerows([['site','whole_trees','planes','branch_clusters',
                'palm_faces','varieties',*families],*rows])

