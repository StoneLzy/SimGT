using System;
using System.Linq;
using System.IO;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void PenaltyTiming(){
        var road=Course("TC");
        foreach(var mode in new[]{Discipline.TimeTrial,Discipline.Free,Discipline.Sprint,Discipline.Endurance}){
            foreach(bool stopped in new[]{false,true}){
                var s=new Session(road,Setup.Factory(2),new Assists(),mode,Sky.Day,4,3,entries:1);
                var e=s.player;
                e.started=true;e.completed=2;e.stops=stopped?1:0;
                string tag=mode+" stops "+e.stops;
                s.Reposition(e);s.Reposition(e);
                Check(e.penalty==(s.OpenLaps?0:6)&&e.penalties.recoveries==(s.OpenLaps?0:2),
                    "each recovery counted immediately "+tag);
                for(int lap=3;lap<=4;lap++){
                    e.sector=2;e.car.Reset(lap*road.length-.01f,0,24);e.lapStart=-65;
                    e.wide=true;e.Mark(Invalid.Limits);
                    float before=e.penalty;
                    s.StepOnce(default);
                    int limits=s.OpenLaps?0:lap-2,missing=lap==4&&s.NeedsPit&&!stopped?1:0;
                    Check(e.completed==lap&&e.previous==(lap==3?Invalid.Reset:Invalid.Limits),
                        "first invalidation independent of penalty "+tag);
                    Check(e.penalties.excursions==limits&&e.penalties.missedStops==missing&&
                        e.penalty==before+(s.OpenLaps?0:2)+missing*60,"charges on crossing "+tag);
                }
                float total=e.penalty;
                s.Reposition(e);
                for(int i=0;i<48;i++)s.StepOnce(default);
                Check(e.penalty==total&&(s.OpenLaps?!e.done:e.done&&e.finish==s.PlayerTime+total),
                    "immutable corrected finish or non-penalised open session "+tag);
            }
        }
    }
    static void SectorLab(){
        passed=failed=0;
        PenaltyTiming();
        using var file=new StreamWriter(".work/logs/Splits.csv");
        file.WriteLine("Track,GradeMinPct,GradeMaxPct,ElevationSpanM,Sector1m,Sector2m,FinishM,Lap,S1,S2,S3,Time,MaxTravelMm,KerbSeconds,Invalid");
        foreach(var code in Tracks.Code){
            var road=Course(code);
            var r=new Session(road,Setup.Factory(5),new Assists(),Discipline.TimeTrial,Sky.Day,1,1,false);
            var e=r.player;var car=e.car;
            var command=default(Command);
            int events=0;
            float lastStamp=0,kerb=0,maxTravel=0;
            float minGrade=100*road.nodes.Min(x=>x.grade),maxGrade=100*road.nodes.Max(x=>x.grade);
            float rise=road.nodes.Max(x=>x.height)-road.nodes.Min(x=>x.height);
            Check(float.IsFinite(minGrade+maxGrade+rise)&&road.sector1>0&&road.sector2>road.sector1&&road.sector2<road.length,"grade and gates "+code);
            while(r.time<500&&e.completed<2){
                if((r.ticks&3)==0)command=e.ai.Race(4*Step,e,r.field);
                float old=car.s;
                r.StepOnce(command);
                foreach(var w in car.wheels)maxTravel=Max(maxTravel,Abs(w.travel)*1000);
                if(car.wheels.Any(w=>w.contact.kerb>.1f)){
                    if(kerb==0)Console.WriteLine($"{code} contact at {car.s:F1} m {car.d:F1} / {car.current.width:F1}");
                    kerb+=Step;
                }
                if(lastStamp==e.lastSplitAt)continue;
                int lap=events/3,gate=events%3+1;
                float line=lap*road.length+(gate==1?road.sector1:gate==2?road.sector2:road.length);
                Check(e.lastSector==gate&&e.lastSplit>0,code+" sector "+gate);
                Check(old<line&&car.s>=line&&Abs(e.lastSplitAt-(r.time-Step*Inverse(car.s,old,line)))<.00009f,code+" interpolation "+gate);
                if(lap>0&&e.best>0)Check(e.priorSplit>0,code+" sector reference "+gate);
                if(gate==3){
                    Check(Abs(e.last-e.split1-e.split2-e.lastSplit)<.0001f&&e.lapTime<.005f&&e.sector==0,code+" sum and restart");
                    file.WriteLine($"{code},{minGrade:F2},{maxGrade:F2},{rise:F2},{road.sector1},{road.sector2},{road.length},{e.completed},{e.split1:F4},{e.split2:F4},{e.lastSplit:F4},{e.last:F4},{maxTravel:F2},{kerb:F3},{e.previous}");
                    maxTravel=kerb=0;
                }
                events++;lastStamp=e.lastSplitAt;
            }
            Check(e.completed==2&&events==6&&e.resets==0,code+" two full laps");
            var onGrid=new Session(road,Setup.Factory(5),new Assists(),Discipline.Sprint,Sky.Day,1,2,true,1);
            while(!onGrid.Ended&&onGrid.time<270)onGrid.StepOnce(default);
            Check(onGrid.Ended&&onGrid.player.lastSector==3&&onGrid.player.shortFirst==(road.GridLine>0),code+" chequered");
            if(road.GridLine>0)Check(onGrid.player.best==0&&onGrid.player.best1==0&&onGrid.player.best2==0&&onGrid.player.best3==0,code+" short start not counted");
            Check(onGrid.player.finish==onGrid.PlayerTime+onGrid.player.penalty,code+" corrected finish");
        }
        file.Flush();Console.WriteLine(File.ReadAllText(".work/logs/Splits.csv"));
        Complete();
    }
    static void Grades(){
        passed=failed=0;
        using var file=new StreamWriter(".work/logs/Grades.csv");
        file.WriteLine("GradePct,BankPct,Coast2sKmh,Stop100M,LateralM,PitchDeg,RollDeg,MaxTravelMm");
        float[] speed=new float[3],braking=new float[3],offset=new float[3];
        for(int stage=0;stage<2;stage++)for(int i=0;i<3;i++){
            float grade=stage==0?(i-1)*.1f:0,bank=stage==1?(i-1)*.06f:0;
            var road=Flat(grade:grade,bank:bank);
            var v=New(5,track:road,speed:100);
            float peak=0;
            for(int n=0;n<480;n++){
                v.Tick(new Command{analog=true,autoDriver=true});
                foreach(var w in v.wheels)peak=Max(peak,Abs(w.travel)*1000);
            }
            float stop=BrakeTest(New(5,track:road));
            file.WriteLine($"{grade*100:F1},{bank*100:F1},{v.Kmh:F3},{stop:F3},{v.d:F4},{v.pitch/Rad:F2},{v.roll/Rad:F2},{peak:F2}");
            if(stage==0){speed[i]=v.Kmh;braking[i]=stop;}
            else offset[i]=v.d;
            Check(Abs(v.pitch-grade)<.024f&&Abs(v.roll+bank)<.02f&&peak<20,"attitude "+grade+" "+bank);
        }
        Check(speed[0]>speed[1]+4&&speed[1]>speed[2]+4,"gravity coast");
        Check(braking[0]>braking[1]+1&&braking[1]>braking[2]+1,"grade braking");
        Check(offset[0]<offset[1]-.04f&&offset[1]<offset[2]-.04f,"camber force");
        file.Flush();Console.WriteLine(File.ReadAllText(".work/logs/Grades.csv"));Complete();
    }
}

