"""The coastal road, race paddock and suspension bridge."""
from baybase import *
from bayland import avenue
from baystructures import *
def span(bay):
    with Group('Narrows • suspension bridge') as g:
        s=Site(g,(68,786,0),-.074)
        pts=[s(x,0,0)[:2] for x in (-672,-531,-409,0,523,620,711)]
        track=spline(pts,241)
        x=np.linspace(-672,711,241)
        z=5.2+49.5*np.minimum(1.,np.maximum(0,1-(abs(x)/731)**3))**1.92
        center=xyz(track,z)
        bay.route('Skyway',center,False)
        bay.occupy(LineString(pts).buffer(18.))
        def rise(u):return 5.2+49.5*min(1.,max(0,1-(abs(u)/731)**3))**1.92
        strip(g('Paving'),center,29.8,0x464e58)
        strip(g(),center+[0,0,.17],1.2,0xd2ccc0)
        strip(g('Paving'),center+[0,0,-5.17],24.2,0x555e69)
        for i in list(range(-595,-370,54))+list(range(412,682,64)):
            s.mast((i,0,0),rise(i)-4.74,4.47,0xa3a39e,r2=3.4,n=8)
            s.box((i,0,rise(i)-6.25),(6.9,28,4.3),0xa1a3a0)
        for sign in (-1,1):
            x0=sign*224
            s.box((x0,0,3),(28,68,8),0xaba89d,bevel=2.3)
            for y in (-18,18):
                s.box((x0,y,80.),(11.2,11.4,157),0xe7e4d9,'Cladding')
                s.box((x0,y,160.),(12,12.7,8),0xe9e7dd)
                s.box((x0,y,164.41),(11.7,11.5,1.64),vermilion)
                for y2 in (-1,1):
                    s.box((x0+4.5*y2,y-5.8,96.),(.87,1.6,123.),0xf8f8f8)
            for zz in [38,75,119,149]:s.box((x0,0,zz),(9.3,31,7.7),white)
            for zz in [77,112]:
                for side in (-1,1):
                    s.bar((x0,13*side,zz),(x0,-13*side,zz+26),3.12,3.9,white)
            side=14.82*sign
            a=center+side*np.array(s.y)
            g().grid([a+[0,0,-5.27],a+[0,0,1.52]],white)
            g().pipe(a+[0,0,1.65],.48,0x3a5368,6)
            for k in range(0,len(x)-1,2):
                c=P([0xecf0eb,0xf1f5f2,0xbcdedf])
                g().beam(a[k]+Z*.61,a[k+1]-Z*4.95,.46,.67,c)
            def cable(a):
                if abs(a)>224:
                    u=(abs(a)-224)/218.
                    return 162-(u**.73)*117
                return 75+87*(a/224)**2
            s.pipe([(i,side*1.23,cable(i)) for i in np.linspace(-442,442,223)],1.58,0xf1ede0,'Cladding',8)
            for i in np.arange(-438,439,11):
                b=rise(i)
                if b<cable(i):s.bar((i,side,b+1),(i,side*1.23,cable(i)),.58,.58,white)
            for i in np.arange(-594,639,26):
                s.mast((i,side,rise(i)),8.4,.26,alum)

def paddock(bay):
    with Group('Cove raceway') as g:
        pts=[(-830,334),(-701,351),(-568,372),(-439,392),(-390,426),
          (-406,503),(-489,544),(-458,612),(-382,683),(-413,747),(-555,784),
          (-655,852),(-753,859),(-780,786),(-661,682),(-629,581),(-681,545),
          (-769,607),(-861,624),(-898,543),(-843,472),(-921,411),(-921,363)]
        line=LineString(loop(pts,401))
        shoulder=line.buffer(24.,quad_segs=5)
        bay.occupy(shoulder)
        poly(g,shoulder,4.63,0xa3a692,'Paving')
        poly(g,line.buffer(17.5,quad_segs=5),4.71,0x526f70)
        p,d=avenue(g,bay,'Raceway',pts,w=21.8,height=4.91,closed=True,paint=False,n=562)
        for sign in [-1,1]:
            strip(g(),p+[0,0,.06],.54,0xf6fbf8,10.65*sign,True)
            g().grid([p+d*21.95*sign,p+d*21.95*sign+[0,0,2.5]],0xe6e5df,loop=True)
            for j in range(0,len(p)-1,2):
                a=p[j];b=p[j+1];c=p[(j+2)%len(p)]
                if abs((d[j]-d[j+1])[:2]).max()>.028:
                    for k in [0,1]:
                        g().face([p[(j+k+r)%len(p)]+d[(j+k+r)%len(p)]*u*sign+[0,0,.17] for u,r in [(11,0),(11,1),(14,1),(14,0)]],white if k else vermilion)
        # Pit lane and garages behind the rolling start stripe.
        s=Site(g,(-562,373,Z0),.151)
        bay.pin('Race',s(27,49,17.5))
        bay.occupy(pad(s,-22,44,323,60,.47,0x606670,'Paving',8))
        bay.occupy(pad(s,-18,-48,271,50,.42,0x888b88,'Paving',6))
        for i in range(14):
            b=s.section((i-6.5)*19.8-25,47)
            b.box((0,0,7.7),(19.83,29,14.89),0xd2cdc3)
            window(b,0,-14.7,11,19,5.96,6)
            for k in (-1,1):
                b.box((4.89*k,-14.79,4.),(8.54,.32,6.53),0x313842)
                b.box((4.89*k,-15.4,7.28),(8.46,1.27,.96),vermilion if i%2 else 0x1676a7)
            b.box((0,0,15.6),(19.83,34,1.13),white)
            b.box((0,0,16.45),(17.84,24,.61),0x66717a,'Cladding')
            if i%2==0:flag(b,-4,-15,16,13,white if i%3 else vermilion)
        s.box((0,12.37,1.28),(313,1.09,1.71),white)
        for j in range(2):
            b=s.section(j*122-88,-52)
            for i in range(13):
                b.box((0,14-2*i,3+i*.84),(113,2.1,3.7),0x8297a1 if i%3==2 else 0x3c6791)
            for i in range(7):
                x=18.87*(i-3)
                b.bar((x,-9,1),(x,-16,22),1.3,1.69,alum)
                b.bar((x,-16,23),(x,19,19),.87,1.65,white)
                b.bar((x,-16,26),(x,15,18.6),.56,.71,carbon)
            b.wall([(-58,-17,22.91),(58,-17,22.91),(58,15,18.91),(-58,15,18.91)],white)
            for j in range(16):
                x=7.26*(j-8)
                b.bar((x,-17,23.1),(x,16,19),1.24,.83,0xc1cac8)
        for k in range(4):
            b=s.section(-110+k*53,105)
            bay.occupy(pad(b,0,2,50,48,.21,0x8f9694))
            b.box((0,2,7),(46,25,13),0xc5c5c4)
            b.box((0,2,14),(49,26,1.54),white)
            for j in range(9):b.box((-19+j*4.7,2,15),(4,19,.43),0x46626a,'Windows')
        for k in [-1,1]:
            s.box((64,k*12.6,7.1),(2.34,2.43,13.3),alum)
            for i in range(9):
                s.box((45-16*i,6*k,.44),(6.83,.4,.17),white)
        s.box((64,0,13.1),(2.92,28,4.5),vermilion)
        b=s.section(95,48)
        for i in range(6):
            b.box((0,0,16+5*i),(29,22,5),pane,'Windows')
            b.box((0,0,19+5*i),(33,26,1.),white)
        b.box((0,0,46),(33,26,4.33),vermilion)
        b.sign('RACEWAY',(0,-13.33,46.2),26,3,white)
        for i in range(8):
            x=-144+i*38
            s.mast((x,-27,0),28,.52,alum)
            s.box((x,-27,28),(5,1.,3),0xfefefe,'Arc')
        avenue(g,bay,'Pit access',[(-372,394),(-421,343),(-515,290),(-675,249),(-783,266),(-847,301)],w=12,tree=True)
def build(bay):
    paddock(bay);span(bay)

