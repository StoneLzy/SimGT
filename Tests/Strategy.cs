using System;
using SimGT;

partial class Probe
{
    static void StrategyChecks()
    {
        int checks=0;
        void Test(bool result,string name){
            if(!result)throw new Exception("strategy: "+name);
            checks++;
        }
        int coverage=0;
        for(int i=0;i<Model.All.Length;i++){
            var tune=Setup.Factory(i);
            var spec=new Spec(tune);
            int mask=(1<<tune.tyre)|(1<<(int)Tyre.Rain);
            for(int t=0;t<Tracks.Count;t++){
                foreach(Sky sky in Enum.GetValues<Sky>()){
                    foreach(Discipline race in Enum.GetValues<Discipline>()){
                        var tips=new StintAdvice(spec,t,sky,race,6,spec.model.EnergyCapacity,mask);
                        Test((mask&(1<<(int)tips.available))!=0&&(mask&(1<<(int)tips.next))!=0,"inventory");
                        Test(tips.burn>0&&tips.seconds>0&&tips.add>=0&&tips.add<=spec.model.EnergyCapacity,"estimates");
                        Test(race==Discipline.Endurance?tips.stopLap>0&&tips.stopLap<6:!tips.Stop,"legal lap");
                        if(sky==Sky.Storm||sky==Sky.Rain)Test(tips.start==Tyre.Rain&&tips.next==Tyre.Rain,"wet");
                        if(sky==Sky.Day)Test(!Compound.All[(int)tips.start].rain,"dry");
                        if(spec.model.Electric)Test(tips.add%5==0,"battery");
                        coverage++;
                    }
                }
            }
        }
        var road=Course("FJ");
        var original=Setup.Factory(5);
        var car=new Spec(original);
        var test=new StintAdvice(car,3,Sky.Dynamic,Discipline.Endurance,5,7,-1);
        Test(test.start==Tyre.Intermediate&&test.add>0&&test.stopLap==2,"front crosses start");
        var low=new StintAdvice(car,3,Sky.Day,Discipline.Endurance,5,1,-1);
        Test(low.low&&low.stopLap==1&&low.add>test.add,"cannot comfortably reach first stop");
        var s=new Session(road,original,new Assists(),Discipline.Endurance,Sky.Day,6,2,entries:1,directing:true);
        var e=s.player;var v=e.car;
        Test(s.TeamStrategy().stopLap==3&&!e.manualTyres&&e.service==Service.None,"guidance has no effect on the car");
        v.wheels[1].wear=.91f;
        Test(s.TeamStrategy().stopLap==1,"check most worn tyre");
        v.wheels[1].wear=0;
        e.completed=3;e.stops=1;v.s=road.length*3+20;
        Test(!s.TeamStrategy().Stop,"requirement fulfilled");
        e.energyPerMetre=.005f;
        v.ServiceEnergy(2);
        Test(s.TeamStrategy().stopLap==4,"high consumption");
        v.s=road.length*4+road.entry+10;
        Test(s.TeamStrategy().stopLap==5,"no instruction to use a passed entrance");
        e.completed=5;
        Test(!s.TeamStrategy().Stop,"no last-lap booking");
        var run=new Session(road,original,new Assists(),Discipline.Sprint,Sky.Day,2,1,entries:1);
        e=run.player;v=e.car;
        v.Reset(1450,0,0);e.started=true;
        void Outside(int n){for(int j=0;j<n;j++)run.TrackReturn(e);}
        v.outside=4;Outside(719);
        Test(e.ReturnSeconds==0,"grace");
        Outside(1);Test(e.ReturnSeconds==5,"countdown");
        v.outside=3;Outside(1);Test(e.ReturnSeconds==0&&e.resets==0,"cancel");
        v.outside=4;e.crossingPit=true;Outside(2000);Test(e.resets==0&&e.ReturnSeconds==0,"pit approach");
        e.crossingPit=false;e.service=Service.Entry;Outside(2000);Test(e.resets==0,"pit lane");
        e.service=Service.None;run.guidanceLocked=true;Outside(2000);Test(e.resets==0,"school");
        run.guidanceLocked=false;v.airborne=.1f;Outside(2000);Test(e.resets==0,"jump");
        v.airborne=0;Outside(1919);Test(e.ReturnSeconds==1&&e.resets==0,"wait out 5s");
        Outside(1);Test(e.resets==1&&e.penalties.recoveries==1&&v.outside==0&&e.cooldown>2&&e.ReturnSeconds==0,"one protected rescue");
        Console.WriteLine($"PASS {coverage} car/track/sky/mode combinations, {checks} tyre, fuel, stint and recovery checks");
    }
}
