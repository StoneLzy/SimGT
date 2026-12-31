"""Build exact original measured plate carriers. The coordinates are read
from RoadCar.PlateSites, not estimated from bounding boxes or repeated by hand.
Same folded edge, backing, hanger geometry and UV layout as BuildPanel.
"""
from pathlib import Path
import math,re
import numpy as np
SOURCE=Path(__file__).resolve().parents[2]/'Assets/Scripts/View/NumberPlates.cs'

def mounts():
    result={}
    for line in SOURCE.read_text().splitlines():
        m=re.match(r'\s*"([A-Za-z0-9]+)"=>new Sites\((.*)\),',line)
        if not m:continue
        cells=[]
        for args in re.findall(r'new Mount\(([^)]+)\)',m[2]):
            vals=[0.,0.,0.,0.,0.,0.,0.,0.,18.,0.]
            keys=['height','width','face','z','slope','lateral','ledge','outerLedge','depth','yaw']
            for i,token in enumerate(args.split(',')):
                k,sep,v=token.strip().partition(':')
                vals[keys.index(k) if sep else i]=float((v if sep else k).strip().removesuffix('f'))
            cells.append(vals)
        if len(cells) not in (1,2):raise ValueError(line)
        result[m[1]]=cells
    return result

def carrier(places):
    def normal(v):return v/np.linalg.norm(v)
    sites=[]
    for height,width,face,z,slope,lateral,ledge,outer,depth,yaw in places:
        sign=1 if z>0 else -1;yaw=math.radians(yaw);cs,sn=math.cos(yaw),math.sin(yaw)
        rot=np.array([[cs,0,sn],[0,1,0],[-sn,0,cs]])
        right=rot@np.array([-sign,0,0]);up=rot@normal(np.array([0,1,sign*slope]));n=rot@normal(np.array([0,-slope,sign]));center=np.array([lateral,height,z])*.001
        sites.append((center,right,up,n,width*.001,face*.001/up[1],depth*.001,ledge*.001,(outer or ledge)*.001))
    rear=sites[0][4]/sites[0][5];front=sites[1][4]/sites[1][5] if len(sites)==2 else 0
    separate=front>0 and (abs(front-rear)>.22 or (front<2.86)!=(rear<2.86))
    verts=[];faces=[];white=(255,255,255,255);trim=(48,51,56,255);edge=(98,100,100,255);black=(.016,.016)
    for center,right,up,n,width,face,depth,ledge,outer in sites:
        w,h=width*.5,face*.5;r=min(.008,h*.125);flange=min(.0039,h*.102);bevel=.0026;lip=.007;inset=min(.008,face*.075);stride=6
        def put(p,nn,c,st):
            x,y=st
            if separate:y=(.0053+(.9947-.0053)*y+int(center[2]>0))*.5
            i=len(verts);verts.append((p,nn,c,(x,y)));return i
        def tri(a,b,c):faces.append((a,b,c))
        start=put(center,n,white,(.5,.5))
        for j in range(16):
            sector=j//4;t=(sector+(j%4)/3)*.5*math.pi;dx,dy=math.cos(t),math.sin(t)
            sx=1 if sector in (0,3) else -1;sy=1 if sector<2 else -1;x=sx*(w-r)+dx*r;y=sy*(h-r)+dy*r
            p=center+right*x+up*y;out=right*dx+up*dy;i=put(p,n,white,(.5+.5*x/w,.5+.5*y/h))
            inside=p+out*flange-n*bevel;mount=p-(right*sx+up*sy)*inset-n*bevel
            put(p,n,edge,black);put(inside,normal(out+n),trim,black);put(inside-n*lip,out,trim,black)
            put(mount-n*lip,normal(out-n),trim,black);put(mount-n*depth,out,trim,black)
            nxt=start+1+stride*((j+1)%16);tri(start,nxt,i)
            for k in range(1,stride-1):tri(i+k,nxt+k,i+k+1);tri(i+k+1,nxt+k,nxt+k+1)
        back=put(center-n*(depth+bevel),-n,trim,black)
        for j in range(16):
            rim=put(verts[start+stride*(j+1)][0],-n,trim,black);tri(back,rim,back+1+(j+1)%16)
        if ledge>0:
            for j in range(2):
                half=np.clip(w*.080,.007,.014);bottom=center+np.array([(-1 if j==0 else 1)*w*.56,0,0])+up*(h-.010)-n*.010
                top=bottom.copy();top[1]=(ledge,outer)[j]
                for nn,width,off in [(np.array([0,0,1]),half,.003),(np.array([0,0,-1]),half,.003),(np.array([-1,0,0]),.003,half),(np.array([1,0,0]),.003,half)]:
                    across=np.cross([0,1,0],nn)*width;i=put(bottom+nn*off-across,nn,trim,black);put(bottom+nn*off+across,nn,trim,black);put(top+nn*off+across,nn,trim,black);put(top+nn*off-across,nn,trim,black);tri(i,i+1,i+2);tri(i,i+2,i+3)
    from mesh import Part
    xyz,norm,tint,uv=map(np.asarray,zip(*verts));faces=np.asarray(faces,dtype='<u2')
    assert np.isfinite(xyz).all() and np.isfinite(norm).all() and faces.max()<len(xyz)
    return rear,front if separate else 0,Part('Registration','Registration',(0.,0.,0.),xyz.astype('f4'),norm.astype('f4'),tint.astype('u1'),uv.astype('f4'),faces)
