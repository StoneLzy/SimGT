using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        string StudyCode=>StandardRun?"R34   /   "+GuideNames[paceLevel]:
            (lessonIndex>=AcademyBookSize?"大师 · ":"")+DrivingSchool.Grades[lessonIndex/DrivingSchool.PerStage]+
            "   /   "+DrivingSchool.Code(lessonIndex);
        static string MetresLeft(float value)=>Mathf.Max(0,Mathf.CeilToInt(value))+" m";
        // The same hit rectangles are used by the race input path. Keep
        // these commands independent of menu focus, the camera and pit UI.
        Rect StudyBack=>studyWaiting?new Rect(68,967,183,62):new Rect(65,690,207,54);
        Rect StudyTake=>studyWaiting?new Rect(1596,967,250,62):new Rect(65,748,207,54);
        void StudyShortcuts()
        {
            void ActionHint(Rect r,string key,string label){
                bool over=!controls.withPad&&r.Contains(controls.pointer);
                if(over)Image(fadeLeft,r.x+23,r.yMax-6,r.width-46,1.65f,ice);
                ButtonCaption(r.x,r.y,r.width,r.height,label,studyWaiting?22:20,
                    over?ice:frost,Face.Medium,false,false,key);
            }
            ActionHint(StudyBack,BackKey,StandardRun?"返回挑战列表":"返回学院");
            if(observe)ActionHint(StudyTake,controls.withPad?"X":"R","直接挑战");
        }
        void StudyReady()
        {
            float show=Smooth01(pageAge/.32f);
            opacity=show;
            float y=56+14*(1-show);
            Color accent=observe?ice:StandardRun?MedalInk(paceLevel+1):honey;
            string label=StudyCode+"     /     "+(observe?"观看示范":"准备挑战");
            float rule=Mathf.Clamp(Measure(label,24,Face.Medium)*.5f+26,98,271);
            Image(fadeRight,849-rule,y+23,111,1.8f,A(accent,.85f));
            Image(fadeLeft,960+rule,y+23,111,1.8f,A(accent,.85f));
            Type(label,520,y,880,46,24,accent,Face.Medium,Align.C);
            DisplayCN(exercise.title,247,y+42,1426,91,55,frost,Align.C);
            string launch=exercise.kph>0?exercise.kph+" km/h 带速起步":"静止起步";
            Type(launch+"     ·     "+Assignment(exercise),310,y+136,1300,44,23,porcelain,Face.Medium,Align.C);
            float cy=871+14*(1-show);
            float attention=.5f-.5f*Mathf.Cos(pageAge*3.14f);
            Pill(785,cy,350,69,Snow(.86f+.14f*attention));
            bool old=raceLettering;raceLettering=false;
            ButtonCaption(785,cy,350,69,observe?"按任意键开始演示":"按任意键开始",24,enamel,Face.Medium,true,false,ConfirmKey);
            raceLettering=old;
            StudyShortcuts();
            opacity=1;
        }
        void StudyReadout(Entrant e,Vehicle v)
        {
            const float x=69,y=39,x2=1852;
            bool rolling=exercise.Lap&&!e.started;
            var accent=observe?ice:StandardRun?MedalInk(paceLevel+1):honey;
            float titleWidth=Mathf.Clamp(Measure(exercise.title,32,Face.DisplayCN),390,ShowRearFeed?414:598);
            var code=StudyCode;
            Type(code,x,y,295,43,21.6f,accent,Face.Medium);
            if(observe){
                float tag=x+Mathf.Max(174,Measure(code,22,Face.Medium)+24);
                Pill(tag,y+4,106,35,ice);
                Type("示范",tag,y+4,106,35,18,ink,Face.Medium,Align.C);
            }
            DisplayCN(exercise.title,x-2,y+42,titleWidth,61,FitLabel(exercise.title,32,titleWidth,Face.DisplayCN),frost);
            string note=Assignment(exercise);
            if(exercise.gates.Length>0){
                int done=attempt.passed;
                note="蓝门    "+done+" / "+exercise.gates.Length+
                    (done<exercise.gates.Length?"     ·     距下一道  "+MetresLeft(exercise.gates[done]-v.s):"     ·     全部通过");
            }else if(rolling)note="滚动起步    ·    距计时线  "+MetresLeft(-v.s);
            else if(!exercise.Stop)note="距终点    "+MetresLeft(exercise.finish-v.s);
            Type(note,x,y+110,598,42,20.5f,pearl);
            float progress=Mathf.Clamp01((v.s-Mathf.Max(0,exercise.start))/exercise.Distance);
            HudTrack(x,y+167,390,4);
            Panel(x,y+167,390*progress,4,2,accent);
            foreach(int s in exercise.gates){
                float t=(s-exercise.start)/(float)exercise.Distance;
                Dot(x+390*t,y+169,5.4f,s<v.s?mint:ice);
            }
            Dot(x+390*progress,y+169,5.8f,porcelain);
            Letter("TIME",x2-415,y+14,112,46,18,pearl,Align.R);
            Type(TapeTime(e.lapTime),x2-292,y-4,292,81,52,frost,Face.Instruments,Align.R);
            Box(x2-394,y+79,394,1.1f,Snow(.41f));
            Type(StandardRun?GuideNames[paceLevel]+"基准":"金牌目标",x2-394,y+90,193,45,19.5f,accent,Face.Medium);
            Digits(Clock(TargetTime),x2-276,y+86,276,49,26,accent,Align.R);
            if(referenceLap!=null&&!rolling){
                float d=Mathf.Round(referenceLap.Delta(v.s,e.lapTime)*1000)*.001f;
                Type("参考车时差",x2-394,y+139,169,39,18.5f,pearl);
                Digits(Delta(d),x2-242,y+134,242,45,24.2f,d<=0?mint:ruby,Align.R);
            }else if(observe){
                float gas=v.throttle,stop=v.brake;
                Type("制动",x2-394,y+141,64,33,16.7f,pearl);
                Type("油门",x2-188,y+141,64,33,16.7f,pearl);
                Bar(x2-337,stop,ruby);Bar(x2-130,gas,mint);
                void Bar(float left,float fraction,Color color)
                {
                    HudTrack(left,y+154,130,7);
                    Panel(left,y+154,130*fraction,7,3.5f,color);
                }
            }
        }
        void StopApproach(Vehicle v)
        {
            if(!started||race.time<.44f)return;
            float gap=exercise.finish-v.s;
            bool inside=gap<=0;
            bool hint=pilot.braking&&lessonIndex<3;
            bool brake=hint&&v.s+v.Speed*.21f>=Goals.brakeAt;
            var color=inside?mint:brake?ruby:ice;
            string status=inside?"框内停稳":brake?"立即制动":"距停车框";
            string value=inside?(exercise.box+gap).ToString("0.0")+" m":MetresLeft(gap);
            float k=SMath.Smooth((race.time-.44f)/.24f);
            float a=opacity;opacity*=k;
            Box(93,308,332,2.5f,A(color,.91f));
            Type(status,94,246,160,71,22,color,Face.Medium);
            Timing(value,256,246,168,71,26.5f,frost,Align.R);
            if(inside)Type("距红线",246,319,176,35,17.6f,pearl,Face.CN,Align.R);
            opacity=a;
        }
        // Subtract the displayed crossing times. All three displayed
        // intervals and their differences then add up to the lap clock.
        static float StudyGap(float lap,float target)=>
            (Mathf.RoundToInt(lap*1000)-Mathf.RoundToInt(target*1000))*.001f;
        void StudySegment(int n,out float timed,out float target,out float speed)
        {
            var road=race.road;
            road.GhostPace(road.sector1,paceLevel,out var first);
            road.GhostPace(road.sector2,paceLevel,out var second);
            float atTwo=Player.split1+Player.split2;
            timed=n==0?Player.split1:n==1?StudyGap(atTwo,Player.split1):StudyGap(attempt.seconds,atTwo);
            target=n==0?first.elapsed:n==1?StudyGap(second.elapsed,first.elapsed):StudyGap(TargetTime,second.elapsed);
            speed=n==0?first.speed*3.6f:n==1?second.speed*3.6f:attempt.exit;
        }
        void StudySectors()
        {
            const float x=1100;
            float previous=opacity,open=Reveal(.23f,.42f),y=302+(1-open)*28;
            opacity*=open;
            StudioPane(x,y,719,347,31,1,.866f);
            DisplayCN(observe?"示范分段":"赛段对照",x+38,y+22,371,56,26,porcelain);
            Type(GuideNames[paceLevel]+"基准",x+418,y+26,260,45,18.5f,MedalInk(paceLevel+1),Face.Medium,Align.R);
            Type("赛段",x+43,y+89,90,34,17,pearl);
            Type(observe?"用时":"本圈",x+114,y+89,165,34,17,pearl,Face.CN,Align.R);
            Type(observe?"累计":"基准",x+296,y+89,167,34,17,pearl,Face.CN,Align.R);
            Type(observe?"段末速度":"时差",x+487,y+89,191,34,17,pearl,Face.CN,Align.R);
            float cumulative=0;
            for(int i=0;i<3;i++){
                float k=Reveal(.33f+i*.081f,.32f),r=y+133+i*61;
                opacity=previous*open*k;
                StudySegment(i,out var timed,out var target,out var endSpeed);
                cumulative+=timed;
                float gap=StudyGap(timed,target);
                Box(x+42,r,636,1,Snow(.21f));
                r+=(1-k)*13;
                Timing("S"+(i+1),x+43,r,82,61,21,ice);
                Timing(Clock(timed),x+114,r,165,61,22.3f,porcelain,Align.R);
                Timing(Clock(observe?(i==2?attempt.seconds:cumulative):target),
                    x+296,r,167,61,22.3f,pearl,Align.R);
                string result=observe?Mathf.RoundToInt(endSpeed)+" km/h":Delta(gap);
                Timing(result,x+487,r,191,61,21,observe?ice:gap<=0?mint:ruby,Align.R);
            }
            opacity=previous;
        }
        string StudyAdvice()
        {
            var run=attempt;
            switch(run.reason){
                case Verdict.Overshoot:return "越过了停车框末端。提早制动，并保持刹车到车身在绿色区域内完全停稳。";
                case Verdict.Gate:
                    string missed="错过第 "+(run.passed+1)+" 道蓝门";
                    float distance=Mathf.Abs(run.gap)-exercise.HalfWindow;
                    if(distance>0)missed+="，车身中心向"+(run.gap>0?"右":"左")+"偏出 "+distance.ToString("0.00")+" 米";
                    return missed+"。"+(run.passed<exercise.review.Length?exercise.review[run.passed]:"下一次稍早调整进弯位置。");
                case Verdict.Limits:return "四轮越过赛道边界。调整入弯速度，出弯时给外侧轮胎多留一些路面。";
                case Verdict.Wall:return "碰到了护栏。进弯前先把速度降下来，等出口看清后再逐步加油。";
                case Verdict.Reverse:return "车辆出现反向行驶。保持向前，停车练习中若提前刹停，可轻点油门驶入框内。";
                case Verdict.Pit:return "进入了维修通道。考核期间请留在赛道内。";
                case Verdict.Time:return "超过本次考核时限。先观察示范车的制动点和回正时机，再试一次。";
                case Verdict.Reset:return "重置车辆会中断本次考核。可以重新开始。";
            }
            if(observe)return "示范使用相同的轮胎和动力设定。留意踏板读数，尤其是松开刹车到开始加速之间的停顿。";
            if(StandardRun){
                int sector=1;float loss=0;
                for(int i=0;i<3;i++){
                    StudySegment(i,out var actual,out var goal,out _);
                    float diff=StudyGap(actual,goal);
                    if(diff>loss){loss=diff;sector=i+1;}
                }
                if(loss>0)return "第 "+sector+" 赛段比基准慢 "+loss.ToString("0.000")+" 秒。看一遍示范，对照进弯前的刹车点和弯心后的开油时机。";
                return paceLevel==2?"三个赛段均达到高阶基准，试着再跑一圈保持节奏。":"三个赛段均达到基准，可以挑战下一档了。";
            }
            if(exercise.Stop)return "停车位置在绿框内 "+(run.endpoint-exercise.finish).ToString("0.0")+" 米。"+
                (response.rank==3?"制动时机准确，车辆已停稳。":"试着将停车位置再靠近绿框入口，缩短制动后的低速滑行。");
            if(referenceLap!=null&&response.rank<3){
                if(run.LargestLoss(referenceLap,out int section,out float lost)){
                    string part=exercise.Lap?"第 "+(section+1)+" 赛段":
                        section==0?"起点到第 1 道门":
                        section==exercise.gates.Length?"最后一道门到终点":
                        "第 "+section+" 到 "+(section+1)+" 道门";
                    return part+"比示范慢 "+lost.ToString("0.000")+" 秒。"+exercise.review[section];
                }
                if(!exercise.Lap&&run.firstBrake>0&&referenceLap.firstBrake>0){
                    float delta=run.firstBrake-referenceLap.firstBrake;
                    if(Mathf.Abs(delta)>3)return "第一次制动比示范"+(delta>0?"晚":"早")+"了约 "+
                        Mathf.RoundToInt(Mathf.Abs(delta))+" 米。结合进弯速度微调刹车点。";
                }
                if(run.exit+4<referenceLap.exitSpeed)
                    return "冲线速度比参考车低 "+Mathf.RoundToInt(referenceLap.exitSpeed-run.exit)+" km/h。尝试稍晚切入最后的弯心，争取更早加速。";
            }
            return exercise.tip;
        }
        void AssessmentScreen()
        {
            bool cleanRun=attempt.Valid,standard=StandardRun;
            int rank=response.rank;
            bool reached=cleanRun&&!observe&&rank>=(standard?paceLevel+1:1);
            string label=observe?"示范结束":!cleanRun?"考核中止":
                standard?(reached?"挑战成功":"未达目标"):rank==0?"未达标":Medals[rank];
            Color mark=observe?ice:rank>0?MedalInk(rank):ruby;
            float rise=Reveal(.03f,.435f);
            Dark(.21f);
            Chrome(standard?"基准挑战":"驾照学院",TrackLatin[Venue],false);
            var m=GUI.matrix;Push(0,(1-rise)*33);
            Type(StudyCode,88,156,551,46,23,mark,Face.Medium);
            DisplayCN(exercise.title,85,209,870,85,53,porcelain);
            bool awarded=cleanRun&&!standard&&!observe&&rank>0;
            float reveal=Reveal(.16f,.44f);
            if(awarded)Prize(true,rank,188,399,210,pageAge-.16f);
            DisplayCN(label,awarded?293+27*reveal:87,334,676,132,77,mark);
            if(cleanRun){
                Timing(Clock(attempt.seconds),86,479,651,122,76,frost);
                if(response.improved&&response.previous>0)
                    Type("刷新个人最佳",545,519,268,51,23,mint,Face.Medium);
                float goal=standard?TargetTime:Goals.At(Mathf.Clamp(rank+1,1,3));
                string target=standard?GuideNames[paceLevel]+"基准":Medals[Mathf.Clamp(rank+1,1,3)]+"目标";
                Type(target,91,621,175,43,21,pearl,Face.Medium);
                Timing(Clock(goal),257,614,212,55,25.5f,pearl);
                float diff=StudyGap(attempt.seconds,goal);
                Timing(Delta(diff),489,614,289,55,25.5f,diff<=0?mint:ruby);
            }else{
                Type("本次用时",90,501,156,49,21,pearl);
                Timing(Clock(attempt.seconds),238,494,381,61,32.6f,pearl);
                Type(Assignment(exercise),90,595,757,53,24,ice,Face.Medium);
            }
            Box(90,697,751,1,Snow(.225f));
            ExplainSchool(StudyAdvice(),91,736,749,22,pearl);
            GUI.matrix=m;
            if(standard&&cleanRun)StudySectors();
            if(!standard&&!observe&&response.rank>0&&(response.paid>0||response.gift>=0||response.goldGift>=0)){
                var delay=Reveal(.24f,.46f);
                opacity=delay;
                float y=282+(1-delay)*31;
                StudioPane(1170,y,649,365,34,1,.84f);
                Letter("DRIVING ACADEMY",1211,y+36,414,33,17.1f,ice);
                DisplayCN(response.paid>0?"首次达标奖励":"驾照奖励车",1209,y+75,320,64,28,porcelain);
                if(response.paid>0)Timing("+ "+response.paid.ToString("N0")+" Cr.",1494,y+82,293,48,25,honey,Align.R);
                Box(1213,y+160,561,1,Snow(.21f));
                if(response.gift>=0||response.goldGift>=0){
                    bool pair=response.gift>=0&&response.goldGift>=0;
                    for(int n=0;n<(pair?2:1);n++){
                        bool gold=n==1||response.gift<0;
                        int model=gold?response.goldGift:response.gift;
                        float row=y+(pair?169+90*n:208);
                        ModelPhoto(model,1200,row,201,Color.white);
                        Type(gold?"全金达成    ·    已入库":"全级通过    ·    已入库",1428,row,353,35,19,gold?honey:ice);
                        string name=Model.All[model].name;
                        Title(name,1428,row+33,355,43,FitLabel(name,23,352,Face.Headline),frost);
                    }
                }else{
                    int level=lessonIndex/DrivingSchool.PerStage;
                    for(int n=0;n<DrivingSchool.PerStage;n++){
                        int at=level*DrivingSchool.PerStage+n;
                        MedalSeal(Book.medals[at],1238+57*n,y+237,21,at==lessonIndex?1:0);
                    }
                    Type("本级已通过 "+Book.CountAt(level,1)+" / 10     ·     金牌 "+Book.CountAt(level,3),
                        1211,y+285,563,44,20,pearl);
                }
                opacity=1;
            }
            int next=standard?-1:Book.Next(lessonIndex);
            bool canGo=reached&&(standard?paceLevel<2:Book.Available(next));
            if(Button(89,879,347,77,observe?"直接挑战":"重新挑战",true,
                shortcut:observe?(controls.withPad?"X":"R"):null)||
               observe&&controls.recover&&inputEntry!=Time.frameCount){
                if(!observe)Restart();
                else TakeStudy();
                return;
            }
            string nextLabel=standard?"挑战下一档":next==AcademyBookSize&&lessonIndex<AcademyBookSize?"挑战大师驾照":"下一项";
            if(canGo&&Button(453,879,278,77,nextLabel)){
                if(standard)StartStandard(Venue,paceLevel+1);else StartLesson(next);return;
            }
            if(!observe&&Button(748,879,278,77,"观看示范")){
                if(standard)StartStandard(Venue,paceLevel,true);else StartLesson(lessonIndex,true);
                return;
            }
            if(Button(1043,879,278,77,"回看本次",false,tape.written>1)){StartReplay();return;}
            if(Button(1471,879,347,77,standard?"返回幽灵挑战":"返回驾照学院")){LeaveEvent();return;}
            if(!standard&&!observe&&HasLicence(lessonIndex/DrivingSchool.PerStage)){
                if(Button(1485,678,334,63,"重看授证",false,true,21,DriverKey)||
                   !PresentingLicence&&inputEntry!=Time.frameCount&&controls.camera)
                    ShowLicence(lessonIndex/DrivingSchool.PerStage,false);
            }
            KeyHint(85,1013,controls.withPad?"B":"ESC","返回",58);
            Foot();
        }
    }
}
