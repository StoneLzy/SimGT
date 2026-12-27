using System;
using SimGT;
using static System.MathF;
using static SimGT.SMath;
partial class Probe
{
    static void PitAccess(){
        passed=failed=0;
        foreach(string code in Tracks.Code){
            var road=Course(code);int side=road.side;
            if(code=="TK"){
                float film=1;
                for(int j=4410;j<5252;j++){
                    var sample=road.At(j);
                    var t=road.Ground(sample.p,j,false,1f,null,1f);
                    Check(Abs(t.film-road.FilmExposure(j))<.0004f,"Tokyo local coverage "+j);
                    Check(Abs(t.film-film)<.062f,"Tokyo portal transition "+j);
                    if(j>4560&&j<5150)Check(t.pool<.001f&&t.film<.021f&&road.Roof(j)>.999f,"dry bore");
                    if(j<4480||j>5200)Check(t.film>.999f&&road.Roof(j)==0,"exposed deck");
                    Check(road.Roof(j)==road.Roof(road.length+j),"lap wrap "+j);
                    film=t.film;
                }
            }
            if(code=="YM")Check(road.Roof(420)==0&&road.Roof(420,true)==1,"underpass isolation");
            int start=0,last=0;
            for(int x=road.entryOpen-6;x<=road.entryDivider+10;x++){
                var a=road.At(x);
                Check(!road.InPitMouth(x,a.line,a)&&!road.InPitMouth(x,-side*(a.width+1),a)&&
                    !road.InPitMouth(x,side*(a.width+.37f),a),"no false capture "+code+" "+x);
                if(road.InPitMouth(x,a.lane,a)){
                    if(start==0)start=x;last=x;
                }
            }
            Check(start!=0&&last-start>=9,"clear throat "+code);
            Console.WriteLine($"{code} opening {road.entryOpen}..{road.entryDivider}, auto-control {start}..{last}, side {side}");
            for(int k=0;k<5;k++){
                int id=k==4?23:k==3?37:5;
                int x=k==3?last-6:start+1;
                var s=new Session(road,Setup.Factory(id),new Assists(),k==0?Discipline.Endurance:Discipline.TimeTrial,
                    k==2?Sky.Rain:Sky.Day,4,2,false,1,initialEnergy:13);
                var e=s.player;var v=e.car;
                var sample=road.At(x);
                e.started=true;e.sector=2;
                v.Reset(road.length+x,sample.lane,k==4?46:22);
                s.StepOnce(default);
                Check(e.CanChooseTyres&&e.CanChooseSupply&&v.wallHits==0,"manual entry "+code+" "+k);
                if(!e.Guided)continue;
                s.SelectTyre(Tyre.SportSoft);
                if(k==2||k==3)s.Supply(false);
                if(k==3)e.keepSet=true;
                if(k==1)s.SelectTyre(Tyre.Hard);
                float jump=0;var prev=v.position;
                while(!e.InBox&&s.time<101){
                    s.StepOnce(default);
                    jump=Max(jump,(v.position-prev).Length);
                    prev=v.position;
                }
                Check(jump<.36f&&e.InBox&&!e.CanChooseTyres&&e.CanChooseSupply,$"continuous arrival {code} {k} {jump}");
                if(!e.InBox)continue;
                float before=v.Stored;
                var original=v.tyre;
                s.SelectTyre(Tyre.Sport);
                if(k==2||k==3)s.Supply(true,true);
                bool stopped=false;
                while(e.InBox&&s.time<132){
                    if(k==0&&e.boxTime>3.75f&&!e.skipSupply)s.Supply(false);
                    if(k==1&&e.delivered>2.8f&&!stopped){s.EndFill();stopped=true;}
                    s.StepOnce(default);
                    if(e.boxTime<e.WheelService)Check(v.Stored==before&&v.tyre==original,"service sequence");
                    if(e.delivered>.001f&&!e.keepSet)Check(v.tyre==e.order,"fitted before filling");
                }
                Check(e.service==Service.Exit&&e.stops==1&&v.wallHits==0,"exit "+code);
                Check(v.tyre==(k==3?original:k==1?Tyre.Hard:Tyre.SportSoft),"selected compound");
                if(k==0)Check(v.Stored==before&&Abs(e.boxTime-e.WheelService)<Step+.0001f,"no fuel");
                else if(k==1)Check(stopped&&v.Stored>before+2.8f&&v.Stored<before+2.84f,"manual stop");
                else Check(Abs(v.Stored-v.Capacity)<.001f,"full delivery");
                while(e.Guided&&s.time<210)s.StepOnce(default);
                Check(!e.Guided&&e.completed==1,"pit exit "+code+" "+e.completed);
            }
        }
        Complete();
    }
}
