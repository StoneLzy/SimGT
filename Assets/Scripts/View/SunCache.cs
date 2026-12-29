using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // The built-in cascades cover nearby moving objects. Farther away and
    // in reflection passes, retain the skyline, bridges and hills relative
    // to the actual sun. Two neighbouring sun angles share a single atlas.
    sealed class SunCache:IDisposable
    {
        Mesh caster;
        Material writer;
        RenderTexture atlas;
        int venue=-1;
        Sky sky;
        DayPart part;
        Vector3 centre;
        float across,height;
        readonly int[] keys={-1,-1};
        readonly Matrix4x4[] projections=new Matrix4x4[2];
        readonly Vector4[] increments=new Vector4[2];
        static readonly int
            values=Shader.PropertyToID("_SunCoverage"),depth=Shader.PropertyToID("_SunCast"),
            frameA=Shader.PropertyToID("_SunFrameA"), frameB=Shader.PropertyToID("_SunFrameB"),
            stepA=Shader.PropertyToID("_CastStepA"), stepB=Shader.PropertyToID("_CastStepB"),
            view=Shader.PropertyToID("_CasterVP");
        internal int Draws{get;private set;}

        static Mesh Read(int which){
            var data=Resources.Load<TextAsset>("Radiance/"+Photometry.SiteCode(which)+"Solar");
            if(!data)return null;
            using var stream=new MemoryStream(data.bytes,false);
            using var reader=new BinaryReader(stream);
            if(reader.ReadInt32()!=0x31534753)throw new InvalidDataException("Unknown solar geometry");
            int v=reader.ReadInt32(),n=reader.ReadInt32();
            if(v<500||v>900000||n<2000||n>2030000||n%3!=0)
                throw new InvalidDataException("Unexpected solar geometry count");
            Vector3 Triple()=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            Vector3 lower=Triple(),scale=Triple();
            var bytes=new byte[v*6+n*4];
            using(var unzip=new DeflateStream(stream,CompressionMode.Decompress,true)){
                int pos=0;
                while(pos<bytes.Length){
                    int take=unzip.Read(bytes,pos,bytes.Length-pos);
                    if(take<=0)throw new InvalidDataException("Short solar geometry");
                    pos+=take;
                }
            }
            var verts=new Vector3[v];
            var triangles=new int[n];
            for(int i=0,j=0;i<v;i++,j+=6)
                verts[i]=new Vector3(lower.x+scale.x*(bytes[j]|bytes[j+1]<<8),
                    lower.y+scale.y*(bytes[j+2]|bytes[j+3]<<8),lower.z+scale.z*(bytes[j+4]|bytes[j+5]<<8));
            Buffer.BlockCopy(bytes,v*6,triangles,0,n*4);
            var geo=new Mesh{name="Solar geometry "+Tracks.Code[which],indexFormat=IndexFormat.UInt32,vertices=verts};
            geo.SetIndices(triangles,MeshTopology.Triangles,0,false);
            geo.UploadMeshData(true);
            return geo;
        }
        SkyVariation outlook;
        public void Prepare(int course,Sky conditions,DayPart period,SkyVariation variation=default){
            outlook=variation;
            if(venue!=course||period==DayPart.Night||conditions==Sky.Storm)Dispose();
            venue=course;sky=conditions;part=period;
            keys[0]=keys[1]=-1;
            Shader.SetGlobalVector(values,Vector4.zero);
            var uv=Shader.GetGlobalVector("_VaultUV");
            var levels=Shader.GetGlobalVector("_VaultLevels");
            if(venue<0||uv.z<=0)return;
            float span=1f/uv.z;
            centre=new Vector3(uv.x+span*.5f,levels.x+levels.y*.5f,uv.y+span*.5f);
            across=span*1.427f;
            height=Mathf.Max(260f,levels.y+90f);
        }
        bool Ready(int quality){
            int width=quality==3?3072:2048;
            if(atlas&&atlas.width==width&&atlas.IsCreated())return true;
            if(!SystemInfo.supports2DArrayTextures||SystemInfo.maxTextureSize<width||
                !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat)||
                !SystemInfo.SupportsBlendingOnRenderTextureFormat(RenderTextureFormat.RFloat))return false;
            if(!caster)caster=Read(venue);
            if(!caster)return false;
            if(!writer)writer=VFX.Paint("SolarDepth");
            ReleaseMap();
            atlas=new RenderTexture(width,quality==3?1792:1152,0,RenderTextureFormat.RFloat,RenderTextureReadWrite.Linear){
                dimension=TextureDimension.Tex2DArray,volumeDepth=2,filterMode=FilterMode.Point,
                wrapMode=TextureWrapMode.Clamp,useMipMap=false,name="Distant sun visibility"
            };
            if(!atlas.Create()){ReleaseMap();return false;}
            return true;
        }
        static Vector4 Axis(Vector3 d,Vector3 origin,float offset)=>
            new Vector4(d.x,d.y,d.z,offset-Vector3.Dot(d,origin));
        void Render(int tick,float seconds,Vector4 bearing){
            int i=tick&1;
            if(keys[i]==tick)return;
            var sample=Weather.At(sky,seconds,Tracks.Temperate(venue),part);
            outlook.Solar(ref sample);
            Vector3 sun=Atmosphere.Direction(sample,bearing);
            Vector3 x=Vector3.Cross(Vector3.up,sun).normalized,y=Vector3.Cross(sun,x);
            float up=across*Mathf.Abs(sun.y)+height;
            var m=Matrix4x4.identity;
            m.SetRow(0,Axis(x/across,centre,.5f));
            m.SetRow(1,Axis(y/up,centre,.5f));
            // The maximum-depth blend clears to zero. On a 6.9-km square
            // the old 4096-m bias clips one corner at a grazing sun angle.
            m.SetRow(2,Axis(sun,centre,Mathf.Max(4096f,.5f*(across+height))));
            // Pass physical texel dimensions for receiver-plane correction.
            increments[i]=new Vector4(across*across/atlas.width,up*up/atlas.height,0,0);
            projections[i]=m;
            writer.SetMatrix(view,m);
            RenderTexture previous=RenderTexture.active;
            try{
                Graphics.SetRenderTarget(atlas,0,CubemapFace.Unknown,i);
                GL.Clear(false,true,Color.clear);
                if(!writer.SetPass(0))throw new InvalidOperationException("Unavailable solar pass");
                Graphics.DrawMeshNow(caster,Matrix4x4.identity);
            }finally{RenderTexture.active=previous;}
            keys[i]=tick;Draws++;
        }
        public void Update(Weather w,Vector4 bearing,int quality,float strength){
            strength*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.83f,.999f,w.night));
            if(quality<2||venue<0||strength<.001f||!Ready(quality)){
                if(quality<2&&atlas)ReleaseMap();
                Shader.SetGlobalVector(values,Vector4.zero);
                return;
            }
            float step=part==DayPart.Cycle?.375f:part==DayPart.Dawn||part==DayPart.Dusk?8f:12f;
            float time=Mathf.Max(0,w.clock)/step;
            int key=Mathf.FloorToInt(time);
            Render(key,key*step,bearing);
            Render(key+1,(key+1)*step,bearing);
            // Slot assignment is based on absolute simulation time, even
            // during scrubbing. A given timestamp is independent of history.
            float blend=time-key;
            Shader.SetGlobalMatrix(frameA,projections[0]);Shader.SetGlobalMatrix(frameB,projections[1]);
            Shader.SetGlobalVector(stepA,increments[0]);Shader.SetGlobalVector(stepB,increments[1]);
            Shader.SetGlobalTexture(depth,atlas);
            Shader.SetGlobalVector(values,new Vector4(atlas.width,atlas.height,strength,(key&1)==0?blend:1-blend));
        }
        internal void Bind(ComputeShader test,int kernel){
            test.SetMatrix(frameA,projections[0]);test.SetMatrix(frameB,projections[1]);
            test.SetVector(stepA,increments[0]);test.SetVector(stepB,increments[1]);
            test.SetTexture(kernel,depth,atlas);test.SetVector(values,Shader.GetGlobalVector(values));
        }
        void ReleaseMap(){
            if(atlas){Shader.SetGlobalTexture(depth,null);atlas.Release();VFX.Drop(atlas);atlas=null;}
            keys[0]=keys[1]=-1;
        }
        public void Dispose(){
            Shader.SetGlobalVector(values,Vector4.zero);
            ReleaseMap();
            VFX.Drop(caster);caster=null;VFX.Drop(writer);writer=null;venue=-1;
        }
    }
}
