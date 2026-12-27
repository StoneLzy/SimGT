using System;
using static System.MathF;
using static SimGT.SMath;
using SimGT;
partial class Probe
{
    static void KerbDrive(){
        foreach(string code in Tracks.Code)foreach(int id in new[]{2,5}){
            var r=Course(code);
            var s=new Session(r,Setup.Factory(id),new Assists(),Discipline.TimeTrial,Sky.Day,1,3,false);
            Command cmd=default;var pilot=s.player;
            int steps=0,start=0,best=0,contacts=0;
            float first=0,max=0,where=0,speed=0;
            for(int j=0;j<240*320&&pilot.completed==0;j++){
                if((s.ticks&3)==0)cmd=pilot.ai.Race(4*SMath.Step,pilot,s.field);
                s.StepOnce(cmd);
                var v=pilot.car;
                if(!pilot.started||v.s<130||v.s>r.length-150)continue;
                var c=ContactSound.Capture(v);
                if(c.weights==0){steps=0;continue;}
                if(steps==0){start=j;first=v.s;}
                steps++;contacts++;
                max=Max(max,ContactSound.Part(c.surface,0));
                if(steps>best){best=steps;where=first;speed=v.Kmh;}
                for(int i=0;i<4;i++){
                    var w=v.wheels[i];
                    bool on=ContactSound.Part(c.weights,i*8)>0;
                    if(on)Check(w.grounded&&w.contact.kerb>0&&Abs(c.metres+8*ContactSound.Part(c.offsets,i*8)-4-w.contact.station)<.018f,code+" wheel registration");
                }
            }
            Console.WriteLine($"{code} {id} total {contacts/240f:F3}s longest {best/240f:F3}s at {where:F0} m speed {speed:F0} km/h, peak {max:F3}");
        }
        Complete();
    }
}
