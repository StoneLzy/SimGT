using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // OSM provides the centreline but not the elevation of service roads.
    // Drape is unreliable alongside a graded cut (notably at Blanchimont).
    // Reject unsupported quads as a whole, never just one diagonal. This
    // operates on scenery only, once when the venue is attached.
    internal static class AccessRoads
    {
        static bool Grade(Vector3 step,float limit)=>
            step.y*step.y<=limit*limit*(step.x*step.x+step.z*step.z);
        internal static Mesh Fit(Mesh source){
            int n=source.vertexCount;
            if(!source.isReadable||source.indexFormat!=IndexFormat.UInt32||
                source.subMeshCount!=1||source.vertexBufferCount!=1||n%4!=0||
                source.GetVertexBufferStride(0)!=36||n>65535||
                source.GetVertexAttributeOffset(VertexAttribute.Position)!=0)return null;
            using var raw=Mesh.AcquireReadOnlyMeshData(source);
            var v=raw[0].GetVertexData<float>();
            var f=raw[0].GetIndexData<uint>();
            if(f.Length!=n/4*6)return null;
            int keep=0;
            bool[] good=new bool[n/4];
            Vector3 P(int i)=>new(v[i*9],v[i*9+1],v[i*9+2]);
            for(int i=0;i<n;i+=4){
                for(int k=0;k<6;k++)if((f[i/4*6+k]>>2)!=(uint)(i>>2))return null;
                var a=P(i);var b=P(i+1);var c=P(i+2);var d=P(i+3);
                if(!Grade(a-b,.207f)||!Grade(c-d,.207f)||
                    !Grade(a-d,.323f)||!Grade(b-c,.323f))continue;
                good[i>>2]=true;keep++;
            }
            if(keep==good.Length||keep==0)return null;
            // A short cut crossing can exceed the side-slope threshold
            // at its apex. Preserve the join when both ends are supported,
            // each edge is continuous and the centreline grade is sane.
            // Do not close gaps between different map ways or switchbacks.
            for(int j=1;j<good.Length-1;j++){
                if(!good[j-1]||good[j])continue;
                int end=j;
                while(end<good.Length&&!good[end])end++;
                if(end==good.Length)break;
                bool anchored=end-j<=4;
                for(int i=j*4;anchored&&i<=end*4;i+=4){
                    var a=P(i);var b=P(i+1);
                    anchored=(P(i-1)-a).sqrMagnitude<.0001f&&(P(i-2)-b).sqrMagnitude<.0001f;
                    if(i==end*4)break;
                    var c=P(i+2);var d=P(i+3);
                    anchored&=Grade(a-b,.262f)&&Grade(c-d,.262f)&&
                              Grade(a-d,.323f)&&Grade(b-c,.323f)&&Grade(a+b-(c+d),.224f);
                }
                if(anchored){
                    for(int k=j;k<end;k++)good[k]=true;
                    keep+=end-j;
                }
                j=end;
            }
            if(keep==good.Length)return null;
            var data=Mesh.AllocateWritableMeshData(1);
            var target=data[0];
            target.SetVertexBufferParams(keep*4,source.GetVertexAttributes());
            target.SetIndexBufferParams(keep*6,IndexFormat.UInt16);
            var points=target.GetVertexData<float>();
            var indices=target.GetIndexData<ushort>();
            for(int i=0,j=0;i<good.Length;i++){
                if(!good[i])continue;
                for(int k=0;k<36;k++)points[36*j+k]=v[36*i+k];
                for(int k=0;k<6;k++)indices[6*j+k]=(ushort)(4*j+(f[i*6+k]&3u));
                j++;
            }
            const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
            target.subMeshCount=1;
            target.SetSubMesh(0,new SubMeshDescriptor(0,keep*6){bounds=source.bounds,vertexCount=keep*4},flags);
            var result=new Mesh{name=source.name+" • graded"};
            Mesh.ApplyAndDisposeWritableMeshData(data,result,flags);
            result.bounds=source.bounds;result.UploadMeshData(true);
            return result;
        }
    }
}
