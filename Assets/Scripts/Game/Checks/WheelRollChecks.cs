using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Measure the real wheel centres relative to the moving upright.
        // In particular don't count heave, camber, steering or the banking
        // of the road as a geometry error. The local angle of the disc
        // should follow the rolling tyre, that of a caliper must not.
        sealed class WheelProbe
        {
            readonly Transform hub,roller;
            readonly Transform[] calipers,brakes;
            readonly Vector3 tireCentre,rimCentre;
            readonly Vector3[] reference;

            static Vector3 Centre(List<Vector3> points){
                if(points.Count<20)throw new InvalidDataException("Missing rolling surface");
                Vector3 result=default;
                for(int k=0;k<72;k++){
                    float a=k*Mathf.PI/36;
                    Vector3 axis=new Vector3(0,Mathf.Cos(a),Mathf.Sin(a));
                    float projection=-100;
                    foreach(var p in points)projection=Mathf.Max(projection,Vector3.Dot(p,axis));
                    result+=axis*projection;
                }
                return result/36;
            }

            internal WheelProbe(RoadCar car,int i){
                hub=car.hubs[i];roller=car.rollers[i];
                var samples=Gauges(car,i);
                tireCentre=Centre(samples[0].cloud);
                rimCentre=Centre(samples[1].cloud);
                var stationary=new List<Transform>();
                var rotors=new List<Transform>();
                foreach(var part in hub.GetComponentsInChildren<MeshFilter>()){
                    string id=part.name;
                    if(id.Contains("Caliper")||id.Contains("FixedBobbins"))stationary.Add(part.transform);
                    if(part.transform.parent.name=="Brake assembly")
                        rotors.Add(part.transform.parent);
                }
                calipers=stationary.ToArray();brakes=rotors.ToArray();
                reference=new Vector3[calipers.Length];
                for(int k=0;k<calipers.Length;k++)
                    reference[k]=hub.InverseTransformDirection(calipers[k].up);
            }

            static float Angle(Vector3 first,Vector3 second)=>
                2*Mathf.Asin(Mathf.Min(1,.5f*(first-second).magnitude))*Mathf.Rad2Deg;

            internal float Observe(RoadCar car,int i,out Vector3 tire,out Vector3 rim,out float axis,out float fixedError,out float discError){
                Vector3 offset=(roller.position-hub.position)*1000;
                tire=offset+roller.TransformVector(tireCentre)*1000;
                rim=offset+roller.TransformVector(rimCentre)*1000;
                axis=Angle(roller.right,hub.right);
                fixedError=discError=0;
                for(int j=0;j<calipers.Length;j++)
                    fixedError=Mathf.Max(fixedError,Angle(hub.InverseTransformDirection(calipers[j].up),reference[j]));
                foreach(var rotor in brakes)
                    discError=Mathf.Max(discError,Angle(rotor.up,roller.up));
                if(!car.DiscSeated(i)||brakes.Length==0)discError=180;
                return offset.magnitude;
            }
        }

        // Run at normal replay cadence, with the player's motion sampling
        // and antialiasing. Select the fastest straight and a loaded bend
        // from the actual recording instead of staging steering angles.
        IEnumerator WheelRollChecks(){
            FramePacer.Set(-1);pilot.quality=3;rig.SetQuality(3);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=true;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            using var csv=new StreamWriter(Path.Combine(inspectionOutput,"roll.csv"));
            csv.WriteLine("model,course,phase,tick,clock_s,wheel,speed_kmh,steer_deg,bank_deg,travel_mm,rate_rad,spin_rad,phase_error,hub_mm,tire_mm,rim_mm,axis_deg,caliper_deg,disc_deg,tire_x,tire_y,tire_z,rim_x,rim_y,rim_z");
            var end=new WaitForEndOfFrame();
            foreach(var file in new[]{"FD","E36","E30"}){
                int which=Array.FindIndex(Model.All,m=>m.file==file);
                ChangeCar(which);pilot.garage[pilot.SlotIndex]=Setup.Factory(which);
                int course=file=="E30"?3:12;
                pilot.plan=new WeekendPlan{laps=3,course=course,mode=Discipline.Sprint,level=3,
                    grid=4,sky=Sky.Day,period=DayPart.Morning};
                inspectionDt=.35f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started||race.time<41.5f)yield return null;
                Change(Page.Pause);StartReplay();
                var actor=cars[0];
                actor.SelectMesh(true,actor.pose.center,1100);
                var probes=new WheelProbe[4];
                for(int i=0;i<4;i++)probes[i]=new WheelProbe(actor,i);
                float fast=0,bend=0,maxV=0,load=0;
                for(float s=5;s<tape.End-1;s+=.05f){
                    var p=tape.At(s,0).pose;
                    if(p.speed>maxV){maxV=p.speed;fast=s;}
                    float g=Mathf.Abs(p.wheelTurn.x+p.wheelTurn.y)*p.speed*p.speed;
                    if(g>load&&p.speed>21){load=g;bend=s;}
                }
                hidden=true;subject=0;rate=1;inspectionDt=1f/60;captureVideo=true;
                bool clip=file=="FD"||file=="E36";
                float highSpeed=clip?Mathf.Clamp(fast-1.5f,.25f,tape.End-3.16f):fast-.8f;
                foreach(var (phase,start) in new[]{("Launch",.25f),("Fast",highSpeed),("Turn",bend-.8f)}){
                    SetAngle(Viewpoint.Free);
                    director.PhotoDefault();director.azimuth=-62;director.elevation=8;director.zoom=.543f;
                    float az=director.azimuth*Mathf.Deg2Rad,el=director.elevation*Mathf.Deg2Rad;
                    var sight=new Vector3(Mathf.Sin(az)*Mathf.Cos(el),Mathf.Sin(el),Mathf.Cos(az)*Mathf.Cos(el));
                    var m=actor.model;
                    var axle=new Vector3(-.5f*(m.trackF+m.widthF),m.radiusF-.661f,.5f*m.wheelbase-m.BumperBias);
                    float boom=director.zoom*6.861f;
                    Vector3 aim=Quaternion.Inverse(Quaternion.LookRotation(-sight))*axle;
                    director.offset=new Vector2(aim.x,aim.y)*(boom/Mathf.Max(1,boom+aim.z));
                    bool sequence=clip&&phase=="Fast";
                    Scrub(start);
                    if(sequence)yield return WaitFrames(7);
                    play=true;
                    CarPose lastPose=default;float lastClock=0,minSpeed=1e4f,peak=0,steer=0;
                    Vector3 worst=default;
                    float upright=0,disc=0,caliper=0,phaseError=0;
                    int dropped=0;
                    for(int tick=0;tick<(sequence?180:96);tick++){
                        yield return null;yield return end;
                        var p=actor.pose;float speed=p.speed*3.6f;
                        minSpeed=Mathf.Min(minSpeed,speed);peak=Mathf.Max(peak,speed);
                        if(tick>0&&Mathf.Abs(reelTime-lastClock-1f/60)>.00005f)dropped++;
                        for(int i=0;i<4;i++){
                            float error=probes[i].Observe(actor,i,out var tire,out var rim,out float tilt,out float fixedDrift,out float discDrift);
                            worst=Vector3.Max(worst,new Vector3(error,tire.magnitude,rim.magnitude));
                            upright=Mathf.Max(upright,tilt);disc=Mathf.Max(disc,discDrift);caliper=Mathf.Max(caliper,fixedDrift);
                            float turn=p.wheelTurn[i]*Mathf.Rad2Deg;
                            steer=Mathf.Max(steer,Mathf.Abs(turn));
                            float drift=tick==0?0:SMath.WrapAngle(p.wheelSpin[i]-lastPose.wheelSpin[i]
                                -.5f*(p.wheelRate[i]+lastPose.wheelRate[i])*(reelTime-lastClock));
                            phaseError=Mathf.Max(phaseError,Mathf.Abs(drift)*Mathf.Rad2Deg);
                            csv.WriteLine(FormattableString.Invariant($"{file},{Tracks.Code[course]},{phase},{tick},{reelTime:F6},{i},{speed:F3},{turn:F4},{Mathf.Atan(actor.groundGrade.x)*Mathf.Rad2Deg:F4},{p.travel[i]*1000:F4},{p.wheelRate[i]:F5},{p.wheelSpin[i]:F6},{drift:F6},{error:F6},{tire.magnitude:F6},{rim.magnitude:F6},{tilt:F6},{fixedDrift:F6},{discDrift:F6},{tire.x:F6},{tire.y:F6},{tire.z:F6},{rim.x:F6},{rim.y:F6},{rim.z:F6}"));
                        }
                        lastPose=p;lastClock=reelTime;
                        if(sequence||tick==9||tick==47||tick==87){
                            var screen=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(inspectionOutput,$"{file}-{phase}-{tick:000}.jpg"),screen.EncodeToJPG(96));
                            VFX.Drop(screen);
                        }
                    }
                    csv.Flush();
                    Verify(dropped==0&&worst.x<.02f&&worst.y<.45f&&worst.z<.26f&&upright<.002f&&disc<.002f&&caliper<.002f,
                        $"{file} {phase} replay steps lost={dropped} centres mm={worst:F5} upright={upright:F5} fixed={caliper:F5} rotor={disc:F5}");
                    Verify(phase=="Launch"?minSpeed<24:phase=="Turn"?steer>.1f:peak>130,
                        $"{file} {phase} {minSpeed:F1}-{peak:F1} km/h steering={steer:F2}");
                    Verify(phaseError<.7f,$"{file} {phase} max angle drift={phaseError:F4} degrees");
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
