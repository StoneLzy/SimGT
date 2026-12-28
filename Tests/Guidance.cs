using System;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    // Use exactly the same inputs and physical model on both sides. The AI
    // never drives the test car and never supplies a target steering input.
    static void Guidance(){
        var fuji=Course("FJ");
        var tc=Course("TC");
        var gas=new Command{throttle=1,analog=true,directThrottle=true,directBrake=true};
        Session Run(Road road,int turn,int slow,Sky sky=Sky.Day,int rivals=0){
            var aids=new Assists{corner=turn,slowing=slow};
            return new Session(road,Setup.Factory(2),aids,rivals==0?Discipline.TimeTrial:Discipline.Sprint,sky,3,2,false,rivals+1);
        }
        bool Clear(Session r)=>r.TurnAssist==0&&r.LiftAssist==0&&r.BrakeAssist==0;
        float Entry(int level,Sky sky,out float start){
            var race=Run(fuji,0,level,sky);
            var v=race.player.car;
            v.Reset(190,0,57);
            float maxCut=0,maxBrake=0;
            start=0;
            while(v.s<657&&race.time<15){
                race.StepOnce(gas);
                if(start==0&&race.LiftAssist>.01f)start=v.s;
                maxCut=Max(maxCut,race.LiftAssist);
                maxBrake=Max(maxBrake,race.BrakeAssist);
            }
            Console.WriteLine($"Fuji R34 {sky,-6} level {level}: lift {start,6:F1} m, entry {v.Kmh,6:F1} km/h, peak brake {maxBrake:P1}");
            Check(v.s>=657&&v.wallHits==0&&v.outside==0,"reached Fuji brake marker cleanly");
            Check(level==0?maxCut==0:maxCut>.44f,"lift profile");
            Check(level<2?maxBrake==0:maxBrake>.1f&&maxBrake<=.47f,"partial brake only");
            return v.Kmh;
        }
        float free=Entry(0,Sky.Day,out _),lift=Entry(1,Sky.Day,out _);
        float mid=Entry(2,Sky.Day,out float dry),strong=Entry(3,Sky.Day,out _);
        float wet=Entry(2,Sky.Rain,out float rain),storm=Entry(2,Sky.Storm,out float downpour);
        Check(free>lift+4&&lift>mid+7&&mid>strong+5,"four distinct speed interventions");
        Check(strong>125,"driver still has to brake for the hairpin");
        Check(rain<dry-40&&downpour<rain-25&&wet<mid&&storm<wet,"wet surface brings the lift point forward");

        var line=Run(fuji,0,0);
        var rainLine=Run(fuji,0,0,Sky.Rain);
        float straight=line.LineTarget(80,60,line.LineGrip,out float coast);
        float marker=line.LineTarget(600,60,line.LineGrip,out float braking);
        float rainy=rainLine.LineTarget(600,60,rainLine.LineGrip,out float wetBraking);
        Console.WriteLine($"Fuji line dry {straight*3.6f:F1} / {marker*3.6f:F1}, rain {rainy*3.6f:F1} km/h, braking mask {coast:F2}/{braking:F2}/{wetBraking:F2}");
        Check(coast<.05f&&braking>.9f&&marker<straight,"an open straight does not show a braking zone at top speed");
        Check(rainy<marker&&wetBraking>.9f,"rain-adjusted braking line");

        float Lateral(int level,float station,float axis){
            var race=Run(tc,level,0);
            var v=race.player.car;
            v.Reset(station,0,13.5f);
            var input=gas;input.throttle=.145f;input.steer=axis;
            float trim=0,peak=0;
            for(int tick=0;tick<600;tick++){
                race.StepOnce(input);
                trim+=race.TurnAssist*Step;
                peak=Max(peak,Abs(race.TurnAssist));
            }
            Console.WriteLine($"Tsukuba {station} m stick {axis,5:F2} level {level}: lateral {v.d,6:F2} m, peak trim {peak/Rad:F2} deg");
            Check(peak<2.01f*Rad&&(level==0?trim==0:peak>.001f),"limited steering contribution");
            Check(race.BrakeAssist==0&&race.LiftAssist==0,"steering alone never touches pedals");
            return Abs(v.d);
        }
        foreach(var pair in new[]{(196f,.16f),(586f,-.24f),(196f,.32f)}){
            float baseline=Lateral(0,pair.Item1,pair.Item2),prior=baseline;
            for(int level=1;level<=3;level++){
                float error=Lateral(level,pair.Item1,pair.Item2);
                Check(error<prior,"turn correction progressively reduces lateral error");
                prior=error;
            }
            Check(prior<.66f*baseline,"both left and right steering errors reduced");
        }

        var wheel=Run(tc,3,0);
        wheel.player.car.Reset(205,0,14);
        var input=gas;input.steer=.16f;
        for(int t=0;t<45;t++)wheel.StepOnce(input);
        Check(wheel.TurnAssist>.005f,"driver initiated turn");
        input.steer=-.1f;wheel.StepOnce(input);
        Check(Clear(wheel),"opposite steering overrides immediately");
        input.steer=1;wheel.StepOnce(input);
        Check(Clear(wheel),"full analog lock overrides immediately");
        input.analog=false;
        for(int t=0;t<25;t++)wheel.StepOnce(input);
        Check(wheel.TurnAssist<0,"keyboard gently reduces excessive lock");
        input.steer=0;wheel.StepOnce(input);
        Check(wheel.TurnAssist>=0,"key release cannot apply counter-lock");
        for(int t=0;t<80;t++)wheel.StepOnce(input);
        Check(Clear(wheel),"no held steering after release");

        var brake=Run(fuji,3,3);
        brake.player.car.Reset(578,0,60);
        for(int t=0;t<72;t++)brake.StepOnce(gas);
        Check(brake.BrakeAssist>.2f,"brake aid active before override");
        var manual=gas;manual.throttle=0;manual.brake=.9f;
        brake.StepOnce(manual);
        Check(brake.BrakeAssist==0&&brake.player.car.brake==.9f,"never weakens manual braking");
        brake.StepOnce(gas);
        Check(Clear(brake)&&brake.player.car.requestedThrottle==1,"lift and re-apply to pass");
        manual.brake=0;
        for(int t=0;t<30;t++)brake.StepOnce(manual);
        Check(brake.BrakeAssist>.1f,"re-arms on pedal release");
        brake.player.car.aids.slowing=0;brake.StepOnce(gas);
        Check(Clear(brake),"switching aids off clears residual pressure");

        var full=Run(tc,3,3);
        var stock=Run(tc,0,0);
        full.guidanceLocked=true;
        foreach(var r in new[]{full,stock})r.player.car.Reset(80,0,51);
        bool exact=true;
        for(int t=0;t<650;t++){
            input=gas;input.steer=t>460?.25f:0;
            full.StepOnce(input);stock.StepOnce(input);
            var a=full.player.car;var b=stock.player.car;
            exact&=Clear(full)&&Clear(stock)&&a.s==b.s&&a.d==b.d&&a.steer==b.steer&&a.Speed==b.Speed;
        }
        Check(exact&&full.player.car.aids.corner==3,"licence lock identical to disabled without mutating settings");
        var handsOff=Run(tc,3,3);handsOff.player.car.Reset(198,0,12);
        bool inert=true;
        for(int i=0;i<430;i++){
            handsOff.StepOnce(gas);inert&=handsOff.TurnAssist==0;
        }
        Check(inert,"no hands-free steering");

        void Bypass(string label,Action<Session> configure,Command c){
            Session race=Run(tc,3,3);race.player.car.Reset(190,0,42);
            configure(race);
            race.StepOnce(c);
            Check(Clear(race),label);
        }
        Bypass("reverse",r=>r.player.car.gear=0,default);
        Bypass("wrong way",r=>r.player.wrongWay=true,gas);
        Bypass("airborne",r=>r.player.car.airborne=.2f,gas);
        Bypass("off track",r=>r.player.car.outside=4,gas);
        Bypass("recovery",r=>r.player.cooldown=.3f,gas);
        Bypass("impact",r=>r.player.car.impact=3,gas);
        Bypass("pit booking",r=>{r.Request();r.player.car.Reset(tc.entry-15,0,63);},gas);
        Bypass("open pit approach",r=>{
            float s=tc.entryOpen+2;
            r.player.car.Reset(s,tc.side*(tc.At(s).width-.31f),63);
        },gas);
        Bypass("drift",r=>{},new Command{throttle=1,handbrake=1});
        Bypass("inspection driver",r=>{},new Command{throttle=1,autoDriver=true});

        // Re-apply the same physical state at each sample. Only the guide's
        // own history can change its output, so tyre, chassis and driver
        // corrections cannot mask a spurious intervention during recovery.
        var slide=Run(fuji,0,3);
        var catchTurn=Run(tc,3,0);
        var stick=gas;stick.steer=.16f;
        void Sample(Session s,Command c,float degrees,bool yawOnly=false){
            var v=s.player.car;
            if(s==slide)v.Reset(578,0,60);
            else v.Reset(205,0,14);
            float lateral=Tan(degrees*Rad)*v.vf;
            if(yawOnly)v.yawRate=-lateral/v.spec.rear;
            else{v.vr=lateral;v.velocity+=v.Right*lateral;}
            s.StepOnce(c);
        }
        for(int t=0;t<90;t++){Sample(slide,gas,0);Sample(catchTurn,stick,0);}
        float fullBrake=slide.BrakeAssist,fullTrim=catchTurn.TurnAssist;
        Sample(slide,gas,-6);
        for(int t=0;t<30;t++)Sample(catchTurn,stick,6);
        float partial=slide.BrakeAssist/fullBrake;
        Check(fullBrake>.19f&&partial>.46f&&partial<.54f&&Abs(slide.LiftAssist-partial)<.01f,
            "six degrees of slip fades lift and extra brake together");
        Check(fullTrim>.005f&&catchTurn.TurnAssist>fullTrim*.33f&&catchTurn.TurnAssist<fullTrim*.67f,
            "steering also yields progressively as the rear slides");
        Sample(slide,gas,-8.1f);
        Sample(catchTurn,stick,8.1f,true);
        Check(Clear(slide)&&Clear(catchTurn)&&slide.player.car.requestedThrottle==1,
            "a sliding rear axle releases all guidance even at zero centre sideslip");
        bool holding=true;
        for(int k=0;k<99;k++){
            float angle=k==38?4.2f:0;
            Sample(slide,gas,angle);Sample(catchTurn,stick,-angle);
            holding&=Clear(slide)&&Clear(catchTurn);
        }
        Check(holding,"a direction change restarts the quarter-second recovery hold");
        Sample(slide,gas,0);Sample(catchTurn,stick,0);
        float resumed=slide.BrakeAssist;
        Check(resumed>0&&resumed<.002f&&catchTurn.TurnAssist>0&&catchTurn.TurnAssist<.0011f,
            "fresh preview with gradual torque and steering after recovery");
        for(int t=0;t<90;t++)Sample(slide,gas,0);
        Check(Abs(slide.BrakeAssist-fullBrake)<.01f,"normal braking restored after settling");
        var pull=gas;pull.handbrake=1;
        Sample(slide,pull,0);
        manual.brake=.87f;
        for(int t=0;t<38;t++)Sample(slide,manual,0);
        Check(Clear(slide)&&slide.player.car.brake==manual.brake,
            "handbrake release keeps manual pedal authority while re-centering");
        Console.WriteLine($"Rear slide 0° / 6° / 8.1° BRAKE {fullBrake:P1} / {fullBrake*partial:P1} / 0%, first after 250 ms {resumed:P3}");

        float Traffic(int level,float offset,float pace){
            var race=Run(fuji,0,level,Sky.Day,1);
            race.player.car.Reset(22,0,41);
            race.field[1].car.Reset(43,offset,pace);
            for(int i=0;i<40;i++)race.StepOnce(gas);
            return race.BrakeAssist;
        }
        Check(Traffic(3,0,19)>.1f&&Traffic(2,0,19)==0,"closing traffic on strongest setting only");
        Check(Traffic(3,3,19)==0&&Traffic(3,0,41)==0,"passing or matching speed does not brake");
        GuidanceGrid();
        Complete();
    }

    // Also exercise every registered chassis and circuit. Rotate through
    // dry, wet and evolving conditions with different mechanical aids.
    static void GuidanceGrid(){
        var conditions=new[]{Sky.Day,Sky.Rain,Sky.Storm,Sky.Clearing,Sky.Dynamic};
        int cases=0;float maxTurn=0,maxBrake=0;
        foreach(string code in Tracks.Code){
            var road=Course(code);
            for(int car=0;car<Model.All.Length;car++){
                var t=Setup.Factory(car);
                var sky=conditions[(car+road.length)%conditions.Length];
                if(Weather.StartWet(sky)&&car%2==1)t.tyre=(int)Tyre.Rain;
                if(car%3==0){t.arches=2;t.strut=2;t.ride=-54;t.sectionF=15;t.NormaliseBody();}
                var aids=new Assists{corner=3,slowing=3,abs=car%3>0,steer=car%4};
                var race=new Session(road,t,aids,Discipline.TimeTrial,sky,1,2);
                var v=race.player.car;var pace=race.player.ai.pace;
                float best=0,start=0;
                for(int s=0;s<road.length;s+=7){
                    if(Abs(road.Signed(s))<120)continue;
                    float entry=pace.At(s);
                    float score=(entry-pace.At(s+34))*Min(1,entry/37);
                    if(score>best){best=score;start=s;}
                }
                v.Reset(start,0,Min(84,pace.At(start)*1.15f+3));
                bool safe=true;
                var cmd=new Command{analog=true,directBrake=true,directThrottle=true,throttle=1};
                for(int tick=0;tick<192;tick++){
                    cmd.steer=.21f*Sign(v.current.k);
                    if(tick>=150){cmd.brake=.81f;cmd.throttle=0;}
                    race.StepOnce(cmd);
                    safe&=float.IsFinite(v.Speed+v.steer+v.brake+race.TurnAssist+race.LiftAssist)&&
                        race.BrakeAssist<=.47001f&&Abs(race.TurnAssist)<=.0351f&&
                        v.brake>=cmd.brake&&v.requestedThrottle<=cmd.throttle+.0001f;
                    maxTurn=Max(maxTurn,Abs(race.TurnAssist));
                    maxBrake=Max(maxBrake,race.BrakeAssist);
                }
                Check(safe,$"bounded assistance {code} {Model.All[car].file} {sky}");
                cases++;
            }
        }
        Console.WriteLine($"Grid {cases} scenarios, {cases*192} steps, peak trim {maxTurn/Rad:F3} deg, peak pressure {maxBrake:P2}");
    }
}
