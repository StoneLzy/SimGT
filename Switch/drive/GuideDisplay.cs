using System;
using SimGT;
using static SimGT.SMath;

// The transparent car is display-only: no entrant, tyres, collisions, inputs
// or score. Source samples and station clocks are the actual desktop traces.
internal sealed unsafe partial class Weekend
{
    internal GuideTrace Reference;
    internal SchoolBook Preferences;
    internal bool ShowReference=true;
    internal void WriteReference(float* dst,float* player){
        dst[0]=0;var e=Run.player;var tape=Reference;var b=Preferences;
        if(tape==null||!ShowReference||Watching||SchoolReady||e.Guided||!e.started||Attempt?.Done==true)return;
        var road=Run.road;float clock=e.lapTime-(1-(float)carry)*Step;
        if(clock<0)return;
        float fade=1;
        if(b?.resetAtSector==true && (Attempt==null||Attempt.job.Lap)){
            float after=clock;
            if(e.sector>0){
                int gate=e.sector==1?road.sector1:road.sector2;
                after=clock-e.split1-(e.sector==1?0:e.split2);clock=tape.TimeAt(gate)+after;
            }
            if(e.sector<2){float to=(e.sector==0?road.sector1:road.sector2)-road.Wrap(e.car.s);
                fade=Smooth(to/Math.Max(3,e.car.Speed*.21f));}
            if(e.sector>0)fade*=Smooth(after/.21f);
        }
        clock+=(b?.advance??3)*.1f;fade*=Smooth((tape.duration-clock)/.22f);
        if(!tape.Pair(clock,out var a,out var z,out float w,out V2 offset,out float rise))return;
        float* p=dst+1;
        var center=a.centre+(z.centre-a.centre)*w+offset;
        p[0]=center.x;p[1]=Lerp(a.y,z.y,w)+rise;p[2]=center.z;
        var dx=p[0]-player[0];var dy=p[1]-player[1];var dz=p[2]-player[2];
        float distance=MathF.Sqrt(dx*dx+dy*dy+dz*dz);
        fade*=Smooth((distance-2.72f)/2.43f)*(1-Smooth((distance-139)/99));
        if(fade<=.01f)return;
        dst[0]=fade;p[3]=a.yaw+WrapAngle(z.yaw-a.yaw)*w;p[4]=Lerp(a.pitch,z.pitch,w);p[5]=Lerp(a.roll,z.roll,w);
        p[10]=Lerp(a.stop,z.stop,w);p[39]=e.car.spec.setup.car;
        void Wheel(int n,TraceWheel left,TraceWheel right){
            float travel=(z.clock-a.clock)*right.omega;
            p[14+n]=left.spin+(travel+WrapAngle(right.spin-left.spin-travel))*w;
            p[18+n]=Lerp(left.steer,right.steer,w);p[22+n]=Lerp(left.height,right.height,w);
        }
        Wheel(0,a.fl,z.fl);Wheel(1,a.fr,z.fr);Wheel(2,a.rl,z.rl);Wheel(3,a.rr,z.rr);
    }
}
