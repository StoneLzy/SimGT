using System;
using System.IO;
using UnityEngine;

namespace SimGT
{
    // Low-frequency diffuse transport and the two factors of the GGX
    // environment BRDF are integrated offline by Blender/photometry.py.
    public sealed class Photometry:IDisposable
    {
        static readonly string[] maps={"kloofendal_48d_partly_cloudy_puresky","syferfontein_6d_clear_puresky","kloofendal_overcast_puresky"};
        readonly Vector4[] scale=new Vector4[3];
        readonly Vector4[] source=new Vector4[6];
        readonly Vector4[][] coeff=new Vector4[6][];
        readonly Texture2D fg;
        readonly Vector4[] adjusted=new Vector4[9];
        public Photometry(){
            var data=Resources.Load<TextAsset>("Radiance/Light");
            using var q=new BinaryReader(new MemoryStream(data.bytes));
            for(int j=0;j<3;j++){
                q.ReadSingle();q.ReadSingle();
                scale[j]=new Vector4(q.ReadSingle(),q.ReadSingle(),q.ReadSingle(),1);
                for(int i=0;i<2;i++){
                    int k=j*2+i;
                    source[k]=new Vector4(q.ReadSingle(),q.ReadSingle(),q.ReadSingle(),q.ReadSingle());
                    coeff[k]=new Vector4[9];
                    for(int l=0;l<9;l++)
                        coeff[k][l]=new Vector4(q.ReadSingle(),q.ReadSingle(),q.ReadSingle(),0);
                }
            }
            fg=new Texture2D(128,128,TextureFormat.RGHalf,false,true){name="Directional albedo",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            fg.LoadRawTextureData(q.ReadBytes(128*128*4));fg.Apply(false,true);
            Shader.SetGlobalTexture("_GGXLookup",fg);
        }
        int site=-4;
        // All three Eifel routes use the same local survey frame and share
        // one physical set of transfer, solar, radiosity and fixture data.
        internal static string SiteCode(int course)=>Tracks.Code[course] switch {
            "NG" or "NN" or "NE"=>"NG",var code=>code
        };
        void Terrain(int course){
            if(site==course)return;
            site=course;
            if(course<0){Shader.SetGlobalVector("_VaultUV",Vector4.zero);return;}
            string key=SiteCode(course);
            string prefix="Radiance/"+key;
            var sky=Resources.Load<Texture2D>(prefix+"Vault");
            var moment=Resources.Load<Texture2D>(prefix+"Horizon");
            if(!sky||!moment){Shader.SetGlobalVector("_VaultUV",Vector4.zero);return;}
            Shader.SetGlobalTexture("_Vault",sky);
            Shader.SetGlobalTexture("_SkyAccess",moment);
            Shader.SetGlobalVector("_VaultUV",course switch{
                0=>new Vector4(-172,-274,1/655.36f,1),1=>new Vector4(-653,-696,1/1228.8f,1),
                2=>new Vector4(-1245,-1094,1/2293.76f,1),3=>new Vector4(-880,-873,1/1760f,1),
                4=>new Vector4(-1300,-779,1/1344f,1),5=>new Vector4(-905,-1060,1/2400f,1),
                6=>new Vector4(-1270,-1090,1/2460f,1),7=>new Vector4(-1045,-868,1/2048f,1),8=>new Vector4(-954,-899,1/2280f,1),
                9=>new Vector4(-858,-1150,1/2192f,1),
                10=>new Vector4(-1360,-1296,1/2560f,1),
                11=>new Vector4(-930,-1296,1/2112f,1),
                12=>new Vector4(-970,-1070,1/2048f,1),
                _ when key=="NG"=>new Vector4(-2208,-1664,1/6912f,1),_=>Vector4.zero});
            Shader.SetGlobalVector("_VaultLevels",course switch{
                0=>new Vector4(-8,58,0,0),1=>new Vector4(-15,127,0,0),
                2=>new Vector4(-20,110,1,0),3=>new Vector4(-74,244,0,1),
                4=>new Vector4(-33,120,0,0),5=>new Vector4(-20,100,0,0),
                6=>new Vector4(-38,236,0,0),7=>new Vector4(-42,197,0,0),8=>new Vector4(-24,141,0,0),
                9=>new Vector4(-14,102,0,0),
                10=>new Vector4(-12,92,0,0),
                11=>new Vector4(-8,92,0,0),
                12=>new Vector4(-5,84,0,0),
                _ when key=="NG"=>new Vector4(-144,416,0,0),_=>Vector4.zero});
        }
        int clearIndex;
        public Vector4 Light(int course,Sky sky,DayPart part=DayPart.Noon){
            Terrain(course);
            int j=Weather.Texture(sky,part),k=j*2+Tracks.LightSite(course);
            clearIndex=k;
            var light=source[k];
            Shader.SetGlobalVectorArray("_LightSH",coeff[k]);
            Shader.SetGlobalVector("_SkyMultiplier",scale[j]);
            if(course>=0){
                var main=Resources.Load<Texture2D>("Radiance/"+maps[j]);
                Shader.SetGlobalTexture("_Horizon",main);
                Shader.SetGlobalTexture("_CloudyHorizon",Weather.MixedSky(sky)?Resources.Load<Texture2D>("Radiance/"+maps[2]):main);
                Shader.SetGlobalVector("_ShiftSky",Weather.MixedSky(sky)?scale[2]:scale[j]);
            }
            Shader.SetGlobalFloat("_DualSky",Weather.MixedSky(sky)?1:0);
            return light;
        }
        public void Overcast(Weather w){
            var dome=Atmosphere.CoveredDome(w);
            Vector4 mul=Vector4.Scale(scale[2],new Vector4(dome.x,dome.y,dome.z,1));
            // Dynamic weather blends the second dome itself. Modulating
            // the clear horizon as well would count the cloud front twice.
            Shader.SetGlobalVector(clearIndex>=4?"_SkyMultiplier":"_ShiftSky",mul);
        }
        public void Front(float overcast){
            if(site<0)return;
            int index=Tracks.LightSite(site);
            for(int i=0;i<adjusted.Length;i++)
                adjusted[i]=Vector4.LerpUnclamped(coeff[clearIndex][i],coeff[4+index][i],overcast);
            Shader.SetGlobalVectorArray("_LightSH",adjusted);
            Shader.SetGlobalFloat("_DualSky",overcast);
        }
        public void Dispose(){VFX.Drop(fg);}
    }
}
