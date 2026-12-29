using UnityEngine;
using UnityEngine.Rendering;
using System.Runtime.InteropServices;

namespace SimGT
{
    // Routes and clearances stay in the authored Blender meshes. Each
    // profile selects a stand composition and the colours of live growth.
    // Bands 0–7 are groups of four different crowns in canopy.py. Values
    // 8–39 select a single specimen, useful for an avenue or windbreak.
    static class Canopy
    {
        [StructLayout(LayoutKind.Sequential)]
        struct PlantPoint {
            internal Vector3 position,normal;
            internal Color32 tint;
            internal Vector2 uv;
        }
        static readonly VertexAttributeDescriptor[] layout={
            new(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
            new(VertexAttribute.Normal,VertexAttributeFormat.Float32,3),
            new(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
            new(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2)
        };

        // Two inner points form a convex crown without intersecting
        // planes. The outer four corners retain the full atlas footprint.
        static readonly int[] cap={0,4,1, 1,4,5, 0,3,4, 1,5,2, 2,5,4, 2,4,3};

        // Each Blender Grove contains groups of one to three four-corner
        // planes planted at the same point. Their intersection is a deep
        // false crease in the screen-space contact pass. Store one axis
        // and span per stem instead, to be expanded by the rendering eye.
        // Keep named groups intact so streaming and culling remain local.
        internal static Mesh Orient(Mesh source,bool relief=false){
            if(!source.isReadable||source.vertexCount%4!=0||source.vertexBufferCount!=1||
                source.GetVertexBufferStride(0)!=36||source.GetVertexAttributeOffset(VertexAttribute.Position)!=0||
                source.GetVertexAttributeOffset(VertexAttribute.Normal)!=12||source.GetVertexAttributeOffset(VertexAttribute.Color)!=24||
                source.GetVertexAttributeOffset(VertexAttribute.TexCoord0)!=28)return null;
            using var read=Mesh.AcquireReadOnlyMeshData(source);
            var input=read[0].GetVertexData<PlantPoint>();
            // The Eifel authoring pass supplies crossing cards along the
            // road. Their common centre identifies the near stand. Camera
            // movement never swaps meshes or branch counts.
            Vector3 Centre(int i)=>.5f*(input[i].position+input[i+2].position);
            bool HasCross(int i,Vector3 p)=>relief&&i+4<input.Length&&(Centre(i+4)-p).sqrMagnitude<.0001f;
            int count=0,rounded=0;float width=0;
            Vector3 previous=Vector3.positiveInfinity;
            for(int j=0;j<input.Length;j+=4){
                var p=Centre(j);
                if((p-previous).sqrMagnitude<.0001f)continue;
                previous=p;
                if(HasCross(j,p))rounded++;
                float extent=input[j+3].position.y-input[j].position.y;
                if(extent<=1||extent>66)return null;
                width=Mathf.Max(width,extent);count++;
            }
            if(count==0||count>16383)return null;
            if(count*4+rounded*2>65535){relief=false;rounded=0;}
            int vertices=count*4+rounded*2,indices=count*6+rounded*12;
            var buffer=Mesh.AllocateWritableMeshData(1);
            var data=buffer[0];
            data.SetVertexBufferParams(vertices,layout);
            data.SetIndexBufferParams(indices,IndexFormat.UInt16);
            var points=data.GetVertexData<PlantPoint>();
            var faces=data.GetIndexData<ushort>();
            previous=Vector3.positiveInfinity;
            for(int j=0,k=0,n=0;j<input.Length;j+=4){
                PlantPoint a=input[j];
                var centre=Centre(j);
                if((centre-previous).sqrMagnitude<.0001f)continue;
                previous=centre;
                var axis=input[j+1].position-a.position;
                float size=input[j+3].position.y-a.position.y;
                a.normal=new Vector3(axis.x/size,-size,axis.z/size);
                a.position=centre;
                bool curved=HasCross(j,centre);
                // Grove hashes use RGB only. Alpha encodes an upright
                // profile (255), inclined perimeter (127) or ridge (0).
                a.tint.a=relief?(byte)127:(byte)255;
                if(curved){
                    foreach(int corner in cap)faces[n++]=(ushort)(k+corner);
                }else{
                    faces[n++]=(ushort)k;faces[n++]=(ushort)(k+2);faces[n++]=(ushort)(k+1);
                    faces[n++]=(ushort)k;faces[n++]=(ushort)(k+3);faces[n++]=(ushort)(k+2);
                }
                for(int l=0;l<4;l++){
                    a.uv=input[j+l].uv;points[k++]=a;
                }
                if(curved){
                    a.tint.a=0;
                    var lo=input[j].uv;
                    var span=input[j+2].uv-lo;
                    a.uv=lo+new Vector2(.349f*span.x,.574f*span.y);points[k++]=a;
                    a.uv=lo+new Vector2(.651f*span.x,.574f*span.y);points[k++]=a;
                }
            }
            // A rotated crown and wind may reach beyond a fixed card.
            Bounds bounds=source.bounds;
            float padding=width*(relief?1.42f:.42f)+.4f;
            bounds.Expand(new Vector3(padding,.4f,padding));
            const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
            data.subMeshCount=1;
            data.SetSubMesh(0,new SubMeshDescriptor(0,indices){bounds=bounds,vertexCount=vertices},flags);
            var packed=new Mesh{name=source.name+" • crowns"};
            Mesh.ApplyAndDisposeWritableMeshData(buffer,packed,flags);
            packed.bounds=bounds;packed.UploadMeshData(true);
            return packed;
        }

        static void Stand(Material mat, Vector4 first,Vector4 second,Vector4 colour){
            mat.SetVector("_GroveA",first);
            mat.SetVector("_GroveB",second);
            mat.SetVector("_LeafTints",colour);
        }
        static Vector4 Branches(string code)=>code switch{
            // On a close tree, the four original spray variants share a
            // growth habit. The near, fully modelled limbs never turn.
            "TC"=>new(0,1,2,3),      "SZ"=>new(28,29,30,31),
            "FJ"=>new(4,5,6,7),      "TK"=>new(2,3,0,1),
            "LS"=>new(16,17,18,19),  "BH"=>new(12,13,14,15),
            "MN"=>new(13,12,26,27),  "IM"=>new(24,25,26,27),
            "NN" or "NG" or "NE"=>new(9,11,14,15),
            "SP"=>new(8,9,10,11),    "RB"=>new(15,14,12,27),
            "PI"=>new(20,21,22,23),  _=>new(0,1,2,3)
        };
        internal static void Plant(Material mat,int course,string stand="Grove"){
            string code=Tracks.Code[course];
            mat.SetVector("_Twig",Branches(code));
            // A climbing plantation is not a continuation of a roadside
            // shelter belt. Preserve the local evergreens up on the ridge.
            if(stand=="Alpine"){
                if(code=="FJ")Stand(mat,new(1,1,1,1),new(1,1,7,0),new(.89f,.953f,1.08f,.93f));
                else Stand(mat,new(2,2,2,2),new(2,2,7,3),new(.937f,.943f,1.02f,.93f));
                return;
            }
            if(stand=="Poplar"){
                Stand(mat,new(32,33,32,33),new(32,33,6,33),new(1.02f,.98f,1.014f,.95f));
                return;
            }
            if(stand=="Scrub"){
                Stand(mat,new(4,4,4,4),new(3,4,5,0),new(1.03f,1.04f,.98f,.97f));
                return;
            }
            switch(code){
                case "TC": Stand(mat,new(0,0,0,0),new(1,3,6,9),new(1.01f,1,.99f,.93f));break;
                case "SZ": Stand(mat,new(0,0,0,3),new(3,1,7,7),new(.99f,.98f,1.09f,.94f));break;
                case "FJ": Stand(mat,new(1,1,1,1),new(3,0,0,7),new(.94f,.97f,1.15f,.94f));break;
                case "TK": Stand(mat,new(0,0,0,0),new(10,10,11,3),new(1,.989f,1.07f,.89f));break;
                case "LS": Stand(mat,new(4,4,4,4),new(4,4,25,7),new(.972f,1,1.137f,1.04f));break;
                case "BH": Stand(mat,new(3,3,3,3),new(3,3,0,4),new(.93f,.926f,1.026f,.93f));break;
                case "MN": Stand(mat,new(3,3,3,3),new(3,6,6,7),new(.94f,.91f,1.04f,.925f));break;
                case "IM": Stand(mat,new(6,6,6,7),new(7,3,3,0),new(1.014f,.935f,1.01f,.91f));break;
                case "NN":case "NG":case "NE":Stand(mat,new(2,2,3,3),new(22,2,3,0),new(.995f,1.02f,1.066f,.96f));break;
                case "SP": Stand(mat,new(2,2,2,2),new(2,3,3,0),new(1.045f,1.012f,1.087f,.99f));break;
                case "RB": Stand(mat,new(2,2,2,3),new(3,3,22,7),new(1.002f,.973f,1.073f,.948f));break;
                case "PI": Stand(mat,new(5,5,5,5),new(5,5,7,31),new(.968f,.964f,1.093f,.988f));break;
                case "DY": Stand(mat,new(7,7,7,37),new(37,4,4,0),new(1.044f,1,1.074f,.929f));break;
                default: Stand(mat,new(0,0,3,3),new(3,3,4,4),Vector4.one);break;
            }
        }
    }
}
