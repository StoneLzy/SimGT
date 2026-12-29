"""Author six bolt-on extensions for each licensed car in its own axle space.

Run .work/py SourceArt/Blender/roadkits.py after the SGM3 body exports,
then reflections.py. The original panels are sampled, never rescaled or
replaced. Blender +Y is the driving direction and +Z is up. Configurations
are indexed by immutable model key, not by a manufacturer's display name.
"""
import sys
from typing import NamedTuple
import numpy as np
from scipy.ndimage import gaussian_filter1d, median_filter
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from geometry import Part,ROOT,reset,save,bpy
from circuitlight import chunks
from wheelhouses import dimensions


class Fit(NamedTuple):
    cut:str            # air dam design
    roll:int           # millimetres of front setback at the centre
    toe:int            # nominal projection beyond the factory lip
    drop:int           # target drop below the original side sill
    kick:int           # upsweep near the rear wheel
    throat:int         # diffuser half width in mm
    fences:int         # maximum number of strakes
    pipes:tuple=()     # transverse centre, keep-out half-width, bottom (mm)


def twin(x,r,h):
    return ((-x,r,h),(x,r,h))


# Marked on the actual rear elevation, including tips sharing a larger
# material with brightwork. Single exits deliberately stay asymmetric.
# Never infer tip positions only from cylinder count or engine layout.
design={
    'FD':Fit('arc',13,67,49,25,464,5,((529,136,175),)),
    'Civic':Fit('fold',21,58,38,43,346,4,((366,89,175),)),
    'R34':Fit('box',36,78,36,28,539,6,((-388,130,294),)),
    'Ferrari':Fit('wing',42,74,47,52,663,8,((0,191,308),)),
    'Turbo':Fit('arc',6,58,36,28,405,4,((-569,88,186),)),
    'R35':Fit('fold',37,87,38,53,540,6,twin(659,156,289)),
    'Trueno':Fit('box',19,60,47,31,344,3,((-456,92,153),)),
    'Roadster':Fit('arc',11,51,42,17,312,3,((-496,94,192),)),
    'NSX':Fit('wing',26,62,25,34,422,5,twin(525,108,195)),
    'E36':Fit('split',33,64,43,22,428,4,((-524,92,202),)),
    'Kenmeri':Fit('classic',4,54,36,14,317,2,((-477,91,174),)),
    'Stingray':Fit('fold',39,81,54,64,643,7,((0,259,195),)),
    'Cooper':Fit('classic',8,42,28,11,248,2,((0,43,170),)),
    'Corolla':Fit('box',14,46,66,26,282,2,((-548,75,256),)),
    'Quattro':Fit('rally',32,66,58,33,380,4,((-412,105,216),)),
    'Elise':Fit('wing',41,68,61,46,470,6,((0,128,341),)),
    'FordGT':Fit('wing',27,76,29,47,592,7,((0,145,412),)),
    'LeMans':Fit('tunnel',59,94,19,38,681,8),
    'Fit':Fit('arc',19,47,46,31,358,3,((-480,84,224),)),
    'Golf':Fit('box',18,60,72,24,307,3,((-440,79,283),)),
    'Uno':Fit('rally',16,45,69,20,268,3,((-459,71,223),)),
    'Swift':Fit('split',24,52,63,42,356,4,((-519,94,208),)),
    'Abarth':Fit('arc',17,59,49,33,352,4,twin(461,89,180)),
    'City':Fit('arc',7,40,47,13,371,3),
    'Hako':Fit('classic',3,48,32,16,298,2,twin(466,95,116)),
    'MR2':Fit('box',28,61,41,26,373,4,twin(481,90,201)),
    'Mustang':Fit('classic',12,67,49,18,486,4,twin(616,101,294)),
    'R8':Fit('fold',26,84,38,51,543,6,twin(662,123,247)),
    'SVJ':Fit('wing',49,83,27,64,654,8,((0,240,258),)),
    'E30':Fit('box',26,58,31,25,354,4,((-436,117,198),)),
    'LMP':Fit('tunnel',67,103,21,41,646,7),
    'GT1':Fit('tunnel',54,83,23,37,577,6,((0,136,362),)),
    'LMS':Fit('tunnel',51,97,30,45,641,8),
    'Hybrid':Fit('tunnel',74,103,31,47,725,9),
    'EcoGT':Fit('wing',42,93,22,58,685,8,((0,169,481),)),
    'Carrera':Fit('arc',14,73,61,41,435,5,twin(491,86,305)),
    'Savanna':Fit('box',17,67,55,28,434,5,twin(522,87,251)),
    'Bug':Fit('classic',2,38,37,8,216,2,twin(171,62,211)),
    'Yaris':Fit('split',31,52,55,32,367,4,((463,82,213),)),
    'Supra':Fit('arc',15,71,42,31,466,5,((-552,71,236),)),
    'Altezza':Fit('fold',29,63,38,35,388,4,((486,89,220),)),
    'AMGGT':Fit('split',38,84,44,49,617,7,((0,187,228),)),
    'LC500':Fit('wing',35,64,22,48,405,5,twin(517,82,128)),
    'GRYaris':Fit('fold',24,73,43,51,441,5,twin(527,82,196)),
    'MustangGT3':Fit('tunnel',64,92,23,48,673,7),
    'M4GT3':Fit('wing',37,104,27,43,623,8),
    'MaseratiGT3':Fit('tunnel',76,85,28,61,607,6,twin(428,94,390)),
    'AMGGT3':Fit('wing',42,88,25,36,703,9),
    'SupraGT300':Fit('tunnel',62,79,18,49,652,6),
    'CorvetteGT3':Fit('wing',51,83,21,46,663,7,twin(203,107,302)),
    'FerrariGT3':Fit('tunnel',34,89,23,54,601,8,twin(259,97,513)),
    'GT3RS':Fit('arc',45,78,22,42,677,7,((0,155,232),)),
    'SLS':Fit('arc',29,84,33,47,636,5,twin(541,132,275)),
    'Evo3':Fit('arc',14,57,31,31,347,4,((475,119,162),)),
    'Evo9':Fit('arc',22,67,39,46,439,5,((496,122,206),)),
    'EvoX':Fit('arc',28,78,40,48,489,6,twin(537,122,189)),
    'Evo9Wide':Fit('arc',18,62,23,32,489,6,twin(763,138,120)),
    'GRSupra':Fit('arc',26,72,35,41,404,6,twin(522,85,197)),
    'AMGGT16':Fit('arc',32,79,34,41,620,6,twin(564,137,275)),
    'M3Comp':Fit('split',35,92,24,50,542,6,twin(344,154,222)),
    'Mazda787B':Fit('tunnel',47,72,14,28,598,6),
    'Ferrari499P':Fit('wing',61,78,14,31,679,7),
    'Porsche963':Fit('tunnel',44,81,13,33,681,7),
    'Z432':Fit('classic',7,53,33,15,314,2,((-503,78,255),)),
    'Z240':Fit('classic',6,57,28,20,322,3,((-553,89,135),)),
    'AZ1':Fit('arc',16,48,26,22,319,3,((-300,120,223),)),
    'Prius':Fit('fold',21,53,27,28,468,4,((573,110,162),)),
}


def survey(name):
    # Four orthographic depth maps, with a 4 mm vertical pixel. Do not use
    # floor liners, removable bodywork, exhausts or tyre sidewalls as seats.
    L,W,H,B,tf,tr,rf,rr,wf,wr=dimensions[name]
    parts=[]
    for label,k,p,f in chunks(name):
        if label.startswith(('OEM','Cabin','Steer','Roundel','Hardtop ','Splitter','Spoiler','Blade','Exhaust')):continue
        if k.split('@')[0] in ('Dials','Telemetry','Number','SweepA','SweepB','Rubber','Disc','Rim',
                'Caliper','Hand','Interior','Suit','Factory','FactoryBase','StopBar','Exhaust'):continue
        q=p[f]
        q=q[q[:,:,1].min(1)<.66]
        if len(q):parts.append(q)
    world=rtcore_scene.EmbreeScene()
    mesh=TriangleMesh(world,np.concatenate(parts).astype('f4'))
    x=np.linspace(-W/2,W/2,401)
    h=np.linspace(0,.64,161)
    z=np.linspace(-B/2+rr,B/2-rf,401)
    maps={}
    for key,ar,direction,axis,src in [('f',x,-1,2,3.6),('r',x,1,2,-3.6),('l',z,-1,0,1.6),('s',z,1,0,-1.6)]:
        u,v=np.meshgrid(ar,h)
        P=np.stack([u,v,u],-1);P[:,:,axis]=src
        D=np.zeros_like(P);D[:,:,axis]=direction
        hit=world.run(P.reshape(-1,3).astype('f4'),D.reshape(-1,3).astype('f4'),query='DISTANCE')
        depth=abs(src)-hit.reshape(P.shape[:2])
        depth[depth<(B*.50+.045 if axis==2 else W*.28)]=np.nan
        maps[key]=depth
    return dict(maps,h=h,x=x,z=z)


def sat(v):return np.clip(v,0.,1.)
def smooth(t):
    v=sat(t)
    return v*v*(3-2*v)


def seat(data,key):
    depth=np.nan_to_num(data[key],nan=-1.)
    h=data['h']
    a=data['x' if key in 'fr' else 'z']
    # A shallow recess at a grille must not be mistaken for a whole bumper.
    # A deep centre opening on a prototype, on the other hand, is retained.
    lead=median_filter(np.max(depth[h<.536],axis=0),7,mode='nearest')
    tolerance=.155 if key=='r' else .118 if key=='f' else .067
    active=(depth>=lead-tolerance)&(depth>0)&(h[:,None]<.537)
    first=np.argmax(active,axis=0)
    v=active.any(0)&(lead>.02)
    if np.count_nonzero(v)<42:raise ValueError(('empty plane',key))
    native=h[first]
    foot=np.max(np.where(active&(h[:,None]<native+.045),depth,-1.),axis=0)
    def fair(arr,width,radius):
        q=np.interp(a,a[v],arr[v])
        return gaussian_filter1d(median_filter(q,width,mode='nearest'),radius,mode='nearest')
    bottom=fair(native,19,6.)
    foot=fair(foot,13,4.)
    lead=fair(lead,15,5.)
    extent=(abs(a[v][0]),abs(a[v][-1]))
    def sample(t):
        return [np.interp(t,a,k) for k in (bottom,foot,lead)]
    return sample,extent


# Vertex colours preserve visible seams and milled edges without adding
# another material. All six pieces use the same carbon clear-coat shader.
palette=[0x25272a,0x383a3f,0x2b2d32,0x53545a,0x303136,0x202126,0x111215]


def sweep(m,profile,tones=palette):
    # Ordered polygon stations; individual strips keep their own split
    # normals. The end faces close real volumes, including wheel returns.
    p=np.asarray(profile)
    assert p.ndim==3 and p.shape[2]==3 and np.all(np.isfinite(p))
    forward=p[-1].mean(0)-p[0].mean(0)
    area=np.cross(p[0],np.roll(p[0],-1,axis=0)).sum(0)
    if np.dot(area,forward)<0:p=p[:,::-1,:];tones=list(tones)[-2::-1]+[tones[-1]]
    for j in range(p.shape[1]):
        m.grid(p[:,[j,(j+1)%p.shape[1]],:],tones[j])
    m.face(p[0,::-1],tones[-1]);m.face(p[-1],tones[-1])


def rails(m,profile,axis,sign,floor=None):
    # Arguments use transverse offset, hidden return, moulded shoulder,
    # outer lip, seat height, chamfer line, floor height and outer wall.
    top=[]
    for station,inner,waist,edge,seatH,fascia,base,small in profile:
        height=max(base+.008,fascia)
        upper=max(height+.004,seatH)
        edge=max(edge,waist+.009)
        bevel=min(.005,(height-base)*.26)
        knee=min(waist,edge-.009)
        inside=min(inner,knee-.012)
        # A functional ramp is open underneath and rises towards the rear.
        # The inner end remains above the maximum lowering envelope.
        throat=max(floor,base-.191*(edge-inside)) if floor is not None else base
        loop=[(inside,upper),(knee,upper-.002),(knee+.002,height),
              (edge-.004,height+.0004),(edge,height-bevel),(edge-small,base+bevel),(edge-.004-small,base),(inside,throat)]
        top.append([(station,sign*d,h) if axis==1 else (sign*d,station,h) for d,h in loop])
    sweep(m,top,[0x282a2d,0x34363b,0x3c3e43,0x5a5b60,0x303339,0x24252a,0x16171b,0x1e2024])


def fence(m,x,dx,start,end,lower,upper,tip,sign=1):
    # A scalloped vertical strake. The two broad faces run nearly parallel
    # to the air stream. A swept leading section returns to the support.
    p=[]
    for y,b,t in ((start,lower+.009,upper),(start*.58+end*.42,lower,upper+tip*.43),
                  (end-.014,lower+.002,upper+tip),(end,lower+.009,upper+tip*.68)):
        p.append([(x-dx,sign*y,b),(x+dx,sign*y,b),(x+dx,sign*y,t),(x-dx,sign*y,t)])
    sweep(m,p,[0x141619,0x383a3d,0x54575d,0x2a2c30])


class Package:
    def __init__(self,name,data):
        self.name=name;self.style=design[name];self.samples=data
        self.L,self.W,self.H,self.B,self.tf,self.tr,self.rf,self.rr,self.wf,self.wr=dimensions[name]
        self.minH=.070 if self.style.cut=='tunnel' or name=='EcoGT' else .100
        self.cover={k:seat(data,k) for k in 'frls'}

    def arm(self,front):
        # Conservative swept reach at full lock with the widest tyres,
        # accounting for shoulder radius, centre offset and bump travel.
        radius,width=(self.rf,self.wf) if front else (self.rr,self.wr)
        return self.B*.5+np.hypot(radius,width*.65)+.029

    def sill(self,level):
        # Set a fixed floor datum from the two original rocker panels.
        mid=np.linspace(-self.B*.29,self.B*.29,23)
        data=[self.cover[k][0](mid)[0] for k in 'ls']
        reference=np.median(data)
        drop=self.style.drop*.001*(1 if level==2 else .66)
        return max(self.minH,min(.221,reference-drop))

    def front(self,m,level):
        cfg=self.style;cut=cfg.cut;full=level==2
        sample,ext=self.cover['f']
        span=min(min(ext),self.W*.491)
        span=max(span,self.W*.361)
        t=np.sin(np.linspace(-1.34,1.34,37))/np.sin(1.34)
        x=span*t;u=abs(t)
        bottom,foot,lead=sample(x)
        # Most nose hardware is symmetric even with a tow hook, plate,
        # plate bracket or single side inlet. Reject isolated tabs.
        bottom=.5*(bottom+bottom[::-1]);foot=.5*(foot+foot[::-1])
        lead=.5*(lead+lead[::-1])
        datum=np.clip(np.median(bottom)-.039,self.sill(level)-.027,self.sill(level)+.045)
        datum=max(datum,self.minH)
        reach=cfg.toe*.001*(1 if full else .55);roll=cfg.roll*.001*(1 if full else .7)
        cutback,port,crest={
            'arc':(1-u**2,.52,.011),'box':(1-smooth((u-.44)/.13),.67,.020),
            'fold':(1-smooth((u-.35)/.36),.72,.032),
            'split':(1-smooth((u-.29)/.15),.57,.026),
            'classic':(.5+.5*np.cos(u*np.pi),.76,.009),
            'rally':(1-smooth((u-.27)/.30),.51,.024),
            'wing':(1-smooth((u-.29)/.41),.66,.043),
            'tunnel':(1-smooth((u-.17)/.33),.47,.047)}[cut]
        lip=reach-roll*cutback
        cheek=crest*(1 if full else .56)*smooth((u-port)/(.98-port))
        shelf=np.maximum(bottom+.024,datum+.032)
        lower=datum+cheek*.38+np.clip((bottom-np.median(bottom))*.28,-.015,.042)
        lower=np.maximum(lower,self.minH)
        toe=np.maximum(lead-.037,foot)+lip
        if cut in ('arc','classic'):toe-=.024*smooth((u-.91)/.09)
        shoulder=foot+.006+.004*full
        inside=np.maximum(foot-.096,self.arm(True)+.003)
        waist=np.maximum(shoulder,inside+.018)
        toe=np.maximum(toe,waist+.015)
        top=np.maximum(lower+.031,shelf)
        deck=lower+(.020 if full else .016)+cheek*.53
        # At a low central registration plinth, the original depth map
        # follows the print rather than the bumper. Return the shoulder
        # behind the plinth and retain the continuous undertray below it.
        pocket={'Elise':(.257,1.825,.126),'Turbo':(.260,1.917,.196),
                'Bug':(.181,1.835,None)}.get(self.name)
        if pocket:
            radius,stop,ceiling=pocket
            band=1-smooth((abs(x)-radius)/.133)
            waist-=band*np.maximum(waist-stop,0.)
            if ceiling is not None:
                drop=band*np.maximum(deck-ceiling,0.)
                lower-=drop
                deck-=drop
        rails(m,zip(x,inside,waist,toe,top,deck,lower,np.full(len(x),.0016)),1,1)
        if full and cut not in ('arc','classic'):
            for side in (-1,1):
                for at in ([.92,.965] if cut=='tunnel' else [.93]):
                    i=np.argmin(abs(t-at*side))
                    a=max(inside[i]+.018,waist[i]-.026)
                    fence(m,x[i],.0038,a,toe[i]-.004,lower[i]+.005,deck[i],crest*.95)

    def side(self,m,level):
        full=level==2;cfg=self.style;cut=cfg.cut
        rear=self.arm(False)-self.B;front=self.B-self.arm(True)
        u=np.linspace(0,1,25)
        along=rear+(front-rear)*u
        for sign,key in ((1,'l'),(-1,'s')):
            bottom,foot,lead=self.cover[key][0](along)
            datum=self.sill(level)
            roll=cfg.kick*.001*(1 if full else .58)
            shoulder={'arc':.27,'box':.19,'rally':.184,'fold':.26,'wing':.33,'split':.17,'classic':.124,'tunnel':.38}[cut]
            ramp=(1-smooth(u/shoulder))+.42*smooth((u-.81)/.19)
            ridge=(.38+.62*smooth((u-.18)/.56)) if cut in ('fold','wing','tunnel') else .95
            base=np.maximum(self.minH,datum+np.clip((bottom-np.median(bottom))*.23,-.019,.037)+roll*ramp*.22)
            shelf=np.maximum(base+.038, np.minimum(bottom+.034,base+.157))
            support=foot+.006
            outer=np.minimum(np.maximum(lead-.03,foot)+cfg.toe*.00057*(1 if full else .57)*ridge+.011*ramp,self.W*.55)
            outer=np.maximum(outer,support+.012)
            crown=np.maximum(shelf,base+.039+roll*ramp)
            rail=base+.018+.64*roll*ramp
            rails(m,zip(along,foot-.091,support,outer,crown,rail,base,np.full(len(u),.0022)),0,sign)
            if full and cut in ('fold','wing','split','tunnel'):
                p=[]
                for j in (0,1,2,4,6):
                    outside=outer[j]-.004
                    h=rail[j]-.005
                    rise=.012+roll*(1-j/6)
                    p.append([(sign*(outside+dx),along[j],h+dh)for dx,dh in
                              ((-.013,0),(0,0),(.004,rise-.005),(-.002,rise))])
                sweep(m,p,[0x151619,0x37393f,0x56585b,0x323538])

    def rear(self,m,level):
        cfg=self.style;cut=cfg.cut;full=level==2
        sample,ext=self.cover['r']
        span=max(self.W*.35,min(min(ext),self.W*.492))
        # Avoid real exhaust openings, including the single-sided mufflers
        # of the 2000GT-R, the Supra, and the Altezza.
        holes=[((x-r)*.001,(x+r)*.001,y*.001) for x,r,y in cfg.pipes]
        # If a low outlet already has an open notch, the edge of each
        # remaining corner is clear of the pipe by 14 mm. Pressing those
        # edges down a second time used to leave a hanging rectangular
        # tongue, e.g. a 130 mm step in the last 38 mm on the AE86.
        open_limit=self.minH+.056
        def profile(x):
            native,foot,lead=sample(x)
            u=abs(x)/span
            shelf=np.minimum(native+.025,.457)
            rearDrop=.053 if cut in ('classic','arc','box','rally') else .076
            basin=self.sill(level)+(.047 if not full else .031)
            base=np.clip(native-rearDrop,basin-.027,basin+.064)
            base=np.minimum(base,native-.012)
            floor=self.minH+.005
            base=np.maximum(base,floor+.009)
            channel=smooth((cfg.throat*.001-abs(x))/.103)
            if full:base+=channel*.032
            # Vary the top edge around exhaust tips. Put the carbon below
            # the entire aperture, even when the original mesh is sloped.
            cap=np.maximum(shelf,base+.037)
            for l,r,h in holes:
                if h<open_limit:continue
                avoid=smooth((x-l+.052)/.045)*(1-smooth((x-r-.007)/.045))
                cap=cap*(1-avoid)+np.minimum(cap,h-.021)*avoid
                base=np.minimum(base,cap-.031)
            base=np.maximum(base,floor)
            cap=np.maximum(cap,base+.019)
            inside=np.maximum(self.arm(False),foot-.181)
            seat=np.maximum(foot+.006,inside+.02)
            edge=np.maximum(lead-.057,seat)+cfg.toe*.001*(.674 if full else .361)
            deck=base+.013+(.012*channel if full else 0.)
            # The original Skyline number plate hangs below the chrome
            # bumper. Keep both the opening and the diffuser vanes clear.
            if self.name=='Kenmeri' and full:
                band=1-smooth((abs(x)-.194)/.097)
                seat-=band*np.maximum(seat-2.242,0.)
                drop=band*np.maximum(deck-.314,0.)
                base-=drop
                deck-=drop
            return inside,seat,edge,cap,deck,base
        start=.012 if full else min(.57*span,cfg.throat*.00096)
        if full:runs=[(-span,span)]
        else:runs=[(-span,-start),(start,span)]
        for a,b,h in holes:
            if h>=open_limit:continue
            # On the very low Hakosuka and LC the tips descend below
            # the lip. Leave an open notch instead of capping the outlet.
            runs=[(lo,hi) for left,right in runs for lo,hi in
                ((left,min(right,a-.014)),(max(left,b+.014),right)) if hi-lo>.069]
        for lo,hi in runs:
            xs=np.linspace(lo,hi,1+int(np.ceil((hi-lo)/.055)))
            extra=[u for a,b,h in holes for u in (a-.052,a-.006,b+.006,b+.052) if lo<u<hi]
            x=np.unique(np.round(np.r_[xs,extra],5))
            x=x[np.r_[True,np.diff(x)>.0015]]
            x[-1]=hi
            inside,seatZ,edge,cap,deck,base=profile(x)
            rails(m,zip(x,inside,seatZ,edge,cap,deck,base,np.full(len(x),.0017)),1,-1,self.minH if full else None)
        if not full:return
        gate=cfg.throat*.001
        for x in np.linspace(-gate,gate,cfg.fences):
            if any(l-.023<x<r+.023 for l,r,h in holes):continue
            if not any(l+.013<x<r-.013 for l,r in runs):continue
            inner,shoulder,edge,cap,deck,base=profile(np.array([x]))
            bottom=max(self.minH,base[0]-.061)
            depth=edge[0]-.014
            start=max(self.arm(False)+.004,inner[0]+.008)
            if depth-start>.032 and deck[0]-bottom>.018:
                fence(m,x,.0045,start,depth,bottom,base[0]+.009,.016,-1)


def build():
    reset()
    assert set(design)==set(dimensions)
    for name in dimensions:
        facets=Package(name,survey(name))
        for i,make in enumerate((facets.front,facets.side,facets.rear)):
            for level in (1,2):
                tag=name+'-'+str(i*2+level)
                part=Part(tag,'Carbon','Road kits')
                make(part,level)
                points=np.array(part.v)
                assert np.all(np.isfinite(points)) and points[:,2].min()>=facets.minH-.0001,tag
                obj=part.bake();obj.hide_set(name!='Supra' or level!=2)
                obj['model']=name;obj['style']=level;obj['type']=make.__name__
        print('Fitted',name,flush=True)
    save('RoadKits',(0,0,.27),6.)


if __name__=='__main__':build()
