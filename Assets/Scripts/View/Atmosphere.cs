using System;
using UnityEngine;
using System.IO;
using UnityEngine.Experimental.Rendering;

namespace SimGT
{
    // Sun-relative radiance table, a three-dimensional cloud density field
    // and a moving horizontal weather map. Sky updates are amortised in
    // strips containing every elevation, then reprojected between sweeps.
    public sealed class Atmosphere:IDisposable
    {
        readonly Texture2D sky,front,drops;
        readonly NightVault nightSky=new NightVault();
        public void Location(int venue,DayPart part)=>nightSky.Prepare(venue,part,clouds);
        readonly Texture3D volume;
        readonly Vector3[] direct,up;
        readonly int n,m,k;
        readonly Material clouds,shadow;
        RenderTexture shade;
        Vector4 footprint;
        float projected=-100;
        const int slices=64;
        RenderTexture first,second,scratch;
        int next;
        float previousTime=-100,started;
        bool valid;
        Vector4 firstOrigin,secondOrigin;
        public Atmosphere()
        {
            var bytes=Resources.Load<TextAsset>("Radiance/Air").bytes;
            using var reader=new BinaryReader(new MemoryStream(bytes));
            n=reader.ReadInt32();m=reader.ReadInt32();k=reader.ReadInt32();
            direct=new Vector3[k*2];up=new Vector3[k*2];
            for(int i=0;i<k*2;i++){
                reader.ReadSingle();
                direct[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                up[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            }
            sky=new Texture2D(n,m*k*2,TextureFormat.RGBAHalf,false,true){
                name="Angular sky radiance",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            sky.LoadRawTextureData(reader.ReadBytes(n*m*k*16));sky.Apply(false,true);
            front=new Texture2D(1024,1024,TextureFormat.RGBA32,true,true){
                name="Meteorology",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat};
            front.SetPixelData(Resources.Load<TextAsset>("Radiance/Front").bytes,0);
            front.Apply(true,true);
            volume=new Texture3D(128,128,128,GraphicsFormat.R8G8B8A8_UNorm,TextureCreationFlags.MipChain){
                name="Erosion field",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat};
            volume.SetPixelData(Resources.Load<TextAsset>("Radiance/Vapour").bytes,0);
            volume.Apply(true,true);
            drops=new Texture2D(1024,1024,TextureFormat.RGBA32,true,true){
                name="Water on glass",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat,anisoLevel=4};
            drops.SetPixelData(Resources.Load<TextAsset>("Radiance/Beads").bytes,0);
            drops.Apply(true,true);
            Shader.SetGlobalTexture("_Drops",drops);
            clouds=VFX.Paint("Clouds");
            clouds.SetTexture("_Vapour",volume);clouds.SetTexture("_WeatherMap",front);
            shadow=VFX.Paint("Clouds");
            shadow.SetTexture("_Vapour",volume);shadow.SetTexture("_WeatherMap",front);
            Shader.SetGlobalTexture("_Vortex",volume);
            Shader.SetGlobalTexture("_WeatherMap",front);
            Shader.SetGlobalTexture("_AirLut",sky);
        }
        public void Reset(){
            previousTime=projected=-100;
            var uv=Shader.GetGlobalVector("_VaultUV");
            var levels=Shader.GetGlobalVector("_VaultLevels");
            float width=uv.z>0?1/uv.z:0;
            footprint=new Vector4(uv.x+width*.5f,uv.y+width*.5f,Mathf.Max(1800,1.68f*width),levels.x+levels.y*.44f);
            Shader.SetGlobalVector("_CloudPlane",Vector4.zero);
            Shader.SetGlobalTexture("_WeatherMap",front);
        }
        internal bool simpleClouds;
        internal bool latitudeCheck; // paired measurements only
        internal void ProjectClouds(Weather w,int quality,bool jump){
            bool dark=w.night>=.999f;
            if(quality<2||simpleClouds||dark){
                Shader.SetGlobalVector("_CloudPlane",new Vector4(0,0,dark?-1:0,0));
                Shader.SetGlobalTexture("_WeatherMap",front);
                projected=-100;
                return;
            }
            int pixels=quality>=3?128:96;
            if(!shade||shade.width!=pixels||!shade.IsCreated()){
                VFX.Release(ref shade);
                var format=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf)?
                    RenderTextureFormat.RHalf:RenderTextureFormat.ARGBHalf;
                shade=new RenderTexture(pixels,pixels,0,format,RenderTextureReadWrite.Linear){
                    name="Cloud transmission",useMipMap=false,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                };
                if(quality>=3)shadow.EnableKeyword("SG_FINE");else shadow.DisableKeyword("SG_FINE");
                projected=-100;
            }
            if(jump||projected!=w.clock){
                shadow.SetVector("_ShadowFootprint",footprint);
                Graphics.Blit(null,shade,shadow,1);
                projected=w.clock;
            }
            Shader.SetGlobalTexture("_WeatherMap",shade);
            Shader.SetGlobalVector("_CloudPlane",new Vector4(footprint.x,footprint.y,1/footprint.z,footprint.w));
        }
        void BeginCloudDeck(){
            // All latitudes of a sweep must use the same illumination
            // and density profile, including during an incoming front.
            clouds.SetVector("_RainState",Shader.GetGlobalVector("_RainState"));
            clouds.SetVector("_SkyState",Shader.GetGlobalVector("_SkyState"));
            clouds.SetVector("_Drift",Shader.GetGlobalVector("_Drift"));
            clouds.SetVector("_SunDir",Shader.GetGlobalVector("_SunDir"));
            clouds.SetVector("_SunEnergy",Shader.GetGlobalVector("_SunEnergy"));
            clouds.SetVector("_SkyEnergy",Shader.GetGlobalVector("_SkyEnergy"));
        }
        static float SatSun(Weather w)=>Mathf.Clamp01((.52f-w.cloud)*3.13f)*(1-w.overcast)*(1-w.evening)*(1-w.night);
        public static Vector3 Direction(Weather w,Vector4 bearing){
            float angle=w.altitude*Mathf.Deg2Rad;
            float theta=Mathf.Atan2(bearing.z,bearing.x)+w.azimuth+Mathf.Min(w.clock,380)*.00012f;
            return new Vector3(Mathf.Cos(theta)*Mathf.Cos(angle),Mathf.Sin(angle),Mathf.Sin(theta)*Mathf.Cos(angle));
        }
        // Radiance below a cloud deck follows solar elevation, even when
        // the sun itself is invisible. Match the overcast horizon, clouds,
        // aerial perspective and secondary transport in scene-linear units.
        internal static Vector3 CoveredDome(Weather w){
            if(w.overcast<=0||w.night>=1)return Vector3.one;
            float altitude=Mathf.Clamp01(Mathf.Sin(w.altitude*Mathf.Deg2Rad)/.689f);
            float open=Mathf.Lerp(.41f,1f,Mathf.Pow(altitude,.71f));
            float twilight=w.evening*(1-altitude)*(1-.48f*w.heavy);
            Vector3 tint=Vector3.Lerp(new Vector3(1.157f,.973f,.848f),new Vector3(.887f,.982f,1.066f),w.blueHour);
            var daylight=Vector3.Lerp(Vector3.one,tint,twilight)*open;
            return Vector3.Lerp(daylight,Vector3.one,w.night*w.night);
        }

        internal static float HeightIndex(float altitude,int count)=>
            Mathf.Pow(Mathf.Clamp01((altitude-1.5f)/62f),1/1.73f)*(count-1);
        public void Sun(Weather w,Vector4 bearing,out Vector3 direction,out Vector3 irradiance,out Vector3 diffuse){
            float index=HeightIndex(w.altitude,k);
            int i=Mathf.Min(k-2,(int)index);
            float frac=index-i;
            direction=Direction(w,bearing);
            Vector3 Read(Vector3[] a)=>Vector3.Lerp(Vector3.Lerp(a[i],a[i+1],frac),Vector3.Lerp(a[k+i],a[k+i+1],frac),w.haze);
            float skyGain=Mathf.Lerp(1.72f,2.16f,w.evening);
            irradiance=Read(direct)*Mathf.Lerp(.928f,1.36f,w.evening)*(1-.958f*w.overcast);
            diffuse=Read(up)*skyGain;
            Vector3 veil=Vector3.Lerp(new Vector3(.208f,.21f,.223f),new Vector3(.134f,.107f,.108f),w.evening);
            diffuse+=veil*Mathf.Clamp01((w.cloud-.18f)*2.11f);
            diffuse=Vector3.Lerp(diffuse,Vector3.Scale(new Vector3(.482f,.536f,.637f),CoveredDome(w)),w.overcast);
            // Daylight supply, in linear space, before the camera meters.
            // Lower the diffuse dome together with the cloud base. Keeping
            // a bright old irradiance field would flatten the wet asphalt.
            float sunlight=SatSun(w);
            irradiance*=1f+.061f*sunlight;
            diffuse+=new Vector3(.094f,.103f,.107f)*sunlight;
            float heavy=w.heavy;
            float dawn=w.blueHour*(1-.7f*w.overcast);
            irradiance=Vector3.Scale(irradiance,new Vector3(1-.747f*heavy,1-.689f*heavy,1-.618f*heavy));
            diffuse=Vector3.Scale(diffuse,new Vector3(1-.649f*heavy,1-.616f*heavy,1-.572f*heavy));
            if(dawn>0){
                irradiance=Vector3.Scale(irradiance,Vector3.Lerp(Vector3.one,new Vector3(.908f,.85f,.894f),dawn));
                diffuse=Vector3.Scale(diffuse,Vector3.Lerp(Vector3.one,new Vector3(.695f,.824f,.996f),dawn));
            }
            if(w.night>0){
                nightSky.Sidereal(w);
                irradiance=Vector3.Lerp(irradiance,new Vector3(.0041f,.0061f,.0113f)*Mathf.Lerp(1,.094f,w.overcast),w.night);
                diffuse=Vector3.Lerp(diffuse,Vector3.Lerp(new Vector3(.00513f,.00766f,.0132f),new Vector3(.0098f,.0123f,.0171f),w.overcast)*(1-.351f*w.heavy),w.night);
            }
            Shader.SetGlobalVector("_AirIndex",new Vector4(.5f/n,.5f/m,i,.5f/k));
            Shader.SetGlobalVector("_AirScales",new Vector4(frac,skyGain,0,0));
            Shader.SetGlobalVector("_SkyState",new Vector4(w.cloud,w.shower,w.haze,w.evening));
            Shader.SetGlobalVector("_Drift",new Vector4(w.windX,w.windZ,w.ceiling,w.thickness));
            Shader.SetGlobalFloat("_RaceClock",w.clock);
        }
        public void Draw(Vector3 anchor,Weather w,int quality){
            var saved=RenderTexture.active;
            int size=quality==3?2560:quality==2?2048:quality==1?1280:768;
            int height=size/4;
            int steps=quality==3?41:quality==2?32:quality==1?22:15;
            var origin=new Vector4(anchor.x+w.windX,anchor.z+w.windZ,w.ceiling+w.thickness*.38f,0);
            int columns=latitudeCheck?size:size/slices;
            int rows=latitudeCheck?height/slices:height;
            if(!first||first.width!=size||scratch.width!=columns){
                VFX.Release(ref first);VFX.Release(ref second);VFX.Release(ref scratch);
                first=VFX.Target(size,height,0,"Clouds A");
                second=VFX.Target(size,height,0,"Clouds B");
                scratch=VFX.Target(columns,rows,0,"Cloud radiance sweep");
                first.wrapModeU=second.wrapModeU=TextureWrapMode.Repeat;
                Reset();
            }
            bool jump=w.clock<previousTime-.001f||w.clock-previousTime>1.75f||(origin-firstOrigin).sqrMagnitude>784000;
            ProjectClouds(w,quality,jump);
            if(jump){
                BeginCloudDeck();
                clouds.SetVector("_Origin",origin);clouds.SetVector("_Slice",new Vector4(0,1,steps,0));
                Graphics.Blit(null,first,clouds,0);
                next=0;valid=false;firstOrigin=secondOrigin=origin;started=w.clock;
            }else if(w.clock!=previousTime){
                float perCycle=quality>1?1.13f:1.66f;
                if(next>=slices&&w.clock-started>perCycle+.346f){
                    (first,second)=(second,first);
                    firstOrigin=secondOrigin;started=w.clock;next=0;valid=false;
                }
                // Every strip contains both shallow and vertical paths. The
                // blend starts only after all 64 have been copied. No visible
                // seam follows the scan, including at longitude zero.
                if(next==0){secondOrigin=origin;BeginCloudDeck();}
                if(next<slices&&w.clock-started>=perCycle*next/slices){
                    clouds.SetVector("_Origin",secondOrigin);
                    clouds.SetVector("_Slice",new Vector4((float)next/slices,1f/slices,steps,latitudeCheck?0:height/slices));
                    Graphics.Blit(null,scratch,clouds,0);
                    Graphics.CopyTexture(scratch,0,0,0,0,columns,rows,second,0,0,
                        latitudeCheck?0:next*columns,latitudeCheck?next*rows:0);
                    next++;valid=next==slices;
                    if(valid)started=w.clock-perCycle;
                }
            }
            Shader.SetGlobalVector("_DeckA",firstOrigin);
            Shader.SetGlobalVector("_DeckB",secondOrigin);
            Shader.SetGlobalTexture("_CloudLow",first);
            Shader.SetGlobalTexture("_CloudHigh",valid?second:first);
            Shader.SetGlobalFloat("_BlendDeck",valid?Mathf.SmoothStep(0,1,Mathf.Clamp01((w.clock-started-(quality>1?1.13f:1.66f))/.314f)):0);
            RenderTexture.active=saved;
            previousTime=w.clock;
        }
        public void Dispose(){
            VFX.Release(ref first);VFX.Release(ref second);VFX.Release(ref scratch);
            nightSky.Dispose();
            VFX.Release(ref shade);VFX.Drop(shadow);
            VFX.Drop(clouds);VFX.Drop(drops);VFX.Drop(front);VFX.Drop(volume);VFX.Drop(sky);
        }
    }
}
