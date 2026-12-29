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
prototypes={'LeMans','Hybrid','LMP','LMS','GT1','EcoGT','MustangGT3','M4GT3','MaseratiGT3'}
prototypes.update(('Mazda787B','Ferrari499P','Porsche963','AMGGT3','SupraGT300','CorvetteGT3','FerrariGT3'))
def floor_height(parts,wb):
    base=[]
    for label,key,pivot,verts,indices in parts:
        if label.startswith((b'OEM',b'Blade',b'Splitter',b'Steering',b'Spoiler')):continue
        v=verts['p']+pivot
        y=v[np.abs(v[:,2])<.28*wb,1]
        if len(y):base.append(float(np.min(y)))
    return float(np.clip(min(base)-.012,.074,.152))
def rear_return(parts,wb,r,width,base):
    # The donor floor ends in a low vertical wall. At a shallow angle
    # through backlit spray, that wall can silhouette a second mud flap
    # inboard of the car's own one. Survey the original lower quarter,
    # away from the wheels, pipes, central diffuser and detachable kits.
    sample=[]
    for label,key,pivot,verts,indices in parts:
        if not label.startswith(b'Shell'):continue
        if key.split(b'@',1)[0] in (b'Bottom',b'Interior',b'Exhaust',b'Hand'):continue
        x,h,z=(verts['p']+pivot).T
        back=-z-.5*wb
        pick=(back>.96*r)&(back<1.68*r)&(abs(x)>.30*width)&(abs(x)<.52*width)&(h<.48)
        if pick.any():sample.append(h[pick])
    if not sample:return 0.
    # Keep the rear tray below the hub. An isolated vertical trim tab
    # must not set the height for the entire width of the undertray.
    lip=np.percentile(np.concatenate(sample),18)
    return float(np.clip(min(lip+.006,.875*r)-base,0,.115))
def source():
    for obj,k,p,v,ix in detail.load('City'):
        if obj==b'Shell Bottom':
            return v['p'][:,[0,2,1]].copy(),v['uv'],ix.reshape(-1,3)[:,[0,2,1]],v['rgba']/255.
    raise RuntimeError('Original Honda e floor pan not available')
def fit(name,src):
    L,W,H,wb,tf,tr,rf,rr,wf,wr=dimensions[name]
    parts=list(detail.load(name))
    zbase=floor_height(parts,wb)
    rise=0.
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
        # Fit the outer return under the actual panel, including the oblique
        # sightline across the lamp/wing seam. Keep the inner tyre wall, floor,
        # longitudinal arch and steering sweep unchanged. These two quarters
        # turn inward sharply despite their relatively wide track.
        if front and name=='LC500':lip-=.048
        if not front and name=='M3Comp':lip-=.035
        # The taller EV donor has a higher sill. Place the tray under the
        # target sill, retaining an open path to the ground below the car.
        crown=2*r+(.043 if name in prototypes else .063)
        if name=='Evo9Wide':
            # The top of the vented front arch slopes down towards the lip.
            # Keep the return under the steel through the full arch.
            crown=.632 if front else .643
            lip=min(lip,.761 if front else .872)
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
        elif not front and name not in prototypes:
            # A shallow upsweep under the rear seat and behind the axle.
            # Retain the actual outer fender, factory splash guards,
            # liner crowns and brake clearance. Never hide the whole pan.
            rise=rear_return(parts,wb,r,W,zbase)
            u=np.clip(((run-.5*wb)/r+1.81)/2.02,0.,1.)
            up+=rise*(u*u*(3-2*u))*np.clip((crown-up)/(crown-zbase),0.,1.)
        p[sel]=np.column_stack([side*shift,zsign*run,up])
    if rise>.0001:
        # Fold the inner wall back down immediately behind each rear
        # wheel. Lifting the entire tray without this return can uncover
        # daylight through the spokes at low viewing angles. Stay 30 mm
        # inboard of the unmodified tyre, taper at both ends and tuck
        # the top row under the existing wheelhouse, not the bumper.
        a=np.linspace(-1.,1.,9)
        side=.5*(tr-wr)-.030
        # Run the lower trailing lip under the tyre instead of ending
        # in a second, vertical splash guard. Sweep the upper rows
        # back into the stock liner. A few deep or open-spoke wheels
        # need a longer return to cover the view through the barrel.
        span={'Abarth':.725,'E36':.765,'Golf':.70,'Swift':.665,'Supra':.765,
              'Altezza':.69,'GRYaris':.69}.get(name,.62)
        run=-wb*.5+np.where(a<0.,span,.90)*rr*a
        top=-wb*.5+np.where(a<0.,.81,.90)*rr*a
        low=zbase+np.where(a<0.,.016,.020)*a**4
        high=zbase+rise+.015
        n=len(a)
        for sign in (-1,1):
            offset=len(p)
            vertices=[]
            for x,h,path in ((side,low,run),(side,high,top),(side-.054,high+.017,top)):
                vertices.extend(zip(np.full(n,sign*x),path,np.broadcast_to(h,(n,))))
            tri=np.array([(i,i+1,i+n) for j in (0,n) for i in range(j,j+n-1)]+
                         [(i+1,i+n+1,i+n) for j in (0,n) for i in range(j,j+n-1)],dtype=ix.dtype)
            p=np.vstack((p,vertices))
            ix=np.vstack((ix,offset+(tri if sign>0 else tri[:,::-1])))
            uv=np.vstack((uv,np.column_stack((np.tile(.5+.5*a,3),np.repeat((0,.8,1.),n)))))
            colors=np.vstack((colors,np.tile((.067,.064,.062,1.),(3*n,1))))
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
