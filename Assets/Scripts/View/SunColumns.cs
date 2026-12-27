using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // A camera frustum of integrated directional light missing from the
    // clear-path atmosphere. The static shadow views are shared with the
    // mirrors. The volume has no previous-frame dependency, even in replay.
    internal sealed class SunColumns
    {
        ComputeShader integrate;
        int pass;
        bool unavailable;
        RenderTexture volume;
        internal bool disabled;
        internal Texture3D registration;
        internal bool Active { get; private set; }
        internal RenderTexture Grid=>Active?volume:null;
        static readonly int
            gain=Shader.PropertyToID("_AirSun"),
            data=Shader.PropertyToID("_AirLoss"),
            spans=Shader.PropertyToID("_AirSlices"),
            views=Shader.PropertyToID("_SunCast"),
            bounds=Shader.PropertyToID("_SunCoverage"),
            frameA=Shader.PropertyToID("_SunFrameA"),
            frameB=Shader.PropertyToID("_SunFrameB");

        bool Allocate(int w,int h,int d){
            if(unavailable)return false;
            if(!integrate){
                unavailable=true;
                if(!SystemInfo.supportsComputeShaders||!SystemInfo.supports3DRenderTextures||
                    !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.RHalf))return false;
                integrate=Resources.Load<ComputeShader>("FX/SolarAir");
                if(!integrate||!integrate.HasKernel("SunPath"))return false;
                pass=integrate.FindKernel("SunPath");
                if(!integrate.IsSupported(pass))return false;
                unavailable=false;
            }
            if(volume&&volume.IsCreated()&&volume.width==w&&volume.height==h&&volume.volumeDepth==d)return true;
            Release();
            volume=new RenderTexture(w,h,0,RenderTextureFormat.RHalf,RenderTextureReadWrite.Linear){
                name="Sunlight excluded from the view path",dimension=TextureDimension.Tex3D,volumeDepth=d,
                enableRandomWrite=true,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
                useMipMap=false,autoGenerateMips=false
            };
            if(volume.Create())return true;
            Release();unavailable=true;
            return false;
        }

        internal void Render(Camera lens,Material film,Matrix4x4 m,int quality,bool outside){
            Active=false;
            film.SetVector(gain,Vector4.zero);
            if(disabled||!outside||quality<2||unavailable)return;
            var cover=Shader.GetGlobalVector(bounds);
            if(cover.z<.001f)return;
            var view=lens.transform;
            var sun=(Vector3)Shader.GetGlobalVector("_SunDir");
            var power=Shader.GetGlobalVector("_SunEnergy");
            float night=Shader.GetGlobalVector("_RainState").z;
            float rain=Shader.GetGlobalFloat("_RainAir");
            float scale=cover.z*(1-night)*(1-rain*.79f)*.89f;
            if(scale<.002f||sun.y<.003f||power.x<.013f)return;
            Vector3 dx=view.right/m.m00,dy=view.up/m.m11;
            Vector3 axis=view.forward+m.m02*dx+m.m12*dy;
            // Conservative upper bound over every visible ray. Fade to zero
            // at negligible forward scatter rather than cutting at the edge.
            float reach=Vector3.Dot(axis,sun)+Mathf.Abs(Vector3.Dot(dx,sun))+Mathf.Abs(Vector3.Dot(dy,sun));
            if(reach<=.175f)return;
            scale*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.175f,.36f,reach));
            var atlas=Shader.GetGlobalTexture(views);
            if(!atlas)return;
            int h=quality>=3?56:40,d=quality>=3?48:32;
            int w=Mathf.Clamp(Mathf.CeilToInt(h*lens.aspect/8)*8,48,184);
            if(!Allocate(w,h,d))return;
            var path=Shader.GetGlobalVector("_LensPath");
            float range=334f+Mathf.Min(400f,path.x*path.y);
            var weather=Shader.GetGlobalVector("_SkyState");
            var density=Shader.GetGlobalVector("_Mist").w;
            var lobe=new Vector4(sun.x,sun.y,sun.z,scale*Mathf.Lerp(.165f,.519f,weather.w));
            integrate.SetTexture(pass,views,atlas);
            integrate.SetMatrix(frameA,Shader.GetGlobalMatrix(frameA));
            integrate.SetMatrix(frameB,Shader.GetGlobalMatrix(frameB));
            integrate.SetVector(bounds,cover);
            integrate.SetVector("_Through",lobe);
            integrate.SetVector("_Path",new Vector4(path.x,path.y,density,rain));
            integrate.SetVector("_Eye",view.position);integrate.SetVector("_Right",dx);
            integrate.SetVector("_Up",dy);integrate.SetVector("_Forward",axis);
            integrate.SetVector("_Grid",new Vector4(w,h,d,range));
            integrate.SetTexture(pass,"_Loss",volume);
            integrate.Dispatch(pass,w/8,h/8,1);
            film.SetTexture(data,registration?(Texture)registration:volume);
            film.SetVector(spans,new Vector4(1f/range,.5f/d,0,0));
            // airThrough uses wavelength-dependent extinction. The shared
            // optical integral approximates the green band, not a grey veil.
            film.SetVector(gain,new Vector4(power.x*Mathf.Lerp(.895f,.987f,rain),
                power.y*.994f,power.z*Mathf.Lerp(1.168f,1.019f,rain),1));
            if(registration)film.SetVector(gain,new Vector4(.18f,0,0,1));
            Active=true;
        }
        internal void Release(){
            VFX.Release(ref volume);Active=false;
        }
    }
}
