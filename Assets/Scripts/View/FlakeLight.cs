using System;
using UnityEngine;

namespace SimGT
{
    // Share two prefiltered lighting integrals across all cars and all
    // samples of the main lens. No new cameras or per-fragment blur taps.
    internal sealed class FlakeLight:IDisposable
    {
        const int Taps=40;
        readonly ComputeShader filter;
        readonly int pass;
        readonly Vector4[] directions=new Vector4[Taps*2];
        readonly Texture2D finish;
        RenderTexture lobes;
        public FlakeLight(){
            finish=new Texture2D(768,768,TextureFormat.RGBA32,true,true){
                name="Resin slopes and flake distribution",filterMode=FilterMode.Trilinear,
                wrapMode=TextureWrapMode.Repeat,anisoLevel=1
            };
            finish.SetPixelData(Resources.Load<TextAsset>("Radiance/SealCoat").bytes,0);
            finish.Apply(true,true);
            Shader.SetGlobalTexture("_Resin",finish);
            if(!SystemInfo.supportsComputeShaders||
                !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf))return;
            filter=Resources.Load<ComputeShader>("FX/FlakeLight");
            if(!filter)return;
            pass=filter.FindKernel("Prefilter");
            // GGX importance sampling in the local reflection frame at
            // V=N. Restrict the CDF to the upper hemisphere. The angular
            // footprint of each sample sets its own trilinear probe mip.
            for(int band=0;band<2;band++){
                double a=band==0?.364:.156;
                double limit=1/(1+a*a);
                for(int i=0;i<Taps;i++){
                    double u=(i+.5)*limit/Taps;
                    double h2=(1-u)/(1+(a*a-1)*u);
                    double z=2*h2-1,r=Math.Sqrt(1-z*z),t=2.39996322973*i;
                    double g=1+(a*a-1)*h2;
                    double d=6*limit*g*g/(Taps*a*a);
                    directions[i+band*Taps]=new Vector4((float)(r*Math.Cos(t)),(float)(r*Math.Sin(t)),
                        (float)z,(float)(.5*Math.Log(d,2)-.2));
                }
            }
        }
        public void Update(RenderTexture source){
            if(!filter){Shader.SetGlobalFloat("_FlakesReady",0);return;}
            if(!lobes){
                lobes=new RenderTexture(128,128,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){
                    name="Paint pigment irradiance",enableRandomWrite=true,filterMode=FilterMode.Bilinear,
                    wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp
                };
                lobes.Create();
                filter.SetVectorArray("_Lobes",directions);
            }
            filter.SetFloat("_LogSize",Mathf.Log(source.width,2));
            filter.SetTexture(pass,"_Scene",source);
            filter.SetTexture(pass,"_Scatter",lobes);
            filter.Dispatch(pass,16,16,1);
            Shader.SetGlobalTexture("_PaintLight",lobes);
            Shader.SetGlobalFloat("_FlakesReady",1);
        }
        public void Dispose(){
            Shader.SetGlobalFloat("_FlakesReady",0);
            VFX.Release(ref lobes);
            VFX.Drop(finish);
        }
    }
}
