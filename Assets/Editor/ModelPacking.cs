using System;
using System.IO;
using System.Runtime.InteropServices;

namespace SimGT.Editor
{
    // Pure import-time operations shared with the offline geometry audit.
    internal static class ModelPacking
    {
        // The Blender master stores complete 36-byte vertices and uint32
        // indices. Keep primitive order, seams, precision and unreferenced
        // vertices. Reorder the complete rows in first-use order so adjacent
        // corners of a panel have locality in every camera and shadow pass.
        internal static TrackPartition.Piece CarMaster(byte[] vertices, byte[] indices){
            const int stride=36;
            if(vertices.Length%stride!=0||indices.Length%12!=0)
                throw new InvalidDataException("Invalid coachwork payload");
            int count=vertices.Length/stride;
            bool narrow=count<=ushort.MaxValue; // 0xffff is reserved.
            var order=new int[count];
            var packed=new byte[vertices.Length];
            var source=MemoryMarshal.Cast<byte,int>(indices.AsSpan());
            var output=narrow?new byte[indices.Length/2]:indices;
            var shortIds=MemoryMarshal.Cast<byte,ushort>(output.AsSpan());
            int next=0;
            for(int j=0;j<source.Length;j++){
                int id=source[j];
                if((uint)id>=(uint)count)throw new InvalidDataException("Invalid coachwork vertex");
                if(order[id]==0){
                    Buffer.BlockCopy(vertices,id*stride,packed,next*stride,stride);
                    order[id]=++next;
                }
                int at=order[id]-1;
                if(narrow)shortIds[j]=checked((ushort)at);
                else source[j]=at;
            }
            if(next<count){
                for(int i=0;i<count;i++)
                    if(order[i]==0)Buffer.BlockCopy(vertices,i*stride,packed,next++*stride,stride);
            }
            return new TrackPartition.Piece(packed,output,narrow,null,0);
        }

        // Distant ranges use one shell. Ranges.shader compresses clip depth
        // about each eye, so a physical world-space split would cull peaks in
        // reflections. Preserve the complete bounds, draw and vertex buffers.
        // Compact alternate bits of an 8 x 8 Morton cell id.
        static int Axis(int i)=>(i&1)|((i>>1)&2)|((i>>2)&4);

        internal static byte[] RangeIndices(int vertices,byte[] source)
        {
            // The survey export writes all first triangles of the radial
            // lattice followed by all second ones. Ignore arbitrary meshes,
            // including the cut coastline and any new authoring layouts.
            if(source.Length==0||source.Length%24!=0)return source;
            int cells=source.Length/24,columns=vertices-cells;
            if(columns<8||columns%8!=0||cells%columns!=0)return source;
            var before=MemoryMarshal.Cast<byte,int>(source.AsSpan());
            for(int i=0;i<cells;i++){
                int a=i*3,b=(cells+i)*3,next=(i+1)%columns==0?i+1-columns:i+1;
                if(before[a]!=i||before[a+1]!=next||before[a+2]!=i+columns||
                   before[b]!=next||before[b+1]!=next+columns||before[b+2]!=i+columns)
                    return source;
            }

            // Visit neighbouring cells together. Copy the original six
            // indices, including seam wraps, verbatim. Never weld vertices.
            var bytes=new byte[source.Length];
            var after=MemoryMarshal.Cast<byte,int>(bytes.AsSpan());
            int rows=cells/columns,dst=0;
            for(int r=0;r<rows;r+=8)
            for(int col=0;col<columns;col+=8)
            for(int at=0;at<64;at++){
                int y=r+Axis(at>>1);
                if(y>=rows)continue;
                int i=y*columns+col+Axis(at),a=i*3,b=(cells+i)*3;
                after[dst++]=before[a];
                after[dst++]=before[a+1];
                after[dst++]=before[a+2];
                after[dst++]=before[b];
                after[dst++]=before[b+1];
                after[dst++]=before[b+2];
            }
            return dst==after.Length?bytes:source;
        }
    }
}
