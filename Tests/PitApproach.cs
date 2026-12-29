using System;
using SimGT;
using static System.MathF;

partial class Probe
{
    static void PitApproach(){
        passed=failed=0;
        foreach(var code in Tracks.Code){
            var r=Course(code);
            Check(r.entry<r.limitIn&&r.limitIn<r.limitOut&&r.limitOut<r.exit,code+" line ordering");
            for(int bay=0;bay<8;bay++)
                Check(r.Stall(bay)>r.limitIn+17&&r.Stall(bay)<r.limitOut-17,code+" bay in controlled area");
            int earliest=int.MaxValue,latest=int.MinValue;
            for(int x=r.entryOpen;x<r.entryDivider;x++){
                var t=r.At(x);
                if(!r.InPitMouth(x,t.lane,t))continue;
                earliest=Math.Min(earliest,x);latest=Math.Max(latest,x);
            }
            Check(earliest<latest,code+" capture");
            for(int k=0;k<5;k++){
                var mode=k==3?Discipline.Cup:k==4?Discipline.Endurance:Discipline.Free;
                var session=new Session(r,Setup.Factory(k==3?32:5),new Assists(),mode,k==4?Sky.Storm:Sky.Day,6,3,
                    entries:1,championship:Championship.InternationalGT,initialEnergy:32);
                var e=session.player;var v=e.car;
                int x=k==2?latest:k==1?(latest+earliest)/2:earliest;
                string id=$"{code} / {k}";
                var sample=r.At(x);
                v.Reset(r.length+x,sample.lane,(k==0?132:k==1?227:k==2?355:170)/3.6f);
                e.started=true;e.completed=0;e.sector=2;e.lapStart=-68;
                session.StepOnce(default);
                Check(e.service==Service.Entry,id+" natural capture");
                if(!e.Guided)continue;
                // Stomp on the throttle and steer away: guided driving must
                // remain in charge, even with zero fuel and no booked stop.
                var abuse=new Command{throttle=1,steer=-r.side,up=true};
                e.keepSet=k==1||k==2;session.Supply(k==4);
                bool brake=false,bayStop=false,wasLimited=false,accelAfter=false,firstLap=false;
                float maxSpeed=0,maxViolation=0,early=0,after=0,maxRPM=0;
                float delay=-1,pressed=0,at=0,exit=0,jump=0,maxNeg=0;
                while(e.Guided&&session.time<186){
                    var pos=v.position;
                    float before=e.pitV,prior=v.s-e.station;
                    session.StepOnce(abuse);
                    float z=v.s-e.station;
                    if(e.InBox)bayStop=true;
                    if(v.brake>.05f&&z<r.limitIn){
                        if(!brake)pressed=r.PitArc(r.limitIn)-r.PitArc(z);
                        brake=true;
                    }
                    if(z<r.limitIn&&early==0&&session.time>=.12f)early=e.pitV;
                    if(!firstLap&&e.completed==1&&!(session.ShortGrid&&e.previous==Invalid.ShortStart)){
                        firstLap=true;
                        Check(e.previous==Invalid.Service&&e.invalid==Invalid.Service&&e.markedBest==e.last&&e.best==0,id+" in/out split");
                    }
                    if(r.Limited(z)){
                        if(!wasLimited){delay=session.time;at=e.pitV;}
                        wasLimited=true;
                        maxSpeed=Max(maxSpeed,e.pitV);
                        maxViolation=Max(maxViolation,e.pitV-session.PitSpeed);
                    }
                    if(z>r.limitOut){
                        if(prior<=r.limitOut)exit=e.pitV;
                        after=Max(after,e.pitV);
                        if(e.pitV>before+.001f&&e.pitV>session.PitSpeed+.3f)accelAfter=true;
                    }
                    if(e.Guided){
                        maxRPM=Max(maxRPM,v.rpm/v.spec.limit);
                        maxNeg=Max(maxNeg,(before-e.pitV)*240);
                        jump=Max(jump,(v.position-pos).Length);
                    }
                }
                Check(wasLimited&&bayStop&&!e.Guided&&firstLap&&e.completed==1,id+" full drive-through");
                Check(maxSpeed<=session.PitSpeed+.002f&&maxRPM<=1.001f,id+" compliant speed / rpm");
                Check(brake||x>=r.limitIn-4||e.approachSpeed<session.PitSpeed+.1f,id+" brakes upstream");
                Check(e.invalid==Invalid.Service&&e.best==0,id+" marked departure");
                if(k==0){
                    // Finish the out-lap, then a clean lap and check both columns.
                    e.sector=2;e.lapStart=session.time-56;v.Reset(r.length*2-1,0,22);
                    for(int j=0;j<30&&e.completed==1;j++)session.StepOnce(default);
                    Check(e.completed==2&&e.previous==Invalid.Service&&e.markedBest==e.last&&e.best==0,id+" out lap updated");
                    float marked=e.markedBest;e.sector=2;e.lapStart=session.time-58;v.Reset(r.length*3-1,0,22);
                    for(int j=0;j<30&&e.completed==2;j++)session.StepOnce(default);
                    Check(e.previous==Invalid.None&&e.last==e.best&&e.markedBest==marked,id+" clean after exit");
                }
                Console.WriteLine($"{code},{k},{x},{r.limitIn},{r.limitOut},{session.PitSpeed*3.6f:F2},{delay:F2},{early*3.6f:F2},{pressed:F2},{at*3.6f:F2},{maxSpeed*3.6f:F2},{maxViolation:F4},{exit*3.6f:F2},{after*3.6f:F2},{accelAfter},{maxNeg:F2},{jump:F3}");
            }
        }
        Complete();
    }
}
