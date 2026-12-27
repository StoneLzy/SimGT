using System;
using System.IO;
using static System.MathF;
using SimGT;

partial class Probe
{
    // A full flying lap with the live suspension solver. Check the load
    // on each axle, allowing individual inside wheels to lift on a kerb.
    static void Relief(string code)
    {
        passed=failed=0;
        var road=Course(code);
        // Compare grade to the derivative of this track's own centreline.
        // Pitch is a dynamic response to tyre loads and is measured separately.
        float minGrade=0,maxGrade=0,worstGrade=0;
        for(int n=0;n<road.length;n++){
            Sample a=road.At(n);
            float grade=(road.At(n+1).height-road.At(n-1).height)*.5f;
            worstGrade=Max(worstGrade,Abs(grade-a.grade));
            minGrade=Min(minGrade,grade);maxGrade=Max(maxGrade,grade);
        }
        Console.WriteLine($"{code} centreline grade {minGrade*100:F3}..{maxGrade*100:F3}%  max derivative error {worstGrade*100:F5} pp");
        Check(worstGrade<.00004f,code+" longitudinal grade matches elevation");
        using var csv=new StreamWriter($".work/logs/Relief-{code}.csv");
        csv.WriteLine("car,sky,time,station,speed,height,centrelineGrade,bodyPitch,travel,front,rear,bodyload,offset,roll,target,yaw,steer,lateral,slip,axleGrade,contactGrade,frontTravel,rearTravel");
        foreach(int id in new[]{0,5,Array.FindIndex(Model.All,m=>m.file=="Hybrid")})
        foreach(Sky sky in new[]{Sky.Day,Sky.Storm}){
            var setup=Setup.Factory(id);
            if(sky==Sky.Storm)setup.tyre=(int)Tyre.Rain;
            var run=new Session(road,setup,new Assists(),Discipline.TimeTrial,sky,1,3,true);
            var me=run.player;var v=me.car;
            float speed=0,top=0,bottom=0,peak=0,low=99,high=0,worst=99,location=0;
            int lost=0,maxLost=0,hits=0;
            float banked=0,straight=0,deflection=0;
            double pitchSquare=0,compressionSquare=0;
            float peakPitchError=0;
            int support=0;
            int turns=0,flat=0;
            for(int i=0;i<240*440&&me.completed==0;i++){
                run.StepOnce(default);
                if(!me.started||i<90)continue;
                if(v.wallHits>hits){
                    Console.WriteLine($"Contact {v.s:F0}m, offset {v.d:F1}m, speed {v.Kmh:F1}, yaw {v.yaw-v.current.t.Angle:F2}, target {me.ai.desired*3.6:F1}");
                    hits=v.wallHits;
                }
                float travel=0;
                foreach(var w in v.wheels)travel=Max(travel,Abs(w.travel));
                float front=(v.wheels[0].loadRatio+v.wheels[1].loadRatio)*.5f;
                float rear=(v.wheels[2].loadRatio+v.wheels[3].loadRatio)*.5f;
                float total=(front+rear)*.5f;
                lost=Min(front,rear)<.03f?lost+1:0;maxLost=Math.Max(maxLost,lost);
                if(total<low){low=total;location=v.s;}
                high=Max(high,total);worst=Min(worst,Min(front,rear));
                peak=Max(peak,travel);speed=Max(speed,v.Kmh);
                bottom=Min(bottom,v.pitch);top=Max(top,v.pitch);
                // Compare actual sprung attitude with the two axle planes.
                // The tracked sprung-to-axle error includes braking dive and
                // acceleration squat. The second error is the tyre deflection.
                var w0=v.wheels[0];var w1=v.wheels[1];var w2=v.wheels[2];var w3=v.wheels[3];
                float halfBase=.5f/(w0.z-w2.z);
                float axleGrade=(w0.y+w1.y-w2.y-w3.y)*halfBase;
                float contactGrade=(w0.contact.h+w1.contact.h-w2.contact.h-w3.contact.h)*halfBase;
                if(Min(front,rear)>.15f){
                    float p=Atan(v.pitch)-Atan(axleGrade);
                    float radial=Atan(axleGrade)-Atan(contactGrade);
                    pitchSquare+=p*p;compressionSquare+=radial*radial;
                    peakPitchError=Max(peakPitchError,Abs(p));
                    support++;
                }
                if(road.Superspeedway){
                    float degrees=Atan(v.roll)/SMath.Rad;
                    if(v.s>811&&v.s<1300||v.s>2740&&v.s<3200){
                        banked+=degrees;turns++;
                        deflection=Max(deflection,Abs(degrees-31));
                    }else if(v.s>1750&&v.s<2200){straight+=degrees;flat++;}
                }
                if(i%12==0)csv.WriteLine(FormattableString.Invariant($"{v.spec.model.code},{sky},{run.time:F2},{v.s:F2},{v.Kmh:F2},{v.current.height:F2},{v.current.grade:F4},{v.pitch:F4},{travel:F4},{front:F3},{rear:F3},{total:F3},{v.d:F2},{Atan(v.roll)/SMath.Rad:F2},{me.ai.desired*3.6:F1},{SMath.WrapAngle(v.yaw-v.current.t.Angle)/SMath.Rad:F2},{v.steer:F3},{v.lateralG:F2},{v.skid:F2},{axleGrade:F5},{contactGrade:F5},{(w0.travel+w1.travel)*.5f:F5},{(w2.travel+w3.travel)*.5f:F5}"));
            }
            string label=$"{v.spec.model.code} {sky}";
            Console.WriteLine($"{label} {run.time:F1}s {speed:F1}km/h pitch {Atan(bottom)/SMath.Rad:F2}..{Atan(top)/SMath.Rad:F2}° travel {1000*peak:F1}mm low {low:F2}@{location:F0} max {high:F2}, axle {worst:F2}, unloaded {maxLost} ticks, {v.wallHits} hits, resets {me.resets}");
            float pitchRms=Sqrt((float)(pitchSquare/Max(1,support)))/SMath.Rad;
            float tyreRms=Sqrt((float)(compressionSquare/Max(1,support)))/SMath.Rad;
            Console.WriteLine($"{label} body/axle RMS {pitchRms:F3}°, axle/contact RMS {tyreRms:F3}°, max {peakPitchError/SMath.Rad:F3}°");
            Check(support>100&&pitchRms<1.48f&&tyreRms<.7f&&peakPitchError<5*SMath.Rad,label+" suspension follows local axle profile");
            Check(me.completed==1&&me.resets==0&&v.wallHits==0,label+" completes clean");
            Check(float.IsFinite(peak)&&peak<.2f&&low>.18f&&maxLost<7,label+" follows road");
            if(road.Superspeedway){
                Console.WriteLine($"{label} bank {banked/turns:F2}°, back straight {straight/flat:F2}°, peak roll deviation {deflection:F2}°");
                Check(turns>100&&flat>100&&deflection<6&&Abs(banked/turns-31)<4.1f&&Abs(straight/flat-3)<1.8f,label+" follows 31° and 3° slopes");
            }
        }
        csv.Flush();Complete();
    }
}
