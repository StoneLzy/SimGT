using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] Workshops={"走线精度","攻防判断","长距离节奏"};
        static readonly string[] Methods={"RACING LINE","RACECRAFT","STINT CONTROL"};
        static readonly string[] TrainingBenefits={
            "加强对赛道宽度和弯心的利用。",
            "更早判断超车时机，提前保护内线。",
            "保胎省油时更早收油滑行。"
        };
        void CareerScreen(){
            var season=pilot.career;
            bool pad=controls.withPad;
            Scrim(1084,false);
            Chrome(trainingOpen?"车手训练":"指挥生涯","B-SPEC     /     "+season.Completed.ToString("00")+" OF 15");
            if(page!=Page.Career)return;
            if(inputEntry!=Time.frameCount&&!controls.press){
                if(controls.camera){ToggleTraining();sound.Cue(ClubCue.Move);return;}
                if(!trainingOpen){
                    if(controls.prev||controls.next){
                        SelectChapter(Roll(season.selected/3,controls.prev?-1:1,TeamRound.Chapters));
                        keyboard=true;sound.Cue(ClubCue.Move);
                    }
                    if(controls.quickStart){OpenCareerGrid();return;}
                }
            }
            if(trainingOpen){TrainingScreen();return;}
            int c=season.selected/3;
            StudioPane(68,118,1014,79,40,-1,.77f);
            for(int j=0;j<TeamRound.Chapters;j++)
                if(Tab(75+200*j,125,196,65,TeamRound.Titles[j],c==j,21)){
                    SelectChapter(j);c=j;
                }
            var book=pilot.team;
            StudioPane(68,222,1014,524,29,1,.74f);
            Word("第 "+(c+1)+" 阶段",103,247,22,frost);
            string text=season.Passed(c)?"已晋级":c>season.Grade?"完成上一阶段后开放":
                "晋级需完成这三站，并达成 "+TeamCareer.Required(c)+" 项目标";
            Word(text,260,247,20,pearl,584);
            Timing(season.ChapterScore(c)+"  /  9",868,238,171,45,26,honey,Align.R);
            for(int j=0;j<3;j++){
                int id=c*3+j;
                bool playing=id==season.selected,can=season.Open(id);
                var item=TeamRound.Calendar[id];
                float y=303+j*143;
                if(Hit(new Rect(89,y,972,130),out bool focus)){
                    if(playing&&can){OpenCareerGrid();return;}
                    season.selected=id;playing=true;
                }
                Panel(89,y,972,130,18,playing?Snow(.96f):Snow(focus?.14f:.061f));
                if(focus)Rim(89,y,972,130,18,playing?lagoon:pearl,2.4f);
                // Keep the picture opaque on both the white selection and dark
                // rows. Availability is reported by the status at the right.
                Photo(Programme(item.venue,item.weather,Weather.ClockFor(item.weather,item.hour)),99,y+10,204,110,Color.white,12);
                Color title=playing?midnight:can?frost:mistGrey;
                Color body=playing?A(midnight,.733f):mistGrey;
                Timing((id+1).ToString("00"),325,y+23,60,47,30,body);
                DisplayCN(item.title,391,y+24,362,43,27,title);
                Word(TrackNames[item.venue]+"     /     "+item.laps+" 圈     /     "+Level[item.difficulty],328,y+77,19,body,516);
                int result=season.marks[id];
                for(int z=0;z<3;z++)
                    Pill(884+z*49,y+39,41,9,(result&(1<<z))!=0?gold:A(title,.19f));
                string record=season.best[id]>0?"最佳  P"+season.best[id]:!can?"未解锁":playing?"发车设定":"待挑战";
                Word(record,828,y+71,19,title,193,Align.R);
            }
            StudioPane(68,770,1014,193,29,1,.79f);
            DriverRecord(103,795,612);
            if(Button(771,826,264,80,"车手训练",false,true,22,DriverKey)){ToggleTraining();return;}
            Word("可用点数    "+book.Available,782,920,17,book.Available>0?honey:mistGrey,242,Align.C);
            var r=CareerRace;
            int round=season.selected;
            StudioPane(1110,118,741,845,33,1,.88f);
            Flag(Nations[r.venue],1154,157,20);
            Timing(TrackLatin[r.venue],1213,146,582,40,19,lagoon);
            DisplayCN(r.title,1152,192,552,66,44,frost);
            Word(Skies[(int)r.weather]+"   /   "+Hours[(int)Weather.ClockFor(r.weather,r.hour)]+"     ·     "+r.grid+" 车     ·     "+(r.Mode==Discipline.Endurance?"耐力赛":"冲刺赛"),1154,270,21,pearl,650);
            Box(1154,318,651,1,Snow(.175f));
            Word("分站目标",1154,343,23,frost);
            Word("每项首次达成   +"+TeamCareer.Bonus(round).ToString("N0")+" Cr.",1400,346,18,honey,403,Align.R);
            string goal=r.Mode==Discipline.Endurance?"至少进站一次并完赛":"指挥车手完成比赛";
            for(int i=0;i<3;i++){
                string obj=i==0?goal:i==1?"以前 "+r.target+" 名完赛":r.Task;
                float ty=411+i*50;
                bool done=(season.marks[round]&(1<<i))!=0;
                Dot(1166,ty,10,done?honey:Snow(.39f));
                if(!done)Dot(1166,ty,7,midnight);
                Word(obj,1199,ty-15,22,done?honey:pearl,544);
                if(done)Word("达成",1722,ty-13,18,honey,83,Align.R);
            }
            Panel(1149,559,662,83,16,A(lagoon,.09f));
            Word(r.brief,1170,586,FitLabel(r.brief,20,622,Face.CN),A(frost,.925f),631);
            var car=Model.All[pilot.car];
            GaragePortrait(pilot.Parked,1156,666,249,frost);
            Timing(car.make+"    /    "+car.code,1428,696,374,34,19,honey);
            CourseName(car.name,1426,730,379,60,29,frost);
            if(Button(1151,850,259,77,"更换车辆")){OpenEntryGarage();return;}
            bool open=season.Open(round);
            if(Button(1424,850,386,77,open?"发车设定":"尚未解锁",true,open,24,LaunchKey)){OpenCareerGrid();return;}
            if(!open)Word(c>season.Grade?"完成上一阶段的晋级要求":"先完成上一站",1424,809,17,honey,386,Align.C);
            KeyHint(794,1013,pad?"LB RB":"Q E","阶段",74);
            KeyHint(1034,1013,pad?"D-PAD":"W A S D","选择",96);
            KeyHint(1278,1013,ConfirmKey,"确定",77);
            KeyHint(1510,1013,DriverKey,"训练",50);
            if(open)KeyHint(1660,1013,LaunchKey,"发车设定",72);
        }
        void DriverRecord(float x,float y,float width){
            var h=pilot.team.drivers[0];
            int level=pilot.team.Level(0,out int xp,out int cost);
            Timing("Lv. "+level,x,y,width,51,36,frost);
            Word(cost==0?"经验已满":"下一级    "+xp+" / "+cost+" XP",x+142,y+14,19,pearl,width-143,Align.R);
            Pill(x,y+63,width,7,Snow(.171f));
            Pill(x,y+63,cost==0?width:width*xp/cost,7,lagoon);
            Word("参赛  "+h.starts+"     领奖台  "+h.podiums+"     超车  "+h.passes+"     干净圈  "+h.cleanLaps,x,y+98,20,pearl,width);
        }
        void TrainingScreen(){
            var book=pilot.team;
            StudioPane(69,131,1781,215,32,1,.74f);
            DriverRecord(111,166,731);
            DisplayCN("可用训练点   "+book.Available,972,163,750,58,33,honey);
            Word(book.Earned==0?"首次完成指挥比赛获得训练点。":book.Earned==15?"训练点已全部获得。":"再获得 "+book.NextTraining+" XP 可增加一个训练点。",973,239,21,frost);
            Word("训练永久生效。可在设置的「车队指挥」页重置车手。",973,285,19,pearl);
            for(int i=0;i<3;i++){
                float x=69+i*603;
                StudioPane(x,380,575,441,31,1,.85f);
                Timing("0"+(i+1)+"    /    "+Methods[i],x+39,416,491,36,20,lagoon);
                DisplayCN(Workshops[i],x+35,475,448,74,42,frost);
                Word(TrainingBenefits[i],x+38,574,21,pearl,490);
                int rank=book.training[i];
                for(int j=0;j<5;j++)Pill(x+38+101*j,646,92,9,j<rank?honey:Snow(.19f));
                bool allowed=rank<TeamBook.MaxTraining&&book.Available>0;
                if(Button(x+38,705,494,74,allowed?"训练    ·    1 点":rank>=TeamBook.MaxTraining?"已完成训练":"还需训练点",allowed&&selected==i+1,allowed)){
                    if(book.Train(i)){Save();sound.Cue(ClubCue.Save);Notice(Workshops[i]+"  Lv. "+book.training[i]);}
                }
            }
            if(Button(1384,875,466,76,"返回生涯",false,true,23,DriverKey))ToggleTraining();
            Foot();
        }
        void CoachSettings(){
            var pad=controls.withPad;
            StudioPane(68,246,999,673,32,1,.802f);
            DisplayCN("指挥操作",109,281,450,56,29,frost);
            Word("持续节奏由车手执行，松开即时干预键后车手自动接管。",109,351,20,pearl,883);
            string modifier=pad?"RB":"SHIFT";
            for(int i=0;i<8;i++){
                string key=i switch{0=>pad?"方向键左右    /    A":"A D    /    ENTER",1=>pad?"LB":"空格",2=>pad?"方向键上":"P",
                    3=>pad?"Y    /    X":"C    /    R",4=>modifier+(pad?"   +   RT   /   LT":"   +   W   /   S"),
                    5=>modifier+(pad?"   +   Y   /   A":"   +   E   /   Q"),6=>modifier+(pad?"   +   方向键左右":"   +   A   /   D"),_=>pad?"方向键下":"H"};
                float y=407+58*i;
                Word(i switch{0=>"选择指令    /    下达",1=>"指挥与观赛工具切换",2=>"预约或取消进站",
                    3=>"切换镜头    /    超车侧",4=>"干预油门    /    制动",5=>"尝试超车    /    跟随尾流",6=>"向左或向右变线",_=>"显示或隐藏界面"},110,y,22,frost);
                Word(key,608,y,20,lagoon,411,Align.R);
            }
            StudioPane(1093,246,757,673,32,1,.786f);
            DisplayCN("当前指挥车手",1135,281,580,56,29,frost);
            DriverRecord(1137,381,664);
            Word("重置会清空本车手的经验、训练点与驾驶记录。",1136,595,21,pearl);
            Word("保留生涯目标、奖金、车库和其他车手的进度。",1136,644,21,pearl);
            if(Button(1136,756,667,79,race==null?"重置指挥车手":"退出比赛后可重置",false,race==null))
                RequestDriverReset();
        }
        void RequestDriverReset(){
            if(race!=null)return;
            RequestConfirmation("重置本队指挥车手？","经验、车手记录与训练将全部清零。已获得的生涯成绩和奖金会保留。","确认重置",()=>{
                pilot.team.ResetTeamDriver();Save();Change(Page.Setup,1+optionTab);
                Notice("已重置指挥车手，生涯成绩已保留");
            });
        }
    }
}
