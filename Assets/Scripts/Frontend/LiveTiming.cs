using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        enum GapReference { Leader, Target, Ahead }
        GapReference gapReference;
        int broadcastCar;
        bool liveTiming;
        int BroadcastTarget=>race!=null&&(uint)broadcastCar<race.field.Length?broadcastCar:0;
        bool BroadcastPassenger=>race!=null&&race.field[BroadcastTarget].car.spec.model.hasPassenger;
        string BroadcastLabel {
            get {
                if(race==null)return "";
                var target=race.field[BroadcastTarget];
                return "P"+target.rank+"  "+(target==Player?"本车":target.name);
            }
        }
        string GapLabel=>gapReference switch{
            GapReference.Target=>"距焦点车",
            GapReference.Ahead=>"距前车",
            _=>"距领跑车"
        };

        void ResetBroadcast(){
            broadcastCar=0;
            liveTiming=false;
            gapReference=GapReference.Leader;
        }

        void CycleBroadcastTarget(int delta){
            if(race==null||!race.directing||race.field.Length<2)return;
            // Step through the order, then stay with the same driver even
            // when two cars trade places. Never change the radio recipient.
            int n=race.field.Length,rank=race.field[BroadcastTarget].rank;
            int next=Place(1+Roll(rank-1,delta%n,n)).id;
            if(next==broadcastCar)return;
            broadcastCar=next;
            if(coachLens==Viewpoint.Passenger&&!BroadcastPassenger)
                teamAngle=Array.IndexOf(TeamCameras,Viewpoint.Cockpit);
            director.ResetHead();
            director.Cut();
        }

        void CycleGap(){
            gapReference=(GapReference)(((int)gapReference+1)%3);
        }

        Entrant GapOrigin(Entrant entry)=>gapReference switch{
            GapReference.Target=>race.field[BroadcastTarget],
            GapReference.Ahead=>Place(Mathf.Max(1,entry.rank-1)),
            _=>Place(1)
        };

        // Compare passage times at the trailing car's current station.
        // Unwrapped metres distinguish the same corner on different laps.
        // Walk back to the latest crossing to handle a spin or a stopped car.
        float BroadcastGap(Entrant entry,Entrant reference){
            if(entry==reference)return 0;
            if(entry.done&&reference.done)return entry.finish-reference.finish;
            if(!started||race.Forming||tape==null||tape.written<1)return float.NaN;
            bool ahead=entry.rank<reference.rank;
            var first=ahead?entry:reference;
            var second=ahead?reference:entry;
            float at=second.car.s;
            float high=first.car.s,time=race.time;
            int stop=Mathf.Max(0,tape.written-Replay.capacity);
            for(int k=tape.written-1;k>=stop;k--){
                float low=tape.samples[k%Replay.capacity*tape.cars+first.id].station;
                float then=k/(float)Replay.frames;
                if(low<=at&&high>=at){
                    float crossing=Mathf.Lerp(then,time,Mathf.InverseLerp(low,high,at));
                    return (ahead?-1:1)*Mathf.Max(0,race.time-crossing);
                }
                high=low;time=then;
            }
            // No shared timing point yet, or a gap beyond the recording.
            return float.NaN;
        }

        void LiveTimingBoard(){
            var target=race.field[BroadcastTarget];
            var leader=Place(1);
            float fastest=float.MaxValue;
            foreach(var e in race.field)if(e.best>0)fastest=Mathf.Min(fastest,e.best);
            const float left=59,width=1227,rows=171,rowHeight=56;
            float foot=rows+race.field.Length*rowHeight;
            Dot(93,83,6.5f,mint);
            DisplayCN("实时计时",116,50,161,64,31,frost);
            Letter("LIVE TIMING",273,55,190,60,19,ice);
            Box(448,68,1,32,Snow(.24f));
            Type(TrackNames[Venue],475,55,343,59,23,pearl,Face.Medium);
            Letter("LAP",826,60,59,51,17,cloud);
            Timing(Mathf.Min(leader.completed+1,race.laps)+" / "+race.laps,883,57,127,54,25,frost);
            Box(1021,68,1,32,Snow(.24f));
            Timing(TapeTime(race.GreenClock),1043,51,211,65,29,frost,Align.R);
            Box(left,125,width,46,Snow(.061f));
            void Heading(string label,float x,float w,Align align=Align.R,bool selected=false){
                Type(label,x,124,w,46,18.4f,selected?ice:cloud,Face.Medium,align);
            }
            Heading("排名",76,73,Align.C);
            Heading("车手  /  车辆",164,232,Align.L);
            Heading(GapLabel,398,143,Align.R,true);
            Heading("圈数",560,68);
            Heading("当前圈",649,157);
            Heading("上一圈",819,151);
            Heading("最快圈",983,151);
            Heading("轮胎",1141,65,Align.C);
            Heading("进站",1208,67,Align.C);

            for(int i=1;i<=race.field.Length;i++){
                var e=Place(i);
                var m=e.car.spec.model;
                bool own=e==Player,focus=e==target;
                float y=rows+(i-1)*rowHeight;
                if(focus)Box(left,y,width,rowHeight,A(ice,.168f));
                else if(own)Box(left,y,width,rowHeight,A(honey,.094f));
                if(focus||own)Box(left,y,5,rowHeight,focus?ice:honey);
                if(i>1)Box(left+22,y,width-44,1,Snow(.103f));
                var white=focus?frost:pearl;
                if(focus){
                    Panel(90,y+9,45,38,9,ice);
                    Timing(i.ToString(),90,y+7,45,40,25,carbon,Align.C);
                }else Timing(i.ToString(),76,y,73,rowHeight,25,own?honey:white,Align.C);
                DriverLabel(e.name,164,y+1,own?156:220,32,21,own?honey:white);
                if(own)Type("本车",318,y+1,60,32,16.6f,honey,Face.Medium,Align.R);
                string model=m.make+"  "+m.code;
                Letter(model,164,y+29,222,24,FitLabel(model,15,217),mistGrey);
                var reference=GapOrigin(e);
                float gap=BroadcastGap(e,reference);
                if(e==reference)Type(gapReference==GapReference.Target?"焦点车":"领跑",399,y,142,rowHeight,18,ice,Face.Medium,Align.R);
                else if(float.IsNaN(gap)){
                    int laps=Mathf.FloorToInt(Mathf.Abs(e.car.s-reference.car.s)/race.road.length);
                    string label=laps>0?(e.rank>reference.rank?"+":"-")+laps+" 圈":"—";
                    Type(label,396,y,145,rowHeight,19,cloud,Face.Medium,Align.R);
                }else Timing(Delta(gap),389,y,152,rowHeight,21.3f,gap<0?mint:white,Align.R);
                Timing(Mathf.Min(e.completed+1,race.laps).ToString(),562,y,66,rowHeight,21.3f,white,Align.R);
                if(e.done||e.Guided)Type(e.done?"已冲线":e.InBox?"维修中":"维修区",649,y,157,rowHeight,19,e.done?mint:sun,Face.Medium,Align.R);
                else Timing(TapeTime(e.lapTime),649,y,157,rowHeight,21.3f,white,Align.R);
                Timing(Clock(e.last),818,y,152,rowHeight,21.3f,e.last<=0?slate:e.previous==Invalid.None?white:sun,Align.R);
                Timing(Clock(e.best),981,y,153,rowHeight,21.3f,e.best<=0?slate:e.best==fastest?mint:white,Align.R);
                var rubber=Compound.All[(int)e.car.tyre];
                Timing(rubber.code,1141,y,65,rowHeight,20,rubber.rain?ice:rubber.slick?honey:cloud,Align.C);
                Timing(e.stops.ToString(),1208,y,67,rowHeight,21,e.service==Service.Booked?sun:white,Align.C);
            }
            Box(left+22,foot,width-44,1,Snow(.23f));
            Dot(97,foot+26,5.3f,ice);
            Type("焦点车",113,foot,87,52,17.5f,cloud,Face.Medium);
            Dot(236,foot+26,5.3f,honey);
            Type("本车",252,foot,76,52,17.5f,cloud,Face.Medium);
            Type(gapReference==GapReference.Target?"负值领先焦点车，正值落后焦点车":"通过相同位置的时间差",342,foot,551,52,17.2f,mistGrey);
            if(fastest<float.MaxValue){
                Type("全场最快",937,foot,143,52,17.5f,mint,Face.Medium,Align.R);
                Timing(Clock(fastest),1088,foot,166,52,21,mint,Align.R);
            }
            BroadcastMap(target);
        }

        void BroadcastMap(Entrant target){
            const float x=1305,w=556;
            Type("赛道位置",1336,53,244,57,22,pearl,Face.Medium);
            string length=(Tracks.Metres[Venue]*.001f).ToString("F3",System.Globalization.CultureInfo.InvariantCulture);
            Letter(length+" km",1617,53,210,57,19,mistGrey,Align.R);
            Rect route=Route(Venue,1345,119,476,236);
            for(int i=race.field.Length;i>=1;i--){
                var e=Place(i);
                if(e==target||e==Player)continue;
                var p=maps[Venue].Where(e.car.s,route);
                Dot(p.x,p.y,8.2f,nightInk);
                Dot(p.x,p.y,5.8f,pearl);
            }
            void Marker(Entrant e,Color tone,Vector2 at,Vector2 offset){
                var p=at+offset;
                if(offset.sqrMagnitude>1){
                    Line(p.x,p.y,at.x,at.y,5,nightInk);
                    Line(p.x,p.y,at.x,at.y,2.6f,tone);
                    Dot(at.x,at.y,3.3f,tone);
                }
                Dot(p.x,p.y,14,nightInk);
                Dot(p.x,p.y,11,tone);
                Timing(e.rank.ToString(),p.x-14,p.y-15,28,29,15,carbon,Align.C);
            }
            // In close racing keep the dots at the exact track positions
            // and move only the two number plates apart.
            var watch=maps[Venue].Where(target.car.s,route);
            var push=Vector2.zero;
            if(target!=Player){
                var home=maps[Venue].Where(Player.car.s,route);
                var gap=watch-home;
                float distance=gap.magnitude;
                if(distance<36){
                    if(distance<.15f)gap=Vector2.up;
                    push=gap.normalized*((36-distance)*.5f);
                }
                Marker(Player,honey,home,-push);
            }
            Marker(target,ice,watch,push);
            Box(x+28,380,w-56,1,Snow(.215f));
            Type("焦点车",1336,397,89,48,19,ice,Face.Medium);
            DriverLabel(target.name,1422,395,266,52,25,frost);
            Timing("P"+target.rank,1691,395,135,52,26,ice,Align.R);
            var v=target.car;
            string title=v.spec.model.make+"  "+v.spec.model.name;
            Letter(title,1336,440,489,39,FitLabel(title,18,485),cloud);
            Timing(v.Kmh.ToString("F0"),1334,480,146,80,50,frost,Align.R);
            Letter("km/h",1493,499,92,57,18,cloud);
            Box(1592,498,1,49,Snow(.22f));
            Type("分段",1615,492,87,62,18.4f,cloud,Face.Medium);
            Timing("S"+(target.sector+1),1725,491,103,64,30,pearl,Align.R);
            void Control(string name,float y,float amount,Color tone){
                Type(name,1336,y,93,43,18.4f,cloud,Face.Medium);
                HudTrack(1416,y+18,325,7);
                Box(1416,y+18,325*Mathf.Clamp01(amount),7,tone);
                Timing(Mathf.RoundToInt(Mathf.Clamp01(amount)*100)+"%",1747,y,81,43,18.5f,pearl,Align.R);
            }
            Control("油门",562,v.throttle,mint);
            Control("制动",608,v.brake,ruby);
        }
    }
}
