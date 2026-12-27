using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class LightingRig
    {
        // Count real secondary culls only inside the measured 108 frames.
        // A cockpit may expose just one side mirror. Never assume both draw.
        internal sealed class WetCameraAudit:IDisposable
        {
            readonly LightingRig rig;
            int primary,cube,floor,centre,left,right;
            internal WetCameraAudit(LightingRig rig){
                this.rig=rig;
                Camera.onPreCull+=Observe;
            }
            void Observe(Camera lens){
                if(!FramePacer.measuring)return;
                if(lens==rig.camera)primary++;
                else if(lens==rig.probe)cube++;
                else if(lens==rig.mirror)floor++;
                else if(lens==rig.rear){
                    if(lens.targetTexture==rig.feed)centre++;
                    else if(lens.targetTexture==rig.port)left++;
                    else if(lens.targetTexture==rig.starboard)right++;
                }
            }
            internal void Report(string label){
                Debug.Log($"WETCULL {label} {primary} {cube} {floor} {centre} {left} {right}");
            }
            public void Dispose(){Camera.onPreCull-=Observe;}
        }
    }

    public sealed partial class ClubGame
    {
        // Matched rainy driving samples from the same route as MatchedDrive.
        // Freeze* keeps the previously rendered texture bound. Each group
        // starts and ends with its own full, default-quality control.
        // Individual deltas overlap and must not be reported as game speeds.
        IEnumerator WetPassChecks(){
            pilot.quality=3;rig.SetQuality(3);
            pilot.guide=false;pilot.mirror=true;pilot.speedBlur=true;
            FramePacer.Set(-1);
            const int frames=108;
            foreach(var (venue,sky,period,lens,key,start) in new[]{
                (10,Sky.Storm,DayPart.Night,Viewpoint.Trackside,"TKRoad",7.41f),
                (3,Sky.Rain,DayPart.Morning,Viewpoint.Cockpit,"FJDriver",9.07f)}){
                pilot.plan=new WeekendPlan{laps=2,course=venue,mode=Discipline.Sprint,
                    level=3,sky=sky,period=period};
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.view=0;inspectionDt=.1875f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||race.time<19.375f)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;SetAngle(lens);
                Verify(race.field.Length==8&&FramePacer.Rate<0,key+" maximum 8 cars");
                var recipe=lens==Viewpoint.Cockpit?
                    new[]{"Full","FreezeProbe","FreezeRear","FreezeSide",
                          "Full","FreezeFloor","Glass","Trace",
                          "Full","Bodies","Fleet","Shadow",
                          "Full","Road","Walls","Lamps",
                          "Full","Spray","Temporal","Film","Full"}:
                    new[]{"Full","FreezeProbe","FreezeFloor","Trace",
                          "Full","Spray","Drops","Rain",
                          "Full","Bodies","Fleet","Ground",
                          "Full","Road","Walls","Lamps",
                          "Full","Motion","Temporal","Film","Full"};
                void Select(string mode){
                    rig.passTest=mode=="Full"?null:mode;
                    rig.tracing=mode!="Trace";rig.lightTest=mode=="Lamps";
                    rig.film.rainAir.disabled=mode=="Rain";rig.glassTest=mode=="Glass"?2:0;
                    effects.spray.enabled=mode!="Spray";effects.rain.enabled=mode!="Drops";
                    rig.film.processing=mode!="Film";pilot.speedBlur=mode!="Motion";
                    pilot.antialiasing=mode=="Temporal"?EdgeResolve.Hardware:EdgeResolve.Auto;
                    ApplySampling();
                }
                try{
                    for(int i=0;i<recipe.Length;i++){
                        string mode=recipe[i],label=$"{key}-{i:00}-{mode}";
                        Select(mode);Scrub(start);play=true;
                        using(var audit=new LightingRig.WetCameraAudit(rig)){
                            yield return TestInterval(label,frames);
                            play=false;audit.Report(label);
                        }
                        Verify(Mathf.Abs((reelTime-start)*60-(42+frames))<1.2f&&
                               QualitySettings.antiAliasing==4&&rig.quality==3,key+" wet "+mode);
                    }
                }finally{
                    Select("Full");captureVideo=false;
                }
                Back();yield return ReturnToClub();
            }
        }
    }
}
