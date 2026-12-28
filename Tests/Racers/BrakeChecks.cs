#if BRAKE_PREVIEW
using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using SimGT;
using static System.MathF;
using static SimGT.SMath;

static partial class Racers
{
    const int Turn=2040;
    static void Must(bool test,string why){
        if(!test)throw new InvalidOperationException(why);
    }

    // Straight physical test track with a virtual turn at a fixed point.
    // Curvature is provided to the advisory only. This isolates the
    // stopping-distance comparison from line choice and steering input.
    static Road Bench(float grade=0,float bank=0,float turn=.0191f){
        const int length=4096;
        using var bytes=new MemoryStream();
        using(var writer=new BinaryWriter(bytes,Encoding.UTF8,true)){
            writer.Write(0x32544753);
            foreach(var n in new[]{length,1,length-226,103,0,length/3,2*length/3})writer.Write(n);
            for(int i=0;i<length;i++){
                writer.Write(0f);writer.Write((float)i);writer.Write(i*grade);
                writer.Write(0f);writer.Write(1f);writer.Write(0f);
                writer.Write(9f);writer.Write(bank);writer.Write(grade);
                writer.Write(148f);writer.Write(148f);
                writer.Write(0f);writer.Write(0f);writer.Write(0f);
                writer.Write(i>=Turn&&i<Turn+130?turn:0);
            }
        }
        return new Road(bytes.ToArray(),"LAB");
    }

    static float Measure(float grade,Tyre tyre,Sky sky,float heat=32,float worn=0,
        float speedKmh=200,float cold=0,int model=2,float bank=0){
        var road=Bench(grade,bank);
        var setup=Setup.Factory(model);setup.tyre=(int)tyre;
        var race=new Session(road,setup,new Assists(),Discipline.TimeTrial,sky,1,2);
        var v=race.player.car;
        v.Fit(tyre);
        foreach(var w in v.wheels){
            w.wear=worn;w.brakeHeat=heat;w.temperature=w.core=Compound.All[(int)tyre].ideal-cold;
            w.livePressure=w.PressureAt(w.temperature);
        }
        var preview=new BrakePreview(race);
        float speed=speedKmh/3.6f;
        float point=Turn-Max(340,Sq(speed)/3.65f);
        for(int i=0;i<520;i++){
            race.ticks+=24;race.time=race.ticks*Step;
            v.Wetness(sky,race.time);v.Reset(point,0,speed);
            preview.Update();
            if(preview.Start<point+.1f*speed)break;
            point+=speed*.1f;
        }
        Must(float.IsFinite(preview.Start),"no predicted brake point");
        float predicted=Turn-preview.Start;
        float launch=preview.Start;
        float target=preview.Target;
        v.Reset(launch,0,speed);
        for(int i=0;i<240*50&&v.Speed>target;i++)
            v.Tick(new Command{brake=1,analog=true,autoDriver=true});
        float actual=v.s-launch;
        Console.WriteLine($"{v.spec.model.file} {(int)speedKmh} {tyre} {sky} grade {grade:F2} bank {bank:F2} disc {heat:F0} wear {worn:F2} cold {cold:F0} target {target*3.6f:F1} predicted {predicted:F1} measured {actual:F1} reserve {predicted-actual:F1}m");
        Must(float.IsFinite(actual)&&v.Speed<=target,"vehicle cannot reach entry target");
        Must(predicted>=actual&&predicted<actual*1.26f+3,"brake cue leaves a usable reaction window");
        return predicted;
    }

    static void Circuits()
    {
        int total=0;
        for(int venue=0;venue<Tracks.Count;venue++){
            var road=Load(venue);
            foreach(var sky in new[]{Sky.Day,Sky.Storm}){
                var race=new Session(road,WeatherCar(2,sky),new Assists{stability=3,tc=3},Discipline.TimeTrial,sky,1,2);
                var e=race.player;var v=e.car;
                var display=new BrakePreview(race);
                Command cmd=default;
                float prior=0,start=0,end=0;
                int flashes=0,approaches=0,visible=0,jumps=0;
                for(int tick=0;tick<240*390&&v.s<road.length;tick++){
                    if(tick%4==0)cmd=e.ai.Race(4*Step,e,race.field);
                    race.StepOnce(cmd);
                    if(tick%4!=0)continue;
                    display.Update();
                    float level=display.Visibility;
                    float zone=display.Zone(v.s+12),safe=display.SpeedAt(v.s+12);
                    Must(level>=0&&level<=1&&zone>=0&&zone<=1&&safe>0&&safe<160,"invalid guidance value");
                    if(v.s<0)continue;
                    if(level>.35f&&display.End>display.Start){
                        if(visible==0)approaches++;
                        if(visible>0&&prior>.55f&&Abs(start-display.Start)>30&&Abs(display.End-end)>30)jumps++;
                        visible++;start=display.Start;end=display.End;
                    }else if(visible>0){
                        if(visible<12)flashes++;
                        visible=0;
                    }
                    prior=level;
                }
                Must(v.s>=road.length,"timeout");
                Must(road.Superspeedway||approaches>0,"no braking cue on "+road.code);
                Console.WriteLine($"{road.code} {sky} cues {approaches} <200ms {flashes} jumps {jumps}");
                Must(flashes==0&&jumps==0,"unstable brake cue "+road.code+" "+sky);
                total+=approaches;
            }
        }
        Console.WriteLine($"Observed {total} approaches across {Tracks.Count*2} runs.");
    }

    static void ViewTest(){
        var race=new Session(Bench(),Setup.Factory(2),new Assists(),Discipline.TimeTrial,Sky.Day,1,1);
        var v=race.player.car;
        var p=new BrakePreview(race);
        v.Reset(Turn-256,0,52);
        p.Update();
        Must(p.Visibility==0&&p.Zone(v.s)==0,"countdown");
        v.Reset(260,0,8);
        race.ticks+=24;p.Update();
        Must(p.Visibility==0&&p.Zone(v.s)==0,"distant bend on launch");
        v.Reset(Turn-252,0,52);
        for(int i=0;i<8;i++){race.ticks+=24;p.Update();}
        Must(p.Visibility>.92f&&p.End>p.Start,"approach");
        Must(p.Zone(p.Start-24)==0&&p.Zone(p.Start)>.8f&&p.Zone(p.End)==0,"soft boundaries");
        Must(p.SpeedAt(p.Start)>p.SpeedAt(Turn),"falling speed");
        float start=p.Start;
        v.Reset(v.s+race.road.length,0,52);
        for(int i=0;i<8;i++){race.ticks+=24;p.Update();}
        Must(Abs(p.Start-race.road.length-start)<3,"absolute station after lap");
        Must(Abs(p.Zone(p.Start)-p.Zone(p.Start-race.road.length))<.001f,"wrapped zone");
        v.Reset(p.End+30,0,26);
        for(int i=0;i<8;i++){race.ticks+=24;p.Update();}
        Must(p.Visibility==0,"cleared turn");
        v.Reset(Turn-192,0,47);
        for(int i=0;i<20;i++){race.ticks+=24;p.Update();}
        float sample=0;
        long before=GC.GetAllocatedBytesForCurrentThread();
        long t=Stopwatch.GetTimestamp();
        for(int i=0;i<400;i++){
            race.ticks+=24;
            p.Update();
            for(int k=0;k<120;k++)sample+=p.Zone(v.s+k*2)+p.SpeedAt(v.s+k*2);
        }
        long elapsed=Stopwatch.GetTimestamp()-t;
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        Must(allocated==0&&sample>0,"allocation in refresh or ribbon lookup");
        Console.WriteLine($"400 full updates + 120 points each, mean {elapsed*1e6/Stopwatch.Frequency/400:F1} us, {allocated} B");
        v.Reset(v.s,0,0);race.ticks+=24;p.Update();
        Must(p.Visibility==0,"stationary");
    }

    static void BrakeChecks(){
        float level=Measure(0,Tyre.Sport,Sky.Day);
        float up=Measure(.07f,Tyre.Sport,Sky.Day);
        float down=Measure(-.07f,Tyre.Sport,Sky.Day);
        float hot=Measure(0,Tyre.Sport,Sky.Day,882);
        float worn=Measure(0,Tyre.Sport,Sky.Day,32,.82f);
        float rain=Measure(0,Tyre.Rain,Sky.Storm);
        float slick=Measure(0,Tyre.Soft,Sky.Storm);
        float warm=Measure(0,Tyre.Soft,Sky.Day);
        float cold=Measure(0,Tyre.Soft,Sky.Day,cold:48);
        float slow=Measure(0,Tyre.Sport,Sky.Day,speedKmh:128);
        Measure(0,Tyre.Soft,Sky.Day,model:44);
        Measure(0,Tyre.Sport,Sky.Day,model:0,speedKmh:118);
        Must(up<level&&level<down&&slow<level,"grade and speed");
        Must(hot>level&&worn>level&&rain>level&&slick>rain&&warm<cold,"brake, tyre, weather");
        ViewTest();
        Circuits();
        Console.WriteLine("BRAKE PREVIEW PASS");
    }
}
#endif
