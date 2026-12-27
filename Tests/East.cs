using System;
using SimGT;
using static System.MathF;

partial class Probe
{
    static void East()
    {
        int checks=0;
        void Require(bool ok,string reason){
            if(!ok)throw new InvalidOperationException("East: "+reason);
            checks++;
        }
        var suzuka=Course("SZ");
        var fuji=Course("FJ");
        Require(suzuka.length==5807&&suzuka.sector1==2184&&suzuka.sector2==4710,"Suzuka timing");
        Require(fuji.length==4563&&fuji.sector1==1305&&fuji.sector2==2282,"Fuji timing");
        var ground=suzuka.At(2534);var deck=suzuka.At(4915);
        Require((ground.p-deck.p).Length<.35f&&deck.height-ground.height>6.1f,"grade separation");
        for(int j=0;j<6;j++){
            var a=new Vehicle(suzuka,Setup.Factory(j),new Assists());
            var b=new Vehicle(suzuka,Setup.Factory((j+1)%6),new Assists());
            for(int k=-2;k<=2;k++){
                a.Reset(2534+k,0,21);b.Reset(4915-k,0,47);
                Require(Contacts.Overlap(a,b)==0&&Contacts.Resolve(a,b)==0,"bridge phantom collision");
                b.Reset(2534+k+.1f,0);
                Require(Contacts.Overlap(a,b)>1.2f,"lower road still collides");
                a.Reset(4915+k,0);b.Reset(4915+k+.1f,0);
                Require(Contacts.Overlap(a,b)>1.2f,"deck still collides");
            }
            foreach(int s in new[]{2534,4915}){
                a.Reset(s-16,0,34);
                for(int k=0;k<200;k++){
                    a.Tick(new Command {analog=true, autoDriver=true});
                    Require(Abs(a.s-s)<17&&Abs(a.height-suzuka.At(a.s).height)<.3f,"crossing continuity");
                }
                Require(a.s>s+5&&a.wallHits==0,"through bridge");
            }
        }
        foreach(var road in new[]{suzuka,fuji}){
            var water=new WaterPaths(road);
            Require(water.rows==2048,"ribbon resolution");
            for(int s=0;s<road.length;s+=3){
                var row=road.At(s);
                Require(row.width>=5&&row.width<=12.501f&&Min(row.left,row.right)>row.width+1.4f,"verge "+s);
                foreach(float offset in new[]{-row.width+.17f,0,row.width-.17f}){
                    var point=row.Point(offset);
                    float station=road.Project(point,s-1.83f,out float d,out Sample contact);
                    Require(Abs(station-s)<.055f&&Abs(offset-d)<.02f,"projection "+road.code+" "+s);
                    Require(Abs(road.Ground(point,s+1.7f).h-row.Elevation(offset))<.017f,"contact elevation "+s);
                }
            }
            var race=new Session(road,Setup.Factory(5),new Assists(),Discipline.Sprint,Sky.Day,2,2,true);
            foreach(var e in race.field){
                Require(e.started&&e.car.s>road.GridLine-70&&e.car.s<road.GridLine,"standing grid");
                var row=road.At(e.stall);
                Require(Abs(road.Bay(e.stall,e.stall,row.lane)-row.lane-3.7f)<.01f,"service pocket");
            }
            bool first=false;
            for(int i=0;i<240*615&&!race.Ended;i++){
                race.StepOnce(default);
                if(race.player.completed==1&&!first){
                    first=true;
                    Require(race.player.best==0&&race.player.best1==0,"partial first lap");
                }
            }
            Require(first&&race.player.completed==2&&race.Ended,"finish line");
            Require(race.player.best==race.player.last&&race.player.best>0,"full lap");
        }
        Console.WriteLine($"East OK {checks} checks, bridge {deck.height-ground.height:F2} m");
    }
}
