using System;
using SimGT;
using static System.MathF;

// Desktop test only. Use one run of the actual AI as a common input.
// At 0:24 on lap one the turn rate is nearly constant. Compare the change
// in boom lag between adjacent images, in degrees, for several cadences.
internal static unsafe class MotionTest
{
    internal static int Check(Session run)
    {
        const int count = 6700;
        var yaw = new float[count];
        var lap = new float[count];
        var lag = new float[count];
        var sampler = new FrameSampler();
        float* p = stackalloc float[FrameSampler.Count];
        var cmd = new Command {analog=true};
        int wraps = 0;
        for (int i=0; i<count; i++)
        {
            if (i>0) run.StepOnce(cmd);
            sampler.Capture(run.player,i==0);
            var v = run.player.car;
            yaw[i] = v.yaw;
            lap[i] = run.player.lapTime;
            sampler.Sample(p,0);
            lag[i] = p[FrameSampler.Lag];
            if (i==0) continue;
            sampler.Sample(p,.5f);
            float turn = SMath.WrapAngle(yaw[i]-yaw[i-1]);
            if (Abs(yaw[i]-yaw[i-1]) > PI) wraps++;
            if (Abs(SMath.WrapAngle(p[3]-yaw[i-1])-turn*.5f)>.00001f || p[11]!=lap[i])
                throw new Exception("Incorrect yaw or lap transition");
            for (int w=0;w<4;w++)
                if (Abs(SMath.WrapAngle(p[14+w]-v.wheels[w].angle)) > 1.6f)
                    throw new Exception("Wheel spin discontinuity");
        }
        if (wraps==0 || lap[count-1]<24.25f) throw new Exception("Expected bend missing");
        run.Reposition(run.player);
        sampler.Capture(run.player);
        sampler.Sample(p,.5f);
        if (p[FrameSampler.Lag]!=0 || p[0]!=run.player.car.Mid.x || p[2]!=run.player.car.Mid.z)
            throw new Exception("Smearing across recovery");
        (float oldPeak,float newPeak) Measure(params int[] ticks)
        {
            int n=0, frames=0;
            float prior=0, peak=0, nextPeak=0, heading=yaw[0], prev=0;
            for (int i=0;i<count;)
            {
                int span=ticks[n++%ticks.Length];
                // 0.2.0 displayed the previous physics result using the
                // NEXT time interval as its heading filter duration.
                float delta=yaw[i]-heading;
                heading+=Atan2(Sin(delta),Cos(delta))*(1-Exp(-9f*span/240f));
                float old=SMath.WrapAngle(yaw[i]-heading)/SMath.Rad;
                if (lap[i]>23.95f && lap[i]<24.25f && frames++>0)
                {
                    peak=Max(peak,Abs(old-prior));
                    nextPeak=Max(nextPeak,Abs(lag[i]-prev));
                }
                prev=lag[i]; prior=old;
                i+=span;
            }
            if (frames<8) throw new Exception("Too few samples");
            Console.WriteLine(FormattableString.Invariant(
                $"ticks={string.Join('/',ticks)} samples={frames} old={peak:F4} new={nextPeak:F4} deg"));
            return (peak,nextPeak);
        }
        var smooth30=Measure(8);
        var smooth40=Measure(6);
        var smooth60=Measure(4);
        var uneven60=Measure(3,5);
        var uneven40=Measure(4,8);
        var uneven30=Measure(4,12);
        if (smooth30.oldPeak>.05f || smooth40.oldPeak>.05f || smooth60.oldPeak>.05f ||
            uneven40.oldPeak<.5f || uneven60.oldPeak<.25f || uneven30.oldPeak<1f ||
            uneven40.newPeak>.06f || uneven60.newPeak>.06f || uneven30.newPeak>.07f ||
            smooth30.newPeak>.06f || smooth40.newPeak>.06f || smooth60.newPeak>.06f)
            throw new Exception("Unexpected chase response");
        Console.WriteLine("Chase test passed, including wrap, step interpolation and reset.");
        return 0;
    }
}
