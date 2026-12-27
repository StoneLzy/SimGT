using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using SimGT.Editor;

static class Check
{
    static string Label(BinaryReader f)=>Encoding.UTF8.GetString(f.ReadBytes(f.ReadUInt16()));
    static void Require(bool allowed,string reason){if(!allowed)throw new InvalidDataException(reason);}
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
        if(files.Length==0)throw new ArgumentException("Pass one or more unmodified track packages");
        Console.WriteLine("track,parts_before,parts_after,split_parts,short_index_parts,triangles,old_vertices,new_vertices,old_bytes,new_bytes,cpu_retained_bytes");
        foreach(var file in files)Audit(file);
    }
}
