using UnityEngine;

namespace SimGT
{
    // HDR10 carries absolute PQ values. The system paper white is a
    // reference for the outdoor image, not the target for a page of text.
    internal static class HdrLevels
    {
        public const int MinWhite=60,MaxWhite=200,WhiteStep=5;
        public const int PeakStep=20;
        public static float SceneWhite{
            get{
                var d=HDROutputSettings.main;
                float reported=d.available?d.paperWhiteNits:-1;
                return float.IsFinite(reported)&&reported>0?Mathf.Clamp(reported,80,300):100;
            }
        }
        public static int DefaultWhite(bool instruments){
            int nits=WhiteStep*Mathf.RoundToInt(SceneWhite/WhiteStep);
            return Mathf.Min(instruments?110:100,nits);
        }
        public static int White(int value,bool instruments)=>
            value>0?Mathf.Clamp(value,MinWhite,MaxWhite):DefaultWhite(instruments);
        // Keep manual limits within the domain of the display transform.
        public static int LowPeak=>Mathf.Max(200,PeakStep*Mathf.CeilToInt(1.25f*SceneWhite/PeakStep));
        public static int HighPeak=>Mathf.Min(1200,PeakStep*Mathf.FloorToInt(6.25f*SceneWhite/PeakStep));
        public static int Peak(int mode,int preference){
            int low=LowPeak,high=HighPeak;
            if(preference>0)return Mathf.Clamp(preference,low,high);
            var d=HDROutputSettings.main;
            float advertised=d.available?d.maxToneMapLuminance:-1;
            int nits=mode==2?720:520;
            // macOS can report the full PQ container (10,000) or an
            // SDR-mode placeholder. Neither measures this panel's peak.
            if(float.IsFinite(advertised)&&advertised>=low&&advertised<10000)
                nits=Mathf.Min(nits,PeakStep*Mathf.FloorToInt(advertised/PeakStep));
            return Mathf.Clamp(nits,low,high);
        }
    }


    // IMGUI on Metal draws after the display transfer. Retain a linear
    // copy of the active camera for text, glass and the instrument layer.
    [RequireComponent(typeof(Camera))]
    public sealed class PanelOutput:MonoBehaviour
    {
        public static PanelOutput latest;
        public static bool UsesPQ{
            get{
                var display=HDROutputSettings.main;
                return display.active&&display.displayColorGamut==ColorGamut.HDR10;
            }
        }
        public RenderTexture scene;
        public int frame;
        internal float paper=100;
        internal bool pqScene;
        internal FilmLook lens;
        internal Material transfer;
        void OnRenderImage(RenderTexture src,RenderTexture dst){
            // At neutral SDR this component is disabled on both cameras.
            // A non-neutral SDR panel needs only a native 8-bit colour buffer.
            bool pq=UsesPQ;
            if(pq||!HDROutputSettings.main.active){
                if(scene&&(scene.width!=src.width||scene.height!=src.height||pqScene!=pq))VFX.Release(ref scene);
                pqScene=pq;
                if(!scene){
                    if(pq)scene=VFX.Target(src.width,src.height,0,"Linear scene and interface");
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
                if(pq&&lens&&lens.exterior&&transfer){
                    transfer.SetFloat("_SceneGain",HdrLevels.SceneWhite/paper);
                    Graphics.Blit(src,scene,transfer,1);
                }else Graphics.Blit(src,scene);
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
