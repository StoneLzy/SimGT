using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using SimGT.Editor;

static class Check
{
    static string Label(BinaryReader f)=>Encoding.UTF8.GetString(f.ReadBytes(f.ReadUInt16()));
    static void Require(bool allowed,string reason){if(!allowed)throw new InvalidDataException(reason);}
    // Audit the actual importer routines. No standalone copy of the algorithm.
    static byte[] Ranges(string title,int nv,byte[] original){
        var packed=ModelPacking.RangeIndices(nv,original);
        if(packed==original)return original;
        Require(packed.Length==original.Length,title);
        int cells=original.Length/24;
        var seen=new bool[cells];
        for(int i=0;i<cells;i++){
            int id=BitConverter.ToInt32(packed,i*24);
            Require((uint)id<(uint)cells&&!seen[id],title);
            seen[id]=true;
            for(int j=0;j<2;j++)Require(packed.AsSpan(i*24+j*12,12)
                .SequenceEqual(original.AsSpan((j*cells+id)*12,12)),title);
        }
        // A different seam or winding must leave the entire mesh in author order.
        var irregular=(byte[])original.Clone();
        irregular[irregular.Length-4]^=1;
        Require(ModelPacking.RangeIndices(nv,irregular)==irregular,title);
        Console.Error.WriteLine($"Packed {title} without changing {2*cells} triangles");
        return packed;
    }
    static void Car(string file){
        using var f=new BinaryReader(File.OpenRead(file));
        Require(f.ReadUInt32()==0x334D4753,file);
        int groups=f.ReadInt32(),small=0;
        long vertices=0,faces=0,before=0,after=0;
        for(int i=0;i<groups;i++){
            string title=Label(f);
            Label(f);f.ReadBytes(12);
            int nv=f.ReadInt32(),nt=f.ReadInt32();
            var v=f.ReadBytes(nv*36);
            var ix=f.ReadBytes(nt*12);
            var part=ModelPacking.CarMaster(v,(byte[])ix.Clone());
            Require(part.Count==nt&&part.vertices.Length==v.Length&&part.narrow==(nv<=65535),title);
            var from=MemoryMarshal.Cast<byte,int>(ix.AsSpan());
            var shorts=MemoryMarshal.Cast<byte,ushort>(part.indices.AsSpan());
            var ints=MemoryMarshal.Cast<byte,int>(part.indices.AsSpan());
            var destination=new int[nv];
            int next=0;
            for(int j=0;j<from.Length;j++){
                int a=from[j],b=part.narrow?shorts[j]:ints[j];
                if(destination[a]==0)destination[a]=++next;
                Require(destination[a]==b+1,title);
            }
            for(int j=0;j<nv;j++){
                int at=destination[j]==0?next++:destination[j]-1;
                Require(v.AsSpan(j*36,36).SequenceEqual(part.vertices.AsSpan(at*36,36)),title);
            }
            Require(next==nv,title);
            if(part.narrow)small++;
            vertices+=nv;faces+=nt;
            before+=v.Length+ix.Length;after+=part.vertices.Length+part.indices.Length;
        }
        Require(f.BaseStream.Position==f.BaseStream.Length,file);
        Console.WriteLine($"{Path.GetFileNameWithoutExtension(file)},{groups},{small},{vertices},{faces},{before},{after}");
    }
    static void Audit(string file){
        long before=0,after=0,oldVertices=0,newVertices=0,triangles=0,readable=0;
        int split=0,small=0,total=0;
        using var stream=File.OpenRead(file);
        using var f=new BinaryReader(stream);
        Require(f.ReadUInt32()==0x334D4753,"SGM3 scene expected");
        int groups=f.ReadInt32();
        for(int i=0;i<groups;i++){
            string title=Label(f),mat=Label(f);
            f.ReadBytes(12); // unchanged pivot
            int nv=f.ReadInt32(),nt=f.ReadInt32();
            byte[] v=f.ReadBytes(nv*36),ix=f.ReadBytes(nt*12);
            if(mat=="Ranges")ix=Ranges(title,nv,ix);
            before+=v.Length+ix.Length;
            oldVertices+=nv;triangles+=nt;
            bool[] visited=new bool[nt];
            int local=0;
            TrackPartition.Split(title,mat,v,ix,part=>{
                local++;total++;
                after+=part.vertices.Length+part.indices.Length;
                newVertices+=part.vertices.Length/36;
                if(part.narrow)small++;
                if(TrackPartition.KeepSource(title,mat)){
                    Require(part.indices==ix&&part.vertices==v,title);
                    readable+=v.Length+ix.Length;
                }
                var original=MemoryMarshal.Cast<byte,int>(ix.AsSpan());
                var packed=MemoryMarshal.Cast<byte,ushort>(part.indices.AsSpan());
                var full=MemoryMarshal.Cast<byte,int>(part.indices.AsSpan());
                int previous=-1;
                for(int t=0;t<part.Count;t++){
                    int index=part.faces==null?t:part.faces[part.first+t];
                    Require(index>previous&&!visited[index],title);
                    previous=index;visited[index]=true;
                    for(int j=0;j<3;j++){
                        int source=original[3*index+j];
                        int dest=part.narrow?packed[3*t+j]:full[3*t+j];
                        Require(!part.narrow||dest<65535,title);
                        Require(v.AsSpan(36*source,36).SequenceEqual(part.vertices.AsSpan(36*dest,36)),title);
                    }
                }
            });
            if(local>1)split++;
            Require(!Array.Exists(visited,x=>!x),title);
        }
        Require(stream.Position==stream.Length,file);
        Console.WriteLine($"{Path.GetFileNameWithoutExtension(file)},{groups},{total},{split},{small},{triangles},{oldVertices},{newVertices},{before},{after},{readable}");
    }

    static void Main(string[] files){
        if(files.Length==2&&files[0]=="--fleet"){
            var lod=Directory.GetFiles(files[1],"*Close.sgmesh");
            Require(lod.Length>0,files[1]);
            Array.Sort(lod,StringComparer.Ordinal);
            Console.WriteLine("car,parts,short_index_parts,vertices,triangles,original_bytes,packed_bytes");
            foreach(string path in lod)Car(path.Substring(0,path.Length-"Close.sgmesh".Length)+".sgmesh");
            return;
        }
        if(files.Length==0)throw new ArgumentException("Pass one or more unmodified track packages");
        Console.WriteLine("track,parts_before,parts_after,split_parts,short_index_parts,triangles,old_vertices,new_vertices,old_bytes,new_bytes,cpu_retained_bytes");
        foreach(var file in files)Audit(file);
    }
}
