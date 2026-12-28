using UnityEngine;

namespace SimGT
{
    // A per-race copy. Returning here from the results board must leave
    // the old Session, its replay and the selected garage slot intact.
    public sealed partial class ClubGame
    {
        Page gridFrom;
        WeekendPlan gridPlan;
        Series gridSeries;
        Setup gridCar;
        Spec gridSpecs;
        int gridTyre,gridEnergy;
        int GridRow=>gridSeries==null?pilot.Parked:pilot.Row(gridSeries.car,gridSeries.vin);
        void PickGridTyre(int tyre){
            int row=GridRow,price=Pilot.RubberPrice(tyre);
            if(pilot.HasTyre(row,tyre)){gridTyre=tyre;return;}
            if(pilot.credits<price){Notice("余额不足，还差 "+(price-pilot.credits).ToString("N0")+" Cr.");return;}
            RequestConfirmation("购买"+Tyres[tyre]+"？",
                "此车永久可用，含进站换装。费用 "+price.ToString("N0")+" Cr.，余额 "+pilot.credits.ToString("N0")+" Cr.。",
                "购买并装车",()=>{
                    if(pilot.StockTyres(row,1<<tyre)){gridTyre=tyre;sound.Cue(ClubCue.Save);}
                    else Notice("购买未完成，余额已保留");
                    Change(Page.Grid);
                });
        }
        void OpenGrid(bool quick=false){
            gridFrom=page;
            gridSeries=page==Page.Finish?series:page==Page.Cup?pilot.tour.Active?pilot.tour:PrepareSeason():null;
            gridPlan=gridSeries==null?pilot.plan.Copy():gridSeries.Plan();
            if(gridPlan.OpenLaps)gridPlan.directing=false;
            gridCar=gridSeries==null?Tune.Copy():pilot.Prepared(gridSeries.car,gridSeries.vin,gridSeries.slot).Copy();
            gridTyre=pilot.automaticWet?pilot.StartingTyre(GridRow,gridPlan.sky,gridCar.tyre):gridCar.tyre;
            gridEnergy=Model.All[gridCar.car].Electric?100:Vehicle.Tank;
            gridSpecs=null;
            changeStamp=cycleStamp=interfaceClock;
            // The quick path uses precisely the same vehicle, owned tyres,
            // driver and fuel as an untouched grid. Never confirm a purchase.
            if(quick&&pilot.HasTyre(GridRow,gridTyre)){EnterGrid();return;}
            Change(Page.Grid);
            if(quick)PickGridTyre(gridTyre);
        }
        void BackFromGrid(){
            Change(gridFrom);
        }
        void EnterGrid(){
            if(!pilot.HasTyre(GridRow,gridTyre)){PickGridTyre(gridTyre);return;}
            plan=gridPlan;series=gridSeries;
            if(!plan.OpenLaps){
                pilot.plan.startMode=plan.startMode;
                if(series!=null)series.startMode=plan.startMode;
            }
            submitted=gridCar.Copy();submitted.tyre=gridTyre;
            entryEnergy=gridEnergy;
            drySelection=!Compound.All[gridTyre].rain?gridTyre:
                Compound.All[gridCar.tyre].rain?-1:gridCar.tyre;
            Begin(false);
        }
        static string FuelLabel(Entrant e){
            int amount=e.PlannedEnergy;
            if(amount<=0)return e.car.spec.model.Electric?"不补电":"不加油";
            if(amount>=e.car.Capacity)return e.car.spec.model.Electric?"充满":"加满";
            return "+ "+amount+(e.car.spec.model.Electric?" %":" L");
        }
        static string StopLabel(Entrant e)=>(e.keepSet?"保留原胎":Tyres[(int)e.order])+"    /    "+FuelLabel(e);
        void GridScreen(){
            if(GridAction){sound.Cue(ClubCue.Confirm);EnterGrid();return;}
            var p=gridPlan;
            if(race!=null){
                var scene=Programme(p.course,p.sky,p.TimeOfDay);
                if(scene)Photo(scene,-edgeX,-edgeY,1920+2*edgeX,1080+2*edgeY,frost);
            }
            Scrim(1084);Chrome("发车设定",gridSeries==null?"STARTING GRID":gridSeries.Group.category+"    /    ROUND 0"+(1+gridSeries.round));
            if(page!=Page.Grid)return;
            CourseTitle(p.course);
            var model=Model.All[gridCar.car];
            bool ev=model.Electric;
            const float x=1150,w=699;
            StudioPane(62,735,963,p.OpenLaps?199:259,32,1,.621f);
            GaragePortrait(GridRow,82,758,348,frost,gridSeries?.slot??-1);
            Timing(model.make+"    /    "+model.code,470,758,528,38,18,honey);
            CourseName(model.name,469,794,529,58,36,frost);
            string mode=gridSeries==null?EventNames[(int)p.mode]:gridSeries.Group.title;
            Word(mode+(p.OpenLaps?"    /    圈数不限":"    /    "+p.Length+" 圈    /    "+p.Count+" 辆参赛"),472,869,19.8f,pearl,546);
            Box(x,236,w,1,Snow(.21f));
            Stamp(WeatherIcon[(int)p.sky],x+28,176,47,porcelain);
            Word(Skies[(int)p.sky],x+76,155,22,porcelain,183);
            Letter(HourCode[(int)p.TimeOfDay],x+78,181,170,35,17,mistGrey);
            Forecast(p.sky,p.course,0,x+248,138,w-248);
            DisplayCN("起步用胎",x,256,249,52,24,porcelain);
            int hint=Weather.GridTyre(p.sky,(int)(model.Competition?Tyre.RaceMedium:Tyre.Sport));
            Word("天气建议    "+Tyres[hint],x+251,274,18,ice,w-251,Align.R);
            // The last row collects wet and drift tyres. Each group
            // stays in place so it is easy to compare dry and wet choices.
            for(int i=0;i<Compound.Order.Length;i++){
                int tyre=Compound.Order[i];var c=Compound.All[tyre];
                bool chosen=tyre==gridTyre;
                int row=c.DisplayRow;
                float y=323+row*59;
                if(i%3==0)Type(Compound.Families[row],x,y,180,50,18.5f,gridTyre==tyre||Compound.All[gridTyre].DisplayRow==row?frost:mistGrey);
                float wide=(w-175)/3;
                float u=x+175+i%3*wide;
                bool click=Hit(new Rect(u,y,wide-6,50),out bool hot);
                float t=Hover(hot,click),z=Held(chosen);
                var col=row==3?i==9?mint:i==10?ice:honey:i%3==2?ruby:i%3==1?honey:pearl;
                float width=wide-9;
                Panel(u,y,width,49,17,Snow(.055f+t*.088f));
                Panel(u,y,width,49,17,A(porcelain,z));
                Rim(u,y,width,49,17,Snow(.077f+t*.39f+.29f*z));
                var stripe=i%3==0&&row!=3?Color.Lerp(pearl,slate,z):col;
                Dot(u+21,y+24.5f,9+z,Color.Lerp(Shade(.51f),carbon,z));
                Rim(u+12,y+15.5f,18,18,9,stripe,3.2f);
                if(z>0)Dot(u+21,y+24.5f,z*2.7f,stripe);
                Timing(c.code,u+39,y,53,49,18,Color.Lerp(col,enamel,z));
                bool own=pilot.HasTyre(GridRow,tyre);
                string name=row==3?Tyres[tyre]:i%3==0?"硬胎":i%3==1?"中胎":"软胎";
                Type(name,u+71,y+(own?0:1),width-88,own?49:25,own?18:16,Color.Lerp(pearl,carbon,z),Face.Medium,Align.R);
                if(!own)Timing(Pilot.RubberPrice(tyre).ToString("N0")+" Cr.",u+43,y+22,width-60,23,14.2f,honey,Align.R);
                if(click){PickGridTyre(tyre);if(page!=Page.Grid)return;}
            }
            if(gridSpecs==null||gridSpecs.setup.tyre!=gridTyre){
                var draft=gridCar.Copy();draft.tyre=gridTyre;gridSpecs=new Spec(draft);
            }
            PPBadge(gridSpecs.PP.ToString("F2"),282,879,true,1.26f);
            var selectedTyre=Compound.All[gridTyre];
            float dry=gridSpecs.Friction((Tyre)gridTyre,0),wet=gridSpecs.Friction((Tyre)gridTyre,1);
            Word("干地  "+dry.ToString("F2")+"      湿地  "+wet.ToString("F2")+"      工作温度  "+selectedTyre.Low+" – "+selectedTyre.High+" °C",x,578,18,cloud,503);
            Timing("PP   "+gridSpecs.PP.ToString("F2"),x+501,563,191,51,21,honey,Align.R);
            Box(x,627,w,1,Snow(.2f));
            Range(x-14,644,w+23,65,ev?"起步电量":"起步载油量",ref gridEnergy,ev?5:1,ev?100:Vehicle.Tank,ev?" %":" L",ev?5:1);
            string note=ev?"电池质量固定，回收制动可补充电量":
                "燃油质量  "+(gridEnergy*.741f).ToString("F1")+" kg     /     发车总重  "+(gridSpecs.mass+gridEnergy*.741f).ToString("F1")+" kg";
            Word(note,x,733,18.8f,pearl,w);
            bool fixedEnergy=p.mode==Discipline.Free&&!p.freeConsumption;
            bool scarce=!fixedEnergy&&(ev?gridEnergy<20:gridEnergy<6);
            string caution=scarce?"起步储量较低，请留意途中补给":selectedTyre.slick&&Weather.WetWeekend(p.sky)?"湿滑路面上光头胎容易失去抓地力":
                selectedTyre.rain&&!Weather.WetWeekend(p.sky)?fixedEnergy?"干路上雨胎温度会上升":"干路上雨胎温度与磨损会上升":"仅本场生效，车库方案保持不变";
            bool risk=scarce||caution[0]!='仅';
            if(fixedEnergy&&!risk)caution="固定油量或电量，轮胎不磨损，胎温仍会变化";
            Dot(x+6,797,4.5f,risk?sun:polar);
            Word(caution,x+24,784,18.4f,risk?sun:mistGrey,w-24);
            if(Button(x,856,194,72,"恢复建议",false,true,20)){
                gridTyre=pilot.StartingTyre(GridRow,p.sky,gridCar.tyre);gridEnergy=ev?100:Vehicle.Tank;
            }
            if(Button(x+211,856,w-211,72,p.mode==Discipline.Free?"开始自由驾驶":p.directing?"指挥发车":"确认发车",true)){EnterGrid();return;}
            if(!p.OpenLaps)DriverSelector(p);
            LaunchFoot(p.OpenLaps&&p.mode==Discipline.Free?"自由驾驶":p.directing?"指挥发车":"确认发车");
        }
    }
}

