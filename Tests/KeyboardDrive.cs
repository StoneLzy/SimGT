using System;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    // Tests/run keyboard. All measurements use the same vehicle/tyre solver
    // as a race. An untagged command provides the original digital baseline.
    static void KeyboardDriveChecks(){
        int checks=0;
        void Pass(bool ok,string label){
            if(!ok)throw new Exception("Keyboard drive: "+label);
            checks++;
        }
        var road=Course("FJ");
        Vehicle Car(float kph=0,int id=5,bool drift=false,bool manual=false){
            var t=Setup.Factory(id);t.driftControls=drift;
            var v=new Vehicle(road,t,new Assists{automatic=!manual});
            v.Reset(50,0,kph/3.6f);return v;
        }
        Command Keys(float gas=0,float stop=0,float turn=0)=>new Command{keyboard=true,throttle=gas,brake=stop,steer=turn};
        void Apply(Vehicle v,Command cmd,int n){for(int i=0;i<n;i++)v.Tick(cmd);}
        void Same(Vehicle a,Vehicle b,string where){
            Pass(a.requestedThrottle==b.requestedThrottle&&a.brake==b.brake&&a.steer==b.steer&&
                 a.rpm==b.rpm&&a.gear==b.gear&&a.s==b.s&&a.d==b.d&&a.yawRate==b.yawRate&&
                 a.velocity.x==b.velocity.x&&a.velocity.z==b.velocity.z,where);
            for(int i=0;i<4;i++)Pass(a.wheels[i].steer==b.wheels[i].steer&&a.wheels[i].omega==b.wheels[i].omega,where+" tyre");
        }
        var w=Keys(1);var s=Keys(0,1);var idle=Keys();
        foreach(int n in new[]{1,4,8,12,24,36,41,42,48,60,72,77,100}){
            var v=Car(75);var b=Car(75);
            Apply(v,w,n);Apply(b,s,n);
            float time=n*Step;
            Pass(Abs(v.requestedThrottle-Min(time/.2f,1))<.0001f,"linear gas");
            float u=Min(1,n/36f);
            Pass(Abs(b.brake-(.4f*u+.6f*u*u))<.00001f,"progressive brake");
            Pass(b.brake>0&&(n<36?b.brake<1:b.brake==1),"first bite and full pressure");
            if(n==4||n==12||n==24||n==36||n==42||n==77)
                Console.WriteLine($"Tap {time*1000:F1} ms: W {v.requestedThrottle:P1}, S {b.brake:P1}");
            Apply(v,idle,35);Apply(b,idle,25);
            Pass(v.requestedThrottle==0&&b.brake<.0001f,"prompt release");
        }
        // The first bite is immediate, with increasing pressure increments.
        float travel=0,previousStep=0;
        for(int i=0;i<36;i++){
            float next=KeyboardDrive.Stop(travel,1,Step);
            Pass(next-travel>previousStep,"continuous brake ramp");
            previousStep=next-travel;travel=next;
        }
        float part=KeyboardDrive.Stop(0,1,.1f);
        Pass(Abs(part-KeyboardDrive.Stop(KeyboardDrive.Stop(0,1,.025f),1,.075f))<1e-6f,"brake clock");
        Pass(KeyboardDrive.Stop(part,.45f,.12f)==.45f,"partial input ceiling");
        float lift=KeyboardDrive.Stop(part,0,Step);
        Pass(lift<part&&lift>0&&KeyboardDrive.Stop(lift,1,Step)<part,"no latent pressure on retap");
        var tap=Car(100);
        Apply(tap,s,12);float firstTap=tap.brake;Apply(tap,idle,6);Apply(tap,s,12);
        Pass(tap.brake==firstTap,"repeatable light brake");
        var trail=Car(100);
        Apply(trail,w,24);Apply(trail,idle,8);
        Pass(trail.requestedThrottle>.24f&&trail.requestedThrottle<.29f,"feathering survives a two-frame lift");
        Apply(trail,w,20);
        Pass(trail.requestedThrottle>.65f&&trail.requestedThrottle<.72f,"progressive reapplication");
        Apply(trail,s,1);
        Pass(trail.requestedThrottle==0&&trail.brake>0,"immediate conflict-free pedal handover");
        var swap=Car(110);Apply(swap,w,90);swap.Tick(s);
        Pass(swap.requestedThrottle==0&&swap.brake>0,"gas to brake");
        Apply(swap,s,40);swap.Tick(w);
        Pass(swap.brake==0&&swap.requestedThrottle>0,"brake to gas");
        var reverse=Car();Apply(reverse,s,103);
        Pass(reverse.gear==0&&reverse.brake==0&&reverse.requestedThrottle>0&&reverse.requestedThrottle<.27f,"reverse starts progressively");
        Apply(reverse,s,80);Pass(reverse.requestedThrottle==1&&reverse.vf<0,"reverse reaches full travel");
        for(int i=0;i<350&&reverse.gear==0;i++)reverse.Tick(w);
        Pass(reverse.gear==1&&reverse.requestedThrottle>0&&reverse.brake==0,"return from reverse");
        var stick=Car(manual:true);Apply(stick,s,120);Pass(stick.gear==1&&stick.brake==1,"manual S holds a stop");
        var brakeIds=new[]{0,1,2,5,6,23,55};
        foreach(int id in brakeIds){
            foreach(float kph in new[]{70f,100f,180f,220f}){
                float Distance(bool keyboard){
                    var car=Car(kph,id);
                    float start=car.s;
                    for(int i=0;i<3000&&car.Speed>.7f;i++)car.Tick(new Command{keyboard=keyboard,brake=1});
                    Pass(car.Speed<=.7f&&car.gear!=0,"stopped before reverse");
                    return car.s-start;
                }
                float old=Distance(false),now=Distance(true);
                Console.WriteLine($"Brake {Model.All[id].file} {kph} km/h: {old:F2} -> {now:F2} m");
                // Compared with the original linear 125 ms digital pedal,
                // the integral of missing pressure grows by 27.5 ms. Budget
                // up to 50 ms at entry speed plus tyre/ABS sampling error.
                Pass(now<old+kph/3.6f*.05f+.25f,"emergency braking distance");
            }
        }
        float prior=90;
        foreach(float speed in new[]{0f,70f,150f}){
            var a=Car(speed);var b=Car(speed);
            Apply(a,new Command{steer=1},12);Apply(b,Keys(turn:1),12);
            float turn=b.steer/Rad;
            Pass(turn>0&&turn<prior&&turn<a.steer/Rad*.72f,"progressive 50 ms steer");prior=turn;
            Pass(b.displayedRack>0&&b.displayedRack<b.steer,"grip follows rather than leading");
            float first=b.steer;
            Apply(b,Keys(turn:1),12);Pass(b.steer-first>first,"turn accelerates");
            var left=Car(speed);Apply(left,Keys(turn:-1),24);
            Pass(Abs(left.steer+b.steer)<.001f,"left/right symmetry");
            int counter=0,release=0;
            while(b.steer>0&&counter<120){b.Tick(Keys(turn:-1));counter++;}
            while(left.steer<-.0005f&&release<120){left.Tick(idle);release++;}
            Console.WriteLine($"Steer {speed} km/h 50 ms: {a.steer/Rad:F2} -> {turn:F2} deg. Counter {counter*Step*1000:F0} ms, centre {release*Step*1000:F0} ms");
            Pass(counter*Step<.075f&&release*Step<.09f,"counter and centre");
        }
        var full=Car();Apply(full,Keys(turn:1),100);
        Pass(Abs(full.steer-full.spec.setup.LockDegrees*Rad)<.0001f,"full lock");
        for(int i=0;i<100;i++)full.Tick(idle);
        Pass(full.steer==0&&full.displayedRack==0,"visual release");
        full.Tick(Keys(turn:1));full.Reset(50,0);Pass(full.steer==0&&full.displayedRack==0&&full.requestedThrottle==0,"reset");
        // Mixed input owns only the axes actually in use. The other device
        // must not change steering dead bands, trigger calibration or TC.
        var mixed=Car(80);var pad=Car(80);
        for(int i=0;i<180;i++){
            var c=new Command{analog=true,directThrottle=true,directBrake=true,
                steer=Sin(i*.12f),throttle=i<90?i/89f:0,brake=i>=90?(i-90)/89f:0};
            pad.Tick(c);c.keyboard=true;mixed.Tick(c);Same(pad,mixed,"Xbox");
        }
        mixed.Tick(new Command{keyboard=true,analog=true,directBrake=true,throttle=1,steer=.33f});
        Pass(Abs(mixed.requestedThrottle-Step/.2f)<.00001f&&mixed.brake==0,"stick and W");
        mixed.Tick(new Command{keyboard=true,directThrottle=true,directBrake=true,steer=-1,throttle=.43f});
        Pass(mixed.requestedThrottle==.43f,"RT and A");
        foreach(bool drift in new[]{true,false}){
            var a=Car(50,0,drift);var b=Car(50,0,drift);
            for(int i=0;i<200;i++){
                var cmd=new Command{throttle=i<110?1:0,brake=i>140?1:0,steer=i<80?1:-1,autoDriver=!drift};
                a.Tick(cmd);cmd.keyboard=true;b.Tick(cmd);
                Same(a,b,drift?"drift":"AI");
                float gap=Abs(a.steer-a.displayedRack)*13.3f/Rad;
                Pass(gap<(drift?22.2f:44.3f),"handwheel gap");
            }
        }
        Session Race(bool lesson=false,bool ai=false)=>new Session(road,Setup.Factory(5),new Assists(),Discipline.Sprint,
            Sky.Day,1,2,demo:ai,entries:2){guidanceLocked=lesson};
        foreach(bool ai in new[]{false,true}){
            var a=Race(false,ai);var b=Race(!ai,ai);
            a.StageControls(Keys(.6f),.3f);b.StageControls(Keys(.6f),.3f);Same(a.player.car,b.player.car,"stage consistency");
            for(int i=0;i<180;i++){
                var cmd=new Command{throttle=i<90?1:0,steer=i<90?1:-1};
                cmd.keyboard=!ai;a.StepOnce(cmd);cmd.keyboard=true;b.StepOnce(cmd);
                Same(a.player.car,b.player.car,ai?"demo":"licence");
            }
        }
        // Match grid and live ramp to within a physical tick for multiple
        // render rates, including the partial frame where the signal changes.
        var reference=Race();
        reference.StageControls(w,.125f);for(int i=0;i<90;i++)reference.StepOnce(w);
        foreach(int fps in new[]{24,30,60,90,120,144,240}){
            var sim=Race();double elapsed=0;
            while(elapsed<.5-1e-9){
                double next=Math.Min(elapsed+1d/fps,.5);
                if(elapsed<.125-1e-9)sim.StageControls(w,(float)(Math.Min(next,.125)-elapsed));
                while(sim.ticks+1<=(next-.125)*240+1e-7)sim.StepOnce(w);
                elapsed=next;
            }
            var r=reference.player.car;var p=sim.player.car;
            Pass(p.requestedThrottle==1&&p.gear==r.gear&&Abs(p.s-r.s)<.005f&&Abs(p.rpm-r.rpm)<8,"grid rate "+fps);
            Pass(sim.field[1].car.requestedThrottle==reference.field[1].car.requestedThrottle,"rival grid");
        }
        var grid=Race();
        grid.StageControls(w,.1f);Pass(Abs(grid.player.car.throttle-.5f)<.00001f,"grid half travel");
        grid.StageControls(idle,.001f);grid.StepOnce(idle);
        Pass(grid.player.car.throttle==0&&grid.player.car.shaftTorque==0,"no stale launch torque");
        Console.WriteLine($"KEYBOARD {checks} checks passed");
    }
}
