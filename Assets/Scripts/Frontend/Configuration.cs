using System;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] Options={"驾驶辅助","画面设置","视角与赛道","按键与操作","音乐与声音","Xbox 手柄","车队指挥"};
        static readonly string[] Stages={"关闭","低","标准","高"};
        static readonly string[] Quality={"性能","均衡","高","最高"};
        static readonly string[] Shift={"手动","自动"};
        static readonly string[] SlowingModes={"关闭","仅收油","轻制动","加强制动与跟车"};
        static readonly string[] FollowModes={"紧跟","经典","均衡","偏松","宽松"};
#if SIMGT_ONLINE
        const float DrivingRowHeight=640f/18;
#else
        const float DrivingRowHeight=640f/17;
#endif
        static readonly string[] CornerModes={"按弯型提示","仅弯心","关闭"};
        static readonly string[] MotionLevels={"自然","轻微","增强","关闭"};
        static readonly string[] LineModes={"关闭","仅制动区","弯道引导"};
        static readonly string[] GuideStyles={"分段短线","方向箭头","连续色带"};
        static readonly string[] GuideColours={"绿黄红渐变","淡金至红"};
        void GuideLegend(){
            DisplayCN("行车提示与进站",1041,266,728,66,34,porcelain);
            Panel(1044,348,749,110,19,A(carbon,.69f));
            bool active=pilot.guide;
            if(active){
                int style=pilot.guideStyle;
                float step=646f/10f;
                for(int i=0;i<11;i++){
                    float k=i*.1f,n=pilot.brakeLine?.15f+.85f*k:k;
                    var col=GuidePaint.At(n,pilot.goldGuide);
                    float x=1095+i*step;
                    if(style==0)Panel(x-21,377,42,8,3,col);
                    else if(style==1)Angle(x,381,31,1,col,5.4f);
                    else{
                        Box(x-step*.5f,368,step+.3f,26,A(col,.433f));
                        Angle(x,381,21,1,A(col,.843f),5.4f);
                    }
                }
                Type(pilot.brakeLine?"轻制动":"无需制动",1074,404,220,35,19,sand);
                Type("重制动",1541,404,220,35,19,sand,Face.CN,Align.R);
            }else Type("动态行车线已关闭",1050,350,735,105,23,slate,Face.CN,Align.C);
            Word("起步和长直道隐藏行车线，接近弯道时淡入。",1044,482,21,honey);
            Word("颜色随车速、坡度和抓地力变化。地面制动区可单独开关。",1044,518,21,sand);
            Word("金色标记指引入弯、弯心和出弯。高速弯只标弯心。",1044,554,21,honey);
            Word("计时赛分别记录干净圈和非标准圈的最佳成绩。",1044,599,21,sand);
            Word("比赛中四轮出界加罚 2 秒，赛道救援每次加罚 3 秒。",1044,635,21,sand);
            Word("直接驶入维修区即可选胎。换胎时可取消加油，也能在暂停时预约。",1044,678,21,sand);
            Word("补给时按 P 或方向键上，可提前结束加油。",1044,719,21,sand);
            Box(1044,771,749,1,Snow(.14f));
            Word("按 N 或左摇杆键加方向键右，切换全图与跟车地图。",1044,793,21,pearl);
            Word("按 M 或左摇杆键加方向键下，切换天气雷达范围。",1044,832,21,pearl);
            Word("追车越松，弯中露出的车侧越多。方向键切档，拖动可微调。",1044,871,20,ice);
        }
        void GuideOptions(float x,float y,float w,float h){
            int mode=pilot.guide?(pilot.brakeLine?1:2):0;
            if(!Select(x,y,w,h,"动态行车线",ref mode,LineModes))return;
            pilot.guide=mode!=0;
            if(pilot.guide)pilot.brakeLine=mode==1;
        }
        // Presets leave the transmission, pit strategy and input device alone.
        static readonly (string name,int corner,int slowing,int steering,int tc,int stability,bool abs)[] AidLevels={
            ("标准",0,0,2,2,2,true),("入门",3,3,3,3,3,true),("均衡",2,2,2,2,2,true),
            ("轻度",1,1,1,1,1,true),("全部关闭",0,0,0,0,0,false)};
        void DrivingPreset(float x,float y,float w,float h,Assists a,bool editable){
            int index=-1;
            for(int i=0;i<AidLevels.Length;i++){
                var p=AidLevels[i];
                if(p.corner==a.corner&&p.slowing==a.slowing&&p.steering==a.steer&&
                    p.tc==a.tc&&p.stability==a.stability&&p.abs==a.abs){index=i;break;}
            }
            int move=Cycle(x,y,w,h,"驾驶辅助预设",index<0?"自定义":AidLevels[index].name,editable);
            if(move==0)return;
            var next=AidLevels[Roll(index<0&&move<0?0:index,move,AidLevels.Length)];
            a.corner=next.corner;a.slowing=next.slowing;a.steer=next.steering;
            a.tc=next.tc;a.stability=next.stability;a.abs=next.abs;
        }
        static readonly string[,] Bindings={
            {"转向","A   /   D","左摇杆"},{"油门","W","RT"},{"制动与自动倒挡","S","LT"},{"手刹","空格","A"},
            {"升挡   /   降挡","E   /   Q","RB   /   LB"},{"切换镜头","C","Y"},{"向后看","V   /   Shift","按住右摇杆"},
            {"进站辅助 / 加油选择","P","方向键上"},{"预选进站轮胎","T","方向键右"},{"切换动态行车线","G","方向键左"},
            {"赛道救援","R","X"},{"隐藏或显示信息","H","方向键下"},{"查看实时排名","Tab","按下左摇杆"},
            {"拍照模式",null,"View"},{"暂停与继续","Esc","Menu"},{"菜单选择","W A S D   /   方向键","方向键   /   左摇杆"},
            {"确认   /   返回","Enter  /  Esc","A   /   B"},{"保存照片","空格   /   F12","X"},
            {"开关近光灯","L","左摇杆 + Y"},{"天气雷达范围","M","左摇杆 + 方向键下"},
            {"切换地图","N","左摇杆 + 方向键右"},{"环顾   /   回正","移动鼠标   /   Z","右摇杆   /   按下"}};
        float tabTime;
        int lastTab=-1;
        void GuardBackdrop(){
            Frost(-edgeX,-edgeY,1920+2*edgeX,1080+2*edgeY,A(nightInk,.722f),.978f);
            Image(fadeRight,-edgeX,-edgeY,929+edgeX,1080+2*edgeY,Shade(.476f));
            Image(fadeUp,-edgeX,813,1920+2*edgeX,267+edgeY,Shade(.55f));
        }
        void OptionReveal(){
            if(lastTab!=optionTab){lastTab=optionTab;tabTime=interfaceClock;}
            float k=EaseOut((interfaceClock-tabTime)/.27f);
            Push(0,33*(1-k));opacity*=k;
        }
        void OptionsScreen(){
            GuardBackdrop();
            Chrome("设置","OPTIONS");
            if(controls.next||controls.prev){
                optionTab=Roll(optionTab,controls.next?1:-1,Options.Length);
                selected=1+optionTab;keyboard=true;
            }
            StudioPane(70,132,1780,82,41,-1,.58f);
            for(int i=0;i<Options.Length;i++)if(Tab(77+i*252.5f,137,248,72,Options[i],optionTab==i,23))optionTab=i;
            OptionReveal();
            if(optionTab==6)CoachSettings();
            else if(optionTab==5)PadSetup();
            else if(optionTab==3){
                for(int k=0;k<2;k++){
                    float x=76+k*912;
                    StudioPane(x,247,850,651,32,-1,.68f);
                    Word("操作",x+24,268,20,slate);
                    Word("键盘",x+358,268,20,slate);
                    Word("手柄",x+620,268,20,slate);
                    int rows=Bindings.GetLength(0)/2;
                    for(int j=0;j<rows;j++){
                        int q=k*rows+j;float ny=317+j*(575f/rows);
                        Box(x+24,ny-11,798,1,Snow(.14f));
                        if(q==2||q==3){
                            bool regular=q==2;
                            string key=regular==pilot.spaceBrake?"空格":"S";
                            if(regular)key+="   /   ↓";
                            if(Cycle(x+6,ny-10,564,45,Bindings[q,0],key,true,true)!=0){
                                pilot.spaceBrake=!pilot.spaceBrake;
                                Notice(pilot.spaceBrake?"空格 制动    /    S 手刹":"S 制动    /    空格 手刹");
                            }
                        }else if(Bindings[q,1]==null){
                            Select(x+6,ny-10,564,45,Bindings[q,0],ref pilot.photoShortcut,Actions.PhotoLabels);
                        }else{
                            Word(Bindings[q,0],x+24,ny,21,frost);
                            Word(Bindings[q,1],x+358,ny,21,acid);
                        }
                        Word(Bindings[q,2],x+620,ny,21,cloud);
                    }
                }
                Word(controls.withPad?"右摇杆环顾，追车可绕车一周。回放按住左摇杆再按方向键选择座位，↑ 转播、← 驾驶、→ 副驾、↓ 中央。":(DrivingPassenger?"回放按 1 选转播、2 选驾驶位、3 选副驾驶、4 选中央车载。":"回放按 1 选转播、2 选驾驶位、4 选中央车载。")+"比赛中直接移动鼠标环顾，右键回正。自动挡下停车后继续制动即可倒车。",84,930,20,cloud);
            }else{
                float x=76,w=877,h=71,y=262;
                var a=pilot.DriverSettings(race==null?Tune:Machine.spec.setup);
                bool sideways=a!=pilot.aids;
                StudioPane(x-6,246,w+12,674,33,-1,.713f);
                StudioPane(993,246,857,674,33,-1,.595f);
                x+=13;w-=26;
                if(optionTab==0){
                    bool editable=race==null||!race.guidanceLocked;
                    h=58;
                    DrivingPreset(x,y,w,h,a,editable);y+=h;
                    Select(x,y,w,h,"弯道转向辅助",ref a.corner,Stages,editable);y+=h;
                    Select(x,y,w,h,"减速辅助",ref a.slowing,SlowingModes,editable);y+=h;
                    Select(x,y,w,h,sideways?"漂移回正与反打":"车速转向与反打",ref a.steer,Stages);y+=h;
                    Select(x,y,w,h,"牵引力控制  TCS",ref a.tc,Stages);y+=h;
                    Select(x,y,w,h,"稳定控制  ESC",ref a.stability,Stages);y+=h;
                    Toggle(x,y,w,h,"防抱死制动  ABS",ref a.abs);y+=h;
                    int dx=Cycle(x,y,w,h,"变速箱",Shift[a.automatic?1:0]);
                    if(dx!=0)a.automatic=!a.automatic;y+=h;
                    Toggle(x,y,w,h,"雨天自动换胎",ref pilot.automaticWet);y+=h;
                    Toggle(x,y,w,h,"手柄振动",ref pilot.feedback);y+=h;
                    Range(x,y,w,h,"振动强度",ref pilot.padStrength,0,100,"%",5,null,pilot.feedback);
                    if(Button(1139,793,536,71,sideways?"恢复漂移辅助":"恢复标准辅助")){
                        int corner=a.corner,slowing=a.slowing;
                        if(sideways)pilot.driftAids=Setup.Sideways(a.automatic);
                        else{pilot.aids=new Assists();pilot.automaticWet=pilot.feedback=true;pilot.padStrength=60;}
                        if(!editable&&!sideways){pilot.aids.corner=corner;pilot.aids.slowing=slowing;}
                        Notice(sideways?"已恢复漂移辅助":"已恢复标准驾驶辅助");
                    }
                    DisplayCN(sideways?"漂移驾驶辅助":"驾驶辅助",1041,275,725,66,34,porcelain);
                    if(sideways){
                        Word("独立保存，切回常规驾驶后恢复原辅助。",1044,358,21,honey);
                        Word("起步后用二挡入弯，转向时点一下手刹。",1044,422,21,sand);
                        Word("车尾开始外滑时松开手刹，向弯外反打，用油门调角。",1044,475,21,sand);
                        Word("逐渐减小油门，车尾回正时同步回轮。",1044,528,21,sand);
                        Word("关闭反打后，方向盘完全由你的输入控制。",1044,581,21,sand);
                        Box(1044,643,730,1,Snow(.16f));
                        Word("漂移默认关闭 TCS、ESC、自动转向和减速，保留 ABS。",1044,668,20,cloud);
                        Word("在改装工坊的传动页可切换回常规驾驶辅助。",1044,718,20,cloud);
                    }else{
                    Word(editable?"先用“均衡”体验弯道辅助，也可以单独调整每一项。":"驾照测试期间暂停弯道转向和减速辅助。",1044,358,21,honey);
                    Word("开始转向后辅助修正路线，反向操作可立即接管。",1044,422,21,sand);
                    Word("入弯速度偏高时先收油，制动强度按轮胎和路面抓地力调整。",1044,475,21,sand);
                    Word("加强制动也会在快速接近前车时减速。重刹仍须自己完成。",1044,528,21,sand);
                    Word("需要超车时，松开油门再迅速踩到底可暂时接管减速。",1044,581,21,sand);
                    Box(1044,643,730,1,Snow(.16f));
                    Word("车速转向可减少高速时的过度转向，滑动时帮助反打。",1044,668,20,cloud);
                    Word("TCS 限制驱动轮空转，ESC 稳定车尾，ABS 防止制动时抱死。",1044,718,20,cloud);
                    }
                }else if(optionTab==1){
                    DisplaySettings(x,y,w);
                }else if(optionTab==4){
                    ListeningRoom(x,y,w);
                }else{
                    h=DrivingRowHeight;
                    int nextCamera=Cycle(x,y,w,h,"驾驶镜头",DrivingAngles[ActiveView]);y+=h;
                    if(nextCamera!=0)StepDriveAngle(nextCamera);
                    int follow=pilot.chaseFlex+50;
                    string feel=FollowModes[Mathf.RoundToInt(follow/25f)];
                    if(Range(x,y,w,h,"追车镜头松紧",ref follow,0,100,"%",25,feel+"   "+follow+"%",fineDrag:true))
                        pilot.chaseFlex=follow-50;
                    y+=h;
                    Select(x,y,w,h,"路感与速度感",ref pilot.rideMotion,MotionLevels);y+=h;
                    Range(x,y,w,h,"鼠标环视灵敏度",ref pilot.mouseLook,25,200,"%",5);y+=h;
                    Range(x,y,w,h,"赏车滚轮缩放",ref pilot.showcaseZoom,25,200,"%",5);y+=h;
                    GuideOptions(x,y,w,h);y+=h;
                    Select(x,y,w,h,"行车线样式",ref pilot.guideStyle,GuideStyles);y+=h;
                    int hue=pilot.goldGuide?1:0;
                    if(Select(x,y,w,h,"行车线配色",ref hue,GuideColours))pilot.goldGuide=hue==1;
                    y+=h;
                    Toggle(x,y,w,h,"地面制动区",ref pilot.brakeArea);y+=h;
                    Select(x,y,w,h,"过弯标记",ref pilot.cornerCues,CornerModes);y+=h;
                    Toggle(x,y,w,h,"仪表制动提示",ref pilot.braking);y+=h;
                    Toggle(x,y,w,h,"踏板与转向输入",ref pilot.showInputs);y+=h;
                    Toggle(x,y,w,h,"计时赛幽灵车",ref pilot.ghost);y+=h;
                    Toggle(x,y,w,h,"对手与车距",ref pilot.rivals);y+=h;
                    bool soloNames=pilot.soloNameplates;
                    if(Toggle(x,y,w,h,"单机车顶名牌",ref soloNames))pilot.soloNameplates=soloNames;
                    y+=h;
#if SIMGT_ONLINE
                    bool onlineNames=!pilot.hideOnlineNameplates;
                    if(Toggle(x,y,w,h,"联机车顶名牌",ref onlineNames))pilot.hideOnlineNameplates=!onlineNames;
                    y+=h;
#endif
                    Select(x,y,w,h,"赛道小地图",ref pilot.mapView,MapViews);y+=h;
                    Toggle(x,y,w,h,"车外视角附加后视镜",ref pilot.mirror);
                    GuideLegend();
                }
            }
            GUI.matrix=Matrix4x4.identity;opacity=Reveal(0,.216f);
            KeyHint(296,1013,controls.withPad?"LB RB":"Q  E","切换分类",75);
            if(Button(1453,1002,382,57,"制作人员与素材许可",false,true,19))Change(Page.Credits);
        }
        static readonly string[] DrivingAngles={"远距追车","近距追车","引擎盖","驾驶位","前保险杠","副驾驶位","中央车载"};
        static void OpenFolder(string folder){
            try{
                Directory.CreateDirectory(folder);
                Application.OpenURL(new Uri(folder).AbsoluteUri);
            }catch(Exception e){Debug.LogWarning("Folder: "+e.Message);}
        }
        void CreditsScreen(){
            GuardBackdrop();
            Chrome("制作人员与素材许可","SIM GT    /    v"+ReleaseVersion+(Version==ReleaseVersion?"":"    ·    Build "+Version));
            var artists=new string[]{"wallon","tiedtke    /    @Louweee___","ARjun.JS","vicent091036    /    three.js","Karol Miklas    /    Lionsharp Studios","TGRRRR    /    PolyTigr"};
            Latin("VEHICLE ART     /     CC BY 4.0",82,177,21,acid);
            for(int j=0;j<6;j++){
                float y=262+j*97+25*(1-Reveal(.053f*j));
                opacity=Reveal(.058f*j);
                var m=Model.All[j];Latin(m.make+"     "+m.name.ToUpperInvariant(),83,y,22,frost);
                Latin(artists[j],83,y+34,20,cloud);
                Box(81,y+76,651,1,Snow(.146f));
            }
            opacity=Reveal(.166f);
            Latin("ENVIRONMENT     /     DATA",821,176,22,acid);
            Word("赛道底图与建筑轮廓",821,257,21,cloud);
            Latin("© OpenStreetMap contributors    /    ODbL 1.0",821,301,25,frost);
            Word("高程数据、全景天空与地面材质",821,366,21,cloud);
            Word("铃鹿和富士的地形由日本国土地理院（GSI）高程瓦片加工生成",821,406,22,frost);
            Latin("Mapzen    /    USGS    /    Poly Haven  CC0",821,449,24,frost);
            Word("界面字体",821,518,21,cloud);
            Latin("Inter    /    Saira    /    Barlow + Condensed    /    Noto Sans SC    ·    OFL 1.1",821,559,24,frost);
            Word("实车模型经 Blender 适配，车内细节、工程参数与场地布置含估算。",821,649,21,cloud);
            Word("项目独立制作，未获汽车制造商或场地运营商的官方认证。",821,697,21,cloud);
            Word("完整作者、原作链接、许可和改动说明随游戏一并提供。",821,745,21,cloud);
            if(Button(821,841,482,75,"查看本机素材许可目录",true))OpenFolder(Path.Combine(Application.streamingAssetsPath,"Notices"));
            Foot();
        }
    }
}
