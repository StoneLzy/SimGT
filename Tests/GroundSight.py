"""Verify the continuous opaque terrain used by the primary camera culler.
Run .work/py Tests/GroundSight.py before changing the terrain export.
The culler ignores unsupported packages and any mismatched triangle count.
"""
import sys,re
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'SourceArt'))
import detail

def validate(name,expected,limit):
    label,kind,pivot,vertices,f=next(detail.load(name))
    assert label.endswith(b'Surrounding landscape') and kind==b'Field'
    triangles=f.reshape(-1,3)
    assert len(triangles)==expected,(name,len(triangles),expected)
    # Unify only coincident positions. A second height over the same XZ
    # coordinate would violate the one-height assumption.
    p,reverse=np.unique(vertices['p']+pivot,axis=0,return_inverse=True)
    p=p[:,[0,2]]
    assert len(np.unique(p,axis=0))==len(p),(name,'overhang')
    q=reverse.ravel()[triangles]
    u=p[q[:,1]]-p[q[:,0]];v=p[q[:,2]]-p[q[:,0]]
    assert np.all(u[:,0]*v[:,1]-u[:,1]*v[:,0]<0),(name,'fold')
    # Every internal edge must have a matching edge in reverse order.
    a=q.ravel();b=q[:,[1,2,0]].ravel()
    key=np.minimum(a,b)*len(p)+np.maximum(a,b)
    ids,inv,count=np.unique(key,return_counts=True,return_inverse=True)
    orientation=np.bincount(inv.ravel(),weights=np.sign(b-a))
    assert np.all(count<=2) and not orientation[count==2].any(),(name,'invalid edge')
    # Every boundary must lie beyond the entire square. Also require the
    # origin to lie inside a single sheet, by its signed winding number.
    bounds=ids[count==1]
    a,b=p[bounds//len(p)],p[bounds%len(p)]
    direction=b-a
    t=np.clip(-(a*direction).sum(1)/(direction**2).sum(1),0,1)
    clearance=np.linalg.norm(a+t[:,None]*direction,axis=1).min()
    assert clearance>limit,(name,clearance,limit)
    crosses=(a[:,1]>0)!=(b[:,1]>0)
    x=a[crosses,0]-a[crosses,1]*direction[crosses,0]/direction[crosses,1]
    rays=orientation[count==1][crosses]*np.sign(direction[crosses,1])
    assert abs(np.sum(rays[x>0]))==1,(name,'no complete sheet above the origin')
    print(f'{name:10} {len(q):7} triangles, nearest edge {clearance:7.1f} m')

if __name__=='__main__':
    src=(root/'Assets/Scripts/View/GroundSight.cs').read_text()
    n,step=map(int,re.search(r'Side=(\d+),Step=(\d+)',src).groups())
    cases=re.findall(r'"(\w+)"=>(\d+)',src)
    assert cases
    for key,count in cases:validate(key,int(count),np.sqrt(2)*n*step*.5)
