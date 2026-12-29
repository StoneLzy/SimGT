using System;
using System.Linq;
using SimGT;
partial class Probe
{
    static void FreePractice(string[] args){
        passed=failed=0;
        int ev=Array.FindIndex(Model.All,m=>m.Electric);
        float longest=0;
        foreach(var code in args.Length>1?args[1].Split(','):Tracks.Code){
            var r=Course(code);
            foreach(bool fly in new[]{false,true}){
                int car=fly&&ev>=0?ev:5;
                var s=new Session(r,Setup.Factory(car),new Assists(),Discipline.Free,fly?Sky.Dynamic:Sky.Day,1,3,
                    false,8,initialEnergy:17,directing:true,rolling:true,academy:new TeamBook(),freeFly:fly);
                var e=s.player;var v=e.car;var id=code+"/"+fly;
                Check(s.FreeRun&&s.OpenLaps&&!s.TimeTrial&&s.field.Length==1&&!s.rolling&&!s.directing&&s.learning==null&&
                    !s.NeedsPit&&!s.ShortGrid&&!s.Ended&&!s.Classified&&s.constantSupplies,"isolated "+id);
                Check(!e.started&&v.s<0&&v.Speed>1==fly&&v.wearRate==0,"entry "+id);
                float energy=v.Stored;
                var driver=new Driver(v);
                Command input=default;
                while(e.completed<2&&s.time<900){
                    if(s.ticks%4==0)input=driver.Race(4*SMath.Step,e,s.field);
                    s.StepOnce(input);
                }
                Check(e.completed==2&&!e.done&&s.lapSerial==2&&e.last>1&&e.lastEligible&&s.Pending==1,"two full laps "+id);
                Check(v.Wear==0&&Math.Abs(energy-v.Stored)<.00001f&&v.distance>r.length,"supplies held "+id);
                longest=Math.Max(s.time,longest);
                Console.WriteLine($"{id} {e.completed} laps last {e.last:F2} supply {energy:F2}->{v.Stored:F2} temp {v.Temp:F0}");
            }
        }
        var track=Course("FJ");
        Session Make(Discipline mode=Discipline.Free)=>new Session(track,Setup.Factory(5),new Assists(),mode,Sky.Day,4,3,entries:1,freeConsumption:true);
        var ss=Make();
        for(int i=0;i<240*10;i++)ss.StepOnce(new Command{throttle=.85f});
        Check(!ss.constantSupplies&&ss.player.car.Stored<ss.player.car.Capacity&&ss.player.car.Wear>0,"optional fuel and tyre consumption");
        foreach(var mode in new[]{Discipline.Free,Discipline.TimeTrial,Discipline.Sprint}){
            foreach(var incident in new[]{Invalid.None,Invalid.Contact,Invalid.Barrier,Invalid.Limits,Invalid.Reset,Invalid.Service}){
                var s=Make(mode);
                var e=s.player;e.started=true;e.completed=1;e.sector=2;
                e.car.Reset(2*track.length-2,0,24);e.lapStart=-61;
                e.Mark(incident);
                for(int i=0;i<40&&e.completed==1;i++)s.StepOnce(default);
                string label=mode+"/"+incident;
                Check(e.completed==2&&e.previous==incident&&e.invalid==Invalid.None&&e.last>61,"retained lap "+label);
                Check(e.lastEligible&&e.best>0==(incident==Invalid.None)&&
                    e.markedBest>0==(incident!=Invalid.None),"independent records "+label);
                e.sector=2;e.car.Reset(3*track.length-1,0,24);
                e.Mark(Invalid.Limits);e.Mark(Invalid.Reset);
                float best=e.best;
                for(int i=0;i<40&&e.completed==2;i++)s.StepOnce(default);
                Check(e.lastEligible&&e.previous==Invalid.Limits&&e.markedBest==e.last&&e.best==best,"rescue after excursion "+label);
                e.sector=2;e.car.Reset(4*track.length-1,0,24);e.lapStart-=75;
                e.Mark(Invalid.Service);e.Mark(Invalid.Contact);
                float marked=e.markedBest;
                for(int i=0;i<40&&e.completed==3;i++)s.StepOnce(default);
                Check(e.previous==Invalid.Service&&e.markedBest==marked&&e.best==best,"slower out-lap preserved "+label);
            }
        }
        Console.WriteLine($"Longest free run {longest:F2} s, electric vehicle {ev}");
        Complete();
    }
}
