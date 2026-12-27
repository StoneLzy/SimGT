"""Early R35 road trim modelled over the calibrated body (metres)."""
from geometry import *
from mathutils.bvhtree import BVHTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

def shoulders(keep):
    # Fit the surface slopes over each complete shoulder, across UV islands.
    # A robust tensor-product cubic minimises curvature variation without
    # drawing normals through the folded wheel lip. Use the area represented
    # by each vertex. This field changes no body dimensions or panel gaps.
    from scipy.interpolate import BSpline
    from surfacing import area_weight,unit,smooth
    def basis(v,steps):
        t=np.linspace(0,1,steps+1)
        knots=np.r_[np.zeros(3),t,np.ones(3)]
        return BSpline.design_matrix(np.clip(v,0,1),knots,3).toarray()
    for p,n,uv,f,colour in keep[('Shell','Paint')]:
        x,y,z=p.T
        u=-y
        radius=np.hypot(u-1.39,z-.352)
        sel=(abs(x)>.817)&(u>.59)&(u<2.092)&(z>.44)&(z<.924)&(abs(n[:,0])>.818)
        q=np.flatnonzero(sel)
        a,b,r=u[q],z[q],radius[q]
        area=area_weight(p,f)[q]
        # Rise and run have different curvature. Resolve the arch with
        # a closer vertical knot spacing than the long door-to-bumper sweep.
        bx=basis((a-.59)/1.502,9)
        by=basis((b-.44)/.484,6)
        M=(bx[:,:,None]*by[:,None,:]).reshape(len(a),-1)
        I=np.eye(bx.shape[1]);J=np.eye(by.shape[1])
        D=np.vstack((np.kron(np.diff(I,2,axis=0),J),
                     .835*np.kron(I,np.diff(J,2,axis=0)),
                     1.064*np.kron(np.diff(I,axis=0),np.diff(J,axis=0))))
        penalty=.074*(D.T@D)+np.eye(M.shape[1])*.0002
        src=n[q,1:]/abs(n[q,:1])
        mass=area*np.clip((r-.42)/.018,0,1)*smooth((.924-b)/.02)
        mass*=M.shape[1]/np.sum(mass)
        w=mass
        for step in range(5):
            G=(M*w[:,None]).T
            fitted=M@np.linalg.solve(G@M+penalty,G@src)
            delta=np.linalg.norm(fitted-src,axis=1)
            w=mass/(1.+(delta/.042)**2)
        target=unit(np.c_[np.sign(x[q]),fitted])
        strength=smooth((a-.59)/.168)*smooth((2.092-a)/.203)*smooth((b-.44)/.169)*smooth((.924-b)/.034)
        strength*=smooth((r-.419)/.076)*smooth((.194-delta)/.117)
        n[q]=unit(n[q]+.873*strength[:,None]*(target-n[q]))
        print('Shared arch tangents',np.count_nonzero(strength>.5),'correction, 90th percentile',
              round(np.rad2deg(np.quantile(strength*delta,.9)),3),'deg',flush=True)


def crown(keep):
    """Carry a small, continuous crown across the nearly planar door skin.
    Transport the normal with the inverse transpose of this deformation.
    Stop the change before the wheel openings, belt moulding and sill.
    """
    def ease(x):
        t=np.clip(x,0,1)
        return t*t*(3-2*t)
    def delta(x,y,z):
        t=(z-.602)/.359
        profile=np.maximum(0,1-t*t)**2
        roof=ease((.994-z)/.188)
        weight=ease((abs(x)-.76)/.071)*ease((.857-y)/.495)*ease((y+.975)/.589)
        return np.sign(x)*.0098*profile*roof*weight
    for key in [('Shell','Paint'),('Shell','Trim')]:
        for p,n,uv,tri,tint in keep.get(key,[]):
            sel=(abs(p[:,0])>.76)&(p[:,2]<.97)&(p[:,1]>-.98)&(p[:,1]<.86)
            if not np.any(sel):continue
            q=p[sel].astype(np.float64)
            d=delta(*q.T)
            normal=n[sel].astype(np.float64)
            deriv=np.stack([(delta(*(q+h).T)-delta(*(q-h).T))*5000 for h in np.eye(3)*.0001],axis=1)
            normal-=deriv*(normal[:,0]/(1+deriv[:,0]))[:,None]
            n[sel]=normal/np.maximum(1.e-6,np.linalg.norm(normal,axis=1))[:,None]
            p[sel,0]+=d

def underside():
    # The rear bumper opening below the mesh looks into the diffuser.
    # Close the wheelhouses and the tray without filling the exhausts.
    part=Part('R35 underfloor','Interior','Running gear')
    part.box((0,-.079,.178),(1.275,3.885,.048),0x111418,shade=.7)
    part.box((0,-.027,.187),(1.654,1.884,.038),0x101217)
    part.box((0,1.908,.207),(1.493,.454,.081),0x17181b)
    rows=[(-1.591,.148,.645),(-1.778,.154,.655),(-1.864,.168,.717),
          (-1.938,.183,.768),(-2.094,.212,.771),(-2.204,.237,.668),(-2.271,.252,.486)]
    for side in [-1,1]:
        for y in [-1.39,1.39]:
            radius=.39 if y>0 else .396
            def wheel(x,t):
                return (x*side,y+radius*math.cos(t),.354+radius*math.sin(t))
            deck=np.linspace(-.457,math.pi+.457,61)
            part.grid([[wheel(x,t) for x in [.573,.653,.71,.836]] for t in deck],
                      lambda i,j:[0x08090a,0x0c0e11,0x151619,0x11151c][j])
            part.grid([[wheel(.619,t),(.619*side,y+.325*math.cos(t),.192)] for t in deck],0x0b0d0e)
        part.box((side*.639,-1.983,.386),(.422,.151,.264),0x141418)
    part.grid([[(w*x,y,z+.024*x*x) for x in np.linspace(-1,1,13)] for y,z,w in rows],
              0x141519,hint=-Z)
    for x in [-.422,-.22,.22,.422]:
        part.grid([[(x,y,z+u) for u in [.052,-.033]] for y,z,w in rows[2:]],0x191b1e)
    part.grid([[(x,-2.212,z) for x in np.linspace(-.482,.482,13)] for z in [.227,.271,.306,.354]],0x0c0d10)
    part.bake()

def brakes(keep,dims):
    # Preserve the artist calipers, but separate the mounting hardware
    # from the spinning bell. Re-establish the axle centre for the rotor.
    for i in range(4):
        node='OEM'+str(i)
        pivot=np.array([dims[4+i//2]*(.5 if i%2 else -.5),dims[3]*(.5 if i<2 else -.5),dims[6+i//2]])
        for p,n,uv,f,c in keep.pop((node,'Metal')):
            pos=p[:,1:]
            centre=(pos.max(0)+pos.min(0))*.5
            d=pos-centre
            x=np.linalg.norm(d,axis=1)
            # Floating two-piece 15 in nominal, 380 mm outside diameter.
            y=.105+(x-.105)*(.085/(x.max()-.105))
            pos[:]=pivot[1:]+d*(np.where(x<.105,x,y)/np.maximum(x,.0001))[:,None]
            keep[(node,'Rotor')].append((p,n,uv,f,c))
        for p,n,uv,f,c in keep.pop((node,'Trim')):
            points,ids=np.unique(np.round(p-pivot,4),axis=0,return_inverse=True)
            ids=ids.ravel()
            a,b=ids[f][:,[0,1,1,2,2,0]].reshape(-1,2).T
            _,g=connected_components(coo_matrix((np.ones(len(a)),(a,b)),shape=(len(points),)*2),False)
            radial=np.sqrt((points[:,1:]**2).sum(-1))
            fixed=np.unique(g[(points[:,1]>.098)&(radial>.132)])
            mask=np.isin(g[ids[f[:,0]]],fixed)
            for slot,label in [(mask,'FixedBobbins'),(~mask,'Trim')]:
                if not slot.any():continue
                k,idx=np.unique(f[slot],return_inverse=True)
                keep[(node,label)].append((p[k],n[k],uv[k],idx.reshape(-1,3),c[k]))


def bodywork(keep):
    paint=keep[('Shell','Paint')][0]
    underside()
    tree=BVHTree.FromPolygons(paint[0],paint[3],all_triangles=True)
    import joints
    joints.fit(paint,tree)
    rubber=Part('GTR apertures','Trim','Brightwork')
    metal=Part('GTR castings','Metal','Brightwork')
    shade=Part('GTR liners','Interior','Brightwork')
    trim=Part('GTR finish','Insignia','Brightwork')
    for side in [-1,1]:
        outward=X*side
        def at(y,z,add):
            p,n,j,dist=tree.ray_cast((1.36*side,y,z),-outward)
            if j is None or p.x*side<.74:raise ValueError(('R35 trim',y,z,p))
            return p+add*outward
        # The flush release is slightly tapered, has a pivot at its nose
        # and a narrow perimeter grommet following the door, not a flat decal.
        def handle(t,v,d):
            y=-.485+t*.096
            dy=.0204*(1.-.099*t)*pow(max(.0001,1.-abs(t)**5.5),.38)
            z=.8395-t*.0091+.003*t*t+dy*v
            return at(y,z,d)
        edge=list(np.linspace(-1.,1.,29))
        rubber.grid([[handle(t,v,.0019) for t in edge] for v in (-1.,-.42,.42,1.)],0x17181a,hint=outward)
        metal.grid([[handle(t*.96,v*.839,.0023+.0017*(1-v*v)) for t in edge]
                    for v in [-1,-.92,-.73,0,.68,.92,1]],lambda j,i:[0x596068,0xb7b9be,0x767b82,0x828994,0xb2b8bd,0xe9eaeb,0x333940][j],hint=outward)
        rubber.pipe([handle(-.54,v,.00416) for v in [-.81,0,.81]],.00084,0x0e1011,6)
        q=handle(.63,.01,.00404)
        metal.cyl(q,q+outward*.00094,.008,0x969b9c,23)
        rubber.cyl(q+outward*.00076,q+outward*.0013,.0062,0x17181a,23)
        # GT side extractor. Locate the sheet-metal lip from the calibrated
        # opening rather than projecting a strip across the wheel arch.
        heights=np.array([.455,.48,.505,.53,.555,.58,.605,.63,.655,.68,.705,.73,.755,.78,.805,.83,.855,.88])
        lip=np.array([.681,.701,.723,.743,.761,.779,.797,.815,.833,.849,.867,.881,.897,.911,.927,.953,.979,1.005])
        def span(t):
            z=.456+t*.367
            y=float(np.interp(z,heights,lip))
            r=.013+.087*t+.024*math.sin(math.pi*t)
            return y,z,r
        def point(t,k,h):
            y,z,r=span(t)
            return at(y-r*k-.0048,z,h)
        samples=np.linspace(0.,1.,31)
        rubber.grid([[point(t,k,.0024) for k in np.linspace(1.12,0.,10)] for t in samples],0x0d1013,hint=outward)
        # A recessed, shadowed fin pack and the sealing strip at its foot.
        for t in np.linspace(.05,.925,16):
            a=point(t,.44,.0036);b=point(t,1.09,.0036)
            rubber.beam(a,b,.0018,.0032,0x2c3035)
        rubber.pipe([point(t,1.116,.003) for t in samples],.0022,0x1a1b20,7)
        def vane(t,k,push=0):
            y,z,r=span(t)
            a=point(t,.57,.0062)
            b=at(y+.008,z,.0009)
            b.y=y-.002
            return mix(a,b,k)+outward*(.0054*math.sin(k*math.pi)+push)
        # Pressed brightwork, from the black channel to the folded lip.
        metal.grid([[vane(t,k) for k in [0.,.049,.15,.62,.931,.988,1.]] for t in samples],
                   lambda j,i:[0x313538,0x82878c,0x939a9f,0xaeb4b6,0xc9cfd0,0x767c82,0x40444c][i],hint=outward)
        rubber.grid([[point(t,.57,.003),vane(t,0)] for t in samples],0x171a1c,hint=-Y)
        # The top of the triangular duct forms a black ledge under the badge.
        metal.grid([[vane(1.,k),point(1.,.56*(1.-k),.0029)] for k in np.linspace(0.,1.,11)],0x44494c,hint=Z)
        q=point(.867,.822,.0042)
        axis=norm(point(.867,.731,.0042)-point(.867,.913,.0042))
        normal=norm(axis.cross(Z))*side
        rubber.rounded(q,(.004,.045,.024),.00189,0x212327,(normal,axis,Z))
        trim.label('GT',q+normal*.0026,axis*(.032*side),Z*.012,0xe5e8e7,True)
        for x,y,c in [(.5891,-2.2877,.066),(.7241,-2.242,.06585)]:
            centre=Vector((side*x,y,.4023))
            # Original slash cuts are skewed in plan. Roll the stainless lip
            # over the skin, then darken the inside in stepped sections.
            def loop(depth,r):
                out=[]
                for a in np.linspace(0.,2*pi,64,endpoint=False):
                    u=math.cos(a)*r;v=math.sin(a)*r
                    out.append(centre+Vector((u*side,.201*u+depth,v)))
                return out
            metal.grid([loop(h,r) for h,r in [(0,c+.0003),(-.003,c+.0011),(-.0052,c),(-.0055,c-.003),
                    (-.004,c-.0048),(.001,c-.0051),(.007,c-.0053)]],
                    lambda j,i:[0x6c6f6e,0xb1b2ad,0xd6d4ce,0xa2a39f,0x656561,0x494946,0x292929][j],loop=True,flip=side<0)
            shade.grid([loop(h,r) for h,r in [(.002,c-.0052),(.014,c-.0058),(.038,c-.0069),(.09,c-.0076),(.134,.001)]],
                       lambda j,i:[0x45403d,0x282626,0x151516,0x070709,0x020304][j],loop=True,flip=side<0)
    for part in [rubber,metal,trim,shade]:part.bake()
