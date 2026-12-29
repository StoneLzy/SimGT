"""The two Eifel circuits and their 24 h link in one survey frame.

Run after the road profiles and both Eifel meshes:
 .work/py -B SourceArt/Blender/eifellens.py --out <working-directory>
The output includes the grid, road and service shots, additional alternates
and copies of the two shared tables with just the three Eifel keys refreshed.
Use --plan to inspect camera timing without loading either mesh.
"""
import argparse
import csv
from functools import lru_cache
from pathlib import Path

import numpy as np
from scipy.ndimage import gaussian_filter1d
from scipy.spatial import cKDTree
from broadcast import Director, chunks, eifel_codes, folder, norm, root
from circuitlight import site_meshes
from embreex import rtcore_scene
from embreex.mesh_construction import TriangleMesh
from startgrid import schedule
from longlens import intervals, line_tests
from eifelposts import masts, arcs, sight, masks, crowns

models = root/'Assets/Resources/Models'

# Surveyed points in metres from each timing beam. A framing is a preference,
# never a reason to break the full-width visibility or the minimum pitch test.
# 'front' lets the car grow, 'away' holds the exit, 'side' pans through the
# braking zone and 'stand' opens out a linked pair of bends.
north = [
    (250, 'Sabine Schmitz', 'stand'), (1036, 'Hatzenbach', 'side'),
    (1632, 'Hocheichen', 'away'), (2357, 'Flugplatz', 'front'),
    (3686, 'Schwedenkreuz', 'front'), (3901, 'Aremberg', 'side'),
    (4438, 'Fuchsröhre', 'away'), (5271, 'Adenauer Forst', 'stand'),
    (6239, 'Kallenhard', 'side'), (7492, 'Wehrseifen', 'stand'),
    (7977, 'Breidscheid', 'front'), (8192, 'Exmühle', 'away'),
    (9001, 'Bergwerk', 'side'), (9940, 'Kesselchen', 'front'),
    (10904, 'Mutkurve', 'away'), (11642, 'Klostertal', 'side'),
    (12126, 'Karussell', 'stand'), (12860, 'Hohe Acht', 'front'),
    (13594, 'Wippermann', 'away'), (14303, 'Brünnchen', 'side'),
    (15112, 'Pflanzgarten', 'front'), (15648, 'Sprunghügel', 'front'),
    (16180, 'Bellof S', 'away'), (16612, 'Schwalbenschwanz', 'side'),
    (17031, 'Kleines Karussell', 'stand'), (17473, 'Galgenkopf', 'away'),
    (18940, 'Döttinger Höhe', 'front'), (19908, 'Antoniusbuche', 'side'),
    (20313, 'Tiergarten', 'front'), (20641, 'Hohenrain', 'side')]
gp = [
    (643, 'Turn 1', 'side'), (877, 'Arena', 'front'), (1202, 'Arena exit', 'stand'),
    (1678, 'Turn 5', 'away'), (1849, 'Ford', 'side'), (2464, 'Dunlop', 'stand'),
    (2853, 'Schumacher S', 'front'), (3422, 'Turn 10', 'side'),
    (4073, 'Back straight', 'away'), (4533, 'NGK chicane', 'stand'),
    (4871, 'Final turn', 'front')]
# NE uses the 24 h T1 variant, bypasses the Arena and leaves the GP circuit
# before its final turn. The approximate 4.25 km shift is NOT constant.
combined = [(670, '24 h Arena bypass', 'stand'), (1325, 'Ford', 'away'),
            (1936, 'Dunlop', 'side'), (2310, 'Schumacher S', 'front'),
            (2893, 'Turn 10', 'stand'), (3542, 'Back straight', 'away'),
            (4026, '24 h chicane', 'front'), (4323, 'Northern link', 'side')]
combined += [(round(np.interp(s,[250,12126,17942,20792],[4507,16369,22178,25025])),name,style)
             for s,name,style in north]
combined += [(25090, 'GP return', 'front')]
heroes = {'NN': north, 'NG': gp, 'NE': combined}


def cuts_for(track):
    """Find comfortable shot lengths in time, not equal lengths on the map.

    Charge for a cut at an apex or near a named feature. A long, narrow
    section with back-to-back blind crests needs more posts than a stadium.
    Cross the timing line in a single take and hand off the exact grid cut.
    """
    n = track.n
    origin, grid, *_ = schedule[track.code]
    start = origin + grid[-1]
    order = (np.arange(n)+start) % n
    sec = np.r_[0.,np.cumsum(1./track.speed[order])]
    turn = np.r_[0.,np.cumsum(np.abs(track.data[order, 5]))]
    elev = track.data[np.r_[order,order[0]], 2]
    # Avoid a kink in the trajectory as the new camera picks it up.
    at = np.r_[np.arange(0,n,6),n]
    track.endpoints = at+start
    views = None
    if track.scene is not None:
        track.windows = sight(track,start,at)
        views = masks(track.windows,len(at))
    cost = 2.4*np.minimum(1.,gaussian_filter1d(np.abs(track.data[:,5]),12,mode='wrap')[(at+start)%n]*63.)
    for metre, name, _ in heroes[track.code]:
        dist = abs(((at+start-metre+n/2) % n)-n/2)
        radius = 110 if 'Karussell' in name else np.clip(track.speed[metre]*1.7,49,94)
        cost += 16*np.maximum(0.,1-dist/radius)**2
    values = np.full(len(at),np.inf)
    prev = np.zeros(len(at),int)
    values[0] = 0.
    for j in range(1,len(at)):
        k = np.arange(max(0,j-65),j)
        t = sec[at[j]]-sec[at[k]]
        length = at[j]-at[k]
        sweep = turn[at[j]]-turn[at[k]]
        target = (6.62 if track.code=='NG' else 5.94)+.38*np.cos((at[j]+start)*.0057)
        score = values[k]+((t-target)/1.55)**2+1.55
        score += np.maximum(t-8.45,0.)**2 + np.maximum(4.52-t,0.)**2*8.4
        score += np.maximum(sweep-2.5,0.)**2*.86
        score += np.maximum(length-325,0.)*.017
        height = abs(elev[at[j]]-elev[at[k]])
        score += np.maximum(height-8,0.)*.27
        score[(t<3.05)|(t>10.5)|(length<70)] = np.inf
        if views is not None:
            # On a fenced blind arc, cut just before the horizon turns
            # away from the camera. Favour a clear lower post over a crane.
            miss = k[:,None] < views[j]
            score += (miss @ [5.4,2.8,1.9,3.1,4.6,0.]) * t/6.1
            score += (21.+(j-k)*.3)*miss[:,-1]+np.maximum(0,views[j,-1]-k)*4.3
        i = np.argmin(score)
        prev[j] = k[i]
        values[j] = score[i]+cost[j]
    if not np.isfinite(values[-1]):
        raise ValueError('No feasible cadence for '+track.code)
    j = len(at)-1
    result = [start+n]
    while j:
        j = prev[j]
        result.append(start+at[j])
    shots = result[::-1]
    # On the way down to Fuchsröhre, hand off before the cutting narrows.
    # Keep a clean view into the steep part of the concrete banking and
    # leave the exit on the opposite shoulder. Only retime the exact sections
    # surveyed here: an unrelated route edit must never stretch a new shot.
    for previous,replacement in pace.get(track.code,()):
        if previous[0] not in shots:continue
        i = shots.index(previous[0])
        if shots[i:i+len(previous)]==previous:
            shots[i:i+len(previous)] = replacement
    return shots


pace = {
    'NN': [([3971,4217,4463,4763,5009,5207],[3971,4253,4439,4757,5003,5207]),
           ([11873,12083,12203,12383],[11873,12101,12203,12383])],
    'NE': [([8226,8472,8712,9012,9264,9444],[8226,8502,8688,9006,9252,9444]),
           ([9558,9786,10152,10374,10590],[9558,9774,10134,10398,10590]),
           ([16152,16314,16446,16632],[16152,16344,16446,16632])]
}


def theme(track,a,b,number):
    motifs = [(name,style) for station,name,style in heroes[track.code]
              if (station-a)%track.n<b-a]
    if motifs:
        return ' / '.join(m[0] for m in motifs),motifs[0][1]
    styles = ('front','side','away','front','stand','side','front','away')
    return '',styles[(number+(3 if track.code=='NE' else 0))%len(styles)]


@lru_cache(maxsize=1)
def geometry(directory,primary_only):
    """Share triangle storage, but keep route-specific fences separate.

    As in longlens, billboard trees are replaced by eight-sided swept hulls.
    A fixed triangle card cannot prove that it clears every camera rotation.
    """
    batches = {}
    network = cKDTree(np.vstack([np.fromfile(folder/(code+'.bytes'),'<f4',
                      offset=32,count=15*int(np.fromfile(folder/(code+'.bytes'),'<i4',count=2)[1]))
                      .reshape(-1,15)[::8,:2] for code in eifel_codes]))
    for obj in site_meshes('NG')[:1 if primary_only else 2]:
        arrays = {}
        for name, kind, p, indices, rgb, uv in chunks(str((directory/obj).resolve()),True,True):
            if kind in ('Mark','CanopyAO','Ranges','Water'):
                continue
            mask = int(name[1]) if name.startswith('@') and name[2:3]==' ' else 7
            assert 1<=mask<=7, name
            group = arrays.setdefault(mask,[])
            if kind=='Grove' and len(p)%4==0:
                group.extend(crowns(models.parent/'Surface/CanopyGrove.png',network,name,p,rgb,uv))
            else:
                group.append(p[indices])
        if not arrays:
            raise ValueError('Empty geometry: '+obj)
        for mask,parts in arrays.items():
            table=np.ascontiguousarray(np.concatenate(parts),dtype='f')
            if len(table):
                batches.setdefault(mask,[]).append(table)
    return batches


@lru_cache(maxsize=1)
def shared_scene(code,directory=models,primary_only=False):
    scene = rtcore_scene.EmbreeScene()
    retained = []
    route = {'NN':1,'NG':2,'NE':4}[code]
    for mask,batches in geometry(directory,primary_only).items():
        if mask & route:
            for table in batches:
                retained.append((TriangleMesh(scene,table),table))
    return scene,retained,None


def grid_intervals(code):
    zero,edges,*_ = schedule[code]
    return [(zero+a,zero+b) for a,b in zip(edges,edges[1:])]


def camera_intervals(track):
    cuts=cuts_for(track)
    return [(a%track.n,a%track.n+b-a) for a,b in zip(cuts,cuts[1:])]


def platforms(track, a, b, pit, raised):
    # Place the posts relative to the highest shoulder *in the whole shot*.
    # Using ground height under the lens produces upshots over blind crests.
    s = np.arange(a-1,b+1.5,.5)
    nodes = track.node(s)
    if pit:
        peak = (track.service(s,track.lane(s),0.)[:,1]+1.37*abs(nodes[:,7])).max()
    else:
        peak = (nodes[:,2]+abs(nodes[:,7])*nodes[:,6]).max()
    offset = np.r_[np.arange(5.,44.,7.),np.arange(51.,195.,18.)]
    u = np.r_[a-offset[::-1],np.linspace(a,b,31),b+offset]
    loc = track.node(u)
    width = loc[:,6]
    base = loc[:,2]
    heights = [1.71,2.3,3.2,4.35,5.92,7.9,10.7,14.6,20.,28.,36.,48.]
    if raised:
        # Narrow switchbacks and tree tunnels. Also try a boom on either
        # side of the crown, safely above cars and gantries.
        heights = [6.6,9.1,12.3,16.,21.,27.,34.,44.,58.,75.]
    eyes = []
    for side in (-1,1):
        if pit:
            offsets = [track.lane(u)+side*x for x in (1.,2.2,3.6,5.,8.,12.,17.,25.)]
        elif raised:
            offsets = [width*side*f for f in (.15,.53,.93,1.11,1.37,1.75,2.34,3.2)]
        else:
            offsets = [side*(width+x) for x in (.8,2.,4.5,8.1,13.,20.,32.,49.,75.,102.)]
            offsets.append(side*np.maximum(width+.85,loc[:,9 if side<0 else 10]-1.3))
        for d in offsets:
            post = track.point(u,d,0.)
            floor = base-loc[:,7]*np.clip(d,-width,width)
            lane = np.abs(d-track.lane(u))<3.6
            for h in heights:
                post[:,1] = np.maximum(peak+h,floor+np.where(lane,5.6,1.75))
                eyes.append(post.copy())
        if not pit and not raised:
            # An over-track boom beyond the turn can be the only low-angle
            # line of sight between the banks. Never occupy the driving lane.
            for f in (.32,.89):
                post = track.point(u,side*f*width,0.)
                for h in (1.72,3.46,5.78,8.24,11.2,16.3):
                    post[:,1] = np.maximum(peak+h,base+abs(loc[:,7])*width+5.6)
                    eyes.append(post.copy())
    # Float32 is important: at the north end a packed eye can be a few
    # tenths of a millimetre away from its double precision counterpart.
    if not pit and not raised:
        nearby=np.r_[a-6*np.arange(21),b+6*np.arange(21)]
        pivots=masts(track,nearby).reshape(-1,3)
        origin,edges,*_=schedule[track.code]
        base=origin+edges[-1]
        points=base+np.arange(-10,track.n//12+20)*12
        mid=points[(points>=a-91)&(points<b+91)]
        if len(mid):pivots=np.vstack([pivots,arcs(track,mid).reshape(-1,3)])
        eyes.append(pivots[pivots[:,1]>=peak+1.613])
    if not pit and not raised and hasattr(track,'windows'):
        a0=track.endpoints[0]
        lo=np.searchsorted(track.endpoints,a+int(a<a0)*track.n)
        hi=np.searchsorted(track.endpoints,a+int(a<a0)*track.n+(b-a))
        ok=(track.windows[:,0]<=lo)&(track.windows[:,1]>=hi)
        poses = track.windows[ok,3:]
        if len(poses):eyes.append(poses[poses[:,1]>=peak+1.61])
    return np.vstack(eyes).astype('<f4')


def cross_sections(track,a,b,pit,grid):
    # Separate line test for the main plates, checked at wheel through
    # window height. Pack points in world space before subtracting the eye.
    step = .2 if grid else .4
    s = np.arange(np.floor(a/step)-1,np.ceil(b/step)+2)*step
    nodes = track.node(s)
    if pit:
        lines = [track.lane(s)+d for d in (-1.21,-.62,0.,.62,1.21)]
    else:
        lines = [nodes[:,13]]+[nodes[:,6]*f for f in np.linspace(-1.,1.,9)]
    base = np.vstack([track.service(s,d,0.) for d in lines])
    return np.vstack([base+[0.,h,0.] for h in (.24,.46,.72,1.07,1.32)]).astype('f')


def detail_targets(track,a,b,pit):
    # In addition to the shoulder survey, test a shifted sample lattice:
    # slow cars do not necessarily follow the ideal line on a banked turn.
    if pit:
        return track.targets(a,b,True,True)
    s = np.arange(a-.315,b+.57,.373)
    nodes = track.node(s)
    lines = [track.point(s,nodes[:,6]*f,0.) for f in
             (-.997,-.856,-.61,-.217,.086,.439,.696,.882,.998)]
    lines.append(track.point(s,nodes[:,13],0.))
    points = np.vstack(lines)
    return np.vstack([track.targets(a,b,False,True)] +
                     [points+[0.,h,0.] for h in (.227,.53,.88,1.329,1.653)])


class Survey:
    """Share visibility and camera motion checks between all shot sizes."""
    def __init__(self,track,a,b,pit=False,raised=False):
        self.track,self.a,self.b,self.pit = track,a,b,pit
        self.eye = platforms(track,a,b,pit,raised)
        s = np.linspace(a,b,33)
        data = track.node(s)
        axis = np.stack([data[:,3],np.zeros(len(s)),data[:,4]],axis=1)
        centre = track.lane(s) if pit else data[:,13]
        self.subject = track.service(s,centre,.76)
        offset = self.eye[:,None,:]-self.subject
        d = norm(offset)
        view = offset/np.maximum(.001,d[:,:,None])
        self.near = d.min(1)
        self.far = d.max(1)
        self.closest = d.argmin(1)/32
        self.range = d.mean(1)
        self.edge = self.near.copy()
        for sign in (-1,1):
            lateral = centre+1.37*sign if pit else data[:,6]*sign
            shoulder = track.service(s,lateral,.98)
            self.edge = np.minimum(self.edge,norm(self.eye[:,None,:]-shoulder).min(1))
        self.front = (view*axis).sum(2).mean(1)
        self.side = (view[:,:,0]*axis[:,2]-view[:,:,2]*axis[:,0]).mean(1)
        speed = 21. if pit else track.speed[s[:-1].astype(int)%track.n]
        self.pan = (norm(np.diff(view,axis=1))*speed).max(1)*32/(b-a)
        tilt = np.rad2deg(np.arcsin(view[:,:,1].clip(-1.,1.)))
        self.pitch = tilt.mean(1)
        self.steep = tilt.max(1)
        self.coarse = track.targets(a,b,pit)
        self.detail = None
        self.sections = self.tele = None
        # A shallow pan lets a lens hold a full approach and departure
        # without snapping back at the closest point, even at race pace.
        self.cost = (np.maximum(0.,self.pan-1.15)*5.4+np.maximum(0.,self.steep-12.)*.32+
                     np.maximum(0.,self.far-335.)*.014+np.maximum(0.,19.-self.edge)*.19)
        self.rejected = ((self.edge < (6.7 if pit else 8.1)) | (self.pan > 2.5) |
                         (self.steep > (57 if pit else 44)))
        self.clear = set()

    def select(self,kind,others=(),style='front',serial=0,relax=False):
        order = self.cost.copy()
        keep = ~self.rejected
        if kind=='grid':
            desired = (12.7,8.6)[serial]
            order += abs(self.pitch-desired)+abs(self.near-36.)*.095
            order += abs(self.front-(-.78,.76)[serial])*4.8
            order += (self.side*(1,-1)[serial]>0)*1.1
        elif kind=='pit':
            order += abs(self.pitch-11.)*.55+abs(self.near-23.)*.11+abs(self.front-.6)*1.35
        elif kind=='long':
            order += (abs(self.near-68.)*.038+abs(self.range-153.)*.012+
                      abs(self.pitch-2.7)*.6+self.pan*1.6-abs(self.front)*2.8)
            keep &= (self.edge>22.)&(self.pan<1.34)&(self.steep<36.)&(self.near>37.)&(self.pitch<11.5)
        else:
            intent = {'front':(.76,.95),'side':(0.,.46),'away':(-.78,.08),'stand':(0.,.55)}
            direction,nearest = intent[style]
            if kind=='main':
                desired = {'front':1.75,'side':2.65,'away':2.1,'stand':6.6}[style]
                order += abs(self.front-direction)*2.8+abs(self.closest-nearest)*1.85
                if style!='stand':
                    order += np.maximum(0.,self.pitch-4.25)*2.46
                distance = 55. if style=='stand' else (29.,39.,48.)[serial%3]
            else:
                desired = {'low':1.12,'second':3.4,'cover':6.4}[kind]
                distance = {'low':36.,'second':54.,'cover':43.}[kind]
                if kind=='low':
                    # A severely foreshortened crane is not a low-angle
                    # alternative. Keep the already-solved main and cover.
                    keep &= self.pitch<16.
                    order += abs(self.front-direction)*1.13+np.maximum(0.,self.pitch-3.8)*2.4
                elif others:
                    f = self.front[others[-1]]
                    l = self.side[others[-1]]
                    order += np.maximum(0.,self.front*f+self.side*l+.17)*3.65
                    if kind=='second':
                        keep &= self.pitch<6.2
                        order += np.maximum(0.,self.pitch-4.15)*1.8
            order += abs(self.pitch-desired)*.92+abs(self.near-distance)*.041
        for other in others:
            dist = norm(self.eye-self.eye[other])
            keep &= dist > (5 if relax else 27 if kind=='long' else 19.)
            order += np.maximum(0.,50.-dist)*.028
        ok = np.flatnonzero(keep)
        order = ok[np.argsort(order[ok],kind='stable')]
        local = np.stack(np.meshgrid(*[[-.42,0.,.42]]*3),axis=-1).reshape(-1,3)
        local = local[np.any(local!=0,axis=1)]
        # Test one batch in score order, reusing the rejection set for
        # secondary posts. Dense tests are only needed for surviving eyes.
        for j in range(0,len(order),64):
            group = order[j:j+64]
            for sample in (self.subject[::4],self.subject,self.coarse[::5],self.coarse):
                if not len(group):break
                mask = self.track.obstruct(self.eye[group],sample).any(axis=1)
                self.rejected[group[mask]] = True
                group = group[~mask]
            for k in group:
                if k in self.clear:
                    return k
                eye = self.eye[k:k+1]
                if self.detail is None:
                    self.detail = detail_targets(self.track,self.a,self.b,self.pit)
                if self.track.obstruct(eye,eye+local).any():
                    self.rejected[k] = True
                    continue
                if kind in ('main','cover','pit','grid') and self.sections is None:
                    self.sections = cross_sections(self.track,self.a,self.b,self.pit,kind=='grid')
                if kind=='long' and self.tele is None:
                    self.tele = line_tests(self.track,self.a,self.b)
                for points in (self.detail,self.sections,self.tele if kind=='long' else None):
                    if points is None:continue
                    delta = (points-eye).astype('f')
                    depth = norm(delta)
                    if depth.min()<=5. or np.any(self.track.scene.run(
                        np.broadcast_to(eye,delta.shape).copy(),delta/depth[:,None],depth-.018,
                        output=1)['primID']>=0):
                        self.rejected[k] = True
                        break
                else:
                    self.clear.add(k)
                    return k
        return None

    def lens(self,index,size):
        return [*self.eye[index],size] if index is not None else [0.]*4

    def report(self,kind,index,info=''):
        if index is not None:
            self.track.table.append([self.track.code,self.a,self.b,kind,info,*self.eye[index],
                round(self.track.running(self.a,self.b),3),round(self.near[index],2),
                round(self.far[index],2),round(self.pitch[index],2),round(self.steep[index],2),
                round(self.pan[index],3),round(self.front[index],2),round(self.side[index],2)])


def primary(track,a,b,kind,serial,style):
    for raised in (False,True):
        view = Survey(track,a,b,pit=kind=='pit',raised=raised)
        k = view.select(kind,style=style,serial=serial)
        if k is not None:
            return view,k
    # At a sharp rise bounded by both catch fences and trees, a single
    # high pan can be preferable to a one- or two-second cut. It receives
    # the same road, roof and shoulder checks as a regular tripod.
    if kind!='grid' and (b-a<155 or track.running(a,b)<6.6):
        for raised in (False,True):
            view = Survey(track,a,b,pit=kind=='pit',raised=raised)
            view.rejected = (view.steep>62.)|(view.edge<6.25)|(view.pan>2.95)
            k = view.select(kind,style=style,serial=serial)
            if k is not None:
                return view,k
    return None,None


def key(code):
    return ord(code[0])*256+ord(code[1])


def alternates(view,base,used,style,low,long,grid=False):
    t,a,b = view.track,view.a,view.b
    if not grid:
        z = view.select('long',used,style)
        if z is not None:
            long.append([key(t.code),t.n,a,b,*base,*view.lens(z,1.51)])
            view.report('long',z)
            used = (*used,z)
    k = view.select('low',used,style)
    if k is None:
        k = view.select('low',used,style,relax=True)
    if k is None:
        if grid:
            raise ValueError((t.code,a,b,'no grid alternate'))
        return
    m = view.select('second',(*used,k),style)
    row = [key(t.code),-t.n if grid else t.n,a,b,*base]
    for which,i in [('low',k),('second',m)]:
        row.extend(view.lens(i,3.14 if grid else 1.69 if i is not None and view.near[i]>44. else 2.16))
        view.report(which,i)
    low.append(row)


def grid_for(track,low=None):
    zero = schedule[track.code][0]
    grid = np.zeros((384,4),'<f4')
    for serial,(a,b) in enumerate(grid_intervals(track.code)):
        style = 'front' if serial else 'away'
        view,k = primary(track,a,b,'grid',serial,style)
        if k is None:
            raise ValueError((track.code,a,b,'no grid post'))
        lens = view.lens(k,2.98 if serial else 4.45)
        grid[80+a-zero:80+b-zero] = lens
        view.report('grid',k)
        if low is not None:
            alternates(view,lens,(k,),style,low,[],True)
    return grid


def generate(track,out,main_only=False):
    def expose(a,b,kind):
        pit = kind=='pit'
        serial = len(takes)
        name,style = ('','front') if pit else theme(track,a,b,serial)
        view,k = primary(track,a,b,kind,serial,style)
        if k is None:
            # Last resort: an intervening bridge / steep bend may make one
            # uninterrupted sight line impossible. Split on a tangent and
            # avoid short cuts around the apex of a feature.
            if b-a<(48 if pit else 130):
                raise ValueError((track.code,a,b,'no clear '+kind+' post'))
            times = np.cumsum(1./track.speed[np.arange(a,b)%track.n])
            options = np.arange(max(1,len(times)*3//8),len(times)*5//8)
            score = abs(times[options]/times[-1]-.5)
            if not pit:
                score += abs(track.data[(options+a)%track.n,5])*2.2
                for metre,_,_ in heroes[track.code]:
                    score += np.maximum(0.,1.-abs((metre-a)%track.n-options)/46.)*.65
            mid = a+int(options[np.argmin(score)])
            expose(a,mid,kind)
            expose(mid%track.n if not pit else mid,(mid%track.n if not pit else mid)+b-mid,kind)
            return
        lens = view.lens(k,2.469 if pit else (2.16,2.32,1.92,2.58,2.22)[serial%5])
        stations = np.arange(a,b)%track.n
        track.angle[int(pit),stations] = lens
        view.report(kind,k,name+' '+style)
        if not pit:
            takes.append((a,b))
            m = view.select('cover',(k,),style)
            if m is None:
                m = view.select('cover',(k,),style,relax=True)
            if m is not None:
                track.angle[2,stations] = view.lens(m,2.32)
                view.report('cover',m)
            else:
                track.angle[2,stations] = lens
            if not main_only:
                alternates(view,lens,(k,) if m is None else (k,m),style,low,long)

    low,long,takes = [],[],[]
    track.angle.fill(0)
    track.table.clear()
    for a,b in camera_intervals(track):
        expose(a,b,'main')
    lo,hi = track.entry,track.exit
    steps = np.rint(np.linspace(lo,hi,round((hi-lo)/102.)+1)).astype(int)
    for a,b in zip(steps,steps[1:]):
        expose(a,b,'pit')
    assert np.min(track.angle[0,:,3])>1.
    assert np.min(track.angle[1,np.arange(lo,hi)%track.n,3])>1.
    assert sorted(takes)==list(intervals(track.angle[0]))
    grid = None if main_only else grid_for(track,low)
    if out is not None:
        track.angle.tofile(out/(track.code+'TV.bytes'))
        if grid is not None:
            grid.tofile(out/(track.code+'Grid.bytes'))
    return low,long,grid


def supplementary(track,out):
    """A separate replaylens.py invocation must not silently reuse stale TV cuts."""
    low,long,grid = generate(track,None)
    if (track.angle.tobytes()!=(out/(track.code+'TV.bytes')).read_bytes() or
        grid.tobytes()!=(out/(track.code+'Grid.bytes')).read_bytes()):
        raise ValueError('Regenerate '+track.code+' TV and Grid before surveying alternate lenses')
    return low,long


def merge(name,width,rows,out):
    original = np.fromfile(folder/name,'<f4').reshape(-1,width)
    keys = [key(c) for c in eifel_codes]
    others = original[~np.isin(original[:,0].astype(int)&65535,keys)]
    output = np.vstack([others,np.asarray(rows,dtype='<f4').reshape(-1,width)])
    assert output[:len(others)].tobytes()==others.tobytes()
    output.tofile(out/name)


def report(track,out):
    with (out/(track.code+'-posts.csv')).open('w',newline='') as f:
        w = csv.writer(f)
        w.writerow('code begin end type landmark x y z seconds near far pitch peak pan front side'.split())
        w.writerows(track.table)
    shots = np.array([r[8:16] for r in track.table if r[3]=='main'])
    print(track.code,len(shots),'takes (s) min/median/max',np.round(np.percentile(shots[:,0],[0,50,100]),2),
          'below 5°',sum(shots[:,3]<5),'of',len(shots),'median closest',round(float(np.median(shots[:,1])),2),flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--plan',action='store_true')
    parser.add_argument('--primary-only',action='store_true',help='provisional pass before the outfield export')
    parser.add_argument('--models',type=Path,default=models)
    parser.add_argument('--out',type=Path)
    args = parser.parse_args()
    if not args.plan and args.out is None:
        parser.error('Supply --out or --plan')
    if args.out is not None:
        args.out.mkdir(exist_ok=True,parents=True)
    low,long = [],[]
    for code in eifel_codes:
        track = Director(code,scene=(None,)*3 if args.plan else shared_scene(code,args.models,args.primary_only))
        if args.plan:
            for i,(a,b) in enumerate(camera_intervals(track)):
                print('%s %5d..%5d %.2fs'%(code,a,b,track.running(a,b)),*theme(track,a,b,i))
            continue
        extra,distant,_ = generate(track,args.out)
        low.extend(extra)
        long.extend(distant)
        report(track,args.out)
        print(code,len(extra),'alternate /',len(distant),'telephoto',flush=True)
    if not args.plan:
        merge('TVLow.bytes',16,low,args.out)
        merge('TVLong.bytes',12,long,args.out)


if __name__=='__main__':
    main()
