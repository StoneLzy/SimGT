"""Survey-driven Eifel landscape: relief, deciduous belts, spruce blocks,
villages and landmarks. Elevations in the Nürburgring common survey frame.
"""
from eifelring import Eifel,surface,inspect_count
from circuits import *
from eifel import dem,carousel
from weekend import card
from woodland import link_textures,roadside
from eifel_wildwood import specimen
import eifel_infield as infield
import shapely as shp
from collections import defaultdict
from scipy.interpolate import LinearNDInterpolator
from scipy.ndimage import gaussian_filter1d
import json,os

def batches(points,step):
    buckets=np.floor(np.asarray(points)[:,:2]/step).astype(np.int32)
    key=buckets[:,0]*8192+buckets[:,1]
    order=np.argsort(key)
    for part in np.split(order,np.flatnonzero(np.diff(key[order]))+1):
        if len(part):yield part

def haze(zone):
    m=Part('Outer Eifel • slate ridges','Ranges','Horizon')
    for layer in range(3):
        n=384
        theta=np.linspace(0,2*pi,n,endpoint=False)
        xy=np.c_[np.cos(theta),np.sin(theta)]
        ground=dem(4400*xy+[1000,1900],False)
        r=5680.+layer*1450.
        bottom=np.full(n,-250.)
        skyline=gaussian_filter1d(ground,3,mode='wrap')*.53+114+layer*54+np.sin(theta*7+layer)*36+np.sin(theta*23)*8
        pts=[np.c_[xy*r+[1000,1900],h] for h in (bottom,skyline)]
        m.grid(pts,lambda k,j:(0x51675d,0x647772,0x778785)[layer],loop=True,flip=True)
    m.bake()

class Country:
    def __init__(self,cs):
        self.n,self.g,self.e=cs
        self.rng=Random(726354)
        self.hulls=[]
        self.data=json.loads((SRC/'Eifel.json').read_text())['objects']
        def axis(c):
            # Limit the combined route to its separate links. Everywhere
            # else it coincides with the other survey to sub-station accuracy.
            s=c.s
            if c.code=='NE':
                s=s[((s>580)&(s<986))|((s>3935)&(s<4460))|(s>c.n-398)]
            right=c.right[s];pit=c.pit[s]
            right=np.where(pit>1,np.maximum(right,pit+7.78),right)
            return np.c_[c.p[s],c.r[s],c.e[s],c.bank[s],c.left[s],right,c.w[s],c.gradient[s]]
        self.tape=np.vstack([axis(c)for c in cs])
        self.tree=cKDTree(self.tape[:,:2])
        self.pits=cKDTree(np.vstack([(c.p+c.r*c.pit[:,None])[c.pit>.08] for c in cs]))
        forests=[];estates=[]
        for item in self.data:
            ab=np.asarray(item['points'])
            if item['kind']=='wood':
                if item['type'] in ('tree_row','hedge'):
                    forests.append(shp.LineString(ab).buffer(3.1))
                elif len(ab)>3 and np.allclose(ab[0],ab[-1]):
                    forests.append(shp.Polygon(ab,item.get('holes')).buffer(0))
            if item['kind']=='building' and len(ab)>3:estates.append(shp.Polygon(ab).convex_hull.buffer(1.25))
        self.forest=shp.union_all(forests);shp.prepare(self.forest)
        self.estates=estates
        self.noWood=[]
        self.yards={t['id']:shp.Polygon(t['points']).buffer(0) for t in self.data
                    if t['kind']=='forecourt' and t['type']=='asphalt'}
        infield.service_aprons(self)
        self.hard=shp.union_all(list(self.yards.values()))
        shp.prepare(self.hard)

    def corridor(self,xy):
        d,idx=self.tree.query(xy)
        a=self.tape[idx]
        off=np.einsum('ij,ij->i',xy-a[:,:2],a[:,2:4])
        along=(xy[:,1]-a[:,1])*a[:,2]-(xy[:,0]-a[:,0])*a[:,3]
        gap=d-np.where(off<0,a[:,6],a[:,7])
        z=a[:,4]-off*a[:,5]+along*a[:,9]+carousel(a[:,5],off)
        return d,gap,z

    def floor(self,xy):
        d,gap,h=self.corridor(xy)
        delta=np.maximum(gap,0)
        t=np.clip(delta/np.minimum(24.,7.1+np.abs(d-gap)*.49),0,1)
        t=t*t*(3-2*t)
        # Keep terrain below both race and service ribbons, even in a
        # concave depression or a broad runoff at high camber.
        dz=.15+.24*np.clip(-gap*.24,0.,1.)
        return h-dz+(dem(xy,False)-h+dz)*t

    def terrain(self):
        rng=np.random.default_rng(74741)
        coords=[]
        for pitch,inner,outer in [(44,345,10000),(14,92,362),(6.9,-.2,104)]:
            dims=np.mgrid[-3900:5901:pitch,-2910:6801:pitch].reshape(2,-1).T
            pts=dims+rng.uniform(-.31*pitch,.31*pitch,dims.shape)
            near=self.tree.query(pts,distance_upper_bound=outer)[0]
            pts=pts[(near>inner)&(near<outer)]
            coords.append(pts)
        a=self.tape[::3]
        # Dense guardrail toe and a second irregular ring up the cut bank.
        for sign in (-1,1):
            off=a[:,6 if sign<0 else 7]
            for ext in [-.09,.5,3.2,8.7]:
                coords.append(a[:,:2]+sign*a[:,2:4]*(off+ext)[:,None])
        coords.append(self.tape[::5,:2])
        # The summit and the wooded moat are narrower than the far mesh.
        coords.append(np.mgrid[309:483:4,1098:1250:4].reshape(2,-1).T)
        # Use the same triangulation across the paddock boundary. Its
        # surface changes here, never a separate floating sheet of tarmac.
        for yard in self.yards.values():
            coords.append(np.array(shp.segmentize(yard,2.7).exterior.coords))
        p=np.vstack(coords)
        q=np.unique(np.rint(p*7).astype('i'),axis=0).astype(float)/7
        z=self.floor(q)
        tri=Delaunay(q)
        self.ground=LinearNDInterpolator(tri,z)
        pts=np.c_[q,z]
        forest=shp.contains_xy(self.forest,q[:,0],q[:,1])
        rgb=np.where(forest[:,None],np.array([139,161,137]),np.array([229,232,210]))
        tone=np.clip(1+.064*np.sin(.025*q[:,0]+.213*np.cos(.036*q[:,1]))+.036*np.sin(.053*q[:,1]),.83,1.13)
        rgb=np.clip(rgb*tone[:,None],0,255).astype('i')
        part=tri.simplices
        centres=q[part].mean(axis=1)
        paved=shp.contains_xy(self.hard,centres)
        for idx in batches(centres,418):
            for hard,sub in [(False,idx[~paved[idx]]),(True,idx[paved[idx]])]:
                if not len(sub):continue
                used,local=np.unique(part[sub],return_inverse=True)
                if hard:
                    m=self.g.part('Service aprons','Paddock','Village')
                    color=(tone[used,None]*np.array([142,144,145])).astype('i')
                else:
                    m=self.g.part('Surrounding landscape','Field','Terrain')
                    color=rgb[used]
                m.v=pts[used].tolist()
                m.f=local.reshape(-1,3).tolist()
                m.c=np.c_[color,np.full(len(used),255)].tolist()
                m.uv=(q[used]*(.235 if hard else .098)).tolist()
                m.bake()
        print('Terrain',len(pts),len(part),'triangles, forest',round(self.forest.area/1e6,1),'km²',flush=True)
        haze(self)

    def wood(self):
        rng=np.random.default_rng(427774)
        # Blocks of trees get a common crown height, density and tint.
        # Far groups use the same species as their foreground edge.
        groups=[]
        exclusion=shp.union_all(self.estates+self.noWood+[self.hard])
        shp.prepare(exclusion)
        for pitch,lo,hi,near in ((5.9,3.1,57,1),(10.2,57,185,1),(16.4,185,530,0),(31,530,1340,0)):
            xy=np.mgrid[-2660:4790:pitch,-2040:5670:pitch].reshape(2,-1).T
            xy=xy+rng.uniform(-.467*pitch,.467*pitch,xy.shape)
            inRange=self.tree.query(xy,distance_upper_bound=hi+77)[0]<(hi+76)
            xy=xy[inRange]
            d,gap,h=self.corridor(xy)
            valid=(gap>=lo)&(gap<hi)
            xy=xy[valid];d=d[valid];gap=gap[valid]
            forest=shp.contains_xy(self.forest,xy)
            # Tree rows outside mapped forests. Preserve sight of the
            # grandstands, campsite, long meadow and the hilltop castle.
            if near:
                mix=(np.sin(xy[:,0]*.041)+np.sin(xy[:,1]*.055)-.47)
                rows=(mix>.15)&(gap<24)&(xy[:,1]>360)&(d>13)
                rows&=((xy[:,0]-390)**2+(xy[:,1]-1184)**2>164**2)
                rows&=~((xy[:,1]<1790)&(xy[:,1]>630)&(xy[:,0]>430))
                forest|=rows&(rng.random(len(mix))<.51)
            use=forest&~shp.contains_xy(exclusion,xy)
            if lo<10:
                use&=gap>3.4
                use&=self.pits.query(xy,distance_upper_bound=9.)[0]>8.75
            xy=xy[use];d=d[use];gap=gap[use]
            h=self.ground(xy)
            assert np.all(np.isfinite(h))
            groups.append(np.c_[xy,h,d,gap,np.zeros(len(xy))])
        # Small groups of garden trees between the mapped houses in Nürburg
        # and Breidscheid. Keep a clear setback from roofs and service lanes.
        yards=shp.union_all(self.estates)
        gardens=shp.difference(yards.buffer(22),shp.union_all([exclusion.buffer(2.9),self.forest]))
        shp.prepare(gardens)
        for x0,y0,dx,dy in ((-440,219,1510,1000),(-1063,4050,1920,1170),(1740,1035,696,888)):
            ab=np.mgrid[x0:x0+dx:8.3,y0:y0+dy:8.3].reshape(2,-1).T
            ab+=rng.uniform(-2.76,2.76,ab.shape)
            ab=ab[shp.contains_xy(gardens,ab)]
            d,gap,h=self.corridor(ab)
            visible=(gap>13)&(d<460)&(rng.random(len(d))<.56)
            ab=ab[visible]
            groups.append(np.c_[ab,self.ground(ab),d[visible],gap[visible],np.ones(len(ab))])
        pts=np.vstack(groups)
        pts=np.vstack((pts,infield.rows(self,exclusion,pts)))
        print('Woodland selected',len(pts),flush=True)
        rng=self.rng
        fine=compact=clusters=backdrop=0
        for chunk in batches(pts,336):
            mix=self.g.part('Beech and birch','Grove','Forest')
            pine=Part('Mountain forest • Eifel %04d'%self.g.i,'Grove','Forest')
            trunk=self.g.part('Trunk and branch','Wood','Forest')
            leaves=self.g.part('Outer crown','Branch','Forest')
            lower=Part('Shrub edge • Eifel %04d'%self.g.i,'Grove','Forest')
            for j in chunk:
                x,y,h,d,g,garden=pts[j]
                block=sin(x*.024+y*.014)+sin(y*.017)*.63+sin(.0013*x*y*.01)*.26
                fir=block+.68*rng.random()>.72
                height=rng.uniform(10.3,18.9)+2.6*sin(x*.029+y*.023)
                if fir:height*=1.166
                if g>160:height+=4.6
                if g<13:height=min(height,10.5+.36*g)
                height=min(height,(d-6.32)/.587)
                if garden:
                    height=rng.uniform(5,10.9)
                    fir=(block>.81 and rng.random()<.23)
                if height<3.:continue
                base=Vector((x,y,h-.33))
                tint=rng.choice([0xc2cdad,0xc5dcaf,0xd4d5ca,0xb5cca7,0xa2b997] if not fir else
                                [0xa9bdaa,0xbdd6bb,0xa6bcaa,0xa5b799,0xc4c9bd])
                tint=tone(tint,rng.uniform(.83,1.12))
                # Keep a few detailed specimens on the verge. Spread a
                # smaller mesh budget across the visible forest edge rather
                # than stacking intersecting sheets at every depth.
                local=Random(817671+int(j)*3089)
                if g<9.5 and 11<d<22 and not fir and local.random()<.057:
                    roadside(j,trunk,leaves,base,height*.81,tint,True,d);fine+=1
                    continue
                if (g<12.5 and d<30 and local.random()<.84 or
                        g<21 and d<39 and local.random()<.133 or garden and d<94):
                    specimen(j,trunk,leaves,base,height*.92,tint,fir,g)
                    compact+=1
                    continue
                k=rng.randrange(4);u=k*.25
                angle=rng.uniform(0,pi)
                m=pine if fir else mix
                scale=height*(1.108 if fir else 1.151)
                # The engine recognises two equal-footed cards as the
                # near curved crown. Farther rows need one source only.
                count=2 if g<36 else 1
                if count==2:clusters+=1
                else:backdrop+=1
                for t in range(count):
                    a=angle+pi*.5*t
                    card(m,base+Z*(scale*.479),Vector((cos(a),sin(a),0))*scale,Z*scale,
                         (u+.0004,.502,u+.2496,.999),tint)
                if g<17.4 and rng.random()<.7:
                    u=rng.randrange(4)*.25
                    s=rng.uniform(2.2,5.6)
                    card(lower,base+Z*s*.46,Vector((cos(angle),sin(angle),0))*s,Z*s,(u+.0004,.502,u+.2496,.999),tone(tint,1.09))
            for m in [trunk,leaves,mix,pine,lower]:m.bake()
        print('Roadside',fine,'compact',compact,'arched',clusters,'outer',backdrop,flush=True)

def build(cs):
    reset()
    country=Country(cs)
    country.terrain()
    inspect_count('Terrain')
    from eifel_landmarks import landmarks
    landmarks(country)
    infield.build(country)
    inspect_count('Valley structures')
    country.wood()
    inspect_count('Wood')
    link_textures()
    bpy.context.scene['source']='© OpenStreetMap contributors (ODbL) • © GeoBasis-DE / LVermGeoRP 2026 dl-de/by-2-0'
    save('EifelSurrounds',(*cs[0].p[12126],cs[0].e[12126]+4),285)

if __name__=='__main__':build([Eifel(code)for code in ('NN','NG','NE')])
