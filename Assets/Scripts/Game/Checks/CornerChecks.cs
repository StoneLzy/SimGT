using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator CornerChecks(){
            if(!Pilot.Trial)yield break;
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);
            pilot.mirror=false;pilot.guide=pilot.brakeArea=true;
            pilot.view=0;ChangeCar(5);
            foreach(var set in new[]{("FJ",DayPart.Noon,Sky.Day),("SZ",DayPart.Noon,Sky.Day),
                                      ("RB",DayPart.Night,Sky.Storm),("NN",DayPart.Morning,Sky.Day)}){
                string code=set.Item1;
                int at=code=="FJ"?648:code=="SZ"?4870:code=="RB"?353:142;
                int mps=code=="FJ"?36:code=="SZ"?55:34;
                pilot.plan=new WeekendPlan{mode=Discipline.Free,course=Array.IndexOf(Tracks.Code,code),
                    period=set.Item2,sky=set.Item3};
                pilot.cornerCues=0;pilot.view=0;
                inspectionDt=1/60f;
                StartWeekend();yield return WaitPage(Page.Run,25000);
                if(page!=Page.Run)yield break;
                yield return WaitFrames(20);
                Verify(effects.VisibleCues==0,code+" grid clear");
                holdGuidePose=true;
                var v=Machine;var e=Player;var road=race.road;
                int aligned=0;
                var marks=CornerMap.Build(road);
                foreach(var cue in marks){
                    var contact=road.Ground(cue.point,cue.s,halfWidth:.025f,halfLength:.035f);
                    if(contact.paint>.99f&&contact.edge<0&&contact.kerb==0)aligned++;
                }
                Verify(aligned>0&&aligned==marks.Length,code+" painted edge anchors "+aligned);
                e.started=true;e.BeginLap();e.lapStart=0;
                race.ticks=240*17;
                void Seek(int s,float speed){
                    for(int j=0;j<11;j++){
                        race.ticks+=36;race.time=race.ticks*SMath.Step;e.clock=race.time;
                        v.Reset(s,road.At(s).line,speed);v.Wetness(race.sky,race.time);
                        effects.Preview.Update();
                    }
                    last[0]=now[0]=frame[0]=new Motion(e);
                    director.ResetHead();director.Cut();
                }
                Seek(at,mps);
                yield return Expose(code+"-Approach",21);
                Verify(effects.VisibleApexes>=1&&effects.VisibleCues<=4,code+" visible corner");
                bool fast=code=="SZ";
                Verify(fast?effects.VisibleCues==1:effects.VisibleCues>1,code+" fast vs braking turn "+effects.VisibleCues);
                pilot.cornerCues=1;
                yield return Expose(code+"-Apex",10);
                Verify(effects.VisibleApexes==effects.VisibleCues&&effects.VisibleCues>0,code+" apex alone");
                pilot.cornerCues=2;
                yield return Expose(code+"-Clear",8);
                Verify(effects.VisibleCues==0,code+" no markers");
                pilot.cornerCues=0;pilot.guide=pilot.brakeArea=false;
                pilot.view=3;director.Cut();
                yield return Expose(code+"-Cabin",16);
                Verify(!effects.DrawingLine&&!effects.Marking&&effects.VisibleCues>0,code+" without line");
                pilot.guide=pilot.brakeArea=true;
                pilot.view=0;Seek(at+(fast?49:67),fast?51:19);
                yield return Expose(code+"-Kerb",19);
                if(code=="FJ"){
                    Seek(658,30);
                    yield return Expose("FJ-Turn",19);
                    Verify(effects.VisibleCues>=2,"outside turn and inside apex");
                    Seek(758,24);
                    yield return Expose("FJ-Exit",19);
                    Verify(effects.VisibleCues>effects.VisibleApexes,"visible outside release");
                }
                hud=false;yield return WaitFrames(3);
                Verify(effects.VisibleCues==0,code+" clean screen");
                holdGuidePose=false;hud=true;
                Change(Page.Pause);yield return ReturnToClub();
            }
        }
    }
}
