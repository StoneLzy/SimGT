"""Compile the user's SimGT meshes and surface inputs into independently checked GPU blocks."""
import collections
import ctypes
import struct
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageFont, ImageDraw
import zstandard as zstd
from mesh import ASSETS, mesh, vehicle

# The vertex shader reads the fourth byte of the packed normal as the material ID.
VERTEX = np.dtype([("xyz","<3f"),("normal","3i1"),("mat","u1"),("rgba","4u1"),("uv","<2f2")])
WORLD = dict(Asphalt=1, Field=2, Gravel=3, Paddock=4, Grove=5, Crowd=6, Branch=7,
             Mesh=8, Window=9, Water=10, Mark=11, Kerb=12, Light=13, LampGlass=13)
CAR = dict(Paint=20, Factory=20, Glass=21, Mirror=21, SideMirror=21, Metal=22,
           Rim=22, RoundStop=23, FogRear=23, Clear=24, Projector=24, Rubber=25,
           Carbon=26, Indicator=27, Number=28)
MAPS = ["asphalt_track.jpg", "grass_ground.jpg", "sandy_gravel.jpg", "asphalt_pit_lane.jpg",
        "Grove.png", "Spectators.png", "CanopyGrove.png"]
CHUNK_TRIANGLES = 512

def roster():
    # The managed model index is persistent. File order in a content pack
    # is arbitrary. The native loader binds both by the original file key.
    return sorted(path.name.removesuffix("Field.sgmesh")
                  for path in (ASSETS/"Models").glob("*Field.sgmesh"))


def scene_sections(block):
    names=roster()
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
            yield part,name+(" Field" if lod else " Tour"),parts
    yield -1,"track",mesh("Tsukuba")+mesh("TCSurrounds")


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


def groups(parts, car=False):
    buckets = collections.defaultdict(list)
    for p in parts:
        kind = (CAR.get(p.material, 19) if car else WORLD.get(p.material, 0))
        # Most dashboard geometry is invisible from the three exterior views.
        if car and p.material in ("Dials", "Telemetry", "Number"):
            continue
        if not car and p.material == "Uniform":
            continue
        v = np.empty(len(p.xyz), VERTEX)
        v["xyz"] = p.xyz + p.pivot
        v["normal"] = np.clip(np.rint(p.normals*127), -127, 127)
        v["mat"] = kind
        v["rgba"] = p.color
        v["uv"] = p.uv
        if car:
            wheel = (1+int(p.name[3])) if p.name.startswith("OEM") else 0
            if p.material == "Caliper":
                wheel += 4
            buckets[wheel].append((v, p.faces))
            continue
        if p.material == "Field" and "landscape" in p.name:
            # Keep the original outer extent for the distance test. A smaller
            # cell here would remove distant terrain visible on the horizon.
            buckets[(0,-100000)].append(terrain_order(v,p.faces))
            continue
        # Keep all triangles belonging to a road strip exact. Only spatially
        # index their draw ranges. A cell may extend beyond its nominal bounds.
        center = p.xyz[:,[0,2]][p.faces].mean(1)
        cell = np.floor(center / 72).astype(int)
        keys = cell[:,0]*256+cell[:,1]
        order = np.argsort(keys, kind="stable")
        for indices in np.split(order, np.nonzero(np.diff(keys[order]))[0]+1):
            used, remap = np.unique(p.faces[indices].ravel(), return_inverse=True)
            buckets[(2 if kind==8 else int(kind in (5,6,7)), int(keys[indices[0]]))].append((v[used], remap.reshape(-1,3)))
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
            yield key if car else 10+int(key[0]), v, f.astype("<u2")
        else:
            for i in range(0,len(f),21000):
                used,idx = np.unique(f[i:i+21000].ravel(),return_inverse=True)
                yield key if car else 10+int(key[0]), v[used], idx.astype("<u2")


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


def sky():
    # Read RGBE radiance scanlines, keep their scene-linear range until the map is packed.
    with (ASSETS/"Radiance/kloofendal_48d_partly_cloudy_puresky.hdr").open("rb") as f:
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
        exposure=.52/max(1e-5,np.median(rgb[:450]))
        rgb=np.minimum(12,rgb*exposure)
        m=np.ceil(np.clip(np.max(rgb,axis=2,keepdims=True)/12,.004,1)*255)/255
        return np.rint(np.concatenate((rgb/(12*m),m),axis=2)*255).astype("u1").tobytes()


def pack(target):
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
        block(0,0,fonts())
        block(1,0,sky())
        for index,name in enumerate(MAPS):
            with Image.open(ASSETS/"Surface"/name) as tex:
                # Texture array uses one normalized UV domain for every slice.
                block(2,index,tex.convert("RGBA").resize((1024,1024),Image.Resampling.LANCZOS)
                      .transpose(Image.Transpose.FLIP_TOP_BOTTOM).tobytes())
        with (ASSETS/"Courses/TC.bytes").open("rb") as road:
            countMeters=struct.unpack("<8I",road.read(32))[1]
            route=np.frombuffer(road.read(countMeters*60),"<f4").reshape(-1,15)
            block(4,0,route[::8,:2].copy().tobytes())
        gpu_bytes = 0
        for slot,name,parts in scene_sections(block):
            car=slot>=0
            vcount=icount=sections=0
            for key,v,idx in groups(parts,car):
                lo,hi=v["xyz"].min(0),v["xyz"].max(0)
                info=struct.pack("<2I6f",len(v),idx.size,*lo,*hi)
                # The optional test path can skip consecutive ranges of the same
                # indices without changing the draw order or the GPU buffers.
                bounds = b""
                if not car:
                    xyz = v["xyz"][idx.ravel()]
                    starts = np.arange(0, len(xyz), 3*CHUNK_TRIANGLES)
                    bounds = np.hstack((np.minimum.reduceat(xyz,starts,axis=0),
                                        np.maximum.reduceat(xyz,starts,axis=0))).astype("<f4").tobytes()
                block(5,slot*16+key if car else key,info+v.tobytes()+idx.tobytes()+bounds)
                gpu_bytes += v.nbytes + (idx.nbytes+23)//24*24
                sections+=1
                vcount+=len(v)
                icount+=idx.size
            print(name,sections,"batches",vcount,"verts",icount//3,"triangles")
        print("packed bytes",f.tell(),"decoded",total,"blocks",count,"encoded by type",dict(sizes))
        f.seek(8)
        f.write(struct.pack("<III",count,total,gpu_bytes))

if __name__=="__main__":
    pack(Path(sys.argv[1]))
