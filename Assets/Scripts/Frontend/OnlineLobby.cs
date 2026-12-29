#if SIMGT_ONLINE
using UnityEngine;
using UnityEngine.InputSystem;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        int lobbyBots,lobbyDifficulty=2;
        enum LobbyStep { Event, Cars, Connect, Join }
        LobbyStep lobbyStep;
        WeekendPlan roomPlan;
        RoomEvent lobbyMode;
        bool lobbyGarage,lobbyNoContact;
        int lobbyCup,lobbyPage,lobbyRow=-1,lobbySheet;
        Spec selectedBuild;
        int rosterCup=-1,rosterSeed;
        bool lobbyLoan;
        int[] roomSheets=System.Array.Empty<int>();
        static readonly string[] Groups={"不限组别","家用车","经典车","性能车","跑车","Hypercar","赛车","GT3","原型赛车"};
        RoomRules hostRules;
        RoomRules Rules=>lan.Connected?lan.Rules:hostRules;
        int RuleCup=>IsTour?(lan.Connected?lan.Cup:lobbyCup):0;
        bool GarageOption=>lan.Connected?lan.Garage:lobbyGarage;
        string Limits{
            get{
                var r=Rules;
                string pp=r.max==0?(r.min==0?"不限 PP":"PP ≥ "+r.min):r.min==0?"PP ≤ "+r.max:"PP "+r.min+" – "+r.max;
                if(lan.Active&&!lan.Connected)return "等待房主同步房规";
                string contact=(lan.Connected?lan.NoContact:lobbyNoContact)?"幽灵通行":"正常碰撞";
                return Groups[(int)r.group]+"    /    "+pp+"    /    "+contact;
            }
        }
        int RoomSheet(int row){
            if(row==lobbyRow)return lobbySheet;
            int current=pilot.slots[row];
            for(int i=0;i<3;i++){
                int slot=(current+i)%3;
                if((roomSheets[row]&(1<<slot))!=0)return slot;
            }
            return current;
        }
        void Recommend(RoomClass group){
            var filter=new RoomRules(group,0,0);
            int best=-1,most=0;
            float target=IsTour&&LobbyGroup.target>0?LobbyGroup.target:EntryList.StockPP(pilot.car);
            if(lobbyGarage&&(!IsTour||LobbyGroup.target==0))target=new Spec(pilot.Tune.Copy()).PP;
            float score=float.MaxValue;
            for(int i=0;i<Model.All.Length;i++){
                if(!filter.ModelAllowed(i,RuleCup))continue;
                int center=Mathf.RoundToInt(EntryList.StockPP(i)/25)*25;
                int count=new RoomRules(group,center-50,center+50).Loans(RuleCup);
                float gap=Mathf.Abs(center-target);
                if(group==RoomClass.Any?gap<score:count>most||count==most&&gap<score){
                    score=gap;best=center;most=count;
                }
            }
            hostRules=best<0?filter:new RoomRules(group,best-50,best+50);
        }

        Spec RoomSpec(){
            var build=pilot.garage[3*lobbyRow+lobbySheet];
            if(selectedBuild==null||selectedBuild.setup.car!=build.car||!WorkshopSession.Same(selectedBuild.setup,build))
                selectedBuild=new Spec(build);
            return selectedBuild;
        }
        string RoomPP(int row)=>BorrowGarage&&RoomSheet(row)!=pilot.slots[row]?
            (row==lobbyRow?RoomSpec().PP:new Spec(pilot.garage[3*row+RoomSheet(row)].Copy()).PP).ToString("F2"):
            CardRating(!BorrowGarage,row);
        void RoomChoice(int row){
            lobbyRow=-1;
            lobbySheet=row>=0&&BorrowGarage?RoomSheet(row):0;
            lobbyRow=row;
        }
        readonly System.Collections.Generic.List<int> lobbyCars=new System.Collections.Generic.List<int>();
        const int CarsPerPage=8;
        static readonly string[] EventOptions={"冲刺赛","自由练习","锦标赛"};
        bool BorrowGarage=>GarageOption&&!lobbyLoan;
        RoomEvent LobbyEvent=>lan.Connected?lan.Mode:lobbyMode;
        bool IsTour=>LobbyEvent==RoomEvent.Championship;
        Championship LobbyGroup=>Championship.Get(lan.Connected?lan.Cup:lobbyCup);
        WeekendPlan Draft=>roomPlan??pilot.plan;
        int LobbyCourse=>lan.Connected?lan.Course:IsTour?LobbyGroup.tracks[0]:Draft.course;
        Sky LobbySky=>lan.Connected?lan.Weather:IsTour?LobbyGroup.weather[0]:Draft.sky;
        DayPart LobbyHour=>lan.Connected?lan.Period:IsTour?LobbyGroup.hours[0]:Draft.TimeOfDay;
        int LobbyLaps=>lan.Connected?lan.Laps:IsTour?LobbyGroup.laps[0]:Draft.laps;
        int LobbyModel=>lobbyRow<0?pilot.car:BorrowGarage?pilot.ChassisOf(lobbyRow):lobbyRow;
        Setup LobbyEntry=>lobbyRow>=0&&BorrowGarage?pilot.garage[3*lobbyRow+lobbySheet].Copy():Setup.Factory(LobbyModel);
        void OpenLobby(){
            roomPlan=pilot.plan.Copy();roomPlan.laps=Mathf.Clamp(roomPlan.laps,1,12);
            lobbyStep=LobbyStep.Event;lobbyRow=-1;lan.Close("");
            lobbyLoan=false;Recommend(hostRules.group);
            Change(Page.Lobby,1+(int)lobbyMode);
        }
        void LobbyTo(LobbyStep step,int focus=1){
            lobbyStep=step;inputEntry=Time.frameCount;ResetUI(focus);
        }
        void PickRoomCar(bool current=true,bool loan=false){
            if(current)lobbyLoan=loan;
            lobbyCars.Clear();
            if(BorrowGarage){
                if(roomSheets.Length!=pilot.slots.Length)roomSheets=new int[pilot.slots.Length];
                for(int i=0;i<pilot.slots.Length;i++){
                    if(!pilot.Owned(i)||!Rules.ModelAllowed(pilot.ChassisOf(i),RuleCup))continue;
                    int mask=0;
                    for(int slot=0;slot<3;slot++)
                        if(Rules.Allows(pilot.garage[3*i+slot],RuleCup))mask|=1<<slot;
                    roomSheets[i]=mask;
                    if(mask!=0)lobbyCars.Add(i);
                }
                if(lobbyCars.Count==0){
                    lobbyLoan=true;
                    Notice("车库暂无合规调校，已切换至免费借车");
                }
            }
            if(!BorrowGarage)for(int i=0;i<Model.All.Length;i++)
                if(Rules.LoanAllowed(i,RuleCup))lobbyCars.Add(i);
            int target=current?(BorrowGarage?pilot.Parked:pilot.car):lobbyRow;
            int index=Mathf.Max(0,lobbyCars.IndexOf(target));
            if(current||lobbyCars.Count==0||lobbyCars[index]!=lobbyRow)
                RoomChoice(lobbyCars.Count==0?-1:lobbyCars[index]);
            lobbyPage=index/CarsPerPage;
            LobbyTo(LobbyStep.Cars,(GarageOption?3:1)+index%CarsPerPage);
        }
        int[] lobbyLineup;
        int lobbyDrivers;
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
            lan.Close("");ResetUI(1+(int)choice);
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
            var k=NameDevice;if(lan.Active||k==null||lobbyStep!=LobbyStep.Join)return;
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
            if(!create)lobbyRow=-1;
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
        void ConnectionPanel(bool join){
            for(int j=0;j<3;j++){
                var choice=(LobbyRoute)j;
                if(Tab(1060+j*240,250,232,61,j==0?"房间码":j==1?"Tailscale":"局域网",choice==lobbyRoute,21))
                    SwitchRoute(choice);
            }
            if(join){
                Panel(1060,335,458,68,14,Shade(.44f));
                Type(roomAddress.Length>0?roomAddress:UsingCode?"输入房间码":"房主 IPv4 地址",
                    1083,335,420,68,29,roomAddress.Length==0?slate:frost,Face.Medium);
                if(Button(1534,335,111,68,"粘贴",false,true,19))PasteAddress();
                if(Button(1656,335,111,68,"退格",false,roomAddress.Length>0,19))EraseAddress();
                string keys=UsingCode?RoomInvitation.Alphabet:IpKeys;
                int cols=UsingCode?5:3;float w=720f/cols;
                for(int i=0;i<keys.Length;i++)
                    if(Button(1060+i%cols*w,418+i/cols*57,w-11,49,keys[i].ToString(),false,true,21))PutDigit(keys[i]);
                if(!UsingCode&&Button(1540,589,229,49,"清空",false,true,19)){roomAddress="";newAddress=true;}
            }else{
                Type(UsingCode?"互联网房间     /     邀请码加入":Overlay?"私人网络     /     通过 Tailscale 互联":"局域网     /     同一网络内直接连接",1062,348,714,56,24,frost,Face.Medium);
                Type(UsingCode?"创建后复制邀请给好友。连接受限时可改用 WSS。":Overlay?"双方先连接到可互通的 Tailscale 网络。":"创建后将本机地址分享给同一网络内的好友。",1063,410,710,49,19,mistGrey);
            }
            float y=join?659:516;
            if(UsingCode){
                if(!join&&CloudId.Length>0)Select(1060,y,713,64,"中继区域",ref relayArea,RelayRegions);
                if(CloudId.Length==0&&guestProject.Length==0){
                    if(Button(1060,y,713,60,"粘贴 Unity 项目 ID",false,true,20))SetProject();
                }else Select(1060,join?y:y+77,713,64,"传输方式",ref relayMode,RelayModes);
            }else{
                int d=Cycle(1060,y,530,64,"本机地址",LocalIP??"未连接",localChoices.Length>1);
                if(d!=0&&localChoices.Length>0)localChoice=Roll(localChoice,d,localChoices.Length);
                if(Button(1600,y,173,64,"刷新",false,true,19))RefreshLocal();
            }
            bool valid=UsingCode?(!join||RoomInvitation.Code(roomAddress).Length>0)&&(CloudId.Length>0||join&&guestProject.Length>0):
                (!join||ValidAddress(roomAddress));
            string hint=join?"加入后，按房主的赛事规则选择车辆。":"最多 4 名真人车手，房主待全员选车后发车。";
            Type(lan.Status.Length==0?hint:lan.Status,1063,748,719,57,18,lan.Status.Length>0?honey:cloud);
            if(Button(1060,826,714,75,join?"加入房间":"创建房间",true,valid,23))BeginConnection(!join);
        }
        void LeaveLobby(){
            if(lan.Active){
                bool host=lan.Host;LanLeave();LobbyTo(host?LobbyStep.Connect:LobbyStep.Join);return;
            }
            if(lobbyStep==LobbyStep.Connect){PickRoomCar(false);return;}
            if(lobbyStep!=LobbyStep.Event){lobbyRow=-1;LobbyTo(LobbyStep.Event,1+(int)lobbyMode);return;}
            lobbyRow=-1;roomPlan=null;Save();Change(Page.Home);
        }
        void RaceOptions(){
            for(int i=0;i<3;i++){
                if(Tab(1060+240*i,249,232,60,EventOptions[i],i==(int)lobbyMode,21)){
                    if(lobbyMode!=(RoomEvent)i){
                        lobbyMode=(RoomEvent)i;lobbyRow=-1;
                        if(hostRules.Loans(RuleCup)==0)Recommend(RoomClass.Any);
                    }
                }
            }
            if(IsTour){
                int d=Cycle(1060,328,710,67,"系列赛",LobbyGroup.title);
                if(d!=0){
                    lobbyCup=Roll(lobbyCup,d,Championship.All.Length);
                    Recommend(new RoomRules(hostRules.group,0,0).Loans(RuleCup)>0?hostRules.group:RoomClass.Any);
                }
                for(int j=0;j<4;j++){
                    float y=398+j*43;
                    Timing((j+1).ToString("D2"),1081,y,64,41,18,ice);
                    Type(TrackNames[LobbyGroup.tracks[j]],1154,y,421,41,20,porcelain);
                    Type(LobbyGroup.laps[j]+" 圈",1598,y,129,41,19,mistGrey,Face.CN,Align.R);
                }
            }else{
                var p=Draft;
                Select(1060,331,710,68,"赛道",ref p.course,TrackNames);
                WeatherChooser(1060,401,710,ref p.sky,ref p.period);
                if(lobbyMode==RoomEvent.Sprint){
                    int d=Cycle(1060,516,710,62,"比赛圈数",p.laps+" 圈");
                    if(d!=0)p.laps=1+Roll(p.laps-1,d,12);
                }else Type("自由练习不限圈数与时间，油量和轮胎保持恒定。",1076,519,684,62,18,ice);
            }
            Box(1060,597,710,1,Snow(.15f));
            int change=Cycle(1060,606,710,52,"AI 车手",lobbyBots==0?"关闭":lobbyBots+" 名");
            if(change!=0)lobbyBots=Roll(lobbyBots,change,LanRoom.MaxBots+1);
            Select(1060,660,710,52,"对手强度",ref lobbyDifficulty,Level,lobbyBots>0);
            Toggle(1060,714,710,52,"幽灵通行  ·  车辆可穿行",ref lobbyNoContact);
            int count=hostRules.Loans(RuleCup);
            string tip=count==0?"范围内没有可借车辆，请调整 PP 或恢复推荐值":
                "可借 "+count+" 款原厂车    ·    "+(lobbyGarage?"可自带改装车，也可免费借车":"全员使用赛事提供的原厂车");
            Type(tip,1063,770,718,46,19,count==0?honey:ice);
            if(Button(1060,826,712,75,"选择参赛车辆",true,count>0,23))PickRoomCar();
        }
        void RoomLimits(){
            StudioPane(94,449,824,347,30,0,.905f);
            Type("参赛规则",140,462,478,48,23,frost,Face.Medium);
            if(Button(689,467,193,41,"恢复推荐值",false,true,17))Recommend(hostRules.group);
            int d=Cycle(125,519,761,57,"车型组别",Groups[(int)hostRules.group]);
            if(d!=0){
                int g=(int)hostRules.group;
                do g=Roll(g,d,Groups.Length);
                while(new RoomRules((RoomClass)g,0,0).Loans(RuleCup)==0);
                Recommend((RoomClass)g);
            }
            int lo=hostRules.min,hi=hostRules.max==0?RoomRules.Ceiling:hostRules.max;
            Range(125,578,761,55,"PP 下限",ref lo,0,hi,"",1,lo==0?"不限":null);
            Range(125,634,761,55,"PP 上限",ref hi,Mathf.Max(lo,1),RoomRules.Ceiling,"",1,hi==RoomRules.Ceiling?"不限":null);
            hostRules=new RoomRules(hostRules.group,lo,hi==RoomRules.Ceiling?0:hi);
            if(Tab(126,708,367,61,"赛事提供  ·  仅原厂",!lobbyGarage,20))lobbyGarage=false;
            if(Tab(504,708,379,61,"我的车库  +  免费借车",lobbyGarage,20))lobbyGarage=true;
        }
        void SingleEntry(){
            var build=RoomSpec();var model=build.model;
            Panel(140,339,1631,418,28,A(smokeBlue,.58f));
            Image(pool,171,381,767,371,Shade(.6f));
            GaragePortrait(lobbyRow,184,408,694,frost,lobbySheet);
            Letter(model.make+"     /     "+model.year,968,393,646,49,21,ice);
            DisplayCN(model.name,963,442,748,76,FitLabel(model.name,45,724,Face.Medium),frost);
            PPBadge(RoomPP(lobbyRow),968,553,true,1.2f);
            Timing(build.hp.ToString("F0")+" PS     /     "+build.mass.ToString("F0")+" kg     /     "+model.drive,1143,549,555,43,23,pearl);
            Box(972,622,694,1,Snow(.19f));
            Type("出场轮胎    "+Compound.All[build.setup.tyre].name,971,649,690,49,21,porcelain);
        }
        bool PickingRoomCar=>lan.Choosing||!lan.Active&&lobbyStep==LobbyStep.Cars;
        bool LobbyDirection(int vertical){
            // Horizontal inputs adjust the paging/tune selectors. Down must
            // still reach the adjacent ready action even with a single car.
            if(vertical<=0||!PickingRoomCar||lan.AwaitingPick||lobbyRow<0||
                !old[selected].selector||selected>=old.Count-1)return false;
            selected=old.Count-1;sound.Cue(ClubCue.Move);return true;
        }
        void CarSelection(){
            bool guest=lan.Active;
            StudioPane(90,138,1740,807,34,0,.946f);
            Letter(guest?"JOIN   /   DRIVER ENTRY":"02    /    CAR SELECTION",137,162,737,38,18,ice);
            DisplayCN(guest?"选择本场用车":"参赛车辆",134,210,893,64,38,frost);
            if(GarageOption&&!lan.AwaitingPick){
                if(Tab(1060,197,344,65,"我的车库",BorrowGarage,21)&&!BorrowGarage){PickRoomCar();return;}
                if(Tab(1419,197,353,65,"免费借车",!BorrowGarage,21)&&BorrowGarage){PickRoomCar(true,true);return;}
            }else Type(GarageOption?"正在确认参赛配置":"赛事提供    /    原厂车",930,202,837,54,22,ice,Face.Medium,Align.R);
            string summary=(IsTour?LobbyGroup.title:EventOptions[(int)LobbyEvent])+"    ·    "+TrackNames[LobbyCourse]+"    /    "+Limits;
            Type(summary,139,274,1050,52,FitLabel(summary,21,1040,Face.CN),ice);
            Type(BorrowGarage?"仅列出符合条件的车辆和调校方案":"原厂配置免费使用，赛后自动归还",1202,274,563,52,18,mistGrey,Face.CN,Align.R);
            bool single=BorrowGarage&&lobbyCars.Count==1;
            int pages=Mathf.Max(1,(lobbyCars.Count+CarsPerPage-1)/CarsPerPage);
            if(pages>1&&(controls.next||controls.prev)&&inputEntry!=Time.frameCount){
                lobbyPage=Roll(lobbyPage,controls.next?1:-1,pages);sound.Cue(ClubCue.Move);
            }
            if(single)SingleEntry();
            int start=lobbyPage*CarsPerPage;
            for(int k=0;!single&&k<CarsPerPage&&k+start<lobbyCars.Count;k++){
                int row=lobbyCars[start+k];
                int id=BorrowGarage?pilot.ChassisOf(row):row;
                var m=Model.All[id];float x=139+k%4*412,y=345+k/4*213;
                bool click=Hit(new Rect(x,y,394,195),out bool hot,false,!lan.AwaitingPick);
                if(click&&row!=lobbyRow)RoomChoice(row);
                bool chosen=row==lobbyRow;
                float lift=Hover(hot,click);y-=3*lift;
                Panel(x,y,394,195,19,chosen?A(smokeBlue,.91f):Snow(.057f+lift*.088f));
                if(chosen||hot)Rim(x,y,394,195,19,chosen?ice:frost,chosen?2.2f:1.3f);
                Letter(m.make,x+16,y+11,241,30,15,chosen?frost:mistGrey);
                PPBadge(RoomPP(row),x+261,y+15,chosen);
                if(BorrowGarage)GaragePortrait(row,x+68,y+38,258,frost,RoomSheet(row));
                else ModelPhoto(id,x+68,y+38,258,frost);
                string label=m.name;
                if(BorrowGarage)label+="   ·   "+Slots[RoomSheet(row)]+(pilot.Serial(row)>0?"  #"+pilot.Serial(row):"");
                Type(label,x+14,y+144,366,39,FitLabel(label,21,359,Face.Medium),frost,Face.Medium,Align.C);
            }
            bool has=lobbyRow>=0&&lobbyCars.Contains(lobbyRow);
            if(!has)Type("车库中没有符合本场规则的车辆。"+(guest?"请联系房主调整规则。":"可切换到赛事提供的原厂车。"),189,495,1532,90,27,porcelain,Face.CN,Align.C);
            if(pages>1){
                KeyHint(344,1013,controls.withPad?"LB RB":"Q  E","车辆翻页",80);
                int turn=Cycle(140,817,376,67,"车辆列表",(lobbyPage+1)+"  /  "+pages);
                if(turn!=0)lobbyPage=Roll(lobbyPage,turn,pages);
            }
            if(has&&BorrowGarage){
                int change=Cycle(556,819,619,66,"本场调校方案",Slots[lobbySheet],!lan.AwaitingPick);
                if(change!=0)for(int j=0;j<3;j++){
                    lobbySheet=Roll(lobbySheet,change,3);
                    if((roomSheets[lobbyRow]&(1<<lobbySheet))!=0)break;
                }
                if(pages==1)Type("仅影响本场，车库设置保持不变",144,813,403,76,18,mistGrey);
            }else if(has)Type("已选    "+Model.All[LobbyModel].name,549,818,691,67,23,ice,Face.Medium);
            bool ready=has&&!lan.AwaitingPick;
            if(ready)KeyHint(1030,1013,controls.withPad?"X":"空格",guest?"确认并准备":"下一步",77);
            bool confirm=Button(1290,815,477,74,guest?(lan.AwaitingPick?"正在确认…":"确认并准备"):"下一步  ·  连接方式",true,ready,22,controls.withPad?"X":"SPACE");
            if(!clicked&&ready&&inputEntry!=Time.frameCount&&(controls.spacePressed||controls.quickStart&&!controls.accept)){
                confirm=true;clicked=true;sound.Cue(ClubCue.Confirm);music?.Cue();
            }
            if(confirm){
                if(guest){var t=LobbyEntry;lan.Choose(t,pilot.DriverSettings(t),!BorrowGarage);}
                else LobbyTo(LobbyStep.Connect,1+(int)lobbyRoute);
            }
        }
        void RoomPortrait(int driver,int id,float x,float y,float width){
            if(lan.Loan(driver)){ModelPhoto(id,x,y,width,porcelain);return;}
            if(driver==lan.Slot&&lobbyRow>=0){
                GaragePortrait(lobbyRow,x,y,width,frost,lobbySheet);
                return;
            }
            // Remote entries cannot collide with nonnegative garage VINs.
            garagePortraitCache??=new GaragePortraitCache();
            var tex=garagePortraitCache.Request(-driver-1,0,lan.Preview(driver),Registration.ForCar(null,id,driver));
            if(tex)Photo(tex,x,y,width,width*.39583333f,frost);
            else ModelPhoto(id,x,y,width,porcelain);
        }
        void LobbyRoster(){
            int humans=lan.Count,bots=lan.Connected?lan.Bots:0,total=humans+bots;
            if(humans>0){
                bool refresh=rosterSeed!=lan.Seed||rosterCup!=lan.Cup||lobbyLineup==null||lobbyDrivers!=humans||lobbyLineup.Length!=total;
                for(int i=0;i<humans&&!refresh;i++)refresh=lan.Car(i)!=lobbyLineup[i];
                if(refresh){rosterSeed=lan.Seed;rosterCup=lan.Cup;lobbyLineup=Session.LanLineup(lan);lobbyDrivers=humans;}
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
                if(!bot&&!lan.Confirmed(i)){
                    Type(name,1162,y,343,height,20,frost);
                    Type("正在选车",1521,y,208,height,19,honey,Face.CN,Align.R);
                    continue;
                }
                int id=lobbyLineup[i];
                string model=Model.All[id].name+(lan.Garage&&!bot&&lan.Loan(i)?"   ·   借用":"");
                if(rows>4){
                    Type(name,1149,y,242,height,FitLabel(name,19,241,Face.Medium),bot?ice:frost,Face.Medium);
                    Type(model,1403,y,231,height,FitLabel(model,17,230,Face.CN),cloud);
                    RoomPortrait(i,id,1643,y+(height-44)*.5f,112);
                }else{
                    Type(name,1183,y+8,384,45,FitLabel(name,22,382,Face.Medium),bot?ice:frost,Face.Medium);
                    Type(model,1184,y+52,383,32,FitLabel(model,17,380,Face.CN),cloud);
                    RoomPortrait(i,id,1563,y+12,179);
                }
            }
        }
        void LobbyScreen(){
            Scrim(1320,false);
            bool join=!lan.Active&&lobbyStep==LobbyStep.Join;
            bool cars=PickingRoomCar;
            Chrome("联机大厅",lan.Active?"ONLINE    /    PADDOCK":join?"ONLINE    /    JOIN":"ONLINE    /    HOST");
            if(page!=Page.Lobby||inputEntry==Time.frameCount&&clicked)return;
            if(cars){CarSelection();Foot();return;}
            int course=LobbyCourse;
            StudioPane(1010,139,813,799,34,0,.94f);
            if(!lan.Active&&lobbyStep==LobbyStep.Event){
                Letter("01    /    EVENT SETUP",1061,153,466,39,17,ice);
                DisplayCN("创建赛事",1058,187,527,55,31,frost);
                RaceOptions();
            }else if(!lan.Active){
                Letter(join?"JOIN    /    INVITATION":"03    /    CONNECTION",1061,153,700,39,17,ice);
                DisplayCN(join?"加入好友房间":"选择连接方式",1058,187,699,55,31,frost);
                ConnectionPanel(join);
            }else{
                LobbyRoster();
                Type(lan.CanStart?"车手已就绪，可以发车":lan.Host&&lan.Count>1?"等待所有车手确认车辆":lan.Status,1073,734,680,51,20,ice);
                if(Button(1071,823,266,73,lan.Host?"解散房间":"离开房间",false,true,21)){LeaveLobby();return;}
                if(Button(1351,823,424,73,lan.Host?"开始比赛":"等待房主发车",true,lan.CanStart,22))LanStart();
            }
            if(join){
                Letter("PRIVATE SESSION",112,284,779,54,21,ice);
                DisplayCN("与好友同场",108,349,834,105,69,frost);
                Type("选择和房主相同的连接方式。",114,490,780,48,25,frost);
                Type("收到完整邀请可直接粘贴，入房后再选车。",114,546,798,48,22,mistGrey);
                if(Button(114,830,335,68,"返回创建赛事",false,true,22))LobbyTo(LobbyStep.Event);
            }else{
                string group=IsTour?LobbyGroup.title:EventOptions[(int)LobbyEvent];
                Letter("SIMGT    /    "+(IsTour?"CHAMPIONSHIP":LobbyEvent==RoomEvent.Free?"FREE RUN":"SPRINT"),111,185,789,44,20,ice);
                DisplayCN(TrackNames[course],106,233,862,95,FitLabel(TrackNames[course],62,857,Face.Medium),frost);
                Type(group+"     /     "+(IsTour?"第 "+(lan.Connected?lan.Round+1:1)+" 站，共 4 站":LobbyEvent==RoomEvent.Free?"不限圈数":LobbyLaps+" 圈"),113,342,790,54,26,porcelain,Face.Medium);
                Type(Hours[(int)LobbyHour]+"      /      "+Skies[(int)LobbySky]+"      /      "+(courses[course].length*.001f).ToString("F3")+" km",114,391,800,45,21,mistGrey);
                if(lan.Active||lobbyStep==LobbyStep.Connect)Type(Limits,114,454,805,54,24,ice);
                if(lan.Active){
                    StudioPane(99,543,806,390,30,0,.864f);
                    Type((lan.ViaRelay?"房间码":lan.Host?"房主地址":"连接地址")+"      /      "+(lan.Garage?"车库 + 免费借车":"赛事原厂车"),143,573,720,56,20,ice);
                    Timing(lan.Address.Length>0?lan.Address:"…",142,628,715,78,49,frost);
                    if(lan.ViaRelay&&roomLink!=null&&lan.Connected)Type(roomLink.Route,144,709,710,39,18,mistGrey);
                    string invite=lan.ViaRelay?RoomInvitation.Make(roomProject,lan.Address):lan.Address;
                    if(Button(141,760,714,67,lan.ViaRelay?"复制完整邀请":"复制房主地址",false,lan.Connected&&invite.Length>0,22)){
                        GUIUtility.systemCopyBuffer=invite;Notice("已复制，可发送给好友");
                    }
                    Type("本场不计入单机成绩。发车后长按 ESC 或 B 离开。",145,847,719,51,19,mistGrey);
                }else if(lobbyStep==LobbyStep.Connect&&lobbyRow>=0){
                    StudioPane(100,683,794,218,26,0,.86f);
                    if(BorrowGarage)GaragePortrait(lobbyRow,133,721,321,frost,lobbySheet);else ModelPhoto(LobbyModel,133,721,321,frost);
                    Type(BorrowGarage?"我的车库   /   "+Slots[lobbySheet]:"赛事提供   /   原厂",466,714,399,45,19,ice);
                    string name=Model.All[LobbyModel].name;
                    Type(name,465,759,398,60,FitLabel(name,26,394,Face.Medium),frost,Face.Medium);
                    PPBadge(RoomPP(lobbyRow),467,834,true);
                }else{
                    RoomLimits();
                    if(Button(100,826,812,75,"已有好友邀请？    加入房间",false,true,23))LobbyTo(LobbyStep.Join);
                }
            }
            Foot();
        }
    }
}
#endif
