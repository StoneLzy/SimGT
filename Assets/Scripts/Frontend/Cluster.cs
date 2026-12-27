using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Entrant Place(int n){
            foreach(var e in race.field)if(e.rank==n)return e;
            return Player;
        }
        readonly float[] runningOrder=new float[32];
        Session timingSource;
        float timingPanel,slowDown;
        void DrivingHUD(){
            if(!hud&&started){
                if(Player.Guided&&!race.demo)ServiceHUD(Player);
                return;
            }
            var v=Machine;
            var e=Player;
            bool prelude=gridCameras&&!gridSkipped&&!started;
            float rise=started?1:prelude?Smooth01((.741f-countdown)/.302f):Reveal(0,.586f),up=1-rise;
            // The caption must have left the tyre panel's slot before the
            // instruments rise into it. Do not cross-fade two sets of text.
            if(prelude&&countdown>.755f)StartingStrip(v,Smooth01((countdown-.755f)/.196f));
            if(prelude&&rise==0){Signal();return;}
            var gm=GUI.matrix;
            opacity=started?1:prelude?rise:Reveal(0,.31f);
            float high=-edgeY*.624f-39*up,low=edgeY*.676f+75*up;
            Image(fadeDown,-edgeX,-edgeY,1920+2*edgeX,263+edgeY,Shade(.741f));
            Image(fadeUp,-edgeX,799+edgeY*.364f,1920+2*edgeX,281+edgeY*.636f,Shade(.643f));
            Push(0,high);
            bool showingMirror=rig.seeBehind&&pilot.mirror&&rig.RearView&&!controls.reverse&&!Lens.InCar();
            if(showingMirror){
                const float w=478,h=116;
                float x=960-w*.5f,y=27;
                Panel(x-5,y-5,w+10,h+10,6,Shade(.888f));
                GUI.color=Snow(opacity);
                GUI.DrawTextureWithTexCoords(Pixels(new Rect(x,y,w,h)),rig.RearView,new Rect(1,0,-1,1));
                Box(x,y+h,w,1.14f,Snow(.395f));
            }
            LapScoring(e,69,39);
            Timing(e,v,1852,37);
            MapHUD();
            if(!e.Guided)SectorRibbon(e,showingMirror?169:42,race.time-e.lastSplitAt);
            GUI.matrix=gm;Push(0,low);
            RubberHUD(v,74,819);
            if(race.directing&&!e.Guided)TeamBoard(e);
            else DrawGauges(v,807);
            WeatherHUD(v,1428,800);
            GUI.matrix=gm;opacity=1;
            if(!started||race.time<1.186f)Signal();
            if(e.Guided||e.service==Service.Booked)ServiceHUD(e);
            else if(e.wrongWay||v.Remaining<.03f||race.NeedsPit&&e.stops==0&&e.completed+2>=race.laps){
                Banner(e.wrongWay?"行驶方向错误":v.Remaining<.03f?(v.spec.model.Electric?"电量过低，请尽快进站":"油量不足，请尽快进站"):e.completed+1>=race.laps?
                    "未按规定进站    +60 s":"本圈须驶入维修区",e.wrongWay?ruby:sun,307);
            }
            if(e.cooldown>0)Banner("暂时关闭碰撞    "+e.cooldown.ToString("0.0")+" s",ice,405);
            float aim=0,over=0;
            if(!race.ComputerDriver&&pilot.braking&&started&&!e.Guided&&!e.wrongWay&&!controls.reverse&&race.time>2){
                aim=e.ai.pace.At(v.s+Mathf.Max(6,v.Speed*.28f));
                float d=v.Speed-aim;
                if(d>.31f)over=Mathf.Clamp01(.492f+d*.203f);
            }
            slowDown=Mathf.MoveTowards(slowDown,over,uiDt*(over>0?9.1f:5.3f));
            if(slowDown>.025f&&aim>0){
                float y=728+13*(1-slowDown);
                opacity=slowDown;
                Image(pool,762,y-48,396,137,Shade(.985f));
                Pill(845,y,230,47,Shade(.782f));
                Type("制动",854,y,84,45,20,ruby,Face.Medium,Align.C);
                Title((aim*3.6f).ToString("F0")+" km/h",934,y,119,47,20,frost,Align.C);
                Box(886,y+46,148,2.2f,ruby);
                opacity=1;
            }
            if(!race.directing&&pilot.rivals&&!race.TimeTrial&&!e.Guided)Proximity();
        }
        void LapScoring(Entrant e,float x,float y){
            bool trial=race.TimeTrial;
            Image(pool,x-462,y-291,1240,795,Shade(.887f));
            float lx=trial?x:x+188;
            if(!trial){
                DropType(e.rank.ToString(),x-5,y-6,91,86,71,frost,Face.Headline);
                float dx=x+(e.rank>=10?100:58);
                Letter("POS.",dx,y+7,91,32,17,mistGrey);
                Letter("/  "+race.field.Length,dx,y+35,91,36,23,frost);
                Box(lx-34,y+11,1.4f,54,Snow(.482f));
            }
            int lap=e.completed+1;
            if(!trial)lap=Math.Min(lap,race.laps);
            DropType(lap.ToString("D2"),lx-2,y-4,102,86,55,frost,Face.Headline);
            Letter("LAP",lx+86,y+7,91,32,17,mistGrey);
            Letter(trial?"TT":"/  "+race.laps,lx+86,y+35,91,36,23,frost);
            y+=91;
            if(race.demo){
                Pill(x,y,153,34,Snow(.924f));
                Type("观摩    AUTO",x,y,153,34,17,ink,Face.Medium,Align.C);
                y+=44;
            }
            if(trial){
                DropType("TIME TRIAL",x,y,332,43,20,pearl,Face.Headline);
                DropType(Venues[Venue],x,y+34,362,44,22,frost,Face.Inter);
                if(e.best>0)DropType("PB    "+Clock(e.best),x,y+91,375,38,22,mint,Face.Headline);
            }else if(pilot.rivals||scoreboard)Positions(x,y);
        }
        void Positions(float x,float y){
            int n=race.field.Length;
            int count=Math.Min(3,n);
            int start=Mathf.Clamp(Player.rank-1,1,n-count+1);
            bool reset=timingSource!=race;
            timingSource=race;
            timingPanel=Mathf.MoveTowards(timingPanel,scoreboard?1:0,uiDt*5);
            float k=Smooth01(timingPanel),a=opacity;
            for(int pass=0;pass<2;pass++)
            for(int j=1;j<=n;j++){
                var e=Place(j);
                bool own=e.id==0;
                if(own!=(pass==1))continue;
                float slot=Mathf.Lerp(j-start,j-1,k);
                ref float position=ref runningOrder[e.id];
                if(reset||Mathf.Abs(position-slot)>2.45f)position=slot;
                else position=Mathf.Lerp(position,slot,1-Mathf.Exp(-uiDt*21));
                float show=(j>=start&&j<start+count)?1:k;
                if(show<.004f)continue;
                float h=started?1:Reveal(.068f+Mathf.Max(0,slot)*.058f,.33f);
                opacity=a*show*h;
                float u=x-32*(1-h),Y=y+position*43;
                Image(fadeRight,u,Y,356,41,own?Snow(.939f):Shade(.694f));
                Image(fadeLeft,u,Y,356,41,own?Snow(.961f):Shade(.462f));
                if(own)Box(u,Y,4,41,honey);
                var c=own?ink:frost;
                Title(j.ToString(),u+7,Y,46,40,22,c,Align.C);
                Box(u+58,Y+10,1,21,own?Shade(.309f):Snow(.33f));
                if(e.id==0)DriverLabel(e.name,u+76,Y,163,40,18.8f,c);
                else Letter(e.name,u+76,Y,163,40,18.8f,c);
                float gap=e.car.s-Machine.s;
                string label=e.done?"FINISH":e.Guided?"PIT":own?Machine.spec.model.code:
                    Mathf.Abs(gap)>race.road.length?"1 LAP":gap.ToString("+0;-0;0")+" m";
                Letter(label,u+202,Y,137,40,17.5f,own?ink:pearl,Align.R);
            }
            opacity=a;
        }
        static float SectorFlash(float t){
            float z=Mathf.Min(Mathf.Abs(t-.105f),Mathf.Abs(t-.349f))/.098f;
            return 1-Mathf.SmoothStep(0,1,Mathf.Clamp01(z));
        }
        void SectorRibbon(Entrant e,float y,float age){
            if(e.lastSector==0||age<0||age>=3.5f)return;
            float a=opacity,enter=EaseOut(age/.108f),leave=EaseOut((3.5f-age)/.39f);
            float pulse=SectorFlash(age);
            opacity*=enter*leave;
            y-=8*(1-enter)+5*(1-leave);
            const float x=721;
            float d=e.lastSplit-e.priorSplit;
            bool compare=e.splitValid&&!e.shortFirst&&e.priorSplit>0;
            Color c=!e.splitValid?ruby:e.shortFirst?sun:!compare?ice:d<=0?mint:ruby;
            Panel(x,y,478,64,6,Shade(.855f));
            Box(x,y+1,478,62,A(c,.055f+.19f*pulse));
            Box(x+3,y+8,3,48,c);
            Letter("S"+e.lastSector,x+12,y,68,64,24.6f,c,Align.C);
            Box(x+80,y+15,1,34,Snow(.28f));
            Digits(Clock(e.lastSplit),x+91,y,214,64,30,Color.Lerp(frost,c,pulse),Align.C);
            Box(x+314,y+15,1,34,Snow(.28f));
            if(compare)Digits(Delta(d),x+320,y,151,64,21,c,Align.C);
            else Type(!e.splitValid?"本圈无效":e.shortFirst?"发车圈":"首次计时",x+320,y,151,64,19.5f,c,Face.Medium,Align.C);
            if(pulse>0)Box(x+5,y+61,468,2.5f,A(c,pulse));
            opacity=a;
        }
        void Timing(Entrant e,Vehicle v,float x,float y){
            Image(pool,x-752,y-270,1199,756,Shade(.83f));
            Image(pool,x-579,y-129,914,462,Shade(.706f));
            var c=e.invalid==Invalid.None?frost:ruby;
            Letter("LAP TIME",x-446,y+15,154,46,17.6f,c,Align.R);
            DropType(TapeTime(e.lapTime),x-292,y-4,292,81,52,c,Face.Instruments,Align.R);
            Box(x-382,y+79,382,1.1f,Snow(.478f));
            Word(race.directing?"本场最佳":"个人最佳",x-382,y+98,18,mistGrey);
            Digits(Clock(race.directing?e.best:Record.best),x-276,y+86,276,49,26,honey,Align.R);
            if(e.invalid!=Invalid.None){
                Panel(x-306,y+143,306,40,5,Shade(.737f));
                Type(InvalidReason[(int)e.invalid]+"    ·    本圈无效",x-306,y+143,290,40,19,ruby,Face.Medium,Align.R);
            }else if(best!=null&&race.TimeTrial&&e.started){
                float d=best.Delta(v.s,e.lapTime);
                Letter("DELTA",x-382,y+135,96,43,17.5f,pearl);
                Digits(Delta(d),x-258,y+134,258,45,24.7f,d<=0?mint:ruby,Align.R);
            }
            if(e.penalty>0)DropType("+"+e.penalty.ToString("0.0")+" s",x-376,y+186,376,36,21,sun,Face.Headline,Align.R);
        }
        void Proximity(){
            var v=Machine;
            for(int i=1;i<race.field.Length;i++){
                var e=race.field[i];var d=e.car.position-v.position;
                float f=d.Dot(v.Forward),r=d.Dot(v.Right);
                if(f>3.36f||f< -7.81f||Mathf.Abs(r)<1.15f||Mathf.Abs(r)>5.85f||e.Guided||e.done)continue;
                int dir=r>0?1:-1;
                var c=d.Sq<14?ruby:sun;
                float x=960+dir*505,y=552-6.21f*f;
                Image(pool,x-95,y-87,190,174,A(c,.266f));
                Angle(x,y,41,dir,c,5.4f);
            }
        }
        // Keep pedal feedback and the countdown visible without
        // drawing a map and timing tables over the bodywork.
        void StartingStrip(Vehicle v,float fraction){
            opacity=fraction*Smooth01((Director.GridSeconds-countdown)*4.66f);
            float y=973+edgeY*.67f+21*(1-fraction);
            Image(fadeUp,-edgeX,y-189,1920+2*edgeX,305+edgeY*.35f,Shade(.839f));
            Image(fadeDown,-edgeX,-edgeY,1920+2*edgeX,279+edgeY,Shade(.577f));
            var model=v.spec.model;
            string name=model.make+"   "+model.name;
            DropType(name,73,y-4,675,57,FitLabel(name,32,672,Face.Headline),frost,Face.Headline);
            DropType(controls.withPad?"Y    跳过镜头":"C    跳过镜头",1503,y+3,341,44,18,pearl,Face.Medium,Align.R);
            if(!race.ComputerDriver){
                const float x=794,w=332;
                // Idle speed is nonzero with both feet off the pedals.
                // Show the commanded opening independently from shaft speed.
                float gas=Mathf.Clamp01(v.requestedThrottle);
                Pill(x,y+16,w,6,Snow(.289f));
                if(gas>0)Pill(x,y+16,w*gas,6,mint);
                DropType("油门",x,y+25,60,35,18,porcelain,Face.Medium);
                DropType(Mathf.RoundToInt(100*gas)+"%",x+46,y+26,62,34,20,frost,Face.Instruments,Align.R);
                int value=Mathf.RoundToInt(model.Electric?Mathf.Abs(v.battery.NetKW):v.rpm);
                DropType(value.ToString(),x+w-150,y+26,102,34,20,frost,Face.Instruments,Align.R);
                DropType(model.Electric?"kW":"rpm",x+w-42,y+25,42,35,18,porcelain,Face.Inter,Align.R);
            }
            opacity=1;
        }
        void Signal(){
            if(race.TimeTrial){
                if(!started)Banner("飞驰起步    /    冲线开始计时",pearl,286);
                return;
            }
            float k=started?Smooth01((1.18f-race.time)*2.14f):gridCameras?Smooth01((Director.GridSeconds-countdown)*6):Reveal(0,.39f);
            // Keep the same optical centre during all three shots, on a
            // manual skip and in the final driving view. The closest edge
            // clears the virtual mirror even at maximum type expansion.
            int n=Mathf.Clamp(StartCount,1,3);
            float beat=gridCameras?Director.GridSeconds/3:n==3?Director.GridSeconds-2:1;
            float elapsed=started?race.time:(n-1)*(gridCameras?beat:1)+beat-countdown;
            float phase=Mathf.Clamp01(elapsed/(started?1.18f:beat));
            float enter=1-EaseOut(elapsed/.211f);
            float release=Smooth01((phase-.866f)/.134f);
            float cy=238+8*enter-(started?13*(1-k):0);
            opacity=k*(started?1:1-.19f*release);
            float width=started?592:471;
            Image(pool,960-.5f*width,cy-177,width,369,Shade(.698f));
            // A pair of fine hairlines closes on each digit. On release
            // they travel out with the word, leaving the sight line clear.
            float inset=started?141+109*EaseOut(phase):n==1?58:88;
            float span=started?113*(1-phase):132-103*Smooth01(phase);
            var rule=Snow((started?.84f:.79f)*(1-.57f*enter)*(1-release));
            Image(fadeRight,960-inset-span,cy-1.25f,span,2.5f,rule);
            Image(fadeLeft,960+inset,cy-1.25f,span,2.5f,rule);
            // Scale one fixed glyph raster. Animating the font size would
            // allocate new atlas entries for every frame of the entrance.
            string mark=started?"GO":n==3?"3":n==2?"2":"1";
            float em=started?137:176;
            // Compensate for the heavier right-hand bowl and italic
            // shoulder without moving the fine timing rules.
            float left=741-(started||n==2?3:5);
            var matrix=GUI.matrix;
            var pivot=new Vector2(x0+960*unit,y0+cy*unit);
            float scale=1+.1f*enter-.041f*release;
            GUIUtility.ScaleAroundPivot(new Vector2(scale-(started?.182f:.057f)*enter,scale),pivot);
            Type(mark,left,cy-97,438,200,em,Shade(.783f),Face.Grid,Align.C);
            Type(mark,left,cy-100,438,200,em,frost,Face.Grid,Align.C);
            GUI.matrix=matrix;
            opacity=1;
        }
        void Banner(string text,Color c,float y){
            Image(fadeLeft,670,y,290,59,Shade(.911f));
            Image(fadeRight,960,y,290,59,Shade(.911f));
            Box(853,y+57,214,2,A(c,.826f));
            DropType(text,663,y,594,56,22,c,Face.Medium,Align.C);
        }
    }
}
