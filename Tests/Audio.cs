using System;
using System.IO;
using System.Linq;
using System.Text;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    const int audioRate=48000;
    static void WritePcm(string path,float[] data,int rate=audioRate,int channels=2){
        using var stream=new BinaryWriter(File.Create(path));
        void Tag(string name)=>stream.Write(Encoding.ASCII.GetBytes(name));
        Tag("RIFF");stream.Write(36+data.Length*2);Tag("WAVE");Tag("fmt ");
        stream.Write(16);stream.Write((short)1);stream.Write((short)channels);
        stream.Write(rate);stream.Write(rate*2*channels);stream.Write((short)(channels*2));
        stream.Write((short)16);Tag("data");stream.Write(data.Length*2);
        foreach(float p in data)stream.Write((short)Round(Clamp(p,-1,1)*32767));
    }
    static void AudioTests(string[] args){
        var bank=new EngineOrders(File.ReadAllBytes("Assets/Resources/Audio/Orders.bytes"),
            File.ReadAllBytes("Assets/Resources/Audio/Trackside.bytes"));
        byte[] rainBank=File.ReadAllBytes("Assets/Resources/Audio/Impacts.bytes");
        string dir=Path.Combine(".work/qa/music",args.Length>1?Path.GetFileName(args[1]):"after");
        Directory.CreateDirectory(dir);
        void Brake(string name,int car,bool abs,float rain,float pedal,bool power=false,bool turn=false,int secs=6,bool cabin=false){
            var v=New(car,1,rain,true,new Assists{tc=0,abs=abs,stability=0},speed:power?0:146);
            var main=new MotorDSP{Orders=bank,DropSamples=rainBank,level=.7f,car=car,cockpit=cabin?1:0};
            var off=new MotorDSP{Orders=bank,DropSamples=rainBank,level=.7f,car=car,cockpit=cabin?1:0};
            var buf=new float[1600];
            var full=new float[secs*2*audioRate];var solo=new float[full.Length];
            float peakSlip=0;int shifts=v.shifts;float lockTime=0,absTime=0,work=0;
            using var csv=new StreamWriter(Path.Combine(dir,name+".csv"));
            csv.WriteLine("t,kph,rpm,brake,skid,slipFL,slipRL,utilF,utilR,abs");
            if(power)Grid(v);
            for(int i=0;i<secs*60;i++){
                float t=i/60f;
                float on=Smooth((t-.44f)/.126f);
                Command cmd=new Command{brake=on*pedal,autoDriver=true,analog=true,throttle=power?on:0,steer=turn?on*.75f:0};
                for(int j=0;j<4;j++)v.Tick(cmd);
                var f=v.wheels[0];var r=v.wheels[2];
                csv.WriteLine($"{t:F3},{v.Kmh:F2},{v.rpm:F1},{v.brake:F3},{v.skid:F3},{f.slip:F3},{r.slip:F3},{f.utilisation:F2},{r.utilisation:F2},{f.abs:F2}");
                peakSlip=Max(peakSlip,v.skid);
                if(v.Speed>2&&(Abs(f.slip)>.8f||Abs(r.slip)>.8f))lockTime+=1/60f;
                if(v.absActive)absTime+=1/60f;
                void Mix(MotorDSP d,bool squeal){
                    d.rpm=v.rpm;d.speed=v.Speed;d.boost=v.boost;d.throttle=v.throttle;
                    d.wet=rain;d.rain=rain;
                    d.Tyres(ContactSound.Capture(v));
                    d.tyreMix=squeal?1:0;
                    if(v.shifts!=shifts)d.shiftId++;
                    d.Process(buf,2,audioRate);
                    int at=i*buf.Length;
                    if(squeal)Array.Copy(buf,0,full,at,buf.Length);
                    else for(int k=0;k<buf.Length;k++){
                        float diff=full[at+k]-buf[k];solo[at+k]=diff;
                        work+=diff*diff;
                    }
                }
                Mix(main,true);Mix(off,false);shifts=v.shifts;
            }
            float peak=full.Max(x=>Abs(x));
            Check(peak<.96f&&peak>.01f&&full.All(float.IsFinite),name+" headroom");
            float db=10*Log10(1e-14f+work/full.Length);
            Console.WriteLine($"{name}: peak={peak:F3} skid={peakSlip:F2}, ABS {absTime:F2}s lock {lockTime:F2}s diff {db:F1} dBFS");
            WritePcm(Path.Combine(dir,name+".wav"),full);WritePcm(Path.Combine(dir,name+"-patch.wav"),solo);
        }
        Brake("gentle",2,true,0,.25f);
        Brake("abs",2,true,0,1);
        Brake("lock",2,false,0,1);
        Brake("inside",2,false,0,1,cabin:true);
        Brake("wet",2,false,.88f,1);
        Brake("power",3,false,0,0,true,secs:8);
        Brake("turn",6,false,0,0,turn:true);
        DriftAudio(dir,bank);
        MixerTests(dir,bank,rainBank);
        Complete();
    }
    // Same controls, gearing, tyres and turn-in as the captured TC replay.
    // Subtract a muted tyre bus with identical noise states and engine load.
    static void DriftAudio(string dir,EngineOrders bank){
        var setup=DriftTune("Trueno");
        var car=new Vehicle(Course("TC"),setup,Setup.Sideways(true));
        car.Reset(204,-1,16.75f);
        var driver=new SlideTestDriver(1,16.75f,25,12,12,1,283,16.75f);
        MotorDSP Feed(float gain)=>new MotorDSP{Orders=bank,car=setup.car,level=.7f,tyreMix=gain,
            trackMic=1,exhaust=setup.exhaust,intake=setup.intake,turbo=setup.TurboFitted};
        var full=Feed(.9f);var off=Feed(0);
        const int length=audioRate*2/60;
        var mix=new float[length*493];var patch=new float[mix.Length];
        var buf=new float[length];
        double bed=0,scrub=0,tail=0;
        int count=0,end=0;
        for(int i=0;i<493;i++){
            for(int k=0;k<4;k++)car.Tick(driver.Sample(car,4*i+k));
            var capture=ContactSound.Capture(car);
            void Print(MotorDSP m){
                m.rpm=car.rpm;m.throttle=car.throttle;m.speed=car.Speed;
                m.shiftId=car.shifts;m.boost=car.boost;m.Tyres(capture);
                m.Process(buf,2,audioRate);
            }
            Print(full);Array.Copy(buf,0,mix,i*length,length);Print(off);
            for(int j=0;j<length;j++){
                int at=i*length+j;
                float d=patch[at]=mix[at]-buf[j];
                if(i>=108&&i<310){bed+=buf[j]*buf[j];scrub+=d*d;count++;}
                if(i>456){tail+=d*d;end++;}
            }
        }
        float relative=10*Log10((float)(scrub/bed));
        float release=10*Log10((float)((tail/end+1e-14)/(scrub/count)));
        float peak=mix.Max(x=>Abs(x));
        Console.WriteLine($"TC power slide: patch={10*Log10((float)(scrub/count)):F2} dBFS, vs bed {relative:F2} dB, release {release:F1} dB, peak={peak:F3}");
        Check(peak<.92f&&mix.All(float.IsFinite),"power slide headroom");
        Check(relative>-9&&relative<-4,"sustained powered slide cuts through without masking engine");
        Check(release<-32,"slide voice releases when grip returns");
        var fade=ContactSound.Blend(new ContactSound{driven=0xff8b0000},default,.5f);
        Check(fade.driven==0x80460000,"replay fades rear scrub energy independently");
        WritePcm(Path.Combine(dir,"Trueno.wav"),mix);WritePcm(Path.Combine(dir,"Trueno-patch.wav"),patch);
    }
    static void MixerTests(string dir,EngineOrders bank,byte[] rainBank){
        var cues=new ClubBank(File.ReadAllBytes("Assets/Resources/Audio/ClubCues.bytes"));
        // Use non-power-of-two blocks as well. The audio callback must not
        // rely on a particular device, frame size or channel layout.
        var timer=System.Diagnostics.Stopwatch.StartNew();
        double seconds=0;
        foreach(int hz in new[]{44100,48000,96000})foreach(int channels in new[]{1,2,6}){
            var d=new MotorDSP{Orders=bank,DropSamples=rainBank,Signals=cues,level=.7f,cueLevel=.7f,rpm=6550,throttle=.87f,
                speed=51,fl=0x81739992,fr=0x842669a8,surface=0x42332a8d,wet=.51f,rain=.45f};
            d.left.rpm=4210;d.left.gain=.65f;d.left.pan=-.65f;d.left.car=3;
            d.right.rpm=5456;d.right.gain=.73f;d.right.pan=.74f;d.right.car=5;
            float[] b=new float[channels*509];
            bool finite=true,extra=true;
            float peak=0;
            for(int i=0;i<Model.All.Length;i++){
                d.car=i;d.exhaust=i%4;d.intake=i%3;d.turbo=i%2==1;
                d.impactId++;d.shiftId++;d.force=8;d.Play(ClubCue.Go);
                d.listening=i%2==1?.85f:1;
                for(int chunk=0;chunk<6;chunk++){
                    d.Process(b,channels,hz);
                    seconds+=509.0/hz;
                    for(int j=0;j<b.Length;j++){
                        finite&=float.IsFinite(b[j]);peak=Max(peak,Abs(b[j]));
                        if(j%channels>1&&b[j]!=0)extra=false;
                    }
                }
            }
            long bytes=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<24;i++)d.Process(b,channels,hz);
            bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
            Check(bytes==0&&finite&&extra&&peak>.03f&&peak<.93f,$"audio {channels}ch {hz}Hz peak {peak} GC {bytes}");
            d.level=0;d.cueLevel=0;
            for(int i=0;i<hz/509;i++)d.Process(b,channels,hz);
            Check(b.All(f=>f==0),"mixer clears after stop");
        }
        Console.WriteLine($"Device profiles: {seconds:F1}s synthesized in {timer.Elapsed.TotalSeconds:F2}s");
        float Power(string bus,float blend,uint surface=0,bool export=false){
            var m=new MotorDSP{Orders=bank,DropSamples=rainBank,level=.7f,car=2,rpm=5560,throttle=.86f,speed=53,listening=blend,
                surface=surface,engineMix=bus=="engine"||bus=="drive"?1:0,
                roadMix=bus=="road"||bus=="drive"?.8f:0,trafficMix=bus=="ai"||bus=="drive"?.8f:0,
                tyreMix=.9f};
            m.left.gain=.74f;m.left.car=4;m.left.pan=-.61f;m.left.rpm=5400;
            if(bus=="tyre")m.fr=m.rr=m.fl=m.rl=0x65307985;
            if(bus=="cue"){m.Signals=cues;m.cueLevel=.7f;m.Play(ClubCue.Record);}
            float[] sample=new float[audioRate*4];m.Process(sample,2,audioRate);
            int start=bus=="cue"?0:audioRate*2;
            if(export)WritePcm(Path.Combine(dir,bus+(int)Round(100*blend)+".wav"),sample);
            float energy=0;
            for(int k=start;k<sample.Length;k++)energy+=sample[k]*sample[k];
            return 10*Log10(energy/(sample.Length-start)+1e-15f);
        }
        foreach(string bus in new[]{"engine","road","ai","tyre","cue","drive"}){
            float a=Power(bus,1,0,bus=="drive"),b=Power(bus,.85f,0,bus=="drive");
            Console.WriteLine($"{bus} without / with music {a:F2} {b:F2} dBFS");
            Check(a>-65&&(bus=="cue"?Abs(a-b)<.001f:bus=="tyre"?Abs(a-b)<.55f:b<a-1),
                "audible "+bus+" with correct priority");
        }
        var surfaces=new[]{0u,255u,255u<<8,255u<<16,255u<<24}.Select(v=>Power("road",1,v)).ToArray();
        Check(surfaces.Distinct().Count()==5&&surfaces.All(float.IsFinite),"five distinct surface beds");
        Check(Power("silent",1)<-110,"muted drive buses");
    }
}
