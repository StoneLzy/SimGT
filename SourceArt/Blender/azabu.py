"""Azabu and Akabanebashi west of the Shiba Park viaduct in Tokyo.

Rebuild via districts.py TK. Building and street footprints are from
SourceArt/Survey/Azabu.json and Shibaura.json (© OpenStreetMap contributors,
ODbL 1.0). Heights without survey tags, details, signs and street levels are
visual estimates. The racing viaduct and its ramps always take priority.
"""
import json
import numpy as np
import shapely as sh
from shapely import Polygon,LineString,Point
from geometry import *
from shiodome import legend
from gulf import faces,sidepanel
from circuits import Local
from ramps import approaches,spans

plaster=(0xdfddcf,0xbeb4a4,0xc4bbb1,0xa49882,0x9b9e99,0xc3ae97,0xd6d5cb,0xc5b3ae,0xa9afb2)
glass=(0x78949e,0x4f7782,0x425c73,0x7c9198,0x637c88,0x516879)
frame=(0xd4d4cb,0x878e90,0x535e62,0x9da3a2,0x837970)
ash=0x858889;chalk=0xcccbc5;graphite=0x43474c;zinc=0x9ca4a7

# An extra metre or two for balconies and roof signs beyond the 11.63 m
# reserved by the base model. Keep the opening under Tokyo Tower legible.
def clearway(road):
    areas=[LineString(road.p).buffer(16.6),Point(-1138,66).buffer(91.),
           LineString(np.vstack([road.p[-287:],road.p[:392]])).buffer(67.)]
    for station,_,width,k in spans:
        axis=(road.r[station]+k*road.t[station])/np.hypot(1,k)
        p=road.p[station]
        areas.append(LineString([p-width*.5*axis,p+width*.5*axis]).buffer(10.))
    for _,_,points,_,_ in approaches(road.p,road.t,road.r,road.e):
        areas.append(LineString(points[:,:2]).buffer(11.))
    return sh.union_all(areas)

def skin(m,a,b,normal,base,top,colour,offset,bays,floors):
    m.face((a+Z*base,b+Z*base,b+Z*top,a+Z*top),colour,
           [(offset,0),(offset+bays,0),(offset+bays,floors),(offset,floors)],hint=normal)

def roofline(m,a,b,z,drop,thickness,c):
    # A capped, open-backed cornice. No invisible rear faces.
    t=norm(b-a);run=t*(b-a).length;u=norm(t.cross(Z))
    x=a+Z*z;y=b+Z*z
    m.face([x,y,y+u*drop,x+u*drop],c,hint=Z)
    m.face([x+u*drop,y+u*drop,y+u*drop-Z*thickness,x+u*drop-Z*thickness],tone(c,.81),hint=u)
    m.face([x-Z*thickness,x+u*drop-Z*thickness,y+u*drop-Z*thickness,y-Z*thickness],tone(c,.57),hint=-Z)

def residences(g,objects,keep):
    towns=[];towers=[];streets=[]
    rng=g.random
    panel=g.part('Azabu • shopfronts','MetroPanel')
    lights=g.part('Azabu • air navigation and arcades','Light')
    for item in objects:
        if item['kind']!='building' or item['type'] in ('roof','garage','garages','shed'):continue
        p=Polygon(item['points']).buffer(0)
        if p.intersects(keep):
            p=max(sh.get_parts(p.difference(keep)),key=lambda q:q.area,default=Polygon())
        if p.is_empty or p.area<44 or p.geom_type!='Polygon':continue
        x,y=p.centroid.coords[0]
        d,j=g.road.tree.query([x,y])
        z=item['height'];levels=item['levels']
        if not z:
            if not levels:
                lo,hi=(2,6) if p.area<95 else (3,8) if p.area<242 else (4,11) if p.area<718 else (6,13)
                levels=rng.randint(lo,hi)
            z=levels*(3.21 if item['type']=='apartments' else 3.58)
        # Keep low buildings near the deck and the measured crowns of the
        # skyline. Their silhouettes are visible through the cross streets.
        if z<5 or d>311 and z<22 or d>471 and z<41:continue
        towers.append(z)
        tall=z>69.
        curtain=tall or item['type'] in ('commercial','office') or (p.area>290 and rng.random()<.38)
        colour=rng.choice(glass if curtain else plaster)
        fascia=rng.choice(frame)
        condo=item['type']=='apartments' or (not curtain and rng.random()<.68)
        close=d<174
        base=3.29 if d<177 or z>40 else .14
        top=max(4.,z-.41)
        floors=max(1,round(levels-1) if levels else round((top-base)/(3.99 if curtain else 3.25)))
        suffix=' • Sakurada' if close and y>-338 else ' • Mita' if close else ' • high district'
        m=g.part('Azabu podium'+suffix,'World')
        walls=g.part(('Azabu curtain'+suffix) if curtain else ('Azabu housing'+suffix),
                     'CurtainWall' if curtain else 'CityWall')
        poly=p.simplify(.38 if close else 1.24)
        pts=np.asarray(poly.exterior.coords)
        role=item['id']
        special=role in (1158739441,1158739444,1158739445)
        if special:colour=0x718a91
        drawSign=close and z>15 and rng.random()<.52
        alternate=rng.randrange(5)
        course=vec((*g.road.p[j],0))
        for left,right in zip(pts,pts[1:]):
            a=vec((*left,0));b=vec((*right,0))
            if (a-b).length<.24:continue
            if not poly.exterior.is_ccw:a,b=b,a
            axis=norm(b-a);n=axis.cross(Z);span=(b-a).length
            towards=n.dot(norm(course-(a+b)*.5))
            centre=(a+b)*.5
            sidepanel(m,a,b,-1.49,base,0x726f68 if condo else 0x4e585c,n)
            bays=max(1,round(span/(2.05 if curtain else 3.06)))
            skin(walls,a,b,n,base,top,colour,rng.randint(1,87),bays,floors)
            if not close and not tall:continue
            sidepanel(m,a,b,top,top+.52,fascia,n)
            if span<2.28:continue
            if tall:
                # Recessed mechanical belts. Three broad fluted crowns at
                # Azabudai and the darker, rectangular Mita slab to the south.
                if role==119996952:
                    for level in np.linspace(base,top,floors+1)[1:-1]:
                        sidepanel(m,a+n*.14,b+n*.14,level-.16,level+.31,0xbab3a6,n)
                for level in ([.192,.504,.804] if special else [.102,.892]):
                    h=level*top
                    sidepanel(m,a+n*.126,b+n*.126,h,h+(1.59 if special else .77),graphite,n)
                if special:
                    centreTower=vec((x,y,0))
                    for pt in [a,b]:
                        v=norm(pt-centreTower);p0=pt+v*.3
                        m.plane(p0+Z*(top*.53),axis*.46,Z*(top*.95),zinc)
                    k=3.4+2.82*cos((a.x-x)*.081+(a.y-y)*.038)
                    t=3.4+2.82*cos((b.x-x)*.081+(b.y-y)*.038)
                    u=a+Z*top;v=b+Z*top
                    leftCap=u+Z*k+norm(a-centreTower)*.84
                    rightCap=v+Z*t+norm(b-centreTower)*.84
                    m.face([u,v,rightCap,leftCap],0xa3acb2,hint=n)
                    lights.plane((leftCap+rightCap)*.5+n*.126,rightCap-leftCap,Z*.64,0xc6b587)
                elif span>8:
                    m.plane(a+n*.11+Z*(top*.509),axis*.633,Z*(top*.983),tone(fascia,.855))
                continue
            if towards<-.23 or span<3.8:continue
            if close:
                roofline(m,a,b,top+.57,.46,.219,fascia)
                if condo:
                    for floor in range(1,floors):
                        h=base+floor*(top-base)/floors
                        # Cantilevered balconies and alternating shaded
                        # returns give the near apartments measurable depth.
                        if alternate==4 and floor%3==0:continue
                        u=a+axis*.23;v=b-axis*.23
                        roofline(m,u,v,h,.914,.194,0xc5c1b4)
                        sidepanel(m,u+n*.83,v+n*.83,h,h+.513,fascia,n)
                        sidepanel(m,u+n*.84,v+n*.84,h+.811,h+.894,graphite,n)
                        if span>11:
                            sidepanel(m,(u+v)*.5,(u+v)*.5+n*.91,h,h+1.81,chalk,axis)
                elif towards>.16:
                    for floor in range(2,floors,2 if alternate==3 else 3):
                        h=base+floor*(top-base)/floors
                        roofline(m,a,b,h,.38,.264,fascia)
                if span>6 and towards>.26:
                    chin=centre+n*.3+Z*2.93
                    m.plane(chin,axis*(span-.35),Z*.597,graphite)
                    lights.plane(chin+n*.091,axis*(span-.67),Z*.116,0xe5c590)
                    if drawSign and span>7.3:
                        upright=top>18 and rng.random()>.59
                        length=1.44 if upright else min(12.,span*.83)
                        height=11.3 if upright else length*.255
                        pos=centre+n*1.021+Z*(min(top-1.6,12.1)+.31*height)
                        if upright:pos+=axis*(span*.395)
                        m.box(pos,(length+.26,.26,height+.294),graphite,(axis,n,Z))
                        legend(panel,rng.randint(48,60) if upright else rng.randint(24,47),
                               pos+n*.159,axis*length,Z*height)
                        drawSign=False
        faces(m,poly,top+.04,0x777e7e)
        rx,ry=poly.representative_point().coords[0]
        roof=vec((rx,ry,top))
        if tall or (close and poly.area>108.):
            size=min(15.,np.sqrt(poly.area)*.286)
            m.box(roof+Z*1.313,(size,size*.797,2.647),0x7b8083,shade=.286)
            if tall or alternate<2:
                height=8.54 if tall else 3.25
                m.cyl(roof+Z*1.8,roof+Z*height,.184,zinc,6,.054)
                if tall:lights.box(roof+Z*height,(.54,.54,.88),0xbf281a)
            elif alternate==3:
                m.cyl(roof+Z*2.2,roof+Z*4.221,min(1.33,size*.33),0xb8b8b1,8)
        if tall:
            for u in pts[:-1:max(1,(len(pts)-1)//4)][:4]:
                lights.box((*u,top+1.1),(.53,.526,.59),0xd12416)
        if close:streets.append(poly)
        towns.append(poly)
    print('Azabu',len(towns),'footprints,',sum(x>69 for x in towers),'towers,',len(streets),'near the deck')
    return sh.union_all(towns)

def river(g,objects):
    # The Furukawa runs underneath the inner loop. Profile a shorter
    # elevated link towards Akabanebashi, then carry it down to street
    # level rather than leave either end of the beam in midair.
    named={o['id']:np.asarray(o['points']) for o in objects}
    p=np.vstack([named[265048361],named[1326269690][1:],named[1326266185][1:]])
    path=LineString(p).simplify(.12)
    t=np.linspace(0,path.length,108)
    xy=np.array([path.interpolate(s).coords[0] for s in t])
    heading=np.gradient(xy,axis=0)
    base=[]
    near=1.-np.clip(np.minimum(t,t[-1]-t)/136.,0,1)
    level=10.-11.355*near*near*(3.-2.*near)
    for point,h,u in zip(xy,level,heading):
        base.append(Local((*point,h),u))
    deck=g.part('Furukawa • expressway and revetments')
    paint=g.part('Furukawa • ramp markers','Light')
    water=g.part('Furukawa • channel','Water')
    for j,(a,b) in enumerate(zip(base,base[1:])):
        def span(off,width,h,k,tint):
            deck.face([a(off,0,h),a(off+width,0,k),b(off+width,0,k),b(off,0,h)],tint,hint=Z)
        span(-9.,18.,0,0,0x656864)
        span(-9.,18.,-1.38,-1.38,0x5d686a)
        span(-.156,.31,.021,.021,0xb4bab9)
        for side in (-1,1):
            u=side*8.98
            span(u,0,-1.38,-.28,0x568080)
            span(u,0,-.28,1.07,0xafb1ab)
            span(u,-.38*side,1.07,1.07,0xc8c8bf)
            if j%2:span(side*4.31,.113,.05,.05,0xe2e1d9)
            if j%7==5:
                a.box(deck,u,0,3.39,.133,.133,5.9,0x536469)
                a.beam(deck,(u,0,6.19),(u-side*1.71,0,6.68),.161,.156,zinc)
                a.box(paint,u-side*1.74,0,6.579,.72,.365,.126,0xf3cd9e)
            if j%6==2 and level[j]>1.83:
                a.box(deck,side*5.,0,-level[j]*.5-.82,1.26,1.49,level[j]+.61,0x9a9b97)
        if min(level[j:j+2])>1.8:
            if j%6==2:a.box(deck,0,0,-1.91,17.26,1.48,1.28,0x7d8585)
            water.face([(*f(k*8.42,0)[:2],-1.132) for f,k in ((a,-1),(a,1),(b,1),(b,-1))],0x344d53,hint=Z)
    return path.buffer(12.)

def streets(g,objects,roads,blocks):
    lanes=g.part('Akabanebashi • avenues','Paddock')
    kerbs=g.part('Akabanebashi • sidewalks and lanes')
    garden=g.part('Azabu • planted strips','Field')
    green=[];links=[];paths=[]
    for o in objects:
        seq=np.asarray(o['points'])
        if o['kind']=='park':
            plot=Polygon(seq).buffer(0).difference(blocks)
            if plot.area>70.:
                faces(garden,plot,-1.136,0xabc69c)
                green.append(plot)
            continue
        if o['kind']!='highway' or o['type'].startswith('motorway'):continue
        path=LineString(seq)
        radius={'primary':8.3,'secondary':6.42,'trunk':9.64,'tertiary':4.44}.get(o['type'],2.86)
        for left,right in zip(seq,seq[1:]):
            if max(left[0],right[0])>-1046:continue
            a=vec((*left,-1.033));b=vec((*right,-1.033))
            if (b-a).length<.81:continue
            axis=norm(b-a);side=axis.cross(Z)
            lanes.face([a-side*radius,a+side*radius,b+side*radius,b-side*radius],0xbcbdbd,hint=Z)
            if radius<4 or min(a.x,b.x)<-1490 or abs(a.y+107)>540:continue
            kerbs.plane((a+b)*.5+Z*.025,b-a,side*.173,0xdbbe7a)
            for d in (-1,1):
                lip=(a+b)*.5+side*d*(radius+.63)
                kerbs.plane(lip,b-a,side*1.34,0xa19589)
                kerbs.plane(lip-side*d*1.38+Z*.028,b-a,side*.149,0xd9dcd2)
        if path.distance(Point(-1100,-145))<480:
            paths.append(path.buffer(radius*.91,quad_segs=2))
            if radius>4:
                offset=path.offset_curve(radius+.92)
                if not offset.is_empty and offset.geom_type=='LineString':
                    for d in np.arange(6,offset.length-1,13.):links.append(offset.interpolate(float(d)).coords[0])
    mask=sh.union_all([blocks.buffer(2.47),roads,*paths])
    sh.prepare(mask)
    candidates=[]
    if links:candidates.extend(links)
    for plot in green:
        x,y,h,k=plot.bounds
        sample=g.rng.uniform((x,y),(h,k),(min(690,int(plot.area/75)+1),2))
        candidates.extend(sample[sh.contains_xy(plot,*sample.T)].tolist())
    q=np.asarray(candidates)
    ok=(q[:,0]<-1081)&(q[:,0]>-1660)&(abs(q[:,1]+156)<671)&~sh.contains_xy(mask,*q.T)
    q=q[ok]
    g.stand('Azabu • street zelkovas',q,np.full(len(q),-1.18),g.rng.uniform(9.4,16.6,len(q)),
            (0xcde1bf,0xadbfad,0xc3cda8,0xe3e2b9))

def azabu(g):
    base=ROOT/'SourceArt/Survey'
    objects=json.loads((base/'Azabu.json').read_text())['objects']
    east=json.loads((base/'Shibaura.json').read_text())['objects']
    roads=clearway(g.road)
    channel=river(g,[*objects,*east])
    roads=roads.union(channel);sh.prepare(roads)
    plots=residences(g,objects,roads)
    streets(g,objects,roads,plots)
    bpy.context.scene['credit']='© OpenStreetMap contributors, ODbL. See Docs/Sources.md.'

