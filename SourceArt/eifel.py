"""Nürburgring Nordschleife, GP and 24 h. All share a common local survey frame.
See eifel_data.py for the map and DGM1 sources. East, north, NHN minus 440 m.
"""
from functools import lru_cache
from scipy.ndimage import maximum_filter1d,minimum_filter1d,median_filter
from survey import *

@lru_cache(None)
def terrain():
    with np.load(SRC/'Eifel.npz') as d:
        lookup=np.full((160,160),-1,np.int32)
        lookup[tuple(d['key'].T)]=np.arange(len(d['key']))
        a=np.cumsum(d['close'],axis=-1,dtype=np.int32).astype('f')/64
        land=np.cumsum(d['land'],axis=-1,dtype=np.int32).astype('f')/16
    return lookup,a,land

def dem(p,detail=True):
    p=np.asarray(p)
    xy=p.reshape(-1,2)+[4000.,3000.]
    lookup,tiles,land=terrain()
    def sample(xy,fn):
        x,y=xy.T
        i=x.astype(int);j=y.astype(int)
        fl=x-i;fr=y-j
        return (1-fr)*((1-fl)*fn(i,j)+fl*fn(i+1,j))+fr*((1-fl)*fn(i,j+1)+fl*fn(i+1,j+1))
    def coarse(at):
        return sample(np.clip(at/5-.5,0,1998.99999),lambda x,y:land[y,x])
    def tex(x,y):
        b=lookup[x//64,y//64]
        v=tiles[b,y%64,x%64]
        mask=b<0
        if mask.any():v[mask]=coarse(np.column_stack((x[mask],y[mask]))+.5)
        return v
    h=sample(np.clip(xy-.5,0,9998.999),tex) if detail else coarse(xy)
    return h.reshape(p.shape[:-1])

def layout(data):
    q=np.asarray(data['centerline'])
    total=data['metres']
    # Filter digitisation noise using short kernels in hairpins and a
    # broader kernel along the long straights. Re-time to surveyed length
    # without scaling the plan: all three align with the same DEM pixels.
    d=stations(q)
    u=np.arange(0,d[-1],.5)
    p=np.column_stack([np.interp(u,d,x) for x in q.T])
    tight=smooth(p,10);wide=smooth(p,23)
    t=unit(diff(tight))
    sharp=smooth(np.clip((abs(cross(t,diff(t)))*2-.004)/.018,0,1),28)
    p=wide+(tight-wide)*sharp[:,None]
    if data['code']=='NE':
        # Yokohama-S connector: the estimated map kinks before the
        # left turn. Round just the crown of the pin, preserving T1.
        k=np.clip((48.-length(p-[-554.,-402.]))/24,0,1)
        p+=(smooth(p,18)-p)*(k*k*(3.-2.*k))[:,None]
    ix=np.argmin(length(p-data['control']))
    p=np.roll(p,-ix,axis=0)
    p=np.r_[p,p[:1]]
    d=stations(p)
    p=Spline(d*total/d[-1],p,bc_type='periodic')(np.arange(total))
    return data,1.,p

def roadbed(p,r):
    # DGM1 is bare earth. Underpasses survive, bridge decks do not. Detect
    # both abutments (rare >26% jumps) and span each cut with a cubic
    # constrained by the average approach & departure gradients.
    from scipy.ndimage import label,find_objects
    h=dem(p)
    b=(dem(p-r*2.8)-dem(p+r*2.8))/5.6
    for (sl,) in find_objects(label(maximum_filter1d(abs(diff(h))>.26,38))[0]):
        a=sl.start+6;z=sl.stop-7
        u=np.arange(a,z)
        h[u]=Spline([a,z],h[[a,z]],bc_type=((1,(h[a]-h[a-10])*.1),(1,(h[z+10]-h[z])*.1)))(u)
        b[u]=np.interp(u,[a,z],b[[a,z]])
    # A soft radius in the vertical plane is necessary at LIDAR tile
    # boundaries. Keep plant crossings, the Foxhole dip and Flugplatz crest.
    return smooth(h,7.6),smooth(median_filter(np.clip(b,-.212,.142),size=7,mode='wrap'),7.8)

def safe_offsets(c):
    # Compute the medial axis only in neighbourhoods close enough to
    # restrict the verge. The longest loop is 25 km, avoid an N² matrix.
    from scipy.ndimage import minimum_filter1d
    for sign,edge in ((1,c.right),(-1,c.left)):
        limit=np.full(c.n,128.)
        for start in range(0,c.n,512):
            sel=slice(start,start+512)
            p=c.p[sel]
            dist,idx=c.tree.query(p,k=288,distance_upper_bound=126.)
            delta=c.p[np.minimum(idx,c.n-1)]-p[:,None,:]
            d=np.einsum('ijk,ik->ij',delta,c.r[sel])*sign
            limit[sel]=np.min(np.where(dist>2.5,dist**2/(2*np.maximum(d,1.e-6)),999.),axis=1)
        lim=limit*.94-.34
        safe=smooth(minimum_filter1d(lim,7,mode='wrap'),4)
        edge[:]=np.clip(smooth(np.minimum(edge,safe),3),c.w+1.35,lim)
        assert np.all(edge>c.w+1.16),(c.code,sign,np.argmin(edge-c.w),np.min(edge-c.w))

# Run-off in the wooded sections is generally a narrow grass margin
# bounded by twin or triple rails. Surveyed broad outside traps replace it.
north_traps=[(-1,200,315,2), (1,890,1008,2.6),(-1,2240,2460,2.7),
    (1,3590,3735,2.),(-1,3795,4045,2.2),(1,4910,5060,2.45),
    (1,5170,5320,1.85),(-1,5300,5390,1.7),(1,6180,6315,1.6),
    (-1,6465,6680,1.9),(1,7430,7540,2.2),(-1,8870,9100,2.3),
    (-1,11510,11760,1.6),(1,12580,12695,1.55),(1,12775,12908,2.2),
    (-1,12910,13140,1.8),(1,14030,14150,1.7),(-1,14250,14365,1.6),
    (-1,14410,14592,1.7),(1,14690,14880,1.6),(-1,15260,15500,1.8),
    (-1,16555,16685,1.8),(1,16725,16870,1.7),(-1,17270,17540,1.6),
    (-1,20575,20695,2.4)]
gp_traps=[(-1,540,720,4.),(1,735,952,5.6),(1,963,1163,4.2),(-1,1140,1270,4.5),
 (1,1578,1714,4.5),(-1,1740,1956,3.3),(-1,2290,2560,3.85), (1,2770,2898,5.1),
 (1,3300,3536,4.),(-1,3557,3731,3.2),(1,4410,4579,2.4),(-1,4788,4967,2.7)]

def nord(c):
    idx,width=np.array(c.data['width']).T
    raw=np.array(c.data['centerline'])[idx.astype(int)]
    st=c.tree.query(raw)[1];order=np.argsort(st)
    c.w=smooth(np.clip(np.interp(c.s,st[order],width[order],period=c.n)*.5,3.94,5.83),22)
    c.left=c.w+2.82+1.66*np.clip(84*c.k,0,1)
    c.right=c.w+2.9+1.68*np.clip(-89*c.k,0,1)
    # The Nürburgring carousels use a concrete shelf cut into the inside
    # of the road. Keep space for a flatter outer line.
    for a,b,width in [(12040,12194,5.4),(16955,17092,5.15),(17810,19977,5.76)]:
        g=smooth(((c.s>a)&(c.s<b)).astype(float),22)
        c.w+=(width-c.w)*g
        c.left=np.maximum(c.left,c.w+2.34)
        c.right=np.maximum(c.right,c.w+2.44)
    for d,a,b,v in north_traps:
        dst=c.right if d==1 else c.left
        t=np.clip((c.s-a)/(b-a),0,1)
        dst+=(16 if a in (3795,14410) else 8.8)*np.sin(t*np.pi)**1.4
        c.verges[a:b,1 if d==1 else 0]=v
    # Additional shoulders at the spectator mounds and tourist gate.
    for d,a,b,g in [(1,18447,19030,5.7),(-1,18630,19120,4.0),(-1,14000,14660,2.2),
                    (-1,2275,2650,3.6),(-1,17640,19320,1.7),(1,3610,4035,2.1)]:
        (c.right if d==1 else c.left)[a:b]+=smooth(((c.s>=a)&(c.s<b)).astype(float),38)[a:b]*g
    c.left=smooth(c.left,10);c.right=smooth(c.right,10)
    c.entry,c.exit,c.box=-165,244,48
    c.sectors=[6896,13785]

def grand(c,curve):
    c.w=curve([(-518,6.34),(-279,6.34),(-154,7.19),(0,7.55),(422,7.5),
        (566,8.7),(610,7.7),(636,6.41),(662,6.85),(715,7.8),(772,6.3),(976,6.1),
        (1066,6.76),(1176,6.32),(1199,6.04),(1333,6.14),(1500,6.5),(1755,6.36),
        (1970,6.1),(2251,6.29),(2430,6.85),(2618,6.3),(2867,6.24),(3103,6.1),
        (3340,6.5),(3400,6.46),(3580,6.1),(3780,6.06),(4215,6.81),(4450,6.55),
        (4508,5.58),(4565,5.53),(4636,6.21),(4735,6.15),(4923,6.26)],8)
    c.left=curve([(0,10.35),(280,10.14),(430,13.7),(500,20),(530,24),(571,31),(615,41),(636,54),(657,62),(704,28),(737,14),
        (801,13),(976,15),(1080,16),(1140,32),(1200,46),(1256,29),(1402,16),(1446,18),(1634,15),
        (1750,37),(1800,33),(1834,32),(1860,46),(1900,43),(2047,16),(2240,22),(2284,27),(2325,28),(2390,27),(2420,29),(2440,39),(2463,65),(2544,50),
        (2649,25),(2810,19),(2970,46),(3092,24),(3245,14),(3401,16),(3502,31),(3625,47),
        (3786,29),(3934,15),(4123,24),(4344,14),(4444,14),(4524,12),(4583,27),(4655,20),
        (4732,19),(4840,36),(4884,42),(4969,23),(5046,11.22)],12)
    c.right=curve([(0,9.33),(335,9.36),(428,14.55),(519,11.2),(574,11.54),(636,9.35),(698,16),
        (798,35),(894,44),(984,38),(1088,49),(1154,21),(1206,11),(1274,22),(1470,38),
        (1600,42),(1680,53),(1761,27),(1850,13),(1960,20),(2130,15),(2340,17),(2466,20),
        (2597,19),(2736,35),(2812,52),(2911,29),(3058,16.5),(3185,13),(3298,30),(3420,53),
        (3514,39),(3642,16),(3836,14),(4041,12),(4210,16),(4351,27),(4498,53),
        (4567,14.4),(4680,10.7),(4770,9.6),(4864,9.13),(4970,9.22)],10)
    for d,a,b,v in gp_traps:c.verges[a:b,1 if d==1 else 0]=v
    c.verges[520:742,0]=-999.
    c.verges[740:975,1]=-999.
    c.verges[3304:3495,1]=-999.
    c.entry,c.exit,c.box=-507,510,186
    c.sectors=[1712,3481]

@lru_cache(None)
def reference(code):
    from types import SimpleNamespace
    data,_,p=layout(json.loads((SRC/(code+'.json')).read_text()))
    c=SimpleNamespace(p=p,data=data,k=smooth(cross(unit(diff(p)),diff(unit(diff(p)))),3.8),n=len(p),
        s=np.arange(len(p)),tree=cKDTree(p),verges=np.full((len(p),2),999.,dtype='<f4'))
    if code=='NN':nord(c)
    else:grand(c,lambda pts,sig:smooth(interp_loop(c.s,pts,c.n),sig))
    return c

def enduro(c,curve):
    # Transfer the surveyed verges cross-route in position space, never
    # by adding a fixed number of metres to every Nordschleife station.
    s=c.s
    n=reference('NN');g=reference('NG')
    dn,ni=n.tree.query(c.p);dg,gi=g.tree.query(c.p)
    use=(s>4360)&(s<c.n-360)
    for field in ('w','left','right'):
        setattr(c,field,smooth(np.where(use,getattr(n,field)[ni],getattr(g,field)[gi]),3))
    c.verges[:]=np.where(use[:,None],n.verges[ni],g.verges[gi])
    def replace(a,b,w,l,r):
        weight=smooth(((s>=a)&(s<b)).astype(float),10)
        for x,v in ((c.w,w),(c.left,l),(c.right,r)):x+=(v-x)*weight
        c.verges[a:b]=999.
    replace(671,917,6.28,17.1,19.5)
    replace(3972,4099,6.26,16.2,22.6)
    replace(4246,4408,5.8,9.64,11.7)
    replace(c.n-385,c.n-161,6.16,10.87,9.7)
    c.entry,c.exit,c.box=-395,509,186
    c.sectors=[8610,17113]

def configure(c,curve):
    c.e,c.bank=roadbed(c.p,c.r)
    c.verges=np.full((c.n,2),999.,dtype='<f4')
    if c.code=='NN':nord(c)
    elif c.code=='NG':grand(c,curve)
    else:enduro(c,curve)
    c.pitSide=1
    if c.code=='NN':
        c.pit=curve([(-185,0),(-165,0),(-154,1.8),(-142,5.6),(-126,8.94),(-91,9.06),
            (-42,9.2),(4,9.31),(89,9.41),(137,9.13),(177,8.83),(203,7.85),(217,6.71),
            (239,.5),(244,0),(265,0)],5)
        c.right[-130:]=5.92;c.right[:205]=5.95
        c.w[-115:]=4.32;c.w[:207]=4.32
        c.right=smooth(c.right,10);c.w=smooth(c.w,10)
    else:
        approach=[(-549,0),(-505,0),(-482,1.1),(-452,5.47),(-415,9.4),(-390,11.68),
                  (-342,12.17),(-316,12.87),(-265,13.12),(-210,13.74)] if c.code=='NG' else [
                  (-423,0),(-395,0),(-371,1.6),(-339,5.2),(-302,9.69),(-277,12.3),(-220,14.0)]
        c.pit=curve(approach+[(-113,14.76),(-91,15.),(-61,16.7),(-36,16.4),(-7,15.22),
                  (59,14.96),(276,14.43),(357,15.14),(382,15.1),(409,12.65),
                  (445,9.1),(474,5.12),(504,.38),(511,0),(544,0)],6)
        c.right[-204:]=9.39;c.right[:400]=9.39
        c.right=smooth(c.right,7)
    c.verges[c.entry:,1]=-999.;c.verges[:c.exit,1]=-999.
    safe_offsets(c)

def carousel(bank,a):
    # A smoothly joined cross-section measured at offsets from the centre.
    # The inside is slightly flatter below the bowl, the concrete ribbon
    # runs up to the shallower outside. Only the two Eifel bowls reach -15%.
    k=np.clip((-bank-.134)/.059,0,1)
    g=np.clip(a+4.4,0,4.4)/4.4
    return k*np.where(a<0,-.196*np.sin(g*np.pi)**2,-.054*np.minimum(a,5.2))
