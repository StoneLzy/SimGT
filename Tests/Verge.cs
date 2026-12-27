using System;
using System.IO;
using SimGT;
using static System.MathF;

partial class Probe
{
    static void VergeLab(string[] args){
        passed=failed=0;
        using var report=args.Length>1?new StreamWriter(args[1]):null;
        report?.WriteLine("track,active_rows,grass,gravel,sand,mixed_rows,off_surface,wrong_material,wrapped");
        foreach(string code in Tracks.Code){
            var road=Course(code);
            int active=0,grass=0,gravel=0,sand=0,mixed=0,leak=0,wrong=0,moved=0;
            for(int i=0;i<road.length;i++)for(int dir=-1;dir<=1;dir+=2){
                var band=road.Verge(i,dir);
                if(!band.Active)continue;
                active++;
                var a=road.nodes[i];var b=road.nodes[(i+1)%road.length];
                if(band.Stone(band.start)!=band.Stone(band.end))mixed++;
                for(int j=0;j<12;j++){
                    float t=.17f+.66f*((j*31)%12)/11f;
                    float f=j/11f;
                    float off=SMath.Lerp(band.start,band.end,f*(.236f+.764f*f));
                    var tangent=a.t+(b.t-a.t)*t;
                    var p=a.p+(b.p-a.p)*t+tangent.Right*((SMath.Lerp(a.width,b.width,t)+off)*dir/tangent.Sq);
                    var ground=road.Ground(p,i+t,halfLength:.002f,halfWidth:.002f);
                    if(Abs(road.Signed(ground.station-i-t))>1)moved++;
                    if(ground.type==Surface.Grass)grass++;
                    else if(ground.type==Surface.Sand)sand++;
                    else if(ground.type==Surface.Gravel)gravel++;
                    else leak++;
                    bool stone=ground.type==Surface.Gravel||ground.type==Surface.Sand;
                    if(stone!=band.Stone(off)){
                        if(++wrong<4)Console.WriteLine($"{code} {i} {dir} {ground.station:F3} d={off:F4} edge={ground.edge:F4} {ground.type} rock {band.rockFrom:F3} to {band.rockTo:F3}");
                    }
                }
            }
            string row=$"{code},{active},{grass},{gravel},{sand},{mixed},{leak},{wrong},{moved}";
            Console.WriteLine(row);report?.WriteLine(row);
            Check((code=="YM"||code=="TK")?active==0:active>0,code+" expected loose shoulders");
            Check(leak==0&&wrong==0,code+" correct wheel surfaces");
            Check(code=="LS"?sand>0&&gravel==0:sand==0,code+" sand locations");
        }
        Complete();
    }
}
