using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // Only the primary lens integrates local scattering. Every mirror,
    // capture, transparent surface and the hills keep the same extinction law.
    internal sealed class RainVolume : IDisposable
    {
        const CameraEvent phase=CameraEvent.BeforeForwardAlpha;
        readonly VehicleLights vehicles;
        readonly Camera lens;
        CommandBuffer compose;
        Material draw;
        ComputeShader scatter;
        RenderTexture sources,layers;
        int sample,march;
        bool attached,unsupported;
        internal bool disabled,reverseAxis;
        internal Texture3D registration;
        internal Vector4 factors=Vector4.one;
        internal bool Active=>attached;
        internal RenderTexture Exposure=>attached?layers:null;
        public RainVolume(Camera camera,VehicleLights lights){
            lens=camera;vehicles=lights;
        }
        static RenderTexture Buffer(int w,int h,int s,string name){
            var rt=new RenderTexture(w,h,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){
                name=name,dimension=TextureDimension.Tex3D,volumeDepth=s,
                enableRandomWrite=true,useMipMap=false,autoGenerateMips=false,
                filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
            };
            if(!rt.Create()){VFX.Drop(rt);return null;}
            return rt;
        }
        static readonly int axisId=Shader.PropertyToID("_RainAxis");
        static readonly int farId=Shader.PropertyToID("_RainFar");
        static readonly int cellId=Shader.PropertyToID("_RainCell");
        void Unhook(){
            Shader.SetGlobalFloat(farId,0);
            if(attached&&lens)lens.RemoveCommandBuffer(phase,compose);
            attached=false;
        }
        void Release(){
            Unhook();
            compose?.Clear();
            VFX.Release(ref sources);VFX.Release(ref layers);
        }
        bool Prepare(int w,int h,int d){
            if(unsupported)return false;
            if(!scatter){
                unsupported=true;
                if(!SystemInfo.supportsComputeShaders||!SystemInfo.supports3DRenderTextures||
                    !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf))return false;
                scatter=Resources.Load<ComputeShader>("FX/RainAir");
                if(!scatter||!scatter.HasKernel("LightRain")||!scatter.HasKernel("Accumulate"))return false;
                sample=scatter.FindKernel("LightRain");march=scatter.FindKernel("Accumulate");
                if(!scatter.IsSupported(sample)||!scatter.IsSupported(march))return false;
                draw=VFX.Paint("RainResolve");
                if(!draw||!draw.shader.isSupported)return false;
                compose=new CommandBuffer{name="Local atmospheric scattering"};
                unsupported=false;
            }
            if(sources&&sources.width==w&&sources.height==h&&sources.volumeDepth==d&&
                sources.IsCreated()&&layers&&layers.IsCreated())return true;
            Release();
            sources=Buffer(w,h,d,"Rain illumination");
            layers=Buffer(w,h,d,"Integrated rain light");
            if(!sources||!layers){Release();unsupported=true;return false;}
            draw.SetTexture("_Columns",layers);
            RecordPass();
            return true;
        }
        // QA only. Capture the additive light in linear units at a known
        // depth-tested screen location, separate from optical bloom.
        internal void Inspect(RenderTexture target){
            proof=target;
            if(compose!=null)RecordPass();
        }
        RenderTexture proof;
        void RecordPass(){
            compose.Clear();
            compose.DrawProcedural(Matrix4x4.identity,draw,0,MeshTopology.Triangles,3);
            if(!proof)return;
            compose.SetRenderTarget(proof);
            compose.ClearRenderTarget(false,true,Color.clear);
            compose.DrawProcedural(Matrix4x4.identity,draw,0,MeshTopology.Triangles,3);
            compose.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
        }
        static readonly int[] globals={
            Shader.PropertyToID("_Mist"),Shader.PropertyToID("_SkyEnergy"),Shader.PropertyToID("_SkyState"),
            Shader.PropertyToID("_RainState"),Shader.PropertyToID("_LightLayout"),Shader.PropertyToID("_Ballast"),
            Shader.PropertyToID("_LensPath")
        };
        void Bind(string name){
            Texture t=Shader.GetGlobalTexture(name);
            scatter.SetTexture(sample,name,t?t:Texture2D.blackTexture);
        }
        internal void Render(int quality,bool track){
            var sky=Shader.GetGlobalVector("_SkyState");
            var noise=Shader.GetGlobalTexture("_Vortex");
            var weather=Shader.GetGlobalVector("_RainState");
            bool cityAir=weather.z>.017f&&Shader.GetGlobalFloat("_EnclosedLamps")>.5f;
            bool shower=sky.y>=.009f;
            if(disabled||!track||quality<1||(!shower&&!cityAir)||!noise||
                (lens.cullingMask&(1<<VFX.Effects))==0){
                Unhook();return;
            }
            // Fixed dry nights need only the low-frequency lamp field.
            // Keep dynamic weather on one grid through rain transitions.
            bool thin=!shower&&weather.w<.5f;
            int h=thin?(quality>=3?56:40):(quality>=3?72:quality==2?56:40);
            int w=Mathf.Clamp(Mathf.CeilToInt(h*lens.aspect/8)*8,48,216);
            int d=thin?(quality>=3?36:28):(quality>=3?48:quality==2?40:28);
            if(!Prepare(w,h,d)){Unhook();return;}
            lens.depthTextureMode|=DepthTextureMode.Depth;
            var transform=lens.transform;
            var m=lens.projectionMatrix;
            Vector3 u=transform.right/m.m00,v=transform.up/m.m11;
            // Keep the focal volume on the current car even on a first frame,
            // manual seek or reverse pan. Move sample positions, not storage.
            float far=156;
            var split=Vector4.zero;
            if(shower&&weather.z>.02f){
                Vector4 path=Shader.GetGlobalVector("_LensPath");
                float focal=Vector3.Dot((Vector3)Shader.GetGlobalVector("_LookFocus")-transform.position,transform.forward);
                float weight=path.z*Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,36,focal))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.79f,weather.z))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.63f,sky.y));
                if(weight>.0001f){
                    focal=Mathf.Min(focal,306);
                    far=Mathf.Lerp(far,Mathf.Max(far,focal+28),weight);
                    float focus=Mathf.Min(focal,far-28)/far;
                    float oldCentre=Mathf.Sqrt(focus);
                    float centre=Mathf.Lerp(oldCentre,.33f+.42f*oldCentre,weight);
                    float slope=Mathf.Lerp(2*oldCentre,29f/far,weight);
                    slope=Mathf.Min(slope,1.999f*Mathf.Min(focus/centre,(1-focus)/(1-centre)));
                    split=new Vector4(centre,focus,slope,weight);
                }
            }
            var limits=new Vector4(w,h,d,far);
            scatter.SetVector(axisId,split);
            Shader.SetGlobalVector(axisId,split);
            scatter.SetVector("_Size",limits);
            scatter.SetVector("_Scale",factors);
            scatter.SetVector("_Camera",transform.position);
            scatter.SetVector("_OpticalAxis",transform.forward+m.m02*u+m.m12*v);
            scatter.SetVector("_HalfWidth",u);
            scatter.SetVector("_HalfHeight",v);
            scatter.SetFloat("_RaceClock",Shader.GetGlobalFloat("_RaceClock"));
            scatter.SetFloat("_LensShelter",Shader.GetGlobalFloat("_LensShelter"));
            scatter.SetFloat("_VenuePower",Shader.GetGlobalFloat("_VenuePower"));
            scatter.SetFloat("_BankProfile",Shader.GetGlobalFloat("_BankProfile"));
            scatter.SetFloat("_EnclosedLamps",Shader.GetGlobalFloat("_EnclosedLamps"));
            foreach(int id in globals)scatter.SetVector(id,Shader.GetGlobalVector(id));
            Bind("_VenueFlux");Bind("_Fittings");Bind("_MastIndices");Bind("_MastBlends");
            scatter.SetFloat("_ContinuousMasts",Shader.GetGlobalFloat("_ContinuousMasts"));
            scatter.SetTexture(sample,"_Vortex",noise);
            scatter.SetTexture(sample,"_Output",sources);
            vehicles.BindLighting(scatter,sample);
            scatter.Dispatch(sample,w/8,h/8,d/4);
            scatter.SetTexture(march,"_Input",sources);
            scatter.SetTexture(march,"_Result",layers);
            scatter.Dispatch(march,w/8,h/8,1);
            Shader.SetGlobalTexture(cellId,sources);
            Shader.SetGlobalFloat(farId,1f/limits.w);
            draw.SetTexture("_Columns",registration?(Texture)registration:layers);
            draw.SetVector("_Slices",new Vector4(.5f/d,reverseAxis?-1f:1f,1f/limits.w,d));
            if(!attached){
                lens.AddCommandBuffer(phase,compose);
                attached=true;
            }
        }
        public void Dispose(){
            Release();compose?.Release();compose=null;
            VFX.Drop(draw);draw=null;
        }
    }
}
