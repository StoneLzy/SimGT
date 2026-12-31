using System;
using SimGT;

// Fixed offsets consumed by instruments.h. Pull the same wheel sensors,
// forecasts and assistance indicators as Dashboard, Cluster and WeatherStation.
internal sealed unsafe partial class Weekend
{
    internal const int Instruments=CareerInfo+10, Radar=Instruments+54, MapPoints=25;
    readonly float[] echo=new float[MapPoints*MapPoints];
    float lastSweep=-1;
    void InstrumentsFrame(float* d){
        var e=Run.player;
        var v=e.car;
        var spec=v.spec;
        var m=spec.model;
        float film=0;
        for(int i=0;i<4;i++){
            var w=v.wheels[i];
            d[i*4]=w.temperature;d[i*4+1]=w.livePressure;d[i*4+2]=w.wear;d[i*4+3]=w.brakeHeat;
            film+=w.contact.Saturation*.25f;
        }
        d[16]=spec.limit;d[17]=ClubGame.SteeringInput(v);
        d[18]=v.Remaining;d[19]=Run.constantSupplies?1:0;
        d[20]=v.absActive?1:0;d[21]=v.tcActive?1:0;d[22]=v.espActive?1:0;
        d[23]=(v.aids.abs?1:0)|(v.aids.tc>0?2:0)|(v.aids.stability>0?4:0);
        d[24]=m.drive==SimGT.Drive.AWD?MathF.Abs(v.DriveTorque)>12?Math.Clamp(v.coupling.share,0,1):-2:-1;
        d[25]=m.Electric?v.battery.NetKW:0;
        int marks=ClubGame.DialMarks(v);
        float revs=ClubGame.DialReading(v,marks*1000);
        d[26]=revs/(marks*1000);
        d[27]=m.eCVT?1:0;d[28]=e.markedBest;d[29]=e.last;
        var position=v.Mid;
        d[30]=film;d[31]=(int)Run.Forecast(e,Run.time+15,position.x,position.z);
        d[32]=e.started?1:0;d[33]=v.handbrake;
        d[34]=v.Forward.x;d[35]=v.Forward.z;
        d[36]=Run.mode==Discipline.TimeTrial?1:0;
        d[37]=e.invalid!=Invalid.None && e.clock-e.incidentAt<2.08f?(int)e.invalid:0;
        for(int j=0;j<4;j++){
            var w=Weather.At(Run.sky,Run.time+ClubGame.PredictionDelta[j],Run.road.Temperate,Run.period,position.x,position.z);
            d[38+j]=ClubGame.NowCast(w) switch {
                "Storm"=>6,"Rain"=>5,"Overcast"=>4,"Cloud"=>3,"Moon"=>2,"Sunset"=>1,_=>0
            };
        }
        d[42]=Run.GreenClock;d[43]=v.brake;d[44]=ClubGame.ManualPedals(Run)?v.requestedThrottle:v.throttle;
        d[45]=e.penalty;d[46]=Run.ComputerDriver?1:0;d[47]=ClubGame.ShiftFlash(v,revs,Run.time);
        var compound=Compound.All[(int)v.tyre];
        d[48]=marks;d[49]=ClubGame.LeastTread(v);
        d[50]=compound.Low;d[51]=compound.High;d[52]=compound.window;
        d[53]=m.Turbo||v.spec.setup.turbo>0?v.boost:-1;
        if(ClubGame.EchoDue(Run.time,lastSweep)){
            lastSweep=Run.time;
            const int half=MapPoints-1;
            float scale=ClubGame.Ranges[0]/(half-1);
            if(!ClubGame.SampleEcho(Run.sky,lastSweep,position.x,position.z,scale,half,MapPoints,echo))
                Array.Fill(echo,Weather.Rate(Run.sky,lastSweep));
        }
        echo.AsSpan().CopyTo(new Span<float>(d+(Radar-Instruments),echo.Length));
    }
}
