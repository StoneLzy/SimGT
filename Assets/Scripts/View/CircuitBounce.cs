using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // Sparse transport coefficients are independent of the weather.
    // Relighting never traces on the main thread. The same field feeds
    // both cars and static objects, including in a mirror or a replay.
    internal sealed class CircuitBounce : IDisposable
    {
        const int Words=44;
        const int Header=0x31494753;
        readonly Vector3[] directions=new Vector3[4];
        int track=-1,pass,count;
        ComputeShader light;
        ComputeBuffer buffer;
        RenderTexture atlas;
        Vector3 beforeDome,beforeDirect;
        Vector4 beforeAzimuth,beforeLamps;
        bool steady,hadMap;
        internal bool uniformCloud,flatAperture;
        bool priorFlat,hasMoments;
        SkyAperture aperture;
        float shadowTime;
        internal RenderTexture Field=>Active?atlas:null;
        internal bool Projected=>Active&&hadMap;
        static readonly int activeId=Shader.PropertyToID("_TransferActive");
        static readonly int fieldId=Shader.PropertyToID("_DiffuseField");
        public bool Active => buffer!=null&&atlas&&atlas.IsCreated();

        public void Prepare(int venue){
            if(venue==track&&Active)return;
            Dispose();
            if(venue<0||!SystemInfo.supportsComputeShaders||!SystemInfo.supports2DArrayTextures||
                !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf))return;
            light=Resources.Load<ComputeShader>("FX/RadianceField");
            if(!light||!light.HasKernel("Relight"))return;
            pass=light.FindKernel("Relight");
            if(!light.IsSupported(pass))return;
            var source=Resources.Load<TextAsset>("Radiance/"+Photometry.SiteCode(venue)+"Bounce");
            if(!source)return;
            using var stream=new MemoryStream(source.bytes,false);
            using var file=new BinaryReader(stream);
            if(file.ReadInt32()!=Header)throw new InvalidDataException("Unknown circuit transfer format");
            int width=file.ReadInt32();
            count=file.ReadInt32();
            if(width<32||width>1024||count<1||count>180000)throw new InvalidDataException("Unexpected transfer dimensions");
            for(int i=0;i<4;i++)directions[i]=new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
            int bytes=count*Words*4;
            byte[] data=new byte[bytes];
            using(var unzip=new DeflateStream(stream,CompressionMode.Decompress,true)){
                int read=0;
                while(read<bytes){
                    int add=unzip.Read(data,read,bytes-read);
                    if(add==0)throw new InvalidDataException("Short circuit transfer");
                    read+=add;
                }
            }
            atlas=new RenderTexture(width,width,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){
                dimension=TextureDimension.Tex2DArray,volumeDepth=6,enableRandomWrite=true,
                useMipMap=false,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
                name="Local diffuse irradiance"
            };
            if(!atlas.Create()){Dispose();return;}
            var prior=RenderTexture.active;
            for(int side=0;side<6;side++){
                Graphics.SetRenderTarget(atlas,0,CubemapFace.Unknown,side);
                GL.Clear(false,true,Color.clear);
            }
            RenderTexture.active=prior;
            buffer=new ComputeBuffer(count*Words,4,ComputeBufferType.Structured);
            uint[] words=new uint[count*Words];
            Buffer.BlockCopy(data,0,words,0,bytes);
            // Word 3 is the first high-byte moment. Old SGI1 fields
            // left all six high bytes zero. Encoded moments reserve zero.
            hasMoments=(words[3]>>24)!=0;
            aperture??=new SkyAperture();
            buffer.SetData(words);
            track=venue;
        }

        public void Relight(Vector3 sun,Vector3 direct,Vector3 diffuse,Weather w,float power,float wet){
            if(!Active)return;
            Vector4 mix=default;
            float sum=0;
            for(int i=0;i<4;i++){
                float match=1/(.012f+(sun-directions[i]).sqrMagnitude);
                mix[i]=match*match;sum+=mix[i];
            }
            mix/=sum;
            var projection=Shader.GetGlobalVector("_CloudPlane");
            bool map=!uniformCloud&&projection.z>0&&w.overcast<.992f&&w.night<.999f;
            bool fresh=(map!=hadMap)||(map&&shadowTime!=w.clock);
            Vector4 lamps=new Vector4(power,1.232f,wet,0);
            if(steady&&!fresh&&flatAperture==priorFlat&&(beforeAzimuth-mix).sqrMagnitude<1.6e-6f&&
                (beforeDome-diffuse).sqrMagnitude<.000002f*(.002f+diffuse.sqrMagnitude)&&
                (beforeDirect-direct).sqrMagnitude<.000003f*(.006f+direct.sqrMagnitude)&&
                (beforeLamps-lamps).sqrMagnitude<.000004f)return;
            beforeAzimuth=mix;beforeDome=diffuse;beforeDirect=direct;beforeLamps=lamps;steady=true;
            light.SetInt("_Count",count);
            light.SetVector("_DayMix",mix);
            light.SetVector("_DomeIncident",diffuse);
            priorFlat=flatAperture;
            aperture.Upload(light,w,sun,hasMoments&&!flatAperture);
            light.SetVector("_SolarIncident",direct);
            var domain=Shader.GetGlobalVector("_VaultUV");
            var levels=Shader.GetGlobalVector("_VaultLevels");
            var terrain=Shader.GetGlobalTexture("_Vault");
            var opacity=Shader.GetGlobalTexture("_WeatherMap");
            map=map&&domain.z>0&&terrain&&opacity;
            shadowTime=w.clock;hadMap=map;
            light.SetTexture(pass,"_TerrainData",map?terrain:Texture2D.blackTexture);
            light.SetTexture(pass,"_DomeMask",map?opacity:Texture2D.blackTexture);
            light.SetVector("_CloudSite",map?projection:Vector4.zero);
            light.SetVector("_TerrainUV",new Vector4(domain.x,domain.y,domain.z>0?1/domain.z:0,1f/atlas.width));
            light.SetVector("_HeightCode",new Vector4(levels.x,levels.y,levels.z,track==9?1:0));
            float slope=1/Mathf.Sqrt(sun.y*sun.y+.00112f);
            light.SetFloat("_SolarSlopeX",sun.x*slope);light.SetFloat("_SolarSlopeZ",sun.z*slope);
            float cover=Mathf.Clamp01(w.cloud*1.38f-.22f);
            float attenuation=Mathf.Lerp(.563f,.871f,cover)*(1-.79f*w.shower)*(1-w.night);
            light.SetVector("_CloudData",new Vector4(.46f*cover,attenuation,0,1-.23f*w.cloud*(1-w.overcast)));
            light.SetVector("_Luminaires",lamps);
            light.SetBuffer(pass,"_Sites",buffer);
            light.SetTexture(pass,"_Radiance",atlas);
            light.Dispatch(pass,(count+63)/64,1,1);
            Shader.SetGlobalTexture(fieldId,atlas);Shader.SetGlobalFloat(activeId,1);
        }
        public void Dispose(){
            Shader.SetGlobalFloat(activeId,0);
            VFX.Release(ref atlas);buffer?.Release();buffer=null;
            track=-1;steady=hadMap=false;
        }
    }
}
