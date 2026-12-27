"""Spielberg four-wheel course. Source positions © OpenStreetMap contributors.
Use calibrated local heights at the ten turns. The public DEM also samples
the roofs of the pit building, stands and the trees near the perimeter.
All crossfalls and widths are local estimates. Sources in Docs/Sources.md.
"""
from survey import *
from scipy.ndimage import minimum_filter1d
def configure(c,curve):
    c.pitSide=1
    c.entry,c.exit,c.box=-475,600,100
    c.sectors=[1398-170,3105-60]
    # Relative to the low part of the home straight. Approximate a 65 m
    # climb from the control line, with the crest just after the hairpin.
    s,z=np.array([(0,0),(119,.36),(244,1.87),(384,7.94),(451,13.8),
        (510,16.29),(621,17.75),(780,18.52),(936,21.31),(1076,27.34),
        (1191,36.4),(1284,46.82),(1371,57.09),(1436,63.67),(1480,65),
        (1612,61.04),(1774,53.45),(1924,49.06),(2083,42.13),(2201,36.47),
        (2274,31.67),(2405,28.18),(2585,31.09),(2690,30.94),(2791,25.94),
        (2927,14.38),(3021,11.96),(3162,13.72),(3308,17.35),(3501,22.36),
        (3644,23.5),(3772,19.95),(3913,11.14),(4011,6.11),(4126,2.48),
        (4248,.29),(4326,0)]).T
    c.e=smooth(Spline(s,z,bc_type='periodic')(c.s),16)
    c.e=(c.e-min(c.e))*65/np.ptp(c.e)
    c.w=curve([(0,7.55),(305,7.53),(398,8.02),(460,7.82),(526,6.61),
        (819,6.33),(1134,6.32),(1330,7.57),(1397,8.33),(1466,6.9),
        (1580,6.35),(2020,6.4),(2162,7.36),(2214,7.34),(2278,6.5),
        (2523,6.2),(2665,6.52),(2771,6.4),(2986,6.55),(3172,6.29),
        (3544,6.33),(3721,6.4),(3781,6.68),(3926,6.7),(4012,7.16),(4150,7.5)])
    c.bank=curve([(0,.009),(283,.011),(391,.018),(463,.039),(556,.017),
        (726,.009),(975,-.008),(1110,-.017),(1240,-.003),(1369,.022),(1412,.017),
        (1462,.012),(1703,.019),(2030,-.006),(2138,.008),(2224,.027),(2324,.03),
        (2461,.017),(2540,-.006),(2668,-.026),(2773,-.047),(2860,-.016),
        (3053,-.009),(3115,-.021),(3177,.014),(3294,.03),(3617,.016),(3781,.047),
        (3884,.014),(4002,.029),(4076,.016)],13)
    # Prevent the normal-offset compression of the hairpin from turning
    # its inner kerb into a ramp. Preserve the total rise, moving part of
    # the climb towards the approach and the rest to the crest.
    j=np.arange(811,1530)
    q=diff(c.p)+diff(c.r)*c.w[:,None]
    limit=.118*length(q)+c.w*diff(c.bank)
    low=minimum_filter1d(limit,10,mode='wrap')
    grd=diff(c.e)
    allowed=smooth(low,3)
    excess=np.maximum(grd-allowed,0.)
    capacity=np.minimum((allowed-grd)[j],.022)*(np.sin(np.pi*(j-811)/719)**2)
    capacity=np.maximum(capacity,0.)
    change=-excess[j]+capacity*excess[j].sum()/capacity.sum()
    c.e[j]+=np.cumsum(change)-.5*change
    c.pit=curve([(-504,0),(-476,0),(-436,10.9),(-397,12.1),(-332,12.4),
        (-282,12.6),(-233,13.4),(-178,14.2),(-140,14.3),(249,14.3),(305,13.1),
        (377,12.49),(432,12.13),(460,12.41),(494,12.13),(526,7.18),
        (564,3.48),(600,0),(633,0)],6)
    c.left=curve([(0,14),(285,14),(361,22),(419,47),(469,53),(547,23),(827,19),
        (1007,21),(1100,19),(1278,27),(1371,76),(1416,88),(1490,32),(1640,19),
        (1986,20),(2120,49),(2204,82),(2281,76),(2377,42),(2507,20),(2676,16),
        (2917,14),(3102,16),(3235,32),(3310,36),(3412,16),(3611,17),(3720,36),
        (3815,54),(3919,32),(4032,46),(4119,38),(4211,17)],11)
    c.right=curve([(0,10.25),(294,10.33),(426,9.65),(455,9.43),(489,9.58),
        (538,14),(633,18),(997,23),(1151,40),(1294,18),(1412,12),
        (1488,13),(1635,18),(1994,20),(2209,13),(2399,14),(2577,32),
        (2687,53),(2793,62),(2902,38),(2980,37),(3119,49),(3229,21),
        (3314,16),(3590,15),(3773,14),(3847,16),(3919,10.55),(4003,10.24),
        (4066,10.45),(4224,10.29)],8)

def inlet(c):
    # The pit entry follows its own line on the inside of the last turn.
    # A parallel curve would fold back where the offset exceeds the radius.
    a,b=-434,-174
    p=c.pos(c.s,c.pit)
    guide=np.concatenate([p[a-8:a+1:4,:2],np.array(c.data['pit'][4:15])*c.scale,p[b:b+9:4,:2]])
    u=stations(guide)
    seg=Spline(u,guide)
    s=np.arange(a,b+1)
    v=Spline([a,b],[u[2],u[-3]],bc_type=((1,1.),(1,1.)))(s)
    xy=seg(v)
    z0,z1=p[a,2],p[b,2]
    z=Spline([u[2],u[-3]],[z0,z1],bc_type=((1,(z0-p[a-4,2])/4),(1,(p[b+4,2]-z1)/4)))(v)
    w=np.clip(np.minimum(s-a,b-s)/24.,0,1)
    w=w*w*(3-2*w)
    z=z*w+p[s,2]*(1-w)
    c.linkStart,c.linkEnd=a,b
    c.link=np.c_[xy,z,c.bank[s]*(1-w)]
    c.pitpath[s]=xy
