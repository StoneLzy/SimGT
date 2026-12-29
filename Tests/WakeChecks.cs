using SimGT;
using System;
using static System.MathF;

partial class Probe
{
    static void CheckWake()
    {
        int tests=0;
        void Check(bool ok,string why){tests++;if(!ok)throw new Exception("Wake "+why);}
        var road=Course("FJ");
        foreach(var m in Model.All){
            int id=Array.IndexOf(Model.All,m);
            var v=new Vehicle(road,Setup.Factory(id),new Assists());
            var leader=new Vehicle(road,Setup.Factory(5),new Assists());
            var specs=v.spec;
            float nose=.5f*(m.length+leader.spec.model.length);
            float At(float gap,float off=0,float speed=49){
                leader.Reset(110+gap,off,speed);
                return Wake.Coverage(v,leader,gap);
            }
            v.Reset(110,0,49);
            float close=At(nose);
            Check(close>.999f,"close");
            Check(At(nose,.4f)<close&&At(nose,.4f)>At(nose,.83f),"lateral");
            Check(At(11,-1)==At(11,1),"left and right");
            Check(At(60)==0&&At(9,3)==0&&At(8,0,0)==0&&At(-19)==0&&At(.01f)==0,"clear");
            Check(At(12,0,18)<At(12)&&At(12,0,18)>0,"partial wake");
            Check(Wake.Drag(0)==1&&Wake.Load(0)==1&&Wake.Centre(specs,0)==specs.aeroZ,"solo");
            Check(Wake.Drag(1)<Wake.Load(1)&&Wake.Load(1)<1&&Wake.Centre(specs,1)<=specs.aeroZ,"aero balance");
            float previous=0;
            for(int k=0;k<=600;k++){
                float distance=k*.1f;
                float coverage=At(distance);
                Check(coverage>=0&&coverage<=1&&Abs(coverage-previous)<.065f,"smooth pass");
                if(distance>nose+.11f)Check(coverage<=previous+.0001f,"distance decay");
                previous=coverage;
            }
        }
        foreach(bool ghost in new[]{false,true}){
            var test=new Session(road,Setup.Factory(5),new Assists(),Discipline.Sprint,Sky.Day,2,2,entries:2,noContact:ghost);
            var v=test.player.car;var l=test.field[1].car;
            v.Reset(road.length-5,0,47);l.Reset(8,0,47);
            test.StepOnce(default);
            Check(v.draft>.08f&&l.draft==0,"lap seam, one-way flow");
            float prior=v.draft;
            test.field[1].done=true;
            for(int f=0;f<36;f++)test.StepOnce(default);
            Check(v.draft<prior*.19f,"finish clears tow");
        }
        foreach(string file in new[]{"R34","R35","M4GT3","Mazda787B","Porsche963"}){
            int id=Array.FindIndex(Model.All,m=>m.file==file);
            Check(id>=0,file);
            var free=new Vehicle(road,Setup.Factory(id),new Assists());
            var tow=new Vehicle(road,Setup.Factory(id),new Assists());
            free.Reset(65,0,50);tow.Reset(65,0,50);
            var cmd=new Command{throttle=1};
            for(int i=0;i<720;i++){
                free.Tick(cmd);tow.draft=.72f;tow.Tick(cmd);
            }
            Console.WriteLine($"{file} 180 km/h 3s straight, clean {free.Kmh:F2}, tow {tow.Kmh:F2}, difference {(tow.Kmh-free.Kmh):+0.00;-0.00}");
            Check(tow.Kmh-free.Kmh>.05f&&tow.Kmh-free.Kmh<5.7f,"straight tow "+file);
        }
        Console.WriteLine("PASS "+tests+" wake checks");
    }
}
