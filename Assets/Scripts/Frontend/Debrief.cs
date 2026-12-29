using UnityEngine;
using System;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void PauseScreen(){
            var v=Machine;
            var pos=v.Mid;
            var weather=Weather.At(plan.sky,race.time,race.road.Temperate,plan.TimeOfDay,pos.x,pos.z);
            Dark(.194f);
            Image(fadeRight,-edgeX,-edgeY,1148+edgeX,1080+2*edgeY,Shade(.941f));
            Image(fadeUp,-edgeX,668,1920+edgeX*2,412+edgeY,Shade(.746f));
            Chrome("暂停",TrackLatin[Venue]+"     /     "+(InLesson?
                (lessonIndex>=AcademyBookSize?"MASTER LICENCE":"DRIVING ACADEMY"):EventEnglish[(int)race.mode]),false);
            float a=opacity;
            float title=Reveal(0,.47f);
            var m=GUI.matrix;
            Push(-42*(1-title));
            Flag(Nations[Venue],83,192,24);
            Word(District[Venue],141,190,20,pearl);
            CourseName(Venues[Venue],77,219,866,90,65,frost);
            Word(TrackNames[Venue]+"    ·    "+(InStudy?exercise.title:EventNames[(int)race.mode]),84,319,22,pearl);
            GUI.matrix=m;
            bool playerStrip=music.External||!InStudy&&!race.demo;
            bool prepare=CanReconfigure;
            int idx=0;
            bool Choice(string label,string icon,bool enabled=true,string shortcut=null){
                float u=Reveal(.061f+idx*.041f,.32f);
                bool extra=ghost!=null&&race.TimeTrial&&!observe||InStudy&&observe;
                bool compact=playerStrip&&(extra||prepare);
                float step=compact?(prepare&&extra?61:67):playerStrip?78:83;
                float x=80-43*(1-u),y=(compact?397:413)+idx*step,w=506,h=compact?step-7:68;
                bool top=idx==0;
                idx++;
                bool submit=Hit(new Rect(x,y,w,h),out bool warm,false,enabled);
                float k=enabled?Hover(warm,submit):0;
                opacity=a*u*(enabled?1:.392f);
                var tint=Color.Lerp(pearl,ink,k);
                Panel(x,y,w,h,h*.5f,A(enamel,.775f));
                Panel(x,y,w,h,h*.5f,Snow(.986f*k));
                Rim(x,y,w,h,h*.5f,Snow(top?.409f:.165f));
                if(k>.01f)Rim(x-4,y-4,w+8,h+8,h*.5f+4,Snow(.43f*k));
                Stamp(icon,x+51+k*3,y+h*.5f,31,tint);
                Type(label,x+97+8*k,y,342,h,23,tint,k>.66f?Face.DisplayCN:Face.Medium);
                if(top||shortcut!=null||enabled&&warm&&keyboard)
                    InlineKey(shortcut??(top?controls.withPad?"MENU":"ESC":ConfirmKey),x+w-64,y+h*.5f,k>.5f);
                else Stamp("East",x+w-52+12*k,y+h*.5f,28,A(tint,.212f+.788f*k));
                opacity=a;
                return submit;
            }
            bool demoStudy=InStudy&&observe;
            if(Choice(demoStudy?"继续示范":"继续驾驶","Wheel")){Back();return;}
            if(Choice(demoStudy?"重新示范":"重新开始","Race")){
                if(InStudy){Restart();return;}
                RequestConfirmation("重新开始","本场将从头开始，已完成的两类圈速都会保留。","重新开始",Restart);
            }
            if(demoStudy&&(Choice("直接挑战","Flag",shortcut:controls.withPad?"X":"R")||
               controls.recover&&inputEntry!=Time.frameCount)){
                TakeStudy();return;
            }
            if(Choice("即时回放","Repeat",tape.written>1)){StartReplay();return;}
            if(ghost!=null&&race.TimeTrial&&!observe&&Choice(ReferenceOn?"隐藏幽灵车":"显示幽灵车","Wheel")){ToggleReference();return;}
            if(Choice("拍照模式","Camera")){PhotoMode();return;}
            if(Choice("设置与操作说明","Cog")){OpenSettings();return;}
            if(prepare&&Choice("返回发车设定","Race")){AskReconfigure();return;}
            if(Choice(InLesson?"返回驾照学院":StandardRun?"退出基准挑战":factoryRun?"结束试驾":race.FreeRun?"结束自由模式":race.TimeTrial?"结束计时":InTeamEvent?"返回指挥生涯":prepare?"退出到首页":"返回首页","GarageDoor")){
                if(race.OpenLaps||race.demo)LeaveEvent();
                else RequestConfirmation("退出本场比赛","本场成绩不计入排名。已完成的锦标赛轮次和圈速会保留。",InTeamEvent?"返回指挥生涯":"返回首页",LeaveEvent);
                return;
            }
            if(playerStrip)MusicStrip(80,892,687);
            float show=Reveal(.093f,.368f);
            float x=1070+43*(1-show),y=149,w=762;
            opacity=a*show;
            StudioPane(x,y,w,801,36,0,.88f);
            x+=47;w-=94;
            string car=v.spec.model.make+"   "+v.spec.model.name;
            CourseName(car,x,y+22,w,62,30,frost);
            Box(x,y+94,w,1,Snow(.238f));
            string lap=(Player.completed+1).ToString("D2")+(race.OpenLaps?"":"  /  "+race.laps);
            void Metric(float u,float t,string key,string value,Color color,bool cn=false){
                Word(key,u,t,17.5f,mistGrey);
                Type(value,u,t+29,269,43,cn?22:27,color,cn?Face.Medium:Face.Timing);
            }
            Metric(x,y+121,InLesson?"考题":race.OpenLaps?"模式":"名次",InLesson?DrivingSchool.Code(lessonIndex):race.FreeRun?"FREE":race.TimeTrial?"TT":"P"+Player.rank,frost);
            Metric(x+164,y+121,"圈数",lap,pearl);
            Metric(x+420,y+121,InStudy?"目标用时":"本场干净圈最佳",Clock(InStudy?TargetTime:Player.best),honey);
            Metric(x,y+213,v.spec.model.Electric?"电量":"油量",v.spec.model.Electric?(v.Remaining*100).ToString("F1")+" %":v.fuel.ToString("F1")+" L",frost);
            Metric(x+164,y+213,"轮胎寿命",((1-v.Wear)*100).ToString("F0")+" %",frost);
            Metric(x+420,y+213,"当前配方",Tyres[(int)v.tyre],frost,true);
            Box(x,y+312,w,1,Snow(.212f));
            Stamp(NowCast(weather),x+30,y+374,58,weather.shower>.06f?ice:honey);
            Title(LocalTime(weather.localHour),x+78,y+350,155,51,29,frost);
            Word(Skies[(int)plan.sky],x,y+417,18,mistGrey);
            if(Weather.WetWeekend(plan.sky))Forecast(plan.sky,Venue,race.time,x+246,y+356,w-246);
            else for(int i=0;i<4;i++){
                float tx=x+245+112*i,pct=Reveal(.12f+.041f*i,.352f);
                Stamp(NowCast(weather),tx+41,y+377+15*(1-pct),38*pct,weather.night>.5f?ice:honey);
                Letter(LocalTime(weather.localHour+i/60f),tx-7,y+407,94,34,17,A(pearl,pct),Align.C);
            }
            Box(x,y+468,w,1,Snow(.211f));
            if(InStudy){
                Type(Assignment(exercise),x,y+493,w,43,21.5f,ice,Face.Medium);
                ExplainSchool(exercise.tip,x,y+552,w,20,pearl);
                Word("借用车设定固定，转向及制动引导暂停使用。",x,y+695,18,mistGrey,w);
                opacity=a;Box(73,983,1775,1,Snow(.218f));
                KeyHint(79,1013,controls.withPad?"B":"ESC",demoStudy?"继续示范":"继续驾驶",54);Foot();
                return;
            }
            bool available=!Player.Guided&&!race.demo&&(race.OpenLaps||Player.completed+1<race.laps);
            if(race.NeedsPit)Word(Player.stops>0?"已完成规定进站":"至少进站一次",x,y+495,19,Player.stops>0?mint:sun);
            else Word("维修区",x,y+495,19,pearl);
            var exit=race.road.At(race.road.exit);
            float amount=Weather.Film(plan.sky,race.PitOutTime(Player),exit.p.x,exit.p.z);
            string water=amount>.73f?"积水":amount>.403f?"湿滑":amount>.065f?"潮湿":"干燥";
            string info=available?"预计出站时路面"+water+"    /    建议"+Tyres[(int)race.Suggested(Player)]:
                Player.Guided?"自动进站中":race.demo?"观摩模式":"最后一圈，可直接驶入";
            if(available&&race.NeedsPit){
                var strategy=race.TeamStrategy();
                if(strategy.Stop)info=StrategyLabel(strategy,v.spec.model.Electric);
            }
            Word(info,x+167,y+495,FitLabel(info,19,w-171,Face.CN),available?ice:mistGrey,w-167,Align.R);
            bool canEdit=available||!race.demo&&Player.service==Service.Entry;
            int dx=Cycle(x-15,y+528,w+30,56,"进站轮胎",Player.keepSet?"保留原胎":Tyres[(int)Player.order],canEdit);
            if(dx!=0)NextTyre(dx);
            bool electric=v.spec.model.Electric;
            Range(x-15,y+587,w+30,56,electric?"补充电量":"补油量",ref Player.energyOrder,
                Player.keepSet?(electric?5:1):0,v.Capacity,electric?" %":" L",electric?5:1,FuelLabel(Player),canEdit);
            string dwell=(Player.InBox?Mathf.Max(0,Player.serviceTime-Player.boxTime):Player.EstimateService()).ToString("F1");
            Word(Player.InBox?"停车剩余  "+dwell+" s":"预计停车  "+dwell+" s    /    按实际可补给量结算",x,y+662,17.8f,mistGrey,w);
            string label=Player.Fuelling?"结束补给":Player.CanChooseSupply?
                Player.PlannedEnergy==0?electric?"充满":"加满":electric?"不补电":"不加油":
                Player.Guided?"正在离站":Player.service==Service.Booked?"取消进站辅助":"开启进站辅助";
            if(Button(x,y+702,w,61,label,false,available||(Player.Fuelling||Player.CanChooseSupply)&&!race.demo))PitRequest();
            opacity=a;
            Box(73,983,1775,1,Snow(.218f));
            KeyHint(79,1013,controls.withPad?"B":"ESC","继续驾驶",54);
            Foot();
        }
        float scoringStamp,shutterStamp=-3;
        static readonly string[] ResultHead={"名次","车手","参赛车辆","最快圈速","罚时","完赛时间"};
        static readonly float[] ResultX={650,752,951,1216,1449,1605};
        float finishStamp=-10;
        void StandingsScreen(){
            ReadPenalties();
            Frost(-edgeX,-edgeY,1920+2*edgeX,1080+2*edgeY,A(nightInk,.63f),.62f);
            Image(fadeRight,-edgeX,-edgeY,887+edgeX,1080+edgeY*2,Shade(.856f));
            Chrome("赛事结果",TrackLatin[Venue]+"     /     "+EventEnglish[(int)race.mode],false);
            var e=Player;
            bool ready=race.Classified&&scored;
            bool win=ready&&e.rank==1;
            bool trained=ready&&race.learning!=null&&race.learning.settled;
            float age=ready?Mathf.Max(0,interfaceClock-resultStamp):0;
            float intro=Reveal(.04f,.363f),count=EaseOut(age/.64f);
            float a=opacity;
            float x=79-54*(1-intro);
            Flag(Nations[Venue],x,174,22);
            Word(TrackNames[Venue],x+52,169,22,pearl);
            if(ready){
                float leap=BackEase(age/.476f);
                if(win)Image(pool,x-180,144,778,399,A(honey,.197f*leap));
                var color=win?honey:frost;
                LightType("P"+e.rank,x-9,201+33*(1-leap),337,179,121+14*leap,color);
                if(win)ChampionBadge(x+337,290,161,age);
                else Stamp("Flag",x+283,295,81*leap,A(pearl,.873f));
            }else{
                Title("FINISH",x,220,481,127,87,frost);
                Box(x,352,312,2.5f,Snow(.17f));
                Box(x,352,312*Mathf.PingPong(pageAge,1),2.5f,honey);
            }
            string message=!ready?"等待其他车手完赛":race.demo?"观摩结束":win?"获得优胜":"比赛结束";
            Type(message,x,362,473,50,30,frost,Face.Medium);
            if(ready&&InCup)Word(series.round==4?"锦标赛总排名    P"+series.Position(0):
                "锦标赛积分    +"+Series.Table[e.rank-1]+"    /    "+series.points[0],x,430,20,honey);
            else if(ready&&InTeamEvent)Word(CareerResult,x,428,19,honey);
            else if(race.demo)Word("观摩比赛不计个人成绩与奖金",x,428,19,mistGrey);
            else if(e.penalty>0)Word("罚时已计入总用时    "+penaltyTotal,x,428,19,sun);
            else if(ready&&e.contacts==0&&e.resets==0)Word("无碰撞完赛    ·    奖金加成 25%",x,429,20,honey);
            if(e.penalty>0)Type(penaltyDetails,x,461,438,33,FitLabel(penaltyDetails,18,438,Face.Medium),sun,Face.Medium);
            void Stat(int j,string key,string result,Color color){
                float k=Reveal(.133f+j*.06f,.32f),y=508+j*83+21*(1-k);
                opacity=a*k;
                Box(x,y,438,1,Snow(.218f));
                Type(key,x,y,135,81,20,mistGrey);
                Letter(result,x+128,y,308,81,30,color,Align.R);
                opacity=a;
            }
            Stat(0,"总用时",Clock(e.finish),frost);
            Stat(1,"最快圈速",Clock(e.best),pearl);
            Stat(2,"最高时速",(topAtFlag*3.6f).ToString("F1")+" km/h",pearl);
            if(!race.demo&&ready){
                if(trained){
                    var growth=race.learning.results[0];
                    int level=pilot.team.Level(0,out int xp,out int cost);
                    Type(growth.observed?"车手观摩":"车手成长",x,751,120,44,18.2f,pearl,Face.Medium);
                    Timing("LV "+level,x+111,751,76,44,19,growth.Promoted?honey:frost);
                    Box(x+194,770,112,5,Snow(.18f));
                    Box(x+194,770,112*count*(cost==0?1:(float)xp/cost),5,mint);
                    Timing(cost==0?"MAX":"+"+growth.points+" XP",x+317,751,119,44,20,mint,Align.R);
                }
                Box(x,810,438,1,Snow(.283f));
                Word("比赛奖金",x,848,20,pearl);
                Title("+ "+Mathf.RoundToInt(award*count).ToString("N0"),x,876,308,69,39,honey);
                Letter("Cr.",x+331,887,103,56,23,honey,Align.R);
            }
            float bestTime=float.PositiveInfinity;
            foreach(var who in race.field)if(who.best>0)bestTime=Mathf.Min(bestTime,who.best);
            StudioPane(603,165,1242,638,33,0,.77f);
            for(int i=0;i<ResultHead.Length;i++)Word(ResultHead[i],ResultX[i],198,18.5f,mistGrey);
            for(int j=1;j<=race.field.Length;j++){
                float k=Reveal(.062f+.036f*j,.331f);
                float ox=(1-k)*47;
                opacity=a*k;
                float y=247+66*(j-1);
                var who=Place(j);bool own=who==e;
                if(own){
                    Panel(613+ox,y,1222,65,20,Snow(.934f));
                    Dot(632+ox,y+32,5.3f,VFX.Hex(0xb9852d));
                }else Box(637+ox,y,1165,1,Snow(.167f));
                var fg=own?ink:pearl;
                var model=who.car.spec.model;
                Title(j.ToString("D2"),ox+ResultX[0],y,66,65,23,fg);
                float nameH=trained?39:65;
                if(who.id==0)DriverLabel(who.name,ox+ResultX[1],y,194,nameH,20,fg);
                else Letter(who.name,ox+ResultX[1],y,194,nameH,20,fg);
                if(trained){
                    var g=race.learning.results[who.id];
                    string progress=g.Promoted?g.before+" → "+g.after:g.after.ToString();
                    string label=(g.observed?"AI  ":"")+"LV "+progress+(g.before==99?"    MAX":"    +"+g.points+" XP");
                    Type(label,ox+ResultX[1],y+33,192,27,15.8f,own?ink:g.Promoted?honey:mint,Face.Medium);
                }
                string name=model.make+"  "+model.code;
                Letter(name,ox+ResultX[2],y,243,65,FitLabel(name,20,239),fg);
                if(who.best==bestTime)Box(ox+ResultX[3]-13,y+23,4,19,own?azure:mint);
                Letter(Clock(who.best),ox+ResultX[3],y,228,65,21,fg);
                Letter(who.penalty>0?"+"+who.penalty.ToString("F1"):"–",ox+ResultX[4],y,145,65,20,
                    who.penalty>0?own?signal:sun:own?ink:slate);
                Title(who.done?Clock(who.finish):ready?"DNF":"…",ox+ResultX[5],y,211,65,22,fg);
            }
            opacity=a;
            if(ready&&!race.demo)CreditLine(1520,812);
            if(Button(604,866,365,76,"观看回放",false,ready)){showClosing=false;StartReplay();return;}
            if(Button(984,866,373,76,InCup?"锦标赛积分榜":InTeamEvent?"返回指挥生涯":"返回首页",false,ready)){
                if(InCup)StartCoroutine(AfterSeason());else LeaveEvent();
            }
            if(Button(1372,866,473,76,InCup?series.round<4?"进入下一站":"结束赛季":"再赛一场",true,ready)){
                if(InCup){if(series.round<4)OpenGrid();else LeaveEvent();}
                else Restart();
            }
            if(Button(604,794,177,50,"重看颁奖",false,ready,18)){Encore();return;}
            if(ownFlag!=null&&Button(792,794,210,50,"末车冲线回放",false,ready,18)){showClosing=true;StartReplay();return;}
            Box(75,984,1770,1,Snow(.161f));
            KeyHint(78,1014,controls.withPad?"B":"ESC",InTeamEvent?"返回指挥生涯":"返回首页",53);
            Foot();
        }
        System.Collections.IEnumerator AfterSeason(){
            yield return ReturnToClub();
            Change(Page.Cup);
        }
        static readonly float[] PlaybackRates={-2,-1,-.5f,.25f,.5f,1,2,4};
        bool trackingTime;
        float timeHover;
        void ToggleReplay(){
            sound.Cue(ClubCue.Transport);
            if(!play&&reelTime>=tape.End&&rate>0)Scrub(tape.Start);
            if(!play&&reelTime<=tape.Start&&rate<0)Scrub(tape.End);
            play=!play;
        }
        string TapeTime(float v)=>v<.001f?"0:00.000":Clock(v);
        void TimeBar(float x,float y,float w){
            float span=tape.End-tape.Start;
            float b=Mathf.InverseLerp(tape.Start,tape.End,reelTime);
            float age=Reveal(.018f,.441f);
            bool over=new Rect(x-6,y-29,w+12,58).Contains(controls.pointer);
            if(controls.press)trackingTime=over;
            if(!controls.drag&&!controls.press)trackingTime=false;
            timeHover=Mathf.MoveTowards(timeHover,over||trackingTime?1:0,uiDt*10);
            float t=Mathf.Clamp01((controls.pointer.x-x)/w);
            if(trackingTime){
                Scrub(tape.Start+t*span);
                clicked=true;
            }
            int step=span>151?10:span>54?5:span>25?2:1;
            for(int i=0;i*step<span;i++){
                float px=x+w*i*step/span;
                if(i*step>span*age)break;
                float h=i%5==0?11:6;
                Box(px,y-h-3,1,h,Snow(.373f));
            }
            if(Lens==Viewpoint.Trackside&&span>.1f){
                for(int i=1;i<director.shots.Count;i++){
                    float u=(director.shots[i].start-tape.Start)/span;
                    if(u>age)break;
                    float px=x+w*u;
                    Box(px-1,y+10,2,7,u<=b?A(honey,.85f):Snow(.662f));
                }
            }
            float r=2.84f+2.22f*timeHover;
            Box(x,y,w*age,r,Snow(.32f));
            Box(x,y,w*b*age,r,honey);
            float q=x+w*age*b;
            Image(pool,q-31,y-29,62,62,A(honey,.435f));
            Dot(q,y+1.4f,6.63f+timeHover*3.9f,frost);
            if(timeHover>0){
                float u=Mathf.Clamp(x+w*t,x+79,x+w-79);
                Panel(u-79,y-68,158,42,5,Shade(.955f*timeHover));
                Digits(TapeTime(tape.Start+t*span),u-79,y-68,158,42,20,Snow(timeHover),Align.C);
            }
        }
        void ReviewScreen(){
            if(inspecting&&showTravel)TravelTrace();
            if(hidden)return;
            if(TapeLabels)DriverNameplates();
            Image(fadeUp,-edgeX,685,1920+2*edgeX,395+edgeY,Shade(.976f));
            Image(fadeUp,-edgeX,757,1920+2*edgeX,323+edgeY,Shade(.857f));
            Image(fadeDown,-edgeX,-edgeY,1920+2*edgeX,169+edgeY,Shade(.727f));
            Stamp("Repeat",92,69,39,frost,play?interfaceClock*27:0);
            Title("REPLAY",131,38,198,62,29,frost);
            Box(279,57,1,24,Snow(.478f));
            Type(CameraNames[playAngle],309,39,326,60,21,pearl);
            if(Lens.CanLook()){
                Box(471,57,1,24,Snow(.391f));
                Type(controls.withPad?"右摇杆环顾   ·   按下回正":"拖动环顾   ·   右键回正",499,40,475,59,18,mistGrey);
            }else if(controls.withPad)
                Type(ReplayPassenger?"按住 LS   ↑ 转播   ← 驾驶   → 副驾   ↓ 中央":"按住 LS   ↑ 转播   ← 驾驶   ↓ 中央",499,40,615,59,17.2f,mistGrey);
            else if(Lens==Viewpoint.Trackside)
                Type(ReplayPassenger?"2  驾驶位      3  副驾驶      4  中央车载":"2  驾驶位      4  中央车载",499,40,553,59,17.2f,mistGrey);
            Letter(TrackLatin[Venue],1196,44,647,54,19,pearl,Align.R);
            var p=frame[subject].pose;
            var model=cars[subject].model;
            Digits(Mathf.RoundToInt(p.speed*3.6f).ToString(),79,735,128,74,51,frost,Align.L);
            Letter("km/h",210,753,75,49,19,pearl);
            Box(294,758,1,30,Snow(.494f));
            Title(model.GearText(p.gear),323,745,65,54,33,frost);
            Letter(Mathf.RoundToInt(p.rpm)+" rpm",387,746,153,55,19,pearl);
            if(pilot.showInputs){
                void Feed(float y,string s,float val,Color tint){
                    Letter(s,553,y-13,85,32,14.2f,mistGrey);
                    Box(610,y,109,5,Snow(.228f));Box(610,y,109*Mathf.Clamp01(val),5,tint);
                }
                Feed(760,"THR",p.throttle,mint);Feed(784,"BRK",p.brake,ruby);
                if(model.drive==Drive.AWD)Distribution(762,737,p.frontShare,p.driveTorque);
            }
            string car=model.make+"   "+model.name;
            Letter(car,861,747,489,54,FitLabel(car,20,475),frost,Align.R);
            Box(1385,758,1,30,Snow(.429f));
            Digits(TapeTime(reelTime),1412,746,236,53,26,frost,Align.R);
            Letter("/    "+TapeTime(tape.End),1657,748,184,52,20,pearl,Align.R);
            TimeBar(83,839,1757);
            if(Button(81,893,183,64,play?"暂停":"播放",true,shortcut:controls.withPad?"MENU":"SPACE"))ToggleReplay();
            bool names=cars.Length>1&&!InStudy;
            int dr=Cycle(290,892,names?264:345,65,"速度",rate.ToString("0.##")+"×");
            if(dr!=0)rate=PlaybackRates[Roll(Array.IndexOf(PlaybackRates,rate),dr,PlaybackRates.Length)];
            int dc=Cycle(names?581:676,892,names?331:414,65,"镜头",CameraNames[playAngle]);
            if(dc!=0)SelectAngle(dc);
            int ds=Cycle(names?941:1133,892,names?414:442,65,"车手",race.field[subject].name,cars.Length>1);
            if(ds!=0)SelectSubject(ds);
            if(names&&Button(1381,893,204,64,pilot.replayNameplates?"名牌   开启":"名牌   关闭",pilot.replayNameplates))
                pilot.replayNameplates=!pilot.replayNameplates;
            if(Button(1613,893,227,64,"拍照模式",shortcut:PhotoKey))PhotoMode();
            KeyHint(79,1016,controls.withPad?"B":"ESC","返回",59);
            KeyHint(372,1016,controls.withPad?"LT RT":"左右键","快进与倒带",83);
            if(cars.Length>1)KeyHint(756,1016,controls.withPad?"LB RB":"Q  E","切换车辆",82);
            KeyHint(1135,1016,controls.withPad?"Y":"C","切换镜头",58);
            KeyHint(1515,1016,controls.withPad?"↓":"H","隐藏界面",53);
        }
        void PictureScreen(){
            float flash=interfaceClock-shutterStamp;
            if(flash<.269f)Box(-edgeX,-edgeY,1920+2*edgeX,1080+2*edgeY,Snow(.559f*(1-EaseOut(flash/.269f))));
            if(hidden)return;
            float g=Reveal(0,.422f);
            opacity=Reveal(0,.262f);
            Image(fadeDown,-edgeX,-edgeY,1920+2*edgeX,149+edgeY,Shade(.664f));
            Image(fadeUp,-edgeX,891,1920+2*edgeX,189+edgeY,Shade(.852f));
            Stamp("Camera",95,67,42,pearl);
            Title("PHOTO",141,37,260,60,29,frost);
            Box(274,54,1,26,Snow(.48f));
            Letter(TrackLatin[Venue],301,37,477,60,19,mistGrey);
            float x=1398+57*(1-g),w=422,y=262,h=57;
            Panel(x-26,163,474,702,6,A(nightInk,.862f));
            Box(x-21,163,464*g,1.2f,Snow(.273f));
            Type("相机设置",x+14,184,w-27,67,25,frost,Face.Medium);
            string size=Screen.width+" × "+Screen.height;
            Letter(size,x+169,188,w-184,60,16.7f,mistGrey,Align.R);
            int index=0;
            void Parameter(string title,ref float field,int lo,int hi,float mult,string suffix){
                float k=Reveal(.067f+.029f*index++,.276f);
                opacity=k;
                int v=Mathf.RoundToInt(field*mult);
                if(Range(x+(1-k)*19,y,w,h,title,ref v,lo,hi,suffix))field=v/mult;
                y+=h;
            }
            int lens=Cycle(x,y,w,h,"焦距",director.FocalMM+" mm");
            if(lens!=0)director.StepLens(lens);
            y+=h;
            Parameter("距离",ref director.zoom,46,291,100,"%");
            Parameter("曝光",ref director.exposure,44,186,100,"%");
            Parameter("虚化",ref director.aperture,0,360,100,"%");
            Parameter("倾角",ref director.tilt,-32,32,1,"°");
            Parameter("水平",ref director.offset.x,-200,200,100," cm");
            Parameter("垂直",ref director.offset.y,-140,140,100," cm");
            opacity=Reveal(.139f,.292f);
            if(controls.withPad){
                KeyHint(817,51,"LS","平移相机",52);
                KeyHint(1054,51,"D-PAD","选择或调整",81);
            }
            if(Button(x,693,178,58,"重置",false,true,21,controls.withPad?"Y":"C"))director.PhotoDefault();
            if(Button(x+190,693,232,58,"保存照片",true,true,21,controls.withPad?"X":"SPACE"))SavePhoto();
            if(Button(x,769,422,56,"打开照片文件夹",false,true,19))OpenFolder(storage);
            KeyHint(79,1013,controls.withPad?"B":"ESC","返回",57);
            KeyHint(348,1013,controls.withPad?"RS":"拖动","环绕车辆",65);
            KeyHint(655,1013,controls.withPad?"LT RT":"滚轮","调整距离",75);
            KeyHint(965,1013,controls.withPad?"LB RB":"Q  E","切换焦距",75);
            KeyHint(1289,1013,controls.withPad?"X":"空格","保存照片",61);
            KeyHint(1609,1013,controls.withPad?"VIEW":"H","隐藏界面",74);
            opacity=1;
        }
    }
}
