using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;

namespace SimGT
{
    // All display targets are absolute cd/m² until the final transfer.
    // Application paper white, instruments, diffuse track and peak lights
    // have distinct roles. Changing one must not dim the others.
    internal static class HdrLevels
    {
        public const int MinWhite=60,MaxWhite=200,WhiteStep=5;
        public const int MinTrack=100,MaxTrack=350,PeakStep=20;
        public static float SystemWhite{
            get{
                var d=HDROutputSettings.main;
                float reported=d.available?d.paperWhiteNits:-1;
                return float.IsFinite(reported)&&reported>0?Mathf.Clamp(reported,80,350):160;
            }
        }
        public static int DefaultWhite(bool instruments)=>instruments?110:100;
        public static int White(int value,bool instruments)=>
            value>0?Mathf.Clamp(value,MinWhite,MaxWhite):DefaultWhite(instruments);
        internal static int Limit(float advertised){
            // Ignore missing metadata and the 10,000 nit PQ container limit.
            return float.IsFinite(advertised)&&advertised>=200&&advertised<10000?
                PeakStep*Mathf.FloorToInt(Mathf.Min(1200,advertised)/PeakStep):1200;
        }
        internal static int DisplayLimit{
            get{
                var d=HDROutputSettings.main;
                return Limit(d.available?d.maxToneMapLuminance:-1);
            }
        }
        internal static int MaxDiffuse(int ceiling)=>Mathf.Min(MaxTrack,WhiteStep*Mathf.FloorToInt(ceiling*.8f/WhiteStep));
        internal static int Diffuse(int mode,int saved,float system,int ceiling){
            // A low desktop SDR reference (often 80) should not lock
            // daylight to an SDR paper-white level in HDR. Allow a manual
            // reduction on a dim panel or in a dark viewing environment.
            int target=mode==2?235:205;
            int medium=WhiteStep*Mathf.RoundToInt(system/WhiteStep);
            int suggested=Mathf.Max(target,Mathf.Min(mode==2?300:270,medium));
            return Mathf.Clamp(saved>0?saved:suggested,MinTrack,MaxDiffuse(ceiling));
        }
        internal static int Track(int mode,int saved)=>Diffuse(mode,saved,SystemWhite,DisplayLimit);
        internal static int LowPeak(int diffuse)=>Mathf.Max(200,PeakStep*Mathf.CeilToInt(1.25f*diffuse/PeakStep));
        internal static int HighPeak(int diffuse,int ceiling)=>Mathf.Min(ceiling,PeakStep*Mathf.FloorToInt(6.25f*diffuse/PeakStep));
        internal static int Peak(int mode,int saved,int diffuse,int ceiling)=>
            Mathf.Clamp(saved>0?saved:mode==2?900:640,LowPeak(diffuse),HighPeak(diffuse,ceiling));
        internal static int Peak(int mode,int saved,int diffuse)=>Peak(mode,saved,diffuse,DisplayLimit);
    }

    // IMGUI on Metal draws after the display transfer. Retain a linear
    // copy of the active camera for text, glass and the instrument layer.
    [RequireComponent(typeof(Camera))]
    public sealed class PanelOutput:MonoBehaviour
    {
        public static PanelOutput latest;
        internal enum Output { Standard, PQ, Linear709 }
        internal static Output Signal(ColorGamut gamut,GraphicsFormat format,bool direct){
            // DXGI scRGB is a floating-point swapchain with Rec.709 primaries.
            // Do not encode it as HDR10 just because HDR is enabled in Windows.
            if(direct&&format==GraphicsFormat.R16G16B16A16_SFloat)return Output.Linear709;
            if(gamut==ColorGamut.HDR10)return Output.PQ;
            var transfer=ColorGamutUtility.GetTransferFunction(gamut);
            var primaries=ColorGamutUtility.GetColorPrimaries(gamut);
            if(transfer==TransferFunction.Linear&&primaries==ColorPrimaries.Rec709)return Output.Linear709;
            if(transfer==TransferFunction.PQ&&primaries==ColorPrimaries.Rec2020)return Output.PQ;
            return Output.Standard;
        }
        internal static Output Encoding{
            get{
                var display=HDROutputSettings.main;
                return display.active?Signal(display.displayColorGamut,display.graphicsFormat,DirectOutput):Output.Standard;
            }
        }
        public static bool UsesHDR=>Encoding!=Output.Standard;
        internal static float LinearScale(Output format,GraphicsDeviceType api)=>format==Output.Linear709?
            1f/(api==GraphicsDeviceType.Metal?100f:80f):0;
        internal static void PrepareSignal(){
            var d=HDROutputSettings.main;
            if(!d.active||Application.isEditor||
                (SystemInfo.hdrDisplaySupportFlags&HDRDisplaySupportFlags.AutomaticTonemapping)==0)return;
            // In the built-in pipeline auto tone mapping runs at present.
            // Hand unhandled formats to Unity, and encode known ones once.
            bool automatic=!UsesHDR;
            if(d.automaticHDRTonemapping!=automatic)d.automaticHDRTonemapping=automatic;
        }
        // On Windows IMGUI can inherit a raw Direct3D back buffer even in a
        // linear project. Its write flag is not a reliable description of the
        // previous camera pass. Own the last transfer at *every* SDR level,
        // including 100%, where the light adjustment is the identity.
        internal static bool DirectOutput=>SystemInfo.graphicsDeviceType is
            GraphicsDeviceType.Direct3D11 or GraphicsDeviceType.Direct3D12;
        internal static bool NeedsSDR(int brightness)=>!HDROutputSettings.main.active&&
            (DirectOutput||brightness!=100||Display.main.requiresSrgbBlitToBackbuffer);
        public RenderTexture scene;
        public int frame;
        internal float paper=100;
        internal Output signal;
        internal FilmLook lens;
        internal Material transfer;
        void OnRenderImage(RenderTexture src,RenderTexture dst){
            var output=Encoding;
            bool hdr=output!=Output.Standard;
            if(hdr||!HDROutputSettings.main.active){
                if(scene&&(scene.width!=src.width||scene.height!=src.height||signal!=output))VFX.Release(ref scene);
                signal=output;
                if(!scene){
                    // D3D never decodes a linear GUI write as an sRGB image.
                    // Half storage also preserves the near-black steps.
                    if(hdr||DirectOutput)scene=VFX.Target(src.width,src.height,0,"Linear scene and interface");
                    else{
                        // An 8-bit *linear* attachment collapses dark sRGB
                        // values 7..17 into one texel before brightness is
                        // applied. Encode on store and decode when sampling.
                        scene=new RenderTexture(src.width,src.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                            name="sRGB scene and interface",wrapMode=TextureWrapMode.Clamp,
                            filterMode=FilterMode.Bilinear,useMipMap=false,autoGenerateMips=false
                        };
                        scene.Create();
                    }
                }
                // Rescale only the track. The harbour and showroom follow
                // menu white. Keep the existing half-float copy and fuse the
                // compensation into its blit, before transparent overlays.
                bool oldWrite=GL.sRGBWrite;
                try{
                    GL.sRGBWrite=scene.sRGB;
                    if(hdr&&lens&&lens.exterior&&transfer){
                        transfer.SetFloat("_SceneGain",lens.DiffuseWhite/paper);
                        Graphics.Blit(src,scene,transfer,1);
                    }else Graphics.Blit(src,scene);
                }finally{GL.sRGBWrite=oldWrite;}
                frame=Time.frameCount;latest=this;
            }
            Graphics.Blit(src,dst);
        }
        void OnDisable(){
            if(latest==this)latest=null;
            VFX.Release(ref scene);
        }
    }
}
