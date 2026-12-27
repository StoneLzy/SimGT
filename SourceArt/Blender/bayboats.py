"""Road furniture, slipways, sailing boats and a harbour."""
from baybase import *
from baystructures import *
def yacht(g,x,y,width,angle,sail=False):
    b=Site(g,(x,y,.041),angle)
    base=width
    def boat(k):
        return [(base*u*k,base*v*k) for u,v in [(-.436,-1.66),(.436,-1.66),(.493,-1.31),(.5,.24),
                 (.36,1.01),(.135,1.60),(0,1.73),(-.135,1.60),(-.36,1.01),(-.5,.24),(-.486,-1.31)]]
    cap=P([0xe9e3d0,0x506476,0xe8ded6,0xb8855d,0xe1e6e5])
    for v,w,c in [(.0,.21,0x304455),(.21,.33,white)]:
        g('Porcelain').grid([[b(u,a,z*base) for u,a in boat(.87+z*.39)] for z in [v,w]],c,loop=True)
    b.wall([(u,v,.33*base) for u,v in boat(1.)],white)
    b.box((0,-.315*base,.41*base),(.871*base,1.64*base,.22*base),0x215276,'Windows')
    b.box((0,-.315*base,.537*base),(.896*base,1.79*base,.072*base),white)
    b.box((0,-.671*base,.607*base),(.71*base,.87*base,.132*base),cap)
    b.bar((0,.038,.603*base),(0,.018,1.57*base),base*.03,base*.035,white)
    if sail:
        b.mast((0,0,0),4.88*base,.016*base,alum,'Cladding')
        for sign in [-1,1]:
            b.wall([(0,sign*.09*base,4.69*base),(.25*base,sign*1.51*base,1.12*base),(0,sign*.08*base,.79*base)],white if sign==-1 else cap)
    else:
        b.box((0,-.696*base,.78*base),(.454*base,.74*base,.26*base),0x243b4b,'Windows')
        b.box((0,-.696*base,.93*base),(.516*base,.78*base,.058*base),white)
    for side in (-1,1):
        b.pipe([(side*base*.437,base*v,.41*base) for v in (-1.,-.6,.18,.4)],.055,alum)
def pontoons(bay):
    with Group('Marina') as g:
        for x,y,t,n,r in [(-236,-177,-.15,3,31),(266,-374,-.09,3,47),(-368,-122,1.49,3,48),(56,-50,-.2,2,36),(284,126,.94,2,32)]:
            s=Site(g,(x,y,0.),t)
            s.box((0,0,.73),(n*31+8.,4.,.97),0xa07452)
            for j in range(n):
                u=(j-(n-1)*.5)*31
                s.box((u,-r*.5,.97),(2.49,r,.83),0xa68764)
                for k in np.arange(0.,r,6.3):
                    s.mast((u+1.1,-k,0),2.3,.24,alum)
                    if k>=4:
                        for side in [-1,1]:
                            if yes(.83):
                                v=s(u+side*8.,-k)
                                yacht(g,v.x,v.y,U(2.61,4.14),t+side*pi*.5+U(-.094,.094))
        for x,y,s in [(-370,-199,5.),(-315,-63,4.),(-291,-149,7.),(333,-306,7.),(408,-358,6.),(434,-219,7.),
                        (20,-243,5.),(-40,-208,4.),(129,337,8.),(-164,351,11.),(-216,474,6.),(87,479,7.),(87,724,7.),
                        (212,-83,5.),(-325,-220,4.),(-340,136,6.),(25,-86,5.4)]:
            yacht(g,x,y,s,U(-1.1,2.7),True)
        for x,y,z in [(-214,-303,0),(-152,-217,0),(86,-200,0),(170,-362,0),(392,-216,0)]:
            g('Headlights').cyl((x,y,z),(x,y,z+5),.76,vermilion,8,.52)
def stuff(bay):
    with Group('Sunset Drive') as g:
        # Road lanterns trace the two sides of the bay. Night animations use
        # the same projected positions instead of random points in the sky.
        for path in bay.traffic:
            p=np.array(path['pts'])
            if path['name'] in ('Skyway','Raceway'):continue
            length=np.linalg.norm(np.diff(p,axis=0),axis=1).sum()
            every=max(2,int(31*len(p)/length))
            for j in range(1,len(p)-2,every):
                d=p[j+1]-p[j]
                a=atan2(d[1],d[0])
                side=1
                q=vec(p[j])+circle(a-.5*pi)*side*3.32
                s=Site(g,q,a-.5*pi)
                s.mast((0,0,-.41),6.7,.121,0x405462,'Cladding',.071)
                s.bar((0,0,6.2),(-1.63,0,6.83),.16,.16,0x43525a)
                s.box((-1.82,0,6.9),(1.29,.33,.19),0xfdf4d4,'Arc')
                bay.lamp(s(-1.82,0,6.76),1.)
                if yes(.22) and q.y<180.:
                    s.box((.036,.14,3.98),(1.4,.109,2.6),P([0x1872a1,0xe64529,0x253757]),'Enamel')
        # Walled gardens, a marina cafe and tennis courts below the works.
        for x,y,t in [(108,-421,-.22),(-45,-408,.55),(-195,-459,.13)]:
            s=Site(g,(x,y,Z0+.16),t)
            bay.occupy(pad(s,0,0,35,22,.09,0x86a563,'Garden',.41))
            s.box((0,0,.143),(26.4,13.,.114),0x427892,'Paving')
            for a in (-1,1):
                for j in (1.,4.11,5.78):
                    s.box((0,j*a,.25),(24,.147,.096),white)
                for k in (7,12):
                    s.box((k*a,0,.25),(.15,11.7,.093),white)
            s.box((0,0,.75),(.26,13.6,1.23),0x9cabab)
        land=sh.union_all([q[0] for q in bay.land]).buffer(-.3)
        sh.prepare(land)
        for path in bay.traffic:
            if path['name'] not in ('Loop','Marine','Bay Road','Circle','Western','Pit access','Raceway'):continue
            t=np.asarray(path['pts'])
            w=5 if path['name']!='Raceway' else 14.
            for i in range(1,len(t)-3,2):
                a=vec(t[i]);b=vec(t[i+2])
                u=(b-a).normalized().cross(Z)
                if path['name']=='Raceway':
                    p=a-u*w
                    if yes(.36):continue
                    g().beam(p,b-u*w,2.,1.,P([0x32679c,0x345b88,white,white,vermilion]))
                elif yes(.56):
                    x=a+u*w;y=b+u*w
                    if not sh.contains_xy(land,x.x,x.y):continue
                    g('Garden').beam(x,y,1.14,.94,P([0x52651f,0x4b6027,0x8eab43]))
        # Connect the gallery and private garage drives to their boulevards.
        for pts in [[(-172,-377),(-196,-379),(-213,-385)],[(-144,-105),(-128,-124),(-105,-127)],
                    [(322,-79),(295,-79),(273,-93)],[(160,-281),(175,-292),(195,-310)]]:
            way=xyz(spline(pts,15),Z0+.29)
            strip(g('Paving'),way,10.,0x85898a)
            bay.occupy(LineString(way[:,:2]).buffer(6.2))
def build(bay):
    pontoons(bay);stuff(bay)

