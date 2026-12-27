using System;
using static System.MathF;
using SimGT;
partial class Probe
{
    static void Europe()
    {
        int checks=0;
        void Test(bool ok,string what){
            if(!ok)throw new Exception(what);
            checks++;
        }
        foreach(string code in new[]{"BH","MN","SP","RB","IM"}){
            var road=Course(code);
            int id=Array.IndexOf(Tracks.Code,code);
            Test(road.length==Tracks.Metres[id],"wrong length");
            float lo=999,hi=-999,peakCurve=0,pitTurn=0;int ce=0;
            for(int i=0;i<road.length;i++){
                var a=road.At(i);
                Test(a.width>5&&Min(a.left,a.right)>a.width+1.25f,"verge "+i);
                lo=Min(lo,a.height);hi=Max(hi,a.height);
                foreach(float d in new[]{-a.width+.26f,0,a.width-.26f}){
                    float s=road.Project(a.Point(d),i-1.8f,out float lateral,out var row);
                    Test(Abs(s-i)<.07f&&Abs(lateral-d)<.025f,$"{code} project {i} {s} {d} {lateral}");
                    Test(Abs(a.Elevation(d)-row.Elevation(lateral))<.02f,"altitude");
                }
            }
            Test(hi-lo>(code=="BH"?32:code=="SP"?100:9),"grade");
            if(code=="IM"){
                Test(road.sector1==1573&&road.sector2==3163,"Imola timing gates");
                Test(Abs(hi-lo-32.5f)<.24f&&road.GridLine==218,"Imola slope and grid offset");
            }
            if(code=="RB"){
                Test(Abs((hi-lo)-65f)<.02f,"measured height range");
                Test(road.sector1==1228&&road.sector2==3045,"sector gates");
                for(int k=1290;k<1490;k++) {
                    var inner=road.At(k).width*.98f;
                    var a=road.At(k-1);var b=road.At(k+1);
                    Test(Abs(b.Elevation(inner)-a.Elevation(inner))/(b.Point(inner)-a.Point(inner)).Length<.125f,"hairpin inner edge "+k);
                }
                Test(road.GridLine==121&&road.OnLink(-325)&&!road.OnLink(0),"pit and grid");
            }
            V2 Point(float s)=>road.ServicePoint(s,road.At(s).lane);
            for(int i=road.entry+1;i<road.exit;i++){
                float d=road.PitArc(i)-road.PitArc(i-1);
                Test(d>.27f&&d<2.6f,"service arc "+i);
                var p=Point(i);float k=Abs(SMath.WrapAngle((Point(i+1)-p).Angle-(p-Point(i-1)).Angle));
                pitTurn=Max(pitTurn,k);
                if(k/d>peakCurve){ce=i;peakCurve=k/d;}
            }
            Console.WriteLine($"{code} {hi-lo:F1}m arc {road.PitArc(road.exit):F1}m. Tightest service R{1/peakCurve:F1}m at {ce}, heading step {pitTurn:F2}");
            var race=new Session(road,Setup.Factory(5),new Assists(),Discipline.Sprint,Sky.Day,2,2,true);
            for(int i=0;i<240*700&&!race.Ended;i++)race.StepOnce(default);
            Test(race.Ended&&race.player.completed==2,"finish "+code);
            foreach(var v in race.field)Console.WriteLine($"{v.car.spec.model.code} {v.completed} last {v.last:F1} best {v.best:F1} wall {v.car.wallHits} tow {v.resets} taps {v.contacts}");
        }
        Console.WriteLine($"Europe OK {checks} checks");
    }
}
