using System;
using System.Globalization;
using SimGT;

// A complete CPU-only run complements the much shorter GPU residency tour.
// Use the exact public Session and the same factory grid as the handheld test.
internal static class CircuitTest
{
    static void Check(bool condition,string why){
        if(!condition)throw new InvalidOperationException(why);
    }
    internal static int Run(int id){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Console.WriteLine("id,code,metres,driver,model,rank,laps,penalty_ms,total_ms,resets");
        for(int i=0;i<Tracks.Count;i++){
            Road road=Drive.Course(i);
            Check(road.length==Tracks.Metres[i]&&road.code==Tracks.Code[i]&&
                  road.sector1>0&&road.sector1<road.sector2&&road.sector2<road.length,"Course data "+i);
            var options=new WeekendPlan{grid=4,level=2,startMode=2,startPosition=3,noContact=true,course=i};
            var rolling=new Weekend(road,id,false,1,5,Setup.Factory(id),Pilot.DeliveryTyres(id),options);
            var test=rolling.Run;
            Check(test.field.Length==4&&test.difficulty==2&&test.laps==5&&test.player.startPosition==3&&
                  test.noContact&&test.Forming&&test.spacing==16,"Weekend settings "+i);
            for(int f=0;f<121;f++)rolling.Update(1,1f/30,new Command{throttle=1});
            Check(!test.Forming && test.ticks>=960&&test.ticks<980 && test.GreenClock>0,"Rolling release "+i);
            var meeting=new Weekend(road,id,true,1);
            var race=meeting.Run;
            int limit=Tracks.LapWindow(road.length)*240;
            for(int t=0;t<limit&&!race.Ended;t+=8)meeting.Update(1,1f/30,new Command{analog=true});
            for(int t=0;t<limit&&!race.Classified;t+=12)race.Classify(12);
            Check(race.Classified&&race.Finishers==8&&race.field.Length==8,"Grid not classified "+road.code);
            int places=0;
            foreach(var e in race.field){
                Check(e.completed==1 && e.finish>0 && float.IsFinite(e.finish) && e.rank is >=1 and <=8,"Bad result "+road.code);
                places|=1<<e.rank;
                Console.WriteLine($"{i},{road.code},{road.length},{e.id},{e.car.spec.setup.car},{e.rank},{e.completed},{(int)(e.penalty*1000)},{(int)(e.finish*1000)},{e.resets}");
            }
            Check(places==510,"Duplicate positions "+road.code);
        }
        return 0;
    }
}
