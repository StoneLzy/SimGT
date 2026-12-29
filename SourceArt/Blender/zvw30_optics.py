"""Optical inserts for the supplied ZVW30. Blender axes in metres.

The donor has a transparent outer fairing, two tiny circular emitter cards,
an inboard full-beam reflector, and a shared hybrid badge print. Keep their
seats, fairing, blue inserts and wiring. Fit the two low-beam cartridges in
the apertures and press the silver badge ribs out of the actual atlas.
"""
import numpy as np
from roadparts import islands

def refit(body):
    def strip(key,p,n,colour,wrap=True):
        rows,count=p.shape[:2]
        q=np.arange(rows*count).reshape(rows,count)
        t=np.stack([q[:-1],np.roll(q,-1,axis=1)[:-1],np.roll(q,-1,axis=1)[1:],q[1:]],axis=2)
        if not wrap:t=t[:,:-1]
        t=t[:,:,[0,1,2,0,2,3]].reshape((-1,3)).astype('i')
        p=p.reshape(-1,3).astype('f')
        n=n.reshape(-1,3).astype('f')
        n/=np.linalg.norm(n,axis=1,keepdims=True)
        a,b,c=p[t].transpose(1,0,2)
        outward=(np.cross(b-a,c-a)*n[t].sum(1)).sum(1)
        t[outward<0]=t[outward<0,::-1]
        t=t[abs(outward)>1.e-14]
        rgba=np.ones((len(p),4),'f')
        rgba[:,:3]=colour
        body['Shell',key].append((p,n,np.zeros((len(p),2),'f'),t,rgba))

    carrier=body['Shell','Position@Prius_1']
    p,n,uv,t,rgba=carrier.pop()
    group,lo,hi=islands(p,t)
    keep=np.ones(len(t),bool)
    full='Low@Prius_1'
    for i,(centre,span) in enumerate(zip((lo+hi)*.5,hi-lo)):
        if span[0]>.08:continue
        assert .048<span[0]<.056 and span[1]<.0025
        keep[group==i]=False
        angle=np.arange(24)*2*np.pi/24
        equator=np.stack([np.cos(angle),np.zeros_like(angle),np.sin(angle)],axis=1)
        axis=np.array([0.,1.,0.])
        radius=span[0]*.5
        def sweep(profile,material,colour):
            r,depth,lean=np.array(profile).T
            normal=np.radians(lean[:,None,None])
            pos=centre+equator*r[:,None,None]+axis*depth[:,None,None]
            norm=equator*np.sin(normal)+axis*np.cos(normal)
            strip(material,pos,norm,colour)
        # Polished meniscus, silver shoulder and a black separating bead.
        sweep([(0,.0095,0),(.38*radius,.0085,12),(.72*radius,.0056,24),(.909*radius,.003,34)],
              full,1)
        sweep([(.895*radius,.0028,-64),(.925*radius,.0042,-27),(.987*radius,.0045,17),
               (1.045*radius,.0034,57),(1.065*radius,-.0004,83)],'Cup',(.81,.84,.87))
    assert keep.sum()==24
    used,indices=np.unique(t[keep].flatten(),return_inverse=True)
    carrier.append((p[used],n[used],uv[used],indices.reshape((-1,3)).astype('i'),rgba[used]))

    # Retain each inboard reflector. A shield over its bulb prevents a
    # spurious fifth/sixth white light when the dipped circuit is on.
    for side in (-1,1):
        centre=np.array([side*.5592,1.9594,.7201])
        r,y,a=np.array([(.000,.0035,0),(.005,.003,15),(.009,.000,59),(.010,-.009,85)]).T
        a=np.radians(a[:,None,None])
        phi=np.arange(16)*(2*np.pi/16)
        tangent=np.stack((np.cos(phi),np.zeros_like(phi),np.sin(phi)),axis=1)
        axis=np.array([0.,1.,0.])
        strip('Cup',centre+tangent*r[:,None,None]+axis*y[:,None,None],
              tangent*np.sin(a)+axis*np.cos(a),(.56,.56,.54))
    # Each cutout was laid on a slightly skewed backing. Derive the two
    # tangents from its actual UVs, so the crests follow the original print.
    printed=body['Shell','Badges@Prius_0']
    p,n,uv,t,paint=printed.pop()
    keep=(np.abs(p[:,0])>=.085)|(np.abs(p[:,1])<=2.06)
    used,rows=np.unique(t[keep[t].all(axis=1)].ravel(),return_inverse=True)
    printed.append((p[used],n[used],uv[used],rows.reshape(-1,3).astype('i'),paint[used]))
    for end in (-1,1):
        mask=(abs(p[:,0])<.085)&(end*p[:,1]>2.06)
        assert mask.sum()>=4
        right,up,org=np.linalg.lstsq(np.column_stack((uv[mask]*512,np.ones(mask.sum()))),p[mask],rcond=None)[0]
        axis=n[mask].mean(axis=0)
        axis/=np.linalg.norm(axis)
        # Fit the *physical* oval too. The original four-corner card
        # casts a rectangular footprint in depth and shadow passes.
        count=40
        theta=np.arange(count)*2*np.pi/count
        ink=np.vstack(([159.5,295],np.c_[159.5+135.5*np.cos(theta),295+93*np.sin(theta)]))
        sheet=org+ink[:,:1]*right+ink[:,1:]*up
        fan=np.arange(count)
        face=np.c_[fan*0,1+fan,1+(fan+1)%count].astype('i')
        if np.dot(np.cross(right,up),axis)<0:face=face[:,::-1].copy()
        printed.append((sheet.astype('f'),np.tile(axis,(count+1,1)),(ink/512).astype('f'),face,
                        np.tile(paint[mask].mean(0),(count+1,1))))
        def oval(x,y,rx,ry,bx,by,dx,dy,z,count,stop=2*np.pi):
            a=np.linspace(0,stop,count,endpoint=stop!=2*np.pi)
            h=np.cos(a)[:,None];v=np.sin(a)[:,None]
            base=org+right*(x+rx*h)+up*(y+ry*v)
            inner=org+right*(x+dx+bx*h)+up*(y+dy+by*v)
            radial=right/np.linalg.norm(right)*h*ry + up/np.linalg.norm(up)*v*rx
            radial/=np.linalg.norm(radial,axis=1,keepdims=True)
            f=np.array([0,.18,.78,1.])[:,None,None]
            depth=np.array([.00038,.00151,.00188,.00039])[:,None,None]+z
            angle=np.radians([61.,19.,-8.,-54.])[:,None,None]
            pos=base+f*(inner-base)+depth*axis
            strip('Cup',pos,axis*np.cos(angle)+radial*np.sin(angle),(.83,.85,.87),stop==2*np.pi)
        oval(159.5,295,136,93,120,80,0,1,0,48)
        oval(159.5,248,101,43,89,29,0,-2,.00024,32,np.pi*1.03)
        oval(159.5,294,31,76,19,53,0,-3,.00063,36)
