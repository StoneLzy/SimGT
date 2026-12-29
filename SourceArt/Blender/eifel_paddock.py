"""Eifel GP facilities in ETRS89 / UTM32N, offset (354000, 5578000).

Built in Blender once for the shared GP and endurance venue. Centre lines and
stand envelopes surveyed against © OpenStreetMap contributors (ODbL), ways
32895415, 32923562, 33007230, 33076412, 34444288, 34260879/81, 34435162–
34435228, and the LVermGeo Rheinland-Pfalz DOP20 2023 and DGM1 2025.
Architecture and signage drawn here, no photo textures.
References for track-facing details:
https://nuerburgring.de/business/eventlocations/hazet-pits
https://www.hocheifel-nuerburgring.de/unterkunftsuche/a-dorint-am-nuerburgring
https://www.bmw-m.com/en/topics/magazine-article-pool/25-jahre-bmw-m-und-nuerburgring.html
https://www.kuladig.de/Objektansicht/O-83857-20140121-2
"""
from math import pi, sin, cos, ceil
from random import Random
import numpy as np
from circuits import Local
from geometry import Vector, Z, tone, norm, seq

# X = right of the start line, Y = down the straight. A fixed datum rather
# than course metres keeps the buildings registered on every route.
ALIGN = Local((-49.715, -45.252, 0), (-.720199, -.693768))
SILVER, WHITE, STONE, ZINC = 0xa8b4bc, 0xe6e9e6, 0xa7a39c, 0x64707b
NIGHT, INK, SCARLET, OCHRE = 0x29313a, 0x161c23, 0xbb2732, 0xe1ad36
PANES = (0x516778, 0x415767, 0x57707e, 0x526c7b, 0x607583, 0x364c60)
BRANDS = [('KESSEN',SCARLET,WHITE), ('FORMA',OCHRE,INK),
          ('EISEN',0x254773,WHITE), ('VECTOR',INK,WHITE)]


class Site:
    def __init__(self, c):
        self.c = c
        self.rng = Random(19740512)

    def base(self, p):
        return float(self.c.ground(np.array([p[:2]], float))[0])

    def frame(self, x, y, h=None):
        p = ALIGN(x,y)
        return Local(p+Z*(self.base(p) if h is None else h), ALIGN.f)

    def mark(self, l, x, y, width, length):
        if hasattr(self.c, 'footprints'):
            self.c.footprints.append(np.array([l(x+a*width*.5,y+b*length*.5)[:2]
                                              for a,b in ((-1,-1),(1,-1),(1,1),(-1,1))]))

    def batch(self, name, windows=False, crowd=False):
        return (self.c.part(name),
                self.c.part(name+' glass','Window','Facilities') if windows else None,
                self.c.part(name+' public','Crowd','Grandstand') if crowd else None)

    def fan(self, m, l, x, y, z, value, staff=False):
        # Existing 16 x 4 atlas, seated silhouettes on the lower two rows.
        rng = self.rng
        u = rng.randrange(16)/16
        v = .5 if staff else rng.randrange(2)*.25
        h = rng.uniform(.92,1.075)
        axis = norm(l.f + l.r*rng.uniform(-.41,.41))
        m.plane(l(x,y,z+1.03*h),axis*(1.03*h),Z*(2.06*h),tone(WHITE,value),
                [(u+.0007,v+.001),(u+.0618,v+.001),(u+.0618,v+.249),(u+.0007,v+.249)])

    def panes(self, m, g, l, x, y, h, length, height, side, count, rake=0., dark=False):
        # Separate glass and mullions, recessed unit, optional top cant.
        d = length/count
        slope = Z*height+l.r*(rake*side)
        p = l(x+rake*.5*side,y,h)
        for i in range(count):
            a = p + l.f*((i+.5-count*.5)*d)
            tint = self.rng.choice(PANES)
            g.plane(a,l.f*(side*d),slope,tone(tint,.77 if dark else 1.0))
            m.plane(a+l.r*(.034*side), l.f*(side*d),slope*.038, ZINC if dark else SILVER)
            m.plane(a-l.f*(d*.495)+l.r*(.046*side),l.f*(side*.093),slope,NIGHT if dark else SILVER)

    def garage(self):
        # 33 bays. The surveyed roof overhangs the pit lane. Recess garage
        # jambs to +23.1 so a car can stop at +19 without touching concrete.
        pitch = 7.45
        for block in range(3):
            m,g,fans = self.batch('Boxengasse '+str(block+1),True,True)
            span = 11*pitch
            mid = 58.6+(block+.5)*span
            l = self.frame(23.1,mid)
            self.mark(l,11.8,0,24.5,span)
            # Exterior walls and deep recess, no black decal over the doors.
            l.box(m,14.36,0,.76,15.3,span,8.2,STONE)
            l.box(m,3.65,0,4.16,7.9,span,.49,NIGHT)
            l.box(m,2.27,0,4.66,6.01,span,.75,0xdbe0df)
            l.box(m,-1.17,0,5.02,3.12,span,.105,ZINC)
            l.box(m,-.94,0,4.25,.33,span,.14,WHITE)
            l.box(m,-.79,0,4.64,.18,span,.62,0x285572)
            for i in range(11):
                no = i+1+11*block
                y = (i-5)*pitch
                floor = self.base(l(0,y))-l.o.z
                l.box(m,3.58,y,floor-.77,6.75,pitch,1.53,0x777a7a)
                l.box(m,6.61,y,1.72,.24,pitch,4.45,0x242a2e)
                l.box(m,2.86,y-pitch*.5,1.42,5.7,.48,5.02,0x9ca4a8)
                l.box(m,-.09,y-pitch*.5,1.91,.33,.57,4.2,WHITE)
                l.box(m,-.28,y-pitch*.5,.49,.12,.59,1.39,SCARLET)
                l.box(m,-.16,y,3.69,.54,6.96,.47,ZINC)
                l.box(m,-.32,y-pitch*.5+1.06,3.05,.18,.1,1.39,ZINC)
                l.box(m,-.32,y-pitch*.5+1.06,2.48,.56,.155,.34,INK)
                l.box(m,-.65,y-pitch*.5+1.06,2.48,.13,.13,.18,0x9f361b)
                for j in (-1,1):
                    l.box(m,-.19,y+j*3.41,1.78,.26,.12,3.91,ZINC)
                l.box(m,-.37,y,3.925,.11,6.95,.073,WHITE)
                _number(m,l,-.906,y,4.63,-1,no,.42,WHITE)
                for side in (-1,1):
                    l.box(m,-.887,y+side*2.1,4.64,.044,2.22,.104,0x89b9cc)
                if no in (2,10,15,21,26,32):
                    l.box(m,.34,y,1.59,.11,6.99,4.07,0x787e85)
                    for z in seq(.34,3.3,8):
                        m.plane(l(.27,y,z),-l.f*6.9,Z*.04,0x495059)
                    self.panes(m,g,l,.22,y,1.94,6.48,.56,-1,6,dark=True)
                else:
                    # Distinct service islands, tools, tyre racks and work lamps.
                    tint = [0xc43832,0x344d6d,0x349199,0x828b8a,0xd6d8d9][(no//2)%5]
                    l.box(m,5.33,y,1.28,.73,5.95,2.86,0x495159)
                    l.box(m,4.91,y,1.44,.15,5.88,.31,tint)
                    l.box(m,4.56,y+1.43,.71,1.,2.27,1.82,INK)
                    l.box(m,4.54,y+1.43,1.63,1.17,2.49,.17,SILVER)
                    l.box(m,1.98,y,3.72,.27,4.2,.138,0xe2ebe4)
                    for z in (.42,.72,1.02,1.32):
                        m.plane(l(4.04,y+1.43,z),-l.f*1.96,Z*.08,ZINC)
                    if no%3==0:
                        for j in range(3):
                            p = l(2.7,y-2.32,floor+.313*j)
                            m.cyl(p,p+Z*.304,.364,INK,9,caps=False)
                        m.cyl(p+Z*.30,p+Z*.32,.352,NIGHT,9)
                    # Bay partitions, tool cabinets, monitor and trolley wheels.
                    l.box(m,2.71,y-3.37,1.46,4.84,.19,3.22,0x434c56)
                    l.box(m,2.27,y-3.25,1.69,3.98,.09,.56,tint)
                    l.box(m,1.59,y-3.17,2.43,1.02,.16,.66,INK)
                    l.box(m,1.59,y-3.08,2.43,.92,.04,.51,0x497182)
                    l.box(m,1.73,y+2.58,floor+.65,1.,1.14,1.04,NIGHT)
                    l.box(m,1.73,y+2.58,floor+1.22,1.15,1.29,.12,tint)
                    for side in (-1,1):
                        l.box(m,1.73,y+2.58+side*.39,floor+.095,.87,.13,.19,INK)
                    for j in range(4):
                        m.plane(l(1.219,y+2.58,floor+.28+j*.221),-l.f*.93,Z*.049,SILVER)
                    self.fan(fans,l,2.2,y+self.rng.uniform(-1.56,.5),floor,.68,True)
                    if no%3==1:self.fan(fans,l,.39,y+2.3,floor,.82,True)
                # Open balcony under a cantilevered media lounge. The return
                # walls close the top of each reveal in a low-angle pit view.
                for j in (-.5,0):
                    l.box(m,-2.16,y+pitch*j,6.97,.2,.19,3.28,SILVER)
                l.box(m,-1.15,y,5.22,3.68,pitch,.36,WHITE)
                self.panes(m,g,l,-2.82,y,6.0,pitch,1.03,-1,4)
                self.panes(m,g,l,-2.14,y,7.03,pitch,3.05,-1,5,.68)
                for j in (-1,1):
                    l.box(m,4.64,y+j*2.2,12.89,1.34,2.2,.58,0xb6bcbf)
                if i%2:
                    # Pale steel brackets carry the upper trackside cornice.
                    l.beam(m,(-2.31,y,5.34),(.36,y,3.91),.235,.17,ZINC)
                    l.beam(m,(-3.4,y,9.42),(-1.16,y,12.02),.23,.2,SILVER)
            l.box(m,11.74,0,8.54,20.5,span,7.72,0xb7bec1)
            l.box(m,-.46,0,7.61,3.3,span,4.15,0x283645)
            for y in (-span*.5+.07,span*.5-.07):
                l.box(m,-.26,y,7.23,3.77,.14,4.16,SILVER)
            l.box(m,-2.76,0,5.34,.24,span,.235,WHITE)
            # A deliberately irregular occupation of the hospitality rail.
            for i in range(44):
                if self.rng.random()<.35:
                    self.fan(fans,l,-2.48,self.rng.uniform(-span*.49,span*.49),5.45,.84)
            for i in range(11):
                y = (i-5)*pitch
                l.box(m,8.73,y,12.94,4.89,4.49,.54,0x63737b)
                l.box(m,8.73,y,13.25,4.43,4.05,.15,0x91aab4)
                for j in (-1,0,1):l.box(m,8.73,y+j*1.08,13.33,4.5,.076,.082,SILVER)
            for x in (15.31,19.53):
                l.box(m,x,0,12.82,2.77,span-.37,.16,0x35424b)
                for y in seq(-span*.5+.52,span*.5-.52,21):
                    l.box(m,x,y,12.934,2.82,.083,.068,0x84929b)
            l.box(m,-2.87,0,6.56,.087,span,.067,WHITE)
            l.box(m,-.64,0,8.77,6.37,span,.45,NIGHT)
            l.box(m,-3.53,0,9.31,.65,span,1.16,0xe3e4e0)
            l.box(m,-3.88,0,8.76,.13,span,.16,SCARLET)
            self.panes(m,g,l,-1.61,0,10.78,span,2.51,-1,48,.88,True)
            l.box(m,.04,0,10.88,3.18,span,2.75,NIGHT)
            for y in (-span*.5+.08,span*.5-.08):
                l.box(m,-.68,y,10.87,3.44,.16,2.72,ZINC)
            l.box(m,8.9,0,12.35,26.05,span,.51,0xcbd0d0)
            l.box(m,8.89,0,12.66,25.3,span-.41,.156,0x7b8589)
            l.box(m,-4.09,0,12.34,.25,span,.68,WHITE)
            for j in range(3):
                text,bg,fg = BRANDS[(2*block+j)%4]
                l.panel(m,-3.92,(j-1)*span/3,9.35,-1,span/3-.1,.99,text,bg,fg)
            # Paddock-facing delivery doors and media-room high strip.
            self.panes(m,g,l,22.07,0,9.65,span,2.13,1,43)
            for i in range(11):
                l.box(m,22.08,(i-5)*pitch,1.71,.23,6.72,4.35,ZINC)
            for ob in m,g,fans:ob.bake()

    def paddock_end(self):
        # Elliptical media lounge and the flank of the rear archive block.
        m,g,_ = self.batch('Pressehaus',True)
        l = self.frame(36.5,303.4)
        self.mark(l,0,0,24,33)
        l.box(m,.79,1,1.94,16.41,10.98,8.94,STONE)
        self.rotunda(m,g,l,0,0,9.3,15.85,4.18,2,3.96,NIGHT)
        l.tube(m,(0,0,12.14),(0,0,18.56),.107,ZINC)
        l.panel(m,-9.41,0,8.2,-1,8.4,1.05,'PRESSE',WHITE,INK,False)
        m.bake()
        g.bake()
        m,g,_ = self.batch('Rennleitung', True)
        # The control block at pit entry, narrow red corner stair drum,
        # bowed blue glazing, overhanging circular observation floor and cap.
        t = self.frame(34.7,.95)
        self.mark(t,0,4,24,42)
        # Brushed cladding and slit windows beneath the canted press room.
        t.box(m,-8.56,1.12,1.4,2.36,28.,6.71,NIGHT)
        self.panes(m,g,t,-9.8,1.,2.4,27.5,2.87,-1,15,dark=True)
        for y in seq(-12.84,14.88,8):
            t.box(m,-10.22,y,1.33,1.15,.53,7.16,STONE)
            t.box(m,-10.88,y,.7,.19,.82,2.21,SCARLET)
        t.box(m,-10.91,1.,4.19,2.95,28.51,.59,SILVER)
        for y in seq(-9,17.04,4):
            t.beam(m,(-11.93,y,4.15),(-10.31,y,2.12),.22,.2,ZINC)
        t.box(m,1.8,3.6,6.6,20,33.7,18.39,0xc6cac8)
        t.box(m,1.67,3.6,15.87,21.45,34.2,.65,WHITE)
        t.box(m,1,29.25,5.4,20.2,23.14,15.24,STONE)
        t.box(m,0,29.42,12.95,23.12,23.4,.38,WHITE)
        t.box(m,-10.22,26.9,2.15,2.95,26.1,8.59,0x818e94)
        t.box(m,-11.62,39.6,2.07,2.05,24.7,8.01,NIGHT)
        t.box(m,1.47,46.79,5.29,20.4,21,14.25,0xa7b0b4)
        self.mark(t,0,44,24,29)
        for i in range(3):
            h = 6.36+3.39*i
            t.box(m,-10.24,5.5,h,4.41,26.94,3.43,NIGHT)
            self.panes(m,g,t,-12.51,5.5,h,26.9,3.08,-1,14,.72)
            t.box(m,-11.17,5.5,h+1.59,4.61,27.43,.34,WHITE)
            self.panes(m,g,t,-9.17,34.66,h-1.72,25.76,2.06,-1,14,.28)
            t.box(m,-10.46,35.,h-.58,3.62,27.83,.25,ZINC)
        t.box(m,-3.,19.2,15.18,17.47,19.6,2.09,0x848b8e)
        t.box(m,-.3,14.79,16.77,18.95,8.98,1.66,ZINC)
        for i in range(11):
            t.box(m,-13.64,9.2+i*2.6,2.35,1.05,.37,6.42,SILVER)
        # Curved race control shoulder and black return fascia.
        a = Local(t(-4.42,-7.98,0),t.r)
        for i in range(3):
            h = 6.36+3.39*i
            self.panes(m,g,a,.19,0,h,15.12,3.01,1,8,.65)
            a.box(m,.41,0,h+1.62,.96,15.42,.32,WHITE)
            a.box(m,-.91,0,h,2.19,15.22,3.35,NIGHT)
        # Cylindrical landmark at the timing line, no real brand artwork.
        t.tube(m,(1,-12,-2.28),(1,-12,23.11),6.63,SCARLET,40)
        for h in [4.1,8.7,12.82,17.4,21.3]:
            t.tube(m,(1,-12,h),(1,-12,h+.19),6.81,0x832330,40)
        self.rotunda(m,g,t,1,-12,7.95,7.95,17.28,1,3.54,0xb4c1c4)
        t.tube(m,(1,-12,20.9),(1,-12,24.16),6.94,SCARLET,40)
        t.tube(m,(1,-12,24.14),(1,-12,24.48),7.03,WHITE,40)
        for sector in range(30):
            u,v = [(sector+j)*2*pi/30 for j in (0,1)]
            def q(a,h,r=6.664):
                return t(1+r*cos(a),-12+r*sin(a),h)
            if sector%3==0:
                m.beam(q(u,.2),q(u,17.1),.069,.093,0x802e2d)
            for h in [6.13,10.35,14.72]:
                g.face([q(u,h),q(v,h),q(v,h+1.41),q(u,h+1.41)],0x495975)
                m.beam(q(u,h),q(u,h+1.41),.107,.086,INK)
                m.beam(q(u,h-.03),q(v,h-.03),.19,.11,WHITE)
        t.tube(m,(1,-12,24.45),(1,-12,34.3),.127,ZINC)
        for x in [-1.17,0,1.17]:
            t.tube(m,(1+x,-12,24.17),(1+x,-12,28.8),.057,ZINC)
        # Faceted upright race-control core and broad signage on each side.
        t.box(m,3.76,1.42,20.42,11.97,11.13,11.91,0xbac1c2)
        t.box(m,3.76,1.42,25.71,12.64,11.96,2.58,WHITE)
        t.sign(m,3.76,-4.63,25.77,12.52,2.36,'VECTOR',WHITE,INK)
        t.panel(m,-2.648,1.42,25.77,-1,11.81,2.36,'VECTOR',WHITE,INK)
        for j in range(7):
            t.box(m,-2.35,-2.83+j*1.43,20.17,.31,.61,8.31,ZINC)
        for i in range(3):
            t.box(m,-9.31,14.+i*5,15.21,2.41,3.47,1.53,SILVER)
        t.panel(m,-13.55,5.6,14.93,-1,26.8,1.49,'EIFEL    MOTORSPORT',WHITE,NIGHT,False)
        m.bake()
        g.bake()

    def rotunda(self,m,g,l,x,y,a,b,base,levels,pitch,col):
        n = 40
        for i in range(levels):
            h = base+i*pitch
            for j in range(n):
                v = [2*pi*k/n for k in (j,j+1)]
                def row(z,r):
                    return [l(x+(a+r)*cos(t),y+(b+r)*sin(t),z) for t in v]
                def strip(ob,z,dz,r,dr,tint):
                    ob.face(row(z,r)+row(z+dz,dr)[::-1],tint)
                strip(m,h-.27,.38,.74,.74,WHITE)
                strip(m,h+.11,.43,.51,.51,col)
                strip(g,h+.54,pitch-.81,0,.47,self.rng.choice(PANES))
                m.beam(row(h+.54,.08)[0],row(h+pitch-.27,.55)[0],.123,.115,SILVER)
                strip(m,h+.54,0,.52,0,col)
                strip(m,h+pitch-.27,0,.46,.75,ZINC)
            if i==0:
                m.face([l(x+(a+.74)*cos(2*pi*j/n),y+(b+.74)*sin(2*pi*j/n),h-.27)
                        for j in reversed(range(n))],ZINC)
        h = base+levels*pitch-.27
        rim = [l(x+(a+.74)*cos(2*pi*j/n),y+(b+.74)*sin(2*pi*j/n),h) for j in range(n)]
        m.grid([rim,[p+Z*.48 for p in rim]],WHITE,loop=True)
        m.face([p+Z*.48 for p in rim],0x969ea1)

    def hotel(self):
        m,g,_ = self.batch('Hocheifel hotel',True)
        l = self.frame(-35.78,-136.65)
        # L plan. Slanted forward window bands on the lower floors, inset
        # balconies around a projecting central staircase and a stepped roof.
        self.mark(l,-15,0,31,123)
        self.mark(l,-34,-42.5,14,38.5)
        for x,y,w,d,h in [(-16,0,25.31,122.,21.7),(-34.5,-42.5,13.73,38.2,19.1),
                          (-17.3,-13,19.3,85,24),(-16.4,-9,10.4,42.8,26)]:
            l.box(m,x,y,h*.5-2.,w,d,h+4.,0xc8cece)
            l.box(m,x,y,h,w+.52,d+.44,.55,ZINC)
        for i in range(6):
            z = 3.55+i*3.18
            x = -1.2-(max(0,i-1)*.54)
            l.box(m,x-1.43,0,z,2.27,121.82,3.22,NIGHT)
            for y in [-30.5,30.5]:
                self.panes(m,g,l,x-.26,y,z,60.9,2.71,1,26,.51 if i<2 else 0)
            l.box(m,x-2.9,0,z+1.37,8.8,122.5,.44,WHITE)
            l.box(m,x+1.31,0,z-.86,.171,122.35,.92,0xb4c6cc)
            l.box(m,x+1.39,0,z-.39,.067,122.51,.096,NIGHT)
            for j in range(26):
                l.box(m,x+.16,(j-12.5)*4.69,z,2.42,.18,2.85,0xcfd5d7)
        for i in (-1,1):
            l.box(m,-1.45,i*60.74,10.8,4.31,1.94,22.33,WHITE)
            l.box(m,-2.,i*37,11.08,6.45,4.34,23.4,0x9aabae)
            self.panes(m,g,l,1.32,i*37,11.43,3.4,21.29,1,3)
            l.box(m,-8.05,i*37,22.95,15.95,4.63,.59,ZINC)
        l.box(m,-2.36,0,20.68,7.66,33.,4.41,WHITE)
        l.panel(m,1.62,0,20.77,1,31.95,3.89,'HOTEL    EIFEL',WHITE,0x245378,False)
        l.sign(m,-17.7,-61.46,18.4,17.6,3.31,'EIFEL',WHITE,0x245378)
        # Balcony slabs stop before the end wall and its signage.
        for i in (-1,1):
            a = Local(l(-16.58,i*61.29,0),-l.r*i)
            for j in range(4):
                self.panes(m,g,a,.04,0,4.39+j*3.33,20.36,2.15,1,7)
                a.box(m,.11,0,3.07+j*3.33,.26,21.4,.18,WHITE)
        l.box(m,-1.66,0,.83,3.81,121.55,3.75,ZINC)
        self.panes(m,g,l,.31,0,1.36,121.,2.29,1,49,dark=True)
        for j in range(16):
            l.box(m,.41,(j-7.5)*7.91,.66,.81,.56,3.79,WHITE)
        m.bake()
        g.bake()

    def gantries(self):
        m,g,_ = self.batch('Zeitnahme and skywalk',True)
        # The well-known M bridge crosses the straight 54 m after the timing
        # line. It links two buildings with no intermediate pit lane pier.
        l = self.frame(0,54.22)
        l.box(m,-1.8,0,9.61,53.66,7.38,4.37,NIGHT)
        for z,w,h,tint in ((7.27,7.61,.52,ZINC),(11.99,7.84,.43,SILVER)):
            l.box(m,-1.8,0,z,54.03,w,h,tint)
        for y in (-3.42,0.,3.42):
            l.box(m,-1.8,y,6.91,53.89,.33,.33,0x39434a)
        for x in seq(-26,22,14):
            l.box(m,x,0,6.87,.24,7.22,.21,ZINC)
        for side in (-1,1):
            p = Local(l(0,0,0),l.f*side)
            p.box(m,-1.8*side,-3.76,9.66,53.76,.19,4.65,0x111821)
            m.label('VECTOR',p(-1.1,-3.91,9.65),p.r*20.22,Z*2.81,WHITE,True)
            m.label('MOTORSPORT',p(16.5,-3.91,9.65),p.r*11.81,Z*1.42,SILVER,False)
            for j,tint in enumerate([0xb6e2dc,0x168d9e,0xed732c]):
                x = -20.7+2.77*j
                m.plane(p(x,-3.91,9.66),p.r*2.36,Z*3.14+p.r*1.38,tint)
            # Glazed enclosed corridor above the soffit on either bank.
            for x in (-24.61,23.46):
                m.plane(p(x,-3.9,9.62),p.r*1.4,Z*2.7,0x434e58)
                g.plane(p(x,-3.927,9.66),p.r*1.11,Z*2.22,0x546a7a)
        # Start signal frame with recessed unlit lenses, not a second logo
        # bridge. Strut behind the pit wall and the opposite safety fence.
        t = self.frame(0,0)
        for x in (-12.44,10.62):
            t.box(m,x,0,2.84,.38,.43,8.98,SILVER)
            t.box(m,x,0,.44,.67,.66,1.91,NIGHT)
        for z in (6.35,7.39):
            t.box(m,-.91,0,z,23.54,.38,.159,ZINC)
        for i in range(22):
            t.beam(m,(-12.42+i*1.05,0,6.35+i%2),(-11.37+i*1.05,0,7.35-i%2),.091,.12,SILVER)
        t.box(m,0,-.24,6.82,5.64,.56,1.5,INK)
        for x in seq(-1.82,1.82,4):
            t.box(m,x,-.58,6.81,.71,.11,1.39,0x34383a)
            for z in (6.48,7.15):
                t.tube(m,(x,-.63,z),(x,-.86,z),.248,0x1b1b1d,10)
                t.tube(m,(x,-.86,z),(x,-.871,z),.186,0x612827,10)
        # Unlit black side screens.
        for x in (-6.82,6.82):
            t.box(m,x,0,6.36,3.52,.88,1.87,NIGHT)
            t.box(m,x,-.45,6.36,3.18,.051,1.51,0x111416)
        m.bake()
        g.bake()

    def bank(self, m, fans, l, length, rows, step, stride, base, seats, fill):
        """Raked risers with continuous tread, aisle breaks and bench backs."""
        rng = self.rng
        h0 = base
        depth = rows*stride
        half = length*.5
        count = max(1,round(length/10.7))
        bay = length/count
        # The underside goes to grade even on the hillside at the hairpin.
        l.box(m,-depth*.5,0,h0-4.01,depth,length,8.,0x777d7d)
        l.box(m,-depth+.16,0,h0+step*rows*.5,.34,length,step*rows+.63,ZINC)
        for side in (-1,1):
            y = side*half
            m.face([l(0,y,h0-.08),l(-depth,y,h0-.08),l(-depth,y,h0+rows*step)],
                   0x797d7a,hint=l.f*side)
        groups = [rng.uniform(.69,1.16)*fill for _ in range(count)]
        for i in range(rows):
            x,z = -i*stride,h0+step*i
            m.plane(l(x-stride*.5,0,z),l.r*stride,l.f*length,0xabadab)
            m.plane(l(x,0,z-step*.5),l.f*length,Z*step,0x777e82)
            for j in range(count):
                y = (j+.5-count*.5)*bay
                w = bay-1.01
                tint = seats[(j//2+i//6)%len(seats)]
                m.plane(l(x-stride*.77,y,z+.39),l.f*w,Z*.405,tint)
                m.plane(l(x-stride*.52,y,z+.244),l.r*(stride*.51),l.f*w,tone(tint,1.065))
                if i%3==1:
                    m.plane(l(x+.021,y-.5*bay+.5,z-.046),l.f*.93,Z*.074,OCHRE)
                # Local groups of vacant seats keep shoulder terraces lighter.
                for k in range(max(1,int(w/.64))):
                    if rng.random()>groups[j]:continue
                    self.fan(fans,l,x-stride*.37,y-w*.5+.37+k*.64+rng.uniform(-.05,.05),
                             z-.044,rng.uniform(.72,1.02))
        for h in (.39,.91):
            l.box(m,.02,0,h0+h,.074,length,.071,SILVER)
        for y in seq(-half+.15,half-.15,max(2,round(length/3.42))):
            m.plane(l(.052,y,h0+.485),l.f*.083,Z*.99,SILVER)
        l.box(m,.05,0,h0-.37,.18,length,.68,0x4b535a)

    def roof(self,m,g,l,length,depth,z,arena=False):
        half = length*.5
        color = 0xcad0d5 if arena else 0x596370
        heel,lip = -depth-1.38, 1.75 if arena else 2.42
        lift = 1.43 if arena else 1.12
        l.beam(m,(heel,0,z),(lip,0,z+lift),length,.49,color)
        l.beam(m,(heel,0,z-.34),(lip,0,z+lift-.34),length,.134,0x969fa3)
        # Cantilevered steel trusses with repeating diagonal webs.
        for y in seq(-half+.55,half-.56,max(2,round(length/13.2))):
            l.box(m,heel+.26,y,z*.5-1,.47,.49,z+2.2,ZINC)
            l.beam(m,(heel+.26,y,z*.52),(heel+6.07,y,z-.69),.37,.29,SILVER)
            l.beam(m,(heel,y,z-1.56),(lip,y,z+lift-.93),.24,.216,NIGHT)
            for j in range(10):
                def end(i):
                    t = i*.10
                    return (heel+(lip-heel)*t,y,z+lift*t-(1.55-.62*t if i%2 else .38))
                l.beam(m,end(j),end(j+1),.122,.131,SILVER)
        l.box(m,lip+.093,0,z+lift-.54,.258,length,1.74,NIGHT if not arena else 0x525f6e)
        l.box(m,lip+.19,0,z+lift+.35,.195,length,.12,WHITE)
        l.box(m,lip+.19,0,z+lift-1.39,.194,length,.094,WHITE)
        if not arena:
            # The suites extend above and behind the pale public seats.
            l.box(m,-depth+1.3,0,z-2.4,4.88,length,4.22,NIGHT)
            self.panes(m,g,l,-depth+3.81,0,z-2.52,length,2.67,1,round(length/2.3),.44)
            l.box(m,-depth+3.93,0,z-4,.91,length,.39,WHITE)
            for j in (-1,1):
                p = l(lip+.255,j*length*.238,z+lift-.46)
                m.label('EIFEL    01',p,l.f*12.42,Z*.962,WHITE,True)
                m.plane(p-l.f*7.42,l.f*1.09+Z*.17,Z*1.16,0x269d9c)
        else:
            m.label('EISEN',l(lip+.26,0,z+lift-.46),l.f*14.32,Z*1.02,WHITE,False)

    def home_stand(self):
        # OSM 32895415. The grandstand widens behind the skywalk, its long
        # continuous canopy stays level while the apron drops towards T1.
        roof = self.base(ALIGN(-22,36))+19.4
        for i,(lo,hi,x,rows,d) in enumerate([(-5,126,-27.86,16,16.8),
                (126,234,-24.34,20,20.5),(234,342,-23.44,20,20.5),(342,453,-22.47,20,21.3)]):
            m,g,fans = self.batch('Haupttribuene '+str(i+1),True,True)
            l = self.frame(x,(lo+hi)*.5)
            self.mark(l,-d*.5,0,d+1.,hi-lo)
            for j in range(3):
                length = (hi-lo)/3.
                k = self.frame(x,lo+length*(j+.5))
                self.bank(m,fans,k,length-.05,rows,.392,.777,2.36,
                          [0xc9cfd3,0xd6d9d8,0x9bafb7,0x58758b],.583)
                k.box(m,-1.32,0,.15,2.8,length,2.73,0xa3a7a9)
                k.box(m,.13,0,1.46,.19,length,.31,WHITE)
                k.panel(m,.16,0,1.04,1,length*.894,.73,*BRANDS[(j+i)%4])
                for y in seq(-length*.5+.68,length*.5-.68,4):
                    k.box(m,-.67,y,1.38,1.41,.47,3.05,0xb5b8b5)
                # Emergency stair doors set into the aisle at mid-height.
                for y in (-.25*length,.25*length):
                    k.box(m,-6.92,y,6.64,1.4,2.33,2.43,NIGHT)
                    k.box(m,-6.72,y,7.92,2.,2.41,.24,OCHRE)
                    k.box(m,-6.13,y,6.38,.11,2.09,1.85,INK)
            self.roof(m,g,l,hi-lo,d,roof-l.o.z)
            # Dark clerestory between the rear of the bank and lounge floor.
            z = roof-l.o.z-4.31
            h = z-rows*.392-2.36
            x = -d+3.89
            if h>0:
                l.box(m,x-.84,0,z-h*.5,1.57,hi-lo,h+.46,NIGHT)
                for j in range(10):
                    y = ((j+.5)/10-.5)*(hi-lo)
                    self.panes(m,g,l,x,y,z-h*.5,(hi-lo)*.093,h*.81,1,6,dark=True)
                    l.box(m,x+.23,y-(hi-lo)*.049,z-h*.5,.51,.58,h+.42,ZINC)
                l.box(m,x+.28,0,z-h+.07,.66,hi-lo,.29,SILVER)
                l.box(m,x+.41,0,z-.08,.42,hi-lo,.22,WHITE)
            # Concrete concourse behind the upper tier.
            l.box(m,-d+1.65,0,(roof-l.o.z)*.44-2.04,4.24,hi-lo,(roof-l.o.z)*.88+4,
                  0x878d92)
            for ob in m,g,fans:ob.bake()

    def arena(self):
        # T4 pitched roof followed by T4a fan stand and radial cable canopy.
        for n in range(2):
            m,_,fans = self.batch('Arena tribuene '+str(n+1),crowd=True)
            span = 92.84
            l = self.frame(-21.13,509.3+(n+.5)*span)
            self.mark(l,-13.76,0,29.,span)
            for j in (-1,1):
                k = self.frame(-21.13,509.3+(n+.5)*span+j*span*.25)
                self.bank(m,fans,k,span*.5-.11,30,.404,.82,2.75,
                          [0x50789e,0x306394,0x224f78,0x2f5a77],.54)
            self.roof(m,None,l,span,26.83,21.+n*.72,True)
            m.bake()
            fans.bake()
        m,_,fans = self.batch('Arena radial canopy',crowd=True)
        l = Local(Vector((-576.8,-561.4,self.base((-578.,-537.)))),(0,1,0))
        self.mark(l,0,17.2,75.,34.2)
        def polar(a,r,h=0):
            return l(r*cos(a),r*sin(a),h)
        # Each wedge shares the exact same edge with its neighbours.
        count = 22
        for k in range(count):
            a,b = [(13.+154.*j/count)*pi/180 for j in (k,k+1)]
            for j in range(28):
                r = 37.46-j*.84
                h = 2.16+.431*j
                v = [polar(u,r,h) for u in (a,b)]
                w = [polar(u,r-.84,h) for u in (a,b)]
                m.face(v+w[::-1],0x9ca3ab,hint=Z)
                m.face([v[0]-Z*.431,v[1]-Z*.431,v[1],v[0]],
                       0x3a6584 if k%6 else STONE,hint=v[0]-l.o)
                if k%6:
                    m.face([w[0]+Z*.13,w[1]+Z*.13,w[1]+Z*.59,w[0]+Z*.59],
                           0x285c8c,hint=w[0]-l.o)
                    for u in seq(.18,.82,max(1,int(r*(b-a)/.73)-1)):
                        if self.rng.random()>.53:continue
                        p = polar(a+(b-a)*u,r-.37,h)
                        self.fan(fans,Local(p,(-sin(a),cos(a),0)),0,0,0,.87)
            for r,h in ((13.94,14.22),(37.46,2.16)):
                m.face([polar(a,r,-8),polar(b,r,-8),polar(b,r,h),polar(a,r,h)],ZINC,
                       hint=polar(a,r)-l.o if r>20 else l.o-polar(a,r))
            for i,(r0,h0,r1,h1) in enumerate([(7.,24.6,22.,22.81),(22.,22.81,40.5,21.1)]):
                top = [polar(a,r0,h0),polar(b,r0,h0),polar(b,r1,h1),polar(a,r1,h1)]
                m.face(top,WHITE,hint=Z)
                m.face([p-Z*.25 for p in top],0xb9c2c8,hint=-Z)
                m.beam(top[0]-Z*.28,top[3]-Z*.28,.14,.25,ZINC)
            m.face([polar(a,7.,23.44),polar(b,7.,23.44),polar(b,7.,24.61),polar(a,7.,24.61)],
                   NIGHT,hint=l.o-polar(a,7.))
            m.face([polar(a,40.5,20.15),polar(b,40.5,20.15),polar(b,40.5,21.13),polar(a,40.5,21.13)],
                   ZINC,hint=polar(a,40.5)-l.o)
            if k%3==0:
                m.beam(polar(a,10.8,-6),polar(a,10.8,24.15),.54,.66,SILVER)
                m.beam(polar(a,10.8,16.12),polar(a,27.,21.86),.29,.26,ZINC)
        for a in (13*pi/180,167*pi/180):
            m.face([polar(a,13.94,-6),polar(a,37.46,-6),polar(a,37.46,2.16),polar(a,13.94,14.22)],
                   STONE,hint=l.r if a<pi/2 else -l.r)
        m.bake()
        fans.bake()

    def public_side(self):
        # The ring centre behind the main stand is split into construction
        # joints and batched by building, independent of the GP centreline.
        for i,(x,y,w,d,h) in enumerate([(-81.,63.1,73.9,137.1,17.8),
                         (-73.2,168.2,56.9,66.6,14.42),(-82.7,241.2,73.6,78.7,15.2),
                         (-67.4,337.74,41.61,112.72,13.26)]):
            m,g,_ = self.batch('Boulevard '+str(i+1),True)
            l = self.frame(x,y)
            self.mark(l,0,0,w,d)
            l.box(m,0,0,h*.5-4.,w,d,h+8.,0x727b7d if i else WHITE)
            l.box(m,0,0,h+.13,w+1.22,d+.91,.54,0x9ca6aa if not i else 0x4c535b)
            l.box(m,0,0,h+.54,w-.47,d-1.09,.38,0xc8d0d1 if not i else 0x434950)
            for side in (-1,1):
                a = Local(l(0,.5*d*side),-side*l.r)
                self.panes(m,g,a,.07,0,h-3.71,w-.6,5.34,1,round(w/2.7),.17,True)
                for j in seq(-w*.5+.83,w*.5-.83,9):
                    a.box(m,.44,j,h*.5-1.52,.66,.49,h+3.,SILVER)
                a.box(m,.41,0,h-6.51,1.37,w,.25,ZINC)
            # Long roof vents and strips of daylight glazing.
            for j in range(4):
                x1 = (j-1.5)*w*.18
                l.box(m,x1,0,h+.97,w*.117,d*.82,.63,0xa9b1b2 if i==0 else 0x616974)
                for k in range(4):
                    l.box(m,x1,(k-1.5)*d*.184,h+1.362,w*.079,d*.173,.16,
                          0x7d8f99 if i==0 else 0xbfc7c7)
            for j in range(-3,4):
                l.box(m,-w*.416,j*d*.112,h+1.24,4.86,4.14,1.15,0xb7c1c4)
                l.box(m,-w*.416,j*d*.112,h+1.85,4.41,3.98,.23,0x727e83)
            self.panes(m,g,l,-w*.5-.09,0,h-6.,d-2.,7.,-1,max(10,round(d/3.)))
            if i==0:
                a = Local(l(0,-d*.5),l.r)
                a.panel(m,.93,0,h-2.55,1,43,3.91,'MOTOR    FORUM',INK,WHITE,False)
                for j in range(6):
                    l.box(m,w*.41,j*17.6-44.,h+1.77,4.08,8.,2.03,0x869295)
            m.bake()
            g.bake()
        # Congress hotel at the T4 entrance, with a silver cylindrical atrium.
        p = (-379.7,-501.2)
        l = Local((*p,self.base(p)),ALIGN.f)
        self.mark(l,0,0,42.,89.)
        m,g,_ = self.batch('Kongresshotel',True)
        l.box(m,-6.,-7.,7.48,27.,73.,30.,0xb2b2ab)
        l.box(m,-6.,-7.,22.53,28.,75.,.53,NIGHT)
        l.box(m,-8.,-4.,23.04,21.3,59.6,.59,ZINC)
        for j in range(6):
            z = 4.6+j*3.13
            self.panes(m,g,l,7.61,-7.,z,71.65,2.22,1,26)
            l.box(m,7.92,-7.,z+1.37,1.16,73.,.28,WHITE)
            for side in (-1,1):
                a = Local(l(-6.,-7.+side*36.55),l.r*(-side))
                self.panes(m,g,a,.06,0,z,25.61,2.22,1,10)
        for y in seq(-42.91,28.91,13):
            l.box(m,7.91,y,9.31,1.45,.5,26.,WHITE)
        l.box(m,-1.53,26.,7.16,27.63,24.93,21.2,SILVER)
        l.box(m,-1.53,26.,17.8,28.39,25.61,.52,WHITE)
        l.box(m,8.42,22.,3.14,11.7,18.,21.7,0x888f95)
        self.rotunda(m,g,l,8.42,22.,12.31,12.31,13.87,3,3.42,NIGHT)
        l.panel(m,8.83,-7.06,22.7,1,31.,2.68,'MOTOR    CLUB',NIGHT,WHITE,False)
        m.bake()
        g.bake()

    def old_paddock(self):
        # Pitched workshop roofs beside the last turn: the historic paddock
        # has its own scale and rhythm, unlike a second modern pit building.
        m,g,_ = self.batch('Historisches Fahrerlager',True)
        for i,(x,y,angle,span,bays,depth) in enumerate([
                (-46.9,-250.92,0,63.,13,17.8),(-56.14,-211.24,1,38.1,8,7.8),
                (-58.71,-287.15,-1,42.41,9,7.6),(-96.3,-251.42,2,81.,16,31.3),
                (-69.38,-241.,0,38.,8,10.78)]):
            h = self.base(ALIGN(x,y))
            direction = {0:ALIGN.f,1:ALIGN.r,2:-ALIGN.f,-1:-ALIGN.r}[angle]
            l = Local(ALIGN(x,y,h),direction)
            self.mark(l,0,0,depth,span)
            l.box(m,0,0,.21,depth,span,6.37,0xe7e3d5)
            for side in (-1,1):
                l.beam(m,(0,0,4.54),(side*(depth*.5+.49),0,3.6),span+.74,.32,0x525557)
                hh = side*span*.5
                m.face([l(-depth*.5,hh,3.26),l(depth*.5,hh,3.26),l(0,hh,4.61)],
                       0xdddacc,hint=l.f*side)
            for j in range(bays):
                z = (j+.5-bays*.5)*span/bays
                u = depth*.5
                l.box(m,u+.06,z,1.04,.19,span/bays-.53,3.81,0x54625f)
                l.box(m,u+.18,z,1.04,.082,.69,3.84,0x374e4c)
                self.panes(m,g,l,u+.25,z,2.32,span/bays-.94,.62,1,3)
                l.box(m,u+.219,z,3.13,.24,span/bays-.32,.38,WHITE)
                _number(m,l,u+.358,z,3.13,1,(j+1+i*11)%100,.275,INK)
        m.bake()
        g.bake()
        m,g,_ = self.batch('Medical and engineering',True)
        l = self.frame(60.62,334.7)
        self.mark(l,0,0,19.81,20.3)
        l.box(m,0,0,1.4,19.66,19.85,9.88,0xd6d2c8)
        l.box(m,0,0,6.44,20.23,20.7,.41,SILVER)
        a = Local(l(0,10.02,0),-l.r)
        for j in (-1,1):
            self.panes(m,g,l,j*9.88,0,4.7,19.,1.76,j,8)
            for z in (1.8,4.7):self.panes(m,g,a,.02,j*5.71,z,7.5,1.73,1,4)
        a.box(m,.26,0,2.37,.58,3.91,6.05,WHITE)
        a.box(m,.67,0,4.04,.23,.62,2.36,0x247648)
        a.box(m,.67,0,4.04,.23,2.36,.62,0x247648)
        l.box(m,0,12.08,3.34,13.67,5.34,.46,WHITE)
        for x in (-6,6):
            l.box(m,x,14.36,1.4,.31,.33,4.01,ZINC)
        m.bake()
        g.bake()

    def crossing(self):
        # B258 runs beneath two separate decks. The carriageway, road mesh
        # and trackside barriers belong to the terrain pass. Build only
        # fascia and abutments outside the track edge, at racing elevation.
        m,_,_ = self.batch('Eifel crossing')
        for station in (1469,3322):
            c = self.c
            l = Local((*c.p[station],float(c.e[station])),c.p[station+1]-c.p[station-1])
            for side in (-1,1):
                where = np.arange(station-21,station+22)
                edge = (c.left if side<0 else c.right)[where]
                fence = c.p[where]+c.r[where]*(side*edge[:,None])
                span = ((fence-c.p[station])@c.r[station])*side
                x = (float(np.max(span))+1.54)*side
                l.box(m,x,0,-1.77,1.01,37.8,1.93,0xa5aaa8)
                l.box(m,x,0,-.76,1.57,37.89,.37,SILVER)
                for j in (-1,1):
                    l.box(m,x,j*17.46,-5.66,1.27,2.89,9.83,0x999d99)
                    l.box(m,x,j*16.41,-5.68,1.49,.41,9.84,0x626669)
                for j in range(14):
                    l.box(m,x,j*2.81-18.25,.35,.13,.136,1.87,ZINC)
                for h in (.32,.86,1.21):
                    l.box(m,x,0,h,.124,37.4,.072,ZINC)
                l.panel(m,x-side*.13,0,.54,-side,30.4,1.17,*BRANDS[0 if station==1469 else 2])
        m.bake()

    def terraces(self):
        # Front boundaries, in survey XY. The open hillside seats are shallower
        # than the covered straight. Short stepped sections follow terrain.
        plans = [
            ('T5a',18, [(-645,-669),(-671,-747),(-674,-773)]),
            ('T5b north',13,[(-673,-780),(-669,-796),(-646,-830),(-574,-880),(-537,-905)]),
            ('T5b curve',14,[(-537,-906),(-530,-925),(-533,-947),(-559,-990),(-577,-1006)]),
            ('T5b south',13,[(-578,-1007),(-650,-1037),(-722,-1066)]),
            ('T6 upper',11,[(-751,-1078),(-816,-1143)]),
            ('T6 lower',12,[(-816,-1143),(-883,-1210)]),
            ('T7',14,[(-892,-1226),(-905,-1241),(-940,-1294),(-976,-1350)]),
            ('T8 south',9,[(-1040,-1419),(-1082,-1391),(-1116,-1352)]),
            ('T8 curve',10,[(-1116,-1352),(-1137,-1305),(-1138,-1254),(-1131,-1229),(-1117,-1207)]),
            ('T8 north',10,[(-1117,-1207),(-1034,-1147)]),
            ('T9',16,[(-1018,-1138),(-929,-1074)]),
            ('T10a south',17,[(-880,-1003),(-875,-923)]),
            ('T10a north',17,[(-877,-905),(-866,-786)]),
            ('T10b',10,[(-845,-768),(-826,-748),(-799,-703),(-769,-626)])]
        for i,(name,rows,points) in enumerate(plans):
            m,_,fans = self.batch('Terrasse '+name,crowd=True)
            for a,b in zip(points,points[1:]):
                p,q = np.array(a),np.array(b)
                d = q-p
                length = np.linalg.norm(d)
                n = ceil(length/43.)
                for j in range(n):
                    o = p+d*(j+.5)/n
                    l = Local((*o,self.base(o)),d)
                    # The mapped edge can be digitised clockwise or counterclockwise.
                    idx = np.argmin(np.linalg.norm(self.c.p-o,axis=1))
                    if np.dot(l.r[:2],self.c.p[idx]-o)<0:
                        l = Local(l.o,-d)
                    back = self.base(l(-rows*.78,0))-l.o.z
                    stride = .771
                    step = min(.474,max(.312,(back+.61)/rows))
                    bottom = max(1.61,back+.28-rows*step)
                    self.mark(l,-rows*.39,0,rows*.84,length/n)
                    self.bank(m,fans,l,length/n-.13,rows,step,stride,bottom,
                              [0x747f85,0x738ea4,0x888482,0x496a84],.32 if i<6 else .28)
            m.bake()
            fans.bake()


def _number(m,l,x,y,z,side,num,h,col):
    """Two digits printed on the fascia. One quad per illuminated bar."""
    for j,d in enumerate(divmod(num,10)):
        bits = (63,6,91,79,102,109,125,7,127,111)[d]
        for k,(u,v) in enumerate(((0,2),(1,1),(1,-1),(0,-2),(-1,-1),(-1,1),(0,0))):
            if bits>>k&1:
                p = l(x,y+side*((j-.5)*.73+u*.235)*h,z+v*.225*h)
                m.plane(p,l.f*side*h*(.10 if u else .52),Z*h*(.39 if u else .097),col)


def paddock(c):
    """Build the pit complex, public terraces and bridges, once on NG."""
    site = Site(c)
    site.garage()
    site.paddock_end()
    site.hotel()
    site.gantries()
    site.home_stand()
    site.arena()
    site.terraces()
    site.public_side()
    site.old_paddock()
    site.crossing()


def lamps(c, nn):
    """One physical lighting installation for all three routes.

    The main stand and 33 service boxes are working areas. On the long
    wooded loop only the T13 area, villages, fan compounds and road crossings
    have local task lights. Geometry is also the source for afterdark.py.
    """
    site = Site(c)

    def row(course, stations, label, side, height, twin=False, setback=1.38):
        # Never pair a head from the next pole. A LampGlass bank consists of
        # exactly 2 or 3 consecutive six-sided diffuser boxes (24 vertices).
        shaft = c.part('Lighting poles '+label,'World','Night running')
        suffix = ' lenses' if twin else ' banks'
        glass = c.part('Eifel '+label+suffix,'LampGlass','Night running')
        for s in stations:
            i = s%course.n
            wall = course.left[i] if side<0 else course.right[i]
            off = side*(wall+setback)
            p = course.p[i]+course.r[i]*off
            ground = float(course.e[i]-course.bank[i]*off)
            if setback>3.:
                # A village or campsite pole is planted on its own terrain,
                # not the higher roadway of a bridge above the settlement.
                ground = site.base(p)
            l = Local((*p,ground),course.t[i])
            site.mark(l,0,0,1.3,1.3)
            radius = .092 if twin else .128
            l.box(shaft,0,0,-.76,.57,.57,2.56,STONE)
            shaft.cyl(l(0,0,-.73),l(0,0,height+.11),radius*1.34,ZINC,8,r2=radius*.69)
            l.box(shaft,0,0,1.03,radius*2.68,.26,.52,0x686f78)
            l.box(shaft,-side*.158,0,1.2,.025,.179,.078,OCHRE)
            l.beam(shaft,(0,0,height-1.63),(-side*1.91,0,height),.077,.085,SILVER)
            l.beam(shaft,(0,0,height),(-side*(3.02 if twin else 3.75),0,height),.141,.15,ZINC)
            for j in range(2 if twin else 3):
                x = -side*(1.41+.889*j if twin else 1.61+.809*j)
                l.box(shaft,x,0,height-.108,.81 if twin else .766,1.,.228,0x43505d)
                l.box(glass,x,0,height-.237,.785 if twin else .673,.904 if twin else .84,.036,
                      0xf0e5d4 if twin else 0xe9eff4)
        shaft.bake()
        glass.bake()

    # Pit approach, grid and pit-out. Use the outside fence throughout.
    for i,stations in enumerate([(-194,-157,-121,-84),(-47,-12,23),(76,107,138,169),
                                 (200,231,262,293),(324,355,386,417),(453,491)]):
        row(c,stations,'Grid '+str(i+1),-1,13.26)
    # Corner-worker access lamps, each outside the safety line.
    row(c,[807,864],'Arena',-1,10.78,True)
    row(c,[1451,1490],'East crossing',-1,9.46,True)
    row(c,[3296,3344],'West crossing',1,9.37,True)
    row(c,[4782,4822],'Final bend',-1,9.64,True)
    # Short sightlines and warm, smaller sets at towns, service roads and
    # spectator facilities. No ring of floodlights around the Nordschleife.
    for station,side,offset,h,tag in [
            ([-93,-8],-1,1.75,9.28,'T13 west'),
            ([27,57,160,209],-1,1.77,10.26,'T13 east'),
            ([1970,2023],-1,7.6,7.38,'Quiddelbach'),
            ([7003,7064],-1,6.5,7.88,'Adenauer Forst'),
            ([7953,8004],-1,9.7,8.63,'Breidscheid west'),
            ([8071,8113],1,8.1,8.23,'Breidscheid east'),
            ([14245,14317,14381],-1,9.73,7.84,'Bruennchen'),
            ([15245,15294],-1,10.2,7.6,'Pflanzgarten'),
            ([16567],-1,14.61,7.94,'Schwalbenschwanz'),
            ([18802,18871],1,4.52,8.52,'Doettinger crossroad'),
            ([19248,19294,19337],1,5.16,8.21,'Tourist entrance')]:
        row(nn,station,tag,side,h,True,offset)

    for block in range(3):
        strips = c.part('Workbench strips Boxengasse '+str(block+1),'Light','Pit lane')
        apron = c.part('Balcony lighting Boxengasse '+str(block+1),'Light','Pit lane')
        pitch = 7.45
        l = site.frame(23.1,58.6+(block+.5)*11*pitch)
        for i in range(11):
            y = (i-5)*pitch
            l.box(apron,-2.33,y,4.946,.171,7.32,.064,0xffedcb)
            for j,x in enumerate((.38,1.98,3.61)):
                l.box(strips,x,y,3.628 if j==1 else 3.891,.211,4.13,.04,0xdeecf1)
        strips.bake()
        apron.bake()
