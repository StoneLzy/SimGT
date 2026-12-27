using System;
using System.IO;
using System.Linq;
using SimGT;
using static System.MathF;
using static SimGT.SMath;

partial class Probe
{
    static void WaterTest(){
        passed=failed=0;
        Road Wet(int side){
            var field=new byte[18000*2*64];
            for(int i=0;i<field.Length;i++){
                bool pool=side==0||side<0&&i%64<32||side>0&&i%64>=32;
                field[i]=pool?(byte)222:(byte)38;
            }
            return Flat(drainage:field);
        }
        var marina=Course("YM");
        foreach(float station in new[]{327f,349f,358f,367f,391f,425f,460f,477f,485f,506f}){
            bool dry=station>=365&&station<=477;
            float shield=marina.Roof(station,true);
            float film=marina.FilmExposure(station,true);
            Check(Abs(marina.FilmExposure(station)-1)<1e-5f,"upper-deck field at "+station);
            Check(Abs(marina.FilmExposure(station+marina.length,true)-film)<1e-4f,"wrapped pit exit");
            Check(Abs(film-(1-.942f*shield))<1e-6f,"same service roof in the two weather passes");
            if(dry)Check(film>.05f&&film<.06f,"no rain pool under slab");
            if(station<350||station>492)Check(film==1,"open service exit");
        }
        var left=Wet(-1);var right=Wet(1);var reservoir=Wet(0);
        foreach(string place in new[]{"TC","LS"}){
            var road=Course(place);
            float a=0,b=0;
            for(int i=0;i<road.length;i++){
                float s=i+.2f;
                float m=road.Puddle(s,.778f,1);
                float edge=road.Puddle(s,-2.82f,1);
                a+=m;b+=edge;
                Check(m>=0&&m<=1&&road.Puddle(s,-2,0)==0&&edge>=0&&edge<=1,"bounded film "+place);
                Check(Abs(m-road.Puddle(s-road.length,.778f,1))<.0007f,"lap periodic "+place);
            }
            Console.WriteLine($"Rain retention {place} wheel path {a/road.length:F3}, 2.8 m off line {b/road.length:F3}");
            Check(b>a&&a>0,"preferential drainage "+place);
            float Trace(Sky sky){
                var race=new Session(road,Setup.Factory(1),new Assists(),Discipline.TimeTrial,sky,1,1);
                var paths=race.paths;
                Check(paths.Displaced(-.12f,.75f)==0,"no track before crossing "+place);
                for(int j=0;j<10;j++){
                    for(int i=-10;i<=10;i++)paths.Pass(i*.56f,.75f,.56f,.14f);
                }
                float fraction=paths.Displaced(-.12f,.75f);
                Check(fraction>.36f&&fraction<.75f,"finite displacement "+place);
                Check(Abs(paths.Displaced(road.length-.12f,.75f)-fraction)<.001f,"periodic trail "+place);
                Check(paths.Displaced(-.12f,-.75f)==0,"separate tracks "+place);
                var at=road.At(0);
                var contact=road.Ground(at.Point(at.line+.75f),0,false,1,paths);
                Check(Abs(contact.film+paths.Displaced(0,.75f)-1)<.005f,"contact follows trail "+place);
                race.time=110;
                for(int k=1;k<=40;k++){
                    race.ticks=k*64;
                    race.time+=64*Step;
                    paths.Update(race);
                }
                float residual=paths.Displaced(-.12f,.75f);
                Check(residual<fraction&&residual>0,"film recovery "+place);
                float error=0;
                for(int i=0;i<paths.mask.Length;i++){
                    float s=(i/WaterPaths.Width)*(float)road.length/paths.rows;
                    float d=(i%WaterPaths.Width-31.5f)*.5f;
                    error=Max(error,Abs(paths.mask[i]/255f-paths.Displaced(s,d)));
                }
                Check(error<.0021f,"all shader cells match the tyre path "+place+" "+error);
                return residual;
            }
            Check(Trace(Sky.Rain)<.24f*Trace(Sky.Clearing),"rain fills track faster "+place);
            var eventPlan=new Session(road,Setup.Factory(2),new Assists(),Discipline.Endurance,Sky.Showers,4,1);
            Check(Weather.Recommend(Sky.Showers,34)==Tyre.Rain&&Weather.Recommend(Sky.Showers,226)==Tyre.Sport,"shower strategy");
            Check(Weather.Recommend(Sky.Clearing,25)==Tyre.Rain&&Weather.Recommend(Sky.Clearing,149)==Tyre.Sport,"drying strategy");
            eventPlan.time=225;
            eventPlan.Request(true);
            Check(eventPlan.player.order==Tyre.Sport,"auto strategy");
            eventPlan.SelectTyre(Tyre.Hard);
            eventPlan.Request(true);
            eventPlan.Request(true);
            Check(eventPlan.player.order==Tyre.Hard,"retain driver selection");
        }
        Console.WriteLine("140 km/h wet stops (m), split water yaw at 0.8 s");
        for(int id=0;id<6;id++){
            float Stop(int kind,Road pad){
                return BrakeTest(New(id,kind,1,true,track:pad),140);
            }
            var baseS=Stop(1,straight);var poolS=Stop(1,reservoir);
            var baseR=Stop(4,straight);var poolR=Stop(4,reservoir);
            Check(poolS>baseS&&poolR>baseR&&poolR<poolS&&poolR/baseR<poolS/baseS,"braking order "+id);
            float Split(Road pad,int compound){
                var car=New(id,compound,1,true,new Assists{stability=0,steer=0},speed:140,track:pad);
                for(int j=0;j<192;j++)car.Tick(emergency);
                Check(car.wheels.Any(w=>w.water>.91f)&&car.wheels.Any(w=>w.water<.01f),"independent wheel water "+id);
                Check(Abs(car.yaw)<.38f&&float.IsFinite(car.yawRate),"bounded split yaw "+id);
                return car.yaw/Rad;
            }
            float x=Split(left,1),y=Split(right,1),z=Split(left,4);
            Console.WriteLine($"{Model.All[id].code,-6} sport {baseS:F2} / {poolS:F2}, rain tyre {baseR:F2} / {poolR:F2}, left/right {x:F3} / {y:F3} deg, rain tyre {z:F3} deg");
            Check(x>.005f&&y<-.005f&&Abs(x+y)<.14f,"opposed yaw "+id);
        }
        foreach(var sky in new[]{Sky.Showers,Sky.Clearing}) {
            var wet=Weather.At(sky,49,true);
            if(sky==Sky.Clearing)Check(wet.shower<.01f&&wet.water>.71f,"film persists");
            else Check(wet.shower>.85f&&wet.water<wet.shower,"shower builds");
            foreach(string place in new[]{"TC","LS"}){
                var a=Setup.Factory(2);a.tyre=(int)Tyre.Rain;
                var race=new Session(Course(place),a,new Assists(),Discipline.Sprint,sky,3,1,true,1);
                for(int k=0;k<240*520&&!race.Ended;k++)race.StepOnce(default);
                var v=race.player.car;
                Console.WriteLine($"{place} {sky} {race.player.completed} laps, {race.time:F2} s, {v.wallHits} walls, {race.player.resets} resets");
                Check(race.Ended&&v.wallHits==0&&race.player.resets==0,"variable sky "+place);
            }
        }
        Complete();
    }
}
