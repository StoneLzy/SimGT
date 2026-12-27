using System;
using System.Linq;
using static System.MathF;
using SimGT;
partial class Probe
{
    static void RadioLab(){
        passed=failed=0;
        var road=Course("FJ");var stock=Setup.Factory(5);
        Session Solo(DriverOrder order){
            var run=new Session(road,stock.Copy(),new Assists(),Discipline.Sprint,Sky.Day,2,3,false,1,directing:true);
            Check(run.Order(order),"accepted "+order);
            for(int i=0;i<180;i++)run.Stage(0,1f/60);
            while(!run.Classified&&run.time<440)
                run.StepOnce(new Command{throttle=1,steer=-1,brake=1,handbrake=1});
            var v=run.player.car;
            Console.WriteLine($"FJ {order}  {run.PlayerTime:F2}s  {run.player.energyAtStart-v.Stored:F3}L  {v.Wear*100:F3}% wear  {v.wallHits} walls");
            Check(run.Classified&&run.player.completed==2&&v.wallHits==0&&run.player.resets==0,order+" finish");
            Check(!run.Order(DriverOrder.Push),order+" reject after finish");
            return run;
        }
        var push=Solo(DriverOrder.Push);var cruise=Solo(DriverOrder.Balance);var economy=Solo(DriverOrder.Save);
        Check(push.PlayerTime<cruise.PlayerTime&&cruise.PlayerTime<economy.PlayerTime,"different commanded pace");
        Check(economy.player.car.Stored>cruise.player.car.Stored,"lift and coast uses less fuel");
        Check(economy.player.car.Wear<cruise.player.car.Wear,"lower tyre wear");
        foreach(var mode in new[]{Discipline.TimeTrial,Discipline.Sprint}){
            var direct=new Session(road,stock.Copy(),new Assists(),mode,Sky.Day,1,3);
            Check(!direct.Order(DriverOrder.Push),"human cannot issue command "+mode);
        }
        var timing=new Session(road,stock.Copy(),new Assists(),Discipline.TimeTrial,Sky.Day,1,3,directing:true);
        Check(!timing.directing&&!timing.CanCall,"personal time trial remains manual");
        foreach(string code in new[]{"TC","DY","TK","PI","SP"}){
            var course=Course(code);
            var run=new Session(course,stock.Copy(),new Assists(),Discipline.Sprint,Sky.Day,2,2,false,8,directing:true);
            run.SetPitStock((1<<stock.tyre)|(1<<(int)Tyre.Rain));
            Check(run.Order(DriverOrder.Attack),"ask attack");
            var e=run.player;
            for(int j=0;j<180;j++)run.Stage(1,1f/60);
            bool pitted=false,serviced=false;
            int radio=0;float[] at=new float[8],dist=new float[8];int attempts=0,guards=0;
            int max=240*810;
            for(int j=0;j<max&&!run.Classified;j++){
                if(j==240*15){run.Order(DriverOrder.Defend);radio++;}
                if(j==240*24){run.Order(DriverOrder.Push);radio++;}
                if(j==240*32){run.Order(DriverOrder.Attack);radio++;}
                if(!pitted&&e.car.s>course.length*.455f){
                    Check(run.BoxAvailable,code+" valid booking");
                    run.Request(true);pitted=true;
                    run.SelectTyre(Tyre.Soft);
                    Check(e.order!=Tyre.Soft||stock.tyre==(int)Tyre.Soft,code+" stock gate");
                    run.SelectTyre((Tyre)stock.tyre);
                }
                if(!serviced&&e.CanChooseSupply){
                    Check(!run.Order(DriverOrder.Save),code+" hold commands on service");
                    run.Supply(false);serviced=true;
                }
                run.StepOnce(default);
                foreach(var q in run.field){
                    if(!q.done||at[q.id]>0)continue;
                    at[q.id]=q.finish;dist[q.id]=q.car.s;
                }
            }
            float moved=0;int contacts=0;
            foreach(var q in run.field){
                attempts+=q.ai.Attempts;guards+=q.ai.Covers;
                Check(q.done&&q.finish==at[q.id]&&q.flagTime>0&&q.completed==run.laps,code+" result locked "+q.id);
                Check(Abs(q.finish-q.flagTime-q.penalty)<.001f,code+" corrected result "+q.id);
                Check(q.clock>=q.flagTime-.00001f&&q.lapTime==q.last,code+" clock "+q.id);
                if(run.LastFlag-q.flagTime>3)Check(q.car.s>dist[q.id]+16,code+" no stationary cars "+q.id);
                contacts+=q.contacts;
                moved=Max(moved,q.car.s-dist[q.id]);
            }
            Check(run.Classified&&run.Pending==0&&run.NextFinisher()<0&&Abs(run.LastFlag-run.time)<.0084f,code+" every flag");
            Check(e.stops==1&&serviced&&radio==3&&e.delivered==0,code+" directed pit and supply");
            float prior=run.time;run.StepOnce(default);run.Classify(180);
            Check(run.time==prior,code+" final classification stops the clock");
            Console.WriteLine($"{code} {run.Finishers}/8  own flag {run.PlayerTime:F3}  last {run.LastFlag:F3}  rolling {moved:F0}m  {attempts} attack calls, {guards} covers, {contacts/2} contacts, {run.field.Sum(q=>q.car.wallHits)} walls");
        }
        // A full extra lap, well beyond the retired 210 second timeout.
        var spa=Course("SP");
        var end=new Session(spa,Setup.Factory(19),new Assists(),Discipline.Sprint,Sky.Day,2,0,false,2,directing:true);
        var winner=end.player;var other=end.field[1];
        winner.completed=1;winner.started=true;winner.sector=2;
        winner.car.Reset(end.laps*spa.length-.28f,1,45);
        end.StepOnce(default);end.StepOnce(default);end.StepOnce(default);
        Check(end.Ended&&!end.Classified,"leader crosses");
        float stamp=winner.finish;
        end.Classify(240*211);
        Check(!end.Classified&&end.Pending==1&&end.NextFinisher()==1&&winner.finish==stamp,"no time-out");
        end.Classify(240*810);
        Check(other.done&&end.Classified&&winner.completed==2&&winner.finish==stamp&&end.LastFlag-end.PlayerTime>210,"late flag");
        Console.WriteLine($"Lapped car finished {end.LastFlag-end.PlayerTime:F1}s after leader. Winner's score unchanged.");
        var photo=new Session(spa,stock.Copy(),new Assists(),Discipline.Sprint,Sky.Day,1,2,false,2,directing:true);
        foreach(var e in photo.field){
            e.started=true;e.sector=2;e.car.Reset(spa.length-(e.id==1?.032f:.152f),e.id==0?-2:2,50);
        }
        photo.StepOnce(default);
        Check(photo.Classified&&photo.field[1].flagTime<photo.player.flagTime&&photo.field[1].rank==1&&
            photo.field[1].flagPlace==1&&photo.player.flagPlace==2,"same tick millisecond finish order");
        foreach(string code in Tracks.Code){
            var track=Course(code);
            var lane=new Session(track,stock.Copy(),new Assists(),Discipline.Sprint,Sky.Day,1,2,false,2);
            var e=lane.player;
            e.sector=2;e.started=true;
            int gate=track.entryOpen;
            while(gate<track.entryDivider&&!track.InPitMouth(gate,track.At(gate).lane,track.At(gate)))gate++;
            gate++;
            e.car.Reset(track.length+gate,track.At(gate).lane,21);
            lane.StepOnce(default);
            Check(e.CanChooseTyres,code+" natural entry at final lap");
            lane.Supply(false);
            while(!lane.Ended&&lane.time<102)lane.StepOnce(default);
            Check(lane.Ended&&e.completed==1&&e.flagPlace==1&&e.previous==Invalid.Service,code+" flag in pit path");
            float finish=e.finish;
            lane.Classify(240*495);
            Check(lane.Classified&&e.completed==1&&e.finish==finish&&lane.Pending==0,code+" immutable pit finish");
        }
        Complete();
    }
}
