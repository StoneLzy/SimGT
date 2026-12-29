using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void CycleGuide(float x,float y,float width)
        {
            int mode=pilot.ghost?1+Book.reference:0;
            int d=Cycle(x,y,width,54,"计时赛幽灵车",mode==0?"关闭":GuideModes[mode-1]);
            if(d==0)return;
            mode=Roll(mode,d,5);
            pilot.ghost=mode!=0;
            if(pilot.ghost)Book.reference=mode-1;
        }
        void OpenGuides()
        {
            paceLevel=Book.reference==0?1:Book.reference-1;
            Change(Page.Guides,1+paceLevel);
        }
        void GuideRow(Road road,int level,float y)
        {
            const float x=1106,w=731,h=67;
            bool tap=Hit(new Rect(x,y,w,h),out bool warm);
            if(tap||warm&&keyboard&&pageAge>.24f)paceLevel=level;
            float k=Held(level==paceLevel),a=Hover(warm,tap);
            bool ready=road.GhostPace(road.sector1,level,out var one);
            road.GhostPace(road.sector2,level,out var two);
            float duration=road.GhostTime(level);
            var main=Color.Lerp(porcelain,carbon,k);
            var detail=Color.Lerp(mistGrey,enamel,k);
            Panel(x,y,w,h,18,Color.Lerp(Snow(.061f+.075f*a),porcelain,k));
            Rim(x,y,w,h,18,Snow(a*.855f),1.42f);
            MedalSeal(level+1,x+28,y+33,15);
            Type(GuideNames[level],x+55,y,79,h,19.8f,main,Face.Medium);
            if(!ready){Type("此赛道暂无参考数据",x+138,y,494,h,18,detail);return;}
            Timing(Clock(one.elapsed),x+106,y,124,h,17.5f,detail,Align.R);
            Timing(Clock(StudyGap(two.elapsed,one.elapsed)),x+241,y,124,h,17.5f,detail,Align.R);
            Timing(Clock(StudyGap(duration,two.elapsed)),x+376,y,124,h,17.5f,detail,Align.R);
            Timing(Clock(duration),x+504,y,197,h,23.5f,main,Align.R);
        }
        void GuidesScreen()
        {
            int id=pilot.plan.course;
            if(controls.next||controls.prev)id=pilot.plan.course=Roll(id,controls.next?1:-1,Tracks.Count);
            var road=courses[id];
            Scrim(1060);Chrome("幽灵车与基准挑战","TIME TRIAL     /     REFERENCE LAPS");
            if(page!=Page.Guides)return;
            CourseTitle(id);
            StudioPane(73,747,942,194,30,1,.79f);
            ModelPhoto(DrivingSchool.ReferenceCar,89,778,319,porcelain);
            var car=Model.All[DrivingSchool.ReferenceCar];
            Letter("NISSAN    /    R34    /    "+car.year,426,764,540,36,16.8f,ice);
            Title(car.name,425,801,571,55,27.5f,frost);
            Type("原厂借用车    ·    晴天正午    ·    满油     /     一圈",427,867,562,43,19.2f,pearl);
            DisplayCN("原厂基准",1114,125,306,48,26,frost);
            Type("个人最佳",1417,132,165,38,18,mistGrey,Face.CN,Align.R);
            Timing(Clock(Book.standard[id]),1580,129,231,45,22.5f,honey,Align.R);
            float y=197;
            Type("难度",1128,y,99,38,17.6f,pearl);
            for(int n=0;n<3;n++)Timing("S"+(n+1),1218+135*n,y,104,38,17.6f,pearl,Align.R);
            Type("参考圈速",1584,y,223,38,17.6f,pearl,Face.CN,Align.R);
            for(int k=0;k<3;k++)GuideRow(road,k,241+k*77);
            bool available=road.GhostTime(paceLevel)>0;
            if(Button(1107,493,427,65,"挑战"+GuideNames[paceLevel]+"基准",true,available)){
                StartStandard(id,paceLevel);return;
            }
            if(Button(1551,493,286,65,"观看示范",false,available)){
                StartStandard(id,paceLevel,true);return;
            }
            Box(1111,592,715,1,Snow(.171f));
            DisplayCN("自由计时",1114,611,268,52,24,porcelain);
            Type("使用当前车辆、改装、起步用胎与载油量",1361,614,459,46,17.3f,mistGrey,Face.CN,Align.R);
            CycleGuide(1094,676,746);
            Range(1094,734,746,55,"提前出发",ref Book.advance,0,20,display:(Book.advance*.1f).ToString("0.0")+" s");
            Toggle(1094,793,746,56,"每个赛段重新对齐",ref Book.resetAtSector);
            ExplainSchool("提前量也用于驾照示范。设为 0.0 秒可同步观察起步和制动。显示偏移不影响计时。",1112,875,686,18,mistGrey);
            KeyHint(262,1013,controls.withPad?"LB RB":"Q  E","切换赛道",77);
            Foot();
        }
    }
}
