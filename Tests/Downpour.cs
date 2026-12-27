using System;
using System.Linq;
using SimGT;
using static System.MathF;
using static SimGT.SMath;

partial class Probe
{
    static void RainTest(bool laps){
        passed=failed=0;
        // Flat, 0.5 m cells with a representative shallow depression,
        // constant across both lanes. Same warm tyres, speed, input samples
        // and ABS programme each time. Values describe the game only.
        var grid=new byte[18000*128];
        Array.Fill(grid,(byte)132);
        Road pad=Flat(drainage:grid);
        Vehicle Prepare(Tyre tyre,Sky sky,float speed){
            var a=New(5,(int)tyre,Weather.Film(sky,0),true,new Assists{stability=0,steer=0,abs=true},
                speed:speed,track:pad);
            a.Wetness(sky,30);
            a.Reset(500,0,speed*kph);
            return a;
        }
        float Stop(Tyre tyre,Sky sky,float speed=100)=>BrakeTest(Prepare(tyre,sky,speed),speed);
        float Corner(Tyre tyre,Sky sky){
            var a=Prepare(tyre,sky,100);
            float mean=0;
            for(int k=0;k<240;k++){
                var prev=a.velocity;
                a.Tick(new Command{autoDriver=true,analog=true,steer=.179f});
                if(k>=90)mean+=(a.velocity-prev).Dot(a.Right)/(Step*G);
            }
            return mean/150;
        }
        float Lift(Tyre tyre,Sky sky,float speed){
            var a=Prepare(tyre,sky,speed);
            for(int k=0;k<22;k++)a.Tick(default);
            return a.wheels.Average(w=>w.liftFraction);
        }
        Console.WriteLine("R35 | wet stops 100-0 m / 140-0 m | 100 km/h step steer mean g | model water lift fraction (60,140 km/h)");
        foreach(var tyre in new[]{Tyre.Rain,Tyre.Sport,Tyre.Soft}){
            foreach(var sky in new[]{Sky.Day,Sky.Rain,Sky.Storm}){
                Console.WriteLine($"{tyre,-7} {sky,-7} {Stop(tyre,sky),6:F2}  {Stop(tyre,sky,140),6:F2}  {Corner(tyre,sky):F3}  {Lift(tyre,sky,60):F3}   {Lift(tyre,sky,140):F3}");
            }
            Check(Stop(tyre,Sky.Storm)>Stop(tyre,Sky.Rain)*1.03f,"storm stopping "+tyre);
            Check(Corner(tyre,Sky.Storm)<Corner(tyre,Sky.Rain)*.98f,"storm turning "+tyre);
            Check(Lift(tyre,Sky.Storm,140)>Lift(tyre,Sky.Storm,60)*1.56f,"speed dependent "+tyre);
            Check(Lift(tyre,Sky.Rain,140)<Lift(tyre,Sky.Storm,140),"water depth "+tyre);
        }
        Check(Stop(Tyre.Rain,Sky.Storm)<Stop(Tyre.Sport,Sky.Storm),"channels clear the footprint");
        Check(Stop(Tyre.Sport,Sky.Day)<Stop(Tyre.Rain,Sky.Day),"sport tyre advantage on dry");
        Check(Stop(Tyre.Rain,Sky.Storm)<Stop(Tyre.Rain,Sky.Rain)*1.32f,"rain tyres playable");
        Check(Weather.Flood(Sky.Dynamic,73)>.43f&&Weather.Rate(Sky.Dynamic,73)<.04f,"rain has gone, pools remain");
        Check(Weather.Film(Sky.Dynamic,154)<.002f&&Weather.Rate(Sky.Dynamic,154)<.002f,"sun dries line before next cell");
        Check(Weather.Rate(Sky.Dynamic,25,-1400,0)>Weather.Rate(Sky.Dynamic,25,1400,0)+.45f,"moving front");
        foreach(var venue in new[]{"TC","LS","SZ","FJ"}){
            var road=Course(venue);
            float shallow=0,deep=0;
            for(int i=0;i<road.length;i++){
                shallow+=road.Puddle(i,.77f,1);deep+=road.Puddle(i,.77f,1,1);
            }
            Console.WriteLine($"Mean standing water {venue}    {shallow/road.length:F3} -> {deep/road.length:F3}");
            Check(deep>shallow*1.25f&&deep<road.length,"pools expand "+venue);
            for(int j=0;j<354*4;j++){
                var p=road.nodes[(j*21)%road.length].p;
                var sky=Weather.At(Sky.Dynamic,j*.25f,road.Japan,DayPart.Morning,p.x,p.z);
                float next=Weather.Flood(Sky.Dynamic,j*.25f+.25f,p.x,p.z);
                Check(sky.flood>=0&&sky.flood<=1&&sky.water>=0&&sky.water<=1&&Abs(sky.flood-next)<.022f,"front continuity");
                Check(Abs(Weather.Rate(Sky.Dynamic,sky.clock+Weather.Period,p.x,p.z)-sky.rainfall)<.001f,"radar cycle");
            }
            var a=Setup.Factory(5);
            foreach(var period in Enum.GetValues<DayPart>()){
                var eventPlan=new Session(road,a,new Assists(),Discipline.TimeTrial,Sky.Day,1,1,false,1,period);
                Check(eventPlan.player.lowBeam==Weather.Headlamps(Sky.Day,period),"headlights "+venue+period);
            }
            if(laps)foreach(var s in new[]{Sky.Storm,Sky.Dynamic}){
                a.tyre=(int)(s==Sky.Storm?Tyre.Rain:Tyre.Sport);
                var e=new Session(road,a,new Assists(),Discipline.Sprint,s,1,1,true,8,DayPart.Night);
                for(int k=0;k<390*240&&!e.Ended;k++)e.StepOnce(default);
                e.Classify(240*220);
                Console.WriteLine($"{venue} {s} R35 {e.PlayerTime:F2} s, walls {e.player.car.wallHits} resets {e.player.resets}, field walls {e.field.Sum(v=>v.car.wallHits)} resets {e.field.Sum(v=>v.resets)}.");
                Check(e.Classified&&e.field.All(q=>q.done&&q.resets==0),"finish without resets "+venue+s);
                Check(e.player.car.wallHits==0,"clean winner "+venue+s);
            }
        }
        Complete();
    }
}
