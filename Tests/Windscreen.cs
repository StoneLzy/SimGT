using System;
using static System.MathF;
using SimGT;
partial class Probe
{
    static void WiperLab(){
        passed=failed=0;const float dt=SMath.Step;
        int Strokes(float rate,float mph){
            WiperMotor w=default;
            float last=0,x=0;
            for(int j=0;j<60*240;j++){
                w.Move(dt,rate,mph);
                Check(w.Film>=0&&w.Film<=1&&w.Turns>=last&&w.Turns-last<.006f,"one motor increment");
                Check(Abs(x-w.Travel)<.0175f,"no angular jumps");
                x=w.Travel;last=w.Turns;
            }
            return (int)w.Turns;
        }
        int dry=Strokes(0,32),mist=Strokes(.16f,40),rain=Strokes(1,37),storm=Strokes(1.65f,32);
        Console.WriteLine($"Cycles per minute  dry {dry}, light {mist}, steady {rain}, storm {storm}");
        Check(dry==0&&mist>8&&mist<rain&&rain<storm&&storm<90,"four rate regimes");
        foreach(float delay in new[]{.12f,.31f,.5f,.91f,1.65f,5.77f}){
            WiperMotor w=default;w.Move(delay,1,13);float stop=Ceiling(w.Turns);
            float film=w.Film;w.Move(dt,0,28);
            Check(w.Film>film-.01f,"residual water at portal");
            for(int j=0;j<4*240;j++)w.Move(dt,0,25);
            Check(w.Parked&&w.Turns==stop&&w.Film<.02f&&w.Travel==0,"complete in-progress stroke before parking");
        }
        var road=Course("TK");
        var s=new Session(road,Setup.Factory(5),new Assists(),Discipline.Sprint,Sky.Storm,2,2,false,1);
        var e=s.player;
        float before=e.wipers.Turns;
        s.GridRain(2.66f);
        Check(s.time==0&&s.ticks==0&&e.wipers.Turns>before+3,"pre-race input independent of simulation");
        e.car.Reset(4755,0,0);
        for(int j=0;j<240*6;j++)s.StepOnce(new Command{brake=1});
        Check(e.wipers.Parked&&e.wipers.Film==0,"dry bore and park");
        e.car.Reset(5401,0,0);
        for(int j=0;j<240;j++)s.StepOnce(new Command{brake=1});
        Check(e.wipers.Film>.84f&&!e.wipers.Parked,"uncovered exit");
        Complete();
    }
}

