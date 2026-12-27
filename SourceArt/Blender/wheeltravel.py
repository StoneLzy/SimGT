"""Move existing fender vertices to give the calibrated slicks bump travel.
Input coordinates in Blender metres. All four wheels, wings, interior and all
wheel cutout boundaries keep the original topology and material mapping.
"""
import numpy as np
# Front and rear crown allowances. The low roofpods on the supplied R18
# were 52 and 57 mm below the tyre surface even at nominal ride.
pod={'LeMans':(.132,.138),'Hybrid':(.026,.054),'LMP':(.041,.056),
     'LMS':(.054,.034),'EcoGT':(.038,.006)}
def clear(name,dimensions,p,n):
    if name not in pod:return
    def smooth(v):
        v=np.clip(v,0,1)
        return v*v*(3-2*v)
    L,W,H,wb,tf,tr,rf,rr,wf,wr=dimensions
    def lift(x,y,z):
        front=y>0
        delta=np.abs(np.abs(y)-.5*wb)
        height=np.where(front,pod[name][0],pod[name][1])
        # Smooth C1 join to the inner sill, nose and leading edge of the
        # sidepod. Protect the floor datum and the mirrors above the fenders.
        return height*smooth((np.abs(x)-.413)/.205)*smooth((z-.28)/.333)*smooth((1.0-z)/.235)*smooth((.73-delta)/.538)
    x,y,z=p.T
    h=lift(x,y,z)
    if not np.any(h):return
    # Transform custom shading normals by the inverse transposed Jacobian
    # rather than smoothing over the model's paint and carbon seams.
    e=.00062
    dx=(lift(x+e,y,z)-lift(x-e,y,z))/(2*e)
    dy=(lift(x,y+e,z)-lift(x,y-e,z))/(2*e)
    dz=(lift(x,y,z+e)-lift(x,y,z-e))/(2*e)
    n[:,2]/=np.maximum(.001,1+dz)
    n[:,0]-=dx*n[:,2];n[:,1]-=dy*n[:,2]
    n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-5)
    p[:,2]+=h
