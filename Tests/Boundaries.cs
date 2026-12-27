using System;
using SimGT;
using static System.MathF;

partial class Probe
{
    static void LineLab(){
        passed=failed=0;
        int paint=0,kerbs=0,margin=0,patches=0,natural=0;
        foreach(string code in Tracks.Code){
            var road=Course(code);
            for(int j=0;j<road.length;j+=13){
                var a=road.At(j);
                for(int dir=-1;dir<=1;dir+=2){
                    float line=code=="DY"?dir<0?-.2175f:.0655f:.079f;
                    Check(Abs(road.EdgeInset(dir)-line)<.0002f,code+" stripe coordinates");
                    Contact Patch(float outBy,float hw=.009f)=>road.Ground(a.Point(dir*(a.width-line+outBy)),j,halfWidth:hw);
                    // The paint itself is part of the running surface.
                    var inside=Patch(-.021f);
                    var beyond=Patch(.031f);
                    Check(inside.paint>.995f&&beyond.paint<.01f,code+" painted side "+dir+" at "+j);paint+=2;
                    foreach(float tread in new[]{.081f,.114f,.161f}){
                        float ext=tread/Sqrt(1+a.bank*a.bank);
                        var legal=Patch(ext-.012f,tread);
                        var outOf=Patch(ext+.018f,tread);
                        // A steep transition on the oval apron can flatten the
                        // contact locally. The buffer covers that difference.
                        Check(!legal.OutsideLine(a.t,tread,.055f),code+" overlap "+j);
                        Check(outOf.OutsideLine(a.t,tread,.055f),code+" clear "+j);
                        Check(Patch(.076f).OutsideLine(a.t.Right,tread,.042f),code+" broadside length "+j);
                        Check(!Patch(.037f).OutsideLine(a.t.Right,tread,.062f),code+" broadside overlap "+j);
                        patches+=4;
                    }
                    if(road.HasKerb(j,dir)){
                        var lip=Patch(line+.014f,.121f);
                        Check(lip.kerb>.23f&&!lip.OutsideLine(a.t,.121f,.061f),code+" over kerb with paint overlap");kerbs++;
                    }
                }
            }
            // Drive through a real kerb, then move the whole car beyond the
            // stripe. Run with road curvature and the real left/right track.
            for(int dir=-1;dir<=1;dir+=2){
                int good=-1;
                for(int j=100;j<road.length-400;j++){
                    var a=road.At(j);
                    if(Abs(a.k)>.008f||!road.HasKerb(j,dir)||(dir==1?a.right:a.left)<a.width+3.4f)continue;
                    good=j;break;
                }
                if(good<0)continue;
                var race=new Session(road,Setup.Factory(5),new Assists(),Discipline.TimeTrial,Sky.Day,2,2,false,1);
                var e=race.player;var v=e.car;e.started=true;
                float width=road.At(good).width;
                v.Reset(good,dir*(width-.52f),11);
                race.StepOnce(default);
                Check(v.outside==2&&e.invalid==Invalid.None,code+" straddling kerb");
                v.Reset(good,dir*(width+1.31f),11);
                race.StepOnce(default);
                Check(v.outside==4&&e.invalid==Invalid.Limits&&e.wide,code+" all four beyond paint");
                margin++;
            }
            int gate=road.entryOpen;
            while(gate<road.entryDivider&&!road.InPitMouth(gate,road.At(gate).lane,road.At(gate)))gate++;
            var run=new Session(road,Setup.Factory(5),new Assists(),Discipline.Sprint,Sky.Day,2,2,false,1);
            var who=run.player;who.started=true;who.sector=2;
            who.car.Reset(road.length+gate+2,road.At(gate+2).lane,19);
            run.StepOnce(default);
            Check(who.Guided&&!who.wide&&who.invalid==Invalid.Service,code+" pit exemption");
            natural++;
        }
        Console.WriteLine($"Paint {paint}, footprints {patches}, outer centre on kerb {kerbs}, full-vehicle decisions {margin}, valid pits {natural}");
        Check(margin>9&&kerbs>60,"track geometry covered");
        Complete();
    }
}

