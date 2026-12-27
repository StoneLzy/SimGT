"""Daytona 2.5 mi paved oval. Plan © OpenStreetMap contributors.
Nominal 1,000 ft turn radius, 40 ft race surface measured on the bank.
The third arc, blend lengths, sectors, crossfall ramps, apron widths and
control-line alignment are reconstructions, not engineering drawings.
"""
from survey import *
from scipy.optimize import root

def layout(data):
    source=np.asarray(data['centerline'])
    n=4023
    # Fit the overall course to the backstretch. Work in the frame of
    # the frontstretch, with the outside grandstands at +across.
    forward=unit(source[48]-source[50])
    basis=np.stack((forward,right(forward)))
    origin=np.array([77.68,-52.97])
    R=304.8
    tri=510.
    samples=8
    ds=1./samples
    s=np.arange(0,n/2+ds,ds)
    def blend(x):
        u=np.clip(.5+x,0.,1.)
        return u*u*(3-2*u)
    def half(x):
        alpha,tangent=x
        arc=tri*alpha
        start=arc+tangent
        end=start+R*(np.pi-alpha)
        # Integrate the curvature with symmetric transitions instead of
        # permitting survey chord noise to steer the car at 300 km/h.
        k=(1.-blend((s-arc)/96))/tri+(blend((s-start)/132)-blend((s-end)/129))/R
        angle=(np.cumsum(k)-.5*k-.5*k[0])*ds
        t=np.c_[np.cos(angle),-np.sin(angle)]
        return (np.cumsum(t,axis=0)-.5*t-.5*t[0])*ds
    x=root(lambda x:half(x)[-1]+[0,800.],[.381,466.7]).x
    q=half(x)
    assert length(q[-1]+[0,800])<1.e-6
    q[:,1]+=493.
    main=q[::samples]
    p=np.r_[main,main[1:][::-1]*[-1,1]]@basis+origin
    assert len(p)==n
    residual=cKDTree(p).query(source)[0]
    print('Daytona centreline',n,'m; OSM absolute differences, m (median, 95th, max)',np.percentile(residual,[50,95,100]).round(2))
    return data,1.,p

def ramp(u):
    t=np.clip(u,0.,1.)
    return t**3*(10+t*(-15+6*t))

# Slip road stays low beyond a 1.24 m rounded toe. The limit at the
# join has the same height and the same slope on both sides.
def floor(width,cant,offset):
    x=np.asarray(offset)+width
    return 1.32-cant*np.where(x>=0,x+.62,np.maximum(0,1.+x/1.24)**2*.62)

def configure(c,curve):
    s=c.s
    u=np.minimum(s,c.n-s)
    # Reference arcs at 660.88..1502.37 and 2520.63..3362.12.
    bank=3.+15.*(1-ramp((u-138)/175))+28.*ramp((u-497)/252)*(1-ramp((u-1411)/264))
    bank=np.radians(bank)
    c.bank=-np.tan(bank)
    c.w=6.096*np.cos(bank)
    c.e=floor(c.w,c.bank,0.)
    c.pitSide=-1
    c.entry,c.exit,c.box=-491,508,0
    c.sectors=[1502,2521]
    # The timing box spans the straight part of pit road. Project each
    # station normal onto that straight, with spline transitions at both
    # ends. The race surface and service lane then use one timing axis.
    p=c.p
    left=np.asarray(c.data['pit'])
    tangent=unit(left[9]-left[8])
    nr=right(tangent)
    d=((left[8]-p)@nr)/(c.r@nr+1.e-6)
    centre=np.arange(-201,205,12)
    apron=np.r_[[-526,-491,-454,-394,-365,-332,-305,-271,-241],centre,
                 [242,270,303,330,379,419,473,508,536]]
    edge=np.r_[[0,0,-4.32,-10.73,-11.91,-13.13,-15.74,-21.15,-30.52],
               d[centre]+3.9,[-29.18,-19.79,-15.08,-13.09,-11.63,-9.51,-3.97,0,0]]
    # Smooth the narrow neck of the infield without altering the bay
    # stations. Team spaces lie 3.7 m to the left of the through lane.
    fit=Spline(apron,edge,bc_type='clamped')
    relative=np.where(s>c.n/2,s-c.n,s)
    c.pit=smooth(np.minimum(0,fit(np.clip(relative,apron[0],apron[-1]))),9)
    c.left=c.w+curve([(0,8.82),(172,8.62),(251,5.33),(320,4.32),(496,6.72),
        (659,10.4),(783,12.6),(1401,13.72),(1579,9.4),(2012,8.92),
        (2460,8.73),(2681,11.7),(3191,12.81),(3360,10.78),(3510,6.31),
        (3650,4.78),(3717,4.01),(3810,4.87),(3910,8.4)],20)
    front=(relative>=-300)&(relative<=301)
    c.left[front]=np.maximum(c.w[front]+4.1,-c.pit[front]-3.72)
    c.right=c.w+.478
    c.verges=np.full((c.n,2),-999.,dtype='<f4')
    # Asphalt apron, then a grass strip on the infield. The barrier is
    # independent of the painted double line.
    c.verges[:,0]=-np.clip(4.42+1.63*ramp((u-364)/484)+2.16*ramp((u-1580)/212),3.6,8.35)
    c.verges[(relative>-494)&(relative<-276)|(relative>278)&(relative<526),0]=-999.
    print("Bank limits",np.degrees(bank).min(),np.degrees(bank).max(),"pit range",c.pit.min().round(2))

