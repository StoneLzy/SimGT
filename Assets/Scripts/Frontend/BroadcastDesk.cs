using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        int toolFocus;
        bool teamTools,leanTeam,touchLive;
        bool LiveHeld=>controls.teamHold||touchLive;
        const int ToolsCount=8;
        static Rect ToolTile(int i)=>new Rect(459+i*114,915,108,62);
        static Rect InputTile(int i)=>new Rect(459+i*152,915,144,62);
        static readonly Rect ToolSwitch=new Rect(437,691,205,39),DirectSwitch=new Rect(653,691,217,39);
        void SwapTools(){
            hud=true;teamTools=!teamTools;touchLive=false;
            race.Intervene(default);
            sound.Cue(ClubCue.Move);
        }
        void CycleTeamView(){
            do teamAngle=Roll(teamAngle,1,TeamCameras.Length);
            while(coachLens==Viewpoint.Passenger&&!BroadcastPassenger);
            director.ResetHead();director.Cut();
            Notice(coachLens==Viewpoint.Trackside?"赛道转播":
                DrivingAngles[coachLens==Viewpoint.Passenger?5:coachLens==Viewpoint.Centre?6:(int)coachLens],1.3f);
        }
        void SelectTool(int pick){
            sound.Cue(ClubCue.Move);
            toolFocus=pick;
            switch(pick){
                case 0:CycleTeamView();break;
                case 1:CycleBroadcastTarget(-1);break;
                case 2:CycleBroadcastTarget(1);break;
                case 3:liveTiming=!liveTiming;break;
                case 4:
                    if(!liveTiming)liveTiming=true;
                    else CycleGap();
                    break;
                case 5:liveTiming=false;leanTeam=!leanTeam;break;
                case 6:Change(Page.Pause);OpenSettings();break;
                case 7:
                    Change(Page.Pause);
                    RequestConfirmation("退出指挥比赛？","本场未完成的目标、经验和成绩将不予结算。",
                        InTeamEvent?"返回指挥生涯":"返回首页",LeaveEvent);
                    break;
            }
        }
        void ToolRow(bool pad){
            int hint=toolFocus;
            for(int i=0;i<ToolsCount;i++){
                string label=i switch{
                    0=>"换镜头",1=>"前一辆",2=>"后一辆",3=>liveTiming?"回转播":"实时计时",
                    4=>"差距基准",5=>leanTeam?"完整信息":"精简信息",6=>"快捷设置",_=>"退出比赛"};
                var b=ToolTile(i);
                bool focus=PitPoint(b)||toolFocus==i,on=i==3&&liveTiming||i==5&&leanTeam;
                if(PitPoint(b))hint=i;
                TeamButton(b,on?ice:A(polar,focus?.195f:.112f),focus);
                Type(label,b.x,b.y,b.width,b.height,20,on?carbon:frost,Face.Medium,Align.C);
            }
            string tip=hint switch{
                0=>CameraNames[(int)coachLens],1 or 2=>"观察其他赛车时仍指挥本队车手",
                3=>liveTiming?"回到实况画面":"查看全场名次、圈速和差距",
                4=>liveTiming?"当前显示    "+GapLabel:"打开实时计时，重复选择可切换基准",
                5=>"切换轮胎、天气、计时和地图信息",
                6=>"暂停比赛并打开设置",_=>"退出前需要确认"};
            Type(tip,463,989,459,43,18,pearl,Face.Medium);
            Type(pad?"← →   选择      A   确定      ↓   隐藏      LB   指挥":"A / D   选择      ENTER   确定      H   隐藏      空格   指挥",
                914,989,447,43,16,cloud,Face.Medium,Align.R);
        }
        void TeamHeading(Entrant entry,bool pad){
            void Badge(Rect b,string key,string caption,bool on){
                float blink=on?.16f+.08f*Mathf.Sin(interfaceClock*6f):0;
                TeamButton(b,on?A(azure,blink):A(polar,.091f),PitPoint(b));
                if(on)Rim(b.x,b.y,b.width,b.height,14,lagoon,1.6f);
                InlineKey(key,b.x+39,b.y+19.5f,false,26);
                Type(caption,b.x+75,b.y,b.width-80,b.height,17.4f,on?lagoon:pearl,Face.Medium);
            }
            Badge(ToolSwitch,pad?"LB":"空格",teamTools?"返回指挥":"观赛工具",teamTools);
            Badge(DirectSwitch,pad?"RB":"SHIFT",LiveHeld?"直接指挥中":"按住干预",LiveHeld);
            string text;Color c;
            if(entry.service==Service.Booked){
                string why=entry.booking switch{
                    PitReason.Mandatory=>"规定进站",PitReason.Energy=>"续航不足",
                    PitReason.Surface=>"路面积水变化",PitReason.Tyres=>"轮胎磨损",
                    PitReason.Impact=>"碰撞检修",_=>"本圈进站"
                };
                text="PIT    /    "+why+"    ·    "+StopLabel(entry);
                c=Color.Lerp(pearl,honey,.58f+.42f*Mathf.Cos(5.3f*interfaceClock));
            }else if(liveTiming||teamTools||BroadcastTarget!=0){
                text="焦点   "+BroadcastLabel+"      /      "+(liveTiming?GapLabel:"指挥本车");c=lagoon;
            }else if(InTeamEvent){
                var r=RunningRound;
                int n=Mathf.Min(r.goal,r.Progress(race));
                text="第 "+plan.commandRound+" 站    /    "+r.Task+"      "+n+" / "+r.goal;c=n==r.goal?mint:honey;
            }else{
                text="基础节奏    "+RadioLabel[(int)race.PaceOrder]+"     /     "+(pad?"↓":"H")+"  隐藏信息";c=pearl;
            }
            Type(text,896,691,474,39,FitLabel(text,18,465,Face.Medium),c,Face.Medium,Align.C);
        }
        string LiveStatus(){
            if(!started||!Player.started)return "起步后可直接指挥";
            var u=race.Intervention;
            if(u.brake>.02f)return "要求制动    "+(u.brake*100).ToString("F0")+"%";
            if(u.throttle>.02f)return "要求加速    "+(u.throttle*100).ToString("F0")+"%";
            if(u.overtake)return "寻找安全空隙，尝试超车";
            if(u.slipstream)return "寻找前车尾流";
            if(u.lane!=0)return u.lane<0?"观察左侧空间，准备向左变线":"观察右侧空间，准备向右变线";
            return "等待即时指令，松开后恢复车手控制";
        }
        PitWallInput HeldCommand(){
            if(!touchLive)return controls.teamAction;
            int tile=-1;
            for(int i=0;i<6;i++)if(PitPoint(InputTile(i)))tile=i;
            return new PitWallInput(tile==0,tile==1,tile==2?1:0,tile==3?1:0,tile==4?-1:tile==5?1:0);
        }
        void LiveInputs(bool pad){
            var u=race.Intervention;
            for(int i=0;i<6;i++){
                string key=pad?i switch{0=>"Y",1=>"A",2=>"RT",3=>"LT",4=>"←",_=>"→"}:
                    i switch{0=>"E",1=>"Q",2=>"W",3=>"S",4=>"A",_=>"D"};
                string label=i switch{0=>"超车",1=>"尾流",2=>"加速",3=>"制动",4=>"靠左",_=>"靠右"};
                bool on=i switch{0=>u.overtake,1=>u.slipstream,2=>u.throttle>.02f,3=>u.brake>.02f,4=>u.lane<0,_=>u.lane>0};
                Rect b=InputTile(i);
                TeamButton(b,on?ice:A(polar,.112f),false);
                InlineKey(key,b.x+31,b.y+31,on,29);
                Type(label,b.x+58,b.y,82,b.height,20,on?carbon:frost,Face.Medium);
            }
            Type(touchLive?"拖到上方指令并按住，松开鼠标交还控制。":
                "松开 "+(pad?"RB":"SHIFT")+" 后恢复原有节奏。车手会在并排、制动或失去抓地时优先保留安全空间。",
                461,989,902,43,17.6f,pearl,Face.Medium);
        }
        void PedalOverlay(){
            if(BroadcastTarget!=0||coachLens!=Viewpoint.Trackside&&coachLens!=Viewpoint.Chase&&coachLens!=Viewpoint.Near)return;
            var own=cars[0];
            Vector3 top=own.hull.TransformPoint(new Vector3(0,own.model.height,own.model.BumperBias));
            var cam=rig.camera;
            var p=cam.WorldToViewportPoint(top);
            if(p.z<1||p.x<.05f||p.x>.95f||p.y<.05f||p.y>.91f)return;
            float x=p.x*(1920+2*edgeX)-edgeX,y=(1-p.y)*(1080+2*edgeY)-edgeY-47;
            if(y>651||y<45||!RoofInSight(0,cam.transform.position,top))return;
            HudTrack(x-77,y+11,72,9);HudTrack(x+5,y+11,72,9);
            float stop=72*Mathf.Clamp01(Player.car.brake);
            Pill(x-5-stop,y+11,stop,9,ruby);
            Pill(x+5,y+11,72*Mathf.Clamp01(Player.car.throttle),9,mint);
            Dot(x,y+15,3.3f,lagoon);
        }
    }
}
