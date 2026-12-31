using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Diagnostics;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    // Real 240 Hz race inputs, rendered by the shared mixer without a
    // Unity window or player profile. The listener is fixed to the car;
    // simplified spatial projection, not a recording of a Unity session.
    static void EngineStint(string[] args)
    {
        string car=args[1], output=args[2], code=args.Length>3?args[3]:"TC";
        int seconds=args.Length>4?int.Parse(args[4]):600;
        bool cockpit=args.Length>5&&args[5]=="cabin";
        Check(seconds>0&&seconds<=900,"stint duration");
        const int hz=48000,n=480;
        int id=Array.FindIndex(Model.All,m=>m.file==car);
        var road=Course(code);
        var setup=Setup.Factory(id);
        var race=new Session(road,setup,new Assists(),Discipline.Sprint,Sky.Day,99,3,demo:true);
        var player=race.player.car;
        var bank=new EngineOrders(File.ReadAllBytes("Assets/Resources/Audio/Orders.bytes"),
            File.ReadAllBytes("Assets/Resources/Audio/Trackside.bytes"));
        var dsp=new MotorDSP{car=id,Orders=bank,level=.7f,tyreMix=.9f,roadMix=.8f,trafficMix=.8f,
            cockpit=cockpit?1:0,micAxis=cockpit?0:-.95f,turbo=setup.TurboFitted,
            turboStage=setup.turbo,redline=player.spec.limit,exhaust=setup.exhaust,intake=setup.intake,musicMix=0,cueLevel=0};
        var pcm=new float[2*n];
        using var file=File.Create(output);
        using var log=new StreamWriter(output+".csv");
        log.WriteLine("second,laps,rpm,speed_kmh,gear,throttle,peak,mix_msec,max_block_us,gc_bytes");
        long mixing=0,worst=0,allocations=0,window=0,windowWorst=0,windowAlloc=0;
        float peak=0,windowPeak=0;
        int oldGear=player.gear,shifts=0;
        for(int block=0;block<seconds*100;block++){
            // 100 Hz sample blocks while driving at exactly 240 Hz. The
            // fractional physics step carry is never fed back by audio.
            int steps=(block+1)*240/100-block*240/100;
            for(int t=0;t<steps;t++)race.StepOnce(default);
            dsp.rpm=player.rpm;dsp.throttle=player.throttle;dsp.speed=player.Speed;dsp.boost=player.boost;
            dsp.Tyres(ContactSound.Capture(player));
            if(player.gear!=oldGear){dsp.shiftId++;shifts++;oldGear=player.gear;}
            dsp.room.Locate(road.Space(player.s,player.position),default,0,player.Right);
            for(int i=1;i<race.field.Length;i++){
                var v=race.field[i].car;var voice=dsp.voices[i-1];var gap=v.position-player.position;
                float distance=Max(.1f,gap.Length);var axis=gap/distance;
                voice.entrant=i;voice.car=v.spec.setup.car;voice.rpm=v.rpm;voice.speed=v.Speed;voice.load=v.throttle;
                voice.boost=v.boost;voice.turbo=v.spec.setup.TurboFitted;voice.turboStage=v.spec.setup.turbo;
                voice.redline=v.spec.limit;voice.distance=distance;voice.pan=axis.Dot(player.Right);
                voice.rear=Max(0,-axis.Dot(player.Forward));voice.micAxis=-axis.Dot(v.Forward);
                voice.doppler=Clamp((343+player.velocity.Dot(axis))/Max(166,343+v.velocity.Dot(axis)),.68f,1.48f);
                voice.skid=v.skid;voice.gain=Smooth((145-distance)/80)/(1+.068f*Max(0,distance-3.75f));
            }
            long before=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();
            dsp.Process(pcm,2,hz);
            long elapsed=Stopwatch.GetTimestamp()-start;long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            if(block>=100){mixing+=elapsed;worst=Math.Max(worst,elapsed);allocations+=bytes;}
            window+=elapsed;windowWorst=Math.Max(windowWorst,elapsed);windowAlloc+=bytes;
            foreach(float v in pcm){
                if(!float.IsFinite(v))throw new InvalidOperationException("nonfinite PCM");
                windowPeak=Max(windowPeak,Abs(v));peak=Max(peak,Abs(v));
            }
            file.Write(MemoryMarshal.AsBytes(pcm.AsSpan()));
            if(block%100==99){
                log.WriteLine(FormattableString.Invariant($"{(block+1)/100},{race.player.completed},{player.rpm:F2},{player.Kmh:F3},{player.gear},{player.throttle:F4},{windowPeak:F6},{1000.0*window/Stopwatch.Frequency:F3},{1000000.0*windowWorst/Stopwatch.Frequency:F3},{windowAlloc}"));
                window=windowWorst=windowAlloc=0;windowPeak=0;
            }
        }
        double cpu=(double)mixing/Stopwatch.Frequency/Math.Max(1,seconds-1);
        Console.WriteLine(FormattableString.Invariant($"{car} {code} {seconds}s physics {race.ticks} ticks laps {race.player.completed} shifts {shifts} peak {peak:F5} GC {allocations} bytes render {cpu:P2} of one core worst {1000000.0*worst/Stopwatch.Frequency:F1} us"));
        Check(race.ticks==seconds*240&&race.player.completed>0&&shifts>0&&peak<.96f&&peak>.01f&&allocations==0,"long race and mixer health");
        Complete();
    }
}
