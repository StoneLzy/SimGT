"""Service terraces and low-impact detail for the Blender track facilities."""
import numpy as np
from geometry import Vector,Z,tone
from circuits import Local

IVORY=0xe6e2d9
RUNNER=0x3c444b
GLASS=0x273d49
RUBBER=0x222427
SEAL=0x373838
SILVER=0xacb1af
RED=0xb62220
STEEL=0x797f81
PAINT=[0xddded5,0x35475c,0xab302e,0x2f4246,0x375777,0x737068,0xc9d0ce,0xbb652d]

def carrier(g,m,l,tint,bus=False):
    # Forward and aft axle groups are modelled as recessed black bands:
    # at typical 100–400 m distance a chrome wheel is a subpixel feature.
    white=IVORY
    stripe=tint if bus or g.random.random()<.67 else RUNNER
    panel=white if g.random.random()<.81 else tone(stripe,1.21)
    cab=white if g.random.random()<.48 else stripe
    length=9.9 if bus else 13.2
    top=3.35 if bus else 3.94
    l.box(m,0,.11,.71,1.8,length+1.2,.61,RUNNER)
    for y in (-length*.35,length*.42):
        l.box(m,0,y,.319,2.31,2.41 if y<0 else 1.28,1.05,RUBBER)
    l.box(m,0,0,(top+.77)*.5,2.52,length,top-.77,panel)
    l.box(m,0,-.22,.84,2.57,length-.4,.42,stripe)
    l.box(m,0,-.27,top-.54,2.56,length-.64,.36 if not bus else .91,stripe)
    l.box(m,0,0,top,2.58,length+.09,.153,white)
    l.box(m,0,-length*.5-.04,1.93,2.16,.14,2.4,SILVER)
    l.box(m,0,-length*.5-.13,.759,1.91,.124,.167,RED)
    if bus:
        l.box(m,0,0,top-.69,2.59,length-.66,.92,GLASS)
        l.box(m,0,0,top+.194,1.44,4.,.34,SILVER)
        l.box(m,0,length*.5+.081,2.39,2.265,.19,1.33,GLASS)
    else:
        nose=length*.5+1.61
        l.box(m,0,nose,.33,2.29,1.08,.98,RUBBER)
        l.box(m,0,nose,1.49,2.46,2.32,1.79,cab)
        l.box(m,0,nose,2.629,2.42,2.021,1.11,GLASS)
        l.box(m,0,nose-.26,3.39,2.49,2.22,.84,cab)
        l.box(m,0,nose+1.17,1.43,1.97,.13,1.10,SEAL)
    for side in (-1,1):
        l.box(m,side*1.02,length*.5+(1.36 if bus else 2.81),.87,.34,.22,.25,white)
    g.avoid.append((l.o.x,l.o.y,10.2))

def apron(g,label,a,b,edge,outer,rows,base=0xd3d3cc,crew=True):
    """Drape service streets over the actual exported grade.
    Inset both sides into the garage and the neighbouring field. Never
    bridge across the live pit, steep terrain or a second course branch.
    """
    paved=g.part(label+' • service pavement','Paddock')
    m=g.part(label+' • service fleet')
    xs=np.linspace(edge,outer,round(abs(outer-edge)/3.)+1)
    stations=np.arange(a,b+.1,3.)
    route=np.round(stations).astype(int)%g.road.n
    xy=g.road.p[route,None,:]+xs[None,:,None]*g.road.r[route,None,:]
    h=g.altitude(xy.reshape(-1,2)).reshape(xy.shape[:2])
    report=np.hstack((xy.reshape(-1,2),h.reshape(-1,1)))
    assert np.isfinite(report).all() and np.all(h>-200)
    # A shallow retaining lip catches the edge of the asphalt in the sun.
    active=np.ones(h.shape,dtype=bool)
    dist,index=g.road.tree.query(xy.reshape(-1,2))
    side=((xy.reshape(-1,2)-g.road.p[index])*g.road.r[index]).sum(axis=1)
    threshold=np.where(side<0,g.road.left[index],g.road.right[index])
    active&=(dist>threshold+1.43).reshape(h.shape)
    i,j=np.indices(h.shape)
    active&=(np.abs(np.gradient(h,axis=0))<.798)&(np.abs(np.gradient(h,axis=1))<.85)
    n=xs.size
    for i in range(len(stations)):
        for j in range(n):
            x,y=xy[i,j]
            paved.vertex((x,y,h[i,j]+.112),base,(xs[j],stations[i]))
    for i in range(len(stations)-1):
        for j in range(n-1):
            if active[i:i+2,j:j+2].all():
                ix=i*n+j
                paved.f.append((ix,ix+1,ix+n+1,ix+n))
    placed=0
    for first,last,direction,step,along in rows:
        for s in range(first,last,step):
            on=g.place(s,direction)
            l=Local(on.o,on.f*along if along else on.r)
            l.o.z+=.127
            q=np.array([l(x,y)[:2] for x in [-1.38,1.38] for y in [-6.7,-2.,2.,6.7,9.3]])
            hq=g.altitude(q)
            if np.ptp(hq)>.732 or np.min(hq)<-200:continue
            ob=g.altitude(q,True)
            if np.any(ob>hq+.22):continue
            if g.trees and np.min(g.trees.query(q)[0])<2.04:continue
            carrier(g,m,l,g.random.choice(PAINT),bus=g.random.random()<.14)
            placed+=1
    print(label,placed,'support vehicles')
    garage(g,label)
    if crew:
        # Painted pitched bays, wheel stops and line-polished edging.
        for i in range(1,len(stations)-1,2):
            if not active[i,-3:].all():continue
            p=[Vector((*xy[i,j],float(h[i,j]+.148))) for j in (-3,-2,-1)]
            for a,b in zip(p,p[1:]):m.beam(a,b,.123,.034,0xdbd6c6)
            m.beam(p[2]+Z*.093,p[2]+Z*.182,.23,.285,0xc7b55c)


def garage_entry(g,label,m,l,step,depth,trim):
    """Model the exposed end of the first bay facing pit entry.

    The three stories have different setbacks in Facilities.building.
    Local y=0 is the bay centre, not the end wall. Keep the stair and
    shelter on the paddock side so the pit-entry line remains untouched.
    """
    glass=g.part(label+' • stair glazing','Window')
    edge=-step*.5
    for i,x in enumerate(np.linspace(.51,depth-.51,6)):
        l.box(m,x,edge-.179,3.62,.244,.212,7.582,0xbec3bf)
    for z,w,h,c in ((.246,depth,.651,RUNNER),(3.961,depth,.42,IVORY),(4.26,depth,.213,trim),
                    (7.15,depth+.19,.271,IVORY)):
        l.box(m,depth*.5,edge-.217,z,w,.467,h,c)
    # Shuttered service opening and contrasting pedestrian door.
    l.box(m,depth*.246,edge-.166,1.68,depth*.303,.224,3.42,0x525c60)
    for k in range(7):
        m.plane(l(depth*.246,edge-.304,.67+k*.367),l.r*(depth*.268),Z*.292,0x828e91)
    l.box(m,depth*.572,edge-.193,1.49,1.73,.236,3.04,trim)
    glass.plane(l(depth*.572,edge-.335,1.933),l.r*1.052,Z*1.053,GLASS)
    l.box(m,depth*.4,edge-1.099,3.49,depth*.71,2.29,.143,IVORY)
    l.box(m,depth*.4,edge-2.239,3.49,depth*.71,.142,.293,trim)
    for x in (depth*.052,depth*.738):
        l.box(m,x,edge-2.02,1.37,.173,.217,4.063,0xa5adb0)
    for z,x0,x1 in ((5.798,.48,depth-.463),(9.373,4.19,depth+1.03)):
        centre=(x0+x1)*.5;span=x1-x0
        glass.plane(l(centre,edge-.159,z),l.r*span,Z*1.939,GLASS)
        l.box(m,centre,edge-.346,z-1.069,span+.178,.618,.174,0xa8acab)
        l.box(m,centre,edge-.294,z+1.091,span+.369,.611,.195,IVORY)
        for x in np.linspace(x0,x1,round(span/1.563)+1):
            l.box(m,x,edge-.203,z,.117,.154,2.21,0xb7c2c4)
    # Return flights on the rear service wing. A single sloped steel
    # stringer with separate treads avoids a floating ladder silhouette.
    for flight in range(2):
        start=depth+(1.93 if flight==0 else 5.18)
        dx=3.25 if flight==0 else -3.25
        y=edge-(2.77 if flight==0 else 1.16)
        z=flight*2.45
        l.beam(m,(start,y,z-.193),(start+dx,y,z+2.257),1.531,.207,RUNNER)
        for k in range(13):
            t=(k+.5)/13
            m.plane(l(start+t*dx,y,z+t*2.45),l.r*.279,l.f*1.53,SILVER)
        for k in range(5):
            l.box(m,start+dx*k/4,y-.767,z+.478+k*.6125,.093,.097,1.236,SILVER)
        l.beam(m,(start,y-.767,z+1.074),(start+dx,y-.767,z+3.524),.104,.096,SILVER)
    l.box(m,depth+5.85,edge-1.929,2.344,1.468,3.255,.229,STEEL)
    for side in (.47,3.4):
        l.box(m,depth+6.41,edge-side,1.319,.212,.212,2.89,0x787e7c)
        l.box(m,depth+6.41,edge-side,2.91,.097,.097,1.374,SILVER)
    l.box(m,depth+6.41,edge-1.956,3.571,.108,3.016,.112,SILVER)
    l.box(m,depth+1.161,edge-.98,4.786,1.74,1.994,.213,STEEL)
    l.box(m,depth+1.161,edge-.16,5.994,1.379,.268,2.24,trim)
    glass.plane(l(depth+1.161,edge-.314,6.299),l.r*.981,Z*.765,GLASS)
    for i in range(5):
        m.plane(l(depth+3.568,edge-.104,1.584+.221*i),l.r*3.017,Z*.147,0x454c50)

def garage(g,label):
    # Mirror the exact bay centres used by Facilities.building rather
    # than spanning the slope with one long, floating facade.
    config={'FJ':(-14,312,34,22.,24.34,0x9c3329),'RB':(-28,233,36,14.23,22.68,0x375074),
            'SP':(-4,283,41,24.71,22.64,0x803a2d),'SZ':(-29.6,309.6,48,15.43,24.52,0x315d90),
            'MN':(3,239,33,22.17,26.3,0x275840),'IM':(-191,52,36,15.62,24.04,0x8c342d),
            'YM':(-16,307,36,24.3,22.94,0x22777b)}
    if g.code not in config:return
    first,last,count,depth,front,trim=config[g.code]
    m=g.part(label+' • loading bays')
    step=(last-first)/count
    for i in range(count):
        s=first+(i+.5)*step
        j=round(s)%g.road.n
        l=Local(g.road.pos(s,front,0),g.road.t[j])
        if i==0 and g.code in ('SZ','MN','IM'):
            garage_entry(g,label,m,l,step,depth,trim)
        # The concrete rear wall extends 6.465 m behind the working pit.
        x=depth+6.5
        w=min(step-.85,5.64)
        m.plane(l(x,0,1.66),l.f*w,Z*4.69,0x454948)
        m.plane(l(x+.013,0,1.62),l.f*(w-.24),Z*4.45,0x767c7c if i%7 else 0x535b62)
        m.plane(l(x+.028,0,3.24),l.f*(w-.32),Z*.39,GLASS)
        m.plane(l(x+.03,0,1.68),l.f*(w-.32),Z*.109,0x555957)
        m.plane(l(x,0,5.79),l.f*(step-.33),Z*1.764,GLASS)
        for y in (-2.,.12,2.31):
            m.plane(l(x+.019,y,5.79),l.f*.19,Z*1.764,0xaeafa9)
        l.box(m,x+.61,0,4.13,1.76,w+.5,.126,IVORY)
        l.box(m,x+1.42,0,4.09,.176,w+.57,.291,trim)
        l.box(m,x-.15,step*.48,3.61,.85,.32,8.83,0xb4b6b1)
        for side in (-1,1):
            l.box(m,x+.52,side*(w*.5+.13),.269,.198,.181,1.969,0xe3bb4b)
        # Shallow standing seams, vents and service walkways on the exposed
        # part of the roof, outside the alternating gallery penthouses.
        if g.code=='SZ':continue
        roof=11.134
        l.box(m,depth*.967,0,roof+.135,depth*.119,step*.971,.29,0x767d7f)
        for k in (-1,1):
            m.plane(l(depth*.967,k*step*.25,roof+.293),l.r*(depth*.103),l.f*(step*.36),0x556267)
        if i%8>3:
            l.box(m,depth*.42,0,roof+.18,depth*.493,step*.79,.32,0x85939b)
            m.plane(l(depth*.42,0,roof+.348),l.r*(depth*.474),l.f*(step*.723),0x4e5964)
            for j in (-1,0,1):
                m.plane(l(depth*(.42+.131*j),0,roof+.362),l.r*.084,l.f*(step*.756),0xb8c0bd)

