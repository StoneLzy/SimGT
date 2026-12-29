"""Select fixed television lenses against the final .sgmesh triangles.

For each shot, fit a lens to BOTH edges of the road, the ideal line and the
centre. Guard mesh, masonry, embankments and even alpha-tested leaf cards
are treated as solid obstacles. Re-run after re-exporting a circuit. Runtime
cost is one indexed read per frame, independent of tree count.
"""
import struct,sys,math
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter1d
from circuitlight import chunks,sites,root,eifel_codes
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh

folder=root/'Assets/Resources/Courses'
# Handoff from the standing-start cranes to the main outside broadcast.
# The first and final road cameras meet exactly at this station, even on
# courses where the timing line is a long way from the grid.
handoff={'TC':62,'LS':95,'SZ':568,'FJ':571,'BH':98,'MN':612,'SP':300,'RB':299,'IM':434,'YM':345,'TK':322,'PI':350,'DY':250}
paceNotes={'YM':{13:4193,14:4389},'IM':{16:4900},'MN':{1:907,2:1073},"SZ":{3:1341,4:1567,5:1802,6:2080,17:5382,18:5527},"LS":{9:2546,10:2733},"FJ":{7:2270,8:2610}}
def norm(x):return np.linalg.norm(x,axis=-1)
def xyz(x,y,z):return np.stack(np.broadcast_arrays(x,y,z),axis=-1)
def make_scene(code):
    if code in eifel_codes:
        # The three layouts share one map, including their outfield.
        from eifellens import shared_scene
        return shared_scene(code)
    scene=rtcore_scene.EmbreeScene()
    tris=[]
    for label,kind,p,f in chunks(sites[code][0]):
        if kind in ['Mark','Ranges','CanopyAO','Water','LampGlass']:continue
        if label.startswith('Park • cabin '):continue
        tris.append(p[f])
    geometry=np.ascontiguousarray(np.concatenate(tris),dtype=np.float32)
    surface=TriangleMesh(scene,geometry)
    return scene,surface,geometry

class Director:
    def __init__(self,code,*,source=None,scene=None):
        self.code=code
        path=(source or folder)/(code+'.bytes')
        h=np.fromfile(path,'<i4',count=8)
        self.n,self.side,self.entry,self.exit=h[1:5]
        self.data=np.fromfile(path,'<f4',offset=32,count=int(self.n)*15).reshape(-1,15).astype(np.float64)
        self.branch=None
        if h[0]==0x33544753:
            self.start,num=np.fromfile(path,'<i4',count=2,offset=32+60*int(self.n))
            if num>0:
                self.branch=np.fromfile(path,'<f4',count=4*num,offset=40+60*int(self.n)).reshape(-1,4)
        self.scene,self.mesh,self.geometry=make_scene(code) if scene is None else scene
        self.angle=np.zeros((3,self.n,4),dtype='<f4')
        self.table=[]
        lateral=gaussian_filter1d(abs(self.data[:,14]),8,mode='wrap')
        v=np.minimum(78,np.sqrt(10.9/np.maximum(lateral,.00001)))
        for _ in range(3):
            for i in range(self.n):v[i]=min(v[i],math.sqrt(v[i-1]**2+6.37))
            for i in range(self.n-1,-1,-1):v[i]=min(v[i],math.sqrt(v[(i+1)%self.n]**2+19.8))
        self.speed=v
        self.total=0;self.blocked=0
    def node(self,s):
        s=np.asarray(s);i=np.floor(s).astype(int)
        w=(s-i)[...,None]
        return (1.-w)*self.data[i%self.n]+w*self.data[(i+1)%self.n]
    def lane(self,s):
        v=np.where(s>self.n/2,s-self.n,s)
        a=self.node(s)[:,11]
        if self.code=='TC':
            u=np.clip((v+104)/34,0.,1.);w=np.clip((111-v)/16,0.,1.)
            t=np.clip((v-31)/52,0.,1.)
            a=a+(12.91+.23*t*t*(3.-2.*t)-a)*(u*u*(3.-2.*u)*w*w*(3.-2.*w))
        return a
    def point(self,s,d,h):
        a=self.node(s)
        level=a[...,2]-a[...,7]*d
        if self.code=='DY':
            x=d+a[...,6]
            toe=np.clip(1+x/1.24,0,1)
            level+=a[...,7]*(np.minimum(x,0)+.62*(1-toe**2))
        elif self.code in ('NN','NE') and np.any(a[...,7]<-.134):
            # Match the lowered concrete shelf, including on the 24 h link.
            level+=self.carousel(a[...,7],np.asarray(d))
        return xyz(a[...,0]+a[...,4]*d,level+h,a[...,1]-a[...,3]*d)
    @staticmethod
    def carousel(bank,offset):
        if str(root/'SourceArt') not in sys.path:sys.path.insert(0,str(root/'SourceArt'))
        from eifel import carousel
        return carousel(bank,offset)
    def service(self,s,d,h):
        pos=self.point(s,d,h)
        if self.branch is None:return pos
        x=s-self.start
        use=(x>=0)&(x<=len(self.branch)-1)
        if np.any(use):
            j=np.minimum(x[use].astype(int),len(self.branch)-2)
            t=(x[use]-j)[:,None]
            p=(1-t)*self.branch[j]+t*self.branch[j+1]
            delta=self.branch[j+1,:2]-self.branch[j,:2]
            axis=delta/np.maximum(.001,norm(delta)[:,None])
            off=(d-self.lane(s))[use]
            pos[use]=xyz(p[:,0]+off*axis[:,1],p[:,2]+h-off*p[:,3],p[:,1]-off*axis[:,0])
        return pos
    def obstruct(self,eye,targets):
        delta=(targets[None,:,:]-eye[:,None,:]).reshape(-1,3).astype('f')
        dist=norm(delta)
        start=np.repeat(eye.astype('f'),len(targets),axis=0)
        direction=delta/np.maximum(dist,.001)[:,None]
        info=self.scene.run(start,direction,np.maximum(dist-.047,.005),output=1)
        return (info['primID']>=0).reshape(len(eye),-1)
    def targets(self,a,b,pit=False,detailed=False):
        if detailed:
            s=np.arange(a-.5,b+1.,.2 if pit else .5)
            h=[.205,.24,.46,.64,.72,1.07,1.32,1.39] if pit else [.205,.64,1.39]
            indices=[-1.,-.8832,-.59,-.4525,0,.4525,.59,.8832,1.,None]
        else:
            s=np.linspace(a-1.4,b+1.4,max(11,(b-a)//4))
            h=[.3,1.172]
            indices=[-1.,0.,1.,None]
        w=self.node(s)
        targets=[]
        for frac in indices:
            if pit:
                if frac is None:continue
                d=self.lane(s)+frac*1.37
            else:
                d=w[:,13] if frac is None else frac*(w[:,6]+.115)
            for y in h:
                points=self.point(s,d,y)
                if pit and self.branch is not None:
                    x=s-self.start
                    use=(x>=0)&(x<=len(self.branch)-1)
                    j=np.minimum(x[use].astype(int),len(self.branch)-2)
                    f=(x[use]-j)[:,None]
                    p=self.branch[j]*(1.-f)+self.branch[j+1]*f
                    delta=np.diff(self.branch[:,:2],axis=0)[j]
                    axis=delta/np.maximum(.01,norm(delta)[:,None])
                    offset=frac*1.37
                    points[use]=xyz(p[:,0]+offset*axis[:,1],p[:,2]+y-offset*p[:,3],p[:,1]-offset*axis[:,0])
                targets.append(points)
        return np.concatenate(targets)
    def select(self,a,b,pit=False,attempt=0):
        i=len(self.table)
        sa=np.arange(a,b)
        pace=np.median(self.speed[sa%self.n])
        kind=(0,2,1,0,3,1,0,2,0,4,1)[i%11] if not pit else i%3
        arc=(.651,-.076,1.096,.428,1.27)[kind]
        desire=(3.28,2.11,1.32,10.14,4.42)[kind]
        if pit:arc,desire=(.58,1.14,-.12)[kind],4.9
        # At the end of an approach, keep a few metres in reserve on
        # the side of the outside line. Never use a position in the road.
        start,stop=(-.37,1.35) if not pit else (-.19,1.21)
        s=np.rint(np.linspace(a+(b-a)*start,a+(b-a)*stop,23 if not attempt else 41))
        # The entries below see unusually fast broadside passes, often
        # from a multi-car line quite different from the ideal line.
        sweep=not pit and ((self.code=='FJ' and 2230<=a<=2350) or
                           (self.code,a) in (('FJ',4115),('SZ',1567),('LS',3376),('TC',1281)))
        if self.code=='TK' and not pit and attempt:
            # Narrow openings between the sign frames require more than
            # the regular lattice, especially on reverse curves.
            s=np.unique(np.r_[s,np.arange(a-24,b+25,2.)])
        if sweep:
            s=np.rint(np.linspace(a+(b-a)*start,a+(b-a)*stop,67))
        loc=self.node(s)
        alternatives=[]
        for sign in [-1,1]:
            wall=loc[:,9 if sign<0 else 10]
            lower=loc[:,6]
            if pit:
                offsets=[self.lane(s)+sign*d for d in [1.63,2.65,3.61,5.25]]
            else:
                offsets=[sign*np.maximum(lower+.712,d) for d in [
                         lower+2.9,wall-1.26,wall+1.7,wall+11.7,np.minimum(wall-2.43,lower+9.3),
                         np.minimum(wall-2.78,lower+18.),np.minimum(wall-2.2,lower+32)]]
            for d in offsets:
                if sweep:heights=[2.4,4.7,7.6,10.8,13.2,16.5,19.8,23.,28.,32.,36.7,41.2]
                else:heights=([1.16,1.81,2.91,4.31,6.21,8.35,11.72,16.7] if not attempt else [1.04,1.51,2.13,2.71,3.91,5.21,7.02,9.37,13.68,18.78,24.71,36.8])
                for h in heights:
                    pos=self.service(s,d,h) if pit else self.point(s,d,h)
                    if not pit:
                        excess=np.maximum(d-lower,0) if self.code=='DY' else d-np.clip(d,-lower,lower)
                        pos[:,1]+=loc[:,7]*excess
                    alternatives.append(np.column_stack([pos,s,np.full(len(s),sign),d,np.full(len(s),h)]))
        if self.code=='TK' and not pit:
            # Barrier and roof mounts on the elevated course. The lower
            # tunnel roof is 6.26 m. Keep the cameras above clear height
            # and cantilever the mount from the outside of a bend.
            for scale in [-.87,-.52,0.,.52,.87]:
                d=scale*loc[:,6]
                for h in (4.78,5.32,6.94,10.16,14.26):
                    alternatives.append(np.column_stack([self.point(s,d,h),s,np.full(len(s),np.sign(scale)),d,np.full(len(s),h)]))
        candidates=np.unique(np.concatenate(alternatives),axis=0)
        eye=candidates[:,:3]
        survey=np.linspace(a,b,29)
        anchor=self.service(survey,self.lane(survey),.67) if pit else self.point(survey,self.node(survey)[:,13],.67)
        relative=anchor[None,:,:]-eye[:,None,:]
        distance=norm(relative)
        delta=relative/np.maximum(.01,distance[:,:,None])
        swept=norm(np.diff(delta,axis=1)).max(1)*28/(b-a)
        rates=swept*(17 if pit else pace)
        if sweep:
            speed=self.speed[np.rint(survey).astype(int)%self.n]
            # Bound the angular rate of a car taking an outside line.
            # A close crane almost on top of the road can otherwise yaw
            # 150 degrees over the course of one high-speed overtake.
            horizontal=norm(relative[:,:,[0,2]])
            heightCost=norm(relative[:,:,1,None])
            offset=np.maximum(0,horizontal-3.2)
            factor=np.maximum(2.,np.sqrt(offset*offset+heightCost*heightCost))
            estimate=np.maximum(speed[None,:]/factor,.63*speed[None,:]/np.maximum(2.,offset)).max(1)
            rates=np.maximum(rates,estimate)
        s,side,width,h=candidates[:,3:].T
        span=(s-a)/(b-a)
        bias=abs(span-arc)
        score=bias*3.04+np.abs(np.log(h/desire))*.951
        score+=np.maximum(rates-1.51,0.)*(12.7 if sweep else 1.91)
        score+=np.maximum(distance.max(1)-172.,0.)*.0124
        score+=np.maximum(10.2-distance.min(1),0.)*.527
        if not pit:
            # Also keep the frame wide enough at the closest road edge,
            # not just on the ideal line. Otherwise a pass on the outside
            # can fill the screen with one door and clip both bumpers.
            w=self.node(survey)[:,6]
            for sign in [-1,1]:
                edge=self.point(survey,sign*w,.83)
                nearest=norm(edge[None,:,:]-eye[:,None,:]).min(1)
                score+=np.maximum(6.21-nearest,0.)*4.51
        score+=np.maximum(abs(delta[:,:,1]).max(1)-.723,0.)*4.12
        score+=np.maximum(distance.min(1)-33.,0.)*.024
        if len(self.table)>0:
            previous=self.table[-1]
            score+=(previous[5]==side)*.398
            score+=np.clip((31.-norm(eye-previous[7:10]))/6.,0,5)
        if not pit:
            score+=(side*np.sign(self.node((a+b)*.5)[5])>0)*.272
            across=self.node(s)
            onLane=(across[:,12]>.32)&(abs(width-self.lane(s))<3.31)
            score+=onLane*np.maximum(4.52-h,0)*4
        # Fast sparse occlusion reject, then a dense proof of the intended
        # sight lines including both sides of a car travelling along the edge.
        coarse=self.targets(a,b,pit)
        dense=self.targets(a,b,pit,True)
        best=None
        order=np.argsort(score)
        for offset in range(0,len(order),112):
            ids=order[offset:offset+112]
            blocked=self.obstruct(eye[ids],coarse).sum(1)
            valid=ids[blocked==0]
            k=blocked.argmin()
            if best is None or blocked[k]<best[0]:best=blocked[k],ids[k]
            for key in valid[:12]:
                count=self.obstruct(eye[key:key+1],dense).sum()
                if count==0:
                    self.assign(a,b,pit,candidates[key],kind,len(dense),0)
                    if not pit:
                        # Keep a second independently surveyed line of sight.
                        # At runtime the *whole* shot may move to this lens if
                        # another car would mask the subject for a while.
                        alt=np.abs(h-15.)*.125+np.maximum(9.6-h,0)*.27
                        alt+=np.maximum(rates-1.5,0.)*(12.4 if sweep else 1.39)+np.maximum(distance.max(1)-190.,0)*.013
                        alt+=np.maximum(distance.min(1)-54.,0)*.018
                        alt+=(side==side[key])*1.82+np.maximum(0,58-norm(eye-eye[key]))*.14
                        alt+=np.maximum(.074+delta[:,:,1],0.).max(1)*20.
                        alt+=np.maximum(abs(delta[:,:,1]).max(1)-.694,0.)*6.+np.maximum(9.-distance.min(1),0)*2.
                        alt+=score*.163
                        self.cover(a,b,eye,alt,coarse,dense)
                    return
        if pit and b-a>84 and attempt==0:
            mid=(a+b)//2
            self.select(a,mid,pit);self.select(mid,b,pit)
            return
        if not attempt:return self.select(a,b,pit,1)
        key=best[1]
        count=self.obstruct(eye[key:key+1],dense).sum()
        self.assign(a,b,pit,candidates[key],kind,len(dense),count)
    def cover(self,a,b,eye,alt,coarse,dense):
        order=np.argsort(alt)
        for offset in range(0,len(order),92):
            candidates=order[offset:offset+92]
            ok=candidates[~self.obstruct(eye[candidates],coarse).any(1)]
            for j in ok[:8]:
                if not self.obstruct(eye[j:j+1],dense).any():
                    self.angle[2,np.arange(a,b)%self.n]=[*eye[j],2.48]
                    self.total+=len(dense)
                    return
        self.angle[2,np.arange(a,b)%self.n]=self.angle[0,a%self.n]
    def assign(self,a,b,pit,key,kind,total,count):
        x,y,z,s,side,d,h=key
        self.total+=total;self.blocked+=count
        n=len(self.table)+1
        size=(2.142,2.034,1.913,2.956,2.239)[kind] if not pit else 2.469
        self.angle[int(pit),np.arange(a,b)%self.n]=[x,y,z,size]
        self.table.append([a,b,s,d,h,side,size,x,y,z])
        print('%s %c %2d  %5d→%5d  s %5d  d %+6.1f h %4.1f size %.2f  blocked %d/%d'%
              (self.code,'P' if pit else 'R',n,a,b,s,d,h,size,count,total),flush=True)
    def running(self,a,b):
        return np.sum(1/self.speed[np.arange(a,b)%self.n])
    def plan(self):
        if self.code in eifel_codes:
            from eifellens import cuts_for
            return cuts_for(self)
        start=handoff[self.code]
        seconds=np.r_[0,np.cumsum(1./np.roll(self.speed,-start))]
        # Target a complete braking / apex / exit sequence. Speed is
        # distance-dependent, even inside one section. Neither a fixed
        # camera count nor a fixed length gives this cadence.
        parts=round(seconds[-1]/7.31)
        weights=np.resize([.95,1.09,.94,1.13,.91,1.02],parts)
        targets=seconds[-1]*np.cumsum(weights)/weights.sum()
        return np.r_[start,start+np.searchsorted(seconds,targets[:-1]),start+self.n]
    def run(self):
        if self.code in eifel_codes:
            from eifellens import generate
            generate(self,folder,main_only=True)
            return
        cuts=self.plan()
        fixes=paceNotes.get(self.code,{})
        cuts=[fixes.get(i,v) for i,v in enumerate(cuts)]
        if self.code=='DY':cuts=[250,577,889,1197,1518,1917,2271,2542,2867,3161,3446,3730,3972,4273]
        if self.code=='TK':cuts=[322,491,697,999,1289,1726,2038,2223,2396,2621,2774,2916,3118,3284,3468,3787,3987,4185,4332,4511,4742,4945,5162,5342,5507,5647,5878,6041,6291,6485,6665,7106]
        print(self.code,'cuts',list(map(int,cuts)),flush=True)
        for j,k in zip(cuts,cuts[1:]):
            self.select(j,k)
        length=[self.running(a,b) for a,b,*_ in self.table]
        print(self.code,'seconds',np.round(length,2),flush=True)
        # Service access has its own high cameras above the fast lane.
        lo,hi=self.entry,self.exit
        steps=np.rint(np.linspace(lo,hi,round((hi-lo)/102.)+1)).astype(int)
        if self.code=='YM':steps=[lo,-179,-83,41,151,254,331,392,428,459,513,616,729,807,hi]
        for j,k in zip(steps,steps[1:]):self.select(j,k,True)
        print('%s %d cameras, %d/%d blocked rays'%(self.code,len(self.table),self.blocked,self.total),flush=True)
        assert np.min(self.angle[0,:,3])>1.
        if self.blocked:
            raise ValueError(self.code+' contains obstructed sight lines')
        self.angle.tofile(folder/(self.code+'TV.bytes'))
if __name__=='__main__':
    for code in sys.argv[1:] or sites:Director(code).run()
