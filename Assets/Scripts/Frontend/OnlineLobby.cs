#if SIMGT_ONLINE
using UnityEngine;
using UnityEngine.InputSystem;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        int guestCar=-1,lobbyBots,lobbyDifficulty=2;
        int[] lobbyLineup;
        int lobbyDrivers;
        int LobbyModel=>guestCar<0?pilot.car:guestCar;
        Setup LobbyEntry=>LobbyModel==pilot.car?pilot.Tune:
            pilot.registered[LobbyModel]?pilot.garage[3*LobbyModel+pilot.slots[LobbyModel]]:Setup.Factory(LobbyModel);
        enum LobbyRoute { Code, Tailscale, Local }
        const string ProjectPreference="SimGT.Online.CloudProject";
        const string IpKeys="123456789.0";
        LobbyRoute lobbyRoute;
        string roomAddress="",guestProject="",roomProject="",savedProject;
        string[] localChoices=System.Array.Empty<string>();
        bool newAddress=true;
        int localChoice,relayArea,relayMode;
        UnityRelayRoom roomLink;
        static readonly string[] RelayRegions={"自动","东京","新加坡"};
        static readonly string[] RelayModes={"自动","UDP","兼容 WSS"};
        static string DefaultProject(){
            string file=System.IO.Path.Combine(Application.streamingAssetsPath,"SimGT-Project.txt");
            try{
                if(System.IO.File.Exists(file)){
                    string value=RoomInvitation.Project(System.IO.File.ReadAllText(file));
                    if(value.Length>0)return value;
                }
            }catch(System.IO.IOException){}catch(System.UnauthorizedAccessException){}
            return RoomInvitation.Project(Application.cloudProjectId);
        }
        bool UsingCode=>lobbyRoute==LobbyRoute.Code;
        bool Overlay=>lobbyRoute==LobbyRoute.Tailscale;
        string LocalIP=>localChoices.Length>0?localChoices[localChoice]:null;
        string CloudId{
            get{
                if(savedProject==null){
                    savedProject=RoomInvitation.Project(PlayerPrefs.GetString(ProjectPreference,""));
                    if(savedProject.Length==0)savedProject=DefaultProject();
                }
                return savedProject;
            }
        }
        static bool HostAddress(string value)=>DirectNetworks.Valid(value);
        bool ValidAddress(string value)=>Overlay?DirectNetworks.IsOverlay(value):DirectNetworks.IsLocal(value);
        void RefreshLocal(){
            localChoice=0;localChoices=DirectNetworks.Addresses(Overlay);
        }
        void SwitchRoute(LobbyRoute choice){
            if(lan.Active||lobbyRoute==choice)return;
            lobbyRoute=choice;roomAddress=guestProject=roomProject="";newAddress=true;
            if(!UsingCode)RefreshLocal();
            lan.Close("");ResetUI(1);
        }
        void PutDigit(char c){
            if(newAddress){newAddress=false;roomAddress=guestProject="";}
            if(roomAddress.Length<(UsingCode?12:15))roomAddress+=c;
        }
        void EraseAddress(){
            newAddress=false;
            if(roomAddress.Length!=0)roomAddress=roomAddress.Substring(0,roomAddress.Length-1);
            if(roomAddress.Length==0)guestProject="";
        }
        void SetProject(){
            string id=RoomInvitation.Project(NameClipboard);
            if(id.Length==0){Notice("请先复制 Unity 云项目的 Project ID");return;}
            if(!inspecting){
                PlayerPrefs.SetString(ProjectPreference,id);PlayerPrefs.Save();
            }
            savedProject=id;
            lan.Close("");Notice("项目已保存到本机，可以创建房间");
        }
        void PasteAddress(){
            var s=(NameClipboard??"").Trim();
            if(UsingCode){
                if(!RoomInvitation.Parse(s,out string id,out string code)){
                    Notice("请复制房主的完整邀请或房间码");return;
                }
                guestProject=id;roomAddress=code;
            }else{
                if(!ValidAddress(s)){Notice(Overlay?"请粘贴房主的 Tailscale 地址":"请粘贴房主的局域网 IPv4 地址");return;}
                roomAddress=s;
            }
            newAddress=true;lan.Close("");
        }
        void LobbyInput(){
            var k=NameDevice;if(lan.Active||k==null)return;
            if(NameCommand(k)){
                if(k.vKey.wasPressedThisFrame)PasteAddress();
                if(k.aKey.wasPressedThisFrame)newAddress=true;
            }else if(k.backspaceKey.wasPressedThisFrame||k.deleteKey.wasPressedThisFrame){
                EraseAddress();controls.back=false;
            }else if(UsingCode){
                foreach(char c in RoomInvitation.Alphabet){
                    if(c<'A'){if(DigitDown(k,c-'0'))PutDigit(c);}
                    else{
                        var key=k[Key.A+(c-'A')];
                        if(key.wasPressedThisFrame)PutDigit(c);
                        if(key.isPressed)controls.navX=controls.navY=0;
                    }
                }
            }else{
                for(int j=0;j<10;j++)if(DigitDown(k,j))PutDigit((char)('0'+j));
                if(k.periodKey.wasPressedThisFrame||k.numpadPeriodKey.wasPressedThisFrame)PutDigit('.');
            }
        }
        void BeginConnection(bool create){
            if(UsingCode){
                roomProject=!create&&guestProject.Length>0?guestProject:CloudId;
                if(roomProject.Length==0){
                    Notice(create?"房主首次创建请先粘贴项目 ID":"请让房主复制完整邀请，再粘贴加入");return;
                }
                roomLink=new UnityRelayRoom(roomProject,create?null:roomAddress,relayArea,relayMode);
                OpenLan(create?null:"127.0.0.1",29640,roomLink);
            }else{
                if(LocalIP==null){RefreshLocal();if(LocalIP==null){Notice(Overlay?"请先连接 Tailscale 并刷新":"请先连接到本地网络并刷新");return;}}
                if(!create&&!ValidAddress(roomAddress)){Notice("请选择对应的网络并检查房主地址");return;}
                OpenLan(create?null:roomAddress,29640,null,LocalIP);
            }
            newAddress=true;ResetUI(1);
        }
        void ConnectionPanel(){
            for(int j=0;j<3;j++){
                var choice=(LobbyRoute)j;
                if(Button(1071+j*239,169,228,60,j==0?"房间码":j==1?"Tailscale":"局域网",choice==lobbyRoute,true,20))
                    SwitchRoute(choice);
            }
            string tip=UsingCode?"粘贴完整邀请，或输入同一项目的房间码":Overlay?
                "输入房主的 Tailscale 地址，双方须已互通":"请输入同一局域网内的房主地址";
            Type(tip,1076,237,699,52,20,cloud);
            Panel(1071,296,466,71,16,Shade(.49f));
            Type(roomAddress.Length>0?roomAddress:UsingCode?"房间码":Overlay?"100.64.0.1":"192.168.1.20",
                1095,296,429,71,30,roomAddress.Length==0?slate:frost,Face.Medium);
            if(Button(1551,296,108,71,"粘贴",false,true,19))PasteAddress();
            if(Button(1670,296,106,71,"退格",false,roomAddress.Length>0,19))EraseAddress();
            string keys=UsingCode?RoomInvitation.Alphabet:IpKeys;
            int columns=UsingCode?5:3;
            float step=716f/columns;
            for(int i=0;i<keys.Length;i++){
                if(Button(1071+(i%columns)*step,392+i/columns*72,step-11,62,keys[i].ToString(),false,true,22))PutDigit(keys[i]);
            }
            if(!UsingCode&&Button(1549,608,226,62,"清空",false,true,19)){roomAddress="";newAddress=true;}
            if(UsingCode){
                if(CloudId.Length>0){
                    Select(1071,682,338,60,"开房线路",ref relayArea,RelayRegions);
                    Select(1425,682,352,60,"连接",ref relayMode,RelayModes);
                }else{
                    Type(guestProject.Length>0?"已读取邀请，将使用房主的项目":"首次开房需项目 ID，受邀者无需配置",1076,686,480,56,18,cloud);
                    if(Button(1550,686,225,56,"粘贴项目 ID",false,true,18))SetProject();
                }
            }else{
                int change=Cycle(1073,686,521,56,"本机地址",LocalIP??"未连接",localChoices.Length>1);
                if(change!=0&&localChoices.Length>0)localChoice=Roll(localChoice,change,localChoices.Length);
                if(Button(1614,686,161,56,"刷新",false,true,18))RefreshLocal();
            }
            string helper=UsingCode?(guestProject.Length>0?"已读取完整邀请，加入时使用房主的项目。":
                "房主选择线路。连接受限时可切换至兼容 WSS。"):Overlay?
                "未找到地址时，先打开 Tailscale 并连接。":"仅用于可信局域网，无需开放公网端口。";
            Type(lan.Status.Length==0?helper:lan.Status,1076,753,705,48,18,lan.Status.Length>0?honey:cloud);
            if(Button(1072,824,701,73,"加入房间",true,UsingCode?RoomInvitation.Code(roomAddress).Length>0:ValidAddress(roomAddress),23))
                BeginConnection(false);
        }
        void LeaveLobby(){
            if(lan.Active){LanLeave();ResetUI(1);inputEntry=Time.frameCount;return;}
            guestCar=-1;Save();Change(Page.Home);
        }
        void LobbyCar(){
            var model=Model.All[LobbyModel];
            int step=Cycle(124,420,728,66,"参赛车辆",model.name);
            if(step!=0)guestCar=Roll(LobbyModel,step,Model.All.Length);
            ModelPhoto(LobbyModel,431,356,205,porcelain);
        }
        void LobbyRoster(){
            int humans=lan.Count,bots=lan.Connected?lan.Bots:0,total=humans+bots;
            if(humans>0){
                bool refresh=lobbyLineup==null||lobbyDrivers!=humans||lobbyLineup.Length!=total;
                for(int i=0;i<humans&&!refresh;i++)refresh=lan.Car(i)!=lobbyLineup[i];
                if(refresh){lobbyLineup=Session.LanLineup(lan);lobbyDrivers=humans;}
            }
            DisplayCN("参赛名单",1072,174,466,60,32,frost);
            Timing(humans+"  /  4"+(bots>0?"     +  "+bots+" AI":""),1441,174,326,60,25,ice,Align.R);
            int rows=Mathf.Max(4,total);
            float step=444f/rows,height=step-(rows>4?6:15);
            for(int i=0;i<rows;i++){
                float y=267+step*i;
                bool self=i==lan.Slot,bot=i>=humans;
                Panel(1071,y,705,height,Mathf.Min(19,height*.27f),self?A(smokeBlue,.84f):Shade(.29f));
                Timing((i+1).ToString("D2"),1091,y,65,height,rows>4?18:22,self?honey:cloud);
                if(i>=total){Word("等待加入",1184,y+35,20,slate);continue;}
                string name=bot?Session.LanBotName(i):lan.Name(i)+(i==0?"    房主":"")+(self?"    我":"");
                int id=lobbyLineup[i];
                string model=Model.All[id].name;
                if(rows>4){
                    Type(name,1149,y,242,height,FitLabel(name,19,241,Face.Medium),bot?ice:frost,Face.Medium);
                    Type(model,1403,y,231,height,FitLabel(model,17,230,Face.CN),cloud);
                    ModelPhoto(id,1643,y+(height-44)*.5f,112,porcelain);
                }else{
                    Type(name,1183,y+8,384,45,FitLabel(name,22,382,Face.Medium),bot?ice:frost,Face.Medium);
                    Type(model,1184,y+52,383,32,FitLabel(model,17,380,Face.CN),cloud);
                    ModelPhoto(id,1563,y+12,179,porcelain);
                }
            }
        }
        void LobbyScreen(){
            Scrim(1220,false);
            Chrome("联机大厅","SIMGT ONLINE     /     "+OnlineVersion+"      •      "+((lan.Active?lan.ViaRelay:UsingCode)?"RELAY":"DIRECT"));
            if(page!=Page.Lobby)return;
            var p=pilot.plan;
            bool ready=lan.Connected;
            int course=ready?lan.Course:p.course;
            Letter("ONLINE RACE     /     4 PLAYERS   +   4 AI",98,134,850,39,19,honey);
            DisplayCN(TrackNames[course],92,175,954,94,FitLabel(TrackNames[course],58,941,Face.Medium),frost);
            Type((courses[course].length*.001f).ToString("F3")+" km      /      "+Locations[course].city,100,276,766,48,22,mistGrey);
            StudioPane(90,348,793,595,33,0,.909f);
            StudioPane(1024,131,803,812,33,0,.944f);
            if(!lan.Active){
                DisplayCN("创建房间",135,363,370,53,25,porcelain);
                Word("原厂规格",705,381,18,honey);
                LobbyCar();
                Select(124,489,728,65,"赛道",ref p.course,TrackNames);
                WeatherChooser(124,556,728,ref p.sky,ref p.period);
                int d=Cycle(124,672,728,59,"比赛圈数",p.laps+" 圈");
                p.laps=1+Roll(p.laps-1,d,12);
                int adjust=Cycle(124,733,355,55,"AI 车手",lobbyBots==0?"关闭":lobbyBots+" 名");
                lobbyBots=Roll(lobbyBots,adjust,LanRoom.MaxBots+1);
                Select(497,733,355,55,"对手强度",ref lobbyDifficulty,Level,lobbyBots>0);
                Word("所有车型可临时试驾，不影响个人车库。",140,791,17,cloud);
                if(Button(126,824,243,73,"本地赛事",false,true,22)){guestCar=-1;WorldOverview(true);return;}
                if(Button(388,824,458,73,"创建房间",true,true,23)){
                    BeginConnection(true);return;
                }
                ConnectionPanel();
            }else{
                Word(lan.ViaRelay?"房间码":lan.Host?"房主地址":"连接地址",139,398,22,cloud);
                Type(lan.Address.Length>0?lan.Address:"正在连接…",139,448,665,77,41,frost,Face.Medium);
                if(lan.ViaRelay&&roomLink!=null&&ready)Type(roomLink.Route,140,516,672,37,19,ice);
                string invite=lan.ViaRelay?RoomInvitation.Make(roomProject,lan.Address):lan.Address;
                if(Button(137,565,693,63,lan.ViaRelay?"复制完整邀请":"复制房主地址",false,ready&&invite.Length>0,21)){
                    GUIUtility.systemCopyBuffer=invite;Notice(lan.ViaRelay?"已复制，朋友粘贴完整邀请即可加入":"已复制房主地址");
                }
                if(ready){
                    Type(Hours[(int)lan.Period]+"    /    "+Skies[(int)lan.Weather]+"    /    "+lan.Laps+" 圈",139,645,680,58,24,honey);
                    Type(lan.Bots>0?"AI 车手    "+lan.Bots+" 名    /    "+Level[lan.Difficulty]:"仅真人车手",139,704,680,43,20,ice);
                }
                Type("发车后长按 ESC 或 B 退出本场。",139,764,661,43,19,mistGrey);
                Type("联机比赛不计入本地成绩，不发放奖金。",139,812,661,43,19,mistGrey);
                LobbyRoster();
                Type(lan.CanStart?"所有已加入的车手将同时发车":lan.Status,1074,732,692,53,20,cloud);
                if(Button(1071,823,266,73,lan.Host?"解散房间":"离开房间",false,true,21)){LeaveLobby();return;}
                if(Button(1351,823,424,73,lan.Host?"开始比赛":"等待房主发车",true,lan.CanStart,22))LanStart();
            }
            Foot();
        }
    }
}
#endif
