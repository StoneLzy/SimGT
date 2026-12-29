using UnityEngine;
using static SimGT.DrivingSchool;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Stable hit order across both syllabuses. Changing the global grade
        // must never change the screen row used to resume after an attempt.
        const int AcademyBookSize=DrivingSchool.PageStages*PerStage;
        const int AcademyFirst=1+DrivingSchool.PageStages;
        const int AcademyTabs=AcademyFirst+PerStage;
        const int AcademyActions=AcademyTabs+2;
        readonly int[] academyMarks=new int[2];
        int AcademyPage=>lessonFocus/AcademyBookSize;
        static int AcademyRow(int id)=>AcademyFirst+id%PerStage;
        static string LicenceLabel(int grade)=>(grade>=DrivingSchool.PageStages?"大师 · ":"")+DrivingSchool.Grades[grade]+"驾照";
        int lessonFocus;
        float lessonStamp;
        static readonly string[] Medals={"未达标","铜牌","银牌","金牌"};
        static readonly Color bronzeAlloy=VFX.Hex(0xe8aa82),silverAlloy=VFX.Hex(0xd6e3f0);
        static Color MedalInk(int rank)=>rank==3?honey:rank==2?silverAlloy:rank==1?bronzeAlloy:mistGrey;
        void MedalSeal(int rank,float x,float y,float radius,float shine=0)
        {
            if(rank==0){Stamp("Circle",x,y,radius*1.65f,Snow(.26f));return;}
            var c=MedalInk(rank);
            Dot(x,y,radius,Color.Lerp(carbon,c,.29f));
            Stamp("Hair",x,y,2*radius,c);
            Dot(x,y,radius*.76f,c);
            Stamp("Flag",x,y,radius*1.06f,carbon);
            if(shine>.005f)Stamp("Sweep",x,y,2*radius+9,Snow(shine),interfaceClock*69);
        }
        void SchoolLink(float x,float y,bool home)
        {
            float w=home?340:224,h=home?78:51;
            bool tap=Hit(new Rect(x,y,w,h),out bool warm);
            float k=Hover(warm,tap);
            var light=Color.Lerp(porcelain,carbon,k);
            Panel(x,y,w,h,home?24:25,Color.Lerp(A(smokeBlue,.83f),porcelain,k));
            Rim(x,y,w,h,home?24:25,Snow(.29f+.58f*k),1.4f);
            Stamp("Wheel",x+(home?48:34),y+h*.5f,home?38:26,light,14*k);
            Type("驾照学院",x+(home?85:59),y,137,h,home?24:20,light,Face.Medium);
            if(home){
                int z=0;
                for(int n=0;n<DrivingSchool.Stages;n++)z+=Book.CountAt(n,1);
                Timing(z+"  /  "+Count,x+184,y,92,h,18.7f,Color.Lerp(honey,carbon,k),Align.R);
            }
            Angle(x+w-33+4*k,y+h*.5f,16,1,light);
            if(tap)OpenAcademy();
        }
        void SetLesson(int id)
        {
            if((uint)id>=Count||lessonFocus==id)return;
            academyMarks[id/AcademyBookSize]=id;
            lessonFocus=id;lessonStamp=interfaceClock;
            if(Book.Available(id))Book.lesson=id;
        }
        int BookPasses(int volume)
        {
            int n=0;
            for(int i=0;i<DrivingSchool.PageStages;i++)n+=Book.CountAt(volume*DrivingSchool.PageStages+i,1);
            return n;
        }
        void AcademySelectBook(int volume)
        {
            SetLesson(academyMarks[volume]);
            keyboard=true;selected=AcademyRow(lessonFocus);
        }
        // Register after the five class tabs and ten lessons. Their focus
        // numbers also belong to the return-from-race and controller paths.
        int AcademyBooksBar(int unlocked)
        {
            int target=-1;
            Panel(440,13,441,62,31,A(carbon,.81f));
            Rim(440,13,441,62,31,Snow(.26f));
            for(int i=0;i<2;i++){
                float x=444+i*217;
                bool tap=Hit(new Rect(x,17,216,54),out bool warm);
                float k=Held(AcademyPage==i),hot=Hover(warm,tap);
                Color accent=i==0?porcelain:honey;
                Panel(x,17,216,54,27,Color.Lerp(Snow(.13f*hot),accent,k));
                if(hot>.01f)Rim(x-2,15,220,58,29,Snow(.88f*hot),1.8f);
                Type(i==0?"标准驾照":"大师驾照",x+19,17,97,54,21,Color.Lerp(frost,carbon,k),Face.Medium);
                Color minor=Color.Lerp(pearl,enamel,k);
                if(i*DrivingSchool.PageStages>unlocked)
                    Type("待解锁",x+117,17,78,54,17,minor,Face.CN,Align.R);
                else Timing(BookPasses(i)+" / "+AcademyBookSize,x+114,17,83,54,17,minor,Align.R);
                if(tap)target=i;
            }
            KeyHint(904,28,controls.withPad?"X":"R","切换驾照");
            return target;
        }
        void GradeTab(int g,int shown,int unlocked)
        {
            const float w=348,y=104,h=84;
            int tab=g%DrivingSchool.PageStages;
            float x=61+tab*362;
            bool tap=Hit(new Rect(x,y,w,h),out bool warm);
            float mix=Held(shown==g),hot=Hover(warm,tap);
            float a=opacity;
            opacity*=Reveal(.022f*tab,.28f);
            Panel(x,y,w,h,22,Color.Lerp(A(carbon,.77f),porcelain,mix));
            Rim(x,y,w,h,22,Snow(.21f+.69f*hot),1.6f);
            Color main=Color.Lerp(frost,carbon,mix),sub=Color.Lerp(pearl,enamel,mix);
            Dot(x+43,y+42,23,Color.Lerp(A(smokeBlue,.92f),enamel,mix));
            Title(Codes[g],x+18,y+18,50,48,Codes[g].Length>1?18:23,frost,Align.C);
            DisplayCN(DrivingSchool.Grades[g],x+83,y+8,141,39,23,main);
            Type(Themes[g],x+84,y+41,134,33,FitLabel(Themes[g],17,133,Face.CN),sub);
            if(g>unlocked)Type("待解锁",x+222,y,101,h,17.5f,sub,Face.CN,Align.R);
            else{
                int pass=Book.CountAt(g,1);
                Timing(pass+" / 10",x+211,y+8,110,38,18.7f,main,Align.R);
                for(int i=0;i<PerStage;i++){
                    int rank=Book.medals[g*PerStage+i];
                    var c=rank==0?A(sub,.29f):MedalInk(rank);
                    Panel(x+224+i*10,y+55,7,6,3,c);
                }
            }
            opacity=a;
            if(tap){
                int bookmark=academyMarks[AcademyPage];
                SetLesson(g==bookmark/PerStage?bookmark:g*PerStage);
            }
        }
        void LessonRow(int id,int row)
        {
            const float x=80,w=664,h=62;
            float y=273+66*row;
            bool tap=Hit(new Rect(x,y,w,h),out bool warm);
            if(tap&&lessonFocus==id&&Book.Available(id)){StartLesson(id);return;}
            if(tap||warm&&keyboard&&pageAge>.11f)SetLesson(id);
            float hvr=Hover(warm,tap),k=Held(lessonFocus==id);
            float f=Reveal(.035f+.012f*row,.293f);
            float a=opacity;opacity*=f;
            y+=15*(1-f);
            Panel(x,y,w,h,16,Color.Lerp(Snow(.041f+.058f*hvr),Snow(.963f),k));
            Rim(x,y,w,h,16,Snow(.71f*hvr),1.51f);
            var c=Color.Lerp(porcelain,carbon,k);
            var r=Color.Lerp(mistGrey,enamel,k);
            Timing((row+1).ToString("00"),x+22,y,58,h,18.3f,r);
            string title=Lessons[id].title;
            Type(title,x+78+7*k,y,310,h,FitLabel(title,21,309,Face.Medium),c,Face.Medium);
            if(row==PerStage-1&&!Book.Available(id)&&Book.medals[id]==0)
                Type("待解锁",x+410,y,166,h,18,r,Face.CN,Align.R);
            else if(Book.ArchivedOnly(id)){
                Type("旧课",x+400,y,53,h,16.5f,r,Face.CN,Align.R);
                Timing(Clock(Book.archived[id]),x+461,y,115,h,18.6f,r,Align.R);
            }else Timing(Clock(Book.times[id]),x+404,y,172,h,20.2f,c,Align.R);
            if(Book.medals[id]>0)MedalSeal(Book.medals[id],x+620,y+h*.5f,17.4f);
            else Angle(x+618+hvr*4,y+h*.5f,14,1,A(r,.62f));
            opacity=a;
        }
        void LessonRoute(Lesson job,float age)
        {
            const float x=1446,y=256,w=349,h=156;
            var map=maps[job.course];
            float width=Mathf.Min(w,h*map.aspect),height=width/map.aspect;
            var rect=new Rect(x+(w-width)*.5f,y+(h-height)*.5f,width,height);
            Image(map.outline,rect.x,rect.y,width,height,Snow(.35f));
            float begin=Mathf.Max(0,job.start);
            var a=map.Where(begin,rect);
            int n=job.Lap?125:Mathf.Clamp(job.Distance/12,12,72);
            float t=EaseOut(age/.51f);
            for(int i=1;i<=n;i++){
                var b=map.Where(begin+job.Distance*t*i/n,rect);
                Line(a.x,a.y,b.x,b.y,3.24f,frost);a=b;
            }
            foreach(int gate in job.gates){
                var q=map.Where(gate,rect);Dot(q.x,q.y,3.6f,ice);
            }
            var start=map.Where(begin,rect);
            Dot(start.x,start.y,5.4f,mint);
            var dot=map.Where(begin+job.Distance*(t<1?t:Mathf.Repeat((age-.51f)*.162f,1)),rect);
            Dot(dot.x,dot.y,9,A(honey,.26f));Dot(dot.x,dot.y,5.1f,honey);
        }
        void GoalStrip(Targets goal,float x,float y,float width)
        {
            float w=width/3;
            for(int j=0;j<3;j++){
                int rank=3-j;
                float left=x+j*w;
                var tint=MedalInk(rank);
                Panel(left,y,w-10,70,17,A(tint,.1f));
                MedalSeal(rank,left+35,y+35,16.6f);
                Type(Medals[rank],left+63,y,w-80,70,18.8f,tint,Face.Medium);
                Timing(Clock(goal.At(rank)),left+90,y,w-123,70,22.5f,porcelain,Align.R);
            }
        }
        void ExplainSchool(string note,float x,float y,float width,int size,Color inkColour)
        {
            // Wrap CJK at a natural punctuation break without changing the
            // GUIStyle shared by the rest of the HUD.
            if(Measure(note,size,Face.CN)<=width){Type(note,x,y,width,34,size,inkColour);return;}
            int best=1;
            for(int i=1;i<note.Length;i++){
                if(Measure(note.Substring(0,i),size,Face.CN)>width)break;
                best=i;
            }
            int end=best;
            for(int i=best;i>best*.52f;i--)
                if("，。；、".IndexOf(note[i-1])>=0){end=i;break;}
            Type(note.Substring(0,end),x,y,width,31,size,inkColour);
            Type(note.Substring(end),x,y+31,width,31,size,inkColour);
        }
        string Assignment(Lesson job)=>job.Stop?"车身中心停在 "+job.box+" 米绿框内":
            job.Lap?"滚动发车，过线后计时一圈":
            job.gates.Length>0?"车身中心穿过 "+job.gates.Length+" 道蓝门":"通过方格旗标记";
        void LessonSheet(int id,bool open)
        {
            var job=Lessons[id];var target=Marks[id];
            var model=Model.All[job.car];
            float k=EaseOut((interfaceClock-lessonStamp)/.26f);
            var m=GUI.matrix;float a=opacity;
            Push(16*(1-k));opacity*=.58f+.42f*k;
            const float x=824,w=982;
            if(Book.ArchivedOnly(id))
                Type(Book.medals[id]>0?"旧课用时已归档，奖牌保留":"旧课用时已归档",x+605,221,367,30,17.4f,pearl,Face.CN,Align.R);
            else if(Book.medals[id]>target.Medal(Book.times[id]))
                Type("保留已获"+Medals[Book.medals[id]],x+605,221,367,30,17.4f,pearl,Face.CN,Align.R);
            Timing(Code(id)+"     /     "+TrackLatin[job.course],x,244,605,31,17.8f,ice);
            DisplayCN(job.title,x-2,281,613,63,FitLabel(job.title,37,606,Face.DisplayCN),frost);
            Word(job.focus,x,353,21,pearl,606);
            Flag(Nations[job.course],x+1,405,18.2f);
            string dist=(job.Distance*.001f).ToString("0.000")+" km";
            Type(TrackNames[job.course]+"     /     "+dist+"     /     "+Skies[(int)job.sky]+" · "+Hours[(int)job.period],
                x+43,393,602,43,18.5f,mistGrey);
            LessonRoute(job,interfaceClock-lessonStamp);
            Box(x,449,w,1,Snow(.185f));
            ModelPhoto(job.car,x+4,476,231,porcelain);
            Letter(model.make+"     /     "+model.year,x+266,473,367,31,17,pearl);
            Title(model.name,x+265,510,403,49,FitLabel(model.name,25,399,Face.Headline),frost);
            Type("借用车辆     /     "+Tyres[(int)job.Rubber],x+267,563,416,35,17.8f,mistGrey);
            Type("起步速度   "+job.kph+" km/h",x+633,470,w-633,39,18.2f,mistGrey,Face.CN,Align.R);
            string assignment=Assignment(job);
            Type(assignment,x+666,514,w-666,45,FitLabel(assignment,21,w-666,Face.Medium),ice,Face.Medium,Align.R);
            Type("四轮越界或碰墙即失败",x+641,561,w-641,36,17.6f,mistGrey,Face.CN,Align.R);
            GoalStrip(target,x,622,w+10);
            Type("教练提示",x,715,124,39,19,honey,Face.Medium);
            ExplainSchool(job.tip,x+126,719,w-126,20,pearl);
            GUI.matrix=m;opacity=a;
            Box(x,800,w,1,Snow(.166f));
            if(!open){
                int grade=id/PerStage;
                string hint=grade<=Book.Unlocked?"前九项均获得铜牌即可挑战第十项":
                    grade>=DrivingSchool.PageStages&&Book.Unlocked<DrivingSchool.PageStages?
                    "标准驾照全部 50 项获得铜牌，即可解锁大师驾照":
                    "通过"+LicenceLabel(grade-1)+"的全部十项，即可解锁本级";
                Type(hint,x,836,w,77,22,cloud,Face.Medium,Align.C);
                return;
            }
            string lead=Book.follow?(Book.advance>0?"示范车  +"+(Book.advance*.1f).ToString("0.0")+" s":"示范车  同步"):"示范幽灵车";
            Toggle(x,850,326,66,lead,ref Book.follow);
            if(Button(x+370,847,251,72,"观看示范")){StartLesson(id,true);return;}
            bool onLesson=keyboard&&selected==AcademyRow(id);
            if(Button(x+645,847,w-645,72,Book.times[id]>0?"再次挑战":"开始挑战",true,
                shortcut:onLesson?ConfirmKey:null))StartLesson(id);
        }
        void AcademyScreen()
        {
            Dark(.36f);
            Image(fadeUp,-edgeX,485,1920+2*edgeX,595+edgeY,Shade(.66f));
            Chrome("驾照学院");
            if(page!=Page.Academy)return;
            CreditLine(1518,23);
            if(!PresentingLicence&&inputEntry!=Time.frameCount){
                if(controls.recover&&!commit&&!controls.press){
                    sound.Cue(ClubCue.Move);
                    AcademySelectBook(1-AcademyPage);
                }
                else if(controls.next||controls.prev){
                    int tab=lessonFocus/PerStage%DrivingSchool.PageStages;
                    SetLesson(AcademyPage*AcademyBookSize+Roll(tab,controls.next?1:-1,DrivingSchool.PageStages)*PerStage);
                    MenuFocus(AcademyFirst);
                }
            }
            int grade=lessonFocus/PerStage,unlocked=Book.Unlocked;
            for(int i=0;i<DrivingSchool.PageStages;i++)
                GradeTab(i+AcademyPage*DrivingSchool.PageStages,grade,unlocked);
            grade=lessonFocus/PerStage;
            StudioPane(60,210,705,749,32,0,.861f);
            StudioPane(784,210,1075,749,32,1,.83f);
            Type("科目",103,216,213,52,18,mistGrey);
            Type("个人最佳",449,216,209,52,18,mistGrey,Face.CN,Align.R);
            for(int i=0;i<PerStage;i++){
                LessonRow(grade*PerStage+i,i);
                if(page!=Page.Academy)return;
            }
            int switchTo=AcademyBooksBar(unlocked);
            LessonSheet(lessonFocus,Book.Available(lessonFocus));
            if(page!=Page.Academy)return;
            KeyHint(238,1013,controls.withPad?"LB RB":"Q  E","切换等级",76);
            for(int j=0;j<2;j++){
                int model=SchoolBook.Gift(grade,j!=0);
                float left=514+416*j;
                MedalSeal(j==0?1:3,left,1032,15.5f);
                Type(j==0?"全铜奖励":"全金奖励",left+28,1007,99,51,17.6f,cloud);
                string name=Model.All[model].name;
                Title(name,left+127,1007,244,51,FitLabel(name,18,239,Face.Headline),porcelain);
            }
            if(HasLicence(grade)){
                if(Button(1115,14,284,60,"重看授证",false,true,21,DriverKey)||
                   !PresentingLicence&&inputEntry!=Time.frameCount&&controls.camera)
                    ShowLicence(grade,false);
            }
            Foot();
            if(switchTo>=0)AcademySelectBook(switchTo);
        }
    }
}
