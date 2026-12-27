using System;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using SimGT;
partial class Probe
{
    // Fixed course/vehicle/weather matrix; difficulty rotates independently
    // of drivetrain. Include the classification phase after the watched car.
    static void Grid(string[] args)
    {
        int laps=args.Length>1?int.Parse(args[1]):2;
        int shift=args.Length>2?int.Parse(args[2]):0;
        int parallels=args.Length>3?Math.Clamp(int.Parse(args[3]),1,6):3;
        int cases=Model.All.Length*2*Weather.Count;
        string[] rows=new string[cases];
        var incidents=new List<string>[cases];
        int[] passes=new int[cases];
        Parallel.For(0,cases,new ParallelOptions{MaxDegreeOfParallelism=parallels},index=>{
            int model=index%Model.All.Length;
            int venue=index/Model.All.Length%2;
            Sky sky=(Sky)(index/(Model.All.Length*2));
            int level=(model+venue+(int)sky+shift)%Session.Levels;
            bool east=Environment.GetEnvironmentVariable("SG_GROUP")=="East";
            var road=Course(east?(venue==0?"SZ":"FJ"):(venue==0?"TC":"LS"));
            var setup=Setup.Factory(model);
            if(Weather.StartWet(sky))setup.tyre=(int)Tyre.Rain;
            var race=new Session(road,setup,new Assists(),laps>=4?Discipline.Endurance:Discipline.Sprint,sky,laps,level,true);
            var hitsLog=incidents[index]=new List<string>();
            var recent=new float[64];
            var order=new int[64];
            race.impactObserver=(x,y,v)=>{
                if(v<.48f)return;
                int k=x.id*8+y.id;
                if(recent[k]>race.time&&v<=1.8f)return;
                recent[k]=race.time+1.25f;
                var u=x.car;var z=y.car;
                float gap=road.Signed(z.s-u.s);
                hitsLog.Add(FormattableString.Invariant($"{index},{road.code},{sky},{race.time:F2},{v:F2},{x.id},{y.id},{u.spec.model.code},{z.spec.model.code},{SMath.Wrap(u.s,road.length):F1},{gap:F2},{u.d:F2},{z.d:F2},{u.Kmh:F1},{z.Kmh:F1},{u.brake:F2},{z.brake:F2},{x.ai.lane:F2},{y.ai.lane:F2},{x.ai.goal:F2},{y.ai.goal:F2},{x.service},{y.service},{(v>1.8?1:0)}"));
            };
            for(int k=0;k<180;k++)race.Stage(1,1/60f);
            float overlap=0,at=0;int a=-1,b=-1;
            for(int it=0;it<240*(240*laps+211)&&!race.Classified;it++){
                if(race.Ended)race.Classify(1);
                else race.StepOnce(default);
                // Count only completed swaps, excluding starts, pit cycles,
                // lap-down traffic and side-by-side oscillations.
                if(it%24==0){
                    for(int a0=0;a0<8;a0++)for(int b0=0;b0<a0;b0++){
                        var x=race.field[a0];var y=race.field[b0];
                        int key=a0*8+b0;
                        if(x.done||y.done||x.car.s<road.GridLine+110||y.car.s<road.GridLine+110||x.Guided||y.Guided||x.cooldown>0||y.cooldown>0){
                            order[key]=0;continue;
                        }
                        float gap=y.car.s-x.car.s;
                        if(Math.Abs(gap)<5.8f)continue;
                        if(order[key]*gap<0)passes[index]++;
                        order[key]=Math.Sign(gap);
                    }
                }
                if(laps<4)continue;
                foreach(var car in race.field){
                    if(car.done||!(car.Guided||car.cooldown>0))continue;
                    foreach(var other in race.field){
                        if(other==car||other.done||(other.car.position-car.car.position).Sq>44)continue;
                        float d=Contacts.Overlap(other.car,car.car);
                        if(d<=overlap)continue;
                        overlap=d;a=car.id;b=other.id;at=car.car.s;
                    }
                }
            }
            var field=race.field;
            int hits=field.Sum(e=>e.car.wallHits), touch=field.Sum(e=>e.contacts)/2,stops=field.Sum(e=>e.stops);
            int reset=field.Sum(e=>e.resets),dnf=field.Count(e=>!e.done),penalties=(int)field.Sum(e=>e.penalty);
            if(!race.Classified||field.Any(e=>!float.IsFinite(e.car.s)||!float.IsFinite(e.car.Speed)))throw new Exception("Grid failure "+index);
            string row=FormattableString.Invariant($"{index},{road.code},{model},{sky},{level},{laps},{hits},{touch},{reset},{dnf},{stops},{penalties},{overlap:F3},{a},{b},{at:F1},{race.PlayerTime:F3},{race.player.rank}");
            rows[index]=row;
            if(hits+reset+dnf>0||overlap>.025||touch>1||laps>=4&&stops!=8)Console.WriteLine("REVIEW "+row);
        });
        File.WriteAllLines($".work/logs/Grid-{laps}-{shift}-contacts.csv",new[]{"race,track,sky,s,mps,i,j,first,second,station,gap,left_d,right_d,kmh1,kmh2,brake1,brake2,lane1,lane2,want1,want2,service1,service2,counted"}.Concat(incidents.SelectMany(x=>x)));
        Console.WriteLine($"Traffic: {passes.Sum()} completed passes, {incidents.Sum(x=>x.Count)} interactions >0.48m/s");
        File.WriteAllLines($".work/logs/Grid-{laps}-{shift}.csv",new[]{"id,course,car,weather,level,laps,impacts,contacts,resets,dnf,stops,penalty,sat_m,carA,carB,station,time,rank"}.Concat(rows));
        int total(int col)=>rows.Sum(x=>int.Parse(x.Split(',')[col]));
        int overlapCount=rows.Count(x=>float.Parse(x.Split(',')[12],CultureInfo.InvariantCulture)>.025);
        Console.WriteLine($"GRID {cases} races {cases*8} starts {cases*8*laps} laps, walls {total(6)} contacts {total(7)} resets {total(8)} dnf {total(9)} stops {total(10)} penalty {total(11)} pit or recovery events {overlapCount}");
    }
}
