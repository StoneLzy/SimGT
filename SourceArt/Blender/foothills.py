"""Mountain venues. Local dimensions in metres on the exported Blender cuts."""
from math import sin,cos,pi
import numpy as np
from geometry import Vector,Z,tone
from circuits import Local

WHITE=0xe3e2d8
INK=0x242e34
METAL=0x6d757a
SILL=0x403933
STONE=0x928977
OAK=0x745039
PANE=0x334b59

def village(g,name,l,depth=10.,length=20.,eaves=5.2,pitch=.76,shade=0x854037,
            stucco=0xe1dbbf,barn=False):
    """Cross-gabled dwellings, workshops and timber sheds on a hillside."""
    m=g.part(name)
    front=depth*.5
    end=length*.5
    h=eaves
    l.box(m,0,0,-1.96,depth+.18,length+.17,5.42,STONE)
    l.box(m,0,0,h*.5,depth,length,h,OAK if barn else stucco)
    crest=h+pitch*front
    for sign in (-1,1):
        roofX=sign*(front+.80)
        l.beam(m,(0,0,crest),(roofX,0,h-.80*pitch),length+1.25,.255,shade)
        l.box(m,roofX,0,h-.8*pitch,.19,length+1.23,.28,SILL)
        m.face([l(-front,sign*end,h),l(+front,sign*end,h),l(0,sign*end,crest)],OAK,hint=l.f*sign)
        if barn:
            for j in (-1,0,1):l.box(m,j*2,sign*(end+.06),1.97,1.88,.13,3.97,SILL)
            for j in range(8):
                y=length*(j/7-.5)
                l.box(m,sign*(front+.09),y,h*.5,.24,.19,h,0x91745a)
            l.box(m,0,sign*(end+.1),h+.97,1.16,.21,1.56,SILL)
            continue
        n=max(2,round(length/4.6))
        for j in range(n):
            y=length*((j+.5)/n-.5)
            for floor in (1.78,4.32):
                x=sign*(front+.09)
                l.box(m,x,y,floor,.20,1.82,1.41,0x35434a)
                l.box(m,x+sign*.08,y,floor-.771,.32,2.36,.144,WHITE)
                for side in (-1,1):l.box(m,x,y+side*1.18,floor,.19,.46,1.47,0x465543)
        l.box(m,0,sign*(end+.13),h+.52,1.15,.25,1.26,INK)
        l.box(m,0,sign*(end+.78),3.53,depth+.27,1.59,.28,OAK)
        l.box(m,0,sign*(end+1.5),4.,depth+.27,.19,.725,OAK)
    if not barn:
        l.box(m,front*.35,end*.48,crest-.35,1.04,.87,3.71,STONE)
        l.box(m,front*.35,end*.48,crest+1.54,1.28,1.12,.18,SILL)
    g.avoid.append((l.o.x,l.o.y,max(end,front)+3.))

def sculpture(g):
    # The existing infield arch is a tilted 25 m opening. A triangulated
    # sculpture charges through its plane. The two hind legs land on
    # footings set separately into the slope, with no floating struts.
    l=g.place(3183,-85)
    m=g.part('Murtal • Corten sculpture')
    patina=0x784030
    rust=0x945139
    foot=0x3d3733
    # Elliptical body sections, each panel has its own weathering.
    def barrel(profile,count,colour):
        rows=[]
        for j,(y,x,z,rx,rz) in enumerate(profile):
            row=[]
            for i in range(count):
                k=2*pi*(i+.193*(j%2))/count
                row.append(l(x+rx*cos(k),y,z+rz*sin(k)))
            rows.append(row)
        for a,b in zip(rows,rows[1:]):
            for k in range(count):
                for tri in ([a[k-1],a[k],b[k]],[a[k-1],b[k],b[k-1]]):
                    m.face(tri,tone(colour,g.random.uniform(.829,1.126)))
        m.face(rows[0][::-1],colour)
        m.face(rows[-1],colour)
    barrel([(9.4,0,6.63,.69,1.11),(8.9,.05,7.28,1.82,1.72),(7.5,0,7.77,2.28,2.12),
            (5.7,.05,8.74,2.12,2.39),(4.1,.14,9.07,2.14,2.63),(2.47,.14,9.83,2.65,3.30),
            (.76,0,10.62,3.12,3.48),(-.82,-.15,11.27,3.09,3.37),(-2.14,-.18,11.4,2.69,2.91),
            (-3.24,0,11.08,2.14,2.13),(-4,.28,10.68,1.72,1.86),(-4.81,.5,10.33,1.31,1.55)],16,rust)
    barrel([(-4.06,.21,10.97,1.52,1.69),(-4.79,.62,11.18,1.98,2.01),(-5.96,1.,11.1,1.79,2.07),
            (-6.69,1.26,10.57,1.49,1.3),(-7.66,1.69,9.69,.93,.94),(-8.35,1.87,9.43,.93,.69)],12,patina)
    m.oval(l(1.88,-8.26,9.44),l.axes,(2.05,1.24,1.21),foot,10,5)
    def limb(coords,colour,n=8):
        m.pipe([l(*p[:3]) for p in coords],lambda k:coords[k][3],colour,n)
    for side in (-1,1):
        s=side
        # Canted horns, split ears and a hewn brow plate.
        limb([(1+1.27*s,-5.36,12.2,.59),(1+2.32*s,-5.95,12.41,.45),
              (1+2.78*s,-6.77,12.83,.34),(1+2.99*s,-7.51,13.66,.23),
              (1+2.94*s,-8.45,14.27,.119),(1+2.73*s,-9.2,14.63,.026)],0xb77650)
        limb([(1+1.26*s,-5.1,11.93,.34),(1+2.42*s,-4.83,11.83,.54),
              (1+3.28*s,-4.24,11.61,.098)],patina)
        m.oval(l(1.21+1.15*s,-6.68,11.41),l.axes,(.51,.53,.42),INK,8,4)
        # Extended forelegs, offset so the silhouette reads from both banks.
        x=1.98*s
        m.oval(l(x,-.4,9.44),l.axes,(2.32,3.91,4.08),rust,10,6)
        limb([(x,-.48,9.46,.93),(x,-.83,7.63,.914),(x,-2.43,6.62,.68),
              (x,-3.8,6.32,.56),(x,-4.86,6.38+.56*s,.52),(x,-6.16+.74*s,6.11+.75*s,.37)],patina)
        l.beam(m,(x,-5.87+.74*s,6.2+.75*s),(x,-6.91+.74*s,5.94+.75*s),.81,.84,foot)
        leg=1.5*s
        m.oval(l(leg,7.35,6.81),l.axes,(2.63,3.84,4.5),patina,10,7)
        limb([(leg,7.4,7.41,1.),(leg,6.77,5.28,.93),(leg,8.3,4.36,.726),
              (leg,9.31,2.9,.47),(leg,9.21,1.34,.41),(leg,9.52,1.04,.47)],patina)
        l.box(m,leg,9.42,.86,1.11,1.62,.83,foot)
        l.box(m,leg,9.42,-1.49,2.63,2.47,3.98,STONE)
    limb([(0,8.92,7.54,.34),(-.39,10.8,8.22,.243),(-1.18,11.61,9.81,.19),
          (-2.4,11.3,10.2,.17),(-3.75,10.82,9.86,.32),(-4.42,10.51,9.06,.064)],patina)
    g.avoid.append((l.o.x,l.o.y,17.5))


def hotel(g):
    # The survey has only the two POIs for the hotel and museum.
    # Align the stepped complex with both, on the level part of the
    # embankment east of the protected cedar grove. Track faces east.
    l=g.rooted(-779.,-385.,(.18,1))
    m=g.part('Oyama • speedway hotel')
    v=g.part('Oyama • gallery glass','Window')
    cream=0xd2cebe
    bronze=0x65483d
    blue=0x334953
    # North museum wing. A perforated rail sits above each glazed ribbon.
    l.box(m,0,0,.57,27.,106.,9.71,0x776658)
    l.box(m,-2.,.5,8.25,26.,105.,8.19,0x6c5a50)
    l.box(m,1.,36.,6.83,31.,36.,11.7,0x824c3a)
    l.box(m,3.,45.,6.7,20.,23.,11.2,0x714431)
    for z in (3.48,7.60,11.72):
        l.box(v,11.46,-18,z+1.54,1.63,67.,3.18,blue)
        l.box(m,1.22,-17.5,z,29.37,71.,.531,cream)
        l.box(m,16.06,-17.5,z+.07,.25,71.,.38,0x756f65)
        for i in range(15):
            l.box(m,14.74,-51.6+i*4.88,z+1.99,.45,.38,4.37,INK)
        l.box(v,16.61,37.4,z+.43,.21,31.2,1.78,blue)
        l.box(m,16.77,37.4,z-.97,.26,35.4,1.32,bronze)
    for i in range(33):
        l.box(m,16.94,20.3+i*1.056,8.68,.324,.243,8.08,0x8c5e44)
    # Offset two hotel wings at the central circulation core. Balconies
    # step back at each end, and the roof terminates in a thin dark fascia.
    for wing,(centre,length,bays) in enumerate(((-20.,36.,9),(22.,44.,10))):
        x=wing*-2.33
        l.box(m,x,centre,20.88,18.,length-1.63,16.45,0xae9c84)
        for i in range(4):
            h=12.89+4.08*i;offset=2.37 if i==3 else .0
            span=length-offset*2
            l.box(m,x+.52,centre,h,25.40,span,.54,cream)
            for side in [-1,1]:
                l.box(v,x+9.12*side,centre,h+1.92,.42,span-1.11,3.55,blue)
                l.box(v,x+12.37*side,centre,h+.82,.133,span-.14,1.32,0x3f5663)
                l.box(m,x+12.47*side,centre,h+1.43,.166,span,.15,INK)
            l.box(v,x,centre+(1 if wing else -1)*(span*.5-.65),h+2,18.31,.533,3.5,blue)
            for j in range(bays+1):
                d=(j/bays-.5)*(span-.36)
                l.box(m,x+10.4,centre+d,h+2,4.41,.27,4.12,cream)
                l.box(m,x+9.53,centre+d+.77,h+1.94,.313,.186,3.53,INK)
            l.box(m,x-1.72,centre,h+3.95,20.,span-.85,.52,METAL)
        l.box(m,x,centre,29.63,24.89,length-1.89,.78,0x554f48)
        l.box(m,x-.96,centre,30.18,13.75,length-14.,1.5,0xa9a193)
        l.box(m,x-4.89,centre,31.51,6.7,length-25.,2.26,0x8a887f)
    # Shaft, museum fascia and circular viewing pavilion.
    l.box(m,-.51,-.57,21.2,21.1,7.13,21.68,0x694838)
    for i in range(5):
        l.box(v,10.28,-3.3+i*1.24,22.4,.41,.66,17.11,0x323c46)
    l.box(m,-.6,0,32.,23.79,8.4,1.29,SILL)
    for floor in (0,1,2):
        h=1.37+4.*floor
        l.tube(v,(12.,-49.,h),(12.,-49.,h+3.7),7.42,blue,16)
        l.tube(m,(12.,-49.,h+3.62),(12.,-49.,h+4.08),8.41,cream,16)
    l.box(m,1.,36.,12.66,34.35,41.7,.64,cream)
    l.box(m,17.6,36.,11.1,.42,38.6,2.45,0x543624)
    l.panel(m,17.93,36.,11.12,1,30.1,1.96,'MOTORSPORT  MUSEUM',0x543624,WHITE,False)
    # Two direct foothold ramps and terraces planted with low hornbeam.
    for sign in (-1,1):
        l.box(m,14.,sign*33.,-.55,11.4,48.,4.8,STONE)
        l.box(m,14.,sign*33.,1.9,11.6,48.,.42,cream)
    g.avoid.append((l.o.x,l.o.y,62.))


def reception(g):
    # Pepper-pot clock built above the in-game reception terrace, set
    # back from the armco at Eau Rouge. The roof hides the old lightwell.
    l=g.place(960,23.6,grade=False)
    m=g.part('Eau Rouge • clock and verandah')
    w=g.part('Eau Rouge • clerestory','Window')
    rail=0x393a39
    roof=0x373d40
    plaster=0xdedbcb
    red=0x9b392b
    # Four battered hips with a slate cornice and 14 zinc dormers.
    a,b,c,d=[l(x,y,7.77) for x,y in [(-2.76,-17.91),(11.12,-17.91),(11.12,17.91),(-2.76,17.91)]]
    e=l(4.18,-14.12,11.85);f=l(4.18,14.12,11.85)
    for face in ((a,b,e),(b,c,f,e),(c,d,f),(d,a,e,f)):
        m.face(face,roof,hint=Z)
    l.box(m,4.18,0,7.61,14.01,35.86,.44,rail)
    l.beam(m,(4.18,-14.11,11.87),(4.18,14.11,11.87),.24,.18,METAL)
    for sign in (-1,1):
        for i in range(4):
            y=sign*(4.57+3.27*i)
            l.box(m,-.08,y,8.76,2.95,1.79,2.34,plaster)
            l.box(w,-1.62,y,9.11,.17,1.31,1.11,PANE)
            l.box(m,-.09,y,9.96,3.77,2.08,.23,roof)
        l.box(m,.42,sign*10.46,1.76,3.04,13.38,4.16,plaster)
        l.box(m,-1.26,sign*10.46,2.01,.29,12.76,1.72,rail)
        for i in range(6):
            y=sign*(3.61+2.61*i)
            l.box(m,-1.49,y,2.16,.28,.33,3.21,plaster)
            l.box(m,-2.92,y,5.48,.17,.19,3.17,plaster)
        l.beam(m,(-.39,sign*10.2,6.98),(-3.21,sign*10.2,6.24),14.3,.226,red)
        for z in (3.8,4.39,4.72):l.box(m,-2.96,sign*10.25,z,.127,14.21,.121,rail)
    l.box(m,-1.43,0,4.02,3.56,6.36,8.31,plaster)
    l.box(w,-3.22,0,3.64,.14,3.43,5.13,PANE)
    l.box(m,-.72,0,10.159,6.99,5.97,3.899,plaster)
    l.box(m,-.72,0,12.07,7.58,6.41,.39,roof)
    l.box(m,-.72,0,12.74,4.61,4.84,1.14,plaster)
    l.tube(m,(-.72,0,13.21),(-.72,0,13.47),3.51,roof,8)
    m.cyl(l(-.72,0,13.44),l(-.72,0,15.62),3.5,roof,8,r2=.22)
    l.tube(m,(-.72,0,15.43),(-.72,0,16.8),.124,METAL,6)
    l.tube(m,(-4.34,0,10.18),(-4.2,0,10.18),1.419,INK,24)
    l.tube(m,(-4.36,0,10.18),(-4.33,0,10.18),1.26,WHITE,24)
    for i in range(12):
        t=pi*i/6
        l.beam(m,(-4.39,1.05*cos(t),10.18+1.05*sin(t)),(-4.39,1.2*cos(t),10.18+1.2*sin(t)),.073,.073,INK)
    for y,z in ((.68,10.58),(-.79,10.89)):
        l.beam(m,(-4.43,0,10.18),(-4.43,y,z),.093,.113,INK)
    g.avoid.append((l.o.x,l.o.y,22.))


def strata(g,name,spans,colours):
    """Irregular ledges supported by the actual cut, including its ends.
    Use the porous mineral texture above the scaled kerb/tyre-wear region.
    """
    # Keep the kerb gravel's scanned grains, without the raked trap rows.
    # An independent seed isolates the rock from tree and grass placement.
    m=g.part(name+' • weathered stone','Escarpment')
    slate=np.random.default_rng(40374)
    net=g.part(name+' • rockfall protection','Mesh')
    iron=g.part(name+' • anchorage')
    
    for start,end,side,near,far in spans:
        rows=round((end-start)/1.276)
        cols=round((far-near)/1.038)
        s=np.linspace(start,end,rows+1)[:,None]
        t=np.linspace(.0,1.,cols+1)[None,:]
        station=s+slate.uniform(-.241,.241,(rows+1,cols+1))
        i=station.astype('i')%g.road.n
        a=near+1.93*np.cos(s*.079)+.78*np.cos(s*.33)
        b=far+2.4*np.cos(s*.064)+1.78*np.cos(s*.19)
        off=side*((1.-t)*a+t*b+slate.uniform(-.174,.174,station.shape))
        p=g.road.p[i]+g.road.t[i]*(station%1)[:,:,None]+g.road.r[i]*off[:,:,None]
        floor=g.altitude(p.reshape(-1,2)).reshape(off.shape)
        # An oblique discontinuity separates the two faces of the fold.
        vein=t*29.+np.sin(s*.021)*1.47+.31*np.cos(s*.143)
        base=np.sin(vein)+.67*np.cos(s*.117+t*20.)
        ledge=(.37+.34*np.maximum(.0,base)+slate.uniform(-.088,.159,station.shape))
        # Previous strata pierced the slope at every trough, leaving black
        # ribbons between slabs. Taper only at the edges of an outcrop.
        edge=np.minimum((1.-abs(2.*t-1.))*4.,
                        np.minimum(s-start,end-s)*.187)
        edge=np.minimum(edge,.34*(off*side-np.where(side<0,g.road.left[i],g.road.right[i])-3.1))
        edge=np.clip(edge,0.,1.)
        h=floor+ledge*edge-.459*(1.-edge)**3
        vertices=np.concatenate((p,h[:,:,None]),axis=2)
        tex=np.stack((station*.642,2.86+floor*.61),axis=2)
        def tint(j,k):
            c=colours[(2*k+round(.884*np.sin(j*.124)))%len(colours)]
            return tone(c,1.22+.128*base[j,k]+slate.uniform(-.191,.196))
        m.grid(vertices,tint,lambda j,k:tex[j,k],hint=Z)
        # Narrow inclined catch mesh anchored to the toe of the rock cut.
        # Fixed strand count per metre with Veil's screen-derivative filter.
        last=None
        for meter in range(start+4,end-2,5):
            index=meter%g.road.n
            radius=(g.road.left if side<0 else g.road.right)[index]
            xy=g.road.p[index]+g.road.r[index]*side*(radius+3.19)
            z=g.altitude(xy[None])[0]
            post=Vector((*xy,z-.29))
            crown=post+Vector((*g.road.r[index],0.))*.61*side+Z*2.92
            iron.cyl(post,crown,.095,0x6a6257,5,.063)
            if last:
                a0,a1=last
                net.face((a0,post,crown,a1),0xc4c3c1,
                         [(meter-5,0.),(meter,0.),(meter,2.92),(meter-5,2.92)])
                iron.cyl(a1,crown,.051,0x696356,4)
            last=post,crown

def fencing(g,name,spans):
    """Timber or galvanised fences, stepped along the true grade."""
    m=g.part(name)
    for start,end,side,offset,step,length,wood in spans:
        ss=np.arange(start,end,step,dtype=int)
        ii=ss%g.road.n
        xy=g.road.p[ii]+g.road.r[ii]*(offset*side)
        z=g.altitude(xy)
        # A return straight can be closer than the corner from which the
        # fence was laid out. Test posts and the chord against every lane.
        fits=g.clear(xy,z,5.14,.42)
        mids=(xy[1:]+xy[:-1])*.5
        chords=g.clear(mids,g.altitude(mids),5.14,.42)
        posts=0
        for i,j in enumerate(ii):
            if not fits[i]:
                posts=0;continue
            if posts and (not chords[i-1] or np.linalg.norm(xy[i]-xy[i-1])>1.8*step):posts=0
            c=0x79654c if wood else METAL
            l=Local((*xy[i],z[i]),g.road.t[j])
            l.box(m,0,0,length*.5-.12,.176,.172,length+.46,c)
            if posts:
                for k in range(2):
                    extra=Z*(length*(.9-.447*k))
                    m.beam(prev+extra,l.o+extra,.111,.163 if wood else .088,tone(c,1.18))
            posts+=1;prev=l.o

def foothills(g):
    from paddocklife import apron
    if g.code=='RB':
        sculpture(g)
        village(g,'Spielberg • dairy farm',g.place(1530,-163),11.3,21.,5.87)
        village(g,'Spielberg • dairy farm',g.place(1506,-168),9.5,17.8,5.22,.67,0x736863,barn=True)
        village(g,'Spielberg • dairy farm',g.place(1970,-160),12.42,20.91,5.77,.84,0x8f5845)
        village(g,'Spielberg • dairy farm',g.place(1942,-158),11.12,21.15,5.76,.72,0x6d5441,barn=True)
        fencing(g,'Murtal • hay meadows',[(1470,1605,-1,110.,6,1.51,True),(1640,2054,-1,127.,7,1.63,True)])
        apron(g,'Steiermark',-64,251,36.9,98.,[(-47,234,86.,19,1),(-62,0,65.,6,0),(115,153,61.,5,0)])
    elif g.code=='SP':
        reception(g)
        strata(g,'Blanchimont',[(6194,6344,-1,24.3,40.4),(6352,6587,-1,24.4,46.9),
                                 (6594,6655,-1,25.8,40.5)],(0xbdb4a9,0x9a9589,0xbdb3a5,0x8c867a,0xada69f))
        fencing(g,'Ardennes • trail',[(6419,6652,-1,51.,5,1.77,False)])
        apron(g,'Francorchamps',-34,270,43.,80.,[(6,262,70.,18,-1)])
    elif g.code=='FJ':
        hotel(g)
        apron(g,'Shizuoka',-68,313,43.6,92.,[(-61,-16,62.,7,0),(20,115,62.,10,0),(173,244,62.,7,0),(283,307,62.,10,0),(60,316,82.,23,-1)])
        fencing(g,'Oyama • club access',[(3470,3740,-1,76.,9,1.51,False)])

