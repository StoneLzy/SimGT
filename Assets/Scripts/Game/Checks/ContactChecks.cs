using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Reproduce the fixed Tokyo chase at the same 1600x900 framing as
        // footprint. Keep the volume, the road film and the actual contact
        // receiver live. Only the named control changes within each pair.
        IEnumerator ContactPhase(){
            var air=effects.spray;
            var drops=effects.rain;
            var lens=rig.camera;
            bool falling=drops.enabled,ambient=air.noLighting,proxy=air.proxy;
            int samples=air.integration;
            float stamp=reelTime;
            var view=default(Matrix4x4);
            var clip=default(Matrix4x4);
            Motion[] frozen=null;
            using var report=new StreamWriter(Path.Combine(inspectionOutput,"phase.csv"));
            report.WriteLine("image,seconds,clock,view,projection,poses,wakes,samples");
            try{
                foreach(string layer in new[]{"Full","NoDrops","Dense","Ambient","Proxy","FullEnd"}){
                    drops.enabled=falling&&layer!="NoDrops";
                    air.noLighting=ambient||layer=="Ambient";
                    air.integration=layer=="Dense"?48:samples;
                    air.proxy=proxy||layer=="Proxy";
                    foreach(string iteration in new[]{"A","B"}){
                        string key=layer+"-"+iteration;
                        director.Cut();
                        yield return Expose(key,8);
                        if(frozen==null){
                            frozen=(Motion[])frame.Clone();
                            view=lens.worldToCameraMatrix;
                            clip=lens.projectionMatrix;
                        }
                        bool sameView=view.Equals(lens.worldToCameraMatrix);
                        bool sameClip=clip.Equals(lens.projectionMatrix);
                        bool samePose=frozen.Length==frame.Length;
                        for(int j=0;j<frame.Length&&samePose;j++)samePose=frozen[j].Equals(frame[j]);
                        float clock=Shader.GetGlobalFloat("_RaceClock");
                        report.WriteLine(FormattableString.Invariant($"{key},{reelTime:R},{clock:R},{sameView},{sameClip},{samePose},{air.wakes},{air.integration}"));
                        report.Flush();
                        Verify(!play&&clock==stamp&&reelTime==stamp&&sameView&&sameClip&&samePose&&air.wakes>0,
                            "held camera, replay clock, weather and all vehicle poses "+key);
                    }
                }
            }finally{
                drops.enabled=falling;air.noLighting=ambient;air.integration=samples;air.proxy=proxy;
            }
        }

        IEnumerator ContactChecks(){
            bool phase=suite=="contactphase";
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            var probe=Resources.Load<ComputeShader>("FX/ContactReadback");
            int kernel=probe.FindKernel("Tyres");
            using var result=new ComputeBuffer(32,16);
            var values=new Vector4[32];
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"contacts.csv"));
            log.WriteLine("site,index,slot,corner,dry,wet,raised,tile_error");
            foreach(var (venue,car,paint,time,sky,start,view) in new[]{
                (10,2,3,DayPart.Night,Sky.Day,-5074.8f,Viewpoint.Chase),
                (10,5,7,DayPart.Night,Sky.Storm,9.5f,Viewpoint.Chase),
                (12,35,0,DayPart.Dusk,Sky.Day,-860f,Viewpoint.Free),
                (8,31,5,DayPart.Dusk,Sky.Day,56.84f,Viewpoint.Free),
                (3,5,7,DayPart.Morning,Sky.Day,50.5f,Viewpoint.Free),
                (2,2,3,DayPart.Noon,Sky.Day,-2418f,Viewpoint.Chase)
            }){
                if(phase&&sky!=Sky.Storm)continue;
                ChangeCar(car);pilot.garage[pilot.SlotIndex]=Setup.Factory(car);
                pilot.garage[pilot.SlotIndex].paint=paint;
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,grid=8,sky=sky,period=time};
                inspectionDt=.35f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started)yield return null;
                while(page==Page.Run&&(start>0?race.time<start+9:Player.car.s< -start+632&&race.time<222))yield return null;
                Change(Page.Pause);StartReplay();
                hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;captureVideo=true;
                float begin=start>=0?start:OnTape(-start);
                SetAngle(view);rig.film.fixedMeter=true;
                if(view==Viewpoint.Free){
                    director.PhotoDefault();
                    director.azimuth=venue==8?-48:venue==12?141:27;
                    director.elevation=2.8f;director.zoom=venue==8?1.12f:1.01f;
                    director.offset=new Vector2(0,.097f);
                }
                string key=Tracks.Code[venue]+sky;
                Verify(cars.Length==8&&begin+5.4f<tape.End,key+" coverage");
                int slot=0;
                foreach(float delta in new[]{.11f,1.263f,2.73f,5.19f}){
                    Scrub(begin+delta);
                    // Settle all six probe faces at this station before
                    // comparing the normal road receiver to its repeat.
                    yield return WaitFrames(6);
                    if(phase){
                        if(slot++==2){yield return ContactPhase();break;}
                        continue;
                    }
                    foreach(string tag in new[]{"Wheel","Pads","NoGrip","Repeat"}){
                        rig.passTest=tag=="Pads"||tag=="NoGrip"?tag:null;
                        director.Cut();yield return Expose(key+"-"+slot+"-"+tag,8);
                        if(tag!="Wheel")continue;
                        rig.contact.Bind(probe);
                        probe.SetBuffer(kernel,"_ContactTest",result);probe.Dispatch(kernel,1,1,1);
                        result.GetData(values);
                        float peak=0,dim=0,leak=0;
                        for(int k=0;k<32;k++){
                            var v=values[k];
                            peak=Mathf.Max(peak,v.w);dim=Mathf.Max(dim,v.x,v.y);leak=Mathf.Max(leak,1-v.z);
                            log.WriteLine(FormattableString.Invariant($"{key},{slot},{k/4},{k%4},{v.x:F7},{v.y:F7},{v.z:F7},{v.w:F8}"));
                        }
                        Verify(peak<.00001f&&dim<.04f&&leak<.0001f,$"road contacts {key} {slot} {peak:F5} {dim:F4} {leak:F4}");
                        log.Flush();
                    }
                    slot++;
                }
                rig.film.fixedMeter=false;captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
