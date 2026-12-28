using System;
using System.IO;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void ResidueCheck(){
        passed=failed=0;
        using var csv=new StreamWriter(".work/logs/Tread.csv");
        csv.WriteLine("car,mode,initial_kmh,compound,water,abs_s,peak_rolling_slip,old_puffs,smoke_front,smoke_rear,first_s,dust,mark,peak_work_kj");
        float rejected=0,smoking=0;
        for(int car=0;car<6;car++){
            TestStopLights(car);
            void Run(string mode,float start,int compound=1,float water=0){
                bool locked=mode=="Lock"||mode=="WetLock";
                bool rear=mode=="Handbrake";
                bool burnout=mode=="Wheelspin";
                var v=New(car,compound,water,aids:new Assists{abs=!locked,tc=burnout?0:2},edit:s=>{
                    if(locked||mode=="ABS")s.brakes=3;
                    if(locked)s.bias=74;
                },speed:start);
                if(burnout)Grid(v);
                float abs=0,min=0,front=0,back=0,dust=0,first=-1,old=0,work=0,mark=0,energy=0,singing=0;
                for(int k=0;k<240*6;k++){
                    var command=new Command{brake=1};
                    if(rear)command=new Command{handbrake=k<255?1:0};
                    if(mode=="Wheelspin")command=floorIt;
                    else if(mode=="Cruise")command=default;
                    else if(mode=="Gentle")command.brake=.32f;
                    else if(mode=="Trail")command.steer=k>100&&k<260?.57f:k>=260&&k<362?-.24f:0;
                    else if(mode=="Pulse")command.brake=k<9?1:0;
                    v.Tick(command);
                    if(v.absActive)abs+=Step;
                    for(int i=0;i<4;i++){
                        var w=v.wheels[i];var t=w.tread;
                        singing=Max(singing,t.PoweredScrub);
                        if(i<2)front=Max(front,t.smoke);else back=Max(back,t.smoke);
                        if(first<0&&t.smoke>.01)first=k*Step;
                        if(v.Speed>2.7f&&w.load>270&&water<.16f)old+=Sat((w.skid-.37f)*1.8f)*27*Step;
                        if(v.Speed>5)min=Min(min,w.slip);
                        mark=Max(mark,t.print);energy+=t.smoke*Step;
                        dust=Max(t.dust,dust);work=Max(work,t.work*.001f);
                    }
                    if(!burnout&&v.Speed<.45f||burnout&&v.Kmh>105)break;
                }
                string label=v.spec.model.code+" "+mode+" "+start+" "+compound;
                csv.WriteLine(FormattableString.Invariant($"{v.spec.model.code},{mode},{start},{compound},{water},{abs:F3},{min:F3},{old:F2},{front:F4},{back:F4},{first:F4},{dust:F3},{mark:F3},{work:F3}"));
                Check(dust==0,label+" asphalt supplies no dust");
                if(!burnout)Check(singing==0,label+" no powered sound on service brake, coast or trail");
                if(mode=="ABS"||mode=="Gentle"||mode=="Cruise"||mode=="Pulse"||mode=="Trail"){
                    rejected+=old;
                    Check(front==0&&back==0&&mark==0,label+" rolling tyres stay clean");
                }
                if(mode=="Lock"){
                    Check(front>.11f&&first>=.055f&&mark>.25f,label+" accumulated dry lock");
                    smoking+=energy;
                }else if(mode=="Handbrake"){
                    Check(front==0,label+" no front emission");
                    // With enough rear grip (458), the same handbrake
                    // effort can fail to lock. Demand the lock first.
                    if(min<-.96f)Check(back>.09f,label+" rear lock smoke");
                    else Check(mark>.1f&&back==0,label+" partial rear scrub");
                }
                else if(mode=="WetLock")Check(front==0&&back==0,label+" no rain smoke");
                v.Reset(500,0,0);
                foreach(var w in v.wheels)Check(w.tread.work==0&&w.tread.smoke==0,label+" reset");
            }
            foreach(var speed in new[]{35,70,100,145,200}){
                Run("Gentle",speed);Run("Cruise",speed);Run("Pulse",speed);
                for(int tread=0;tread<5;tread++)Run("ABS",speed,tread);
            }
            Run("Trail",115);Run("Lock",145);Run("WetLock",145,4,1);Run("Handbrake",114);Run("Wheelspin",0);
        }
        var w0=new Wheel{load=3650,radius=.32f,temperature=65};
        void Sample(Surface surface,float water,int n,float along,float across,float watts){
            w0.contact.type=surface;w0.contact.film=water;
            for(int i=0;i<n;i++)w0.tread.Advance(Step,w0,along,across,watts);
        }
        Sample(Surface.Road,0,11,40,0,110000);
        Check(w0.tread.smoke==0,"brief lock does not cause a puff");
        Sample(Surface.Road,0,90,40,0,110000);
        Check(w0.tread.smoke>.96f,"sustained dry lock");
        w0.omega=40/w0.radius;
        Sample(Surface.Road,0,1,40,0,500);
        Check(w0.tread.smoke==0,"reattachment stops emission");
        Sample(Surface.Road,0,240,40,0,500);
        Check(w0.tread.work<1,"patch cools");
        Sample(Surface.Road,0,240,40,16,44000);
        Check(w0.tread.smoke>.68f,"sustained lateral drift");
        w0.tread=default;w0.omega=20/w0.radius;
        Sample(Surface.Road,0,127,0,0,65000);
        Check(w0.tread.smoke>.92f,"standing burnout");
        // A light car sustaining a 25 degree power slide is below the
        // locked-tyre threshold. Check energy, load, temperature and film
        // independently at the same contact kinematics.
        w0.staticLoad=3200;w0.drive=420;w0.omega=18.4f/w0.radius;w0.temperature=91;
        w0.tread=default;Sample(Surface.Road,0,10,15,7,23800);
        Check(w0.tread.Residue==0,"brief driven pulse has no flash");
        Sample(Surface.Road,0,230,15,7,23800);
        float hot=w0.tread.Residue;
        Check(hot>1.2f&&w0.tread.PoweredScrub>.68f,"loaded power slide visible and audible");
        Sample(Surface.Road,.9f,1,15,7,23800);
        Check(w0.tread.Residue==0&&w0.tread.PoweredScrub==0,"standing water stops fresh emission and dry scrub");
        w0.tread=default;w0.temperature=35;
        Sample(Surface.Road,0,240,15,7,23800);
        Check(w0.tread.Residue>0&&w0.tread.Residue<hot,"cool rubber leaves less haze");
        w0.tread=default;w0.drive=0;
        Sample(Surface.Road,0,240,15,7,23800);
        Check(w0.tread.Residue==0,"coast below lock-up threshold");
        w0.tread=default;w0.drive=420;w0.braking=600;
        Sample(Surface.Road,0,240,15,7,23800);
        Check(w0.tread.Residue==0&&w0.tread.PoweredScrub==0,"service brake suppresses powered wake and voice");
        w0.tread=default;w0.drive=0;w0.braking=0;w0.omega=0;
        Sample(Surface.Gravel,0,8,25,0,50000);
        Check(w0.tread.dust>.5f&&w0.tread.smoke==0,"loose gravel raises dust");
        Sample(Surface.Grass,1,8,25,0,40000);
        Check(w0.tread.dust==0&&w0.tread.smoke==0,"wet verge suppresses dust");
        w0.load=0;
        Sample(Surface.Road,0,250,25,16,90000);
        Check(w0.tread.dust==0&&w0.tread.smoke==0&&w0.tread.print==0&&w0.tread.PoweredScrub==0,"airborne");
        Console.WriteLine($"Previous estimated rolling puffs {rejected:F1}, dry lock smoke wheel-seconds {smoking:F2}");
        ResidueLaps();
        Complete();
    }
    static void TestStopLights(int car){
        var v=New(car,1,speed:122);
        for(int k=0;k<110;k++)v.Tick(new Command{handbrake=1});
        Check(v.stopLight==0,"parking brake isolated");
        float last=0;
        bool flicker=false;
        for(int k=0;k<285;k++){
            v.Tick(new Command{brake=1});
            if(last>v.stopLight)flicker=true;
            last=v.stopLight;
            if(k==2)Check(v.stopLight>0&&v.stopLight<1,"brake lamp attack");
        }
        Check(!flicker&&v.stopLight==1,"uninterrupted brake light");
        for(int k=0;k<140;k++)v.Tick(default);
        Check(v.stopLight==0,"brake lamp release");
    }
    static void ResidueLaps(){
        using var data=new StreamWriter(".work/logs/TreadLaps.csv");
        using var edges=new StreamWriter(".work/logs/TreadEdges.csv");
        edges.WriteLine("course,car,wet,second,metre,wheel,surface,kmh,offset,edge,dust");
        data.WriteLine("track,car,braking_s,abs_s,old_road_puffs,old_braking_puffs,smoke_samples,dust_samples,mark_samples,wet");
        foreach(var code in new[]{"TC","LS"}){
            var course=Course(code);
            for(int c=0;c<Model.All.Length;c++)foreach(int water in new[]{0,1}){
                var v=New(c,water==1?4:1,water,track:course);
                v.Reset(-63,0,26);
                var driver=new Driver(v);
                int pulse=0,previous=0,newborn=0,dust=0,marks=0,abs=0,braking=0,steps=0;
                var fraction=new float[4];
                int loose=0;
                Command input=default;
                while(v.s<course.length*2&&steps++<240*455){
                    if(steps%4==1)input=driver.Drive(Step*4);
                    int impacts=v.wallHits;float off=v.offTime;
                    v.Tick(input);
                    if(off==0&&v.offTime>0)Console.WriteLine($"Runoff {code} {v.spec.model.code} wet={water} s={v.s:F1} kph={v.Kmh:F1} angle={v.yawRate:F2} offset={v.d:F2} line={v.current.line:F2} demand={driver.desired*3.6f:F1}");
                    if(v.wallHits>impacts&&impacts==0)Console.WriteLine($"Contact {code} {v.spec.model.code} wet={water} s={v.s:F1} kph={v.Kmh:F1} temp={v.Temp:F1} wear={v.Wear:F3} demand={driver.desired:F2}");
                    if(steps%4!=0)continue;
                    if(v.absActive)abs++;
                    bool brakes=v.brake>.115f;
                    if(brakes)braking++;
                    for(int i=0;i<4;i++){
                        var w=v.wheels[i];
                        var t=w.tread;
                        bool hard=w.contact.type==Surface.Road||w.contact.type==Surface.Kerb;
                        if(v.Speed>2.7f&&w.load>270&&water==0&&hard){
                            fraction[i]+=Sat((w.skid-.37f)*1.8f)*27f/60;
                            if(fraction[i]>=1){
                                fraction[i]--;previous++;
                                if(brakes)pulse++;
                            }
                        }
                        if(t.smoke>.004f)newborn++;
                        bool soil=w.contact.type==Surface.Grass||w.contact.type==Surface.Gravel||w.contact.type==Surface.Sand;
                        if(soil)loose++;
                        if(t.dust>.004f){
                            dust++;
                            Check(soil&&w.load>335&&w.contact.film<.34f,code+" loose dry surface");
                            edges.WriteLine(FormattableString.Invariant($"{code},{v.spec.model.code},{water},{steps*Step:F2},{v.s:F2},{i},{w.contact.type},{v.Kmh:F1},{v.d:F2},{v.current.width:F2},{t.dust:F2}"));
                        }
                        if(t.print>.018f)marks++;
                    }
                }
                var label=code+" "+v.spec.model.code+" "+(water==1?"rain":"dry");
                Check(v.s>=course.length*2&&braking>500,label+" completed 2 laps");
                Check(newborn==0,label+" rolling race pace no false plume");
                Check(dust<=loose&&(water==0||dust==0),label+" ground coverage");
                if(v.outside>0||v.wallHits>0||v.offTime>0)Console.WriteLine($"Finish {label} s={v.s:F2} d={v.d:F2} width={v.current.width:F2} wheels={v.outside} walls={v.wallHits} off={v.offTime:F2} tyre={v.Temp:F1}°");
                Check(v.outside==0&&v.wallHits==0&&v.offTime==0,label+" remains in bounds at finish");
                data.WriteLine(FormattableString.Invariant($"{code},{v.spec.model.code},{braking/60f:F2},{abs/60f:F2},{previous},{pulse},{newborn},{dust},{marks},{water}"));
            }
        }
    }
}
