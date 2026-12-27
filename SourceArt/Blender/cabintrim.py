"""Metric trim, fascia and moving wheel details for the BNR34 cabin."""
from geometry import *
from instruments import wheelbase

def retrim(name,parts):
    if name!='R34':return
    # Select in calibrated coordinates. Keep all original stitching edges,
    # topology, UVs and authored normals across the material boundary.
    def subset(piece,face,colour):
        p,n,uv,tri,t=piece
        index,ids=np.unique(tri[face],return_inverse=True)
        tint=t[index].copy()
        if colour:
            tint[:,:3]=np.array(rgba(colour)[:3],dtype='f')/255
        return p[index],n[index],uv[index],ids.reshape(-1,3),tint
    for node in ('Steering','Shell'):
        original=parts.pop((node,'Trim'),[])
        for piece in original:
            p,n,uv,tri,t=piece
            x,y,z=p[tri].mean(axis=1).T
            upper=(np.abs(x)<.722)&(y<.788)&(y>-.789)&(z<1.065)&(z>.327)
            cabin=upper if node=='Shell' else np.ones_like(x,dtype=bool)
            if np.any(cabin):parts[(node,'Interior')].append(subset(piece,cabin,0x26292c if node=='Shell' else 0x191a1d))
            if np.any(~cabin):parts[(node,'Trim')].append(subset(piece,~cabin,None))

def panels():
    leather=Part('Door cards','Interior','Cabin')
    mould=Part('Door fasteners','Trim','Cabin')
    for s in (-1,1):
        # Inner windowsill sweeps slightly outwards into the quarter light.
        sec=[(.795,.402),(.747,.45),(.714,.571),(.696,.622),(.681,.657),
             (.684,.690),(.717,.707),(.742,.731),(.729,.806),(.704,.837),
             (.690,.861),(.692,.882),(.702,.895),(.731,.900),(.774,.874)]
        row=np.linspace(-.65,.482,11)
        def axis(x,y,z):return Vector((s*(x+.011*y+.031*max(0,-y-.18)),y,z+.011*y))
        leather.grid([[axis(x,y,z) for y in row] for x,z in sec],lambda j,i:0x333538 if j in [7,8,9] else 0x1a1c1e,flip=s>0)
        for z0,x0 in [(.835,.698),(.690,.685)]:
            mould.pipe([axis(x0,y,z0) for y in row],.00185,0x08090a,6)
            mould.pipe([axis(x0-.002,y,z0+.003) for y in row],.00072,0x474747,5)
        for y,z in [(.293,.785)]:
            h=axis(.697,y,z)
            leather.rounded(h,(.074,.153,.064),.02,0x161719,steps=2)
            mould.rounded(h-s*.035*X,(.019,.124,.047),.009,0x070708,steps=2)
            mould.rounded(h-s*.046*X+Z*.006,(.009,.094,.014),.004,0x989895,steps=2)
            mould.box(h-s*.041*X+Y*.024+Z*.018,(.011,.021,.004),0x913222)
        q=axis(.673,.104,.661)
        leather.rounded(q,(.096,.434,.072),.027,0x222427,steps=2)
        mould.rounded(q-s*.006*X+Z*.032,(.064,.233,.011),.005,0x0d0f11,steps=2)
        for a in [-1,1]:
            mould.rounded(q+X*(.013*a)+Y*.063+Z*.041,(.019,.036,.012),.004,0x353638,steps=2)
        # Continuous kick panel below the sail. The original outer
        # shell has no inner face between the dashboard and door.
        leather.rounded((s*.641,.502,.653),(.142,.236,.435),.038,0x1c1f23,steps=3)
        leather.rounded((s*.647,.505,.866),(.136,.221,.06),.024,0x222529,steps=3)
        pos=axis(.645,.428,.859)
        leather.rounded(pos,(.103,.139,.054),.024,0x1b1c1e,steps=3)
        for j in range(8):
            mould.box(pos-s*.051*X+Y*(j-3.5)*.007,(.004,.004,.023),0x0d0e10)
    leather.bake();mould.bake()

def emblem():
    q=Vector(wheelbase['R34'])
    u=Z*cos(.182)+Y*sin(.182)
    n=-Y*cos(.182)+Z*sin(.182)
    m=Part('Steering boss','Interior','Cabin',q)
    b=Part('Steering insignia','Metal','Cabin',q)
    g=Part('Steering enamel','Trim','Cabin',q)
    m.lathe(O,n,[(.015,.049),(.025,.0475),(.029,.044),(.03,.042),(.03,.036),(.031,.033)],0x202023,56)
    m.cyl(n*.016,n*.0305,.038,0x18181b,56)
    b.lathe(O,n,[(.027,.038),(.031,.037),(.031,.0359),(.029,.0354)],0x59595b,56)
    for text,x,y,w,h in [('GT',0,.0108,.031,.012),('R',.004,-.006,.029,.021)]:
        base=n*.0315+X*x+u*y
        b.label(text,base,X*w,u*h,0xbdbdbe,True)
        if text=='R':
            g.label(text,base+n*.0007,X*(w-.0027),u*(h-.0023),0xc71e20,True)
    g.label('SRS AIRBAG',n*.024-u*.052,X*.049,u*.0043,0x5a5b5d)
    # Follow the actual front surface of the leather. This particular rim is
    # oval and changes thickness around the thumb rests and spoke roots.
    from mathutils.bvhtree import BVHTree
    wheel=next(o for o in bpy.context.scene.objects if o.get('sgName')=='Steering Interior')
    skin=BVHTree.FromPolygons([v.co.copy() for v in wheel.data.vertices],[list(f.vertices) for f in wheel.data.polygons])
    def trace(a,dr,inset):
        d=X*sin(a)+u*cos(a)
        # Do not sew through the centre pad, boss, or horn switch.
        r=.1642+.0054*cos(a)**2+dr
        hit,normal,_,_=skin.ray_cast(d*r+n*.098,-n,.16)
        if hit is None:raise ValueError(('Rim gap',a,r))
        if normal.dot(n)<0:normal=-normal
        return hit+normal*inset
    for side in [-1,1]:
        for i in range(89):
            a=side*(.013+i*pi/89)
            if min(abs(abs(a)-pi*.5),abs(abs(a)-pi))<.157:continue
            path=[trace(a+u0*.0106,.00062*u0,.00013-.00033*abs(u0)**4) for u0 in [-1,-.5,0,.5,1]]
            g.pipe(path,.00042,0x8c3830,6)
    g.bake();m.bake();b.bake()

def monitor():
    # A 128 by 68 mm anti-reflective panel with a separate live surface.
    # Its loom and physical side controls sit inside the existing dashboard hood.
    p=Vector((-.027,.488,.921))
    up=Z*cos(.189)+Y*sin(.189)
    n=-Y*cos(.189)+Z*sin(.189)
    basis=(X,-n,up)
    m=Part('Multi function bezel','Interior','Cabin')
    m.rounded(p-n*.022,(.192,.048,.092),.011,0x1a1c1f,basis,2)
    m.rounded(p+n*.002,(.143,.007,.076),.003,0x080a0e,basis,2)
    m.rounded(p-n*.015+up*.045,(.195,.056,.012),.005,0x222427,basis,2)
    for s in [-1,1]:
        for j in range(4):
            a=p+X*(s*.082)+up*((j-1.5)*.016)
            m.rounded(a+n*.004,(.012,.007,.011),.002,0x343437,basis,1)
            m.box(a+n*.00755,(.005,.0003,.00074),0x8c8984,basis)
    m.bake()
    m=Part('Active MFD','Telemetry','Cabin')
    m.plane(p+n*.0063,X*.129,up*.067,0xffffff)
    m.bake()
    text=Part('MFD labels','Dials','Cabin')
    for word,y,width in [('BOOST',.465,.025),('THR',.296,.013),('RPM',.129,.014),('SPEED',.751,.022)]:
        text.label(word,p+n*.00679-X*.044+up*((y-.5)*.067),X*width,up*.0049,0xb4d3dd,True)
    text.label('km/h',p+n*.0068+X*.051+up*.0157,X*.014,up*.0044,0x9caaba)
    text.bake()

def r35():
    m=Part('Monitor surround','Trim','Cabin')
    p=Vector((-.016,.329,.877))
    z=norm(Z+Y*.091)
    n=-z.cross(X)
    u=norm(X+Y*.009)
    m.rounded(p-n*.009,(.179,.018,.111),.008,0x101216,(u,-n,z),2)
    m.bake()
    monitor=Part('Twin dial readout','Telemetry','Cabin')
    monitor.plane(p+n*.0007,u*.165,z*.093,0xffffff)
    monitor.bake()
    g=Part('MFD legends','Dials','Cabin')
    for word,x,y,w in [('THR',-.047,-.009,.014),('BOOST',.047,-.009,.019),('km/h',0,.003,.016),('RPM',-.068,-.034,.013)]:
        g.label(word,p+u*x+z*y+n*.001,X*w,z*.0047,0xcad4d7,True)
    g.bake()

def spider():
    x=-.343
    screen=Part('Instruments TFT','Telemetry','Cabin')
    lit=Part('Display printing','Dials','Cabin')
    bezel=Part('Cluster cheeks','Trim','Cabin')
    for side in (-1,1):
        centre=Vector((x+side*.124,.686,.854))
        normal=norm(-Y-X*side*.218+Z*.139)
        u=norm(Z.cross(normal))
        up=normal.cross(u)
        bezel.rounded(centre-normal*.011,(.11,.023,.084),.009,0x101113,(u,-normal,up),3)
        a=centre+normal*.0015
        p=u*.049;q=up*.036
        o=0 if side<0 else 1
        screen.face([a-p-q,a+p-q,a+p+q,a-p+q],0xffffff,uv=[(o,0),(o+1,0),(o+1,1),(o,1)])
        for word,xx,yy,w in ([('FUEL',-.031,.025,.018),('THR',-.031,-.008,.014),('E',-.038,.002,.004),('F',.038,.002,.004)] if side<0 else [('km/h',.032,-.013,.018),('GEAR',-.027,-.024,.021)]):
            lit.label(word,centre+normal*.002+xx*u+yy*up,u*w,.005*up,0xf4eee8,True)
    screen.bake();lit.bake();bezel.bake()

def interior(name):
    if name=='R34':
        panels();emblem();monitor()
    elif name=='R35':r35()
    elif name=='Ferrari':spider()
