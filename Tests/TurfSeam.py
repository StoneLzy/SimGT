"""Measure the dry runoff in the real player, at fixed stations and in motion.

Use two 1600 x 900 runs of -simSuite turfseam, then run from the project root
  .work/py Tests/TurfSeam.py earlier current --check --out table.csv --bands range.csv

Trace the saved camera rays into the Fuji export, including its paint
strips, safety walls and distance boards. The statistics describe the final
display including bloom and fog.
Near-white means all three 8-bit channels are at least 208. It is a measure
of a broad highlight on painted or dark surfaces. Pixels are never modified.
"""
from argparse import ArgumentParser
import csv
from pathlib import Path

import numpy as np
from PIL import Image
from DistrictViews import chunks,tape
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

floors={'Runoff turf':'Grass','Gravel trap':'Gravel','Apron':'Apron',
        'Sawtooth kerbs':'Kerb','Thermoplastic':'Line','Race surface':'Road'}
runoff=('Gravel','Apron','Kerb')
layers=('Grass',*runoff)
static=(3501,3550,3590,3618,3665,3814,3850)
moving=(3486,3501,3520,3544,3565,3582,3597,3606,3615,3625,3642,3660)
sides=(3558,3594,3609,3618,3626,3646,3671,3827,3836,3845)


def read(folder):
    with (folder/'verges.csv').open() as stream:
        poses={r['label']:{k:float(v) for k,v in r.items() if k!='label'}
               for r in csv.DictReader(stream)}
    expected={f'{label}-{s}' for label,at in (('Morning',static),('Wet',static),
              ('Noon',static),('Drive',moving),('Side',sides)) for s in at}
    assert poses.keys()==expected,expected^poses.keys()
    return poses


def vector(row,name):
    return np.array([row[name+k] for k in 'XYZ'])


def display(folder,key,x,y):
    with Image.open(folder/(key+'.png')) as img:
        assert img.size==(1600,900) and img.mode in ('RGB','RGBA')
        return np.asarray(img)[y,x,:3]


class Fuji:
    def __init__(self):
        self.course=tape('FJ')
        triangles=[];materials=[];uv=[]
        for name,_surface,pts,tris,_colour,tex in chunks('Fuji',with_colours=True,with_uv=True):
            if name.endswith(('Distance plates','Trackside panels','Surrounding landscape',
                              'Armco and walls','Cast concrete','Impact absorbers','Access roads')):
                kind='Mask'
            else:
                kind=next((v for k,v in floors.items() if name.endswith(k)),None)
                if not kind or not len(tris) or tex[:,1].max()<3350 or tex[:,1].min()>3980:continue
            materials.extend([kind]*len(tris))
            triangles.append(pts[tris])
            uv.append(tex[tris,1])
        self.materials=np.array(materials)
        self.s=np.concatenate(uv)
        self.scene=rtcore_scene.EmbreeScene()
        self.geometry=TriangleMesh(self.scene,np.ascontiguousarray(np.concatenate(triangles),'f'))

    def trace(self,row,x,y):
        eye=vector(row,'eye')
        rays=(vector(row,'ray')+(x[:,None]+.5)/1600*vector(row,'dx')+
              (y[:,None]+.5)/900*vector(row,'dy'))
        rays/=np.linalg.norm(rays,axis=1,keepdims=True)
        hit=self.scene.run(np.array(np.broadcast_to(eye,rays.shape),dtype='f',order='C',copy=True),
                           np.ascontiguousarray(rays,'f'),output=1)
        i=hit['primID']
        materials=self.materials[i]
        distance=hit['tfar']
        good=(i>=0)&(distance<255)&(materials!='Mask')
        i=i[good];distance=distance[good]
        u,v=hit['u'][good],hit['v'][good]
        # The Blender course meshes share station in UV.y. Their lateral
        # UV includes racing-line offset. Recover the real signed distance
        # to the left edge with the simulation's surveyed local frame.
        station=self.s[i,0]*(1.-u-v)+self.s[i,1]*u+self.s[i,2]*v
        center=self.course.node(station)
        p=eye+rays[good]*distance[:,None]
        offset=(center[:,0]-p[:,0])*center[:,4]+(p[:,2]-center[:,1])*center[:,3]-center[:,6]
        band=(offset>=.06)&(station>=3550.)&(station<=3874.)
        return (x[good][band],y[good][band],materials[good][band],station[band],distance[band])


def statistics(rgb):
    g=rgb[:,1]
    white=np.mean(rgb.min(axis=1)>=208)*100
    return [round(float(np.median(g)),1),round(float(np.percentile(g,95)),1),round(float(white),3)]


def compare(first,second,check):
    old=read(first);new=read(second)
    track=Fuji()
    rows=[];bands={}
    for key,a in old.items():
        b=new[key]
        mode,mark=key.split('-')
        if check:
            assert abs(a['station']-b['station'])<.1,key
            if mode!='Drive':assert abs(b['station']-float(mark))<.14,key
            assert abs(a['exposure']-b['exposure'])<.025,key
            for test in ('eye','ray','dx','dy','sun'):
                shift=np.linalg.norm(vector(a,test)-vector(b,test))
                assert shift<(.05 if test=='eye' else .001),(key,test,shift)
            if mode=='Wet':assert min(a['water'],b['water'])>.95,key
        if key=='Morning-3501':
            # This area is the driver's crop registered to the full frame.
            y,x=np.mgrid[227:354,693:1037].reshape(2,-1)
        else:
            # Full-width sampling catches the join after it has moved past
            # the left edge of the original crop. A downward side angle
            # retains a view of the exit long after the forward camera.
            y,x=np.mgrid[118:900:4,0:1600:4].reshape(2,-1)
        x,y,material,s,distance=track.trace(a,x,y)
        if not len(x):continue
        before=display(first,key,x,y)
        after=display(second,key,x,y)
        # Partition the continuous drive at the normal-map fade limits.
        # Distances are measured from the lens to the triangulated surface.
        if mode=='Drive':
            for mat in runoff:
                in_layer=material==mat
                for near,far in ((0,23),(23,73),(73,119),(119,255)):
                    sample=in_layer&(distance>=near)&(distance<far)
                    if sample.any():
                        bands.setdefault((mat,near,far),[]).append(
                            np.stack((before[sample],after[sample])))
        for name in layers:
            take=material==name
            if take.sum()<12:continue
            row=dict(frame=key,station=round(b['station'],3),layer=name,n=int(take.sum()),
                     exposure_before=a['exposure'],exposure_after=b['exposure'],
                     s_min=round(float(s[take].min()),2),s_max=round(float(s[take].max()),2),
                     range_min=round(float(distance[take].min()),2),
                     range_max=round(float(distance[take].max()),2))
            for label,img in [('before',before),('after',after)]:
                values=statistics(img[take])
                row.update({label+'_'+k:v for k,v in zip(('median_g','p95_g','white_percent'),values)})
            rows.append(row)
    totals=[]
    for (mat,near,far),pairs in sorted(bands.items()):
        x,y=np.concatenate(pairs,axis=1)
        a,_,u=statistics(x)
        b,_,v=statistics(y)
        totals.append(dict(layer=mat,near=near,far=far,n=len(x),
                           before_median_g=a,after_median_g=b,
                           before_white_percent=u,after_white_percent=v))
    return rows,totals


def validate(rows,bands):
    groups={(r['frame'],r['layer']):r for r in rows}
    # Verify the moving approach and two opposing surveys for each end of
    # the gravel trap. The turf and the hard surfaces have distinct hues.
    assert len({r['frame'] for r in rows})==len(static)*3+len(moving)+len(sides)
    for place in sides:
        for layer in layers:
            row=groups[f'Side-{place}',layer]
            assert row['n']>100,(place,layer)
    for mat in ('Apron','Kerb'):
        sample=groups['Morning-3501',mat]
        assert sample['n']>300 and 35<sample['after_median_g']<185,(mat,sample)
        assert sample['after_white_percent']<15,(mat,sample)
        for place in moving:
            row=groups[f'Drive-{place}',mat]
            assert 30<row['after_median_g']<207 and row['after_white_percent']<25,row
        for floor in (23,73,119):
            row=next(r for r in bands if r['layer']==mat and r['near']==floor)
            assert row['n']>90 and row['after_white_percent']<20,row
    assert groups['Morning-3501','Grass']['s_max']<=3618.1
    assert 3617.9<=groups['Morning-3501','Gravel']['s_min']<=3618.5
    assert 3582.9<=groups['Morning-3501','Kerb']['s_min']<=3583.5
    for row in rows:
        delta=abs(row['before_median_g']-row['after_median_g'])
        if row['frame'].startswith('Wet-'):assert delta<=4,row
        # Leave a margin for bloom from the neighbouring strips. Use a
        # substantial patch of turf rather than a thin antialiased border.
        if row['layer']=='Grass' and row['n']>=1000:assert delta<=7,row


def write_table(path,rows):
    with path.open('w',newline='') as stream:
        writer=csv.DictWriter(stream,fieldnames=list(rows[0]))
        writer.writeheader();writer.writerows(rows)


if __name__=='__main__':
    cli=ArgumentParser()
    cli.add_argument('before',type=Path)
    cli.add_argument('after',type=Path)
    cli.add_argument('--out',type=Path)
    cli.add_argument('--bands',type=Path)
    cli.add_argument('--check',action='store_true')
    args=cli.parse_args()
    data,bands=compare(args.before,args.after,args.check)
    if args.out:write_table(args.out,data)
    if args.bands:write_table(args.bands,bands)
    for r in data:
        if r['frame']=='Morning-3501':
            print(r['layer'],r['n'],r['before_median_g'],r['after_median_g'],
                  'bright pixels %',r['before_white_percent'],r['after_white_percent'])
    print(len(data),'measurements across',len({r['frame'] for r in data}),'views')
    if args.check:validate(data,bands)
