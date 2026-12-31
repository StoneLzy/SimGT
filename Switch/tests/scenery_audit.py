"""Compare original desktop-shaped race ribbons and the actual NXGP scene archive.

No Unity or console, no changes to the source assets or profile.
Run from root: python Switch/tests/scenery_audit.py PACK [output.csv]
"""
from pathlib import Path
import csv,sys,collections,struct
import numpy as np
import zstandard as zstd
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
from mesh import mesh,ASSETS
from pack import layouts,VERTEX,WORLD,fit_access_roads,world_kind

def road(code):
    data=(ASSETS/"Courses"/(code+".bytes")).read_bytes()
    _,n,side,entry,exit,box,_,_=struct.unpack_from("<8i",data)
    return np.frombuffer(data,"<f4",n*15,32).reshape(n,15),side,entry,exit,box

def visible(p,index):
    return index<13 or p.name[0]!="@" or int(p.name[1])&(1<<(index-13))

def world_vertex(p):
    return (p.xyz+p.pivot).astype("<f4")

def geom(p):
    raw=np.ascontiguousarray(world_vertex(p)[p.faces])
    return raw.reshape(-1,9).view("V36").ravel()

def ribbons(parts):
    out=collections.defaultdict(list)
    for p in parts:
        if p.material in ("Asphalt","Paddock","Mark"):
            out[WORLD[p.material]].append(geom(p))
    return {i:np.sort(np.concatenate(v)) for i,v in out.items()}

def packed(fp,meta,index):
    _,offset,length,_=meta
    fp.seek(offset)
    magic,version,n,_,_=struct.unpack("<4s4I",fp.read(20))
    assert magic==b"NXTC" and version==6
    d=zstd.ZstdDecompressor();out=collections.defaultdict(list);counts=collections.Counter()
    for _ in range(n):
        kind,key,s,z=struct.unpack("<4I",fp.read(16))
        enc=fp.read(s);mask=key>>8
        if kind!=5 or mask and not mask&(1<<(index-13)):continue
        raw=d.decompress(enc,max_output_size=z)
        nv,ni=struct.unpack_from("<2I",raw)
        v=np.frombuffer(raw,VERTEX,nv,32)
        faces=np.frombuffer(raw,"<u2",ni,32+nv*24).reshape(-1,3)
        mat=v["mat"][faces[:,0]]
        assert np.all(v["mat"][faces]==mat[:,None])
        for m in np.unique(mat):
            take=mat==m;counts[int(m)]+=take.sum()
            if m in (1,4,11):
                q=np.ascontiguousarray(v["xyz"][faces[take]]).reshape(-1,9)
                out[int(m)].append(q.view("V36").ravel())
    assert fp.tell()==offset+length
    return {i:np.sort(np.concatenate(v)) for i,v in out.items()},counts

def seam(parts,material,tag,length):
    segs=[p for p in parts if p.material==material and p.name.endswith(tag) and p.uv[:,1].min()>=0 and p.uv[:,1].max()<=length+.01]
    segs.sort(key=lambda p:float(p.uv[:,1].min()))
    count=0;maxgap=0.;normal_gap=0.;maxloc=None
    for i,a in enumerate(segs):
        b=segs[(i+1)%len(segs)]
        if abs(float(a.uv[:,1].max())-float(b.uv[:,1].min()))>.001 and not(i==len(segs)-1 and abs(float(a.uv[:,1].max())-length)<.001 and b.uv[:,1].min()==0):continue
        ia=np.flatnonzero(abs(a.uv[:,1]-a.uv[:,1].max())<.0001);ib=np.flatnonzero(abs(b.uv[:,1]-b.uv[:,1].min())<.0001)
        x=world_vertex(a)[ia];y=world_vertex(b)[ib]
        dist=np.linalg.norm(x[:,None,:]-y[None,:,:],axis=-1)
        gap=max(dist.min(0).max(),dist.min(1).max())
        match=dist.argmin(1)
        normal=float(np.max(np.linalg.norm(a.normals[ia]-b.normals[ib[match]],axis=1)))
        if gap>maxgap:maxgap=float(gap);maxloc=float(a.uv[:,1].max())
        normal_gap=max(normal_gap,normal);count+=1
    return count,maxgap,maxloc,normal_gap

def main(pack,output,candidate=False):
    rows=[];previous=None;scene=None
    with open(pack,"rb") as f:
        sig,v,n,stride=struct.unpack("<4sIII",f.read(16));assert (sig,v,stride)==(b"NXGP",1,16)
        index=[struct.unpack("<4sIII",f.read(16)) for _ in range(n)]
        for i,code,name,surround in layouts():
            if name!=previous:scene=mesh(name)+mesh(surround);previous=name
            parts=[p for p in scene if visible(p,i)]
            r,side,a,b,box=road(code);n=len(r)
            s=({"SZ":300,"FJ":307,"SP":124,"MN":309,"RB":121,"IM":218,"YM":115,"TK":82,"PI":88,"NN":104,"NG":260,"NE":260}.get(code,0)-6)%n
            nseg,maxgap,loc,norm=seam(parts,"Asphalt","Race surface",n) if i<13 else (0,None,None,None)
            expected=[fit_access_roads(p) for p in parts] if candidate else parts
            restored=collections.Counter()
            for p in expected:restored[world_kind(p)]+=len(p.faces)
            raw=ribbons(expected);q,counts=packed(f,index[i+1],i)
            assert raw.keys()==q.keys(),(code,raw.keys(),q.keys())
            assert all(np.array_equal(raw[k],q[k]) for k in raw),f"{code} race/mark/desktop-fitted paddock geometry differs"
            if candidate:
                for kind in (14,15,16,17,18,19,30,31,32,33):
                    assert counts[kind]==restored[kind],(code,kind,counts[kind],restored[kind])
                assert sum(counts.values())==sum(restored.values()),(code,sum(counts.values()),sum(restored.values()))
            mat=collections.Counter()
            for p in parts:mat[p.material]+=len(p.faces)
            startwidth=2*float(r[s,6]);bounds=float(r[s,9]+r[s,10]);startcenter=r[s,:2]
            # Uniform geometry was intentionally excluded from v0.7.8.
            row=[code,n,s,startwidth,bounds,float(r[s,11]),len(parts),sum(mat.values()),mat["Uniform"],mat["CityWall"]+mat["CurtainWall"],mat["Light"]+mat["LampGlass"],sum(counts.values()),nseg,maxgap,norm,sum(len(v) for v in raw.values())]
            rows.append(row)
            print(code,"physical start width",round(startwidth,2),"wall span",round(bounds,2),"pit lane offset",round(float(r[s,11]),2),"road triangles exact",row[-1],"uniform expected",mat["Uniform"],"uniform drawn",counts[14],"facades",row[9],"joins",nseg,"max gap",maxgap,flush=True)
            if code=="TK":
                for m,tag in (("Asphalt","Race surface"),("Paddock","Apron"),("Mark","Thermoplastic")):
                    print("    Tokyo",m,"closed strip",seam(parts,m,tag,n),flush=True)
    with open(output,"w") as f:
        w=csv.writer(f);w.writerow(["code","length","start_station","race_width_m","wall_span_m","pit_offset_m","parts","source_triangles","staff_triangles","city_facade_triangles","light_triangles","packed_triangles","joins_checked","max_seam_gap_m","max_normal_difference","exact_ribbon_triangles"]);w.writerows(rows)
    print("All 16 layouts: exact oriented triangle multiset for race surface / "+("desktop-fitted " if candidate else "")+"paddock / white-line material. No claim of identical visual shading.")
if __name__=="__main__":
    main(sys.argv[1],sys.argv[2] if len(sys.argv)>2 else "Builds/NX/scenery-audit/geometry.csv","--candidate" in sys.argv)
