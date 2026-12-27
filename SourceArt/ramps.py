"""Non-drivable feeder roads for the Tokyo viaduct.
The two ends of every span either join a continuous approach, terminate
on a parking deck, or descend to the city road network.
"""
import numpy as np
from scipy.interpolate import CubicSpline
from scipy.spatial import cKDTree

spans=[[576,9.81,138,0.36],[967,12.66,94,-0.412],[1691,12.04,144,0.372],[2111,10.36,156,-0.622],[3117,10.41,208,0.392],[3760,8.988,99,0.017],[4341,10.32,147,-0.027],[5471,10.923,117,0.626],[6062,10.574,145,-0.319]]

def approaches(p,t,r,e):
    endpoints={}
    for i,(s,h,n,k) in enumerate(spans):
        u=(r[s]+k*t[s])/np.hypot(1,k)
        for sign,label in [(-1,'L'),(1,'R')]:
            endpoints[str(i)+label]=(p[s]+u*sign*n*.5,u*sign,e[s]+h)
    # End label, horizontal guide points, start/end tangent lengths.
    paths=[
        ('0L','8L',[(1,-464),(-178,-371),(-341,-358),(-620,-393)]),
        ('0R','1R',[(419,-307),(455,-155),(367,-69)]),
        ('1L','5L',[(-193,60),(-367,230),(-413,468)]),
        ('2L','4L',[]),
        ('2R','3R',[(717,464),(838,538)]),
        ('4R','5R',[(-202,853),(-335,963),(-511,991)]),
        ('6R','7R',[(-1095,345),(-1039,194)]),
        ('8R',None,[(-1160,-483),(-1382,-621),(-1590,-671)]),
        ('7L',None,[(-885,-199),(-958,-262)]),
        ('6L',None,[(-836,641)]),
        ('3L',None,[])]
    bodies=[]
    for a,b,way in paths:
        orig,first,h=endpoints[a]
        if b:
            end,out,endH=endpoints[b]
            last=-out
        elif way:
            end=np.array(way.pop())
            last=end-(way[-1] if way else orig)
            last=last/np.linalg.norm(last)
            endH=-.85 if a=='8R' else h-4
        else:
            end=orig+6*first;last=first;endH=h
        points=np.array([orig,*way,end])
        meters=np.r_[0,np.cumsum(np.linalg.norm(np.diff(points,axis=0),axis=1))]
        curve=CubicSpline(meters,points,bc_type=((1,first),(1,last)))
        u=np.linspace(0,meters[-1],max(4,round(meters[-1]/4)+1))
        pts=curve(u);tng=curve(u,1)
        tng=tng/np.linalg.norm(tng,axis=1)[:,None]
        m=np.r_[0,np.cumsum(np.linalg.norm(np.diff(pts,axis=0),axis=1))]
        # 12 percent open-ended vertical curves at the joints.
        v=m/m[-1];q=.12
        smooth=np.where(v<q,.5*v**2/q,np.where(v>1-q,1-q-.5*(1-v)**2/q,v-q*.5))/(1-q)
        z=h+(endH-h)*smooth
        bodies.append((a,b,np.c_[pts,z],tng,b is None and a!='8R'))
    return bodies

