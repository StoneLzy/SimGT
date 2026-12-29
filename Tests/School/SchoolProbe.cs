using System;
using System.IO;
using System.Linq;
using System.Globalization;
using SimGT;
using static SimGT.DrivingSchool;
using static System.MathF;
using static SimGT.SMath;

static partial class SchoolProbe
{
    static readonly Road[] roads=new Road[Tracks.Count];
    static readonly byte[] proLines=File.ReadAllBytes("Assets/Resources/School/ProLines.bytes");
    static bool legacy;
    static Road Course(int id)
    {
        string code=Tracks.Code[id],path="Assets/Resources/Courses/"+code;
        if(roads[id]!=null)return roads[id];
        var road=new Road(File.ReadAllBytes(path+".bytes"),code,
            File.ReadAllBytes(path+"Drain.bytes"),File.ReadAllBytes(path+"Space.bytes"));
        if(!legacy)Must(road.LoadProLine(proLines),code+" instructor path");
        return roads[id]=road;
    }
    static void Must(bool value,string issue)
    {
        if(!value)throw new Exception(issue);
    }
    static byte[] Bake(int id)
    {
        var road=Course(id);
        using var io=new MemoryStream();
        using var words=new BinaryWriter(io);
        words.Write(Road.GhostFormat);words.Write(id);words.Write(road.length);
        for(int k=0;k<3;k++){
            var samples=new GhostPoint[1+(road.length+1)/2];
            int next=0;
            float previous=road.TrialEntry-1,origin=0,max=0,min=999;
            GhostPoint old=default;
            string problem=null;
            void Observe(Session s){
                var e=s.player;var v=e.car;
                // The two nearest 2 m records can bracket a pedal switch.
                // Check the actual contact inputs on every 240 Hz tick.
                if(!legacy&&k==2&&Min(v.throttle,v.brake)>.012f)problem="pedal overlap";
                float station=v.s;
                if(e.started&&origin==0)origin=e.lapStart;
                var p=new GhostPoint(v.Speed,v.d,v.throttle,v.brake,v.gear,s.time);
                while(next<samples.Length&&station>=Math.Min(road.length,2*next)){
                    int target=Math.Min(road.length,2*next);
                    float t=Inverse(previous,station,target);
                    var raw=GhostPoint.Mix(old,p,t);
                    float seconds=next==0?0:(e.completed!=0?e.last:raw.elapsed-origin);
                    samples[next++]=new GhostPoint(raw.speed,raw.line,raw.gas,raw.brake,raw.gear,seconds);
                }
                if(!e.started&&(e.lapTime!=0||e.completed!=0||e.sector!=0||station>=0))problem="premature clock";
                if(e.started&&station<=previous)problem=$"non-monotone {previous:F3} -> {station:F3}";
                max=Max(max,v.Kmh);min=Min(min,v.Kmh);
                old=p;previous=station;
            }
            var race=Reference(road,Setup.Factory(ReferenceCar),Sky.Day,DayPart.Noon,-1,k,Observe);
            Must(race!=null&&next==samples.Length&&problem==null,$"{road.code} {k} invalid at {previous} {problem}");
            Must(origin>0&&origin<road.ApproachLimit&&race.player.previous==Invalid.None,"dirty approach or lap");
            Must(Abs(samples[0].elapsed)<.00001f&&samples[0].speed>0&&samples[samples.Length-1].elapsed==race.player.last,"untimed prelude");
            foreach(var p in samples){
                words.Write((ushort)Round(p.speed*128));
                words.Write((short)Round(p.line*1024));
                words.Write((byte)Round(Sat(p.gas)*255));
                words.Write((byte)Round(Sat(p.brake)*255));
                words.Write((byte)p.gear);words.Write(p.elapsed);
            }
            var driver=race.player;
            Console.WriteLine($"{road.code} {k} {driver.last:F3} {driver.split1:F3} {driver.split2:F3} {driver.lastSplit:F3} {min:F1}..{max:F1} km/h");
        }
        var bytes=io.ToArray();
        Must(road.LoadGhostPace(bytes),$"{road.code} failed integrity or order");
        return bytes;
    }
    static void Atlas(bool save)
    {
        string directory=legacy?".work/SCHOOL/legacy":".work/SCHOOL/rebuilt";
        if(save)Directory.CreateDirectory(directory);
        int bytes=0;
        for(int i=0;i<Tracks.Count;i++){
            var road=Course(i);string code=road.code;
            var data=Bake(i);
            bytes+=data.Length;
            if(save)File.WriteAllBytes(directory+"/"+code+".bytes",data);
            else{
                var supplied=File.ReadAllBytes("Assets/Resources/School/"+code+".bytes");
                Must(data.SequenceEqual(supplied),code+" stale lap data (regenerate with Tests/School/run atlas)");
            }
            Must(!road.GhostPace(float.NaN,1,out _)&&!road.GhostPace(0,3,out _),"invalid sample");
            for(int k=0;k<3;k++){
                float duration=road.GhostTime(k);
                Must(duration>0&&(k==0||road.GhostTime(k-1)>duration),code+" level ordering");
                Must(road.GhostPace(0,k,out var first)&&first.elapsed==0&&road.GhostPace(road.length,k,out var rest)&&rest.elapsed==0,"wrap");
                Must(road.GhostPace(-1,k,out var last)&&last.elapsed>duration-.5f&&last.elapsed<duration,"last metre");
                float previous=-1;
                for(int s=0;s<road.length;s++){
                    Must(road.GhostPace(s,k,out var p)&&p.elapsed>previous&&p.gear>0&&p.speed>0&&p.gas>=0&&p.gas<=1&&p.brake>=0&&p.brake<=1,"sample "+code);
                    previous=p.elapsed;
                }
            }
            data[4]^=1;
            Must(!road.LoadGhostPace(data)&&road.GhostTime(2)>0,"wrong venue and preserve valid data");
            if(!legacy){
                var expected=road.ProLine;
                Must(!road.LoadProLine(null)&&!road.LoadProLine(new byte[9])&&
                    road.ProLine==expected&&expected.Length==road.length,"reject malformed paths");
                for(int metre=0;metre<road.length;metre++){
                    Must(Abs(expected[metre])<road.nodes[metre].width,"path outside "+code);
                }
            }
        }
        Console.WriteLine($"Verified {Tracks.Count*3} physical references ({bytes} bytes).");
    }
    public static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        switch(args.Length==0?"verify":args[0]){
            case "verify":Academy();Atlas(false);Rolling(false);break;
            case "academy":Academy();break;
            case "catalogue":Catalogue(args.Length>1?args[1]:".work/SCHOOL/Catalogue.csv");break;
            case "digital":Digital(args.Length>1?args[1]:"");break;
            case "pulses":Pulses(args.Length>1?args[1]:"");break;
            case "parity":PedalParity();break;
            case "atlas":Atlas(true);break;
            case "legacy":legacy=true;Atlas(true);break;
            case "matrix":Rolling(true);FinishMatrix();break;
            case "fleet":Fleet();break;
            case "survey":Fleet(true);break;
            case "model":Fleet(true,int.Parse(args[1],CultureInfo.InvariantCulture));break;
            case "modified":Modified();break;
            case "drift":DriftEntries();break;
            case "evolving":Evolving();break;
            case "invites":Invitations(args.Length>1?args[1]:"",args.Length>2?int.Parse(args[2]):-1);break;
            case "search":Search();break;
            default:throw new ArgumentException("verify, academy, catalogue [path], parity, digital [lesson], pulses [lesson], atlas, legacy, matrix, fleet, survey, model <index>, modified, drift, evolving, invites [race|all] [cup ID], search");
        }
    }
}
