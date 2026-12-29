using System;
using System.Linq;
using System.IO;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

static partial class SchoolProbe
{
    static void Rolling(bool full)
    {
        int cases=0;
        float leastSpace=100,maxDrift=0;
        for(int id=0;id<Tracks.Count;id++)
        foreach(int car in full?new[]{2,33,37}:new[]{2})
        foreach(int gap in full?new[]{1,0,2}:new[]{id%3})
        foreach(Sky sky in full?new[]{Sky.Day,Sky.Storm}:new[]{id%2==0?Sky.Day:Sky.Storm}){
            var road=Course(id);
            var plan=Setup.Factory(car);
            if(sky==Sky.Storm)plan.tyre=(int)Tyre.Rain;
            if(road.GhostTime(2)==0)Must(road.LoadGhostPace(File.ReadAllBytes("Assets/Resources/School/"+road.code+".bytes")),"race notes "+road.code);
            var race=new Session(road,plan,new Assists(),Discipline.Sprint,sky,1,3,entries:8,directing:true,rolling:true,interval:gap);
            race.BriefDrivers(1+cases);
            var order=race.field.OrderBy(x=>x.rank).ToArray();
            float minGap=100,worstGap=0,maxOff=0,minV=500,maxSlip=0,green=0,gapAfter=100,afterDrift=-100;
            int early=0,out0=0,crash0=0,wall0=0,after=0;
            while(race.Forming){
                race.StepOnce(new Command{throttle=1,brake=1,steer=-1});
                for(int k=0;k<order.Length;k++){
                    var e=order[k];var v=e.car;
                    if(k>0){
                        float space=order[k-1].car.s-v.s;
                        minGap=Min(minGap,space);worstGap=Max(worstGap,Abs(space-race.spacing));
                    }
                    maxOff=Max(maxOff,Abs(v.d));minV=Min(minV,v.Kmh);
                    maxSlip=Max(maxSlip,Abs(v.GroundSpeed-race.convoySpeed)*3.6f);
                    if(v.outside==4)out0++;if(v.wallHits>0)wall0++;if(e.contacts>0)crash0++;
                    if(e.started||e.rank!=k+1||e.invalid!=Invalid.None||v.s>=0)early++;
                }
            }
            green=order[0].car.s;
            while(race.GreenClock<6){
                race.StepOnce(default);
                for(int k=0;k<order.Length;k++){
                    var e=order[k];var v=e.car;
                    if(k>0)gapAfter=Min(gapAfter,(order[k-1].car.position-v.position).Length);
                    afterDrift=Max(afterDrift,Abs(v.d)-v.current.width);
                    if(e.contacts>0||v.wallHits>0||e.resets>0)after++;
                }
            }
            string tag=$"{road.code} car {car} interval {race.spacing} m {sky}";
            Must(race.ticks>=240*Session.RollIn&&race.spacing==Session.Interval(gap)
                &&Session.SpacingChoice(race.StartMode)==gap,"launch plan "+tag);
            Must(minGap>8&&worstGap<4&&maxOff<1.4f&&green<0&&green> -38&&minV>16&&
                early+out0+wall0+crash0+after==0,tag+$" min {minGap:F3}, offset {maxOff:F3}, slot error {worstGap:F3}, early {early}, limits {out0}, wall {wall0}, contact {crash0}, following {after}");
            cases++;
            leastSpace=Min(leastSpace,minGap);maxDrift=Max(maxDrift,maxOff);
            Console.WriteLine($"{tag} speed {race.convoySpeed*3.6f:F2}, min. separation {minGap:F2}, drift {maxOff:F2}, speed error {maxSlip:F2}, flag at {green:F2}, after launch {gapAfter:F2}, edge distance {-afterDrift:F2}");
        }
        Console.WriteLine($"Verified {cases} rolling starts, minimum spacing {leastSpace:F3} m, maximum offset {maxDrift:F3} m.");
    }
    static void FinishMatrix()
    {
        for(int i=0;i<Tracks.Count;i++){
            var road=Course(i);var tune=Setup.Factory(2);
            var standing=new Session(road,tune,new Assists(),Discipline.Sprint,Sky.Day,1,2);
            Must(!standing.rolling&&!standing.Forming&&standing.StartDelay==0&&standing.StartMode==0&&
                standing.player.car.s==road.GridLine-7-road.GridPitch*4&&standing.player.car.Speed<.001f,"standing grid "+road.code);
            var flying=new Session(road,tune,new Assists(),Discipline.TimeTrial,Sky.Day,1,2,directing:true,rolling:true);
            Must(!flying.rolling&&!flying.directing&&flying.player.car.s==road.TrialEntry&&flying.player.car.Kmh>50&&
                flying.player.lapTime==0&&!flying.player.started,"time trial "+road.code);
            var race=new Session(road,tune,new Assists(),Discipline.Sprint,Sky.Day,1,3,entries:4,directing:true,rolling:true,interval:i%3);
            race.BriefDrivers(1234+i);
            // A normal flying lap of the Nordschleife or the 24h loop
            // exceeds 440 s. Budget for 20 m/s on the long circuits.
            float lapBudget=Max(440,road.length/20f);
            while(!race.Ended&&race.time<lapBudget)race.StepOnce(default);
            Must(race.Ended&&race.player.completed==1&&race.FlagStamp>race.PlayerTime&&race.player.lastSector==3&&!race.player.shortFirst,"full flying lap "+road.code);
            race.Classify(240*130);
            Must(race.Classified&&race.Finishers==race.field.Length&&race.Pending==0,"classification "+road.code);
            foreach(var e in race.field){
                Must(e.done&&e.flagTime>Session.RollIn&&e.completed==1&&e.split1>0&&e.split2>0&&e.lastSplit>0&&
                    Abs(e.finish-(e.flagTime+e.penalty-Session.RollIn))<.0001f&&
                    Abs(e.last-e.split1-e.split2-e.lastSplit)<.0001f,"race clock "+road.code);
            }
            Must(Abs(race.PlayerTime-(race.player.finish-race.player.penalty))<.0001f&&
                Abs(race.FlagStamp-race.PlayerTime-race.StartDelay)<.0001f,"replay stamp "+road.code);
            Console.WriteLine($"{road.code} {race.Finishers} flags, lap {race.player.last:F3}, race {race.PlayerTime:F3}, replay {race.FlagStamp:F3}");
            foreach(bool stop in new[]{true,false}){
                var driver=new Session(road,tune,new Assists{automatic=false},Discipline.Sprint,Sky.Day,1,3,entries:5,rolling:true,interval:i%3);
                var v=driver.player.car;
                var blocked=new Command{handbrake=1,steer=1,throttle=1,brake=1};
                for(int tick=0;tick<240*Session.RollIn;tick++)driver.StepOnce(blocked);
                Must(!driver.Forming&&Abs(driver.GreenClock)<.0001f&&v.handbrake<.01f&&!driver.player.started,"pre-green controls "+road.code);
                var cmd=new Command{analog=true,directBrake=true,directThrottle=true,brake=stop?.78f:0,throttle=stop?0:.83f};
                driver.StepOnce(cmd);
                Must(stop?v.brake>.77f&&v.requestedThrottle==0:Abs(v.requestedThrottle-.83f)<.0001f,"immediate pedal "+road.code);
                for(int tick=0;tick<60;tick++)driver.StepOnce(cmd);
                Must(driver.player.contacts==0&&v.outside!=4&&v.wallHits==0,"manual handover "+road.code);
            }
        }
    }
}
