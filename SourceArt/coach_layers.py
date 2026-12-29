"""Bake road-car LODs from the measured Blender export. See detail.py.

The Python meshoptimizer wheel bundled for Blender lacks the selective seam
locks. Build just the simplifier of upstream v1.3 on first use and cache it
outside Assets. It is an offline dependency only. Original meshoptimizer
code and MIT license remain with the tool in .work.
"""
import ctypes
from functools import lru_cache
from hashlib import sha256
from pathlib import Path
import struct
import subprocess
import sys
from tempfile import TemporaryDirectory
from urllib.request import urlopen
import numpy as np
from detail import root,lib,opt,lod_vertex,levels

release="v1.3"
pinned={
    "LICENSE.md":"f03037ca7bad1e3eb7f4a63fa6084a8baabd5ba30d3c239a9a7f35705d873e26",
    "src/meshoptimizer.h":"e3688ef553f603391747895a5c221ef1528574cc7f8173782417a96cb531f61b",
    "src/simplifier.cpp":"719303b6970398631e30724e8eebc6cd2e7e08b67fe8ab7cbf7eecafdaa08616",
    "src/allocator.cpp":"d2cc48691fe2f4c6d097bf7a766389cfb7f83ca14a5f747e3944332656d02254",
}


@lru_cache(maxsize=1)
def simplifier():
    cache=root/'.work'/('meshoptimizer-'+release)
    cache.mkdir(exist_ok=True,parents=True)
    mac=sys.platform=="darwin"
    binary=cache/("simplifier.dylib" if mac else "simplifier.so")
    if not binary.exists():
        for item,digest in pinned.items():
            local=cache/Path(item).name
            if local.is_file() and sha256(local.read_bytes()).hexdigest()==digest:continue
            address="https://raw.githubusercontent.com/zeux/meshoptimizer/"+release+"/"+item
            with urlopen(address,timeout=40) as request:payload=request.read()
            if sha256(payload).hexdigest()!=digest:raise ValueError("Unexpected meshoptimizer source "+item)
            local.write_bytes(payload)
        with TemporaryDirectory(dir=cache) as work:
            output=Path(work)/binary.name
            subprocess.run(["c++","-dynamiclib" if mac else "-shared","-fPIC","-O3","-std=c++17",
                            "-DNDEBUG","-o",str(output),"simplifier.cpp","allocator.cpp"],cwd=cache,check=True)
            output.replace(binary)
    fn=ctypes.CDLL(str(binary)).meshopt_simplifyWithAttributes
    fn.argtypes=lib.meshopt_simplifyWithAttributes.argtypes
    fn.restype=ctypes.c_size_t
    return fn


# Explicit metre errors. Bound the actual output in object space as well:
# a tiny isolated lens or piece of trim can disappear even at low RMS error.
ABSOLUTE=4
PRUNE=8
PERMISSIVE=32
FIX=1
PROTECT_SEAM=2
PANELS={b'Paint',b'Wrap',b'Glass',b'Roof',b'DarkRoof',b'Factory',b'SideMirror',
        b'Contrast',b'Clear',b'ClearRed',b'Carbon'}
TRIM={b'Insignia',b'Decals',b'Badges',b'Weatherstrip'}
INSTRUMENTS={b'Dials',b'Telemetry',b'SweepA',b'SweepB'}

# Thin lamp surfaces can disappear behind a neighbouring cup even when
# both pieces meet the normal error budget. Only tighten apertures that
# failed the bilateral tests in Tests/LensGeometry.py.
LENS_PARTS={
    'Evo3':(b'Low',),'EvoX':(b'Low',),'Evo9Wide':(b'Stop',),'Prius':(b'Low',b'Stop',b'Cluster'),
    **{key:(b'Low',b'Cluster',b'Stop',b'Position',b'Back',b'ClearRed',b'Mirror',b'SideMirror')
       for key in ('Mazda787B','Ferrari499P','Porsche963')},
    **{key:(b'Low',b'Stop',b'Back',b'Indicator') for key in ('Z432','Z240')},
    'Abarth':(b'Cluster',), 'City':(b'Low',b'Cluster'),
    'FD':(b'PopLamp',b'LensMap'), 'Ferrari':(b'LED',b'Lamp'),
    'GT1':(b'Cluster',), 'Kenmeri':(b'Low',b'Cluster'),
    'LMP':(b'Cluster',), 'MR2':(b'Low',), 'R35':(b'Lamp',b'Brake'),
    'R8':(b'Low',), 'Stingray':(b'Low',), 'SVJ':(b'Low',),
    'Supra':(b'Low',b'Cluster'),'AMGGT':(b'Low',b'Cluster',b'Back'),
    'Altezza':(b'Low',b'Cluster'),
    'AMGGT16':(b'Low',b'Cluster',b'Position',b'Strip'),
    'LC500':(b'Low',b'Cluster',b'Back'),
    'SLS':(b'Low',b'Stop',b'Back',b'Strip',b'Position'),
    'GRYaris':(b'Low',b'Cluster',b'Position'),
    'MustangGT3':(b'Low',b'Cluster',b'Back'),
    'M4GT3':(b'Low',b'Cluster'),
    'MaseratiGT3':(b'Low',b'Cluster',b'Back'),
    'AMGGT3':(b'Low',b'Cluster',b'Back'),
    'SupraGT300':(b'Low',b'Cluster'),
    'CorvetteGT3':(b'Low',b'Cluster',b'Back'),
    'FerrariGT3':(b'Low',b'Cluster',b'Back'),
    'GT3RS':(b'Low',b'Cluster',b'Back',b'Position'),
    'M3Comp':(b'Low',b'Cluster',b'Back',b'Position'),
    # The 930 has two near-coincident atlas layers. If the outer layer
    # collapses, the exposed inner UVs light the wrong part of the atlas.
    'Turbo':(b'LensMap',)
}
BEZELS={
    'Evo9Wide':((b'Trim',b'Back',b'Indicator'),.012,.003),
    'Prius':((b'Cup',b'Pressed'),.005,.008),
    **{key:((b'Cup',b'Wrap',b'Trim'),.009,.006) for key in ('Mazda787B','Ferrari499P','Porsche963')},
    **{key:((b'Metal',b'Trim',b'Paint'),.024,.003) for key in ('Z432','Z240')},
    # Occluding material keys, search radius and anchor spacing in metres.
    'GRYaris':((b'Cup',b'Trim'),.011,.005),
    'MustangGT3':((b'Trim',b'Wrap'),.012,.005),
    'M4GT3':((b'Cup',b'Trim'),.011,.006),
    'MaseratiGT3':((b'Trim',b'Wrap'),.009,.005),
    'AMGGT3':((b'Cup',b'Trim'),.012,.006),
    'SupraGT300':((b'Cup',b'Trim'),.011,.006),
    'CorvetteGT3':((b'Cup',b'Wrap'),.011,.004),
    'FerrariGT3':((b'Cup',b'Wrap'),.012,.005),
    'GT3RS':((b'Cup',b'Trim'),.012,.005),
    'M3Comp':((b'Cup',b'Trim',b'Paint'),.011,.005),
    'City':((b'Contrast',),.011,.006),
    'Ferrari':((b'Interior',b'Metal'),.011,.004),
    'R35':((b'Metal',),.023,.009),
    'R8':((b'Cup',b'Metal'),.011,.006),
    'Stingray':((b'Trim',b'Metal'),.023,.006),
    'SVJ':((b'Metal',b'Carbon'),.011,.004),
    'Supra':((b'Trim',b'Cup'),.012,.007),
    'AMGGT':((b'Cup',b'Trim'),.012,.005),
    'AMGGT16':((b'Cup',b'Trim'),.012,.005),
    'Altezza':((b'Metal',),.008,.005),
    # Include the roof lip over the high stop and rear reverse apertures.
    'SLS':((b'Trim',b'Paint'),.087,.0025),
    'LC500':((b'Cup',b'Trim',b'Carbon'),.011,.004)
}


def aperture_edges(name,pieces):
    if name not in BEZELS:return {}
    from scipy.spatial import cKDTree
    targets,radius,spacing=BEZELS[name]
    lamps=[]
    for ob,mat,pivot,v,ix in pieces:
        key=mat.split(b'@')[0]
        if key not in LENS_PARTS[name] or ob.startswith(b'Lift'):continue
        # The R35's tail has a separate emissive cover. Its rear bracket
        # does not need the constraints of a recessed front projector.
        if name=='R35' and key==b'Brake':continue
        xyz=v['p']+pivot
        lamps.extend((xyz,xyz[ix].reshape(-1,3,3).mean(axis=1)))
    tree=cKDTree(np.concatenate(lamps))
    locks={}
    for i,(ob,mat,pivot,v,ix) in enumerate(pieces):
        if mat.split(b'@')[0] not in targets or ob.startswith(b'OEM'):continue
        xyz=v['p']+pivot
        d=tree.query(xyz,distance_upper_bound=radius)[0]
        near=np.flatnonzero(d<radius)
        if not len(near):continue
        # Keep just one original corner per cell, not the whole assembly.
        cells=np.rint(xyz[near]/spacing).astype('i4')
        take=np.unique(cells,axis=0,return_index=True)[1]
        locks[i]=near[take]
    if name in ('Altezza','GRYaris'):
        # Keep the pipe's rolled metal return and matte bore joined while
        # simplifying them independently. No change to pre-split masters.
        rings=[(i,np.ascontiguousarray(v['p']).view('V12').ravel())
               for i,(ob,mat,org,v,ix) in enumerate(pieces)
               if ob in (b'Shell Exhaust',b'Shell Seal')]
        if len(rings)==2:
            rim=np.intersect1d(rings[0][1],rings[1][1])
            for i,xyz in rings:
                x,y,z=pieces[i][3]['p'].T
                # The angled GR tip has a split normal at the turned hem.
                tip=(z< -1.838)&(np.hypot(abs(x)-.527,y-.255)>.0553)&(np.hypot(abs(x)-.527,y-.255)<.05595) if name=='GRYaris' else False
                locks[i]=np.flatnonzero(np.isin(xyz,rim)|tip)
    if name=='Altezza':
        # The door seams are 4–5 mm wide. Reducing the surrounding paint
        # separately could open a slit to the cockpit at any race distance.
        # Keep the shared stamped corner on both sides of the rubber seal.
        entries=[]
        for i,(ob,mat,pivot,v,ix) in enumerate(pieces):
            if not ob.startswith(b'Shell') or mat not in (b'Paint',b'Trim'):continue
            p=v['p']+pivot
            x,y,z=p.T
            edges=(np.abs(z+.304)<.024)|((z>.656)&(z<.771))|(y<.294)
            edges|=np.abs(z+np.interp(y,[.27,.46,.53,.71,.87],[.928,.945,.987,1.188,1.283]))<.040
            take=np.flatnonzero(edges&(np.abs(x)>.773)&(y>.227)&(y<.898)&(z>-1.30)&(z<.780))
            entries.append((i,take,np.ascontiguousarray(p[take],'<f4').view('V12').ravel()))
        assert len(entries)==2
        cut=np.intersect1d(entries[0][2],entries[1][2])
        for i,take,ids in entries:
            locks[i]=take[np.isin(ids,cut)]
    return locks


def decimate(dest,ix,p,a,weights,lock,error,prune):
    options=ABSOLUTE|PERMISSIVE|(PRUNE if prune else 0)
    return simplifier()(dest.ctypes.data,ix.ctypes.data,len(ix),p.ctypes.data,len(p),12,
        a.ctypes.data,a.strides[0],weights.ctypes.data,len(weights),lock.ctypes.data,
        3*30,error,options,None)


def packed(v,indices):
    # Cache-local triangles and first-use vertex order. Keep every selected
    # corner's own point, colour, UV island and split normal as a unit.
    order=np.empty(len(indices),'u4')
    opt.optimize_vertex_cache(order,indices,vertex_count=len(v))
    ids,first,rev=np.unique(order,return_index=True,return_inverse=True)
    remap=np.argsort(first)
    return v[ids[remap]],np.uint32(np.argsort(remap)[rev.ravel()])


def gt2016_part(v,faces,mat,tier,bezel):
    # Set local thresholds for the body and dense real radiator mesh.
    # The GT's 72k original intake lattice must remain readable up
    # close. At distance its tiny webs should not cost 70k triangles.
    mm,w={
        b'Paint':((.67,1.34,2.35),(.102,.088,.073)),
        b'Trim':((1.65,2.92,5.1),(.017,.011,.009)),
        b'Cup':((1.11,2.33,4.55),(.023,.017,.010)),
        b'Cluster':((.91,1.85,3.21),(.033,.022,.015)),
        b'Strip':((.91,1.81,2.63),(.031,.018,.013))
    }[mat]
    pos=np.ascontiguousarray(v['p'],'f4')
    attrs=np.ascontiguousarray(v['n'],'f4')
    weights=np.full(3,w[tier],'f4')
    lock=np.zeros(len(v),np.uint8)
    ext=np.r_[pos.argmin(axis=0),pos.argmax(axis=0)]
    lock[ext]=FIX
    if bezel is not None:lock[bezel]=FIX
    ix=np.ascontiguousarray(faces.ravel(),np.uint32)
    out=np.empty_like(ix)
    count=decimate(out,ix,pos,attrs,weights,lock,mm[tier]*.001,False)
    if count<3 or count>=len(ix)*.925:return v,faces
    if not np.isin(ext,out[:count]).all():return None
    return packed(v,out[:count])

def reduce_part(v,original,mat,ob,tier,name,bezel=None):
    if name=='AMGGT16' and mat in (b'Paint',b'Trim',b'Cluster',b'Strip',b'Cup'):
        packet=gt2016_part(v,original,mat,tier,bezel)
        if packet is not None:return packet
    key=mat.split(b'@')[0]
    if key in INSTRUMENTS or ob.endswith(b'Needle') or len(v)<85 or len(original)<3*50:
        return v,original
    wheel=ob.startswith(b'OEM')
    panel=key in PANELS
    cabin=key in (b'Interior',b'Hand',b'Suit') or ob.startswith((b'Steering',b'Cabin'))
    rubber=wheel and key in (b'Rubber',b'WheelSkin')
    decals=key in TRIM or ob.startswith(b'Plate')
    # The small numbers are physical displacement targets in metres. Coated
    # surfaces receive a stronger normal term so a highlight cannot spread
    # from a small turned edge across an entire door or rear deck.
    if panel or decals:
        error=(.00039,.00108,.00243)[tier];normal=(.214,.187,.166)[tier]
    elif cabin and not (name=='Ferrari' and not wheel):
        error=(.0038,.0091,.018)[tier];normal=(.014,.011,.008)[tier]
    elif rubber:
        error=(.0019,.0037,.007)[tier];normal=(.008,.006,.004)[tier]
    elif wheel:
        error=(.0017,.0037,.0075)[tier];normal=(.024,.022,.013)[tier]
    else:
        error=(.00107,.00232,.00495)[tier];normal=(.082,.071,.049)[tier]
    if name=='GRSupra':
        if key==b'Paint':
            error=(.00069,.00158,.00351)[tier]
            normal=(.105,.085,.075)[tier]
        if key==b'Disc':error*=(1.72,2.4,2.6)[tier]
        if key==b'Trim' and not wheel:error*=(1.20,1.33,1.37)[tier]
        if key==b'Cluster':error=(.0008,.0016,.0025)[tier]
        if key==b'Exhaust':error=(.00057,.0012,.0024)[tier]
    # Keep the shoulder of the GR Yaris tyre and reduce the drilled discs.
    if name=='GRYaris' and wheel and key in (b'Rubber',b'Disc'):
        # Keep enough of the drilled annulus to remain circular at the
        # Field tier. Pinning its boundary would retain every drill wall.
        error*=(1.95,1.85,1. if key==b'Disc' else 1.48)[tier]
        normal*=.53
    if key in (b'Trim',b'Metal',b'Disc') and not wheel and len(original)>3*30000:normal*=.52
    # These race kits have dense UV seams on the undertray, tub and
    # air ducts. Keep the positions and normals of the shell and lamps
    # tighter than the small hidden fasteners. Preserve tyre shoulders.
    gt=name in ('MustangGT3','M4GT3','MaseratiGT3','AMGGT3','SupraGT300','CorvetteGT3','FerrariGT3','GT3RS','M3Comp','Mazda787B','Ferrari499P','Porsche963')
    if gt:
        if key==b'Clear' and name in ('FerrariGT3','CorvetteGT3'):
            # Tail faces are separated by as little as 1.6 mm at the lip.
            # Keep the transparent outer cuts at full precision in motion.
            return v,original
        if wheel and key in (b'Disc',b'Rotor') and len(original)<=3*900:
            # A 48-sided annulus has few corners to spare. Dropping a
            # single edge here was enough to create a 3 mm pulse.
            return v,original
        if key==b'Carbon' and name in ('GT3RS','M3Comp'):
            # Preserve the thin wing and diffuser outlines while reducing
            # the minute weave relief and hidden underside geometry.
            error=(.00118,.00282,.00565)[tier];normal=(.083,.062,.043)[tier]
        elif key in (b'Wrap',b'Paint'):
            error=(.00076,.00185,.0042)[tier];normal=(.149,.119,.093)[tier]
        elif wheel and rubber:
            error=(.00142,.0023,.0043)[tier];normal=.009
        elif wheel:
            error*=1.48;normal*=.58
        elif cabin:
            error*=2.06;normal*=.409
        elif key==b'Cup' and name in ('Mazda787B','Ferrari499P','Porsche963','CorvetteGT3','FerrariGT3','AMGGT3','M3Comp'):
            # The socket lips sit close to a small recessed diode plate.
            # Their occlusion changes if they use the undertray tolerance.
            error=min(error,(.00044,.00081,.00136)[tier])
            normal=.065
        elif key in (b'Trim',b'Metal',b'Exhaust',b'Cup'):
            normal*=.27;error*=2.07
    # Keep the exposed inner shell, thin grille webs and open spokes
    # from collapsing into the next depth layer behind a window or duct.
    # Match exact materials, leaving lamps and all other vehicles alone.
    if name=='CorvetteGT3':
        if mat==b'Interior@CorvetteGT3_12':error*=(0.45,0.37,0.196)[tier]
        elif mat==b'Trim':error*=(1,0.85,0.59)[tier]
    elif name=='SupraGT300':
        if mat in (b'Interior@SupraGT300_3',b'Interior@SupraGT300_8',b'Interior@SupraGT300_9'):error*=(0.72,0.57,0.45)[tier]
        elif mat in (b'Trim@SupraGT300_3',b'Trim@SupraGT300_2',b'Trim@SupraGT300_0'):error*=(0.65,0.68,0.7)[tier]
        elif mat==b'Wrap@SupraGT300_4':error*=(0.75,0.72,0.66)[tier]
    elif name=='FerrariGT3':
        if mat==b'Wrap@FerrariGT3_16':error*=(1,1,0.93)[tier]
        elif mat==b'Trim@FerrariGT3_15':error*=(1,1,0.58)[tier]
    elif name=='M3Comp':
        if mat==b'Interior':error*=(0.86,0.62,0.35)[tier]
        elif mat==b'Carbon':error*=(1,1,0.94)[tier]
    elif name=='GT3RS':
        if mat==b'Trim':error*=(1,0.9,0.68)[tier]
        elif mat==b'Paint':error*=(1,0.97,0.8)[tier]
        elif mat==b'Rim':error*=(1,0.94,0.8)[tier]

    # Retain all four projector rims on the 787B and the tiny 499P
    # sockets. The exposed diffuser webs permit more reduction than paint.
    if name=='Mazda787B':
        if key in (b'Metal',b'Trim'):error*=(.79,.59,.39)[tier]
    if name=='Ferrari499P':
        if key==b'Wrap':error*=(.84,.83,.80)[tier]
        elif key==b'Trim':error*=(.83,.74,.67)[tier]
        elif key==b'Carbon':error*=(1.29,1.35,1.48)[tier];normal*=.67
    if name=='Porsche963':
        if key==b'Carbon':error*=(2.27,2.12,2.29)[tier];normal*=.39
        if key==b'Cup':error*=(2.12,2.27,2.57)[tier];normal*=.57
    optic=key in LENS_PARTS.get(name,())
    if optic:
        if len(original)<=3*500:return v,original
        error=min(error,(.00027,.00049,.00078)[tier])
        normal=max(normal,.079)
        if gt and name!='Ferrari499P' and len(original)>3*6000:
            error=(.00044,.00083,.00157)[tier]
            normal=(.073,.062,.056)[tier]
    p=np.ascontiguousarray(v['p'],'f')
    ix=original
    # The 458 export carries both windings of opaque panels. The shader
    # shades both sides already. Keep the first matching triangle.
    if name=='Ferrari' and key not in (b'Glass',b'Clear',b'ClearRed'):
        error*=.72
        ids=np.unique(p.view('V12').ravel(),return_inverse=True)[1]
        tri=np.sort(ids[ix].reshape(-1,3),axis=1).astype('u4')
        keep=np.unique(tri.view('V12').ravel(),return_index=True)[1]
        ix=ix.reshape(-1,3)[np.sort(keep)].ravel()
    lock=np.zeros(len(v),'u1')
    if b'@' in mat:
        a=np.ascontiguousarray(np.hstack([v['n'],v['uv']]),'f')
        w=np.float32([normal]*3+[.114 if panel else .042]*2)
        if gt and not panel and not decals and not optic:
            w[3:]=.007 if wheel or cabin else .014
        if name=='GRSupra':w[3:]=.015 if wheel else .006 if cabin else .036
        _,where,keys=np.unique(p.view('V12').ravel(),return_index=True,return_inverse=True)
        difference=np.abs(v['uv']-v['uv'][where[keys]])
        seam=.0
        if gt and not decals:
            if key in (b'Wrap',b'Paint'):seam=.000018
            elif not optic and not panel:seam=(.008,.042,.183)[tier]
        if name=='GRSupra':seam=.017 if cabin else .002
        lock[(difference>seam).any(axis=1)]=PROTECT_SEAM
    else:
        a=np.ascontiguousarray(v['n'],'f')
        w=np.float32([normal]*3)
        if name=='M3Comp' and key in (b'Trim',b'Rim'):
            # These enamel faces are nearly coplanar. Keep lettering on
            # the nose and boot up close, then the four original colour
            # sectors and circular boundaries when too small to read.
            x,y,z=p.T
            if key==b'Trim':
                plaque=(abs(x)<.042)&(((z>1.954)&(z<2.033)&(abs(y-.756)<.024))|
                                       ((z< -2.281)&(abs(y-.934)<.036)))
            else:plaque=(np.hypot(y,z)<.033)&(abs(x)>.062)
            u,vv=(v['uv']-.5).T
            r=np.hypot(u,vv)
            if tier==0 and key==b'Trim':lock[plaque]=FIX
            else:
                stations=(16,16,8)[tier]
                phase=np.arctan2(vv,u)*(.5*stations/np.pi)
                spoke=np.abs(phase-np.rint(phase))<.072
                border=((r>.31)&(r<.324))|((r>.493)&(r<.501))
                lock[plaque&((r<.001)|(border&spoke))]=FIX
    extremes=np.r_[p.argmin(axis=0),p.argmax(axis=0)]
    lock[extremes]=FIX
    disc=name=='M3Comp' and wheel and key==b'Disc'
    if gt and (rubber or wheel and key==b'Rim' or disc):
        # Measure both shoulders around the circumference to limit radial
        # pulses at Field distance. Never alter source tread coordinates.
        stations=(72,52,48)[tier] if rubber else (48,44,40)[tier]
        if disc:stations=68
        angle=np.arange(stations)*2*np.pi/stations
        radius=p[:,1:]@np.float32([np.sin(angle),np.cos(angle)])
        for slope in (-1.7,0,1.7):
            lock[(radius+slope*p[:,:1]).argmax(0)]=FIX
    if bezel is not None:lock[bezel]=FIX
    faces=ix.reshape(-1,3)
    # The GT3 RS has an independent, thin spun barrel. Its two lips
    # survive an outline lock but losing the intervening long faces lets
    # light through to the back of the tyre at oblique angles.
    if name=='GT3RS' and tier>0 and wheel and key==b'Rim':
        radial=np.linalg.norm(p[:,1:],axis=1)
        barrel=(np.ptp(p[faces,0],axis=1)>.075)&(radial[faces].min(1)>.220)
        lock[faces[barrel].ravel()]=FIX
    if panel or key==b'Trim' and not wheel:
        other=faces[:,[1,2,0]]
        spread=np.max(np.sum((v['n'][faces]-v['n'][other])**2,axis=2),axis=1)
        span=np.max(np.sum((p[faces]-p[other])**2,axis=2),axis=1)
        limit=(.032,.067,.118)[tier]*(1 if panel else 1.55)
        lock[faces[spread*span>limit**2].ravel()]=FIX
    dest=np.empty(len(ix),'u4')
    n=decimate(dest,ix,p,a,w,lock,error,not (panel or optic))
    def lost_edge():
        if not n:return True
        q=p[dest[:n]]
        return any(np.max(np.abs(fn(p,axis=0)-fn(q,axis=0)))>.000028 for fn in (np.max,np.min))
    if lost_edge():
        # At isolated pieces even a locked tip can lose all its triangles.
        # Keep its incident faces and switch off disconnected-part pruning.
        lock[faces[np.isin(faces,extremes).any(axis=1)].ravel()]=FIX
        n=decimate(dest,ix,p,a,w,lock,error,False)
        if lost_edge():return v,original
    if not n or n>=len(original)*(.785 if panel else .935):return v,original
    return packed(v,dest[:n])


def write_part(f,v,indices):
    assert len(indices)>0 and not len(indices)%3 and indices.max()<len(v)
    # SNorm16 preserves reflection normals. UNorm16 keeps a UV within
    # 1/32 texel at 4096 pixels. Repeating atlases retain full float UVs.
    compact=bool(v['uv'].min()>=0 and v['uv'].max()<=1)
    raw=np.zeros(len(v),lod_vertex[compact])
    raw['p']=v['p']
    raw['n'][:,:3]=np.rint(np.clip(v['n'],-1,1)*32767.)
    raw['rgba']=v['rgba']
    raw['uv']=np.rint(v['uv']*65535.) if compact else v['uv']
    f.write(struct.pack('<iiI',len(v),len(indices)//3,compact))
    f.write(raw.tobytes())
    f.write(indices.astype('<u2' if len(v)<=65535 else '<u4',copy=False).tobytes())


def bake(name,pieces,package):
    bezels=aperture_edges(name,pieces)
    stats=[sum(len(t[-1])//3 for t in pieces)]
    previous=[len(p[-1]) for p in pieces]
    package.mkdir(exist_ok=True,parents=True)
    for tier,label in enumerate(levels):
        total=0
        path=package/(name+label+'.sgmesh')
        with path.open('wb') as f:
            f.write(b'SGD1'+struct.pack('<i',len(pieces)))
            for i,(ob,mat,org,v,ix) in enumerate(pieces):
                # Keep only the preceding tier of the offending aperture or
                # its bezel. Reuse the existing mesh through the SGD1 marker.
                # These four exact surfaces lost visibility or atlas placement
                # on one side in the frontal and 29-degree LensGeometry casts.
                if (name,label,mat) in (
                    ('Altezza','Field',b'Exhaust'),
                    ('GRYaris','Field',b'Cup'),
                    ('MaseratiGT3','Tour',b'Trim@MaseratiGT3_38'),
                    ('MustangGT3','Field',b'Low@MustangGT3_52'),
                    ('M4GT3','Field',b'Cluster@M4GT3_18')):
                    a,b=v,ix
                else:
                    a,b=reduce_part(v,ix,mat,ob,tier,name,bezels.get(i))
                for title in (ob,mat):f.write(struct.pack('<H',len(title))+title)
                f.write(struct.pack('<fff',*org))
                if len(b)>=previous[i]*.91:
                    f.write(struct.pack('<ii',0,0))
                else:
                    write_part(f,a,b)
                    previous[i]=len(b)
                total+=previous[i]//3
        stats.append(total)
    print(name,*stats,flush=True)
