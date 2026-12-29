using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.AssetImporters;
namespace SimGT.Editor
{
    [ScriptedImporter(6,"sgmesh")]
    public sealed class MeridianImporter : ScriptedImporter
    {
        static string Label(BinaryReader f)=>Encoding.UTF8.GetString(f.ReadBytes(f.ReadUInt16()));
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var f=new BinaryReader(File.OpenRead(ctx.assetPath));
            uint kind=f.ReadUInt32();
            bool reduced=kind==0x31444753; // SGD1 vehicle derivatives
            if(!reduced&&kind!=0x334D4753)throw new InvalidDataException("Unsupported Blender mesh package");
            var data=ScriptableObject.CreateInstance<ModelAsset>();
            data.name=Path.GetFileNameWithoutExtension(ctx.assetPath);
            ctx.AddObjectToAsset("model",data);
            int count=f.ReadInt32();
            var parts=new List<Part>(count);
            bool track=!reduced&&System.Array.IndexOf(Tracks.Asset,data.name)>=0&&
                ctx.assetPath=="Assets/Resources/Models/"+data.name+".sgmesh";
            // SGD1 already has compact indices and first-use vertex order.
            // Exclude tracks, props, mutable roads and accessory packages.
            bool master=!reduced&&!track&&ctx.assetPath=="Assets/Resources/Models/"+data.name+".sgmesh"&&
                Array.Exists(Model.All,m=>m.file==data.name);
            var layout=new[]{
                new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.Normal,reduced?VertexAttributeFormat.SNorm16:VertexAttributeFormat.Float32,reduced?4:3),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2)
            };
            for(int i=0;i<count;i++){
                var part=new Part{name=Label(f),surface=Label(f),pivot=new Vector3(f.ReadSingle(),f.ReadSingle(),f.ReadSingle())};
                int vertices=f.ReadInt32(),triangles=f.ReadInt32();
                if(reduced&&vertices==0&&triangles==0){
                    // Inherit the preceding representation at this part
                    // index. No extra native mesh, vertex data or rebind.
                    parts.Add(part);
                    continue;
                }
                if(vertices<1||triangles<1)throw new InvalidDataException("Missing mesh payload for "+part.name);
                uint channel=reduced?f.ReadUInt32():0;
                if(channel>1)throw new InvalidDataException("Invalid UV encoding");
                bool u16=reduced&&vertices<=65535;
                layout[3]=new VertexAttributeDescriptor(VertexAttribute.TexCoord0,
                    channel==1?VertexAttributeFormat.UNorm16:VertexAttributeFormat.Float32,2);
                int stride=reduced?(channel==1?28:32):36;
                byte[] buffer=f.ReadBytes(checked(vertices*stride));
                byte[] indices=f.ReadBytes(checked(triangles*(u16?6:12)));
                if(buffer.Length!=vertices*stride||indices.Length!=triangles*(u16?6:12))throw new EndOfStreamException(part.name);
                int cell=0;
                void Store(TrackPartition.Piece chunk){
                    var copy=part;
                    Mesh mesh=copy.mesh=new Mesh{name=part.name};
                    mesh.SetVertexBufferParams(chunk.vertices.Length/stride,layout);
                    mesh.SetIndexBufferParams(chunk.Count*3,chunk.narrow?IndexFormat.UInt16:IndexFormat.UInt32);
                    if(mesh.GetVertexBufferStride(0)!=stride)throw new InvalidDataException("Unexpected layout for "+part.name);
                    mesh.SetVertexBufferData(chunk.vertices,0,0,chunk.vertices.Length,0,MeshUpdateFlags.DontRecalculateBounds);
                    mesh.SetIndexBufferData(chunk.indices,0,0,chunk.indices.Length,MeshUpdateFlags.DontRecalculateBounds);
                    mesh.subMeshCount=1;
                    mesh.SetSubMesh(0,new SubMeshDescriptor(0,chunk.Count*3));
                    mesh.RecalculateBounds();
                    if(mesh.bounds.size.sqrMagnitude<1e-10f)ctx.LogImportWarning("Empty bounds on "+part.name);
                    // Non-readable float meshes are eligible for automatic
                    // vertex channel compression in the player build. Leave
                    // the static track readable through build serialisation,
                    // then retire CPU storage on the first runtime attach.
                    copy.releaseAfterLoad=track&&!TrackPartition.KeepSource(part.name,part.surface);
                    if(reduced)mesh.UploadMeshData(true);
                    parts.Add(copy);
                    ctx.AddObjectToAsset(i+"_"+part.name+(cell==0?"":"_cell"+cell),mesh);
                    cell++;
                }
                if(track&&part.surface=="Ranges")indices=ModelPacking.RangeIndices(vertices,indices);
                if(track)TrackPartition.Split(part.name,part.surface,buffer,indices,Store);
                else if(master)Store(ModelPacking.CarMaster(buffer,indices));
                else Store(new TrackPartition.Piece(buffer,indices,u16,null,0));
            }
            if(f.BaseStream.Position!=f.BaseStream.Length)throw new InvalidDataException("Unexpected trailing data");
            data.parts=parts.ToArray();
            ctx.SetMainObject(data);
        }
    }
    public sealed class TextureSettings : AssetPostprocessor
    {
        // The badges, lamp cells and sponsor lettering share the original
        // colour atlases. Filter their mip chain at source resolution. Leave
        // normal maps, tyre grain and paint roughness out of this path.
        static void PrintedDetail(TextureImporter tex,string map){
            if(map is "Trueno_15" or "Trueno_18" or "Trueno_20" or "NSX_0" or "NSX_3" or
                "FD_0" or "Turbo_12" or "Turbo_3" or "Roadster_0" or "E36_4" or "E36_2" or
                "E30_3" or "E30_7" or "Corolla_4" or "Quattro_30" or "Quattro_9" or
                "City_7" or "MR2_0" or "Abarth_0" or "Abarth_1" or "Fit_0" or "Civic_0" or
                "Carrera_0" or "LeMans_0" or "GT1_0" or "LMS_0" or "Uno_0" or "R8_2" or
                "Stingray_0" or "Stingray_18" or "Elise_0" or "Elise_1" or "Swift_0" or
                "Hybrid_1" or "Hybrid_2" or "Hybrid_5" or "Hybrid_6" or "Hybrid_7" or "Hybrid_8" or
                "Hybrid_10" or "Hybrid_12" or "Hybrid_13" or "Hybrid_15" or "Hybrid_16" or
                "Hybrid_17" or "Hybrid_18" or "Hybrid_19" or "Hybrid_20" or "Hybrid_21" or "Hybrid_23" or
                "MustangGT3_8" or "MustangGT3_16" or "MustangGT3_48" or "MustangGT3_51" or "MustangGT3_52" or
                "M4GT3_15" or "M4GT3_18" or "M4GT3_22" or "M4GT3_29" or
                "MaseratiGT3_9" or "MaseratiGT3_38" or "M4GT3_39" or "MaseratiGT3_42" or
                "AMGGT3_1" or "AMGGT3_5" or "AMGGT3_6" or
                "SupraGT300_2" or "SupraGT300_3" or "SupraGT300_4" or
                "CorvetteGT3_15" or "CorvetteGT3_18" or "FerrariGT3_1" or "FerrariGT3_7" or
                "FerrariGT3_5" or "FerrariGT3_14" or "FerrariGT3_16" or "FerrariGT3_69" or "GRSupra_3" or "GRSupra_6" or
                "Evo3_9" or "Evo3_13" or "Evo3_15" or "Evo3_17" or "Evo9_16" or "Evo9_17" or
                "Evo9Wide_0" or "EvoX_15" or "EvoX_21" or "EvoX_27" or "Prius_0" or "Prius_1" or
                "Z432_5" or "Z432_6" or "Z240_0" or "Z240_5" or "Ferrari499P_39" or "Ferrari499P_45" or
                "Mazda787B_4" or "Mazda787B_9" or "Porsche963_26" or "Porsche963_27" or "Porsche963_29")
                tex.mipmapFilter=TextureImporterMipFilter.KaiserFilter;
            // Full printed liveries or the A90 cockpit control and display atlas.
            // Keep their authored texel density without increasing the
            // mechanical, plastic or tyre atlases on the rest of the fleet.
            if(map is "M4GT3_15" or "AMGGT3_1" or "SupraGT300_4" or "GRSupra_3" or "FerrariGT3_69")tex.maxTextureSize=4096;
            if(map is "Turbo_3" or "MustangGT3_16" or "M4GT3_22" or "MaseratiGT3_9" or
                "M4GT3_39" or "MaseratiGT3_42" or "AMGGT3_5" or "MustangGT3_48"){
                // Alpha-tested foil. Match the badge cutout in Coachwork.
                tex.alphaIsTransparency=true;
                tex.mipMapsPreserveCoverage=true;
                tex.alphaTestReferenceValue=map=="MustangGT3_48"?.105f:.391f;
            }
        }

        void OnPreprocessTexture()
        {
            if(assetPath.StartsWith("Assets/Resources/Travel/")&&assetPath.EndsWith(".png")||assetPath.StartsWith("Assets/Resources/Insignia/")){
                var pic=(TextureImporter)assetImporter;
                pic.maxTextureSize=4096;
                pic.textureType=TextureImporterType.Default;
                pic.npotScale=TextureImporterNPOTScale.None;
                pic.alphaIsTransparency=true;
                pic.textureCompression=TextureImporterCompression.Uncompressed;
                pic.mipmapEnabled=true;
                pic.filterMode=FilterMode.Trilinear;
                pic.wrapMode=TextureWrapMode.Clamp;
                pic.sRGBTexture=true;
                return;
            }
            if(assetPath.StartsWith("Assets/Resources/Radiance/")){
                var lum=(TextureImporter)assetImporter;
                lum.textureType=TextureImporterType.Default;
                lum.textureShape=TextureImporterShape.Texture2D;
                lum.sRGBTexture=false;
                bool tyreAtlas=assetPath.EndsWith("Wear.png");
                if(tyreAtlas||assetPath.EndsWith("Vault.png")||assetPath.EndsWith("Horizon.png")||
                   assetPath.EndsWith("Slope.png")||assetPath.EndsWith("Relief.png")){
                    lum.maxTextureSize=4096;
                    lum.npotScale=TextureImporterNPOTScale.None;
                    lum.alphaSource=TextureImporterAlphaSource.FromInput;
                    lum.alphaIsTransparency=false;
                    lum.wrapMode=TextureWrapMode.Clamp;
                    lum.anisoLevel=tyreAtlas?8:1;
                    lum.mipmapEnabled=true;
                    lum.filterMode=FilterMode.Trilinear;
                    lum.textureCompression=TextureImporterCompression.CompressedHQ;
                    return;
                }
                bool hdr=assetPath.EndsWith(".hdr");
                lum.maxTextureSize=hdr?4096:2048;
                lum.mipmapEnabled=true;
                lum.filterMode=FilterMode.Trilinear;
                lum.textureCompression=TextureImporterCompression.CompressedHQ;
                lum.anisoLevel=hdr?1:12;
                if(hdr){lum.wrapModeU=TextureWrapMode.Repeat;lum.wrapModeV=TextureWrapMode.Clamp;}
                return;
            }
            if(!assetPath.StartsWith("Assets/Resources/Surface/")&&!assetPath.StartsWith("Assets/Resources/CarMaps/"))return;
            var tex=(TextureImporter)assetImporter;
            bool sky=assetPath.Contains("puresky");
            bool leaves=assetPath.Contains("Grove")||assetPath.Contains("Spectators");
            tex.maxTextureSize=sky||leaves?4096:2048;
            if(leaves){
                tex.npotScale=TextureImporterNPOTScale.None;
                tex.alphaIsTransparency=true;
                tex.mipMapsPreserveCoverage=true;
                tex.alphaTestReferenceValue=.46f;
            }
            tex.textureCompression=TextureImporterCompression.CompressedHQ;
            tex.mipmapEnabled=true;tex.anisoLevel=sky?2:12;
            tex.sRGBTexture=!assetPath.Contains("/Grain");
            tex.filterMode=FilterMode.Trilinear;
            tex.wrapMode=TextureWrapMode.Repeat;
            if(sky)tex.wrapModeV=TextureWrapMode.Clamp;
            if(assetPath.StartsWith("Assets/Resources/CarMaps/"))
                PrintedDetail(tex,Path.GetFileNameWithoutExtension(assetPath));
        }
    }
}
