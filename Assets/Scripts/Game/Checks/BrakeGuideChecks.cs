using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        bool holdGuidePose;
        IEnumerator BrakeGuideChecks(){
            FramePacer.Set(60);
            pilot.quality=3;rig.SetQuality(3);
            pilot.view=0;pilot.guide=pilot.brakeArea=true;
            pilot.guideStyle=0;pilot.brakeLine=pilot.goldGuide=false;
            ChangeCar(1);
            foreach(string scene in new[]{"Noon","Night","Storm"}){
                bool storm=scene=="Storm",dark=scene=="Night";
                pilot.plan=new WeekendPlan{mode=Discipline.Free,course=Array.IndexOf(Tracks.Code,"FJ"),
                    period=dark?DayPart.Night:DayPart.Noon,sky=storm?Sky.Storm:Sky.Day};
                inspectionDt=1/60f;
                StartWeekend();yield return WaitPage(Page.Run,1500);
                if(page!=Page.Run)yield break;
                yield return Expose(scene+"-Line",26);
                Verify(!effects.DrawingLine&&!effects.Marking,scene+" held at grid");
                testDrive=new Command{throttle=1};
                yield return WaitFrames(21);
                Verify(!effects.DrawingLine&&!effects.Marking,scene+" first motion clear");
                // In this inspection only, freeze drivetrain and lighting for
                // the A/B photos. Use the actual track and tyre planner.
                holdGuidePose=true;testDrive=default;
                var v=Machine;var e=Player;var road=race.road;
                float velocity=storm?43:56;
                var planView=effects.Preview;
                e.started=true;e.BeginLap();e.lapStart=0;
                void Seek(float at){
                    race.ticks+=36;race.time=race.ticks*SMath.Step;
                    e.clock=race.time;
                    v.Reset(at,road.At(at).line*.8f,velocity);
                    v.Wetness(race.sky,race.time);
                    planView.Update();
                }
                race.ticks=240*17;
                float anchor=-1;
                for(int i=12;i<road.length-200;i+=9){
                    Seek(i);
                    float ahead=planView.Start-i;
                    if(ahead>24&&ahead<41&&planView.Zone(planView.Start+5)>.62f&&planView.End-planView.Start>44){
                        anchor=i;break;
                    }
                }
                Verify(anchor>0,scene+" road brake point");
                if(anchor<=0){holdGuidePose=false;yield return ReturnToClub();continue;}
                for(int i=0;i<10;i++)Seek(anchor);
                var p=new Motion(e);last[0]=now[0]=frame[0]=p;
                director.ResetHead();director.Cut();
                Debug.Log($"GUIDE {scene} v={v.Kmh:F1} station={anchor:F1} start={planView.Start:F1} end={planView.End:F1} target={planView.Target*3.6f:F1} fade={planView.Visibility:F3}");
                pilot.guide=true;pilot.goldGuide=false;pilot.guideStyle=0;
                pilot.brakeArea=true;pilot.view=0;
                yield return Expose(scene+"-Dynamic",22);
                Verify(effects.DrawingLine&&effects.Marking,scene+" line and braking area");
                pilot.brakeArea=false;
                yield return Expose(scene+"-NoBars",11);
                Verify(effects.DrawingLine&&!effects.Marking,scene+" line only");
                pilot.guide=false;
                yield return Expose(scene+"-Clear",11);
                Verify(!effects.DrawingLine&&!effects.Marking,scene+" neither visible");
                pilot.brakeArea=true;
                yield return Expose(scene+"-Zone",11);
                Verify(!effects.DrawingLine&&effects.Marking,scene+" area only");
                pilot.guide=true;pilot.goldGuide=true;
                yield return Expose(scene+"-Gold",11);
                for(int i=1;i<3;i++){
                    pilot.guideStyle=i;pilot.goldGuide=false;
                    yield return Expose(scene+"-Style"+i,11);
                    Verify(effects.DrawingLine&&effects.Marking,scene+" dynamic style "+i);
                    pilot.goldGuide=true;
                    yield return Expose(scene+"-GoldStyle"+i,11);
                    Verify(effects.DrawingLine&&effects.Marking,scene+" gold style "+i);
                }
                pilot.guideStyle=0;pilot.goldGuide=false;pilot.brakeLine=true;
                yield return Expose(scene+"-BrakeOnly",11);
                Verify(effects.DrawingLine&&effects.Marking,scene+" braking segments only");
                pilot.brakeLine=false;pilot.view=3;director.Cut();
                yield return Expose(scene+"-Cockpit",22);
                // Cross the first stripe and approach from outside the
                // racing line so the chase-view body cannot hide the cue.
                float at=planView.Start+8;
                for(int j=0;j<8;j++){
                    Seek(at);
                    float off=road.At(at).line>0?-3.35f:3.35f;
                    v.Reset(at,Mathf.Clamp(road.At(at).line+off,-4,4),velocity);
                }
                p=new Motion(e);last[0]=now[0]=frame[0]=p;
                pilot.view=0;director.Cut();
                yield return Expose(scene+"-Inside",21);
                pilot.brakeArea=false;yield return Expose(scene+"-Bare",12);
                pilot.brakeArea=true;
                Verify(effects.DrawingLine,scene+" first line texture spans a measurable interval");
                holdGuidePose=false;hud=false;
                yield return WaitFrames(2);
                Verify(!effects.DrawingLine&&!effects.Marking,scene+" hide with HUD");
                hud=true;Change(Page.Pause);yield return ReturnToClub();
            }
        }
    }
}
