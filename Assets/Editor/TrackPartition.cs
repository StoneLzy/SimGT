using System;
using System.IO;
using System.Runtime.InteropServices;

namespace SimGT.Editor
{
    // Editor-only. All cameras and cascade passes use the same complete
    // triangles. Tight local bounds are left to Unity's own mesh culling.
    internal static class TrackPartition
    {
        const int Stride=36,MinFaces=6000;
        const float Extent=144;

        // Preserve source topology and CPU access for the groups rewritten
        // on the player or inspected by geometry checks. AccessRoads.Fit
        // also depends on 32-bit indices and the authored quad order.
        internal static bool KeepSource(string name,string surface)=>
            surface is "Grove" or "Branch" or "Paddock"||
            name.EndsWith("Pit markings",StringComparison.Ordinal)||
            name.StartsWith("Park •",StringComparison.Ordinal);

        static bool StaticGroup(string name,string surface)=>
            surface is "World" or "Field" or "Safety" or "Wood" or "Concrete" or "Asphalt" or "Mark" or "Kerb" or "Gravel"
            &&!name.Contains("Ward ")&&!name.Contains("Park •")&&!name.EndsWith("Runoff turf",StringComparison.Ordinal);

        // 'faces' maps each output triangle back to its ordinal in the
        // Blender source. The verifier consumes this transient map, which
        // is never written to the player or the asset database.
        internal readonly struct Piece
        {
            internal readonly byte[] vertices,indices;
            internal readonly bool narrow;
            internal readonly int[] faces;
            internal readonly int first;
            internal int Count=>indices.Length/(narrow?6:12);
            internal Piece(byte[] v,byte[] ix,bool is16,int[] source,int start){
                vertices=v;indices=ix;narrow=is16;faces=source;first=start;
            }
        }

        static Piece Encode(byte[] vertices,byte[] indices,int[] faces=null,int first=0){
            if(vertices.Length/Stride>65535)return new Piece(vertices,indices,false,faces,first);
            var from=MemoryMarshal.Cast<byte,int>(indices.AsSpan());
            var bytes=new byte[indices.Length/2];
            var to=MemoryMarshal.Cast<byte,ushort>(bytes.AsSpan());
            for(int i=0;i<from.Length;i++)to[i]=checked((ushort)from[i]);
            return new Piece(vertices,bytes,true,faces,first);
        }

        internal static void Split(string name,string surface,byte[] vertices,byte[] indices,Action<Piece> emit){
            if(vertices.Length%Stride!=0||indices.Length%12!=0)throw new InvalidDataException(name);
            if(KeepSource(name,surface)){
                emit(new Piece(vertices,indices,false,null,0));return;
            }
            int n=indices.Length/12;
            if(n<MinFaces||!StaticGroup(name,surface)){emit(Encode(vertices,indices));return;}
            var mid=new (float x,float z)[n];
            var faces=new int[n];
            var spare=new int[n];
            {
                var p=MemoryMarshal.Cast<byte,float>(vertices.AsSpan());
                var tri=MemoryMarshal.Cast<byte,int>(indices.AsSpan());
                for(int i=0;i<n;i++){
                    int a=9*tri[3*i],b=9*tri[3*i+1],c=9*tri[3*i+2];
                    mid[i]=((Math.Min(p[a],Math.Min(p[b],p[c]))+Math.Max(p[a],Math.Max(p[b],p[c])))*.5f,
                            (Math.Min(p[a+2],Math.Min(p[b+2],p[c+2]))+Math.Max(p[a+2],Math.Max(p[b+2],p[c+2])))*.5f);
                    faces[i]=i;
                }
            }
            int[] map=null,used=null;
            void Write(int first,int end){
                if(end-first==n){emit(Encode(vertices,indices));return;}
                map??=new int[vertices.Length/Stride];
                used??=new int[map.Length];
                int count=0;
                var from=MemoryMarshal.Cast<byte,int>(indices.AsSpan());
                var dest=new byte[(end-first)*12];
                var to=MemoryMarshal.Cast<byte,int>(dest.AsSpan());
                for(int i=first;i<end;i++)for(int corner=0;corner<3;corner++){
                    int v=from[3*faces[i]+corner];
                    if(map[v]==0){used[count]=v;map[v]=++count;}
                    to[3*(i-first)+corner]=map[v]-1;
                }
                var data=new byte[count*Stride];
                for(int i=0;i<count;i++){
                    int v=used[i];map[v]=0;
                    Buffer.BlockCopy(vertices,v*Stride,data,i*Stride,Stride);
                }
                emit(Encode(data,dest,faces,first));
            }
            void Divide(int first,int end){
                if(end-first<MinFaces){Write(first,end);return;}
                var min=mid[faces[first]];var max=min;
                for(int i=first+1;i<end;i++){
                    var v=mid[faces[i]];
                    min.x=Math.Min(min.x,v.x);min.z=Math.Min(min.z,v.z);
                    max.x=Math.Max(max.x,v.x);max.z=Math.Max(max.z,v.z);
                }
                bool x=max.x-min.x>=max.z-min.z;
                if((x?max.x-min.x:max.z-min.z)<Extent){Write(first,end);return;}
                float cut=.5f*(x?max.x+min.x:max.z+min.z);
                int a=first,b=end;
                // Stable partition. Keep the author's draw order within a
                // cell even for coincident faces with different colours.
                for(int i=first;i<end;i++){
                    var v=mid[faces[i]];
                    if((x?v.x:v.z)<cut)spare[a++]=faces[i];
                    else spare[--b]=faces[i];
                }
                if(a==first||a==end){Write(first,end);return;}
                Array.Reverse(spare,a,end-a);
                Array.Copy(spare,first,faces,first,end-first);
                Divide(first,a);Divide(a,end);
            }
            Divide(0,n);
        }
    }
}
