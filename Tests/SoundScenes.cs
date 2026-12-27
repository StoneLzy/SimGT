using System;
using System.IO;
using System.Linq;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void SoundScenes(string dir,AcousticSpace bore,AcousticSpace stands){
        const int hz=48000,n=800;
        var bank=new EngineOrders(File.ReadAllBytes("Assets/Resources/Audio/Orders.bytes"),
            File.ReadAllBytes("Assets/Resources/Audio/Trackside.bytes"));
        var rain=File.ReadAllBytes("Assets/Resources/Audio/Impacts.bytes");
        float Db(float[] data,float a=1,float b=-1,int side=-1){
            int k=(int)(a*hz)*2,l=b<0?data.Length:(int)(b*hz)*2,count=0;
            double e=0;
            for(int j=k;j<l;j++){
                if(side>=0&&(j&1)!=side)continue;
                e+=data[j]*data[j];count++;
            }
            return 10*Log10((float)(e/count)+1e-15f);
        }
        float[] Clip(string label,Action<MotorDSP,float> setup,int length=4){
            var output=new float[length*2*hz];
            var block=new float[n*2];
            var m=new MotorDSP{Orders=bank,DropSamples=rain,level=.78f,car=2,rpm=0,engineMix=0,trafficMix=.8f,roadMix=.8f,tyreMix=.9f};
            for(int i=0;i<length*60;i++){
                setup(m,i/60f);m.Process(block,2,hz);
                Array.Copy(block,0,output,i*2*n,block.Length);
            }
            float peak=output.Max(x=>Abs(x));
            Check(output.All(float.IsFinite)&&peak<.85f,label+" peak "+peak);
            float rms=Db(output);
            Console.WriteLine($"{label,-13} {rms:F1} dBFS peak {peak:F3} L-R {Db(output,1,-1,0)-Db(output,1,-1,1):F1}");
            WritePcm(Path.Combine(dir,label+".wav"),output);
            return output;
        }
        var drizzle=Clip("Drizzle",(m,t)=>{m.cockpit=1;m.rain=.13f;});
        var roof=Clip("Roof",(m,t)=>{m.cockpit=1;m.rain=.96f;});
        var wipers=Clip("Sweep",(m,t)=>{m.cockpit=1;m.wiper=1.24f;m.phase=t*m.wiper;m.film=.94f;});
        var water=Clip("Sheets",(m,t)=>{m.cockpit=1;m.rain=.94f;m.wiper=1.24f;m.phase=t*m.wiper;
            m.speed=t*11;m.film=.95f;m.pickup=t>3&&t<3.35f?1:.13f;m.wet=1;});
        Check(Db(roof)>Db(drizzle)+5&&Db(roof)>-48&&Db(roof)<-28,"raindrop level stationary "+Db(roof));
        Check(Db(wipers)>-53&&Db(wipers)<-31,"wet rubber level "+Db(wipers));
        Check(Db(water,3.11f,3.33f)>Db(water,2.5f,2.8f),"pool displacement");
        float[] kerb=Clip("KerbLeft",(m,t)=>{
            float v=17+13*t;
            m.speed=v;
            m.Tyres(new ContactSound{weights=t<1?0u:0x00dc00feu,offsets=0x5252afaf,metres=t*(17+6.5f*t),rate=v});
        });
        Check(Db(kerb,1,-1,0)>Db(kerb,1,-1,1)+3,"loaded left side louder");
        var stop=Clip("Service",(m,t)=>{m.service=t<5.8f?t:-1;m.feeding=t>=6.2f;},8);
        Check(Db(stop,.8f,1.11f)>Db(stop,2,3)+15&&Db(stop,4.3f,4.58f)>Db(stop,2,3)+15,"tools follow crew");
        Check(Db(stop,7,8)>-59&&Db(stop,2,3)<-90,"pump follows delivery");
        float[] Drive(string name,AcousticSpace field,float cabin=0){
            return Clip(name,(m,t)=>{
                m.speed=43;m.cockpit=cabin;m.engineMix=1;m.throttle=t>3?.12f:.88f;
                m.rpm=3315+834*Min(3,t)-Max(0,t-3)*1741;m.boost=m.throttle*.82f;
                m.room.Locate(field,default,.15f,new V2(1,0));
            });
        }
        var track=Drive("Open",default);
        var tunnel=Drive("Tunnel",bore);
        var stand=Drive("Seats",stands);
        var seat=Drive("Seat",bore,1);
        float delta=Db(tunnel)-Db(track);
        Check(Abs(delta)<4.9f&&Db(tunnel.Select((v,i)=>v-track[i]).ToArray())>-34,"tunnel energy "+delta);
        Check(Db(stand.Select((v,i)=>v-track[i]).ToArray())>-48,"grandstand return");
        Check(Db(seat)<Db(tunnel)+.2f,"cabin attenuation");
        var stress=new MotorDSP{Orders=bank,DropSamples=rain,car=2,level=1,cueLevel=1,rpm=6720,throttle=1,boost=1,service=1,film=1,
            wiper=1,rain=1,wet=1,cockpit=1,pickup=1,phase=.27f,speed=59,surface=0x88888888,
            fl=0x883344aa,fr=0x814566cc,rl=0x7224abaa,rr=0x884524fa};
        Check(stress.voices.Length>=7&&stress.voices.Distinct().Count()==MotorDSP.Rivals,"all eight cars have independent voices");
        int slot=0;
        foreach(var voice in stress.voices){
            voice.entrant=++slot;
            voice.car=(slot*5)%Model.All.Length;voice.rpm=5625+117*slot;voice.gain=.78f;voice.load=1;
            voice.speed=61;voice.skid=.97f;voice.wet=1;voice.distance=3.8f;voice.boost=.7f;
        }
        foreach(int rate in new[]{8000,44100,48000,96000,192000}){
            var block=new float[509*2];
            stress.room.Locate(bore,default,0,new V2(1,0));
            stress.Process(block,2,rate);
            long started=System.Diagnostics.Stopwatch.GetTimestamp();
            long before=GC.GetAllocatedBytesForCurrentThread();
            float peak=0;
            for(int i=0;i<128;i++){
                stress.phase+=509f/rate;
                if((i&31)==0)stress.shiftId++;
                foreach(var v in stress.voices){
                    float x=Sin(i*.069f+v.entrant*2);
                    v.pan=x;v.rear=Max(0,-x);v.distance=3.8f+14*Abs(x);
                    v.rpm=5420+1400*x;v.load=(i&63)>54?.08f:1;
                }
                stress.Process(block,2,rate);
                foreach(float s in block)peak=Max(peak,Abs(s));
            }
            long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            double cost=System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds*rate/(128*509);
            Console.WriteLine($"Stress {rate} Hz  8 cars exterior + cockpit mix  peak {peak:F3}  GC {bytes} B  render {cost:P2} of one core");
            Check(peak<.97f&&peak>.05f&&bytes==0,$"stress {rate} peak {peak} bytes {bytes}");
        }
    }
}
