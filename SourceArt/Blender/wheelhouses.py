"""Adapt an existing CC BY floorpan and four formed wheel wells in Blender.
The source is the Honda e by Xlay3D, credited in Docs/Sources.md.
The exterior models, brake assemblies and road wheels are never modified.
Run .work/py SourceArt/Blender/wheelhouses.py from the project root.
"""
from geometry import *
from production import settings,make_mesh,CRED,normalized
sys.path[:0]=[str(ROOT/'SourceArt'/d) for d in ['Vehicles','.']]
import detail,json
from Registry import cars
dimensions={**{k:q[0] for k,q in settings.items()},**{k:c.metres for k,c in cars.items()}}
prototypes={'LeMans','Hybrid','LMP','LMS','GT1','EcoGT'}
def floor_height(parts,wb):
    base=[]
    for label,key,pivot,verts,indices in parts:
        if label.startswith((b'OEM',b'Blade',b'Splitter',b'Steering',b'Spoiler')):continue
        v=verts['p']+pivot
        y=v[np.abs(v[:,2])<.28*wb,1]
        if len(y):base.append(float(np.min(y)))
    return float(np.clip(min(base)-.012,.074,.152))
def source():
    for obj,k,p,v,ix in detail.load('City'):
        if obj==b'Shell Bottom':
            return v['p'][:,[0,2,1]].copy(),v['uv'],ix.reshape(-1,3)[:,[0,2,1]],v['rgba']/255.
    raise RuntimeError('Original Honda e floor pan not available')
def fit(name,src):
    L,W,H,wb,tf,tr,rf,rr,wf,wr=dimensions[name]
    parts=list(detail.load(name))
    zbase=floor_height(parts,wb)
    orig,uv,ix,colors=src
    p=orig.copy()
    # Both axles have their own wheel stroke, tyre cross section and track.
    # Keep a swept volume in the front wells for 36 degrees of steering lock.
    for front in [True,False]:
        sel=orig[:,1]>=0 if front else orig[:,1]<0
        x,y,z=orig[sel].T
        side=np.where(x<0,-1,1)
        zsign=1 if front else -1
        t,r,w=(tf,rf,wf) if front else (tr,rr,wr)
        inner=.5*t-(max(.5*w+.044,.574*r+.41*w+.016) if front else .5*w+.064)
        lip=min(W*.464,.5*t+.172*w)
        if name in prototypes:lip=min(lip,W*.447)
        if name in {'Bug','Cooper','Kenmeri','FordGT','Elise'}:lip=min(lip,W*.44)
        # The taller EV donor has a higher sill. Place the tray under the
        # target sill, retaining an open path to the ground below the car.
        crown=2*r+(.043 if name in prototypes else .063)
        z_src=(.203,.324,.433,.747) if front else (.203,.324,.433,.727)
        if not front:
            # The donor has a raised rear diffuser. Keep its taper aft of
            # the back wall instead of leaving the rear hub at cabin height.
            lower=np.clip((np.abs(y)-.856)/.755,0,1)*.072
            z=z-lower*np.clip((.445-z)/.17,0,1)
        up=np.interp(z,z_src,[zbase,r,r+.087,crown])
        fore=y*zsign
        corridor=np.abs(x)
        shift=np.interp(corridor,[0,.276,.6168,.64,.865],[0,inner*.45,inner,inner+.027,lip])
        # Avoid intersections with both the front bumper and a short rear
        # overhang. Retain the curvature and seams of the original mesh.
        travel=r+.057
        run=np.interp(fore,[0,.81,.842,1.263,1.684,1.714,1.904],
            [0,wb*.5-travel-.025,wb*.5-travel,wb*.5,wb*.5+travel,wb*.5+travel+.016,wb*.5+travel+.106])
        # A road-car bathtub would span the open aero channels between the
        # cockpit and the front pods. Keep a thin inboard shield and floor,
        # below the sloped tops of those pods, on low prototypes. The shell
        # already provides the outer fender on these cars.
        if name in ('LeMans','Hybrid','LMP','GT1'):
            inset={'LeMans':(.562,.590),'Hybrid':(.594,.581),
                   'LMP':(.571,.571),'GT1':(.586,.588)}[name][int(not front)]
            cap={'LeMans':(.603,.604),'Hybrid':(.590,.635),
                 'LMP':(.625,.652),'GT1':(.59,.636)}[name][int(not front)]
            shift=np.interp(corridor,[0,.276,.6168,.64,.865],[0,inset*.48,inset,inset+.016,inset+.031])
            arc=np.clip((np.abs(run-wb*.5)-.176)/.221,0,1)
            up=zbase+(up-zbase)*(cap-.114*arc-zbase)/(crown-zbase)
            up=np.minimum(up,.142+np.clip((shift-inset+.06)*9.5,0,1))
        elif name in ('LMS','EcoGT'):
            cap=(.65 if front else .676) if name=='LMS' else (.64 if front else .710)
            up=zbase+(up-zbase)*(cap-zbase)/(crown-zbase)
        p[sel]=np.column_stack([side*shift,zsign*run,up])
    # Keep panel normals after the non-uniform axle remap. Black is never
    # painted over spokes: this is the *inside* of a full 3D housing.
    corners=p[ix];cross=np.cross(corners[:,1]-corners[:,0],corners[:,2]-corners[:,0])
    n=np.zeros_like(p)
    for j in range(3):np.add.at(n,ix[:,j],cross)
    n=normalized(n)
    tint=colors.copy()
    tint[:,:3]=np.clip(tint[:,:3]*1.25,.035,.17)
    return p,n,uv,ix,tint
if __name__=='__main__':
    reset()
    src=source()
    for name in dimensions:
        if not (DEST/(name+'.sgmesh')).exists():continue
        obj=make_mesh(name,'Bottom',[fit(name,src)],(0,0,0),'Liners')
        obj.hide_set(name!='R34')
    bpy.context.scene['notes']='One fitted wheelhouse assembly per car. Toggle visibility to isolate a model.'
    bpy.data.texts.new('CREDITS').write(json.dumps(CRED['City'],indent=2)+'\nCC BY 4.0. Re-rigged, scaled and refit floorpan and four wheelhouses. No body surfaces or rim geometry replaced.')
    save('Wheelhouses',(0,0,.38),5.3)
