using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] RadioLabel={"常规","追击","超车","防守","保胎省油","全力","进站"};
        static readonly string[] RadioKey={"1","2","3","4","5","6","P"};
        static readonly string[] Instruction={
            "恢复常规节奏，按车距决定攻防","提升节奏，尽量缩短差距","找空隙超车，完成后恢复原节奏",
            "保护入弯线路，拉开距离后恢复原节奏","提前收油，减少轮胎滑动","缩小制动余量，失误风险上升","驶入维修区后可选胎和补给"
        };
        static readonly Viewpoint[] TeamCameras={
            Viewpoint.Trackside,Viewpoint.Chase,Viewpoint.Near,Viewpoint.Cockpit,
            Viewpoint.Passenger,Viewpoint.Centre,Viewpoint.Bonnet,Viewpoint.Bumper
        };
        int radioFocus,teamAngle;
        Viewpoint coachLens=>TeamCameras[teamAngle];
        float confirmRadio,showIntent;
        int intentCar;
        Intention shownIntent;
        DriverOrder radioMode;
        string radioStatus;
        readonly float[] radioLevels=new float[7];

        void DriverSelector(WeekendPlan p)
        {
            const float y=919;
            Panel(85,y,356,55,24,Shade(.39f));
            if(CareerGridLocked){
                Dot(112,y+27.5f,5.5f,mint);
                Type("指挥生涯",131,y,118,55,19,pearl,Face.Medium);
                Box(253,y+15,1,25,Snow(.22f));
                Type("车队指挥",268,y,151,55,21,frost,Face.Medium,Align.C);
            }else for(int i=0;i<2;i++){
                float x=89+174*i;bool directing=i==1;
                bool click=Hit(new Rect(x,y+3,173,49),out bool hot);
                if(click)p.directing=directing;
                float h=Hover(hot,click),z=Held(p.directing==directing);
                Panel(x,y+4,173,47,21,Snow(.05f*h+.95f*z));
                if(h>0)Rim(x-2,y+2,177,51,23,A(ice,h),2.3f);
                string key=p.directing==directing?LaunchKey:hot&&keyboard?ConfirmKey:DriverKey;
                ButtonCaption(x,y+3,173,49,directing?"车队指挥":"亲自驾驶",21,Color.Lerp(pearl,carbon,z),
                    Face.Medium,z>.5f,false,key);
            }
            if(CareerGridLocked){StartSelector(p,452,y,541,55);return;}
            StartSelector(p,452,y,302,55);
            int position=Session.GridPosition(p.startPosition,p.Count);
            int step=Cycle(764,y,229,55,"发车位","P"+position+" / "+p.Count);
            if(step!=0)p.startPosition=1+Roll(position-1,step,p.Count);
        }
        void ResetRadio()
        {
            radioFocus=teamAngle=toolFocus=0;intentCar=-1;
            ResetBroadcast();teamTools=leanTeam=touchLive=false;
            shownIntent=Intention.Launch;
            confirmRadio=showIntent=-100;
            radioStatus=null;
            for(int i=0;i<radioLevels.Length;i++)radioLevels[i]=0;
        }
        static Rect RadioTile(int i)=>new Rect(459+i*130,915,124,62);
        void SendTeam(int pick)
        {
            radioFocus=pick;
            if(pick==6){
                if(race.BoxAvailable)PitRequest();
                else Notice(race.RescueDelay>0?"等候救援":"最后一圈，车手将直接冲线",1.7f);
                return;
            }
            if(!race.Order((DriverOrder)pick))return;
            confirmRadio=interfaceClock;
            sound.Cue(ClubCue.Radio);
        }
        static readonly Rect RadioLine=new Rect(1179,737,206,50);
        void TeamKeys()
        {
            if(controls.hud){hud=!hud;director.ResetHead();}
            if(controls.photo){PhotoMode();return;}
            if(Player.Guided){race.Intervene(default);touchLive=false;ChooseStop();return;}
            if(hud&&PitClick(ToolSwitch)){SwapTools();return;}
            if(controls.teamMenu&&!controls.teamHold){SwapTools();return;}
            if(hud&&PitClick(DirectSwitch))touchLive=true;
            if(!controls.press&&!controls.drag)touchLive=false;
            race.Intervene(LiveHeld?HeldCommand():default);
            if(LiveHeld){
                // A / Y / arrows are now momentary controls, never duplicate
                // a normal command or change the camera on initial press.
                return;
            }
            if(controls.camera)CycleTeamView();
            if(controls.recover||hud&&PitClick(RadioLine)){
                if(race.PreferSide(race.PassSide==0?-1:race.PassSide<0?1:0)){
                    sound.Cue(ClubCue.Move);
                    Notice(race.PassSide==0?"车手自主选择超车侧":
                        (race.PassSide<0?"左侧":"右侧")+"优先，已并排时保持线路",1.7f);
                }
                return;
            }
            int step=controls.prev?-1:controls.next?1:controls.rank?0:controls.navX;
            if(controls.box){SendTeam(6);return;}
            if(controls.radioKey>0){SendTeam(controls.radioKey-1);return;}
            if(!hud){
                if(controls.accept||step!=0)hud=true;
                return;
            }
            int count=teamTools?ToolsCount:RadioLabel.Length;
            if(step!=0){
                if(teamTools)toolFocus=Roll(toolFocus,step,count);
                else radioFocus=Roll(radioFocus,step,count);
                sound.Cue(ClubCue.Move);
            }
            if(controls.accept){
                if(teamTools)SelectTool(toolFocus);else SendTeam(radioFocus);
            }else if(controls.press){
                for(int i=0;i<count;i++){
                    if(!PitClick(teamTools?ToolTile(i):RadioTile(i)))continue;
                    if(teamTools)SelectTool(i);else SendTeam(i);
                    break;
                }
            }
        }
        static string DriverMessage(Intention state,DriverOrder order)
        {
            switch(state){
                case Intention.Launch:return "起步阶段，保持发车线路";
                case Intention.Tow:return "跟紧前车，利用尾流加速";
                case Intention.Prepare:return "接近前车，准备变线";
                case Intention.PassLeft:return "向左变线，尝试超越";
                case Intention.PassRight:return "向右变线，尝试超越";
                case Intention.SideBySide:return "正在并排，保持线路";
                case Intention.CoverLeft:return "封住左侧，保留车距";
                case Intention.CoverRight:return "封住右侧，保留车距";
                case Intention.LeaveRoom:return "侧方有车，留出空间";
                case Intention.BackOut:return "收回进攻，重新找机会";
                case Intention.Conserve:return "控制滑移，提前收油";
                case Intention.Lift:return "抬油滑行，节约能量";
                case Intention.Pit:return "进入维修区，准备减速";
                case Intention.NoGap:return "没有安全空隙，暂时跟车";
                case Intention.Wet:return "湿地抓地不足，延后进攻";
                case Intention.BrakeZone:return "进入制动区，等出弯再进攻";
                case Intention.Return:return "安全返回比赛线路";
                case Intention.Finish:return "已冲线，驶离终点区";
            }
            return order==DriverOrder.Defend?"观察后车，守住比赛线路":
                order==DriverOrder.Attack?"寻找超车机会，缩短车距":
                order==DriverOrder.Hard?"全力争取圈速，缩小制动余量":
                order==DriverOrder.Push?"提高节奏，争取更快圈速":"保持节奏，按车距调整线路";
        }
        static string RaceReply(CallOutcome last)=>last switch{
            CallOutcome.Passed=>"已完成超越，恢复原节奏",
            CallOutcome.Clear=>"已拉开距离，恢复原节奏",
            CallOutcome.LostPlace=>"后车已通过，重新跟进",
            CallOutcome.Expired=>"本轮攻防结束，恢复原节奏",
            CallOutcome.TargetOut=>"已脱离对手，恢复原节奏",
            _=>null
        };
        string PaceReport(Driver ai){
            if(race.Tactical){
                int index=race.MarkedDriver;
                string name=index>=0?race.field[index].name:"等待对手";
                return RadioLabel[(int)ai.Order]+"    "+name+"   "+Mathf.CeilToInt(race.CallRemaining)+" s    /    之后"+RadioLabel[(int)race.PaceOrder];
            }
            return ai.Constraint switch{
                RaceConstraint.Alongside=>"并排争位，预留车宽",
                RaceConstraint.Braking=>"制动入弯，准备出弯",
                RaceConstraint.Following=>"前车限速，保持间距",
                RaceConstraint.Grip=>"抓地受限，控制滑移",
                RaceConstraint.Saving=>"提前滑行，保护轮胎",
                RaceConstraint.Recovery=>"恢复车身姿态",
                RaceConstraint.Pit=>Player.InBox?"正在进行进站作业":
                    race.road.Limited(Player.car.s-Player.station)?"维修区限速 "+race.PitLabel:
                    Player.service==Service.Exit?"驶离限速区，观察并线":"沿引道接近限速线",
                _=>ai.car.throttle>.985f?"全油门加速":"按赛道状况调整油门"
            };
        }
        void TeamStrip(Entrant e,bool pad){
            var ai=e.ai;
            int level=e.level;
            int xp=0,need=0;
            if(race.learning!=null)level=pilot.team.Level(0,out xp,out need);
            Timing("LV  "+level,459,740,90,42,19.8f,frost);
            HudTrack(538,760,74,4);
            Box(538,760,74*(need==0?1:(float)xp/need),4,mint);
            Type("超越   "+race.CleanPasses,636,740,98,42,18.4f,pearl,Face.Medium);
            Box(735,747,1,30,Snow(.215f));
            string state=started?PaceReport(ai):"基础节奏    "+RadioLabel[(int)race.PaceOrder];
            if(race.NeedsPit&&!race.Tactical&&e==Player&&!e.Guided&&!race.Ended&&e.completed+1<race.laps){
                var advice=race.TeamStrategy();
                if(advice.Stop)state=StrategyLabel(advice,e.car.spec.model.Electric,true);
            }
            Type(state,752,740,396,42,FitLabel(state,18,390,Face.Medium),race.Tactical?mint:pearl,Face.Medium);
            var b=RadioLine;
            TeamButton(b,A(polar,.091f),PitPoint(b));
            InlineKey(pad?"X":"R",b.x+28,b.y+25,false,27);
            Type(race.PassSide==0?"超车侧   自动":race.PassSide<0?"超车优先靠左":"超车优先靠右",
                b.x+46,b.y+2,147,45,18.1f,race.PassSide==0?frost:mint,Face.Medium,Align.C);
        }
        // Keep the gaps between touch targets open to the camera.
        void TeamButton(Rect r,Color fill,bool focus){
            Panel(r.x,r.y,r.width,r.height,14,fill);
            Rim(r.x,r.y,r.width,r.height,14,Snow(.36f),1.2f);
            if(!focus)return;
            Rim(r.x-3,r.y-3,r.width+6,r.height+6,17,Shade(.75f),3.7f);
            Rim(r.x-2,r.y-2,r.width+4,r.height+4,16,frost,2);
        }
        void TeamBoard(Entrant e)
        {
            var driver=e.ai;var v=e.car;
            int issued=(int)driver.Order;
            const float x=437,y=797,w=948;
            bool pad=controls.withPad,booked=e.service==Service.Booked;
            bool sent=interfaceClock-confirmRadio<1.59f;
            bool change=shownIntent!=driver.Intent||intentCar!=driver.Target;
            if(radioStatus==null||change&&interfaceClock-showIntent>.84f||interfaceClock-confirmRadio<.18f||radioMode!=driver.Order){
                radioMode=driver.Order;
                shownIntent=driver.Intent;intentCar=driver.Target;
                radioStatus=DriverMessage(shownIntent,driver.Order);
                showIntent=interfaceClock;
            }
            float transfer=Smooth01((interfaceClock-showIntent)/.24f);
            float pulse=1-EaseOut((interfaceClock-confirmRadio)/.57f);
            TeamHeading(e,pad);
            TeamStrip(e,pad);
            Box(x+22,y,w-44,1.4f,Snow(.45f+pulse*.52f));
            // Narrow telemetry rail. Use a fixed slot per figure and keep
            // the active order distinct from the cursor on all devices.
            Dot(x+32,y+32,5,LiveHeld?lagoon:mint);
            Type(LiveHeld?"即时干预":teamTools?"赛事转播":"车队指挥",x+49,y+10,135,43,23,frost,Face.Medium);
            Timing(LiveHeld?"LIVE INPUT":teamTools?"BROADCAST":"TEAM RADIO",x+23,y+49,159,39,16.5f,ice);
            Box(x+171,y+20,1,65,Snow(.215f));
            string message=sent?"收到，"+Instruction[issued]:radioStatus;
            if(!sent&&race.time-race.CallStamp<2.2f)message=RaceReply(race.LastCall)??message;
            if(!started&&!sent)message=race.Forming?"编队行进，可以提前下达指令":"等待发车，可以提前下达指令";
            if(!sent&&e.InspectionSeconds>0&&!e.Guided)
                message=booked?"车身受到撞击，减速回站检查":"车身受到撞击，弯道保守驾驶";
            if(race.RescueDelay>0)message="能量耗尽，救援中    "+Mathf.CeilToInt(race.RescueDelay)+" s";
            if(LiveHeld)message=LiveStatus();
            else if(teamTools)message="焦点车    "+BroadcastLabel;
            Type(message,x+194,y+9,431,47,FitLabel(message,23,423,Face.Medium),sent?mint:A(frost,.72f+.28f*transfer),Face.Medium);
            bool contact=intentCar>=0&&intentCar==driver.Target&&Mathf.Abs(driver.Gap)<101&&started;
            string rival=contact?(driver.Gap>=0?"前方  ":"后方  ")+race.field[intentCar].name+"    "+Mathf.Abs(driver.Gap).ToString("F1")+" m":driver.CoachLevel>=0?driver.Approach:"";
            if(!string.IsNullOrEmpty(rival))Type(rival,x+195,y+53,220,32,FitLabel(rival,17,217,Face.Medium),pearl,Face.Medium);
            float range=e.Range*.001f;
            string left=range>=1000?"续航估算中":(race.CriticalRange?"续航不足   ":"预计续航   ")+range.ToString("F1")+" km";
            Type(left,x+415,y+53,193,32,17,race.CriticalRange?sun:pearl,Face.Medium,Align.R);
            Box(x+627,y+20,1,65,Snow(.215f));
            if(BroadcastTarget==0){
                Timing(v.Kmh.ToString("F0"),x+636,y+9,116,68,48,frost,Align.R);
                Letter("km/h",x+757,y+28,67,36,15.4f,pearl);
            }else{
                // Split the same speed slot only while watching a rival.
                // Gear, revs and controls still belong to the team car.
                void SpeedRow(string label,float speed,float top,Color tone){
                    Type(label,x+638,top,54,32,16,tone,Face.Medium,Align.R);
                    Timing(speed.ToString("F0"),x+696,top,62,32,25,tone,Align.R);
                    Letter("km/h",x+764,top,48,32,14.4f,pearl);
                }
                SpeedRow("本车",v.Kmh,y+9,honey);
                SpeedRow("焦点车",race.field[BroadcastTarget].car.Kmh,y+40,ice);
            }
            Panel(x+816,y+18,44,47,12,Snow(.915f));
            Timing(v.spec.model.GearText(v.gear),x+816,y+18,44,47,24,carbon,Align.C);
            Timing(v.rpm.ToString("F0"),x+863,y+17,64,28,17.5f,frost,Align.R);
            Letter("RPM",x+863,y+39,64,27,13.4f,cloud,Align.R);
            HudTrack(x+655,y+78,270,4);
            Box(x+655,y+78,132*Mathf.Clamp01(v.throttle),4,mint);
            Box(x+803,y+78,122*Mathf.Clamp01(v.brake),4,ruby);
            Box(x+788,y+76,14,8,nightInk);
            if(LiveHeld){LiveInputs(pad);return;}
            if(teamTools){ToolRow(pad);return;}
            int hover=-1;
            for(int i=0;i<RadioLabel.Length;i++)if(PitPoint(RadioTile(i)))hover=i;
            for(int i=0;i<RadioLabel.Length;i++){
                var r=RadioTile(i);bool pit=i==6;
                bool on=pit?booked:i==issued;
                bool enabled=pit?race.BoxAvailable:race.CanCall;
                bool focus=(hover>=0?hover:radioFocus)==i;
                float t=radioLevels[i]=Mathf.MoveTowards(radioLevels[i],on?1:0,uiDt*6.7f);
                Color accent=pit?honey:i==2?sun:i==4?mint:ice;
                TeamButton(r,Color.Lerp(A(polar,enabled?.112f:.035f),accent,pit&&booked?t*(.84f+.16f*Mathf.Cos(6.1f*interfaceClock)):t),focus);
                var fg=Color.Lerp(enabled?frost:mistGrey,carbon,t);
                if(!pad){
                    Panel(r.x+10,r.y+18,25,26,7,Color.Lerp(Snow(.139f),Shade(.106f),t));
                    Timing(RadioKey[i],r.x+10,r.y+17,25,28,15.5f,fg,Align.C);
                }
                Type(pit&&booked?"取消进站":RadioLabel[i],r.x+(pad?0:35),r.y,r.width-(pad?0:38),r.height,pad?21.2f:18.8f,fg,Face.Medium,Align.C);
            }
            int hint=hover>=0?hover:radioFocus;
            string text=hint==6?booked?"已预约，确认可取消":!race.BoxAvailable?"最后一圈，直接冲线":Instruction[hint]:Instruction[hint];
            Type(text,x+26,y+192,429,43,17.6f,pearl,Face.Medium);
            Type(pad?"← →   选择      A   下令      Y   镜头      ↑   进站":"A / D   选择      ENTER   下令      C   镜头      H   隐藏",x+448,y+192,476,43,17,cloud,Face.Medium,Align.R);
        }
    }
}

