using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    // Fixed 240 Hz. Both tyres of each axle start on the specified material.
    static void SurfaceLab(){
        passed=failed=0;
        var lawn=Flat(5,15);
        var stone=Flat(5,31);
        var sand=Flat(5,31,name:"LS");
        var lip=Flat(5,15,corner:.013f);
        var bump=Flat();
        var grab=new Command{autoDriver=true,analog=true,brake=1};
        var coast=new Command{autoDriver=true,analog=true};
        using var file=new StreamWriter(".work/logs/Surfaces.csv");
        file.WriteLine("Surface,Film,Stop100m,CoastKmhAfter2s,MeanGrip,Pickup,PeakSuspensionMm,PeakBodyG");
        var patches=new (Surface kind,Road road,float d)[]{
            (Surface.Road,lawn,0),(Surface.Grass,lawn,-8),(Surface.Gravel,stone,-8),(Surface.Sand,sand,-8)};
        var metrics=new Dictionary<(Surface,int),(float stop,float speed,float mu)>();
        foreach(var (kind,road,d) in patches)foreach(int wet in new[]{0,1}){
            Vehicle Start(){
                var car=New(5,rain:wet,track:road);
                car.Reset(500,d,100*kph);
                Check(car.wheels.All(w=>w.contact.type==kind),kind+" four contact patches");
                return car;
            }
            var v=Start();var b=Start();
            float peak=0,maxAccel=0,avg=0;
            for(int n=0;n<480;n++){
                float before=v.heave;
                v.Tick(coast);
                avg+=v.wheels.Average(w=>w.gripFactor)/480;
                peak=Max(peak,1000*v.wheels.Max(w=>Abs(w.travel)));
                maxAccel=Max(maxAccel,Abs(v.heave-before)/Step/G);
            }
            for(int n=0;n<2400&&b.Kmh>1.5f;n++)b.Tick(grab);
            float stop=b.distance;
            Check(b.Kmh<=1.5f&&stop>23&&stop<155,kind+" braking");
            Safe(v,kind+" coasting");Safe(b,kind+" stop");
            Check(v.wallHits==0&&b.wallHits==0,kind+" clean strip");
            metrics[(kind,wet)]=(stop,v.Kmh,avg);
            float dirt=v.wheels.Average(w=>w.grit);
            Check(kind==Surface.Road?dirt==0:dirt>.85f,kind+" carries dirt");
            file.WriteLine($"{kind},{wet},{stop:F2},{v.Kmh:F2},{avg:F3},{dirt:F3},{peak:F2},{maxAccel:F3}");
            if(kind==Surface.Road)continue;
            v.Reset(625,0);
            for(int n=0;n<180;n++)v.Tick(grab);
            Check(Abs(v.wheels[0].grit-dirt)<.025f,kind+" dirt retained while stopped");
            v.Reset(625,0,22);
            v.Tick(coast);float dirty=v.wheels[0].gripFactor;
            for(int n=0;n<520;n++)v.Tick(coast);
            Check(v.wheels[0].grit<.09f&&v.wheels[0].gripFactor>dirty*1.11f,kind+" grip recovery");
            v.Fit(Tyre.Rain);Check(v.wheels.All(w=>w.grit==0),kind+" fresh set");
        }
        foreach(int wet in new[]{0,1}){
            var tar=metrics[(Surface.Road,wet)];var turf=metrics[(Surface.Grass,wet)];
            var trap=metrics[(Surface.Gravel,wet)];var loose=metrics[(Surface.Sand,wet)];
            Check(tar.speed>turf.speed&&turf.speed>trap.speed&&trap.speed>loose.speed,"rolling loss order "+wet);
            Check(tar.mu>trap.mu&&trap.mu>turf.mu&&tar.mu>loose.mu,"grip order "+wet);
            Check(tar.stop<turf.stop&&tar.stop<trap.stop,"asphalt braking "+wet);
        }
        Check(metrics[(Surface.Grass,1)].stop>metrics[(Surface.Grass,0)].stop*1.3f,"saturated grass");
        Contact At(float edge)=>lip.Ground(lip.nodes[500].Point(5+edge),500);
        Check(At(-.156f).paint>.82f,"boundary line");
        Check(At(0).kerb>.47f&&At(0).kerb<.53f,"half tyre on kerb");
        Check(At(.6f).kerb>.99f&&At(.6f).h>.039f&&At(.6f).h<.049f,"kerb crown");
        Check(At(1.64f).type==Surface.Escape&&At(1.64f).paint>.99f,"painted exit");
        Check(At(2.78f).type==Surface.Grass,"grass outside apron");
        var last=At(-.5f);
        for(int k=-49;k<=360;k++){
            var c=At(k*.01f);
            Check(Abs(c.h-last.h)<.004f&&Abs(c.kerb-last.kerb)<.09f&&Abs(c.grass-last.grass)<.09f,"continuous contact "+k);
            last=c;
        }

        // Steer across an edge at speed. The right wheels climb first.
        foreach(int id in Enumerable.Range(0,Model.All.Length)){
            foreach(int kmh in new[]{75,215}){
                var v=New(id,track:lip);
                v.Reset(500,3.62f,kmh*kph);
                v.velocity+=new V2(2.45f,0);
                float climb=0,force=0;
                for(int j=0;j<215;j++){
                    v.Tick(coast);
                    climb=Max(climb,v.wheels[1].travel);
                    force=Max(force,v.wheels.Max(w=>w.loadRatio));
                }
                Safe(v,"kerb "+id);
                Check(force<10&&v.wallHits==0&&Abs(v.roll)<.25f&&v.airborne==0,"edge stability "+id+" at "+kmh);
            }
        }
        // Isolate compression, rebound and a post-bump decay on one axle.
        bump.nodes[517].height=.049f;bump.nodes[518].height=.049f;
        foreach(int damper in new[]{71,100,139}){
            var v=New(5,track:bump,speed:125,edit:s=>s.damping=damper);
            float peak=0,extend=0,diss=0,settled=0;
            for(int i=0;i<480;i++){
                v.Tick(coast);
                foreach(var w in v.wheels){
                    peak=Max(peak,w.travel);extend=Min(extend,w.travel);diss+=Abs(w.dampingForce)*Step;
                    if(i>=398)settled=Max(settled,Abs(w.travel));
                }
            }
            Console.WriteLine($"Damper {damper} bump {1000*peak:F1} mm rebound {1000*extend:F1} mm residual {1000*settled:F2} mm impulse {diss:F0} Ns");
            Check(peak>.01f&&peak<.122f&&extend<-.005f&&settled<.0035f&&diss>300,"damped excursion "+damper);
        }
        foreach(var code in Tracks.Code){
            var road=Course(code);
            int outside=0,painted=0;
            for(int i=0;i<road.length;i++)for(int dir=-1;dir<=1;dir+=2){
                var row=road.nodes[i];
                var c=road.Ground(row.Point(dir*(row.width+.57f)),i);
                if(c.type==Surface.Pit)outside++;
                if(c.type==Surface.Kerb)painted++;
                Check((c.type==Surface.Kerb)==road.HasKerb(i,dir)&&c.Loose>=0&&c.Loose<=1.0001f&&float.IsFinite(c.h),"mapped "+code+" "+i);
            }
            Console.WriteLine($"{code} kerbs {painted} pit strips {outside}");
            Check(outside>30,"mapped pit "+code);
            if(code!="DY")Check(painted>25,"raised kerbs "+code);
            else{
                Check(painted==0,"continuous oval without raised kerbs");
                for(int i=0;i<road.length;i++){
                    var a=road.At(i);
                    Contact YellowSample(float d)=>road.Ground(a.Point(-a.width+d),i,halfWidth:.018f);
                    Check(YellowSample(.152f).paint>.995f&&YellowSample(-.142f).paint>.995f&&YellowSample(0).paint<.001f,"distinct yellow lines "+i);
                    var toe=YellowSample(-1.26f);
                    Check((toe.type==Surface.Escape||toe.type==Surface.Pit)&&toe.Loose<.002f&&toe.kerb==0,
                        "paved banking transition "+i);
                }
            }
        }
        file.Flush();Console.WriteLine(File.ReadAllText(".work/logs/Surfaces.csv"));
        Complete();
    }
}
