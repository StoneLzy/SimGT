using System;
using System.Text;
using SimGT;

// Layout shared with grid.h. The first 36 floats preserve the original
// single-car pose ABI. All entries use one shared simulation time.
internal sealed unsafe class Weekend
{
    internal const int Stride=40, Timing=8*Stride, Size=Timing+5;
    internal readonly Session Run;
    internal readonly FrameSampler[] samples;
    internal readonly int[] model;
    double remaining,carry;
    internal int Steps {get; private set;}
    internal static string[][] ReadGrid(byte[] data)
    {
        var rows=Encoding.ASCII.GetString(data).Split('\n',StringSplitOptions.RemoveEmptyEntries);
        var result=new string[rows.Length][];
        for(int i=0;i<rows.Length;i++) result[i]=rows[i].TrimEnd('\r').Split('\t');
        return result;
    }

    internal Weekend(Road road,int id,string[][] grid,bool demo,int mode=0,int laps=1)
    {
        var kind=mode==1 ? Discipline.Sprint : mode==2 ? Discipline.TimeTrial : Discipline.Free;
        Run=new Session(road,Setup.Factory(id),new Assists(),kind,Sky.Day,laps,3,demo:demo,
                        entries:kind==Discipline.Sprint ? 8 : 1);
        // Same stage duration and split at the green light as Competition.Tick.
        remaining=Run.FreeRun ? 0 : Run.TimeTrial ? 1.85 : 3.27;
        samples=new FrameSampler[Run.field.Length];
        model=new int[samples.Length];
        for(int i=0;i<samples.Length;i++){
            var entry=Run.field[i];
            model[i]=Array.FindIndex(grid,r=>r[0]==entry.car.spec.model.file);
            if(model[i]<0 || entry.name!=grid[i][2]) throw new InvalidOperationException("Grid asset mismatch");
            samples[i]=new FrameSampler();
        }
        Capture(true);
    }
    void Capture(bool cut=false)
    {
        for(int i=0;i<samples.Length;i++) samples[i].Capture(Run.field[i],cut);
    }

    internal void Update(int action,float seconds,Command input)
    {
        Steps=0;
        if(action==0 || Run.Classified) return;
        if(Run.Ended){
            // Score every remaining car without moving the finish camera.
            Run.Classify(12);
            return;
        }
        if(action==4 && !Run.demo && remaining<=0){
            Run.Reposition(Run.player);
            samples[0].Capture(Run.player,true);
            carry=0;
        }
        double dt=Math.Clamp(seconds,0,SMath.MaxFrame);
        if(remaining>0){
            double stage=Math.Min(remaining,dt);
            if(!Run.OpenLaps && stage>0) Run.StageControls(input,(float)stage);
            remaining-=stage;
            dt-=stage;
            Capture(true);
        }
        carry+=dt*240;
        int ticks=(int)carry;
        carry-=ticks;
        for(int j=0;j<ticks && !Run.Ended;j++){
            Run.StepOnce(input);
            Steps++;
            Capture();
        }
        if(Run.Ended) carry=1;
    }
    internal void Write(float* p)
    {
        for(int i=0;i<samples.Length;i++){
            var e=Run.field[i];
            float* q=p+Stride*i;
            samples[i].Sample(q,(float)carry);
            q[13]=e.completed; // Scoring continues after the player camera freezes.
            q[36]=e.rank;q[37]=e.finish;q[38]=e.penalty;q[39]=model[i];
        }
        p[Timing]=samples.Length;
        p[Timing+1]=(float)remaining;
        p[Timing+2]=Run.Classified?2:Run.Ended?1:0;
        p[Timing+3]=Run.OpenLaps?0:Run.laps;
        p[Timing+4]=Run.Finishers;
    }
}
