using System;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] Options={"驾驶辅助","画面设置","赛道信息","操作说明","音乐与声音","Xbox 手柄"};
        static readonly string[] Stages={"关闭","低","标准","高"};
        static readonly string[] Quality={"性能","均衡","高","最高"};
        static readonly string[] Shift={"手动","自动"};
        static readonly string[] Hints={
            "转向辅助会随车速收紧转向范围，并在车尾滑动时提供适量反打。",
            "牵引力控制会在驱动轮空转时减小发动机扭矩。",
            "稳定控制会抑制过大的偏航，帮助车尾恢复稳定。",
            "防抱死制动会根据每个车轮的滑移率分别调整制动力。"};
        static readonly string[,] Bindings={
            {"转向","A   /   D","左摇杆"},{"油门","W","RT"},{"制动与自动倒挡","S","LT"},{"手刹","空格","A"},
            {"升挡   /   降挡","E   /   Q","RB   /   LB"},{"切换镜头","C","Y"},{"向后看","V   /   Shift","按住右摇杆"},
            {"进站辅助 / 加油选择","P","方向键上"},{"预选进站轮胎","T","方向键右"},{"切换动态行车线","G","方向键左"},
            {"赛道救援","R","X"},{"隐藏或显示信息","H","方向键下"},{"查看实时排名","Tab","按下左摇杆"},
            {"拍照模式","F","View"},{"暂停与继续","Esc","Menu"},{"菜单选择","W A S D   /   方向键","方向键   /   左摇杆"},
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
            for(int i=0;i<Options.Length;i++)if(Tab(77+i*295f,137,291,72,Options[i],optionTab==i,23))optionTab=i;
            OptionReveal();
            if(optionTab==5)PadSetup();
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
                        Word(Bindings[q,0],x+24,ny,21,frost);
                        Word(Bindings[q,1],x+358,ny,21,acid);
                        Word(Bindings[q,2],x+620,ny,21,cloud);
                    }
                }
                Word(controls.withPad?"右摇杆环顾，追车可绕车一周。回放按住左摇杆再按方向键选择座位，↑ 转播、← 驾驶、→ 副驾、↓ 中央。":(DrivingPassenger?"回放按 1 选转播、2 选驾驶位、3 选副驾驶、4 选中央车载。":"回放按 1 选转播、2 选驾驶位、4 选中央车载。")+"比赛中直接移动鼠标环顾，右键回正。自动挡下停车后继续制动即可倒车。",84,930,20,cloud);
            }else{
                float x=76,w=877,h=71,y=262;
                var a=pilot.aids;
                StudioPane(x-6,246,w+12,674,33,-1,.713f);
                StudioPane(993,246,857,674,33,-1,.595f);
                x+=13;w-=26;
                if(optionTab==0){
                    Select(x,y,w,h,"转向辅助",ref a.steer,Stages);y+=h;
                    Select(x,y,w,h,"牵引力控制  TCS",ref a.tc,Stages);y+=h;
                    Select(x,y,w,h,"稳定控制  ESC",ref a.stability,Stages);y+=h;
                    Toggle(x,y,w,h,"防抱死制动  ABS",ref a.abs);y+=h;
                    int dx=Cycle(x,y,w,h,"变速箱",Shift[a.automatic?1:0]);
                    if(dx!=0)a.automatic=!a.automatic;y+=h;
                    Toggle(x,y,w,h,"雨天自动换胎",ref pilot.automaticWet);y+=h;
                    Toggle(x,y,w,h,"手柄振动",ref pilot.feedback);y+=h;
                    Range(x,y,w,h,"振动强度",ref pilot.padStrength,0,100,"%",5,null,pilot.feedback);
                    if(Button(1139,752,536,76,"恢复标准辅助")){
                        pilot.aids=new Assists();pilot.automaticWet=pilot.feedback=true;pilot.padStrength=60;
                        Notice("已恢复标准驾驶辅助");
                    }
                    DisplayCN("驾驶辅助",1041,292,725,66,34,porcelain);
                    for(int j=0;j<4;j++){
                        Box(1043,409+74*j,11,2,honey);
                        Word(Hints[j],1068,394+74*j,20,sand);
                    }
                }else if(optionTab==1){
                    DisplaySettings(x,y,w);
                }else if(optionTab==4){
                    ListeningRoom(x,y,w);
                }else{
                    int nextCamera=Cycle(x,y,w,h,"驾驶镜头",DrivingAngles[ActiveView]);y+=h;
                    if(nextCamera!=0)StepDriveAngle(nextCamera);
                    Toggle(x,y,w,h,"动态行车线",ref pilot.guide);y+=h;
                    Toggle(x,y,w,h,"制动提示",ref pilot.braking);y+=h;
                    Toggle(x,y,w,h,"踏板与转向输入",ref pilot.showInputs);y+=h;
                    Toggle(x,y,w,h,"计时赛幽灵车",ref pilot.ghost);y+=h;
                    Toggle(x,y,w,h,"对手与车距",ref pilot.rivals);y+=h;
                    Select(x,y,w,h,"赛道小地图",ref pilot.mapView,MapViews);y+=h;
                    Toggle(x,y,w,h,"后视镜",ref pilot.mirror);
                    Word("按 N 或左摇杆键加方向键右，切换全图与跟车地图。",1044,748,21,pearl);
                    Word("按 M 或左摇杆键加方向键下，切换天气雷达范围。",1044,808,21,pearl);
                    DisplayCN("计时与进站",1041,292,725,66,34,porcelain);
                    Word("计时挑战会保存有效的最快圈。再次驾驶时可与幽灵车比较。",1044,391,21,sand);
                    Word("四轮出界、撞墙、救援和进站都会使该圈失去纪录资格。",1044,451,21,sand);
                    Word("直接驶入维修区即可选胎，换胎时可取消加油，加油时能提前停止。",1044,511,21,sand);
                    Word("暂停可选换胎与补给量。补给时按 P 或方向键上提前结束。",1044,571,21,sand);
                    Word("四轮出界加罚 2 秒，赛道救援每次加罚 3 秒。",1044,631,21,sand);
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
            Chrome("制作人员与素材许可","SIM GT    /    "+Version);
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
