using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Quantisation of two independent float transforms is most severe
        // in the far corners of a survey, especially at 144 Hz and above.
        static bool StablePassing(){
            foreach(int hz in new[]{30,60,144,240}){
                float step=1f/hz;
                var prior=default(PassingEnvelope);
                var side=prior;var behind=prior;var above=prior;
                for(int j=0;j<hz*3;j++){
                    float yaw=.55f*j*step,c=MathF.Cos(yaw),s=MathF.Sin(yaw);
                    PassingEnvelope At(float x,float z,float h=0)=>new PassingEnvelope(
                        4230+(x-61)*c+z*s,55+h,5025+z*c+(61-x)*s,yaw,1.82f,4.61f,1.36f,33.55f);
                    var a=At(0,0);var b=At(1.83f,0);var t=At(0,-4.63f);var g=At(0,0,4);
                    a.Travel(prior,step);b.Travel(side,step);t.Travel(behind,step);g.Travel(above,step);
                    if(a.Risk(b)!=0||a.Risk(t)!=0||a.Risk(g)!=0||a.Risk(At(.9f,.2f))<.7f)return false;
                    prior=a;side=b;behind=t;above=g;
                }
            }
            return true;
        }

        // A recorded grid provides the real materials, driver, licence
        // plates, view pipeline, wipers and atmosphere. Replace only the
        // read-only replay samples, leaving physics and race results alone.
        IEnumerator PassGhostChecks(){
            Verify(StablePassing(),"stationary gaps on a bend and overpass at 30-240 Hz");
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=true;
            pilot.guide=false;pilot.speedBlur=true;
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            var shader=Resources.Load<Shader>("FX/Passing");
            Verify(shader&&shader.isSupported,"passing depth composite supported");
            foreach(bool wet in new[]{false,true}){
                pilot.plan=new WeekendPlan{course=3,laps=2,mode=Discipline.Sprint,grid=4,level=3,
                    sky=wet?Sky.Storm:Sky.Day,period=wet?DayPart.Night:DayPart.Noon,noContact=true};
                inspectionDt=.16f;pilot.view=0;
                StartWeekend();yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                int wait=0;
                while((!started||tape.written<156)&&wait++<600)yield return null;
                bool ready=race.noContact&&cars.Length>=4&&tape.written>=156;
                Verify(ready,"four-car noncontact grid and recording");
                if(!ready)yield break;
                Change(Page.Pause);StartReplay();
                hidden=true;captureVideo=true;play=false;subject=0;
                SetAngle(Viewpoint.Chase);
                inspectionDt=1f/Replay.frames;
                string phase=wet?"Wet":"Sun";
                var record=tape;
                tape=record.Protect();
                var a=cars[0];var b=cars[1];
                float length=(a.model.length+b.model.length)*.5f;
                float width=(a.fit.width+b.fit.width)*.5f;
                const float speed=14;
                Motion SamplePose(int i,float s,float d,float velocity){
                    var m=cars[i].model;
                    var road=race.road.At(s);
                    var p=CarPose.Static(m);
                    p.center=road.Point3(d);p.pitch=road.Longitudinal(d);p.roll=road.Crossfall(d);
                    p.yaw=road.t.Angle;p.speed=velocity;p.gear=3;p.rpm=4300;
                    p.recordedLamps=true;p.lampTravel=wet?1:0;p.stopLight=i==1?.45f:0;
                    for(int k=0;k<4;k++){
                        float localX=(k%2==0?-.5f:.5f)*(k<2?a.fit.trackF:a.fit.trackR);
                        p.heights[k]+=road.Elevation(d+localX)+p.pitch*(k<2?.5f:-.5f)*m.wheelbase;
                        p.wheelRate[k]=velocity/(k<2?m.radiusF:m.radiusR);
                        p.wheelSpin[k]=s/(k<2?m.radiusF:m.radiusR);
                    }
                    return new Motion(p,s);
                }
                for(int k=0;k<156;k++){
                    float s=32+k*speed/Replay.frames;
                    float dx=k<64?.34f:k<=77?width+.19f:k<=95?width+.19f-(k-77)*.066f:
                               k<112?width-.998f+(k-95)*.102f:width+.736f;
                    float gap=k<=9?length+.18f:k<60?Mathf.Max(-9,8.8f-.44f*(k-10)):k<64?-9:.84f;
                    for(int i=0;i<cars.Length;i++){
                        float along=i==0?0:i==1?gap:i==2?25:k>=127?25.62f:41+(i-3)*12;
                        float lateral=i==0?0:i==1?dx:i==2?-2:i==3?-1.68f:2;
                        float pace=i==1&&k>9&&k<51?speed-17.6f:speed;
                        tape.samples[k*cars.Length+i]=SamplePose(i,s+along-cars[i].model.BumperBias,lateral,pace);
                    }
                }
                string file=Path.Combine(inspectionOutput,"pass-"+phase+".csv");
                using(var csv=new StreamWriter(file)){
                    csv.WriteLine("tick,subject,focus_fade,other_fade,cars,primary_buffers");
                    for(int k=0;k<=141;k++){
                        reelTime=(float)k/Replay.frames;
                        yield return null;
                        var pass=rig.passing;
                        int buffers=0;
                        foreach(var command in rig.camera.GetCommandBuffers(CameraEvent.BeforeForwardAlpha))
                            if(command.name=="Passing traffic")buffers++;
                        csv.WriteLine(FormattableString.Invariant($"{k},{subject},{a.passage:f5},{b.passage:f5},{pass.Count},{buffers}"));
                        if(k==7||k==17||k==26||k==34||k==61||k==76||k==92||k==121||k==136){
                            string label=k switch {7=>"Following",17=>"Closing",26=>"Overlap",34=>"Exit",61=>"Recovered",
                                76=>"Parallel",92=>"Sideswipe",121=>"Apart",_=>"Traffic"};
                            yield return Expose(phase+"-"+label,2);
                            bool fading=k==17||k==26||k==34||k==92;
                            bool background=k==136;
                            Verify(a.passage==0&&(fading?b.passage>.05f:b.passage==0)&&buffers==pass.Count&&
                                pass.Count==(fading||background?1:0)&&cars[2].passage==0&&
                                (background?cars[3].passage>.70f:cars[3].passage==0),
                                $"passing {phase} {label} amount {b.passage:f3} active {pass.Count}");
                        }
                        if(k==26){
                            SetAngle(Viewpoint.Cockpit);
                            yield return Expose(phase+"-Inside",3);
                            // Hold the camera, wheel, instruments and replay
                            // frame. Capture the unobstructed gauge reference.
                            try{
                                b.root.SetActive(false);
                                yield return Expose(phase+"-Dashboard",3);
                            }finally{b.root.SetActive(true);}
                            subject=1;SetAngle(Viewpoint.Chase);
                            yield return Expose(phase+"-Swap",3);
                            Verify(b.passage==0&&a.passage>.72f,"watched car stays opaque after subject change");
                            subject=0;SetAngle(Viewpoint.Chase);yield return null;
                        }
                        if(k==48)yield return Expose(phase+"-Recovering",2);
                        if(k==92){
                            SetAngle(Viewpoint.Free);director.PhotoDefault();
                            director.azimuth=117;director.elevation=14;
                            yield return Expose(phase+"-Quarter",3);
                            SetAngle(Viewpoint.Chase);
                        }
                    }
                }
                Scrub(.125f);yield return WaitFrames(3);
                Verify(rig.passing.Count==0&&a.passage==0&&b.passage==0,"scrub clears stale opacity and command buffers");
                tape=record;captureVideo=false;inspectionDt=0;
                LeaveEvent();yield return WaitPage(Page.Home,1500);
                Verify(rig.passing==null,"venue teardown releases transient car layer");
            }
        }
    }
}
