using System;
using System.IO;
using System.Linq;
using SimGT;
partial class Probe
{
    // Real driver, tyres and 240 Hz wheel solver. Compare each tyre, not
    // just the dashboard average. No grip, fuel or position overrides.
    static void StintChecks(string[] args){
        passed=failed=0;
        Directory.CreateDirectory(".work/logs");
        using var log=new StreamWriter(".work/logs/TyreStints.csv");
        log.WriteLine("model,course,compound,discipline,laps,lap,seconds,meanWear,maxWear,maxTemp,stops,wallHits");
        (float mean,float max,int stops,float time) Run(string name,string code,Tyre set,int laps,bool endurance=false){
            int id=Array.FindIndex(Model.All,m=>m.file==name);
            var setup=Setup.Factory(id);setup.tyre=(int)set;
            var road=Course(code);
            var mode=endurance?Discipline.Endurance:Discipline.Sprint;
            var run=new Session(road,setup,new Assists(),mode,Sky.Day,laps,3,entries:1,directing:true);
            var e=run.player;var v=e.car;
            string title=$"{name} {code} {set} {laps} {mode}";
            int lap=0;float hottest=0,peak=0;bool half=false;
            for(int i=0;i<180;i++)run.Stage(0,1f/60);
            while(!run.Classified&&run.time<laps*320){
                run.StepOnce(default);
                foreach(var wheel in v.wheels){
                    peak=Math.Max(peak,wheel.wear);
                    hottest=Math.Max(hottest,wheel.temperature);
                }
                if(e.completed==lap&&(half||v.s<road.length*.5f))continue;
                if(!half&&!endurance)Check(peak<.18f,title+" first half lap");
                half=true;
                float mark=lap==e.completed?.5f:e.completed;
                lap=e.completed;
                float max=v.wheels.Max(w=>w.wear);
                log.WriteLine(FormattableString.Invariant($"{name},{code},{set},{mode},{laps},{mark},{run.time:F2},{v.Wear:F5},{max:F5},{hottest:F1},{e.stops},{v.wallHits}"));
            }
            Check(e.done&&e.completed==laps&&e.resets==0,title+" finish");
            Check(v.tyre==set&&v.Wear>0&&peak<(endurance?.975f:.65f),title+" sustainable set");
            Check(endurance?e.stops>=1:e.stops==0,title+" strategy");
            return (v.Wear,peak,e.stops,run.PlayerTime);
        }
        foreach(string track in Tracks.Code)Run("M4GT3",track,Tyre.Soft,4);
        if(args.Length>1&&args[1]=="fleet")
            foreach(var model in Model.All)Run(model.file,"TK",Tyre.Soft,4);
        foreach(var tyre in new[]{Tyre.SportSoft,Tyre.ComfortSoft})Run("FD","SZ",tyre,4);
        var soft=Run("M4GT3","FJ",Tyre.Soft,4,true);
        var a=Run("M4GT3","FJ",Tyre.Soft,4);
        var b=Run("M4GT3","FJ",Tyre.RaceMedium,4);
        var c=Run("M4GT3","FJ",Tyre.Hard,4);
        Check(a.time<b.time&&b.time<c.time,"short-run pace");
        Check(a.mean>b.mean*1.25f&&b.mean>c.mean*1.25f,"compound separation");
        var s=Run("LC500","TK",Tyre.Soft,12,true);
        var m=Run("LC500","TK",Tyre.RaceMedium,12,true);
        var h=Run("LC500","TK",Tyre.Hard,12,true);
        Check(s.stops>m.stops&&h.stops==1&&m.time<s.time,"late second stop and strategy crossover");
        // Longer events must not divide away the additional wear.
        Session Race(int laps)=>new Session(Course("FJ"),Setup.Factory(2),new Assists(),Discipline.Endurance,Sky.Day,laps,3,entries:3);
        var shortRace=Race(4);var longRace=Race(12);
        Check(shortRace.field.All(e=>e.car.wearRate==longRace.player.car.wearRate),"common mileage scale");
        Check(longRace.field.All(e=>e.car.wearRate==longRace.player.car.wearRate),"player and rival wear");
        var vehicle=longRace.player.car;
        vehicle.Reset(0,0,30);
        for(int j=0;j<480;j++)vehicle.Tick(default);
        float used=vehicle.Wear;
        vehicle.Reset(60,0,25);
        Check(used>0&&vehicle.Wear==used&&vehicle.DistanceOnTyres>40,"reposition keeps tyres");
        vehicle.Fit(Tyre.Soft);
        Check(vehicle.Wear==0&&vehicle.DistanceOnTyres==0,"new set starts new stint");
        Complete();
    }
}
