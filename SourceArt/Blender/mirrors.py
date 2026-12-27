"""Split the actual mirror islands from chrome and parameterise the lenses.
Local offsets are measured on the final metric version of each mesh.
"""
from geometry import *
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.ndimage import minimum,maximum

targets={
    'FD':(.8981,.1036,.8658),
    'Civic':(.836,.495,.928),
    'Ferrari':(1.03,.592,.844),
    'Turbo':(.8297,.3507,.8967),
    'R35':(.92,.2556,1.0314),
    'R34':(.8576,.3622,.9738)}
centers={'Turbo':(-.0011,.1874,1.1543),'Ferrari':(-.0042,.456,1.0694),'R35':(-.003,.185,1.217)}
def extract_mirrors(name,keep):
    found=[]
    for key,items in list(keep.items()):
        if key[0]!='Shell' or key[1].split('@')[0]!='Metal':continue
        kept=[]
        for p,n,uv,ix,tint in items:
            u,inv=np.unique(p.round(4),axis=0,return_inverse=True)
            faces=inv[ix];e=np.vstack([faces[:,[0,1]],faces[:,[1,2]]])
            k,ids=connected_components(coo_matrix((np.ones(len(e),bool),e.T),shape=(len(u),len(u))),directed=False)
            lo=np.array([minimum(x,ids,index=range(k)) for x in u.T]).T
            hi=np.array([maximum(x,ids,index=range(k)) for x in u.T]).T
            point=(lo+hi)*.5;w,d,h=(hi-lo).T
            fgroups=ids[faces[:,0]]
            def group(mask):
                keys,tri=np.unique(ix[mask],return_inverse=True)
                return p[keys],n[keys],uv[keys],tri.reshape(-1,3),tint[keys]
            mask=np.zeros(len(ix),bool)
            for sign in [-1,1,0]:
                if sign==0 and name not in centers:continue
                c=centers[name] if sign==0 else np.array(targets[name])*[sign,1,1]
                valid=(np.linalg.norm(point-c,axis=1)<.025)&(w>.084)&(w<.256)&(h<.14)&(h>.041)
                if not valid.any():continue
                take=valid[fgroups];mask|=take
                q,b,t,tri,color=group(take)
                x,y,z=q.T
                # UV follows the face, including mirrors raked 30 degrees
                # toward the driver, rather than the car's transverse axis.
                x0=x-x.mean();y0=y-y.mean()
                u=x0+np.dot(x0,y0)/max(1e-8,np.dot(x0,x0))*y0
                t[:,0]=(u-u.min())/np.ptp(u);t[:,1]=(z-z.min())/np.ptp(z)
                kind='Mirror' if not sign else 'SideMirror'
                keep[('Shell',kind)].append((q,b,t,tri,color));found.append(sign)
            if (~mask).any():kept.append(group(~mask))
        if kept:keep[key]=kept
        else:del keep[key]
    print('Mirror islands',name,found,flush=True)
    if sorted(found)!=([-1,0,1] if name in centers else [-1,1]):raise ValueError((name,found))

def mirror_fit(name):
    if name not in ('R34','Civic','Turbo'):return
    frame=Part('Cockpit mirror','Trim','Cabin')
    glass=Part('Mirror','Mirror','Cabin')
    if name=='Turbo':
        p=Vector((-.001,.1874,1.1543))
        x=norm(X-Y*.116)
        f=Z.cross(x)
        frame.rounded(p+f*.021,(.213,.032,.079),.01,0x18191d,(x,f,Z),4)
        frame.beam(p+f*.022,p+Y*.011+Z*.066,.019,.017,0x1e2021,Y)
        frame.bake()
        return
    if name=='R34':
        p=Vector((.007,.340,1.203))
        x=norm(X+Y*.228)
        w=.23;h=.061
        frame.rounded(p+Y*.022,(w+.016,.037,h+.014),.009,0x181b20,(x,Z.cross(x),Z),4)
        frame.beam(p+Y*.023,p+Y*.014+Z*.073,.025,.022,0x1b1d22,Y)
    else:
        p=Vector((-.002,.272,1.169))
        x=norm(X-Y*.452)
        w=.196;h=.047
        frame.rounded(p+Z.cross(x)*.011,(w+.013,.018,h+.016),.008,0x171a22,(x,Z.cross(x),Z),4)
    # Rounded corners with continuous texture coordinates.
    rows=[]
    for z in seq(-h*.5,h*.5,22):
        t=max(0,abs(z)-h*.5+.008)
        a=w*.5-.008+sqrt(max(0,.008**2-t*t))
        rows.append([p+x*xx+Z*z for xx in seq(-a,a,7)])
    def tex(j,i):
        d=rows[j][i]-p;return (.5+x.dot(d)/w,.5+d.z/h)
    glass.grid(rows,0xb3c4cf,tex,hint=-Y)
    frame.bake();glass.bake()
