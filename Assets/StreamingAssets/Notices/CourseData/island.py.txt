"""Four-wheel racing configuration of Phillip Island, Victoria.
The control line fixes station zero. The fast lane leaves T11 on the inside,
meets the garage ribbon before control, then uses the short car exit.
Plan © OpenStreetMap contributors. Relief © State of Victoria (Vicmap).
See Docs/Sources.md for survey and competition references.
"""
from survey import *
from europe import limit_edges

def configure(c,curve):
    c.pitSide=-1
    c.entry,c.exit,c.box=-758,144,-175
    c.sectors=[1543,3266]
    dem=np.load(SRC/'PI14.npz')
    height=RegularGridInterpolator((dem['x'],dem['x']),dem['e'].T/16)
    raw=height(c.p/c.scale)
    # Suppress sub-cell grade changes without flattening the blind crest
    # at Lukey Heights or the descent into the tight right-hand hairpin.
    c.e=smooth(raw,26)
    c.w=curve([(-361,6.25),(-315,6.54),(255,6.55),(453,6.28),(617,6.31),
        (749,6.21),(899,6.43),(1112,6.5),(1264,6.1),(1650,6.19),(1828,6.36),
        (1891,6.77),(1937,6.29),(2069,6.15),(2171,6.38),(2278,6.14),(2622,6.08),
        (2932,6.23),(3085,6.27),(3170,6.15),(3328,6.52),(3372,6.45),(3470,6.21),
        (3646,6.12),(3771,6.31),(3975,6.38)],14)
    # Crossfalls estimated from the verge elevations and the direction
    # of the cambered corners. The metre stations are shared by physics.
    c.bank=curve([(0,.009),(342,.013),(518,.023),(599,.038),(671,.032),
        (761,.002),(859,-.017),(953,-.042),(1056,-.035),(1132,-.023),(1296,-.011),
        (1511,-.029),(1630,-.027),(1795,-.009),(1854,.012),(1901,.026),(1954,.011),
        (2054,.007),(2132,-.015),(2195,-.043),(2287,-.023),(2466,-.029),(2544,-.013),
        (2653,.013),(2737,.027),(2833,.006),(2961,-.024),(3031,-.037),(3142,-.015),
        (3221,.002),(3307,.014),(3340,.027),(3394,.011),(3461,-.018),(3539,-.026),
        (3656,-.015),(3803,-.033),(3911,-.035),(4020,-.023),(4144,-.001),(4276,.009)],18)
    c.left=curve([(0,8.28),(55,8.28),(166,11.83),(293,17),(428,28),(507,51),
        (592,75),(701,58),(788,28),(896,22),(969,21),(1119,24),(1266,22),
        (1485,23),(1650,19),(1763,22),(1854,44),(1899,72),(1935,52),(2018,31),
        (2120,26),(2254,19),(2427,24),(2608,28),(2716,49),(2778,52),(2899,25),
        (3026,24),(3174,28),(3261,38),(3343,68),(3396,33),(3472,22),(3596,18),
        (3666,15),(3733,9.5),(3794,9.6),(4025,9.65),(4102,8.76),(4161,8.28)],13)
    c.right=curve([(0,14.8),(278,19),(412,23),(592,21),(714,24),(845,41),(946,58),
        (1034,66),(1139,64),(1247,28),(1387,26),(1521,47),(1623,58),(1707,57),
        (1813,34),(1900,16),(1971,18),(2053,23),(2154,57),(2204,67),(2326,49),
        (2423,31),(2538,30),(2629,22),(2757,20),(2832,26),(2934,54),(3040,61),
        (3142,48),(3216,28),(3351,16),(3394,23),(3493,42),(3566,51),(3639,40),
        (3694,32),(3803,48),(3895,67),(3994,63),(4081,53),(4160,36),(4297,19)],14)
    limit_edges(c)
    # Measured service centreline normalized to nearest station. Move the
    # fast lane away from the wall just before the merge, keeping 3.7 m
    # between the moving lane and each team's servicing bay.
    c.pit=-curve([(-802,0),(-758,0),(-730,5.9),(-716,8.51),(-699,13.43),
        (-679,19.22),(-662,24.2),(-642,30.29),(-623,37.8),(-594,48.8),
        (-568,55.5),(-538,59),(-503,58.7),(-457,50.27),(-427,39.17),
        (-400,29.25),(-375,19.37),(-357,14.6),(-342,13.23),(-321,12.62),
        (-84,12.24),(-44,12.24),(25,12.13),(54,10.34),(112,3.52),(144,0),(192,0)],9)
    v=c.verges=np.full((c.n,2),999.,dtype='<f4')
    for j,a,b,grass in [(0,464,775,4.7),(1,834,1214,4.24),(1,1444,1758,5.11),
        (0,1847,1971,3.9),(1,2114,2376,3.57),(0,2663,2879,5.1),
        (1,2889,3198,4.5),(0,3267,3414,4.8),(1,3449,3624,4.74),(1,3760,4146,4.48)]:
        v[a:b,j]=grass
    trap_sections(c)
    v[-767:,0]=v[:164,0]=-999.


def trap_sections(c):
    # On the Island the grass between edge paint and pea gravel is wide,
    # and the shape of each bed is quite different. Intersect the surveyed
    # outlines along actual station normals, then filter the joins.
    import shapely as shp
    from scipy.ndimage import maximum_filter1d
    traps=shp.union_all([shp.Polygon(np.asarray(o['points'])*c.scale).buffer(0)
        for o in c.data['objects'] if o['type']=='sand'])
    for j,side in enumerate((-1,1)):
        rim=c.left if j==0 else c.right
        a=c.p+c.r*(side*c.w)[:,None]
        b=c.p+c.r*(side*(rim-.38))[:,None]
        crosscuts=shp.linestrings(np.stack((a,b),axis=1))
        beds=shp.intersection(crosscuts,traps)
        depth=shp.length(beds)
        start=shp.distance(shp.points(a),beds)
        # Reject tangencies, keep any surveyed wide grass shoulders.
        ok=(depth>1.31)&(start<rim-c.w-1.1)
        x=np.where(ok,start,0.)
        blend=smooth(x,3.)/np.maximum(.001,smooth(ok.astype(float),3.))
        keep=maximum_filter1d(ok,7,mode='wrap')
        c.verges[keep,j]=np.clip(blend[keep],2.56,42)
        print('Sampled gravel',j,'survey',np.count_nonzero(ok),'m, total',np.count_nonzero(c.verges[:,j]<100),'m')

