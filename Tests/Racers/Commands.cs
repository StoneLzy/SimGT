#if RACE_INTERACTIONS
using System;
using static System.MathF;
using SimGT;
using static SimGT.SMath;

static partial class Racers
{
    static void Commands()
    {
        var road=Load(Array.IndexOf(Tracks.Code,"FJ"));
        void Assert(bool pass,string message){
            if(!pass)throw new Exception("Failure: "+message);
            Console.WriteLine("Passed "+message);
        }
        var race=new Session(road,Setup.Factory(2),new Assists(),Discipline.Sprint,Sky.Day,1,2,
            entries:4,directing:true);
        var me=race.player;
        var ai=me.ai;
        var field=race.field;
        const float dt=4*Step;
        int Try(int preferred,float offset,int block=0,DriverOrder order=DriverOrder.Attack){
            foreach(var e in field){e.followGrid=false;e.ai.Clear();}
            me.car.Reset(151,offset,40);
            field[1].car.Reset(169,0,35);
            field[2].car.Reset(block<0||block==2?171:424,-3.21f,36);
            field[3].car.Reset(block>0?171:437,3.21f,36);
            ai.Radio(order);ai.RequestedSide=preferred;
            ai.Race(dt,me,field);
            return ai.Intent==Intention.PassLeft?-1:ai.Intent==Intention.PassRight?1:0;
        }
        int both=0,blocked=0,different=0;
        for(int j=-22;j<=22;j++){
            float offset=j*.067f;
            if(Try(-1,offset)==-1&&Try(1,offset)==1){
                both++;
                ai.RequestedSide=-1;
                ai.Race(dt,me,field);
                if(ai.Intent!=Intention.PassRight)throw new Exception("changed side after committing");
            }
            if(Try(-1,offset,0,DriverOrder.Balance)!=Try(1,offset,0,DriverOrder.Balance))
                throw new Exception("bias leaked into normal racing");
            foreach(int side in new[]{-1,1}){
                int move=Try(side,offset,side);
                if(move==side)throw new Exception("closed side accepted");
                if(move==-side)different++;
                if(Try(side,offset,2)!=0)throw new Exception("double block ignored");
                blocked++;
            }
        }
        Assert(both>0,both+" near-tie cases take either safe lane and hold it");
        Assert(Try(-1,0)==-1&&Try(1,0)==1,"symmetric choice from the centre of an open straight");
        Assert(different>0,different+" safe alternatives across "+blocked+" closed lanes");
        var single=new[]{me};
        ai.Clear();
        me.car.Reset(141,0,36);
        ai.Radio(DriverOrder.Balance);
        for(int i=0;i<18;i++)ai.Race(dt,me,single);
        Assert(ai.Constraint==RaceConstraint.Clear&&ai.Race(dt,me,single).throttle==1,"flat-out when clear");
        ai.Radio(DriverOrder.Save);
        for(int i=0;i<18;i++)ai.Race(dt,me,single);
        Assert(ai.Constraint==RaceConstraint.Saving&&ai.Race(dt,me,single).throttle<.8f,"lift on conserve request");
        ai.Radio(DriverOrder.Balance);
        field[1].car.Reset(150,0,29);
        ai.Race(dt,me,new[]{me,field[1]});
        Assert(ai.Constraint==RaceConstraint.Following,"slower car ahead");
        field[1].car.Reset(142,3.3f,36);
        ai.Race(dt,me,new[]{me,field[1]});
        Assert(ai.Constraint==RaceConstraint.Alongside,"door to door");
        me.cooldown=1;
        ai.Race(dt,me,single);
        Assert(ai.Constraint==RaceConstraint.Recovery,"recovering");
        me.cooldown=0;
        me.car.Reset(road.entry-21,0,29);me.started=true;me.service=Service.Booked;
        ai.Race(dt,me,single);
        Assert(ai.Constraint==RaceConstraint.Pit,"reservation approaching entry");
        me.service=Service.None;
        me.car.Reset(594,-3,72);
        ai.Race(dt,me,single);
        Assert(ai.Constraint==RaceConstraint.Braking,"late for turn one");
        me.car.Reset(210,0,39);
        me.car.outside=2;
        ai.Race(dt,me,single);
        Assert(ai.Constraint==RaceConstraint.Grip,"reduced tyre contact");
        Assert(new Driver(me.car,1,2,18).level==Session.DriverLevel(2)+18&&
            new Driver(me.car,1,2,156).level==99&&new Driver(me.car,1,2,-5).level==Session.DriverLevel(2),
            "driver progression and cap");
        foreach(int side in new[]{-1,1})
        foreach(bool defending in new[]{false,true}){
            var duel=new Session(road,Setup.Factory(2),new Assists(),Discipline.Sprint,Sky.Day,1,2,
                entries:2,directing:true);
            for(int i=0;i<180;i++)duel.Stage(1,1f/60);
            var ours=duel.player;var opponent=duel.field[1];
            foreach(var e in duel.field){e.followGrid=false;e.started=true;}
            // Same closing speed. At 26 m a conserving rival leaves two
            // clean options. At 19 m a faster rival may legally cover one.
            ours.car.Reset(defending?130:118,0,39);
            opponent.car.Reset(defending?149:144,0,32);
            if(!defending)opponent.ai.Radio(DriverOrder.Save);
            int impacts=0;
            duel.impactObserver=(a,b,rate)=>impacts++;
            ours.ai.RequestedSide=side;
            duel.Order(DriverOrder.Attack);
            float closest=float.MaxValue;
            for(int n=0;n<2400;n++){
                duel.StepOnce(default);
                float distance=ours.car.s-opponent.car.s;
                if(Abs(distance)<4)closest=Min(closest,side*(ours.car.d-opponent.car.d));
                if(distance>6.5f)break;
            }
            string clearance=closest==float.MaxValue?"no overlap":$"centre spacing {closest:F2}m";
            Console.WriteLine($"Fuji duel {side} defending={defending} at {duel.time:F2}s gap {ours.car.s-opponent.car.s:F2}m {clearance}");
            Assert(impacts==0&&ours.car.wallHits+opponent.car.wallHits==0,"safe pass decision");
            if(!defending)Assert(ours.car.s-opponent.car.s>6.5f&&closest<10&&closest>1.9f,"live commanded pass");
            else Assert(ours.ai.Attempts>0,"driver assessed a defended overtaking opportunity");
        }
    }
}
#endif
