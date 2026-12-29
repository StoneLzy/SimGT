"""Sample the game output of -simSuite meadow44 in SDR.

Intersect rays with in-game track triangles, avoid the car, edges and distant
foliage, and compare the medians of corresponding sward and pavement pixels.
The results are display values, not an albedo estimate. No frame is modified.
"""
from argparse import ArgumentParser
import csv
from pathlib import Path
import sys
import numpy as np
from PIL import Image
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from scipy.ndimage import minimum_filter, maximum_filter
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'SourceArt/Blender'))
from circuitlight import chunks,site_meshes,sites,eifel_codes,root


def records(path):
    with (path/'meadow.csv').open() as f:
        return {row['label']:np.array([float(v) for k,v in row.items() if k!='label'])
                for row in csv.DictReader(f)}


def project(code,eyes):
    triangles=[]
    kinds=[]
    flag=(1<<('NN','NG','NE').index(code)) if code in eifel_codes else 0
    for asset in site_meshes(code):
        if not (root/'Assets/Resources/Models'/(asset+'.sgmesh')).is_file():continue
        for name,key,p,tris in chunks(asset):
            if not len(tris) or key in ('Veil','CanopyAO','Mesh','Branch','Ranges','Flag','Uniform'):continue
            if flag and name.startswith('@') and not (int(name[1])&flag):continue
            if not np.any(np.all((eyes>=p.min(0)-150)&(eyes<=p.max(0)+150),axis=1)):continue
            kind=0
            if key=='Field':kind=1 if name.endswith("Runoff turf") else 2
            if key=='Asphalt':kind=3
            if key=='Gravel':kind=4
            if key=='Grove':kind=5
            triangles.append(p[tris]);kinds.append(np.full(len(tris),kind,np.uint8))
    scene=rtcore_scene.EmbreeScene()
    geo=TriangleMesh(scene,np.ascontiguousarray(np.concatenate(triangles),'f'))
    labels=np.concatenate(kinds)

    def probe(pose,width,height):
        origin,top,right,down=pose[1:].reshape(4,3)
        ix=np.arange(3,width,4);iy=np.arange(int(.19*height),int(.93*height),4)
        x,y=np.meshgrid(ix,iy)
        uv=(x+.5)/width,(y+.5)/height
        d=top+uv[0][:,:,None]*right+uv[1][:,:,None]*down
        d=d.reshape(-1,3);d/=np.linalg.norm(d,axis=1)[:,None]
        hit=scene.run(np.tile(origin.astype('f'),(len(d),1)),np.ascontiguousarray(d,'f'),output=1)
        index=hit['primID'];dist=hit['tfar']
        key=np.where((index<0)|(dist>141)|(dist<4),0,labels[index]).reshape(x.shape)
        key[(np.abs(uv[0]-.5)<.182)&(uv[1]>.444)]=0
        key[(key==5)&(dist.reshape(x.shape)>90)]=0
        key[minimum_filter(key,3)!=maximum_filter(key,3)]=0
        return x,y,key
    return scene,geo,probe


def stats(v):
    r,g,b=np.median(v,axis=0)
    l=np.median(v@[.2126,.7152,.0722])
    return (r,g,b,l,g-r)


def main():
    p=ArgumentParser()
    p.add_argument('before',type=Path);p.add_argument('after',type=Path,nargs='?')
    p.add_argument('--out',type=Path)
    args=p.parse_args()
    a=records(args.before);b=records(args.after) if args.after else a
    assert a.keys()==b.keys() and len(a)==66,(a.keys()^b.keys(),len(a))
    rows=[]
    for code in sites:
        frames={k:v for k,v in a.items() if k.startswith(code+'-')}
        scene,geo,probe=project(code,np.stack([v[1:4] for v in frames.values()]))
        for condition in ('dry','wet','park'):
            groups={}
            for name,pose in frames.items():
                if condition not in name:continue
                assert np.max(np.abs(pose-b[name]))<.002,name
                im1=np.asarray(Image.open(args.before/(name+'.png')))[:,:,:3]
                im2=np.asarray(Image.open((args.after or args.before)/(name+'.png')))[:,:,:3]
                assert im1.shape==im2.shape,name
                x,y,key=probe(pose,*im1.shape[:2][::-1])
                for i in range(1,6):
                    ix,iy=x[key==i],y[key==i]
                    if len(ix)<10:continue
                    pair=np.stack([im1[iy,ix],im2[iy,ix]],axis=1)
                    groups.setdefault(i,[]).append(pair)
            for i,parts in groups.items():
                pairs=np.concatenate(parts).astype(float)
                if len(pairs)<100:continue
                va=stats(pairs[:,0]);vb=stats(pairs[:,1])
                rows.append((code,condition,['shoulder','field','road','gravel','canopy'][i-1],len(pairs),*va,*vb,
                             np.median(np.abs(pairs[:,1]-pairs[:,0]))))
            if groups:
                picks={r[2]:r for r in rows if r[:2]==(code,condition)}
                def item(s):
                    if s not in picks:return '      —'
                    row=picks[s]
                    rgb='/'.join(str(round(v)) for v in row[9:12])
                    return f'{rgb} Y{row[7]:.0f}→{row[12]:.0f} G−R{row[8]:.0f}→{row[13]:.0f}'
                print(code,condition,item('shoulder'),'|',item('field'),'| road',round(picks['road'][12]) if 'road'in picks else '-')
        del geo,scene,probe
    assert {row[0] for row in rows if row[2]=='road'}==set(sites)
    if args.out:
        with args.out.open('w') as f:
            w=csv.writer(f)
            w.writerow(['course','weather','material','rays']+
                       [axis+'_'+when for when in ('before','after') for axis in ('red','green','blue','Yprime','GminusR')]+['paired_abs_median'])
            for row in rows:w.writerow([*row[:4],*(round(v,2) for v in row[4:])])
if __name__=='__main__':main()
