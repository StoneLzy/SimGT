using System;
using System.IO;
using System.Globalization;
using System.Linq;
using SimGT;
using static SimGT.SMath;
using static System.MathF;

static partial class Racers
{
    static StreamWriter table,detail;
    static int failures;
    static readonly byte[] instructor=File.ReadAllBytes("Assets/Resources/School/ProLines.bytes");
    static Road Load(int venue)
    {
        string code=Tracks.Code[venue],path="Assets/Resources/Courses/"+code;
        var road=new Road(File.ReadAllBytes(path+".bytes"),code,File.ReadAllBytes(path+"Drain.bytes"),File.ReadAllBytes(path+"Space.bytes"));
        if(!road.LoadProLine(instructor)||!road.LoadGhostPace(File.ReadAllBytes("Assets/Resources/School/"+code+".bytes")))
            throw new InvalidDataException(code);
        return road;
    }
    struct Sector
    {
        public bool straight;
        public int phase,side;
    }
    // Geometry, not a driver's target speed, defines the observation windows.
    static Sector[] Inspect(Road r)
    {
        var result=new Sector[r.length];
        for(int s=0;s<r.length;s++){
            ref var p=ref result[s];
            p.straight=true;
            for(int i=-8;i<=40;i+=8)
                if(Abs(r.nodes[r.Index(s+i)].k)>.00145f)p.straight=false;
            float k=r.nodes[s].k,peak=Abs(k),direction=k;int offset=0;
            for(int i=-72;i<=72;i+=4){
                float q=r.nodes[r.Index(s+i)].k;
                if(Abs(q)>peak){peak=Abs(q);offset=i;direction=q;}
            }
            if(peak<.005f)continue;
            if(Abs(k)>.78f*peak){p.phase=2;p.side=Sign(k);}
            else if(Abs(k)<.44f*peak&&Abs(offset)>22){p.phase=offset>0?1:3;p.side=-Sign(direction);}
        }
        return result;
    }
    static bool Unobstructed(Entrant e,Entrant[] field)
    {
        var v=e.car;var r=v.road;
        float speed=v.GroundSpeed;
        if(v.outside!=0||v.airborne>0||Abs(v.vr)>.039f*speed||Abs(v.lateralG)>.22f||e.service!=Service.None)return false;
        foreach(var other in field){
            if(other==e||other.done||other.Guided)continue;
            float gap=r.Signed(other.car.s-v.s);
            if(gap> -8&&gap<Max(36,speed*1.05f))return false;
        }
        // Independent stopping-distance margin to the next geometric bend.
        // No throttle, brake, target speed or pass-state input is consulted.
        float grip=Max(.35f,Min(1.32f,v.Grip))*G;
        for(int j=10;j<=360;j+=10){
            ref var q=ref r.nodes[r.Index((int)v.s+j)];
            float k=Max(.0001f,Max(Abs(q.k),Abs(q.lineK)));
            float cap2=.685f*grip/k;
            float margin=2*Max(1.8f,.547f*grip+G*q.grade)*Max(0,j-speed*.57f);
            if(Sq(speed+1.5f)>cap2+margin)return false;
        }
        return true;
    }
    // The broad straight mask above deliberately includes the first part
    // of a novice's wet braking zone. Also report a conservative subset
    // using current grip, a reaction margin and no aerodynamic credit.
    static bool Cruise(Vehicle v){
        var r=v.road;
        float grip=G*Pace.Estimate(v);
        float speed=v.GroundSpeed;
        float test=Sq(speed+1.55f);
        for(int j=8;j<=552;j+=8){
            ref var q=ref r.nodes[r.Index((int)v.s+j)];
            float k=Max(.0001f,Max(Abs(q.k),Abs(q.lineK)));
            float margin=2*Max(1.57f,.403f*grip+G*q.grade)*Max(0,j-speed*.714f-3);
            if(test>.512f*grip/k+margin)return false;
        }
        return true;
    }
    sealed class Meter
    {
        public int samples,straight,pedal,power,free,freePedal,freePower,corner,wide,passed,exceeded;
        public int cruise,cruisePedal,cruisePower;
        int shifts,traction,otherCut;
        public int rubs;
        public float impact;
        public float off,loss,peakUse,meanUse,top,fastest;
        public readonly int[] n=new int[4];
        public readonly float[] sum=new float[4];
        int[] prior=new int[8];
        public void Tick(Entrant e,Entrant[] field,Sector[] sectors,float time)
        {
            if(e.done||e.Guided)return;
            var v=e.car;var r=v.road;
            if(v.s<(field.Length==1?0:r.GridLine+91))return;
            int s=r.Index((int)v.s);
            ref var p=ref sectors[s];
            float width=Max(1,v.current.width-.5f*v.spec.fit.width);
            float use=Abs(v.d)/width;
            samples++;meanUse+=use;peakUse=Max(peakUse,use);
            top=Max(v.Kmh,top);off=Max(off,v.offTime);
            if(v.outside==4&&v.airborne==0)exceeded++;
            if(p.phase>0){
                n[p.phase]++;sum[p.phase]+=v.d*p.side/width;
                corner++;loss+=Abs(v.d-r.ProLine[s]);
                if(use>.68f)wide++;
            }
            bool open=false;
            if(p.straight&&v.GroundSpeed>15){
                straight++;
                if(v.requestedThrottle>=.999f)pedal++;
                if(v.throttle>=.999f)power++;
                open=Unobstructed(e,field);
                if(open){
                    free++;fastest=Max(fastest,v.Kmh);
                    if(v.requestedThrottle>=.999f)freePedal++;
                    if(v.throttle>=.999f)freePower++;
                    if(Cruise(v)){
                        cruise++;
                        if(v.requestedThrottle>=.999f)cruisePedal++;
                        if(v.throttle>=.999f)cruisePower++;
                        else if(v.requestedThrottle>=.999f){
                            // Separate a lift by the driver from commanded
                            // torque cuts by the driveline. Keep all samples
                            // in the reference measurement above.
                            if(v.shift>0||v.clutch<.847f)shifts++;
                            else if(v.tcActive)traction++;
                            else otherCut++;
                        }
                    }
                }
            }
            foreach(var o in field){
                if(e==o||o.done||o.Guided||e.cooldown>0||o.cooldown>0)continue;
                float gap=v.s-o.car.s;
                if(Abs(gap)<5.8f)continue;
                if(prior[o.id]<0&&gap>0)passed++;
                prior[o.id]=Sign(gap);
            }
            if(detail!=null)detail.WriteLine($"{time:F3},{e.id},{v.s:F2},{v.d:F3},{v.current.line:F3},{r.ProLine[s]:F3},{v.current.width:F2},{v.Kmh:F1},{e.ai.desired*3.6f:F1},{v.requestedThrottle:F4},{v.throttle:F4},{v.brake:F4},{v.lateralG:F3},{v.vr:F3},{v.rain:F3},{e.ai.lane:F3},{e.ai.Intent},{e.ai.Gap:F1},{p.straight},{open},{e.ai.Attempts},{e.ai.Passing},{v.outside}");
        }
        public void Finish(Entrant e,int level,Sky sky,bool pack,float clock,int rank,int seed)
        {
            var v=e.car;var ai=e.ai;
            if(!(clock>0&&float.IsFinite(clock)&&samples>0))failures++;
            table.WriteLine($"{v.road.code},{level},{sky},{(pack?8:1)},{seed},{e.id},{v.spec.model.file},{clock:F3},{rank},{samples},{straight},{pedal},{power},{free},{freePedal},{freePower},{top:F2},{fastest:F2},{meanUse:F3},{peakUse:F3},{corner},{wide},{loss:F3},{n[1]},{sum[1]:F3},{n[2]},{sum[2]:F3},{n[3]},{sum[3]:F3},{passed},{ai.Attempts},{ai.Yields},{ai.Covers},{e.contacts},{v.wallHits},{e.resets},{off:F3},{exceeded},{cruise},{cruisePedal},{cruisePower},{rubs},{impact:F3},{shifts},{traction},{otherCut}");
        }
    }
    static Setup WeatherCar(int model,Sky sky)
    {
        Setup a=Setup.Factory(model);
        a.tyre=Weather.GridTyre(sky,a.tyre);return a;
    }
    static void Solo(Road road,Sector[] sectors,int model,int level,Sky sky,int seed)
    {
        const int identity=7;
        var setup=WeatherCar(model,sky);
        var start=road.At(road.TrialEntry);
        var staging=new Session(road,setup,new Assists{stability=3,tc=3},Discipline.TimeTrial,sky,1,level);
        var v=staging.player.car;
        v.Reset(road.TrialEntry,start.line*.77f,road.TrialSpeed(v,sky));
        var e=new Entrant(identity,"Solo",v,Session.Ability(level,identity));
#if RACE_GRADE
        e.ai.Weekend(identity,seed,road.length,level);
#else
        e.ai.Weekend(identity,seed,road.length);
#endif
        var field=new[]{e};var m=new Meter();
        float t=0,origin=0;
        Command cmd=default;
        for(int i=0;i<240*520;i++){
            staging.ticks=i+1;staging.time=(i+1)*Step;
            v.paths?.Update(staging);v.Wetness(sky,staging.time);
            if(i%960==0)e.ai.pace.Build(v,e.ai.skill);
            if(i%4==0)cmd=e.ai.Race(Step*4,e,field);
            float prev=v.s;v.Tick(cmd);t=(i+1)*Step;
            if(prev<0&&v.s>=0){origin=t-Step*Sat(v.s/(v.s-prev));e.started=true;}
            if(i%24==0)m.Tick(e,field,sectors,t);
            if(v.s>=road.length){
                float finish=t-Step*Sat((v.s-road.length)/(v.s-prev));
                m.Finish(e,level,sky,false,finish-origin,1,seed);
                return;
            }
        }
        m.Finish(e,level,sky,false,-1,0,seed);
    }
    static void Pack(Road road,Sector[] sectors,int model,int level,Sky sky,int seed)
    {
        var sprint=new Session(road,WeatherCar(model,sky),new Assists(),Discipline.Sprint,sky,1,level,
            entries:8,directing:true);
        sprint.BriefDrivers(seed);
        for(int i=0;i<180;i++)sprint.Stage(1,1f/60);
        var m=Enumerable.Range(0,8).Select(i=>new Meter()).ToArray();
        var last=new float[64];Array.Fill(last,-1);
        sprint.impactObserver=(a,b,closing)=>{
            int pair=a.id*8+b.id;
            if(sprint.time-last[pair]>.5f){
                m[a.id].rubs++;
                if(detail!=null)Console.WriteLine($"touch {road.code} {level} {sky} {sprint.time:F3}s {a.id}/{b.id} {closing:F3}m/s");
            }
            m[a.id].impact=Max(m[a.id].impact,closing);
            last[pair]=sprint.time;
        };
        while(!sprint.Classified&&sprint.time<510){
            if(sprint.Ended)sprint.Classify(1);else sprint.StepOnce(default);
            if(sprint.ticks%24==0)foreach(var e in sprint.field)m[e.id].Tick(e,sprint.field,sectors,sprint.time);
        }
        foreach(var e in sprint.field)m[e.id].Finish(e,level,sky,true,e.done?e.finish:-1,e.rank,seed);
    }
    public static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        string arg(int i,string fallback)=>args.Length>i?args[i]:fallback;
        string mode=arg(1,"both"),tracks=arg(2,"*"),levels=arg(3,"01234"),weather=arg(4,"both");
#if BRAKE_PREVIEW
        if(mode=="braking"){BrakeChecks();return;}
#endif
#if RACE_INTERACTIONS
        if(mode=="commands"){Commands();return;}
#endif
        if(mode!="both"&&mode!="solo"&&mode!="pack")throw new ArgumentException("expected solo, pack, both or commands");
        if(weather!="both"&&weather!="Day"&&weather!="Storm")throw new ArgumentException("expected Day, Storm or both");
        if(tracks!="*"&&tracks.Split(',').Any(c=>!Tracks.Code.Contains(c)))throw new ArgumentException("unknown venue");
        if(levels.Length==0||levels.Any(c=>c<'0'||c>'4'))throw new ArgumentException("expected difficulty digits 0..4");
        int car=int.Parse(arg(5,"2"));
        if(arg(6,"")=="detail"){
            detail=new StreamWriter(Path.ChangeExtension(args[0],"frames.csv")){AutoFlush=false};
            detail.WriteLine("time,id,s,d,line,pro,width,kmh,desired,pedal,throttle,brake,lat,side,wet,lane,intent,gap,straight,open,attempts,passing,outside");
        }
        table=new StreamWriter(args[0]){AutoFlush=true};
        table.WriteLine("track,difficulty,sky,field,seed,id,model,time,rank,n,straight,pedal,power,free,freePedal,freePower,top,fastest,travel,peak,bends,wide,error,inN,inSum,apexN,apexSum,outN,outSum,passes,attempts,yields,covers,contacts,walls,resets,off,limits,cruise,cruisePedal,cruisePower,rubs,impact,cruiseShift,cruiseTC,cruiseOther");
        foreach(string type in new[]{"solo","pack"}){
            if(mode!="both"&&mode!=type)continue;
            for(int i=0;i<Tracks.Count;i++){
                if(tracks!="*"&&!tracks.Split(',').Contains(Tracks.Code[i]))continue;
                var road=Load(i);var sectors=Inspect(road);
                foreach(char d in levels)
                foreach(var sky in new[]{Sky.Day,Sky.Storm}){
                    if(weather!="both"&&weather!=sky.ToString())continue;
                    int level=d-'0';
                    int seed=1730+17*i+(int)sky;
                    if(type=="solo")Solo(road,sectors,car,level,sky,seed);
                    else Pack(road,sectors,car,level,sky,seed);
                }
                Console.WriteLine($"{type} {road.code} {levels} {weather}   {failures} DNF");
            }
        }
        table.Dispose();detail?.Dispose();
        if(failures>0)throw new InvalidDataException(failures+" unclassified drivers");
    }
}
