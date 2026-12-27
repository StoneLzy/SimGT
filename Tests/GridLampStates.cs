using System;
using System.IO;
using SimGT;

partial class Probe
{
    // Verify the initial physical state separately from the camera, LOD,
    // shader and beam photometry checked by the player with -simSuite gridlights.
    static void GridLampStates(){
        int starts=0,entrants=0,popups=0;
        void Check(bool pass,string message){
            if(!pass)throw new InvalidOperationException(message);
        }
        void Test(Road road,int id,Sky weather,DayPart day,bool team){
            var s=new Session(road,Setup.Factory(id),new Assists(),Discipline.Sprint,
                weather,2,2,entries:8,period:day,directing:team);
            foreach(var e in s.field){
                bool on=Weather.AutomaticLights(s.sky,s.period,0)||road.ApproachTunnel(e.car.s,false);
                if(day==DayPart.Night)Check(on,"Missing night lights");
                if(day==DayPart.Noon&&weather==Sky.Day)Check(!on,"Extra lights at noon "+road.code);
                Check(!e.manualLights&&e.lowBeam==on&&e.lampTravel==(on?1:0),
                    $"Grid {road.code} {e.id} {weather} {day}");
                entrants++;
                if(MotorPool.Retractable(e.car.spec.setup.car)){
                    Check(HeadlampLinkage.Angle(e.car.spec.setup.car,e.lampTravel)==e.lampTravel,"Unsettled bucket");
                    popups++;
                }
            }
            starts++;
        }
        foreach(string path in Directory.GetFiles("Assets/Resources/Courses","??.bytes")){
            var road=Course(Path.GetFileNameWithoutExtension(path));
            foreach(DayPart day in Enum.GetValues<DayPart>())
                Test(road,6,Sky.Day,day,false);
            Test(road,5,Sky.Storm,DayPart.Night,true);
            Test(road,0,Sky.Rain,DayPart.Noon,false);
        }
        var fuji=Course("FJ");
        for(int i=0;i<Model.All.Length;i++)Test(fuji,i,Sky.Day,DayPart.Night,i%2==0);
        // Advance the actual switching interval and linkage after a clock
        // change, with the car stationary and safely outside the tunnel.
        var cycle=new Session(fuji,Setup.Factory(6),new Assists(),Discipline.Sprint,Sky.Day,2,2,entries:1,period:DayPart.Cycle);
        foreach(var (t,on) in new[]{(52,false),(389,true),(695,true)}){
            cycle.ticks=t*240-1;
            for(int i=0;i<166;i++)cycle.StepOnce(default);
            Check(cycle.player.lowBeam==on&&cycle.player.lampTravel==(on?1:0),"Cycle at "+t);
        }
        var tunnel=new Session(Course("TK"),Setup.Factory(6),new Assists(),Discipline.Sprint,Sky.Day,2,2,entries:1);
        foreach(var (station,on) in new[]{(Road.ParkEntry-85,false),(Road.ParkEntry-47,true),(Road.ParkExit+47,false)}){
            tunnel.player.car.Reset(station,0);
            for(int i=0;i<178;i++)tunnel.StepOnce(default);
            Check(tunnel.player.lowBeam==on&&tunnel.player.lampTravel==(on?1:0),"Tokyo automatic low beam "+station);
        }
        Console.WriteLine($"Grid lights passed {starts} starts, {entrants} entrants, {popups} retractable, clock and tunnel transitions.");
    }
}
