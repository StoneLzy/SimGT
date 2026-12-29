using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly Color bronze=VFX.Hex(0xf0b698),silver=VFX.Hex(0xd2e2ef);
        void FinishDisplay()
        {
            ReadPenalties();
            float a=opacity;
            if(Parade){
                AwardDisplay(AwardAge);
                return;
            }
            float t=interfaceClock-finishStamp;
            if(flagFilm){
                float show=EaseOut(t/.45f);
                float gone=Smooth01((t-FlagClip+.38f)/.38f);
                float slide=show*(1-gone);
                opacity=a*slide;
                Image(fadeDown,-edgeX,-edgeY,1920+edgeX*2,376+edgeY,Shade(.921f));
                Image(fadeUp,-edgeX,652,1920+edgeX*2,428+edgeY,Shade(.932f));
                float x=85-(1-slide)*132;
                Flag(Nations[Venue],x,83,21);
                Letter(TrackLatin[Venue],x+51,65,976,51,22,pearl);
                PenaltyStrip(1832,72);
                float k=BackEase((t-.17f)/.64f);
                float top=747+59*(1-k);
                Stamp("Flag",x+32,top+14,57,porcelain);
                Letter("CHEQUERED FLAG",x+76,top-7,419,43,20,pearl);
                var fg=Player.flagPlace==1?honey:frost;
                LightType("P"+Player.flagPlace,x-8,top+25,377,213,163,fg);
                Box(x+254,top+73,1.4f,104,Snow(.573f));
                DisplayCN("冲线顺位",x+292,top+59,320,56,29,frost);
                Timing(Clock(race.PlayerTime),x+292,top+110,451,73,40,frost);
                Word(Player.penalty>0?"计入罚时后    "+Clock(Player.finish):
                    "过线速度    "+(Player.flagSpeed*3.6f).ToString("F1")+" km/h",x+295,top+190,19,pearl);
                float end=EaseOut((t-.17f)/.89f);
                Box(x,top+252,660*end,2.2f,fg);
                FinishControl(FinishButton,scored?"查看成绩":"等待完赛    "+FinishRates[finishSpeed]+"×",controls.withPad?"A":"ENTER");
                opacity=a;
                return;
            }
            if(scored){Dark(.57f*Smooth01(1-(awardStart-interfaceClock)/.26f));return;}
            Image(fadeDown,-edgeX,-edgeY,1920+edgeX*2,309+edgeY,Shade(.87f));
            Image(fadeUp,-edgeX,672,1920+edgeX*2,408+edgeY,Shade(.899f));
            float reveal=EaseOut((t-FlagClip)/.36f);
            opacity*=reveal;
            float bx=83;
            Dot(bx+6,88,5.6f,ruby);
            Timing("LIVE",bx+24,66,101,46,23,frost);
            Type("等待全场完赛",bx+112,60,319,58,27,frost,Face.Medium);
            Timing(race.Finishers+"  /  "+race.field.Length,bx+374,61,241,58,28,honey);
            float span=378f/race.field.Length;
            for(int i=0;i<race.field.Length;i++)Pill(bx+span*i,132,span-6,4.8f,i<race.Finishers?honey:Snow(.285f));
            Word("你的暂列名次",1422,72,22,pearl,241,Align.R);
            Title("P"+Player.rank,1693,43,137,88,48,frost,Align.R);
            var e=race.field[liveSubject];
            var model=e.car.spec.model;
            float waiting=Mathf.Max(0,race.laps*race.road.length-e.car.s);
            Timing("P"+e.rank,bx,827,153,119,70,frost);
            DriverLabel(e.name,bx+146,831,466,83,44,frost);
            Letter(model.make+"   "+model.code,bx+149,909,611,44,21,pearl);
            Box(bx+2,974,614,1.2f,Snow(.365f));
            Type(e.Guided?"维修区   /   "+StopLabel(e):"距终点   "+(waiting>=1000?(waiting/1000).ToString("F2")+" km":waiting.ToString("F0")+" m"),
                bx+1,984,441,44,20.6f,ice);
            Timing(e.car.Kmh.ToString("0")+" km/h",bx+290,983,327,44,21,frost,Align.R);
            if(race.Pending>1)FinishControl(SwapButton,"切换车手",controls.withPad?"LB RB":"Q E");
            FinishControl(FinishButton,FinishRates[finishSpeed]+"×   快进",controls.withPad?"A":"ENTER");
            opacity=a;
        }
        void FinishControl(Rect r,string label,string key){
            bool hover=PitPoint(r);
            Panel(r.x,r.y,r.width,r.height,32,hover?frost:A(nightInk,.815f));
            Rim(r.x,r.y,r.width,r.height,32,Snow(.362f),1.36f);
            float n=key.Length>3?88:64;
            Pill(r.x+17,r.y+19,n,39,hover?Shade(.113f):Snow(.164f));
            Timing(key,r.x+17,r.y+19,n,39,17.5f,hover?carbon:pearl,Align.C);
            Type(label,r.x+n+26,r.y,r.width-n-46,r.height,21,hover?carbon:frost,Face.Medium,Align.C);
        }
        void AwardDisplay(float t)
        {
            float a=opacity;
            float show=EaseOut(t/.64f);
            Dark(1-show);
            Image(fadeDown,-edgeX,-edgeY,1920+edgeX*2,413+edgeY,Shade(.986f));
            Image(fadeUp,-edgeX,520,1920+edgeX*2,560+edgeY,Shade(.941f));
            float header=EaseOut((t-.09f)/.75f);
            opacity=a*header;
            float dy=-60*(1-header);
            var winner=Place(1);
            Timing("P O D I U M",669,43+dy,582,41,21,honey,Align.C);
            float line=EaseOut((t-.43f)/1.05f);
            Box(859-193*line,63+dy,193*line,1.3f,A(honey,.773f));
            Box(1061,63+dy,193*line,1.3f,A(honey,.773f));
            string name=InCup?series.Group.title:TrackNames[Venue];
            DropType(name+"   ·   颁奖典礼",352,88+dy,1216,81,42,frost,Face.Medium,Align.C);
            Letter(TrackLatin[Venue]+"     /     "+EventEnglish[(int)race.mode],305,163+dy,1310,46,19.3f,pearl,Align.C);
            Brand(83,96+dy,.93f);
            Flag(Nations[Venue],1706,111+dy,21);
            Timing(race.laps==1?"1 LAP":race.laps+" LAPS",1630,145+dy,163,35,18.6f,pearl,Align.R);
            float winnerReveal=Smooth01((t-.24f)/.46f)*(1-Smooth01((t-1.93f)/.47f));
            if(winnerReveal>0){
                opacity=winnerReveal*a;
                float y=786+68*(1-winnerReveal);
                Type("本站冠军",95,y,300,55,29,honey,Face.Medium);
                DriverLabel(winner.name,90,y+48,979,118,71,frost);
                Letter(winner.car.spec.model.name,95,y+163,790,49,24,pearl);
            }
            for(int i=3;i>=1;i--){
                if(i>race.field.Length)continue;
                var driver=Place(i);
                float delay=i==1?3.21f:i==2?2.79f:2.37f;
                float u=EaseOut((t-delay)/.38f);
                if(u<=0)continue;
                opacity=a*u;
                float x=i==1?960:i==2?412:1508;
                float y=(i==1?812:843)+(1-u)*43;
                var metal=i==1?honey:i==2?silver:bronze;
                Image(pool,x-390,y-255,780,494,Shade(.926f));
                Image(pool,x-211,y-174,422,262,A(metal,i==1?.174f:.081f));
                Prize(false,4-i,x,i==1?728:775,i==1?194:151,t-delay);
                string award=i==1?"冠军":i==2?"亚军":"季军";
                float accent=174*Smooth01((t-delay-.13f)/.56f);
                Box(x-43-accent,y+25,accent,1.6f,A(metal,.96f));
                Box(x+43,y+25,accent,1.6f,A(metal,.96f));
                Type(award,x-40,y,80,50,24,metal,Face.Medium,Align.C);
                string pilotName=driver.name;
                float baseSize=i==1?48:39;
                float size=Mathf.Min(baseSize,FitLabel(pilotName,(int)baseSize,454,Face.Medium));
                DropType(pilotName,x-240,y+41,480,66,size,frost,Face.Medium,Align.C);
                var model=driver.car.spec.model;
                string car=model.make+"  "+model.code;
                Letter(car,x-245,y+104,490,35,19.2f,pearl,Align.C);
                string elapsed=i==1?Clock(driver.finish):"+"+(driver.finish-winner.finish).ToString("F3")+" s";
                Timing(elapsed,x-211,y+137,422,42,23.2f,metal,Align.C);
            }
            opacity=a*show;
            var prompt=AwardButton;
            Type((controls.withPad?"A":"ENTER")+"     完整成绩",prompt.x,prompt.y+19,prompt.width,47,18.6f,PitPoint(prompt)?honey:pearl,Face.Medium,Align.R);
            float clock=Mathf.Clamp01(t/AwardLength);
            Box(0,1077,1920*clock,3,A(honey,.68f));
            opacity=a;
        }
    }
}

