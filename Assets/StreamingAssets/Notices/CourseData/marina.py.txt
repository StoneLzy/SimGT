"""Abu Dhabi, 2021+ configuration. Horizontal source © OpenStreetMap contributors.
Stationing and split offsets from the FIA event plan. Local elevation profile,
lane widths, runoff, crossfall and underground depth are fitted estimates.
"""
from survey import *
from europe import limit_edges

def configure(c,curve):
    c.pitSide=1
    c.entry,c.exit,c.box=-275,882,122
    c.sectors=[1483-205,3693-100]
    # The highest point is in the sweeping third turn. Keep the pits
    # nearly level. Landward grades and the fall to the yacht basin ease
    # well before the braking zones.
    s,z=np.array([(0,.32),(319,.36),(407,.55),(508,1.19),(550,2.1),(640,5.82),
        (747,9.28),(861,10.7),(939,10.11),(1080,6.2),(1240,2.48),
        (1380,1.45),(1489,1.21),(1641,1.62),(1927,2.92),(2270,2.63),
        (2648,.74),(2751,.56),(3053,.7),(3441,.68),(3693,.45),(3813,.47),
        (3926,.33),(4107,.16),(4219,.01),(4322,.16),(4475,.14),(4660,.28),
        (4957,.41),(5134,.34),(5281,.32)]).T
    c.e=smooth(Spline(s,z,bc_type='periodic')(c.s),13)
    c.e=(c.e-c.e.min())*10.7/np.ptp(c.e)
    c.w=curve([(0,7.65),(319,7.68),(400,7.29),(516,6.62),(666,6.25),
        (840,6.45),(1080,6.62),(1297,7),(1401,8.53),(1482,9.83),
        (1526,7.54),(1593,6.46),(2410,6.47),(2593,7.4),(2667,6.51),
        (2732,6.46),(2880,6.88),(3439,6.48),(3617,7.72),(3722,8.75),
        (3841,8.13),(3920,6.47),(4076,6.57),(4245,6.56),(4382,6.5),
        (4593,6.56),(4822,6.35),(4920,6.61),(5090,6.72),(5206,7.57)],11)
    c.bank=curve([(0,.006),(278,.005),(392,-.012),(495,-.006),(649,-.027),
        (759,-.003),(871,.025),(942,.014),(1040,-.016),(1230,.006),
        (1409,-.009),(1481,-.017),(1582,.004),(2319,.006),(2619,-.007),
        (2668,-.018),(2732,.014),(2876,-.012),(3308,.002),(3554,-.007),
        (3644,-.046),(3720,-.066),(3821,-.057),(3903,-.019),(3981,.004),
        (4114,.019),(4248,.014),(4382,.017),(4494,-.013),(4610,-.022),
        (4800,.005),(4911,.018),(5053,.002),(5135,.017),(5233,.006)],14)
    c.left=curve([(0,14.9),(255,14.8),(377,13.4),(511,10.14),(592,10.63),
        (654,14.7),(703,17.3),(814,23.3),(874,32.6),(953,26),(1046,14.1),
        (1219,16),(1360,16.2),(1475,17.7),(1551,14.7),(2300,14.7),(2561,16.3),
        (2655,14.7),(2715,34.5),(2805,26),(2878,12.75),(3041,14.6),(3380,21.2),
        (3590,16.45),(3796,17),(3906,19.6),(4109,21.75),(4220,25.4),
        (4376,21.7),(4418,16.2),(4464,11.45),(4512,13.41),(4601,14.9),
        (4716,13.1),(4857,18.5),(4931,26.4),(5020,16),(5118,32.4),(5221,16.8)],12)
    c.right=curve([(-128,10.46),(0,10.78),(271,10.98),(340,10.28),(354,10.48),(367,10.77),(380,25.9),
        (403,45.2),(494,24),(623,39.6),(722,31.4),(835,16.1),(949,23.5),
        (1040,41),(1125,30.8),(1295,21.3),(1383,30.2),(1495,48.6),
        (1582,20.8),(1790,13.8),(2371,14.9),(2519,21.8),(2634,44.4),
        (2673,32.5),(2725,12.3),(2803,20.2),(2886,31.8),(2930,19.1),
        (3145,13.7),(3495,18.45),(3612,31.6),(3730,49.23),(3807,36.8),
        (3920,17.5),(4106,12.7),(4247,12.36),(4382,11.35),(4451,16.6),
        (4491,19.5),(4605,26.4),(4707,13.4),(4900,12.2),(5054,12.4),(5116,10.94)],10)
    limit_edges(c)
    # Full asphalt safety aprons. The median at T5 is necessarily narrow
    # on this layout. No invisible gravel penalty across a paved shoulder.
    c.verges=np.full((c.n,2),-999.,dtype='<f4')
    c.pit=curve([(-298,0),(-272,0),(-245,4.38),(-193,5.53),(-183,6.6),
        (-171,10.47),(-154,14.02),(-135,14.31),(-25,14.74),(44,15.27),
        (246,15.82),(304,15.14),(337,14.64),(386,0),(581,0),(687,-17),
        (718,-15.52),(747,-12.64),(771,-9.7),(804,-8.15),
        (834,-6.6),(861,-2.22),(881,0),(910,0)],4.3)


def underpass(c):
    # The exit turns *under* the corner and emerges on the driver's left.
    # A signed lateral offset from the circuit alone would cut straight
    # over the kerb and through the side of the turn-one grandstand.
    a,b=292,744
    ref=c.pos(c.s,c.pit)
    pts=np.array(c.data['pit'])*c.scale
    guide=np.vstack([ref[a-8:a+1:4,:2],pts[19:49],ref[b:b+9:4,:2]])
    u=stations(guide)
    travel=Spline(u,guide)
    dist=u[-3]-u[2]
    loc=np.arange(a,b+1)
    along=Spline([a,b],[0,dist],bc_type=((1,1.),(1,1.)))(loc)
    xy=travel(along+u[2])
    # A 5.9 m depression gives the tunnel a 4.4 m clear bore under
    # the track. Blend back to the grade and crossfall of the uphill exit.
    d,i=c.tree.query(xy)
    lateral=((xy-c.p[i])*c.r[i]).sum(axis=1)
    projection=i+((xy-c.p[i])*c.t[i]).sum(axis=1)
    ease=lambda x:np.clip(x,0,1)**2*(3.-2.*np.clip(x,0,1))
    drop=5.92*ease((along-3.)/92.)*ease((276.-along)/119.)
    plane=c.pos(projection,lateral)[:,2]
    join=ease((along-12.)/58.)*ease((dist-42.-along)/48.)
    base=np.interp(along,[0,130,185,289,370,dist],[.35,.35,.39,2.25,5.1,ref[b,2]])
    z=plane+join*(base-plane)-drop
    z[:5]=ref[a:a+5,2]-drop[:5]
    z[-5:]=ref[b-4:b+1,2]
    bank=np.interp(projection,c.s,c.bank)*(1.-join)
    c.linkStart,c.linkEnd=a,b
    c.link=np.c_[xy,z,bank]
    c.pitpath[loc]=xy
    c.travel=along
    assert np.min((plane-z)[d<10.5])>5.,'inadequate tunnel clearance'

