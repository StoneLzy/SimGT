"""Prepare metre stationing, profile, banking and a minimum-curvature line.

Input horizontal data © OpenStreetMap contributors, ODbL 1.0, see Docs/Sources.md.
X points east, Z north, positive offset and curvature point to driver's right.
"""
from pathlib import Path
import json, sys
import numpy as np
from scipy.ndimage import gaussian_filter1d as blur
from scipy.interpolate import CubicSpline as Spline, PchipInterpolator, RegularGridInterpolator
from scipy.optimize import minimize
from scipy.spatial import cKDTree

ROOT=Path(__file__).resolve().parent.parent
SRC=ROOT/'SourceArt/Survey'
OUT=ROOT/'Assets/Resources/Courses'

def length(v):return np.linalg.norm(v,axis=-1)
def stations(p):return np.r_[0,np.cumsum(length(np.diff(p,axis=0)))]
def unit(v):return v/np.maximum(1e-8,length(v))[...,None]
def diff(p):return (np.roll(p,-1,axis=0)-np.roll(p,1,axis=0))*.5
def smooth(p,sigma):return blur(p,sigma,axis=0,mode='wrap')
def cross(a,b):return a[...,1]*b[...,0]-a[...,0]*b[...,1]
def right(fwd):return np.stack((fwd[...,1],-fwd[...,0]),axis=-1)
def interp_loop(s,controls,total):
    controls=np.asarray(controls)
    d=controls[:,0]%total
    order=np.argsort(d)
    d=d[order]
    return np.interp(s,d,controls[order,1],period=total)
def road_shape(code):
    tc=code=='TC'
    data=json.loads((SRC/(code+'.json')).read_text())
    if code in ('NN','NG','NE'):
        from eifel import layout
        return layout(data)
    if code=='DY':
        from speedway import layout
        return layout(data)
    pts=np.array(data['centerline'])
    if tc:
        # OSM way also serves the motorcycle chicane. Follow the 80R link instead.
        pts=np.concatenate([pts[:61],[[139,66.2],[162,67.8],[182,69.1],[195,70.25],[208,73],[222,77.4]],pts[78:]])
        data['pit']=list(reversed(data['pit'][:14]))+list(reversed(data['pit'][14:-1]))+[pts[2].tolist()]
    s=stations(pts)
    # Resample each chord to keep splines from overshooting the long straights.
    u=np.unique(np.r_[np.arange(0,s[-1],4),s])
    v=np.column_stack([np.interp(u,s,q) for q in pts.T])
    circ=Spline(u,v,bc_type='periodic')
    p=circ(np.arange(0,s[-1],.25))
    # Round digitisation noise over long bends, retaining small radii
    # through the hairpins and the left-right at the top of the hill.
    tight=smooth(p,5.5/.25)
    broad=smooth(p,12/.25)
    amount=np.clip((smooth(abs(cross(unit(diff(tight)),diff(unit(diff(tight)))))/.25,55)-.010)/.016,0,1)
    p=broad+(tight-broad)*amount[:,None]
    if code=='RB':
        # The polyline contains a sharp join at T1. Fit the 4-wheel arc,
        # then remeasure it so the inner service lane cannot double back.
        dist=length(p-np.array([-114.,-400.]))
        gate=np.clip((112.-dist)/43.,0,1)
        p+=(smooth(p,12/.25)-p)*(gate*gate*(3-2*gate))[:,None]
    if code=='YM':
        # Remove very short mapping kinks at the west chicane and hotel.
        # Preserve the tangent and braking position outside each window.
        for x,z in ((-148,-369),(206,-581)):
            d=length(p-np.array([x,z]))
            a=np.clip((101.-d)/45.,0,1)
            p+=(smooth(p,7.8/.25)-p)*(a*a*(3.-2.*a))[:,None]
    # Nominal timing lines from the pit layout and the timing documents.
    # At Fuji the standing grid is 307 metres beyond the control line.
    refs={'TC':((-42.65,16.15),2045),'LS':((-325.489,161.822),3602),
          'SZ':((441.877,-55.894),5807),'FJ':((27.233,150.760),4563),
          'BH':((-897.125,269.316),3916),'MN':((-353.1,-467.0),5793),
          'SP':((-360.,822.),7004),'RB':((335.48,-290.558),4326),
          'IM':((453.505,338.684),4909),'YM':((81.1,-222.1),5281),'TK':((-268,-547),6784),'PI':((-47.98,-42.18),4450)}
    target,total=refs[code]
    idx=np.argmin(length(p-target))
    p=np.roll(p,-idx,axis=0)
    p=np.vstack((p,p[0]))
    s=stations(p)
    scale=total/s[-1]
    print('Plan',code,'survey %.2f m, scale %.6f'%(s[-1],scale))
    s*=scale
    p=Spline(s,p*scale,bc_type='periodic')(np.arange(total))
    return data,scale,p

def ideal(p,r,w):
    # Bounded quadratic approximation to minimum bending energy. A light
    # distance term prevents wandering across long straights.
    step=4
    n=len(p); idx=np.arange(0,n,step)
    v=p[idx]; normal=r[idx]
    def energy(a):
        q=v+a[:,None]*normal
        d=np.roll(q,-1,axis=0)+np.roll(q,1,axis=0)-2*q
        e=(d*d).sum()+.000032*(a*a).sum()
        g=2*((np.roll(d,-1,axis=0)+np.roll(d,1,axis=0)-2*d)*normal).sum(axis=1)+.000064*a
        return e,g
    b=w[idx]-1.6
    res=minimize(energy,np.zeros_like(b),jac=True,method='L-BFGS-B',bounds=list(zip(-b,b)),options={'maxiter':480,'ftol':1e-9})
    return smooth(np.interp(np.arange(n),idx,res.x,period=n),4)

class Circuit:
 def __init__(self,code):
    self.code=code;tc=self.tc=code=='TC'
    self.data,self.scale,p=road_shape(code)
    self.p=p
    n=self.n=len(p); s=self.s=np.arange(n)
    self.t=smooth(unit(diff(p)),1.8);self.t=unit(self.t)
    self.r=r=right(self.t)
    self.tree=cKDTree(p)
    self.k=k=smooth(cross(self.t,diff(self.t)),3.8)
    def curve(points,sigma=6):return smooth(interp_loop(s,points,n),sigma)
    if code in ('NN','NG','NE'):
        import eifel
        eifel.configure(self,curve)
    elif code=='YM':
        import marina
        marina.configure(self,curve)
    elif code=='DY':
        import speedway
        speedway.configure(self,curve)
    elif code=='PI':
        import island
        island.configure(self,curve)
    elif code=='TK':
        import metropolis
        metropolis.configure(self,curve)
    elif code in ('BH','MN','SP','RB','IM'):
        from europe import configure
        configure(self,curve)
        from europe import verges
        self.verges=verges(self)
    elif code in ('SZ','FJ'): 
        from east import configure
        configure(self,curve)
    elif tc:
        self.e=curve([(0,1.05),(50,1.2),(96,1.64),(145,3.7),(190,5.55),(218,5.95),(237,5.92),(266,5.45),(320,4.15),(430,1.18),(462,.66),(523,0),(550,.16),(601,1.17),(639,1.72),(673,1.54),(722,.43),(764,-.06),(813,.66),(852,.76),(924,1.68),(958,1.89),(1003,1.29),(1090,1.18),(1200,2.6),(1232,2.6),(1304,1.32),(1350,1.27),(1690,1.27),(1760,1.53),(1886,1.55),(1930,.53),(1958,.4),(2010,.88)],11)
        self.w=curve([(0,8.52),(136,9.14),(180,7.6),(225,6.55),(300,5.05),(533,5.17),(596,5.2),(641,6.42),(691,5.15),(806,5.13),(839,6.7),(905,6.65),(974,5.24),(1160,5.13),(1202,6.48),(1245,5.97),(1293,5.18),(1700,5.13),(1814,5.48),(1903,6.3),(1967,8.6)],10)
        self.bank=curve([(0,.014),(145,.013),(197,.029),(238,.046),(310,.016),(383,.006),(447,-.024),(505,.015),(553,.044),(584,-.045),(607,-.072),(637,-.088),(675,-.073),(733,-.002),(775,.015),(830,.037),(871,.027),(910,0),(973,-.016),(1023,-.012),(1090,.001),(1170,.063),(1213,.097),(1240,.083),(1301,.016),(1650,.014),(1720,.022),(1810,.047),(1934,.031),(2013,.013)],9)
        self.pitSide=1
        self.entry=-347;self.exit=166;self.box=28
        self.pit=curve([(-365,0),(-345,0),(-303,7.6),(-260,10.6),(-143,11),(-92,11.9),(-42,14),(105,14.6),(130,11),(164,0),(211,0)],7)
        self.left=curve([(-180,21),(-64,17),(0,12.4),(131,12.6),(162,16),(204,22),(272,20),(318,14),(436,10),(544,9.5),(576,12),(625,12.8),(682,11.9),(756,9),(824,12.3),(875,11),(972,8.4),(1082,10.5),(1168,16),(1210,18.8),(1260,15.1),(1320,9.3),(1610,9),(1660,14),(1735,27),(1815,29)],9)
        self.right=curve([(-95,9.5),(0,10.05),(115,10.9),(161,12.7),(215,11),(296,10),(397,13.5),(499,12),(560,13),(602,17.6),(642,20),(683,14.6),(739,10),(796,9.3),(855,9.5),(900,12),(935,16.7),(998,11.5),(1044,10),(1124,9.5),(1166,11),(1218,10),(1300,8.2),(1632,8.4),(1706,7.7),(1833,7.3),(1903,8.4)],7)
        self.sectors=[721,1482]
    else:
        f=np.load(SRC/'LS15.npz')
        dem=RegularGridInterpolator((f['x'],f['x']),f['e'].T)
        self.e=smooth(dem(p/self.scale)-229,14)
        # Preserve the measured drop over T8/8A and the blind entry crest.
        segment=np.array([(2340,52.2),(2409,54.5),(2441,54.2),(2465,52.75),(2485,50.35),(2508,46.9),(2534,42.42),(2550,39.55),(2578,36.48),(2631,30.1),(2703,23.35),(2730,21.19),(2760,20.2)])
        blend=np.clip(np.minimum(s-2340,2760-s)/32,0,1)
        self.e=smooth(self.e*(1-blend)+PchipInterpolator(*segment.T)(np.clip(s,2340,2760))*blend,4)
        self.w=curve([(0,6.9),(198,6.45),(380,6.34),(465,7.65),(555,7.2),(660,6.14),(742,6.65),(850,6.1),(1001,6.92),(1150,6.2),(1450,6.45),(1538,6.96),(1662,6.26),(1938,6.2),(1999,6.65),(2090,6.1),(2374,6.14),(2468,6.9),(2565,6.28),(2750,6.65),(2870,6.23),(3000,6.95),(3110,6.04),(3260,6.1),(3293,7.1),(3330,6.75),(3536,6.9)],12)
        self.bank=-.035*np.clip(-k*84,-1,1)+curve([(0,.006),(280,-.007),(460,-.02),(585,-.012),(656,.002),(717,.012),(843,0),(1390,0),(1530,-.022),(1730,.004),(1930,-.006),(1995,-.031),(2170,0),(2431,0),(2509,-.006),(2526,.012),(2614,0),(2712,-.019),(2896,-.002),(3002,.014),(3210,-.006),(3294,.005),(3392,.002)])
        self.pitSide=-1
        self.entry=-479;self.exit=638;self.box=-111
        self.pit=-curve([(-490,0),(-476,0),(-402,9.6),(-347,11.4),(-331,11.1),(-313,10.94),(-296,11.1),(-247,14.0),(-83,15.7),(61,16.5),(168,12),(257,10.2),(393,10.8),(462,12.6),(519,15.3),(560,11.1),(594,7.6),(635,0),(663,0)],5)
        self.left=curve([(-477,11.1),(-430,8),(-352,7.85),(-323,7.75),(-303,7.6),(-270,8.7),(-216,8.55),(94,8.56),(153,8.2),(364,7.9),(458,8.68),(531,8.6),(590,10.6),(659,17),(728,30),(786,41),(862,29),(929,23),(1020,31),(1108,43),(1224,29),(1373,16),(1471,17),(1523,15),(1641,12),(1880,11),(1990,14),(2034,15),(2175,12),(2323,14),(2426,15),(2478,13),(2531,23),(2568,21),(2649,15),(2731,14),(2880,10),(2974,26),(3028,31),(3149,22),(3230,10)],11)
        self.right=curve([(0,13.8),(155,14),(245,18),(365,26),(476,48),(520,56),(602,39),(662,16),(719,13),(795,16),(970,12),(1056,15),(1250,16),(1451,33),(1510,52),(1577,54),(1702,24),(1844,16),(1940,20),(2003,26),(2079,24),(2172,11),(2380,16),(2454,22),(2486,18),(2528,12.5),(2568,15),(2660,27),(2719,37),(2849,33),(2918,18),(2998,14),(3096,13),(3211,22),(3280,30),(3310,30),(3340,17),(3455,13)],10)
        self.sectors=[1121,2384]
    self.line=ideal(p,r,self.w) if code!="DY" else -1.37-.41*smooth(abs(self.k)*304.8,72)
    q=p+r*self.line[:,None]
    v=unit(diff(q))
    self.ik=smooth(cross(v,diff(v))/np.maximum(length(diff(q)),.5),5.5)
    self.gradient=diff(self.e)
    self.pitpath=p+r*self.pit[:,None]
    if code=='SP':
        from europe import pit_link
        pit_link(self)
    if code=='RB':
        from spielberg import inlet
        inlet(self)
    if code=='YM':marina.underpass(self)
    self.pitScale=length(diff(self.pitpath))
 def pos(self,s,a=0,h=0):
    i=np.asarray(s)%self.n
    f=i%1
    j=i.astype(int);l=(j+1)%self.n
    p=self.p[j]+self.r[j]*np.asarray(a)[...,None]
    q=self.p[l]+self.r[l]*np.asarray(a)[...,None]
    xz=p+(q-p)*np.asarray(f)[...,None]
    y=(1-f)*self.e[j]+f*self.e[l]+h-((1-f)*self.bank[j]+f*self.bank[l])*a
    if self.code in ('NN','NE'):
        from eifel import carousel
        y+=carousel((1-f)*self.bank[j]+f*self.bank[l],a)
    if self.code=='DY':
        from speedway import floor
        y=floor((1-f)*self.w[j]+f*self.w[l],(1-f)*self.bank[j]+f*self.bank[l],a)+h
    return np.stack((xz[...,0],xz[...,1],y),axis=-1)
 def export(self):
    table=np.stack([*self.p.T,self.e,*self.t.T,self.k,self.w,self.bank,self.gradient,self.left,self.right,self.pit,self.pitScale,self.line,self.ik],axis=1)
    dest=OUT/(self.code+'.bytes')
    with dest.open('wb') as f:
        f.write(b'SGT3' if hasattr(self,'verges') else b'SGT2')
        f.write(np.array([self.n,self.pitSide,self.entry,self.exit,self.box,*self.sectors],'<i4').tobytes())
        f.write(table.astype('<f4').tobytes())
        if hasattr(self,'link'):
            f.write(np.array([self.linkStart,len(self.link)],'<i4').tobytes())
            f.write(self.link.astype('<f4').tobytes())
        elif hasattr(self,'verges'):
            f.write(np.zeros(2,dtype='<i4').tobytes())
        if hasattr(self,'verges'):f.write(self.verges.tobytes())
    print('mean elev, range',self.e.mean().round(2),np.ptp(self.e).round(2),'max grade',np.max(np.abs(self.gradient)).round(3))
    print('pit geometry',self.pitScale.min().round(2),self.pitScale.max().round(2),'min width',np.minimum(self.left-self.w,self.right-self.w).min().round(3))
    from scipy.signal import find_peaks
    for i in find_peaks(abs(self.k),distance=43,prominence=.0019)[0]:
        print('%4dm R%6.1f w%5.1f bank%5.2f height%5.1f line%5.1f'%(i,1/self.k[i],self.w[i]*2,self.bank[i]*100,self.e[i],self.line[i]))
    for b in self.data['objects']:
        if b['kind']=='building' and (b['type']=='grandstand' or b['id'] in [116929401,815813107,815813108,116929405,639859961,639859962]):
            ps=np.array(b['points'][:-1])*self.scale
            _,index=self.tree.query(ps); offset=((ps-self.p[index])*self.r[index]).sum(axis=1)
            print('Object',b['id'], 's',index.min(),index.max(),'offset %.1f to %.1f'%(offset.min(),offset.max()))
if __name__=='__main__':
 for code in (sys.argv[1:] or ['TC','LS']):
    t=Circuit(code);t.export()
