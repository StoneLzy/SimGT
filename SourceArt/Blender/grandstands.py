"""Main grandstands, pit complexes, race control and trackside facilities.
Sight lines and footprints are derived from the available site outlines.
Individual seats, roof structures and interior details are authored here.
"""
from japanland import *
class Facilities(Island):
 def tribune(self,start,end,front,n,banks,sector,zone):
    rng=self.rng
    suz=self.suzuka
    stride=.768 if suz else .802
    rise=.388 if suz else .35
    pitch=(end-start)/n
    depth=(sum(banks)*stride+3.72)
    over=9.74 if suz else .86
    # Level roof over the falling Suzuka straight, concrete seating in
    # shorter stepped blocks so the access galleries track the slope.
    roofZ=max(self.point(j,front).z for j in (start,end))+sum(banks)*rise+(9.2 if suz else 10.62)
    for block in range(n):
        s=mix(start,end,(block+.5)/n)
        tag=f'{zone}-{block+1:02d}'
        m=self.part(tag+' • seating','World','Grandstand')
        j=self.part(tag+' • roof steel','World','Grandstand')
        g=self.part(tag+' • spectator suites','Window','Grandstand')
        fans=self.part(tag+' • public','Crowd','Grandstand')
        sign=self.part(tag+' • signage','World','Grandstand')
        l=self.frame(s,front)
        roof=roofZ-l.o.z
        half=pitch*.5
        self.footprint(l,-depth*.5,0,depth,pitch)
        lower=2.14 if suz else 3.18
        lower+=.24*(roof-23) if suz else 0.
        exterior=0xc6caca if suz else 0xa8abaf
        metal=0x62717d if suz else 0x667881
        apron=0x254559 if suz else 0x2c3d4d
        def slab(x,z,w,h,c,material=None):
            l.box(material or m,-x,0,z,w,pitch+.037,h,c)
        slab(depth*.5,lower*.5-2.32,depth,lower+4.51,0x8b8f8e)
        slab(depth*.5,lower,depth+.89,.226,0xbabab7)
        slab(.1,lower-.526,.48,1.184,apron)
        slab(-.177,lower-.016,.096,.139,ivory)
        for y in [-half+.18,half-.18]:
            l.box(m,-.098,y,-.271,.57,.452,lower*2.59,0x8d978e)
        c=[0x225681,0xf0efda,0x1e506e,0xd6e1dd] if suz else [0x6583a0,0x758e9a,0xbcc6c5,0x396385]
        x=.92;z=lower+.53
        for tier,rows in enumerate(banks):
            for y in [-half+.53,half-.53]:
                l.beam(m,(-x,y,z),(-x-rows*stride,y,z+rows*rise),.412,.45,0x82858b)
                for k in range(3):
                    b=x+stride*rows*(k+.967)/3
                    h=z+(b-x)*rise/stride
                    l.box(m,-b,y,h*.5-1.72,.492,.515,h+3.45,0x909296)
            slab(x+rows*.5*stride,z-.37,rows*stride,.783,0x666c72)
            slab(x+rows*stride,z+.5*rise*rows,.28,rows*rise+1.3,0x727c7e)
            for dz in (.209,.523,1.004):slab(x-.323,z+dz,.046,.041,steel)
            for y in seq(-half+.11,half-.11,round(pitch/1.82)):l.box(m,-x+.323,y,z+.47,.048,.062,1.12,steel)
            cap=0x52606d
            fill=rng.uniform(.64,.92)
            for row in range(rows):
                r=x+row*stride;h=z+row*rise
                slab(r+stride*.5,h-.5*rise,stride+.021,rise+.027,0x83888b)
                for k in range(sector):
                    lo=mix(-half,half,k/sector)+.592
                    hi=mix(-half,half,(k+1)/sector)-.592
                    y=(lo+hi)*.5
                    col=c[(tier+block+k+row//6)%4]
                    l.box(m,-r-.568,y,h+.431,.37,hi-lo,.082,col)
                    l.box(m,-r-.711,y,h+.583,.089,hi-lo,.335,col)
                    l.box(m,-r-.46,y,h+.19,.111,hi-lo,.343,cap)
                    if k==0 or k==sector-1:
                        ly=lo-.546 if k==0 else hi+.562
                        l.box(m,-r-.561,ly,h+.116,.374,1.13,.189,0xa5a9a4)
                        if row%4==0:l.box(m,-r-.384,ly,h+.221,.037,1.13,.028,0xe5c053)
                    for ay in seq(lo+.251,hi-.251,max(1,round((hi-lo)/.563)-1)):
                        if rng.random()>fill:continue
                        self.person(fans,l(-r-.519,ay+rng.uniform(-.039,.039),h+.048),l.f,0,
                                    rng.uniform(.734,.97) if r>over else rng.uniform(.81,1.05))
            x+=stride*rows;z+=rows*rise
            if tier<len(banks)-1:
                slab(x+1.1,z-.127,2.35,.22,0xafb1b1)
                slab(x+.062,z+.442,.138,1.25,ivory)
                slab(x+.375,z+.63,.593,1.87,0x52585b)
                slab(x+.021,z+.678,.072,1.33,0x658291,g)
                for y in seq(-half,half,round(pitch/2.21)):l.box(m,-x+.055,y,z+.624,.079,.096,1.41,steel)
                slab(x+1.04,z+1.461,2.38,.228,0xe1e1db)
                slab(x+1.077,z+.997,1.89,.586,0xc0bfba)
                x+=2.26;z+=1.92
        slab(depth-.208,z+1.41,.168,3.11,0x809091)
        slab(depth-.14,z+.066,.284,.467,steel)
        # Angled cantilever deck. A bright, very thin front lip, dark
        # truss, rainwater gutter and periodic canted columns are separate.
        tip=(over,roof+(.18 if suz else 1.02))
        heel=(depth+1.85,roof-.84)
        for lift,thick,tint in [(0,.182,ivory),(-.224,.044,0x8b9394)]:
            l.beam(j,(-tip[0],0,tip[1]+lift),(-heel[0],0,heel[1]+lift),pitch+.261,thick,tint)
        def canopyZ(u):return mix(tip[1],heel[1],u)+.226*sin(u*pi)
        for v in seq(.02,.995,10):
            slab(mix(over,heel[0],v),canopyZ(v)-.547,.177,.142,0x768186,j)
        for y in [-half+.322,0]:
            for a in [-.44,-1.24]:
                l.beam(j,(-over,y,tip[1]+a),(-heel[0],y,heel[1]+a),.221,.154,metal)
            for k in range(18):
                def pt(i):return (-mix(over,heel[0],i/18),y,canopyZ(i/18)-.462-(i%2)*.816)
                l.beam(j,pt(k),pt(k+1),.102,.114,steel)
            for r0,y0 in [(depth+.02,y),(depth-5.143,y)]:
                l.beam(j,(-r0,y0,0),(-depth+1.07,y,roof-1.26),.412,.416,0x888f96)
            l.beam(j,(-depth-2.26,y,roof*.58),(-depth+8.63,y,roof-1.29),.326,.292,metal)
            l.box(j,-depth-.838,y,roof*.5,.402,.413,roof+.639,metal)
            if suz:
                l.box(j,-depth-.912,y,roof+3.41,.167,.177,7.377,steel)
                l.beam(j,(-depth-.912,y,roof+7.13),(-over-1,y,roof+.25),.068,.077,steel)
                l.beam(j,(-depth-.912,y,roof+7.13),(-depth*.74,y,roof-.061),.068,.077,steel)
        slab(over,tip[1]-.264,.19,.887,ivory,j)
        slab(over-.12,tip[1]-.392,.073,.262,0x2d6273 if suz else 0x394856,j)
        slab(over-.096,tip[1]-.699,.161,.066,0xd3dddd,j)
        name,bg,fg=logos[(block//2)%len(logos)]
        for k in range(2):l.panel(sign,.363,(k-.5)*pitch*.5,lower-.58,1,pitch*.488,.932,name,bg,fg)
        if block%2==0:l.panel(sign,-over-.138,0,tip[1]-.624,1,4.871,1.42,tag,apron,white,False)
        for obj in m,j,g,fans,sign:obj.bake()
 def stands(self):
    if self.europe:
        blocks=self.bleachers
    elif self.suzuka:
        self.tribune(-10,178,-22.8,9,(15,23),2,'V2')
        # Sightlines from A, B, C and D, the ends of the esses, hairpin,
        # Spoon, 130R and the two halves of the final chicane.
        blocks=[(221,-23.7,54,15),(286,-24.24,67,19),(361,-23.9,70,18),
                (433,-25.1,65,18),(510,-29,67,14),(606,-37,66,17),
                (690,-73,74,24),(749,-75,69,26),(806,-62,47,31),
                (856,-52,51,25),(901,-37,41,18),(963,-25.2,43,18),
                (1013,-23,46,17),(1092,-22,41,16),(1196,-33,60,22),
                (1256,-37,67,19),(1317,-26,41,17),(1490,-38,59,17),
                (1568,-33,62,18),(1641,-29,38,15),(1846,-21,47,14),
                (2276,-44,44,13),(2838,34,40,12),(2886,50,47,17),
                (2910,50,42,20),(2945,43,46,18),(3150,-35,38,11),
                (3774,60,55,16),(3913,58,41,16),(3976,60,55,11),
                (4987,41,52,14),(5107,50,62,15),(5301,-30,42,18),
                (5356,-45,43,20),(5393,-53,52,26),(5527,-28,54,20),
                (5580,-27,52,18),(5639,-25,49,14),(5694,-27,44,11)]
    else:
        self.tribune(-189,304,-18.46,23,(14,22),2,'A')
        blocks=[(636,-88,54,16),(704,-101,68,23),(744,-105,53,25),
                (802,-92,44,23),(1299,65,43,12),(1955,58,46,14),
                (2810,-94,65,17),(3046,-53,42,12),(3607,-61,47,13)]
    for s,a,size,rows in blocks:
        # On the inside of a tight turn a straight grandstand may reach
        # across the next corner. Test the footprint before committing.
        l=self.frame(s,a)
        corners=np.array([l(x,y)[:2] for x in np.linspace(0,np.sign(a)*rows*.77,6)
                          for y in np.linspace(-size*.5,size*.5,11)])
        dist,idx=self.tree.query(corners)
        off=((corners-self.p[idx])*self.r[idx]).sum(axis=1)
        bound=np.where(off<0,self.left[idx],np.maximum(self.right[idx],self.pit[idx]+5))
        if np.min(dist-bound)<1.03:continue
        poly=Polygon([l(x,y)[:2] for x,y in [(0,-.5*size),(0,.5*size),(np.sign(a)*rows*.77,.5*size),(np.sign(a)*rows*.77,-.5*size)]])
        if any(poly.intersection(q).area>.115*poly.area for q in self.footprints):continue
        ground=self.triangleHeight(corners)
        level=max(1.62,float(np.percentile(ground[:11],90))-l.o.z+1.11)
        self.stand(s,a,size,rows,self.europe and s in self.covered,level)
    print('Stand blocks',len(self.footprints),flush=True)
 def building(self,begin,end,n,bay,front,first):
    rng=self.rng
    suz=self.suzuka
    # Garage modules are grouped for culling. Back-of-house service rooms
    # and a two-storey hospitality deck project beyond the garage opening.
    for k in range(0,n,6):
        last=min(n,k+6)
        self.pitrow(mix(begin,end,k/n),mix(begin,end,last/n),last-k,bay,front,True,first+k)
    step=(end-begin)/n
    for k in range(0,n,6):
        m=self.part('Pit complex • roof canopy','World','Hospitality')
        g=self.part('Pit complex • suites','Window','Hospitality')
        lamp=self.part('Balcony lighting','Light','Hospitality')
        fan=self.part('Pit terrace','Crowd','Hospitality')
        poles=self.part('Team mast','World','Hospitality')
        flags=self.part('Pit flags','Flag','Hospitality')
        for i in range(k,min(k+6,n)):
            s=begin+(i+.5)*step
            f=self.frame(s,front)
            w=step+.135;h=7.59
            def box(x,z,d,t,c,ob=m):
                f.box(ob,x,0,z,d,w,t,c)
            if not suz:
                # Seven-metre clear openings separated by structural piers.
                pier=max(.42,(step-7.0)*.5)
                for side in (-1,1):
                    f.box(m,.005,side*(step-pier)*.5,1.78,.36,pier,3.565,0xaeb4b9)
                    f.box(m,-.197,side*(step-pier)*.5,.793,.068,pier,.197,0x963c35)
            box(bay+3.14,3.032,6.65,10.342,0xa8afb0)
            box(bay+1.13,7.325,9.34,.381,0xb8babd)
            podium=3.84 if suz else 4.57
            box(podium+bay*.42,h+1.676,bay*.86,3.27,0x8c9191)
            box(podium-.22,h+1.722,.13,2.378,0x415b64,g)
            for j in range(5):
                y=(j/4-.5)*step
                f.box(m,podium-.323,y,h+1.65,.101,.092,2.58,steel)
            box(1.721,h-.321,6.67,.423,0xb7b9b2)
            box(-1.628,h-.365,.062,.476,0x155477 if suz else 0x9c322d)
            box(-1.662,h-.329,.035,.095,ivory)
            box(podium-.356,h+.35,.361,.631,0xb4b7b2)
            height=h+3.411
            for x in (.28,bay-2):
                for j in [-.5,.5]:
                    f.box(m,x,j*step,h+1.439,.143,.177,3.45,steel)
            if suz:
                f.beam(m,(-1.49,0,height+.785),(bay+2,0,height-.329),w+.092,.291,0xeceee6)
                f.beam(m,(-1.077,-.434*step,height+.48),(4.83,-.434*step,height-.616),.173,.165,steel)
                box(-1.534,height+.641,.112,.534,ivory)
                box(-1.604,height+.502,.053,.164,0x33618d)
                if i%4==0:
                    f.box(m,bay*.66,0,height+.542,3.91,step*.707,1.55,0x9a9e9e)
                    f.box(m,bay*.63,0,height+1.368,4.33,step*.76,.202,steel)
            else:
                box(bay*.53,height,1.18*bay,.311,ivory)
                box(-.72,height-.142,.147,.729,0x565e6b)
                box(-.79,height-.31,.083,.108,0xb82d2b)
                f.beam(m,(-.83,step*.474,height-.38),(4.781,step*.474,height-.428),.327,.45,0x939699)
                if (i//4)%2==0 and first==1:
                    box(bay*.5,height+1.618,bay*.642,3.13,0xcececb)
                    box(bay*.173,height+1.738,.169,1.824,0x506372,g)
                    box(bay*.491,height+3.142,bay*.726,.254,ivory)
            box(-.644,6.808,.114,.067,0xf0f3e9,lamp)
            if i%2==0:
                col=(0xa12223,0x265e96,0xe1e0d6,0x38424b,0x116765)[(i//2)%5]
                flag(poles,flags,f,1.343,-step*.28,height+2.84,2.6,1.347,col,ivory)
            for p in range(4):
                self.person(fan,f(rng.uniform(1.2,3.24),rng.uniform(-.45,.45)*step,h+.02),-f.f,1,.92)
        for o in m,g,lamp,fan,poles,flags:o.bake()
 def paddock(self):
    if self.suzuka:
        self.building(-29.6,309.6,48,15.43,24.52,1)
        self.mainBuilt.update([183394522,184422099])
    else:
        self.building(-14,312,34,22.,24.34,1)
        self.building(322,421,11,11.,33.25,35)
        self.mainBuilt.update([374404683,593209602,628307297,593469925])
    self.service()
    # Glazed race control with a projecting observation deck, aerials,
    # race timing screens and the second line of suites over the pit wall.
    sz=self.suzuka
    m=self.part('Race control','World','Timing')
    g=self.part('Control-room glass','Window','Timing')
    led=self.part('Timing • LEDs','Light','Timing')
    l=self.frame(323 if sz else -34,25 if sz else 30.6)
    self.footprint(l,9,0,26,27 if sz else 34)
    span=23.74 if sz else 33.85
    title='SUZUKA  CIRCUIT' if sz else 'FUJI   SPEEDWAY'
    l.box(m,8.46,0,7.106,16.23,span,17.84,0x788790)
    for k in range(4):
        level=.28+k*3.874
        d=(.2,.69,1.5,3.11)[k]
        l.box(m,-d*.5,0,level+1.1,d+1.1,span+.17,3.17,0x787e7c)
        l.box(g,-d-.579,0,level+2.136,.13,span,2.389,0x3b5968)
        l.box(m,-d*.5,0,level+3.746,d+2.13,span+.44,.368,0xdfdfd7)
        l.box(m,-d-.605,0,level+.697,.21,span+.234,.613,0xcfd0cd)
        for y in seq(-span*.5,span*.5,16):
            l.box(m,-d-.667,y,level+2.229,.148,.075,2.674,ivory)
        for y in (-1,1):
            l.box(g,6.73,span*.503*y,level+2.128,14.88,.162,2.206,0x406074)
            l.box(m,7.259,span*.502*y,level+3.668,18.24,.487,.349,0xd5d9d9)
            for x in seq(-.76,14.19,7):l.box(m,x,y*(span*.5+.266),level+2.139,.126,.11,2.343,steel)
    l.box(m,6.8,0,16.43,22.253,span+1.05,1.28,0xd7d9d9)
    l.panel(m,-4.523,0,16.311,-1,span-.167,1.536,title,0x254565 if sz else 0x22282f,white)
    l.box(m,11,2,18.375,9.19,15.712,3.841,grey)
    for x,y,h in [(6.2,3,8.9),(3.2,-7.2,10.131),(14,-9,4.52),(7,-2,5.73)]:
        l.tube(m,(x,y,16.86),(x,y,17+h),.085,white)
        for i in range(4):l.box(m,x,y,16+h-i*.411,.052,1.174-i*.13,.08,steel)
    # Opaque timing pylon with recessed displays and numerals.
    s=190 if sz else 289;side=-1 if sz else 1
    t=self.frame(s,side*(23.74 if sz else 24.43))
    if not sz:t=self.frame(317,22.55)
    height=22.85 if sz else 24.6
    dim=2.52
    t.box(m,0,0,height*.44,1.172,1.184,height+4.6,0x6c7982)
    t.box(m,0,0,height*.71,dim,1.638,height*.591,0x212528)
    for i in range(10):
        z=height-.95-i*1.086
        t.box(m,0,-.826,z-.447,dim,.032,.055,0x797f81)
        for j,value in enumerate((i+1,[27,6,17,33,24,2,19,68,7,16][i])):
            led.label('%02d'%value,t((j-.5)*1.18,-.859,z),t.r*.854,Z*.649,0xd9decd if j==0 else 0xef9835,False)
    t.sign(m,0,-.824,height+.894,2.91,2.331,'LAPS',ivory,0x26506a,False)
    t.box(m,0,0,height+2.23,3.083,2.071,.367,0x718186)
    m.bake();g.bake();led.bake()
    print('Garage modules',48 if sz else 45,flush=True)
