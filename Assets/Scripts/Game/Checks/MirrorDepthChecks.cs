using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace SimGT
{
    public sealed partial class LightingRig
    {
        // Test-only. Keep the actual lenses, scene and colour format.
        // The second near plane is an independent depth sensitivity check.
        internal float RearClip=>rear.nearClipPlane;
        internal void CheckMirrorDepth(float clip,GraphicsFormat depth){
            rear.targetTexture=null;
            rear.nearClipPlane=clip;
            void Swap(ref RenderTexture lens){
                if(!lens)return;
                var old=lens;
                var d=old.descriptor;
                d.depthStencilFormat=depth;
                lens=new RenderTexture(d){filterMode=old.filterMode,wrapMode=old.wrapMode,name=old.name};
                if(!lens.Create())throw new InvalidOperationException("Mirror depth format unavailable");
                VFX.Release(ref old);
            }
            Swap(ref feed);Swap(ref port);Swap(ref starboard);
        }
        internal void MirrorBuffers(TextWriter csv,string folder,string shot,string state,float time,float position){
            if(!seeBehind||!feed)throw new InvalidOperationException("No in-car mirror");
            var previous=RenderTexture.active;
            try{
                void Write(string view,RenderTexture source){
                    if(!source)return;
                    var raw=new Texture2D(source.width,source.height,TextureFormat.RGBAHalf,false,true);
                    try{
                        RenderTexture.active=source;
                        raw.ReadPixels(new Rect(0,0,source.width,source.height),0,0,false);
                        var stem=shot+"-"+state+"-"+view;
                        File.WriteAllBytes(Path.Combine(folder,stem+".bin"),raw.GetRawTextureData<byte>().ToArray());
                        csv.WriteLine(FormattableString.Invariant($"{stem},{shot},{state},{view},{time:F6},{position:F4},{source.width},{source.height},{source.graphicsFormat},{source.depthStencilFormat},{rear.nearClipPlane:G9},{rear.farClipPlane:G9},{rearPos.x:G9},{rearPos.y:G9},{rearPos.z:G9},{rearRotation.x:G9},{rearRotation.y:G9},{rearRotation.z:G9},{rearRotation.w:G9}"));
                    }finally{VFX.Drop(raw);}
                }
                Write("Rear",feed);
                if(sideFrame[0]==frame)Write("Left",port);
                if(sideFrame[1]==frame)Write("Right",starboard);
            }finally{RenderTexture.active=previous;}
        }
    }

    public sealed partial class ClubGame
    {
        IEnumerator MirrorDepthChecks(){
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);
            pilot.guide=false;pilot.mirror=true;pilot.speedBlur=true;
            float normal=rig.RearClip;
            using var csv=new StreamWriter(Path.Combine(inspectionOutput,"mirrors.csv"));
            csv.WriteLine("stem,shot,state,view,time,station,width,height,color,depth,near,far,x,y,z,qx,qy,qz,qw");
            foreach(var (course,sky,period,key) in new[]{
                (10,Sky.Storm,DayPart.Night,"TK-rain"),(10,Sky.Day,DayPart.Night,"TK-night"),
                (3,Sky.Rain,DayPart.Morning,"FJ-wet"),(6,Sky.Day,DayPart.Noon,"SP-clear")}){
                pilot.plan=new WeekendPlan{laps=2,course=course,mode=Discipline.Sprint,
                    level=3,sky=sky,period=period};
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.view=0;inspectionDt=.1875f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||race.time<19.375f)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;SetAngle(Viewpoint.Cockpit);
                // Match the previous 42 warm frames and the 360-frame clip
                // starting at 7.07 s, including single-precision accumulation.
                float t=7.07f;
                for(int i=0;i<402;i++)t+=1f/60;
                Scrub(t);play=false;
                yield return WaitFrames(26);
                if(!rig.RearView){Verify(false,key+" missing rear buffer");yield break;}
                var original=rig.RearView.depthStencilFormat;
                try{
                    foreach(string state in new[]{"Original","Float","Reference","Near","Repeat"}){
                        if(state!="Original"){
                            float near=state=="Reference"||state=="Near"?.458f:normal;
                            var depth=state=="Float"||state=="Reference"?GraphicsFormat.D32_SFloat:original;
                            rig.CheckMirrorDepth(near,depth);
                        }
                        yield return WaitFrames(9);
                        Verify(rig.seeBehind&&rig.RearView&&rig.RearView.width==704&&rig.RearView.height==172&&
                            Mathf.Abs(reelTime-t)<.0002f&&rig.quality==3,key+" "+state+" matched mirror");
                        rig.MirrorBuffers(csv,inspectionOutput,key,state,reelTime,frame[Watch].station);
                        if(state=="Original"||state=="Float")yield return Expose(key+"-"+state,3);
                        csv.Flush();
                    }
                }finally{
                    captureVideo=false;
                    if(rig.RearClip!=normal||rig.RearView&&rig.RearView.depthStencilFormat!=original)
                        rig.CheckMirrorDepth(normal,original);
                }
                Back();yield return ReturnToClub();
            }
        }
    }
}
