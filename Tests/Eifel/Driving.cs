using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SimGT;
using static SimGT.SMath;
using static System.MathF;

// Independent 240 Hz driver check, compatible with the solo identity and
// weekend seeds in Tests/Racers. Never moves a car to keep it on the road.
static class Eifel
{
    static readonly object gate=new object();
    static StreamWriter runs,events;
    static int failures,completed;
    const int SoloId=7;
    static Road Load(string code){
        string root="Assets/Resources/",path=root+"Courses/"+code;
        byte[] Read(string part)=>File.ReadAllBytes(part+".bytes");
        var road=new Road(Read(path),code,Read(path+"Drain"),Read(path+"Space"));
        if(!road.LoadProLine(Read(root+"School/ProLines"))||!road.LoadGhostPace(Read(root+"School/"+code)))
            throw new InvalidDataException("Missing reference for "+code);
        return road;
    }
    sealed class Meter
    {
        readonly Entrant e;
        readonly string tag;
        int off,widest,steps,longest,entry,hit,reset,contact;
        float top,stall,stuck;
        bool done;
        public Meter(Entrant e,string group,string mode){
            this.e=e;var m=e.car.spec.model;
            tag=$"{group},{e.id},{m.file},{(m.Electric?"EV":m.eCVT?"CVT":mode)}";
        }
        public void Frame(float now){
            if(done)return;
            var v=e.car;
            void Note(string kind){
                lock(gate)events.WriteLine($"{tag},{kind},{now:F3},{v.s:F2},{v.d:F3},{v.current.width:F3},{v.Kmh:F1},{v.impact:F3},{v.gear},{v.rpm:F0},{v.throttle:F3},{v.brake:F3}");
            }
            if(!float.IsFinite(v.s+v.d+v.Kmh+v.rpm))throw new InvalidDataException("Nonfinite "+tag);
            if(v.wallHits>hit)Note("wall");
            if(e.contacts>contact)Note("contact");
            if(e.resets>reset)Note("reset");
            hit=v.wallHits;contact=e.contacts;reset=e.resets;
            if(v.outside==4&&v.airborne==0&&!e.Guided){
                if(steps++==0){entry++;Note("off");}
                off++;longest=Math.Max(longest,steps);
            }else if(steps>0){steps=0;Note("back");}
            widest=Math.Max(widest,v.outside);top=Max(top,v.Kmh);
            stall=!e.Guided&&(v.GroundSpeed<1.25f||Abs(v.d)>v.current.width+2)?stall+Step:0;
            stuck=Max(stuck,stall);
            done=e.done;
        }
        public bool Stalled=>stall>3.9f;
        public void Report(bool finish,float time){
            var v=e.car;
            bool ok=finish&&entry==0&&hit==0&&reset==0&&stuck<=3.9f&&time>0&&
                (!v.spec.model.Direct||v.shifts==0);
            lock(gate){
                runs.WriteLine($"{tag},{finish},{time:F3},{top:F1},{v.shifts},{entry},{widest},{off*Step:F4},{longest*Step:F4},{hit},{contact},{reset},{stuck:F3},{e.ai.Attempts},{e.ai.Covers},{ok}");
                if(!ok)failures++;
                if(finish)completed++;
            }
        }
    }
    // The racing AI normally uses automatic shifting. For MT, retain its
    // steering and pedals but send discrete up/down pulses to Vehicle.
    static void Paddles(Vehicle v,ref Command c,int tick,ref int ready){
        c.up=c.down=false;
        if(tick%4!=0||tick<ready||v.shift>0||v.gear<1)return;
        var s=v.spec;
        float w=Abs(v.vf)/s.model.radius*Rpm;
        c.up=c.brake<.04f&&c.throttle>.1f&&v.gear<s.model.Gears&&
            Min(w*s.ratios[v.gear]*1.04f,v.rpm)>Min(s.peak*1.085f,s.limit*.959f);
        c.down=!c.up&&v.gear>1&&w*s.ratios[v.gear-1]<s.peak*(c.brake>.1f?.847f:.71f);
        if(c.up||c.down)ready=tick+(int)((s.shiftTime+.194f)/Step);
    }
    static void Run(string code,int car,Sky sky,int level,int serial,int laps,bool manual,bool pack){
        var road=Load(code);
        int seed=serial+17*Array.IndexOf(Tracks.Code,code)+(int)sky;
        string group=$"{code},{sky},{level},{seed},{car},{(pack?8:1)},{laps}";
        var t=Setup.Factory(car);t.tyre=Weather.GridTyre(sky,t.tyre);
        int limit=240*Tracks.LapWindow(road.length)*laps;
        if(pack){
            var r=new Session(road,t,new Assists(),Discipline.Sprint,sky,laps,level,entries:8,directing:true);
            r.BriefDrivers(seed);
            for(int k=0;k<180;k++)r.Stage(1,1f/60);
            var meters=r.field.Select(e=>new Meter(e,group,"AT")).ToArray();
            while(!r.Classified&&r.ticks<limit){
                float prev=r.time;
                if(r.Ended)r.Classify(1);else r.StepOnce(default);
                if(!(r.time>prev))throw new InvalidDataException("Clock stalled "+group);
                foreach(var m in meters)m.Frame(r.time);
            }
            if(laps>1&&r.time<1200)throw new InvalidDataException("20-minute boundary not reached");
            foreach(var e in r.field)meters[e.id].Report(e.done&&e.completed==laps,e.finish);
            return;
        }
        var aids=new Assists{stability=3,tc=3,automatic=!manual};
        var stage=new Session(road,t,aids,Discipline.TimeTrial,sky,1,level);
        var v=stage.player.car;
        v.Reset(road.TrialEntry,road.At(road.TrialEntry).line*.77f,road.TrialSpeed(v,sky));
        var who=new Entrant(SoloId,"Solo",v,Session.Ability(level,SoloId));
        who.ai.Weekend(SoloId,seed,road.length,level);
        var field=new[]{who};var meter=new Meter(who,group,manual?"MT":"AT");
        Command cmd=default;
        float origin=0;int ready=0;
        for(int i=0;i<limit;i++){
            stage.ticks=i+1;stage.time=(i+1)*Step;
            v.paths?.Update(stage);v.Wetness(sky,stage.time);
            if(i%960==0)who.ai.pace.Build(v,who.ai.skill);
            if(i%4==0)cmd=who.ai.Race(Step*4,who,field);
            if(manual)Paddles(v,ref cmd,i,ref ready);
            float prev=v.s;v.Tick(cmd);
            if(!who.started&&prev<0&&v.s>=0){origin=stage.time-Step*Sat(v.s/(v.s-prev));who.started=true;}
            meter.Frame(stage.time);
            if(meter.Stalled)break;
            if(v.s>=road.length){
                float finish=stage.time-Step*Sat((v.s-road.length)/(v.s-prev));
                meter.Report(who.started,finish-origin);return;
            }
        }
        meter.Report(false,stage.time-origin);
    }
    static int Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        string suite=args[1];
        if(!new[]{"smoke","fleet","pack","traffic","long","all"}.Contains(suite))
            throw new ArgumentException("smoke, fleet, pack, traffic, long or all");
        string path=Path.Combine(args[0],suite);
        using var rows=runs=new StreamWriter(path+".csv"){AutoFlush=true};
        using var notes=events=new StreamWriter(path+"-events.csv"){AutoFlush=true};
        const string head="course,sky,level,seed,base,entries,laps,id,car,mode,";
        runs.WriteLine(head+"finished,time_s,max_kmh,shifts,off,max_wheels_off,off_s,longest_off_s,walls,contacts,resets,stuck_s,attempts,covers,pass");
        events.WriteLine(head+"event,clock_s,s,d,halfwidth,kmh,impact_mps,gear,rpm,pedal,brake");
        var tasks=new List<Action>();
        foreach(string kind in suite=="all"?new[]{"fleet","pack","traffic","long"}:new[]{suite}){
            bool group=kind=="pack"||kind=="traffic"||kind=="long";
            var roads=kind=="long"?new[]{"NE"}:kind=="traffic"?new[]{"NN","NE"}:new[]{"NG","NN","NE"};
            var models=kind=="fleet"?Enumerable.Range(0,Model.All.Length):kind=="long"?new[]{65}:
                kind=="traffic"?new[]{2,3}:kind=="pack"?new[]{3,61,65}:new[]{2,3,60,61,62,63,64,65,66};
            foreach(var c in roads)
            foreach(int model in models)
            foreach(var w in new[]{Sky.Day,Sky.Storm})
            foreach(int grade in kind=="traffic"?new[]{2,4}:new[]{4})
            foreach(bool mt in new[]{false,true}){
                if(mt&&(group||Model.All[model].Direct))continue;
                tasks.Add(()=>Run(c,model,w,grade,kind=="traffic"?4413:1730,kind=="long"?2:1,mt,group));
            }
        }
        Parallel.ForEach(tasks,new ParallelOptions{MaxDegreeOfParallelism=int.Parse(args[2])},job=>job());
        Console.WriteLine($"{suite} finished={completed} failures={failures}  {path}.csv");
        return failures==0?0:1;
    }
}
