using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Render both transfer paths into a float target, independently of
        // the attached panel. This checks shader units, not monitor brightness.
        IEnumerator SignalChecks(){
            if(!Pilot.Trial)yield break;
            const GraphicsFormat fp16=GraphicsFormat.R16G16B16A16_SFloat;
            Verify(PanelOutput.Signal(ColorGamut.HDR10,GraphicsFormat.A2B10G10R10_UNormPack32,true)==PanelOutput.Output.PQ,"10-bit BT.2020");
            Verify(PanelOutput.Signal(ColorGamut.Rec709,fp16,true)==PanelOutput.Output.Linear709,"FP16 signal in linear light");
            Verify(PanelOutput.Signal(ColorGamut.sRGB,GraphicsFormat.R8G8B8A8_UNorm,true)==PanelOutput.Output.Standard,"ordinary SDR");
            int cases=0;
            foreach(float published in new[]{-1f,float.NaN,float.PositiveInfinity,10000f,250f,298f,400f,521f,1000f,1250f}){
                int limit=HdrLevels.Limit(published);
                foreach(float white in new[]{80f,120f,160f,203f,240f,300f})
                foreach(int scene in new[]{0,100,150,220,235,275,350,980})
                foreach(int mode in new[]{0,2})
                foreach(int pref in new[]{0,200,380,680,1200}){
                    int w=HdrLevels.Diffuse(mode,scene,white,limit);
                    int peak=HdrLevels.Peak(mode,pref,w,limit);
                    if(peak>limit||peak<w*1.249f||peak>w*6.251f||w<100||w>350||peak%20!=0)
                        throw new Exception($"Bad limits {published} {mode} {w} {peak}");
                    cases++;
                }
            }
            Verify(cases==4800,"reported luminance extremes and independent peak limits "+cases);
            var source=new Texture2D(9,1,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point};
            var result=new Texture2D(9,1,TextureFormat.RGBAFloat,false,true);
            var target=RenderTexture.GetTemporary(9,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var prepare=RenderTexture.GetTemporary(9,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var previous=RenderTexture.active;
            var material=VFX.Paint("PanelOutput");
            bool oldWrite=GL.sRGBWrite;
            try{
                Color[] chart={Color.black,Color.white*.018f,Color.white*.18f,Color.white,Color.white*2,Color.white*4,
                    Color.red,Color.green,Color.blue};
                source.SetPixels(chart);source.Apply();
                double PQ(double nits){
                    double x=Math.Pow(nits/10000.0,2610.0/16384);
                    return Math.Pow((.8359375+18.8515625*x)/(1+18.6875*x),2523.0/32);
                }
                double maxCode=0,maxLinear=0;
                GL.sRGBWrite=false;
                foreach(int hud in new[]{60,100,110,180,200})
                foreach(float track in new[]{100f,205f,235f,300f})
                foreach(int encoding in new[]{0,1,2}){
                    var format=encoding==0?PanelOutput.Output.PQ:PanelOutput.Output.Linear709;
                    var api=encoding==2?GraphicsDeviceType.Metal:GraphicsDeviceType.Direct3D11;
                    material.SetFloat("_LinearScale",PanelOutput.LinearScale(format,api));
                    material.SetFloat("_Paper",hud);
                    material.SetFloat("_SceneGain",track/hud);
                    UnityEngine.Graphics.Blit(source,prepare,material,1);
                    UnityEngine.Graphics.Blit(prepare,target,material,0);
                    RenderTexture.active=target;
                    result.ReadPixels(new Rect(0,0,9,1),0,0,false);result.Apply();
                    for(int x=0;x<chart.Length;x++){
                        var got=result.GetPixel(x,0);
                        var rgb=chart[x]*track;
                        if(encoding!=0){
                            float scale=encoding==1?80:100;
                            for(int j=0;j<3;j++)maxLinear=Math.Max(maxLinear,Math.Abs(got[j]*scale-rgb[j]));
                        }else{
                            var expected=new Color(.627404f*rgb.r+.329283f*rgb.g+.043313f*rgb.b,
                                .069097f*rgb.r+.91954f*rgb.g+.011362f*rgb.b,
                                .016391f*rgb.r+.088013f*rgb.g+.895595f*rgb.b);
                            for(int j=0;j<3;j++)maxCode=Math.Max(maxCode,Math.Abs(got[j]-PQ(expected[j]))*1023);
                        }
                    }
                }
                Verify(maxCode<.35,"max PQ code deviation (10-bit) "+maxCode);
                Verify(maxLinear<.12,"max scRGB luminance error in nits "+maxLinear);
            }finally{
                GL.sRGBWrite=oldWrite;RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);RenderTexture.ReleaseTemporary(prepare);
                VFX.Drop(source);VFX.Drop(result);VFX.Drop(material);
            }
            yield return null;
        }
    }
}
