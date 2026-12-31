"""Compile the user's SimGT meshes and surface inputs into independently checked GPU blocks."""
import collections
import ctypes
import struct
import sys
import hashlib
import importlib.metadata
import re
import shutil
import tempfile
from pathlib import Path
import numpy as np
from PIL import Image, ImageFont, ImageDraw
import zstandard as zstd
from mesh import ASSETS, mesh, vehicle
import plates

# The vertex shader reads the fourth byte of the packed normal as the material ID.
VERTEX = np.dtype([("xyz","<3f"),("normal","3i1"),("mat","u1"),("rgba","4u1"),("uv","<2f2")])
WORLD = dict(Asphalt=1, Field=2, Gravel=3, Paddock=4, Grove=5, Crowd=6, Branch=7,
             Mesh=8, Window=9, Water=10, Strait=10, Mark=11, Kerb=12, Light=13,
             Uniform=14, CurtainWall=15, CityWall=16, MetroPanel=17, Landmark=18,
             Batten=19, Reflector=30, LampGlass=31, Concrete=32, SuiteGlass=33,
             Turf=2, Escarpment=3)
CAR = dict(Paint=20, Factory=20, Glass=21, Mirror=21, SideMirror=21, Metal=22,
           Rim=22, RoundStop=23, FogRear=23, Clear=24, Projector=24, Rubber=25,
           Carbon=26, Indicator=27, Number=28)
MAPS = ["asphalt_track.jpg", "grass_ground.jpg", "sandy_gravel.jpg", "asphalt_pit_lane.jpg",
        "Grove.png", "Spectators.png", "CanopyGrove.png", "CityLetters.png", "concrete_wall_004.jpg", "concrete_floor_02.jpg"]
STUDIOS = ("Atelier","Pavilion","TunerBay")
STUDIO = dict(Floor=1,StudioGlass=2,Brushed=3,StudioLight=4,Tube=5,Display=6,Panorama=7,SoftBox=8,Ash=9,Alloy=10,Terrace=11)
# Independent visibility flags from original RoadCar.Fit. Packed as body
# sections rather than silently showing every competing part together.
BODY_BASE=16; LOWER_BASE=256; PLATE_GROUP=512
CHUNK_TRIANGLES = 512

def roster():
    # The managed model index is persistent. File order in a content pack
    # is arbitrary. The native loader binds both by the original file key.
    return sorted(path.name.removesuffix("Field.sgmesh")
                  for path in (ASSETS/"Models").glob("*Field.sgmesh"))


def imported_tag(car,p):
    # Exact measured islands from RoadCar.ImportedTag (source parts unchanged).
    return p.name in ("Plate","Front registration","Original plate") or (p.name=="Shell Decals" and car in ("Supra","Altezza","LC500","GRYaris","AMGGT16")) or p.material in (
        "Trim@Turbo_4","Decals@Trueno_20","Decals@NSX_3","Decals@Stingray_18","Decals@Elise_1","Decals@Swift_0","Decals@City_7","Decals@E30_7","Decals@R8_2","Decals@Yaris_18")

def body_flags(car,p):
    stock=p.material=="Factory" or p.material.startswith("Factory@") or p.material in ("FactoryBase","StopBar") or p.name=="Wing badge"
    return (int(stock)|2*int(p.name=="Spoiler")|4*int(p.name=="Blade")|8*int(p.name=="Splitter")|
            16*int(p.name.startswith("Hardtop "))|32*int(p.material=="Badges@FerrariGT3_7")|64*int(imported_tag(car,p)))

def scene_sections(block):
    names=roster(); kits=collections.defaultdict(list)
    for p in mesh("RoadKits"):
        car,k=p.name.rsplit("-",1);kits[car].append((int(k),p))
    if set(kits)!=set(names) or any({k for k,_ in v}!=set(range(1,7)) for v in kits.values()):raise ValueError("Original lower aero inventory")
    if not 1<=len(names)<=128: raise ValueError("Unsupported fleet size")
    for slot,name in enumerate(names):
        key=name.encode("ascii")
        if len(key)>23: raise ValueError(name)
        tour=vehicle(name,"Tour")
        field=mesh(name+"Field",tour)
        for lod,parts in enumerate((tour,field)):
            pivots=[]
            for i in range(4):
                pivot,={p.pivot for p in parts if p.name.startswith("OEM"+str(i))}
                pivots.extend(pivot)
            part=slot*2+lod
            block(6,part,struct.pack("<24s12f",key,*pivots))
            yield part,name+(" Field" if lod else " Tour"),parts,name,kits[name] if not lod else []



def terrain_order(vertices, faces):
    """Group nearby triangles before taking 512-triangle visibility bounds."""
    import meshoptimizer as opt
    from meshoptimizer.simplifier import lib

    # The project wheel exposes this official C entry point without a Python
    # wrapper. Keep the vertex stream intact, including seams and normals.
    index = np.ascontiguousarray(faces, dtype=np.uint32).ravel()
    positions = np.ascontiguousarray(vertices["xyz"], dtype=np.float32)
    ordered = np.empty_like(index)
    spatial = lib.meshopt_spatialSortTriangles
    ptr, size = ctypes.c_void_p, ctypes.c_size_t
    spatial.argtypes = [ptr, ptr, size, ptr, size, size]
    spatial.restype = None
    spatial(ordered.ctypes.data, index.ctypes.data, index.size,
            positions.ctypes.data, len(positions), positions.strides[0])
    remap = np.empty(len(vertices), dtype=np.uint32)
    count = opt.optimize_vertex_fetch_remap(remap, ordered, vertex_count=len(vertices))
    result = np.empty(count, dtype=vertices.dtype)
    used = remap < count
    result[remap[used]] = vertices[used]
    return result, remap[ordered].reshape(-1,3)


def fit_access_roads(p):
    """Same authored quad rejection and anchored-join repair as AccessRoads.Fit.

    Only scenery Paddock parts named Access roads. The coordinates, triangle
    winding, UVs, and real simulation contact surface are never changed.
    """
    if p.material != "Paddock" or not p.name.endswith("Access roads"):
        return p
    n=len(p.xyz)
    if n%4 or n>65535 or len(p.faces)!=n//2:
        return p
    f=p.faces.reshape(-1,6)
    if not np.array_equal(f>>2,np.broadcast_to(np.arange(n//4)[:,None],f.shape)):
        return p
    x=p.xyz.reshape(-1,4,3)
    a,b,c,d=x.transpose(1,0,2)
    def grade(v,limit):
        return v[...,1]**2<=limit*limit*(v[...,0]**2+v[...,2]**2)
    good=grade(a-b,.207)&grade(c-d,.207)&grade(a-d,.323)&grade(b-c,.323)
    if good.all() or not good.any():return p
    j=1
    while j<len(good)-1:
        if not good[j-1] or good[j]:
            j+=1;continue
        end=j
        while end<len(good) and not good[end]:end+=1
        if end==len(good):break
        anchored=end-j<=4
        for i in range(j,end+1):
            if not anchored:break
            anchored=(np.sum((d[i-1]-a[i])**2)<.0001 and
                      np.sum((c[i-1]-b[i])**2)<.0001)
            if i==end:break
            anchored=anchored and (grade(a[i]-b[i],.262) and grade(c[i]-d[i],.262)
                and grade(a[i]-d[i],.323) and grade(b[i]-c[i],.323)
                and grade(a[i]+b[i]-(c[i]+d[i]),.224))
        if anchored:good[j:end]=True
        j=end+1
    if good.all():return p
    used=np.repeat(good,4)
    faces=((f[good]&3)+4*np.arange(good.sum())[:,None]).reshape(-1,3)
    return p._replace(xyz=p.xyz[used],normals=p.normals[used],color=p.color[used],
                      uv=p.uv[used],faces=faces.astype(p.faces.dtype))

def world_kind(p):
    mat=p.material
    if mat=="Field" and p.name.endswith("Runoff turf"):mat="Turf"
    if mat=="Light":
        if p.name.endswith("Guide markers"):mat="LampGlass"
        elif p.name.endswith("light guides"):mat="Batten"
        elif p.name.endswith("Edge studs") or "Ramp delineators" in p.name:mat="Reflector"
    return WORLD.get(mat,0)

def city_distance(p,kind):
    # Only the authored Tokyo skyline, skyline structures and podiums get
    # the far-cull range. The full-resolution garage/crowd/trees stay local.
    return kind in (15,16,18) or any(s in p.name for s in
        ("Ward ", "Ward •", "Azabu ", "Akabanebashi •", "Furukawa •","Tokyo Tower"))

def groups(parts, car=False, *, car_name=None, studio=False, manual=None):
    buckets = collections.defaultdict(list)
    for p in parts:
        if not car and not studio:p=fit_access_roads(p)
        kind = STUDIO.get(p.material,0) if studio else CAR.get(p.material,19) if car else world_kind(p)
        # Most dashboard geometry is invisible from the three exterior views.
        if car and p.material in ("Dials", "Telemetry", "Number"):
            continue
        v = np.empty(len(p.xyz), VERTEX)
        v["xyz"] = p.xyz + p.pivot
        v["normal"] = np.clip(np.rint(p.normals*127), -127, 127)
        v["mat"] = kind
        v["rgba"] = p.color
        v["uv"] = p.uv
        if studio:
            buckets[0].append((v,p.faces));continue
        if car:
            wheel = (1+int(p.name[3])) if p.name.startswith("OEM") else 0
            if wheel and (p.material in ("Caliper","FixedBobbins") or p.material.startswith(("Caliper@","FixedBobbins@")) or p.name=="Caliper" or p.name.endswith(" Caliper")):
                wheel += 4
            flags=body_flags(car_name,p) if car_name and not wheel else 0
            buckets[manual if manual is not None else BODY_BASE+flags if flags else wheel].append((v, p.faces))
            continue
        if p.material in ("Ranges","Strait") or (p.material == "Field" and "landscape" in p.name):
            # Keep the original outer extent for the distance test. A smaller
            # cell here would remove distant terrain visible on the horizon.
            buckets[(0,-100001 if p.material=="Ranges" else -100002 if p.material=="Strait" else -100000)].append(terrain_order(v,p.faces))
            continue
        # Keep all triangles belonging to a road strip exact. Only spatially
        # index their draw ranges. A cell may extend beyond its nominal bounds.
        center = p.xyz[:,[0,2]][p.faces].mean(1)
        cell = np.floor(center / 72).astype(int)
        keys = cell[:,0]*256+cell[:,1]
        order = np.argsort(keys, kind="stable")
        for indices in np.split(order, np.nonzero(np.diff(keys[order]))[0]+1):
            used, remap = np.unique(p.faces[indices].ravel(), return_inverse=True)
            # People use their own fading pass (no discard in road shading).
            # The city skyline stays visible without extending the costly
            # near-detail draw range on every layout.
            layer=3 if kind==14 else 4 if city_distance(p,kind) else 2 if kind==8 else int(kind in (5,6,7))
            buckets[(layer,int(keys[indices[0]]))].append((v[used], remap.reshape(-1,3)))
    for key, entries in sorted(buckets.items()):
        vv, ii, n = [], [], 0
        for v, f in entries:
            vv.append(v)
            ii.append(f.astype(np.uint32)+n)
            n += len(v)
        v = np.concatenate(vv)
        f = np.concatenate(ii)
        # Independently addressable 16-bit sections. Remap only when necessary.
        if n <= 65535:
            yield key if car or studio else 10+int(key[0]), v, f.astype("<u2")
        else:
            for i in range(0,len(f),21000):
                used,idx = np.unique(f[i:i+21000].ravel(),return_inverse=True)
                yield key if car or studio else 10+int(key[0]), v[used], idx.astype("<u2")


def fonts():
    # Two 64 px ASCII atlases with baseline and advance information.
    img = Image.new("L",(1024,768))
    draw = ImageDraw.Draw(img)
    advance = bytearray()
    for face,name in enumerate(["Barlow-SemiBold","BarlowCondensed-BoldItalic"]):
        font = ImageFont.truetype(str(ASSETS/"Style"/(name+".ttf")),48)
        for i in range(96):
            xy = ((i%16)*64+6, (face*6+i//16)*64+49)
            draw.text(xy,chr(32+i),font=font,anchor="ls",fill=255)
            advance += struct.pack("<f",font.getlength(chr(32+i)))
    return bytes(advance)+img.tobytes()


def sky(path=None, normalize=True):
    # Read RGBE radiance scanlines, keep their scene-linear range until the map is packed.
    with (path or ASSETS/"Radiance/kloofendal_48d_partly_cloudy_puresky.hdr").open("rb") as f:
        while True:
            line=f.readline()
            if not line: raise ValueError("no HDR dimensions")
            if line.startswith(b"-Y "): break
        _,h,_,w=line.split()
        w,h=int(w),int(h)
        out=np.empty((h,w,4),np.uint8)
        for y in range(h):
            if f.read(4)!=struct.pack(">HH",514,w): raise ValueError("bad RGBE scanline")
            for c in range(4):
                row=bytearray()
                while len(row)<w:
                    code=f.read(1)[0]
                    if not code: raise ValueError("zero-length RGBE run")
                    row += f.read(1)*(code-128) if code>128 else f.read(code)
                out[y,:,c]=np.frombuffer(row,np.uint8)
        a=out[::2,::2].astype("f")
        rgb=a[:,:,:3]*np.exp2(a[:,:,3,None]-136)
        # RGBM encode to sample with bilinear hardware filtering.
        exposure=.52/max(1e-5,np.median(rgb[:450])) if normalize else 1.
        rgb=np.minimum(12,rgb*exposure)
        m=np.ceil(np.clip(np.max(rgb,axis=2,keepdims=True)/12,.004,1)*255)/255
        return np.rint(np.concatenate((rgb/(12*m),m),axis=2)*255).astype("u1").tobytes()


# Follow the persistent route IDs and the Eifel visibility masks used by
# Tracks.cs and Scenery.Attach. Never infer an ID from filesystem ordering.
TRACKS=ASSETS.parent/"Scripts/Simulation/Tracks.cs"

def layouts():
    source=TRACKS.read_text()
    def values(field):
        match=re.search(r"string\[\]\s+"+field+r"\s*=\s*\{([^}]+)\}",source)
        return re.findall(r'"([A-Za-z0-9]+)"',match[1])
    names=list(zip(values("Code"),values("Asset"),strict=True))
    if len(names)!=16 or len(set(c for c,_ in names))!=16: raise ValueError(names)
    return [(i,c,a,("Eifel" if a=="Eifel" else c)+"Surrounds") for i,(c,a) in enumerate(names)]


def course_sections(block,layout):
    i,code,name,surrounds=layout
    variants=layouts()[13:] if name=="Eifel" else [layout]
    for n,route_id,_,_ in variants:
        with (ASSETS/("Courses/"+route_id+".bytes")).open("rb") as road:
            count=struct.unpack("<8I",road.read(32))[1]
            route=np.frombuffer(road.read(count*60),"<f4").reshape(-1,15)
            block(4,n,route[::max(8,(count+511)//512),:2].copy().tobytes())
    scene=mesh(name)+mesh(surrounds)
    if name!="Eifel":
        yield -1,code,scene
        return
    # The three Eifel layouts share a large landscape. Preserve the original
    # @3 and @4 tags in the high byte of the section key. No duplicated track.
    layers=collections.defaultdict(list)
    for part in scene:
        bits=int(part.name[1]) if len(part.name)>2 and part.name[0]=="@" else 0
        if not 0<=bits<=7: raise ValueError(part.name)
        layers[bits].append(part)
    for bits,parts in sorted(layers.items()):
        yield -1-bits,"Eifel "+str(bits),parts


def segment(target,layout):
    compressor=zstd.ZstdCompressor(level=4,write_checksum=True)
    sizes=collections.Counter()
    with open(target,"wb") as f:
        f.write(b"NXTC"+struct.pack("<IIII",6,0,0,0))
        total=count=0
        def block(t,id,data):
            nonlocal total,count
            enc=compressor.compress(data)
            f.write(struct.pack("<IIII",t,id,len(enc),len(data)))
            f.write(enc)
            total+=len(data)
            sizes[t]+=len(enc)
            count+=1
        if layout is None:
            block(0,0,fonts())
            block(1,0,sky())
            for index,name in enumerate(MAPS):
                with Image.open(ASSETS/"Surface"/name) as tex:
                    # Texture array uses one normalized UV domain for every slice.
                    block(2,index,tex.convert("RGBA").resize((1024,1024),Image.Resampling.LANCZOS)
                          .transpose(Image.Transpose.FLIP_TOP_BOTTOM).tobytes())
        gpu_bytes = 0
        def geometry_section(t,key,v,idx,track=False):
            nonlocal gpu_bytes
            lo,hi=v["xyz"].min(0),v["xyz"].max(0)
            info=struct.pack("<2I6f",len(v),idx.size,*lo,*hi)
            bounds=b""
            if track:
                xyz=v["xyz"][idx.ravel()];starts=np.arange(0,len(xyz),3*CHUNK_TRIANGLES)
                bounds=np.hstack((np.minimum.reduceat(xyz,starts,axis=0),np.maximum.reduceat(xyz,starts,axis=0))).astype("<f4").tobytes()
            block(t,key,info+v.tobytes()+idx.tobytes()+bounds)
            gpu_bytes+=v.nbytes+(idx.nbytes+23)//24*24
        if layout is None:
            plateSites=plates.mounts()
            for slot,name,parts,car_name,kits in scene_sections(block):
                vcount=icount=sections=0
                for key,v,idx in groups(parts,True,car_name=car_name):
                    geometry_section(5 if key<16 else 9,slot*16+key if key<16 else slot*1024+key,v,idx)
                    vcount+=len(v);icount+=idx.size;sections+=1
                for n,p in kits:
                    for key,v,idx in groups([p],True,manual=LOWER_BASE+n):geometry_section(9,slot*1024+key,v,idx)
                if slot%2==0 and car_name in plateSites:
                    rear,front,p=plates.carrier(plateSites[car_name]);block(11,slot,struct.pack("<2f",rear,front))
                    for key,v,idx in groups([p],True,manual=PLATE_GROUP):geometry_section(9,slot*1024+key,v,idx)
                print(name,sections,"batches",vcount,"verts",icount//3,"triangles")
            for stage,name in enumerate(STUDIOS):
                for _,v,idx in groups(mesh(name),studio=True):geometry_section(7,stage,v,idx)
            block(8,0,sky(ASSETS/"Radiance/Marina.hdr",False))
            wheels=mesh("Wheel");base=[p for p in wheels if p.name in ("Bolts","Rotor","Tyre")];fixed=[p for p in wheels if p.name=="Caliper"]
            for key,parts in [(0,base),(1,fixed)]+[(2+2*i+lod,[p for p in wheels if p.name==f"Rim{i}"+("Tour" if lod==0 else "Field")]) for i in range(14) for lod in range(2)]:
                if not parts:raise ValueError("Original wheel bank")
                for _,v,idx in groups(parts,True,manual=0):geometry_section(10,key,v,idx)
        else:
            for slot,name,parts in course_sections(block,layout):
                vcount=icount=sections=0
                for key,v,idx in groups(parts):
                    geometry_section(5,((-1-slot)<<8)|key,v,idx,True)
                    vcount+=len(v);icount+=idx.size;sections+=1
                print(name,sections,"batches",vcount,"verts",icount//3,"triangles")
        print("packed bytes",f.tell(),"decoded",total,"blocks",count,"encoded by type",dict(sizes))
        f.seek(8)
        f.write(struct.pack("<III",count,total,gpu_bytes))

def inputs_for(layout):
    yield Path(__file__)
    yield Path(__file__).with_name("mesh.py")
    if layout is not None:
        _,code,name,surrounds=layout
        yield TRACKS
        for route in (["NN","NG","NE"] if name=="Eifel" else [code]):
            yield ASSETS/("Courses/"+route+".bytes")
        yield ASSETS/("Models/"+name+".sgmesh")
        yield ASSETS/("Models/"+surrounds+".sgmesh")
        return
    for name in roster():
        for suffix in ("","Close","Tour","Field"):
            yield ASSETS/"Models"/(name+suffix+".sgmesh")
    yield Path(plates.__file__)
    yield plates.SOURCE
    yield from (ASSETS/"Models"/(item+".sgmesh") for item in (*STUDIOS,"Wheel","RoadKits"))
    yield ASSETS/"Radiance/Marina.hdr"
    yield from (ASSETS/"Surface"/item for item in MAPS)
    yield from (ASSETS/"Style"/(face+".ttf") for face in ("Barlow-SemiBold","BarlowCondensed-BoldItalic"))
    yield ASSETS/"Radiance/kloofendal_48d_partly_cloudy_puresky.hdr"


def cached_segment(root,layout):
    digest=hashlib.sha256()
    for package in ("numpy","Pillow","zstandard","meshoptimizer"):
        digest.update(importlib.metadata.version(package).encode()+b"\0")
    for path in inputs_for(layout):
        digest.update(path.name.encode()+b"\0")
        with path.open("rb") as src:
            digest.update(hashlib.file_digest(src,"sha256").digest())
    tag=layout[1] if layout else "cars"
    output=root/(tag+"-"+digest.hexdigest()+".part")
    stamp=output.with_suffix(".sha256")
    if output.exists() and stamp.exists():
        with output.open("rb") as file:
            if hashlib.file_digest(file,"sha256").hexdigest()==stamp.read_text().strip():return output
    with tempfile.TemporaryDirectory(dir=root) as folder:
        staging=Path(folder)/output.name
        segment(staging,layout)
        with staging.open("rb") as file:
            checksum=hashlib.file_digest(file,"sha256").hexdigest()
        staging.replace(output)
        stamp.write_text(checksum+"\n")
    return output


def pack(target):
    # One indexed read-only archive. The common segment stays in VRAM. A
    # single tail region is reused for the active circuit, including on SD.
    cache=ASSETS.parents[1]/".work/nx/scene-cache"
    cache.mkdir(exist_ok=True,parents=True)
    records=[]
    entries=[None,*layouts()]
    with open(target,"wb") as file:
        file.write(struct.pack("<4sIII",b"NXGP",1,len(entries),16))
        file.write(bytes(16*len(entries)))
        for layout in entries:
            if layout and layout[0]>13:
                records.append((layout[1].encode("ascii"),*records[-1][1:]))
                continue
            path=cached_segment(cache,layout)
            offset=file.tell()
            with path.open("rb") as source:
                magic,fmt,groups,decoded,gpu=struct.unpack("<4s4I",source.read(20))
                if magic!=b"NXTC" or fmt!=6 or not 0<groups<=32768: raise ValueError(path)
                source.seek(0)
                shutil.copyfileobj(source,file,1024*1024)
            key=layout[1] if layout else "CARS"
            length=file.tell()-offset
            print("INDEX",key,offset,length,gpu,groups,decoded,flush=True)
            records.append((key.encode("ascii"),offset,length,gpu))
        if file.tell()>=2**31 or records[0][3]+max(r[3] for r in records[1:])>512*1024**2:
            raise ValueError("Outside NX drive budget")
        file.seek(16)
        for record in records:file.write(struct.pack("<4sIII",*record))


if __name__=="__main__":
    pack(Path(sys.argv[1]))
