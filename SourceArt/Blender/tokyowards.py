"""Original Tokyo district mesh generator for the Shiodome road course.

Plot edges, names, levels and measured heights use the project's Shibaura
extract (© OpenStreetMap contributors, ODbL 1.0). Unknown levels, setbacks,
fenestration and roof silhouettes are visual estimates at driving distance.
One mesh per material and district. No per-building renderer, texture or LOD.
"""
from dataclasses import dataclass
from random import Random
from collections import Counter
import math
import numpy as np
import shapely as shp
from shapely.geometry import Polygon
from geometry import Part,vec,norm,tone,Z
from gulf import sidepanel,faces

# The y origin of a window panel reserves 128 integer floors per treatment.
# Local UV units are still one bay and one floor, including at profile changes.
# The untagged Azabu supplement uses its own legacy zero range.
CURTAIN,FIN,RIBBON,STONE,FLAT,WORKS,SHOP,BRICK=range(1,9)
profiles={
    CURTAIN:(2.08,4.12,(0x738a92,0x566b75,0x74969c,0x62838c,0x848d94,0x5a747e)),
    FIN:(1.73,4.19,(0x575d61,0x707475,0x55777b,0x929b9a,0x6d8186,0x6d777a)),
    RIBBON:(2.47,3.69,(0xd4ccc0,0xb5b7b4,0xb7b0a0,0x817b74,0xa6a3a1,0x918881,0x536469)),
    STONE:(3.19,3.64,(0xd2cbbb,0xc0b7a6,0xc3b3a4,0x998d82,0xe3dfd3,0xb5b5ae,0x777d7d)),
    FLAT:(3.71,3.08,(0xc6baa2,0x948578,0xa89884,0xcfcebd,0xb4aaa0,0xa39f90,0x9d8d88)),
    WORKS:(3.12,4.07,(0xb7b8ac,0x9fa7a6,0x838e92,0xb3b7b7,0x959796,0x808987)),
    SHOP:(2.83,3.46,(0xe2dacc,0xbdbfbc,0x777e81,0x695648,0xb9ae9e,0x756056,0x837d78)),
    BRICK:(2.45,3.27,(0xa0654b,0x875946,0x905545,0xb68163,0x935c4e,0x8d6c5b,0xb49878))}
frames=(0xc0bbae,0xd5d4cb,0x494f53,0x806e5c,0x656a69,0xafada7)
metal=(0x899499,0x68727a,0x515956,0x575d64,0x909698)
plant=(0x49583b,0x617046,0x53623b,0x576546)
concrete=(0xd1cbbd,0xb4b5ac,0x9d9f98,0xc1beb9)
steel=0x4a5053

# Each walk from one landmark to another has its own untreated plot mix.
# The totals deliberately do not follow a single repeated city-wide rhythm.
areas={
    'quay':(950,(WORKS,STONE,FLAT,RIBBON,WORKS,WORKS),.09,3.1),
    'garden':(2100,(CURTAIN,FIN,STONE,FLAT,WORKS,RIBBON),.08,2.8),
    'ginza':(3100,(STONE,SHOP,RIBBON,FIN,SHOP,RIBBON,STONE),.174,5.7),
    'station':(3830,(BRICK,SHOP,BRICK,STONE,RIBBON,FLAT,SHOP),.189,4.96),
    'atago':(4490,(FLAT,STONE,BRICK,FIN,STONE,CURTAIN),.212,6.1),
    'bore':(5186,(FLAT,STONE,WORKS,SHOP),.12,3.9),
    'park':(6785,(FLAT,STONE,BRICK,RIBBON,FLAT),.056,2.56)}


def biggest(p):
    if p.is_empty:return None
    if p.geom_type=='Polygon':return p
    valid=[x for x in shp.get_parts(p) if x.geom_type=='Polygon']
    return max(valid,key=lambda x:x.area) if valid else None


def coords(p):return np.array(p.centroid.coords[0])
def sector(s):return next(k for k,v in areas.items() if s<v[0])


def polyframe(poly):
    corners=np.array(poly.minimum_rotated_rectangle.exterior.coords)[:4]
    delta=np.diff(corners,axis=0)
    if np.linalg.norm(delta[0])<np.linalg.norm(delta[1]):delta=delta[[1,0,2]]
    p=vec((*corners.mean(axis=0),.0))
    direction=norm((*delta[0],0.))
    return p,direction,Z.cross(direction),np.linalg.norm(delta[0]),np.linalg.norm(delta[1])


@dataclass
class Parcel:
    shape:Polygon
    sid:int
    name:str
    dist:float
    s:int
    sector:str
    height:float
    levels:int
    kind:int
    heritage:bool
    rng:Random


def plans(g):
    g.envelopes=[]
    # Preserve occupied plots on the Azabu side. The original street data
    # ends before the tower, where the neighbouring supplement begins.
    bounds=g.cityMask
    keep=bounds.buffer(1.81,quad_segs=2)
    refuse=g.route.buffer(1.68,quad_segs=2)
    shp.prepare(bounds);shp.prepare(keep);shp.prepare(refuse)
    for obj in g.city:
        if obj['kind']!='building':continue
        raw=biggest(Polygon(obj['points']).buffer(0))
        if raw is None or raw.area<69. or raw.centroid.within(g.sea):continue
        tag=obj['id']
        name=obj['name']
        rng=Random(182137^tag)
        level=int(obj.get('levels') or 0)
        height=float(obj['height']) or level*3.41
        surveyed=height>0
        typ=obj['type']
        civic=typ in ('shrine','temple') or tag in (751591140,411383314)
        if bounds.intersects(raw) and raw.area<411 and height<48 and not civic:continue
        poly=biggest(raw.difference(keep)) if keep.intersects(raw) else raw
        if poly is None or poly.area<86 or poly.area<raw.area*.105:continue
        xy=coords(poly)
        dist,s=g.tree.query(xy)
        area=sector(s)
        _,styles,thin,retreat=areas[area]
        if not surveyed:
            # Unknown small lots here are predominantly shops, homes and
            # workshops. Keep their pitched roofs below office crown height.
            size=poly.area
            if civic:
                height=24.8 if tag==751591140 else 11.7
            elif typ in ('roof','train_station','shed','house','industrial'):
                height=rng.uniform(5.4,10.7)
            elif typ in ('hotel','apartments','office') or 'ホテル' in name:
                height=rng.randint(5,11)*3.36
            else:
                levels=(2,6) if size<159 else (3,9) if size<410 else (4,12) if size<900 else (6,14)
                if area=='ginza':levels=(levels[0]+1,levels[1]+1)
                if area in ('garden','quay','park') and size<190:levels=(2,5)
                if area in ('quay','garden') and size>510:levels=(7,15)
                height=rng.randint(*levels)*rng.uniform(3.19,3.88)
            # From the two fixed viaduct lenses over the last sweeper,
            # a tall service core here would cut across the outside lane.
            if tag==206612092:height=16.94
        if dist>443 and height<41 or dist>281 and height<25 or height<5.5:continue
        close=dist<104
        if not surveyed and not civic and close and not name:
            # Interrupt the deep walls of narrow untagged shops at the
            # road edge. Do not thin the far skyline by the same rule.
            corner=1.38 if (2115<=s<2210 or 2790<=s<2915 or 3260<=s<3302
                            or 3660<=s<3730 or 3980<=s<4070) else 1.
            if rng.random()<thin*corner*(1. if poly.area<476 else .43):continue
        if dist<105 and not civic and height<125.:
            # Cut only the road-facing end of the footprint. Translating a
            # lot wholesale would overlap the property in the row behind.
            rail=g.p[s]
            out=xy-rail
            out/=max(.01,np.linalg.norm(out))
            edge=13.7+rng.uniform(.18,1.19)*retreat*(.38 if surveyed else 1.)
            road=rail+edge*out
            tangent=np.array([-out[1],out[0]])*278.
            rim=Polygon([road+tangent,road-tangent,road-tangent+out*500.,road+tangent+out*500.])
            reduced=biggest(poly.intersection(rim))
            if reduced and reduced.area>max(61.,poly.area*(.47 if surveyed else .26)):
                poly=reduced
            elif not surveyed and not name and dist<edge+3:continue
        poly=poly.simplify(.16 if dist<95 or height>107 else .59)
        if poly.area<64. or poly.minimum_rotated_rectangle.area>poly.area*5.:continue
        if refuse.intersects(poly):
            poly=biggest(poly.difference(refuse))
            if poly is None or poly.area<82.:continue
        if civic:style=STONE
        elif typ in ('apartments','residential') or 'レジデンス' in name:style=FLAT
        elif height>73. or tag in (151481755,436096964):
            style=FIN if tag in (151481755,819117400) or rng.random()<.39 else CURTAIN
        elif typ=='hotel':style=rng.choice((STONE,FLAT,FIN))
        elif typ in ('train_station','industrial','roof'):style=WORKS
        else:style=rng.choice(styles)
        if dist<105:g.envelopes.append(poly)
        yield Parcel(poly,tag,name,float(dist),int(s),area,height,level,style,civic,rng)


def skin(m,a,b,n,z,t,c,profile,start,bays,levels):
    # Store a small integer tag outside the ordinary 0…100 floor range.
    # Float UVs remain on exact whole-bay boundaries at each shared edge.
    assert 0<levels<=118 and 1<=profile<=8
    u=128*profile+2
    m.face([a+Z*z,b+Z*z,b+Z*t,a+Z*t],c,
           [(start,u),(start+bays,u),(start+bays,u+levels),(start,u+levels)],hint=n)


def strip(m,a,b,n,z,height,reach,tint,cap=False):
    """Floor ledge with a separate underside seen from the road."""
    pa=a+Z*z;pb=b+Z*z
    u=n*reach;v=Z*height
    m.face([pa+u,pb+u,pb+u+v,pa+u+v],tint,hint=n)
    m.face([pa,pb,pb+u,pa+u],tone(tint,.67),hint=-Z)
    if cap:m.face([pa+v,pb+v,pb+u+v,pa+u+v],tint,hint=Z)


def fin(m,anchor,n,d,z,top,reach,width,c):
    x=anchor+Z*z;u=n*reach;v=d*width*.5;h=Z*(top-z)
    p=x+u-v;q=x+u+v
    m.face([p,q,q+h,p+h],c,hint=n)
    m.face([x-v,p,p+h,x-v+h],tone(c,.84),hint=-d)
    m.face([x+v,q,q+h,x+v+h],tone(c,.86),hint=d)


def signs(m,label,r,p,q,n,tangent,floor,roof,chapter):
    from shiodome import legend
    rng=r.rng
    horizontal=chapter=='quay' or rng.random()<(.26 if chapter in ('station','ginza') else .65)
    length=(q-p).length
    if horizontal:
        w=min(length*.81,rng.uniform(5.2,13.4));h=w*.25
        pos=p.lerp(q,.5)+Z*(roof+h*.5+.73)
        tag=rng.choice((26,29,33,41,42) if chapter=='quay' else
                        (36,37,34,40) if chapter=='garden' else
                        (31,38,39,43,44,45,46) if chapter=='ginza' else
                        (24,25,27,28,29,30,32,33,47))
        m.box(pos+n*.26,(w+.21,.29,h+.187),steel,(tangent,n,Z))
        for s in (-.329,.329):
            a=pos+tangent*s*w+n*.26-Z*(h*.5)
            m.beam(a,a-Z*1.43,.115,.132,steel)
        pos+=n*.414
    else:
        w=min(1.93,length*.22,rng.uniform(.91,1.94));h=w*4
        tag=rng.randrange(48,64)
        centre=min(roof-h*.55,max(floor+h*.6,rng.uniform(9.,24.)))
        pos=p.lerp(q,.169 if rng.random()>.5 else .831)+Z*centre+n*.493
        m.box(pos,(w+.15,.48,h+.14),0x454541,(tangent,n,Z))
        pos+=n*.253
    if n.dot(tangent.cross(Z))<0:tangent=-tangent
    legend(label,tag,pos,tangent*w,Z*h)


def firestairs(m,p,n,d,z,top,width):
    """Open, zig-zag service stair on the blank end of a small building."""
    steps=max(1,min(7,round((top-z)/3.28)))
    rise=(top-z)/steps
    width=min(5.7,width-.68)
    for sign in (-.5,.5):
        root=p+Z*z+d*width*sign+n*1.146
        m.beam(root,root+Z*(top-z+.97),.114,.13,steel)
    for k in range(steps):
        start=p+Z*(z+rise*k)
        sign=1 if k%2 else -1
        a=start-d*width*.487*sign;b=start+d*width*.487*sign+Z*rise
        m.face([a+n*.23,b+n*.23,b+n*1.117,a+n*1.117],0x6e7475,hint=Z)
        strip(m,a-d*.68,a+d*.68,n,0.,.14,1.134,steel,True)
        p0=a+n*1.129;p1=b+n*1.129
        m.beam(p0,p1,.111,.196,0x6a6e6f)
        m.beam(p0+Z*.988,p1+Z*.988,.051,.071,0x8a9193)
        m.beam(p0.lerp(p1,.5),p0.lerp(p1,.5)+Z*.988,.045,.053,0x616665)


def sides(poly):
    points=[vec((*v,0)) for v in poly.exterior.coords]
    ccw=poly.exterior.is_ccw
    for a,b in zip(points,points[1:]):
        span=(b-a).length
        if span<.002:continue
        axis=(b-a)/span
        n=axis.cross(Z) if ccw else Z.cross(axis)
        yield a,b,axis,n,span


def sapling(m,root,d,h,rng):
    # Use the same alpha-tested foliage, sun and wind paths as park trees.
    # One upright card is oriented around its stem for every camera.
    cell=rng.randrange(4)*.25
    u=cell+.0004;v=cell+.2496
    colour=rng.choice((0xbac7a2,0xd0dfb4,0xe1e4c1,0xaec497,0xb6c9af))
    m.plane(root+Z*(h*.449),d*h,Z*h,colour,
            [(u,.502),(v,.502),(v,.999),(u,.999)])


def planting(m,grove,a,b,d,n,z,colour):
    root=a.lerp(b,.5)+Z*z-n*.707
    width=(b-a).length
    rng=Random(round(root.x*37+root.y*51+z*677))
    m.box(root+Z*.291,(width,1.287,.585),tone(colour,.76),(d,n,Z))
    m.box(root+Z*.584,(width+.056,1.31,.095),0xadab9c,(d,n,Z))
    m.box(root+Z*.641,(width-.194,1.09,.052),0x4a3e32,(d,n,Z))
    count=max(2,int(width*.41))
    for i in range(count):
        q=root+d*width*((i+.5)/count-.5)+n*rng.uniform(-.302,.369)
        h=rng.uniform(1.214,1.934)
        if i==count//2 and width>5.8:h=rng.uniform(2.56,3.82)
        sapling(grove,q+Z*.548,d,h,rng)


def shopboard(m,labels,r,a,b,d,n,z,top):
    # Surveyed frontages close to the Ginza bend and Shimbashi railway.
    # Printed matter uses our existing fictional local trades, once each.
    from shiodome import legend
    keys={151481792:(230.,1014.,32.,62,2.317),
          151481751:(281.,1004.,23.,37,11.76),
          151332908:(-311.,835.,22.,27,13.19),
          151332894:(-346.,892.,22.,49,2.17),
          151179660:(-396.,896.,42.,57,2.83)}
    if r.sid not in keys:return
    x,y,level,index,width=keys[r.sid]
    if not z<level<top or (b-a).length<width+1.16:return
    p=vec((x,y,0))
    t=(p-a).dot(d)
    if not 0<t<(b-a).length or abs(n.dot(p-a))>1.82:return
    if d.cross(Z).dot(n)<0:d=-d
    if index<48:
        # Two offset posts hold a light box above its own parapet.
        h=width*.25
        core=(a+b)*.5+Z*(top+h*.5+.812)-n*.191
        for side in (-1,1):
            anchor=core+d*(width*.318*side)-Z*(h*.5)
            m.beam(anchor,anchor-Z*1.23,.168,.184,steel)
            m.beam(anchor,anchor-Z*.826-n*.58,.102,.121,steel)
    else:
        h=width*4.
        e=min(top-h*.5-.35,max(z+h*.5+.22,level))
        core=a.lerp(b,.244)+n*.607+Z*e
        for side in (-1,1):
            anchor=core+Z*(h*.444*side)
            m.beam(anchor,anchor-n*.75,.162,.224,steel)
    m.box(core,(width+.168,.371,h+.168),0x3e4144,(d,n,Z))
    legend(labels,index,core+n*.212,d*width,Z*h)


def walls(g,r,parts,poly,z,top,kind,base_trim=False,ad=False,parapet=True,terrace=False):
    urban,glass,m,labels,lamps=parts
    rng=r.rng;area=r.sector
    unit,rise,palette=profiles[kind]
    unit*=rng.uniform(.84,1.21)
    rise*=rng.uniform(.935,1.051)
    levels=max(1,min(116,round((top-z)/rise)))
    if r.levels and top==r.height and z<1.6 and 2.73<(top-z)/r.levels<5.18:levels=r.levels
    spread=(top-z)/levels
    if spread<1.87 and levels==1:kind=WORKS
    paint=tone(rng.choice(palette),rng.uniform(.856,1.057))
    casing=tone(rng.choice(frames),rng.uniform(.94,1.064))
    if kind in (STONE,BRICK):casing=tone(paint,rng.uniform(.67,1.21))
    mat=glass if kind in (CURTAIN,FIN) else urban
    base=tone(rng.choice(metal),rng.uniform(.78,.94))
    p=vec((*g.p[r.s],0))
    tower=top>62.
    start=rng.randint(4,91);stairs=kind in (BRICK,WORKS,SHOP) and rng.random()<.43
    ledges=kind==FLAT and rng.random()<.85
    for a,b,d,n,span in sides(poly):
        centre=a.lerp(b,.5)
        toward=n.dot(norm(p-centre))
        near=(centre-p).length
        front=toward>.14
        if base_trim:sidepanel(m,a,b,-1.53,z,base,n)
        # End walls, stairs and cores should not have glowing apartment
        # windows. Avoid a matching pattern around every polygon corner.
        blank=(span<1.23 or (not tower and toward<-.45 and rng.random()<.43)
               or (kind==WORKS and rng.random()<.38 and not front))
        if stairs and front and 5.1<span<15.6 and top-z>8.5 and near<79.:
            sidepanel(m,a,b,z,top,tone(paint,.84),n)
            firestairs(m,centre,n,d,z,top,span)
            stairs=False
        elif blank:
            sidepanel(m,a,b,z,top,tone(paint,.82),n)
        else:
            bays=max(1,round(span/unit))
            skin(mat,a,b,n,z,top,paint,kind,start,bays,levels)
            start+=bays+rng.randrange(4)
        visible=(front or near<36)
        if near>182 and not tower:continue
        if near>326 or span<1.06:continue
        if parapet and (visible or tower):
            strip(m,a,b,n,top-.218,.429,.177,casing,True)
        if not visible:continue
        if terrace:
            strip(m,a,b,n,top-.386,.403,.483,0xc1c6bf,True)
            if span>5.:
                # Alternate planted lengths and expose the level changes.
                count=max(1,min(10,int(span*.12)))
                for j in range(count):
                    left=a.lerp(b,(j+.038)/count);right=a.lerp(b,(j+.962)/count)
                    tint=tone(rng.choice(plant),rng.uniform(.93,1.12))
                    planting(m,g.roofgarden,left,right,d,n,top,tint)
        if base_trim and near<104 and z>2.8:
            strip(m,a,b,n,z-.501,.453,.63,casing,True)
        if kind==FIN and span>5.1 and near<148:
            div=max(2,min(24,round(span/(unit*(2. if tower else 1.)))))
            for j in range(div):
                fin(m,a.lerp(b,(j+.15)/div),n,d,z,top,.29,.235,casing)
        elif kind==CURTAIN and tower and span>4.5:
            fin(m,a,n,d,z,top,.235,.393,casing)
            if levels>8:
                for step in range(7,levels,10):
                    strip(m,a,b,n,z+spread*step-.8,.84,.18,base)
        elif kind==STONE and near<83 and span>4.5:
            fin(m,a,n,d,z,top,.173,.382,casing)
            if levels>6:strip(m,a,b,n,top-1.24,.31,.297,casing)
        elif ledges and span>4.3 and near<134.:
            # Real depth on the side facing the viaduct, slim divisions
            # above the glass and solid concrete below.
            a1,b1=a.lerp(b,.045),a.lerp(b,.955)
            for j in range(1,levels,1 if near<86 else 2):
                floor=z+j*spread
                strip(m,a1,b1,n,floor-.227,.235,1.04,casing,True)
                sidepanel(m,a1+n*1.022,b1+n*1.022,floor,floor+.704,tone(paint,.847),n)
                sidepanel(m,a1+n*1.026,b1+n*1.026,floor+.907,floor+.99,steel,n)
        elif kind in (SHOP,BRICK) and near<96 and span>2.94:
            floor=z+spread
            if floor<top-.85:
                strip(m,a,b,n,floor-.37,.391,.731,rng.choice((0x824737,0x26585d,casing)),True)
            if levels>6 and rng.random()<.61:
                strip(m,a,b,n,top-spread,.247,.273,casing)
        if r.sector in ('ginza','station'):shopboard(m,labels,r,a,b,d,n,z,top)
        if ad and front and near<96 and span>5.1:
            signs(m,labels,r,a,b,n,d,z,top,area)
            ad=False


def roofed_hall(g,r,parts):
    """A stepped timber hall with swept eaves and a low, ridged tile roof."""
    urban,glass,m,labels,light=parts
    p,d,n,w,b=polyframe(r.shape)
    size=1.
    while size>.49:
        a=d*w*size*.5;c=n*b*size*.5
        trim=Polygon([q[:2]for q in (p-a-c,p+a-c,p+a+c,p-a+c)])
        if not g.cityMask.intersects(trim) and trim.difference(r.shape).area<.057*trim.area:break
        size-=.046
    if size<=.49:return False
    w*=size;b*=size
    h=min(r.height,max(7.2,b*.593))
    if r.sid==751591140:h=23.7
    large=w>24.
    m.box(p+Z*.373,(w*.92,b*.918,3.71),0xa0988e,(d,n,Z))
    wood=0x6f4533;paper=0xd2c2a6
    m.box(p+Z*(.283*h+1.),(w*.713,b*.677,.541*h),paper,(d,n,Z))
    grid=max(3,min(13,round(w/3.9)))
    for i in range(4):
        a,f,span,depth=((d,n,w,b),(n,-d,b,w),(-d,-n,w,b),(-n,d,b,w))[i]
        mid=p+f*.35*depth
        for j in range(grid+1):
            q=mid+a*span*(j/grid-.5)*.73
            m.box(q+Z*(.273*h+1.),(.48 if large else .23,.56,.54*h),wood,(d,n,Z))
            if large:
                m.box(q+Z*(.462*h),(.84,1.24,.57),0x805748,(a,f,Z))
        for z in (.226,.423,.473,.543):
            m.box(mid+Z*(h*z),(span*.77,.83,h*.024),wood,(a,f,Z))
    slate=0x44494b
    for level,scale in ((.41,.924),(.578,1.)):
        if not large and level<.5:continue
        rise=h*(.163 if level<.5 else .39)
        def loc(x,y,t,lift):
            return p+d*x*w*.5*scale*(1.-t*.553)+n*y*b*.5*scale*(1.-t)+Z*(h*level+rise*(t*.57+t*t*.43)+lift)
        for direction in range(4):
            def edge(x,t):
                a,f=((x,1.),(1.,-x),(-x,-1.),(-1.,x))[direction]
                lip=(abs(x)**4 if direction%2==0 else 1.) if t<1 else 0.
                return loc(a,f,t,h*.052*(1.-t)**2*lip)
            for u,v in zip([0.,.249,.545],[.249,.545,1.]):
                bends=7 if direction%2==0 else 3
                for j in range(bends):
                    x=2*j/bends-1.;y=2*(j+1)/bends-1.
                    quad=[edge(x,u),edge(y,u),edge(y,v),edge(x,v)]
                    if direction%2 and v==1:quad=quad[:3]
                    m.face(quad,tone(slate,.87+u*.21),hint=Z)
                    if u==0:
                        m.beam(quad[0],quad[1],.28,.34,0x6f6d63)
                        m.face([quad[0],quad[1],quad[1].lerp(p+Z*(h*level),.47),
                            quad[0].lerp(p+Z*(h*level),.47)],wood,hint=-Z)
                m.beam(edge(1.,u),edge(1.,v),.34,.31,0x62686a)
        m.beam(loc(-1.23,.0,1.,0.),loc(1.23,.0,1.,0.),.46,.74,0x535760)
    return True


def topworks(r,parts,p,h,profile):
    urban,glass,m,labels,light=parts
    rng=r.rng
    tower=h>65
    faces(m,p,h,rng.choice((0x878b86,0x92908b,0x9f9e98,0xa4a39f,0x7e807d)))
    if not tower and (r.dist>119 or p.area<110):return
    a,d,n,w,b=polyframe(p)
    q=p.representative_point()
    origin=vec((*q.coords[0],h))
    size=min(q.distance(p.boundary)*.879,w*.226,b*.228,8.6)
    if size<.76:return
    if tower:
        # A louvred plant deck, an offset service core or a slim mast.
        rise=rng.uniform(3.9,7.45)
        tint=0x68777b if profile in (FIN,CURTAIN) else 0xb8b9b4
        m.box(origin+Z*rise*.5,(size*1.75,size*1.18,rise),tint,(d,n,Z))
        if rng.random()<.64:
            for z in (.227,.46,.67,.84):
                m.box(origin+Z*rise*z,(size*1.78,size*1.211,.204),steel,(d,n,Z))
        if rng.random()<.39:
            m.cyl(origin+Z*rise,origin+Z*(rise+9.5),.134,steel,6,.079)
            light.box(origin+Z*(rise+9.52),(.51,.51,.57),0xa1261f)
        rim=np.array(p.exterior.coords[:-1])
        for xy in rim[::max(1,len(rim)//4)][:4]:
            light.box((*xy,h+.447),(.479,.491,.357),0xb7392a)
    elif rng.random()<.7:
        width=min(size*1.47,5.5)
        u=rng.uniform(1.4,3.86)
        m.box(origin+Z*(u*.5),(width,width*.78,u),rng.choice(concrete),(d,n,Z))
        if r.dist<78 and size>2.05:
            if rng.random()<.36:
                m.cyl(origin+Z*u,origin+Z*(u+2.63),min(1.45,width*.35),0xb6af9e,8)
            else:
                for j in (-.24,.24):
                    m.box(origin+d*width*j+Z*(u+.36),(width*.36,width*.54,.72),0x717776,(d,n,Z))


def setback(p,z):
    if z<=0:return p
    s=biggest(p.buffer(-z,join_style='mitre',mitre_limit=1.72))
    if s is None or s.area<max(p.area*.39,55.):return p
    return s.simplify(.148)


def wing(r,shape):
    # The Twin Parks towers rise from a common base. Preserve an actual
    # view through the centre instead of filling the entire surveyed lot.
    o,d,n,w,b=polyframe(shape)
    result=[]
    for sign in (-1.,1.):
        q=o+d*w*.229*sign
        a=d*w*.186;v=n*b*.247
        clip=Polygon([tuple(x[:2])for x in (q-a-v,q+a-v,q+a+v,q-a+v)])
        part=biggest(shape.intersection(clip))
        if part is not None and part.area>366.:result.append(part)
    return result


def architecture(g):
    rows=list(plans(g));blocks=Counter()
    g.roofgarden=Part('Ward • Takeshiba planted terraces','Grove','District')
    for r in rows:
        p=r.shape;rng=r.rng;k=r.kind;h=r.height
        parts=g.block(*coords(p))
        blocks[r.sector]+=1
        if r.heritage and roofed_hall(g,r,parts):continue
        low=min(.289*h,rng.uniform(3.61,5.37) if h>33 else rng.uniform(.29,1.29))
        near=r.dist<137
        # Actual surveyed landmarks, represented at drive-by scale.
        if r.sid==436096964:
            z=low
            for j in range(5):
                top=z+(5.2 if j==0 else 4.71)
                walls(g,r,parts,p,z,top,RIBBON,base_trim=j==0,parapet=False,terrace=True)
                nxt=setback(p,3.02 if j!=4 else 5.68)
                faces(parts[2],p.difference(nxt),top,0xb3b6aa)
                p=nxt;z=top
            walls(g,r,parts,p,z,h-7.21,CURTAIN)
            crown=setback(p,3.1)
            faces(parts[2],p.difference(crown),h-7.21,0x859398)
            walls(g,r,parts,crown,h-7.21,h,FIN)
            topworks(r,parts,crown,h,FIN)
            continue
        if r.sid==373635058:
            towers=wing(r,p)
            if len(towers)==2:
                walls(g,r,parts,p,low,15.8,STONE,base_trim=True)
                faces(parts[2],p,15.8,0xb4b7a6)
                for q in towers:
                    walls(g,r,parts,q,15.8,h,FLAT)
                    topworks(r,parts,q,h,FLAT)
                continue
        ad=near and 11<h<56 and rng.random()<dict(ginza=.51,station=.347,atago=.088,
                                            garden=.064,park=.089,quay=.099,bore=.02)[r.sector]
        # Stone base, stepped retail podium or elevated strip of gardens.
        occupied=near and h>27. and p.area>240 and rng.random()<.49
        if h>67 or occupied:
            z=min(h*.325,rng.uniform(11.7,22.9))
            old=p
            step=min(3.96,.116*math.sqrt(p.area))
            p=setback(p,step)
            walls(g,r,parts,old,low,z,STONE if k in (FIN,CURTAIN) else RIBBON,
                  base_trim=True,parapet=False,terrace=r.sector in ('garden','atago') and near)
            if p is not old:faces(parts[2],old.difference(p),z,0xb4b8b8)
            low=z
        treatment=r.sid in (151481755,819117400,149718440) or (h>89 and rng.random()<.43)
        if treatment:
            upper=h-rng.uniform(6.3,13.6)
            walls(g,r,parts,p,low,upper,k)
            crown=setback(p,2.56)
            faces(parts[2],p.difference(crown),upper,0x8d9699)
            walls(g,r,parts,crown,upper,h,FIN if k!=FIN else CURTAIN,parapet=True)
            p=crown
        else:
            walls(g,r,parts,p,low,h,k,base_trim=not(h>67 or occupied),ad=ad)
        topworks(r,parts,p,h,k)
    g.roofgarden.bake()
    waterfront(g,rows)
    print('Active plots',dict(blocks),'measured or landmark towers',sum(r.height>61 for r in rows),flush=True)
    for group in g.districts.values():
        for mesh in group:mesh.bake()


def waterfront(g,rows):
    """A low setback at the former market with the far bank behind it.

    The inner basin and promenade follow the local data. Outside its eastern
    bound the hipped and paired tower silhouettes are approximate. The
    service lot remains open. No fictitious high-rise row at the guard rail.
    """
    from shapely.geometry import box,LineString
    urban,glass,m,labels,light=g.districts[(2,1)]
    grove=Part('Ward • Tsukiji canal trees','Grove','District')
    water=Part('Ward • Tsukiji canal','Water','District')
    rng=Random(771142)
    axis=vec((1.,0.,0.))
    site=box(589,218,1114,622)
    # Include only rivers with surveyed banks. Some waterway relations in
    # OSM are centrelines. Treating those as polygons would flood the garden.
    river=next(Polygon(o['points']).buffer(0) for o in g.city if o['id']==721244551)
    canal=site.intersection(river).difference(g.sea)
    faces(water,canal,-1.149,0x415e66)
    water.bake()
    roads=shp.unary_union([LineString(o['points']).buffer(
        {'trunk':12.4,'primary':9.1,'secondary':7.6,'tertiary':6.1}.get(o['type'],3.5))
        for o in g.city if o['kind']=='highway' and o['type'] not in ('motorway','motorway_link')
        and len(o['points'])>1 and site.intersects(LineString(o['points']))])
    lots=Polygon([(674,502),(828,353),(999,287),(1104,372),
                  (1094,609),(770,593),(751,546)])
    keep=shp.unary_union([roads,g.sea,canal.buffer(3.7),
         *(r.shape.buffer(1.17) for r in rows if lots.intersects(r.shape))])
    lot=lots.difference(keep.union(g.cityMask)).buffer(-1.25,quad_segs=2).simplify(.42)
    faces(m,lot,-1.127,0x777e7e)
    faces(m,lot.buffer(.48,quad_segs=1).difference(lot),-1.104,0xb9b7ae)
    # Rain-darkened quay edge below the elevated return road.
    count=0
    for ring in shp.get_parts(canal):
        if not hasattr(ring,'exterior'):continue
        rim=ring.exterior.simplify(.39)
        path=list(rim.coords)
        for a,b in zip(path,path[1:]):
            p=vec((*a,-.843));q=vec((*b,-.843))
            if (q-p).length<.39:continue
            if min(p.x,q.x)<591 or min(p.y,q.y)<221:continue
            if g.cityMask.intersects(LineString([a,b])):continue
            m.beam(p,q,.761,.865,0x70777a)
            m.beam(p+Z*.461,q+Z*.461,.833,.125,0xa8a499)
        for s in np.arange(7,rim.length,12.43):
            p=rim.interpolate(s)
            if p.x<596. or p.y<221. or g.cityMask.contains(p):continue
            q=vec((p.x,p.y,-.37))
            m.cyl(q,q+Z*.684,.31,0x565658,6,.24)
            m.cyl(q+Z*.628,q+Z*.74,.341,0x363d42,6)
    # Parking rows and service shelters follow the open portions of the
    # former site. Check the entire footprint against active roads.
    clear=lot.difference(g.cityMask.buffer(2.3))
    for x in range(707,1104,36):
        for y in range(309,589,16):
            if not clear.contains(box(x-13,y-4,x+13,y+4)):continue
            for j in range(-3,4):
                m.plane((x+j*3.68,y,-1.067),(.15,0.,0.),(0.,7.7,0.),0xc4beb3)
            m.plane((x,y+3.83,-1.057),(22.26,0.,0.),(0.,.13,0.),0xc4beb3)
            if rng.random()>.181:continue
            count+=1
            if count%4:
                for off in (-1,1):
                    m.box((x+off*7.3,y,1.31),(.264,.299,4.93),steel)
                m.box((x,y,3.694),(21.21,6.62,.39),0x9ca5a6)
                m.box((x-10.58,y,3.545),(.17,6.77,.47),0x376076)
            else:
                m.box((x,y,1.),(13.3,5.37,4.2),0xa9afaa)
                m.box((x,y,3.23),(13.7,5.75,.33),0x6b828c)
                m.box((x-6.71,y,1.34),(.27,3.88,1.45),0x44596c)
    # Low zelkova planting lining both ends of the public garden.
    belt=canal.buffer(11.).difference(canal.buffer(3.75))
    edge=shp.unary_union([roads.buffer(1.3),g.cityMask.buffer(5.35),
        *(r.shape.buffer(5.3) for r in rows if belt.intersects(r.shape))])
    belt=belt.difference(edge)
    points=[]
    for x in np.arange(593.,971.,5.48):
        for y in np.arange(212.,551.,6.1):
            p=vec((x+rng.uniform(-2.,2.),y+rng.uniform(-2.,2.),-1.53))
            if not shp.contains_xy(belt,p.x,p.y) or rng.random()<.17:continue
            sapling(grove,p,axis,rng.uniform(6.8,12.19),rng)
            points.append(p)
    grove.bake()
    # Seen over the bay from the causeway, 700–1,400 m away. Share one
    # renderer per finish. Four elongated crowns distinguish the clusters.
    wallsFar=Part('Ward • Kachidoki skyline','CityWall','District')
    rim=Part('Ward • Kachidoki service decks','World','District')
    bank=Polygon([(1117,129),(1245,-212),(1363,-352),(1508,-345),
                  (1738,-129),(1766,459),(1607,683),(1255,702),(1194,533)])
    faces(rim,bank,-.935,0x7d8684)
    for a,b in zip(bank.exterior.coords,list(bank.exterior.coords)[1:]):
        sidepanel(rim,(*a,0.),(*b,0.),-4.16,-.91,0x6f7677)
        rim.beam((*a,-.62),(*b,-.62),1.2,.81,0xb1afa9)
    skyline=[(1264,419,44,47,42),(1336,396,59,38,34),
        (1377,553,52,41,54),(1327,638,41,69,37),(1446,406,75,41,83),
        (1570,279,69,46,147),(1617,394,67,46,172),
        (1496,187,42,43,45),(1380,198,46,57,52),
        (1405,14,47,73,73),(1378,-107,59,52,148),
        (1431,-201,62,62,157),(1303,-145,48,40,51),(1219,72,92,53,24)]
    for j,(x,y,w,b,h) in enumerate(skyline):
        pos=vec((x,y,0));theta=rng.uniform(-.518,.394)
        d=vec((math.cos(theta),math.sin(theta),0.));n=Z.cross(d)
        corners=[pos+k*d*w*.5+l*n*b*.5 for k,l in ((-1,-1),(1,-1),(1,1),(-1,1))]
        assert bank.contains(Polygon([p[:2] for p in corners])),(x,y)
        k=FLAT if h>100. else (STONE if j%2 else RIBBON)
        tint=rng.choice(profiles[k][2])
        if h>120.:tint=0xb9c1c3 if j%2 else 0x939c9e
        for a,e in zip(corners,corners[1:]+corners[:1]):
            normal=norm((e-a).cross(Z))
            bays=round((e-a).length/rng.uniform(2.95,4.04))
            skin(wallsFar,a,e,normal,-4.,h,tint,k,13*j,bays,round(h/3.43))
            if h>110:
                for z in np.arange(9.,h-3.,19.8):
                    strip(rim,a,e,normal,z,1.13,.75,0xc2c8c7)
        rim.box(pos+Z*h,(w+.63,b+.63,1.12),0x9a9c9e,(d,n,Z))
        rim.box(pos+Z*(h+3.2),(w*.716,b*.714,6.4),0x77828a,(d,n,Z))
        if h>102:
            light.box(pos+Z*(h+6.83),(.82,.82,.78),0x9a2418)
    wallsFar.bake();rim.bake()
    print('Tsukiji',round(canal.area),'canal',len(points),'trees',count,'shelters')

