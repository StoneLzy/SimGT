using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Print the identical race from separated faders. Also pass one
        // running opponent along each side at fixed rpm to isolate the mix
        // from steering, opponent decisions, tyre noise and gear choice.
        IEnumerator PassingChecks(){
            FramePacer.Set(-1);pilot.guide=false;pilot.speedBlur=false;
            pilot.plan=new WeekendPlan{laps=3,course=3,mode=Discipline.Sprint,grid=8,level=3,
                sky=Sky.Day,period=DayPart.Noon};
            ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
            pilot.view=0;inspectionDt=.25f;StartWeekend(true);
            yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
            while(!started||race.time<21)yield return null;
            Change(Page.Pause);StartReplay();hidden=true;play=false;inspectionDt=0;
            var group=new Motion[race.field.Length];
            using var csv=new StreamWriter(Path.Combine(inspectionOutput,"position.csv"));
            csv.WriteLine("mode,frame,subject_kmh,rpm,range,side,first,second,third,fourth,fifth,sixth,seventh,pack");
            for(int i=0;i<group.Length;i++)Debug.Log($"MIX slot {i} {race.field[i].car.spec.model.file}");
            foreach(string shot in new[]{"Right","Left","Cabin","Roll","Inside","Fixed"}){
                bool artificial=shot=="Left"||shot=="Right"||shot=="Cabin";
                var lens=shot=="Inside"||shot=="Cabin"?Viewpoint.Cockpit:shot=="Fixed"?Viewpoint.Trackside:Viewpoint.Chase;
                foreach(string bus in new[]{"All","Other","Motor","Road"}){
                    if(artificial&&bus=="Road"||shot=="Left"&&bus=="Motor")continue;
                    var levels=new AudioPreferences();
                    if(bus!="All"){
                        levels.cues=levels.tyre=0;
                        if(bus!="Other")levels.traffic=0;
                        if(bus!="Road")levels.road=0;
                        if(bus!="Motor")levels.engine=0;
                    }
                    sound.FilmPrint(true);sound.Balance(levels,false);mixCapture.FilmStart();
                    for(int j=0;j<(artificial?600:900);j++){
                        float sec=j*(1f/60);
                        float t=artificial?7.5f:sec+.71f;
                        for(int i=0;i<group.Length;i++)group[i]=tape.At(t,i);
                        var pose=group[0].pose;
                        if(artificial){
                            pose.throttle=.88f;pose.rpm=5630;pose.speed=41;
                            pose.contactSound=default;pose.impact=0;pose.skid=0;
                            group[0]=new Motion(pose,group[0].station);
                            for(int i=1;i<group.Length;i++){
                                var actor=group[i].pose;
                                actor.speed=56;actor.throttle=.91f;actor.rpm=6230;
                                actor.yaw=pose.yaw;actor.skid=0;
                                actor.center=pose.center+pose.Right*(shot=="Left"?-3.68f:3.68f)+pose.Forward*(i==1?(sec-5)*15:220+i*20);
                                group[i]=new Motion(actor,group[i].station);
                            }
                        }
                        Vector3 mic=pose.center+(lens.InCar()?Vector3.up*1.08f:Vector3.up*2.13f-pose.Forward*6.05f);
                        Vector3 ear=pose.Right;
                        if(shot=="Fixed"){
                            var anchor=tape.At(7,0).pose;
                            mic=anchor.center+anchor.Right*10.4f+Vector3.up*1.85f;
                            ear=anchor.Forward;
                        }
                        sound.Live(race,group,.7f,lens,0,0,0,1,mic,ear);mixCapture.Print(sound.motor);
                        if(bus=="All"){
                            Vector3 gap=group[1].pose.center-pose.center;
                            var m=sound.motor;
                            csv.WriteLine(FormattableString.Invariant($"{shot},{j},{pose.speed*3.6f:F2},{pose.rpm:F1},{gap.magnitude:F3},{Vector3.Dot(ear,gap):F2},{m.left.gain:F4},{m.right.gain:F4},{m.third.gain:F4},{m.fourth.gain:F4},{m.voices[4].gain:F4},{m.voices[5].gain:F4},{m.voices[6].gain:F4},{m.pack:F4}"));
                        }
                    }
                    sound.FilmPrint(false);
                    Verify(mixCapture.Finish(inspectionOutput,shot+bus),"isolated "+shot+"/"+bus);
                    yield return null;
                }
            }
        }
    }
}
