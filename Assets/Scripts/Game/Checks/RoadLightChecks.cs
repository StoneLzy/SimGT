using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void CheckReturn(RenderTexture image,int layers,string key){
            Verify(image&&image.IsCreated()&&image.volumeDepth==layers,key+" allocation");
            if(!image||!image.IsCreated())return;
            var packet=AsyncGPUReadback.Request(image,0,TextureFormat.RGBAFloat);
            packet.WaitForCompletion();
            Verify(!packet.hasError,key+" readback");
            if(packet.hasError)return;
            float peak=0,total=0;
            int samples=0,invalid=0;
            for(int i=0;i<layers;i++){
                var data=packet.GetData<Vector4>(i);
                for(int j=0;j<data.Length;j++){
                    Vector4 v=data[j];
                    if(!(v.x>=0&&v.y>=0&&v.z>=0&&v.x<.5f&&v.y<.5f&&v.z<.5f&&Mathf.Abs(v.w)<4000))invalid++;
                    float e=.2126f*v.x+.7152f*v.y+.0722f*v.z;
                    if(e>1e-6f)samples++;
                    total+=e;peak=Mathf.Max(peak,e);
                }
            }
            Debug.Log($"RETURN {key} n={samples} invalid={invalid} sum={total:F6} peak={peak:F6}");
            Verify(invalid==0&&samples>2&&peak>1e-6f,key+" radiance");
        }
        IEnumerator RoadLightChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            foreach(var (venue,sky,period) in new[]{
                (10,Sky.Day,DayPart.Night),(10,Sky.Storm,DayPart.Night),
                (6,Sky.Day,DayPart.Night),(12,Sky.Day,DayPart.Night),(9,Sky.Day,DayPart.Night),
                (3,Sky.Day,DayPart.Noon),(3,Sky.Rain,DayPart.Noon)
            }){
                bool dryDay=period==DayPart.Noon&&sky==Sky.Day;
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.garage[pilot.SlotIndex].paint=7;
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,
                    grid=8,sky=sky,period=period};
                inspectionDt=.35f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started)yield return null;
                float stop=venue==10?4900:964;
                while(page==Page.Run&&Player.car.s<stop&&race.time<220)yield return null;
                Change(Page.Pause);StartReplay();
                hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;captureVideo=true;
                rig.probeTest=2;
                foreach(float station in venue==10?new[]{193f,686f,4720f}:new[]{193f,655f}){
                    float target=Mathf.Max(station,tape.At(tape.Start,0).station+50f);
                    float moment=OnTape(target);
                    if(moment<tape.Start+.04f||moment>tape.End)continue;
                    string key=$"{Tracks.Code[venue]}-{sky}-{station:F0}";
                    SetAngle(Viewpoint.Chase);Scrub(moment);director.Cut();
                    yield return WaitFrames(8);
                    rig.film.fixedMeter=true;
                    foreach(string tag in new[]{"Full","Off","Repeat"}){
                        rig.passTest=tag=="Off"?"Ground":null;
                        director.Cut();yield return Expose(key+"-"+tag,6);
                        bool lit=tag!="Off"&&!dryDay;
                        Verify(rig.roadLight.Active==lit,key+" "+tag+" state");
                        if(tag=="Full"&&lit){
                            CheckReturn(rig.roadLight.Source,1,key+"-source");
                            CheckReturn(rig.roadLight.Irradiance,5,key+"-field");
                        }
                    }
                    rig.lightTest=true;yield return WaitFrames(3);
                    Verify(!rig.roadLight.Active,key+" no emitters");
                    rig.lightTest=false;rig.film.fixedMeter=false;
                }
                rig.probeTest=0;captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
