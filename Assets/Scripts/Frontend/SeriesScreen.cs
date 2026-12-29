using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Page cupFrom=Page.Home;
        int cupCar,cupVin;
        bool runAgain;
        float cupStamp,entryStamp,cupTarget;
        int[] cupLine;
        Spec cupBuild;
        readonly float[] fieldPP=new float[8];
        readonly WeekendPlan[] calendar=new WeekendPlan[4];
        static readonly string[] cupNames={"俱乐部","城市轻量","经典年代","性能街车","日本运动","跑车挑战","欧洲巡回","超级跑车","世界赛车","山地挑战","小车耐力","日系双门","公路巡游","丰田杯","公路 GT","GT 邀请","原型车","轻量经典"};
        bool ShowingResults=>pilot.tour.round==4&&!runAgain;
        bool CupFixed=>pilot.tour.Active||ShowingResults;
        int CupCount=>CupFixed?pilot.tour.Count:pilot.tour.Group.Count;
        WeekendPlan ScheduledCup()=>calendar[ShowingResults?3:pilot.tour.Active?pilot.tour.round:0]??pilot.tour.Plan();
        void FocusCup(int index,bool fresh=false){
            pilot.SelectCup(index);
            var s=pilot.tour;
            runAgain=fresh;
            cupStamp=entryStamp=interfaceClock;
            cupBuild=null;
            cupCar=CupFixed?s.car:s.Group.Allows(pilot.car)?pilot.car:s.Group.models[0];
            cupVin=CupFixed?s.vin:cupCar==pilot.car?pilot.vin:0;
            for(int i=0;i<4;i++)calendar[i]=s.Round(i);
        }
        int CupSlot=>CupFixed?pilot.tour.slot:pilot.slots[pilot.Row(cupCar,cupVin)];
        Series PrepareSeason()=>new Series{cup=pilot.tour.cup,car=cupCar,vin=cupVin,slot=CupSlot,level=pilot.plan.level,startMode=pilot.plan.startMode,startPosition=pilot.plan.startPosition};
        void SetCupEntry(int id){
            if(CupFixed||id==cupCar||!pilot.tour.Group.Allows(id))return;
            cupCar=id;cupVin=id==pilot.car?pilot.vin:0;
            cupBuild=null;entryStamp=interfaceClock;
        }
        void NextCupEntry(int dx){
            var category=pilot.tour.Group;
            int id=category.Open?Roll(cupCar,dx,Model.All.Length):
                category.models[Roll(Array.IndexOf(category.models,cupCar),dx,category.models.Length)];
            SetCupEntry(id);
        }
        void CupWorkshop(){
            ChangeCar(cupCar,cupVin);
            Change(Page.Parts);
            if(pilot.tour.Active){bench.Switch(pilot.tour.slot);Refresh();}
            director.azimuth=40;director.elevation=10;director.radius=7.4f;
            director.Arrival(-9);ChangePart(1);
        }
        void UpdateEntries(){
            var s=pilot.tour;
            var setup=pilot.Prepared(cupCar,cupVin,CupSlot);
            cupBuild=new Spec(setup.Copy());
            cupLine=EntryList.Roster(cupCar,s.cup,CupCount);
            var sky=ScheduledCup().sky;
            cupTarget=EntryList.Target(setup,s.cup);
            for(int i=0;i<cupLine.Length;i++){
                var entry=i==0?setup.Copy():EntryList.Opponent(cupLine[i],i,cupTarget,sky,s.cup);
                if(i==0&&pilot.automaticWet)entry.tyre=pilot.StartingTyre(pilot.Row(cupCar,cupVin),sky,entry.tyre);
                fieldPP[i]=new Spec(entry).PP;
            }
        }
        void CupRail(){
            const float start=71;
            int count=Championship.All.Length;
            float width=1778f/count;
            int active=pilot.tour.cup;
            StudioPane(start-6,91,width*count+12,71,35,1,.88f);
            for(int i=0;i<count;i++){
                float x=start+i*width;
                bool take=Hit(new Rect(x,90,width,76),out bool hot);
                float hover=Hover(hot,take),chosen=Held(active==i);
                float light=Mathf.Max(hover,chosen);
                var season=pilot.seasons[i];
                if(light>.01f)Panel(x,97,width,59,30,Color.Lerp(Snow(.1f*hover),honey,chosen));
                float label=active==i?26:7;
                float room=width-label-(season.Active||pilot.finishes[i]==1?20:7);
                if(active==i)Timing((i+1).ToString("D2"),x+9,90,21,72,13.5f,Color.Lerp(slate,enamel,chosen));
                string title=i<cupNames.Length?cupNames[i]:Championship.All[i].title;
                Type(title,x+label,86,room,78,FitLabel(title,19,room,Face.Medium),Color.Lerp(Color.Lerp(mistGrey,frost,hover),carbon,chosen),
                    active==i?Face.DisplayCN:Face.Medium,Align.C);
                if(season.Active)Dot(x+width-13,128,3.1f,mint);
                else if(pilot.finishes[i]==1)Stamp("Season",x+width-12,128,17,Color.Lerp(honey,enamel,chosen));

                if(take&&i!=active)FocusCup(i);
            }
        }
        void CupCalendar(Series s,float age){
            bool history=CupFixed;
            for(int j=0;j<4;j++){
                WeekendPlan p=calendar[j];
                float t=EaseOut((age-.041f*j)/.403f),y=363+j*83;
                float a=opacity;opacity*=t;
                float x=78-46*(1-t);
                bool active=j==(history?s.round:0);
                bool past=history&&j<s.round;
                var thumb=Programme(p.course,p.sky,p.TimeOfDay);
                Panel(x,y,945,75,21,A(active?smoke:carbon,active?.948f:.802f));
                Photo(thumb,x+5,y+5,122,65,porcelain,16);
                Rim(x,y,945,75,21,active?A(honey,.81f):Snow(.13f),active?1.8f:1);
                Timing("R"+(j+1).ToString("D2"),x+162,y,89,75,17.8f,active?honey:cloud);
                Type(TrackNames[p.course],x+242,y,312,75,22.5f,past?mistGrey:frost);
                Stamp(WeatherIcon[(int)p.sky],x+568,y+37,30,porcelain);
                Letter(HourCode[(int)p.TimeOfDay],x+607,y,97,75,18,cloud);
                Type(p.laps+" 圈",x+732,y,96,75,19,pearl);
                if(past)Title("P"+s.history[j],x+783,y,126,75,23,honey,Align.R);
                else if(active)Stamp("East",x+900+Mathf.Sin(interfaceClock*3)*4,y+38,28,honey);
                opacity=a;
            }
        }
        void DriverTable(Series s,float left,float top,float w){
            bool fixedField=CupFixed;
            int count=CupCount;
            Type(fixedField?"车手积分榜":"参赛阵容",left,top,w,47,26,porcelain,Face.Medium);
            if(!fixedField)Word("点选车型参赛",left+197,top+14,17,mistGrey,183);
            Letter(fixedField?"PTS":"GRID   /   PP",left+393,top,w-395,47,16.5f,honey,Align.R);
            float row=552f/count;
            float age=interfaceClock-cupStamp;
            for(int i=1;i<=count;i++){
                int id=i-1;
                if(fixedField){id=0;while(id<count-1&&s.Position(id)!=i)id++;}
                int model=cupLine[id];
                float y=top+68+(i-1)*row;
                float t=EaseOut((age-.029f*(i-1))/.353f);
                float u=left+37*(1-t);
                float a=opacity;opacity*=t;
                bool take=Hit(new Rect(left-12,y,w+25,row-2),out bool hot,false,!fixedField&&id!=0);
                float hover=(!fixedField&&id!=0)?Hover(hot,take):0;
                if(id==0){
                    Rounded(fadeRight,u-15,y+2,w+32,row-4,18,A(VFX.Hex(0xd8b975),.199f));
                    Rim(u-15,y+2,w+32,row-4,18,A(honey,.39f));
                }else if(hover>.01f)Panel(u-15,y+2,w+32,row-4,18,Snow(hover*.093f));
                if(i>1&&i<count)Box(u,y+row-1,w,1,Snow(.096f));
                var c=id==0?honey:Color.Lerp(pearl,frost,hover);
                Letter(fixedField?i.ToString("D2"):id==0?"YOU":(i-1).ToString("D2"),u+2,y,53,row,16.5f,c);
                if(id==0)GaragePortrait(pilot.Row(cupCar,cupVin),u+63-4*hover,y+row*.5f-24,122+8*hover,frost,CupSlot);
                else ModelPhoto(model,u+63-4*hover,y+row*.5f-24,122+8*hover,frost);
                var m=Model.All[model];
                float h=y+row*.5f-26;
                if(id==0)DriverLabel(pilot.card.name+"    /    "+m.make,u+211,h,356,24,14.7f,honey);
                else Letter(Session.DriverName(id)+"     /     "+m.make,u+211,h,356,24,14.7f,mistGrey);
                Title(m.name,u+211,h+22,w-338,32,FitLabel(m.name,21,w-338,Face.Headline),c);
                bool invitation=s.Group.Invitation&&!fixedField;
                if(invitation)Letter(m.Competition?GTClasses.Name(m.file):m.drive.ToString(),
                    u+w-113,h,110,24,14.7f,id==0?honey:mistGrey,Align.R);
                Timing(fixedField?Mathf.RoundToInt(s.points[id]*t).ToString("D2"):fieldPP[id].ToString("F2"),
                    u+w-113,invitation?h+22:y,110,invitation?32:row,fixedField?25:19.5f,c,Align.R);
                opacity=a;
                if(take)SetCupEntry(model);
            }
            Word("每站积分",left,top+646,17.5f,mistGrey);
            Letter(count==6?"20   /   15   /   12   /   10   /   8   /   6":count==7?
                "20   /   15   /   12   /   10   /   8   /   6   /   4":"20   /   15   /   12   /   10   /   8   /   6   /   4   /   2",
                left+98,top+633,w-99,48,17,pearl,Align.R);
            Box(left,top+686,w,1,Snow(.16f));
            Word("个人最佳",left,top+712,17.5f,mistGrey);
            int bestPlace=pilot.finishes[s.cup];
            Letter(bestPlace==0?"–":"P"+bestPlace,left+106,top+701,88,44,21,bestPlace==1?honey:frost);
            Word(fixedField?"本站积分已保存":"按发车用胎计算性能点数",left+222,top+712,17,mistGrey,w-224,Align.R);
        }

        void SeasonScreen(){
            Scrim(1097);
            Chrome("锦标赛","CHAMPIONSHIPS");
            if(page!=Page.Cup)return;
            if(inputEntry!=Time.frameCount&&(controls.prev||controls.next)){
                FocusCup(Roll(pilot.tour.cup,controls.prev?-1:1,Championship.All.Length));
                MenuFocus(1+pilot.tour.cup);
            }
            CupRail();
            var s=pilot.tour;var g=s.Group;
            if(cupBuild==null)UpdateEntries();
            float age=interfaceClock-cupStamp;
            float k=EaseOut(age/.36f);
            ChampionBadge(173,262,159,age);
            Timing(g.category,295+30*(1-k),189,639,38,18.6f,honey);
            DisplayCN(g.title,292+18*(1-k),221,691,71,46,frost);
            string caption=ShowingResults?"赛季结束     /     车手排名  P"+s.Position(0):s.Active?
                "第 "+(s.round+1)+" 站    /    "+TrackNames[s.Plan().course]:
                g.Invitation?"四站邀请赛    /    "+g.models.Length+" 款可选  ·  "+CupCount+" 辆参赛    /    匹配  "+cupTarget.ToString("F0")+" PP":
                "四站积分赛    /    "+CupCount+" 款车型    /    "+(g.Open?"自由选车":"建议 PP  "+g.target);
            Word(caption,295,307,19.5f,pearl,683);
            CupCalendar(s,age);
            bool locked=CupFixed;
            int row=pilot.Row(cupCar,cupVin);
            float arrive=EaseOut((interfaceClock-entryStamp)/.31f);
            Box(78,711,945,1,Snow(.24f));
            GaragePortrait(row,76-18*(1-arrive),732,220,Snow(.36f+.64f*arrive),CupSlot);
            PPBadge(fieldPP[0].ToString("F2"),175-18*(1-arrive),806,true,1.08f);
            var model=Model.All[cupCar];
            Letter(model.make+"    /    "+model.code,318,727,324,28,15.5f,honey);
            CourseName(model.name,318,754,355,45,25,frost);
            Word((pilot.Owned(row)?"车库":"借用")+"    /    方案 "+Slots[CupSlot]+"    /    "+Tyres[cupBuild.setup.tyre],318,806,17,mistGrey,385);
            if(!locked){
                int dx=Cycle(695,727,329,53,"车辆",cupBuild.PP.ToString("F2")+" PP");
                if(dx!=0)NextCupEntry(dx);
                Select(695,784,329,57,"难度",ref pilot.plan.level,Level);
            }else{
                Letter("PP   "+cupBuild.PP.ToString("F2"),713,740,304,39,22,frost,Align.R);
                Word("难度    "+Level[s.level],744,801,18,mistGrey,270,Align.R);
            }
            if(ShowingResults){
                if(Button(78,868,945,72,"准备新赛季",true))FocusCup(s.cup,true);
            }else{
                if(Button(78,868,s.Active?460:410,72,s.Active?"继续第 "+(s.round+1)+" 站":"开始新赛季",true)){
                    OpenGrid();return;
                }
                if(!s.Active&&Button(504,868,248,72,"更换车辆",false,true,21)){
                    OpenEntryGarage();return;
                }
                if(Button(s.Active?554:768,868,s.Active?224:255,72,"改装工坊",false,true,21)){
                    CupWorkshop();return;
                }
                if(s.Active&&Button(794,868,229,72,"重置赛季",false,true,21)){
                    RequestConfirmation("重置"+g.title,"只清除本组当前赛季的站次和积分。其他锦标赛与历史最佳会保留。","重置赛季",()=>{
                        pilot.StoreCup(new Series{cup=s.cup});FocusCup(s.cup);Save();Change(Page.Cup);
                    });
                }
            }
            if(cupBuild==null)UpdateEntries();
            DriverTable(s,1155,203,665);
            KeyHint(282,1013,controls.withPad?"LB RB":"Q  E","切换杯赛",77);
            Foot();
        }
    }
}

