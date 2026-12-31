using System;
using SimGT;
using static SimGT.SMath;

// The transparent car is display-only: no entrant, tyres, collisions, inputs
// or score. Source samples and station clocks are the actual desktop traces.
internal sealed unsafe partial class Weekend
{
    internal GuideTrace Reference;
    BestLap recorder,personal;
    int freeSelection;
    internal bool FreeClock=>recorder!=null;
    internal float PersonalTime=>personal?.time??0;
    internal void FreeTiming(DriverBook book,int entryEnergy){
        Preferences=book.School;freeSelection=book.FreeReference;ShowReference=freeSelection!=0;
        int car=Run.player.car.spec.setup.car;var r=Run.road;
        personal=BestLap.Load(car,course,Run.sky,r.length,Run.period);
        recorder=new BestLap(car,course,Run.sky,r.length,Run.period);
        if(freeSelection>=2){
            var tune=Run.player.car.spec.setup.Copy();
            Reference=GuideTrace.Benchmark(r,tune,Run.sky,Run.period,entryEnergy>0?entryEnergy:-1,freeSelection-2);
        }
    }
    void RecordTrial(int prior){
        if(!FreeClock)return;
        var e=Run.player;
        if(Run.lapSerial!=prior){
            if(e.lastEligible && e.previous==Invalid.None && e.last>0 && e.last<538 && (personal==null || e.last<personal.time)){
                recorder.Finish(e.last);recorder.Store();
                // Only show a record the port could actually read back; a full
                // SD card must not replace an earlier verified lap.
                var copy=BestLap.Load(e.car.spec.setup.car,course,Run.sky,Run.road.length,Run.period);
                if(copy!=null)personal=copy;
            }
            recorder=new BestLap(e.car.spec.setup.car,course,Run.sky,Run.road.length,Run.period);
        }
        recorder.Add(e);
    }
    internal SchoolBook Preferences;
    internal bool ShowReference=true;
    internal void WriteReference(float* dst,float* player){
        dst[0]=0;var e=Run.player;var tape=Reference;var b=Preferences;var best=freeSelection==1?personal:null;
        if((tape==null&&best==null)||!ShowReference||Watching||SchoolReady||e.Guided||!e.started||Attempt?.Done==true)return;
        var road=Run.road;float clock=e.lapTime-(1-(float)carry)*Step;
        if(clock<0)return;
        float fade=1;
        if(b?.resetAtSector==true && (Attempt==null||Attempt.job.Lap)){
            float after=clock;
            if(e.sector>0){
                int gate=e.sector==1?road.sector1:road.sector2;
                after=clock-e.split1-(e.sector==1?0:e.split2);clock=(tape!=null?tape.TimeAt(gate):-best.Delta(gate,0))+after;
            }
            if(e.sector<2){float to=(e.sector==0?road.sector1:road.sector2)-road.Wrap(e.car.s);
                fade=Smooth(to/Math.Max(3,e.car.Speed*.21f));}
            if(e.sector>0)fade*=Smooth(after/.21f);
        }
        clock+=(b?.advance??3)*.1f;fade*=Smooth(((tape?.duration??best.time)-clock)/.22f);
        if(tape==null){
            if(!best.Read(clock,out var m))return;var v=m.pose;float* o=dst+1;
            float x=v.center.x-player[0],y=v.center.y-player[1],dz0=v.center.z-player[2];float d=MathF.Sqrt(x*x+y*y+dz0*dz0);
            fade*=Smooth((d-2.72f)/2.43f)*(1-Smooth((d-139)/99));if(fade<=.01f)return;
            dst[0]=fade;o[0]=v.center.x;o[1]=v.center.y;o[2]=v.center.z;o[3]=v.yaw;o[4]=v.pitch;o[5]=v.roll;o[10]=v.stopLight;o[39]=best.car;
            for(int i=0;i<4;i++){o[14+i]=v.wheelSpin[i];o[18+i]=v.wheelTurn[i];o[22+i]=v.heights[i];}return;
        }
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
