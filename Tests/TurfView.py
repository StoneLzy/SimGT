"""Compare turf and adjacent pavement on the 3,501 m Fuji chase shot.

Use the regular 1600 x 900 fujiroad captures. The nine-by-nine sample
medians are display code values. Different weather states can involve
different vehicle trajectories. Check reprojection only within each pair.

Run from the project root with two fujiroad1600 suite directories
  .work/py Tests/TurfView.py before after --check --out table.csv --incidence normals.csv

The optional incidence pass traces the original Fuji.sgmesh triangles.
It tests the unshadowed response of the b319 dry surface at both camera
poses. Mesh partitioning, exposure, texturing and film are separate
from this calculation. Use the per-frame PNGs for final display values.
"""
import argparse
import csv
from pathlib import Path

import numpy as np
from PIL import Image

# Survey points on Runoff turf and Race surface, identified by rays through
# the b319 Morning dry camera. The right strip faces into the low sun.
regions={'right':((1040,342),(1070,337),(1100,352)),
         'left':((398,354),(431,350),(471,349)),
         'road':((900,357),(959,382),(927,360))}


def capture(path):
    with (path/'fuji.csv').open() as f:
        selected={r['file']:r for r in csv.DictReader(f) if '-3501-Chase-' in r['file'] and r['mode']=='Full'}
    assert set(selected)=={f'FJ-{time}-{water}-3501-Chase-Full'
                           for time in ('Dawn','Morning','Noon','Dusk','Night')
                           for water in ('Dry','Wet')}, path
    marks={name:{} for name in selected}
    with (path/'patches.csv').open() as f:
        for r in csv.DictReader(f):
            name=r['name']+'-Full'
            if name in marks:
                marks[name][r['distance'],r['lateral']]=np.float64((r['x'],r['y'],r['cosine']))
    result={}
    for name,info in selected.items():
        with Image.open(path/(name+'.png')) as frame:
            assert frame.size==(1600,900)
            def sample(x,y):
                return np.median([frame.getpixel((i,j))[:3]
                                  for i in range(x-4,x+5) for j in range(y-4,y+5)],axis=0)
            rgb={key:np.median([sample(*pair) for pair in coords],axis=0)
                 for key,coords in regions.items()}
        result[name]=(info,rgb,marks[name])
    return result


def incidence(captures,source):
    """Fit the archived pose and test the actual triangles under the samples.

    Uses the exported surface normals in the macro plane. This diagnoses the
    angular term before shadows, texture normals, aerial scattering and film.
    """
    from scipy.optimize import least_squares
    from DistrictViews import tape,chunks
    from embreex import rtcore_scene
    from embreex.mesh_construction import TriangleMesh

    frame=captures['FJ-Morning-Dry-3501-Chase-Full']
    row=frame[0]
    course=tape('FJ')
    station=float(row['station'])
    with (source/'patches.csv').open() as file:
        z,off,x,y,c=np.array([[rec[k] for k in ('distance','lateral','x','y','cosine')]
                              for rec in csv.DictReader(file)
                              if rec['name']=='FJ-Morning-Dry-3501-Chase'],dtype='d').T
    z+=station
    pos=course.point(z,off,.024)
    a=course.node(z)
    ref=course.point(station,0.,0.)
    axis=course.node(station)[3:5]
    def unit(v):return v/np.linalg.norm(v,axis=-1,keepdims=True)
    def camera(state):
        px,py,pz,yaw,pitch,bank,focal=state
        eye=ref+[px,py,pz]
        d=np.array([np.sin(yaw)*np.cos(pitch),np.sin(pitch),np.cos(yaw)*np.cos(pitch)])
        r=np.array([np.cos(yaw),0.,-np.sin(yaw)])
        r=r*np.cos(bank)+np.cross(d,r)*np.sin(bank)
        return eye,d,r,np.cross(d,r),focal
    def error(state):
        eye,d,r,u,focal=camera(state)
        v=pos-eye
        return np.r_[800+v@r*focal/(v@d)-x,450-v@u*focal/(v@d)-y]
    start=[-6*axis[0],2.36,-6*axis[1],np.arctan2(*axis),-.063,0.,876.]
    solution=least_squares(error,start)
    eye,d,r,u,focal=camera(solution.x)
    reprojection=np.median(abs(solution.fun))
    normal=unit(np.column_stack((a[:,4]*a[:,7]-a[:,3]*a[:,8],np.ones(len(z)),
                                 -a[:,3]*a[:,7]-a[:,4]*a[:,8])))
    ray=unit(pos-eye)
    reflected=ray-2*normal*(normal*ray).sum(axis=1,keepdims=True)
    sun=unit(np.linalg.lstsq(reflected,c,rcond=None)[0])
    print('Median reprojection error',round(reprojection,4),'px, sun elevation',
          round(np.rad2deg(np.arcsin(sun[1])),4),'deg')
    assert solution.success
    assert reprojection<.3 and abs(np.rad2deg(np.arcsin(sun[1]))-float(row['elevation']))<.1
    assert abs(d@sun-float(row['alignment']))<.001
    mesh=[];names=[]
    for name,kind,pts,ix in chunks('Fuji'):
        if kind not in ('Field','Asphalt','Paddock','Gravel','Kerb','Mark'):continue
        mesh.append(pts[ix])
        names.extend([name]*len(ix))
    scene=rtcore_scene.EmbreeScene()
    tri=np.ascontiguousarray(np.concatenate(mesh),'f')
    geometry=TriangleMesh(scene,tri)  # Keep geometry alive until the trace finishes.
    samples=[(label,x,y) for label,pts in regions.items() for x,y in pts]
    rays=np.array([unit(d+(x-800)*r/focal+(450-y)*u/focal) for _,x,y in samples],'f')
    hit=scene.run(np.array(np.broadcast_to(eye,rays.shape),dtype='f',order='C',copy=True),rays,output=1)
    index=hit['primID']
    assert np.all(index>=0)
    edges=np.diff(tri[index],axis=1)
    n=unit(np.cross(edges[:,0],edges[:,1]))
    n*=np.sign(n[:,1,None])
    nv=np.maximum(0,-(n*rays).sum(axis=1));nl=np.maximum(0,n@sun)
    h=unit(sun-rays)
    nh=np.maximum(0,(n*h).sum(axis=1));vh=np.maximum(0,-(rays*h).sum(axis=1))
    # Exact dry-turf constants of the previous continuous surface in
    # World.shader and the common Smith GGX / Schlick in SimLight.cginc.
    a2=(1.-.151)**4+.000009
    rough=1+(a2-1)*nh*nh
    g=nl*np.sqrt(nv*nv*(1-a2)+a2)+nv*np.sqrt(nl*nl*(1-a2)+a2)
    fresnel=.026+.974*(1.-vh)**5
    raw=fresnel*(.5*a2*nl)/np.maximum(1.2e-7,rough*rough*g)
    light=np.minimum(32.,raw)*float(row['sunG'])
    rows=[]
    for i,sample in enumerate(samples):
        name=names[index[i]]
        grass=name.endswith('Runoff turf')
        expected='Race surface' if sample[0]=='road' else 'Runoff turf'
        assert name.endswith(expected),(sample,name)
        rows.append([*sample,name,*np.round([hit['tfar'][i],*n[i],nv[i],nl[i],nh[i],vh[i]],6),
                     round(float(fresnel[i]),5) if grass else '',
                     round(float(light[i]),5) if grass else ''])
    return n,rows


def write_normals(path,before,after):
    first,old=before
    second,new=after
    assert np.max(abs(first-second))<.001,'The same pixel fell on a different tangent plane.'
    with path.open('w',newline='') as target:
        w=csv.writer(target)
        w.writerow(['capture','group','x','y','source_mesh','range_m','nx','ny','nz',
                    'N_V','N_L','N_H','V_H','legacy_turf_F','legacy_turf_spec_G_unshadowed'])
        for label,rows in (('before',old),('after',new)):
            for row in rows:
                w.writerow([label,*row])


def compare(a,b,strict):
    assert a.keys()==b.keys()
    results=[]
    for key in sorted(a):
        old,old_rgb,p=a[key]
        new,new_rgb,q=b[key]
        overlap=p.keys()&q.keys()
        assert len(overlap)>300,key
        delta=np.array([p[j]-q[j] for j in overlap])
        rms=np.sqrt(np.mean(np.sum(delta[:,:2]**2,axis=1)))
        max_cosine_change=np.max(np.abs(delta[:,2]))
        row=[key,len(overlap),round(float(rms),4),round(float(max_cosine_change),5)]
        for stats,patch in ((old,old_rgb),(new,new_rgb)):
            row.extend([float(stats['elevation']),float(stats['sunG']),float(stats['filmEV'])])
            for area in regions:row.extend(patch[area].astype(int))
        r0=old_rgb['right'][1]-old_rgb['left'][1]
        r1=new_rgb['right'][1]-new_rgb['left'][1]
        row.extend((int(r0),int(r1)))
        results.append(row)
        print(key,'pair error',round(float(rms),3),'green right',int(old_rgb['right'][1]),int(new_rgb['right'][1]),
              'right - left',int(r0),int(r1))
        if strict:
            assert p.keys()==q.keys(),key
            assert rms<1. and max_cosine_change<.005,(key,rms,max_cosine_change)
            assert abs(float(old['filmEV'])-float(new['filmEV']))<.015,key
            assert abs(float(old['station'])-float(new['station']))<.1
            assert abs(float(old['elevation'])-float(new['elevation']))<.5
            if '-Morning-Dry-' in key:
                # Remove the dominant white stripe, keep the ground and its
                # naturally higher diffuse albedo than the track at its side.
                assert abs(r1)<30.,(key,r0,r1)
                assert new_rgb['right'][1]>new_rgb['road'][1]+15.,key
            if '-Wet-' in key:
                # Fully wet grass keeps the original highlight response.
                assert abs(r1-r0)<13.,(key,r0,r1)
                for side in ('left','right'):
                    assert np.max(abs(new_rgb[side]-old_rgb[side]))<13.,(key,side)
    return results


if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('before',type=Path)
    cli.add_argument('after',type=Path)
    cli.add_argument('--out',type=Path)
    cli.add_argument('--incidence',type=Path)
    cli.add_argument('--check',action='store_true')
    args=cli.parse_args()
    before=capture(args.before)
    after=capture(args.after)
    data=compare(before,after,args.check)
    if args.incidence:
        write_normals(args.incidence,incidence(before,args.before),incidence(after,args.after))
    if args.out:
        panel=['elevation','sun_G','exposure',*[k+'_'+c for k in regions for c in 'RGB']]
        columns=['frame','shared_marks','rms_px','max_cosine_change',*[mode+'_'+k for mode in ('before','after') for k in panel],
                 'green_contrast_before','green_contrast_after']
        with args.out.open('w',newline='') as stream:
            csv.writer(stream).writerows([columns,*data])
