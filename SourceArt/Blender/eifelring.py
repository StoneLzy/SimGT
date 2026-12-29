"""One Blender survey, three continuous racing surfaces, no runtime terrain queries.
Run .work/py SourceArt/Blender/eifelring.py from the project root.
"""
from circuits import *
from eifel import dem, carousel, smooth, unit, diff
from eifel_paddock import paddock, lamps
from scipy.ndimage import minimum_filter1d,maximum_filter1d
from collections import defaultdict
import json, time

def sections(flags):
    a=np.flatnonzero(np.diff(np.r_[False,flags,False].astype('i')))
    return a.reshape(-1,2)

def inspect_count(label):
    print(label,len(bpy.data.objects),'objects',sum(len(m.vertices) for m in bpy.data.meshes),'vertices',flush=True)

def surface(c,s,off,h=0):
    """Project an array of lateral samples onto the actual wheel surface."""
    i=np.asarray(s)%c.n
    off=np.broadcast_to(np.asarray(off),i.shape)
    xz=c.p[i]+c.r[i]*off[:,None]
    bank=c.bank[i]
    return np.c_[xz,c.e[i]+h-bank*off+carousel(bank,off)]

class Eifel(Weekend):
    mask=7
    def part(self,name,surface='World',group='Facilities'):
        m=super().part(name,surface,group)
        if self.mask!=7:m.name='@'+str(self.mask)+' '+m.name
        return m
    def ground(self,pts):return dem(pts)
    def blocks(self,span=196,rails=False):
        # 1 North only, 2 GP only, 4 Endurance. Retain the adjacent
        # inactive loop in sight across the T13 junctions. Common rails
        # carry no prefix. The shader reads per-layout station UVs.
        code=self.code
        cuts={'NN':[(0,288),(20310,self.n)],'NG':[(0,87),(565,1508),(4314,self.n)],
            'NE':[(0,87),(563,981),(3779,4542),(24543,self.n)]}[code]
        marks={0,self.n}
        for a,b in cuts:marks.update((a,b))
        marks=sorted(marks)
        for a,b in zip(marks,marks[1:]):
            special=any(lo<=a<hi for lo,hi in cuts)
            if rails and not special and code=='NE':continue
            self.mask=4 if code=='NE' else (3 if not rails or special else 7)
            for x in range(a,b,span):yield x,min(x+span,b)
        self.mask=7
    def pavement(self):
        for a,b in self.blocks():
            road=self.part('Race surface','Asphalt','Course')
            paint=self.part('Thermoplastic','Mark','Course')
            concrete=self.part('Concrete banking','Kerb','Course')
            s=np.arange(a,b+1);ii=s%self.n
            w=self.w[ii]; base=self.line[ii]
            bowl=np.min(self.bank[ii])<-.131
            offsets=[-w,w] if not bowl else [w*d for d in (-1,-.87,-.74,-.62,-.48,-.36,-.22,-.12,0,.2,1)]
            def ribbon(m,ss,offsets,height,col):
                vs=np.stack([surface(self,ss,x,height)for x in offsets],axis=1)
                m.grid(vs,col,lambda j,k:(offsets[k][j]-self.line[ss[j]%self.n],ss[j]),hint=Z)
            ribbon(road,s,offsets,0,0xffffff)
            if bowl:
                # Split concrete into individual precast slabs with dark
                # seams and alternating batches, including the high edge.
                for j in range(0,len(s)-1,3):
                    q=s[j:min(len(s),j+4)]
                    t=q%self.n
                    mid=t[len(t)//2]
                    # Only the two Karussells are concrete. Similar banking
                    # at Hatzenbach and the downhill bends is still asphalt.
                    if self.bank[mid]>-.129 or mid<(15900 if self.code=='NE' else 11900):continue
                    start=np.maximum(-4.35,-self.w[t]+.28)
                    offs=[start+(1.14-start)*(k/8) for k in range(9)]
                    ribbon(concrete,q,offs,.017,[0xb9b4a9,0xa5a29c,0xaaa9a4,0xb6b6af,0xc1bcb3][(a+j)%5])
                    # A flat stripe between the two extremities bridges the
                    # bowl. Follow the same nine crossfall samples instead.
                    seam=np.array([q[0],q[0]+.042])
                    xo=np.stack(offs,axis=1)[:2].copy()
                    xo[1]=xo[0]+.042*(xo[1]-xo[0])
                    vs=self.pos(seam[:,None]+np.zeros_like(xo),xo,.024)
                    paint.grid(vs,0x50504e,lambda row,k:(xo[row,k]-self.line[t[0]],seam[row]),hint=Z)
            for sign in (-1,1):
                centre=(w-.154)*sign
                ribbon(paint,s,[centre-.078,centre+.078],.015,0xedece5)
            for m in (road,paint,concrete):m.bake()
        self.mask=3 if self.code!='NE' else 4
        self.grids()
        self.pitLane()
        self.mask=7
    def margins(self):
        # At the verges use identical offsets and threshold to the contact solver.
        for a,b in self.blocks(178,True):
            turf=self.part('Runoff turf','Field','Course')
            gravel=self.part('Gravel trap','Gravel','Course')
            hard=self.part('Escape lanes','Paddock','Course')
            curb=self.part('Sawtooth kerbs','Kerb','Course')
            s=np.arange(a,b+1);i=s%self.n
            w=self.w[i]
            for sign in (-1,1):
                edge=(self.left if sign<0 else self.right)[i]
                v=self.verges[i,int(sign>0)]
                pit=(self.pit[i]>.03)&(sign>0)
                raised=np.array([self.curbs(int(j),sign) for j in i[:-1]])&(~pit[:-1])&(edge[:-1]-w[:-1]>1.25)
                def lay(m,x,y,start,end,z0=-.007,z1=-.02,col=0xf1f1ed):
                    j=s[start:end+1]
                    if len(j)<2:return
                    vs=np.stack([surface(self,j,sign*x[start:end+1],z0),surface(self,j,sign*y[start:end+1],z1)],axis=1)
                    m.grid(vs,col,lambda k,h:((x if h==0 else y)[k+start]*sign-self.line[j[k]%self.n],j[k]),flip=sign<0)
                x=w
                hardscape=pit[:-1]|(v[:-1]<0)
                bed=(v[:-1]<100)&(~hardscape)
                width=edge+.44
                for lo,hi in sections(hardscape):lay(hard,x,width,lo,hi,-.008,-.018,0xf6f6f5)
                y=np.where(v<100,np.minimum(width,x+np.maximum(1.15,v)),width)
                # Break both materials at the same station when a trap starts.
                for lo,hi in sections(~hardscape):
                    y[lo]=max(y[lo],w[lo]+.22);y[hi]=max(y[hi],w[hi]+.22)
                    lay(turf,x,y,lo,hi)
                for lo,hi in sections(bed):
                    u=y.copy();u[hi]=min(u[hi],width[hi]-.08)
                    lay(gravel,u,width,lo,hi,-.021,-.027,0xfaf8f7)
                for lo,hi in sections(raised):
                    for j in range(lo,hi,2):
                        k=min(j+2,hi)
                        color=0xdb352c if (j-lo)//2%2==0 else 0xf7f2e6
                        for x0,x1,z0,z1 in ((0,.17,.002,.045),(.17,.99,.045,.051),(.99,1.13,.051,.002)):
                            lay(curb,w+x0,w+x1,j,k,z0,z1,color)
            for m in (turf,gravel,hard,curb):m.bake()
    def railing(self):
        # Layered steel, catch fence and independent concrete in the pits.
        for a,b in self.blocks(163,True):
            metal=self.part('Corrugated barrier','Safety','Course')
            posts=self.part('Steel upright','World','Course')
            concrete=self.part('Safety wall','Concrete','Course')
            net=self.part('Catch wires','Mesh','Course')
            stripes=self.part('Painted protection','World','Course')
            for sign in (-1,1):
                edge=self.left if sign<0 else self.right
                ss=np.arange(a,b)
                mask=np.array([not self.gap(int(x),sign) for x in ss])
                pit=(sign==1)&(self.pit[ss]>2)
                isgp=(self.code=='NG')|((self.code=='NE')&((ss<4330)|(ss>self.n-292)))
                cement=mask&(pit|(isgp&((ss<430)|(ss>self.n-220))))
                def strip(m,u,side,d,h,color,tex=False):
                    p=surface(self,u,edge[u%self.n]*sign)
                    z=np.c_[self.r[u%self.n]*sign,np.zeros(len(u))]
                    row=np.stack([p+z*x+np.array([0,0,y]) for x,y in zip(d,h)],axis=1)
                    m.grid(row,lambda j,i:color[i],lambda j,i:(u[j]/2.34,h[i]/2.34)if tex else (u[j]*.2,h[i]),flip=sign<0)
                for lo,hi in sections(mask&~cement):
                    u=np.unique(np.r_[np.arange(a+lo,a+hi,2),a+hi])
                    strip(metal,u,sign,[.06,0,.083,.006,.092,.005,.065,.16],[.058,.235,.317,.46,.555,.717,.79,.805],
                          [0x4e565c,0xb7bdc0,0x666d74,0xa3adb3,0x646d72,0xc1c5c7,0x899399,0xc5c8c9])
                for lo,hi in sections(cement):
                    u=np.arange(a+lo,a+hi+1)
                    strip(concrete,u,sign,[.036,0,.046,.33,.38],[-.29,.12,1.02,1.02,-.22],
                          [0x898981,0xb7b5ac,0xd9d8cf,0xd8d6ce,0xa8a7a1])
                for lo,hi in sections(mask&~pit):
                    u=np.unique(np.r_[np.arange(a+lo,a+hi,3),a+hi])
                    height=3.41 if isgp[lo] else 2.92
                    strip(net,u,sign,[.25,.25,-.22],[.49,height-.52,height],[0x838683,0x8b8c88,0xabaeac],True)
                    for j in range(a+lo+(-(a+lo))%6,a+hi,6):
                        x=j%self.n
                        u,v=vec((*self.r[x],0)),vec((*self.t[x],0))
                        p=self.point(x,sign*(edge[x]+.26))
                        posts.box(p+Z*(height*.5-.36),(.079,.09,height-.17),0x6e777c,(u,v,Z),.16)
                        posts.beam(p+Z*(height-.55),p-u*sign*.48+Z*height,.068,.074,0x7f878b)
                # outside of the service corridor, open in front of the garages
                if sign>0:
                    q=self.signed(ss)
                    lengthwise=(q<self.box-145)|(q>self.box+151)
                    for lo,hi in sections(pit&lengthwise):
                        u=np.arange(a+lo,a+hi+1)
                        p=surface(self,u,np.maximum(self.right[u%self.n]+1.54,self.pit[u%self.n]+4.12))
                        concrete.grid([[x+[0.,0.,-.22],x+[0.,0.,.81]] for x in p],0xb3afa7,flip=False)
            for m in (metal,posts,concrete,net,stripes):m.bake()

def share_edges(cs):
    # Every junction ends at *exactly* the same three-dimensional ring as
    # the adjacent permanent barrier. One metre differences in UV spacing
    # along the endurance route otherwise leave an opening at the wire.
    north,gp,e=cs
    for src,start,end in ((gp,87,87),(gp,565,563),(gp,1508,981),
                          (gp,4314,3779),(north,288,4542),(north,20310,24543)):
        assert np.linalg.norm(e.p[end]-src.p[start])<.6
        for field in ('p','r','t','e','w','bank','left','right','verges','pit'):
            getattr(e,field)[end]=getattr(src,field)[start]

def roads(cs):
    for c in cs:
        print('Building',c.code,flush=True)
        c.pavement()
        if c.code=='NE':share_edges(cs)
        c.margins();c.railing()
        inspect_count(c.code)
    paddock(cs[1]);lamps(cs[1],cs[0])
    inspect_count('Grand prix')

def run():
    cs=[Eifel(code)for code in ('NN','NG','NE')]
    reset()
    roads(cs)
    save('Eifel',(*cs[1].p[30],cs[1].e[30]+1),280)
if __name__=='__main__':run()
