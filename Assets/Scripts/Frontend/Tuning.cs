using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] Parts={"动力","轮胎","悬挂","传动","空力","轮圈","车漆","涂装","精调","车身","推荐"};
        static readonly string[] Phases={"原装","一级","二级","三级"};
        static readonly string[] Wings={"原装","街道尾翼","碳纤维 GT 尾翼"};
        static readonly string[] Lips={"原装","街道前唇","赛道前铲"};
        static readonly string[] Skirts={"原装","贴合侧裙","赛道侧翼"};
        static readonly string[] Valances={"原装","后唇包角","底部扩散器"};
        static readonly string[] Roofs={"湿地自动闭合","硬顶闭合","敞篷"};
        static readonly string[] Deployment={"智能释放","限制占比"};
        static readonly string[] SteeringRacks={"原装  34°","快转  44°","大转角  52°"};
        static readonly string[] LockPlates={"原装","1.5 Way","2 Way"};
        static readonly string[] Centres={"动态分配","固定比例"};
        static readonly string[] PaintFinishes={"亮光","金属","哑光","双色珠光","电镀"};
        static readonly string[] RimFinishes={"自动","金属","缎光","哑光","抛光"};
        static readonly string[] TeamWraps={"原车涂装","69   Verstappen.com Racing"};
        static readonly string[] Graphics={"纯色","双中线","肩线","偏心条纹","斜切竞速","三重折线","复古耐力"};
        static readonly string[] Wheels=Array.ConvertAll(WheelDesign.All,w=>w.name);
        static readonly string[] Presets={"原厂","抓地","极速","湿地"};
        static readonly string[] Colours={"亮红","赛道红","冰白","海湾蓝","日光黄","冠军白","玄黑","钛银","松绿","青瓷","紫罗兰","午夜蓝",
            "熔橙","湖蓝","深海","雾灰","荧光绿","酒红","钢蓝","樱花粉","沙金","墨绿","矢车菊","珊瑚橙"};
        static readonly string[] Rims={"石墨黑","铂银","深钛","香槟金","瓷白","古铜","赛道红","烟紫"};
        static readonly string[] Hardware={"Ecu","Induction","Exhaust","Turbo","Flywheel","Seat","Discs","Intercooler"};
        static readonly string[] Mechanisms={"发动机电脑","进气系统","排气系统","涡轮增压","轻量飞轮","车身减重","制动套件","制动冷却"};
        static readonly string[] ElectricParts={"电控标定","动能回收","逆变器","电机升级","轻量转子","车身减重","制动套件","制动冷却"};
        static readonly string[] ElectricNotes={
            "调整电机功率曲线、最高转速与车速限制。",
            "提高充放电功率，增加后轴制动能量回收上限。",
            "减少电能转换损耗，提高输出功率，增加少量质量。",
            "换装更高功率的电驱动单元，提高扭矩和极速上限。",
            "缩短电机达到目标扭矩的时间，减轻重量。"};
        static readonly string[] Engineering={
            "调整喷油和点火标定，同时提高转速上限。",
            "更换进气管路与滤芯，增加发动机的进气量。",
            "降低排气阻力，减轻排气管和消音器的重量。",
            "增加高转功率。低转时会有更明显的涡轮迟滞。",
            "降低旋转惯量，让发动机升降转和换挡更快。",
            "换用轻量部件，减轻质量并降低整车重心。",
            "增大制动力矩。湿地仍需控制轮胎滑移。",
            "加快制动散热，代价是额外的重量和风阻。"};
        static readonly string[] Grades={"原装","街道","运动","竞赛"};
        static readonly string[] TabHead={"POWERTRAIN","TYRES","SUSPENSION","GEARING","AERODYNAMICS","WHEELS","BODY COLOUR","LIVERY","ENGINEERING","BODYWORK","CLUB BUILDS"};
        int previewCopy,workSlot=-1,motorItem;
        WorkshopSession bench;
        Page workFrom;
        Setup lastPreview,suggestion;
        Spec beforePart;
        bool compareSetup,partZoom;
        float workClock,moveClock,valuesTime,hardwareClock,workDirection=1;
        float dispHP,dispMass,dispIndex;
        const float Bed=71,SpaceWork=602;
        static int UpgradeLevel(Setup t,int id)=>id switch{
            0=>t.ecu,1=>t.intake,2=>t.exhaust,3=>t.turbo,4=>t.flywheel,5=>t.weight,6=>t.brakes,_=>t.cooling};
        static void Install(Setup t,int id,int value){
            switch(id){
                case 0:t.ecu=value;break;case 1:t.intake=value;break;case 2:t.exhaust=value;break;
                case 3:t.turbo=value;break;case 4:t.flywheel=value;break;case 5:t.weight=value;break;
                case 6:t.brakes=value;break;case 7:t.cooling=value;break;
            }
        }
        void ChangePart(int id){
            int was=partTab;desk=Desk.None;inkDraft=null;paintReturning=false;flatSheet=false;
            partTab=Roll(id,0,Parts.Length);
            workDirection=partTab==Roll(was,-1,Parts.Length)?-1:1;
            workClock=hardwareClock=interfaceClock;lastPreview=suggestion=null;
            partZoom=partTab==5||partTab==1||partTab==4;
            FramePart();
        }
        void FramePart(){
            rotate=false;
            float d=Current.BumperBias;
            bool wheel=partZoom&&(partTab==5||partTab==1||partTab==2);
            bool wing=partZoom&&partTab==4;
            director.feature=wheel?new Vector3(.457f,Current.radiusF-.579f,Current.wheelbase*.5f-d-.087f):
                wing?new Vector3(0,.133f,-Current.length*.356f):
                partZoom?new Vector3(.122f,.119f,Current.length*.223f):Vector3.zero;
            director.azimuth=wheel?(partTab==1?56f:72.2f):wing?153.2f:partTab switch{2=>80,4=>134,5=>58,7=>77.5f,9=>68.6f,10=>49,3=>139,_=>41.5f};
            director.elevation=wheel?6.7f:wing?14.7f:partTab==7?8.3f:partTab==2||partTab==9?4.8f:10.24f;
            director.radius=wheel?(partTab==1?2.95f:3.417f):wing?4.84f:partZoom?4.958f:partTab==7?8.16f:7.669f;
            moveClock=interfaceClock;
        }
        void ShowWork(Setup view){
            if(view==null||WorkshopSession.Same(spec.setup,view))return;
            ShowPreview(view);valuesTime=interfaceClock;
        }
        void DisplayWorkingCar(){
            if(bench==null)return;
            if(workSlot!=bench.active||beforePart==null||!WorkshopSession.Same(beforePart.setup,bench.Original)){
                workSlot=bench.active;
                beforePart=new Spec(bench.Original);lastPreview=null;
                dispHP=beforePart.hp;dispMass=beforePart.mass;dispIndex=beforePart.PP;
            }
            compareSetup=controls.rank;
            ShowWork(compareSetup?(Mixing?bench.Edit:bench.Original):lastPreview??inkDraft??bench.Edit);
            float a=1-Mathf.Exp(-uiDt*21);
            dispHP=Mathf.Lerp(dispHP,spec.hp,a);
            dispMass=Mathf.Lerp(dispMass,spec.mass,a);
            dispIndex=Mathf.Lerp(dispIndex,spec.PP,a);
        }
        void LeaveWorkshop(){
            if(bench==null||!bench.Dirty){CloseWorkshop();return;}
            RequestConfirmation("保存改装方案？",
                bench.Price>0?TyreInvoice():"试装的零件和调校尚未保存。放弃更改会恢复上次保存的方案。",
                "保存并离开",()=>{if(StoreWork())CloseWorkshop();},CloseWorkshop);
        }
        void CloseWorkshop(){
            director.feature=Vector3.zero;
            if(workFrom==Page.Garage)RotateStand();
            if(workFrom==Page.Cup){cupBuild=null;cupStamp=interfaceClock;}
            Change(workFrom);
        }
        string TyreInvoice()=>"新轮胎共 "+bench.Price.ToString("N0")+" Cr.，余额 "+pilot.credits.ToString("N0")+" Cr.。购买后此车可重复使用。";
        void OfferWork(){
            if(bench.Price==0){StoreWork();return;}
            if(bench.Price>pilot.credits){Notice("余额不足，还差 "+(bench.Price-pilot.credits).ToString("N0")+" Cr.");return;}
            RequestConfirmation("购买轮胎并保存？",TyreInvoice(),"购买并保存",()=>{
                Change(Page.Parts);StoreWork();
            });
        }
        bool StoreWork(){
            if(bench.Price>pilot.credits){
                if(page==Page.Confirm)Change(Page.Parts);
                Notice("余额不足，还差 "+(bench.Price-pilot.credits).ToString("N0")+" Cr.");
                return false;
            }
            if(!bench.Store()){
                if(page==Page.Confirm)Change(Page.Parts);
                Notice("保存失败，车库中的原方案已保留",4);
                return false;
            }
            QueueGaragePortrait(pilot.Parked,bench.active);
            lastPreview=null;workSlot=-1;valuesTime=interfaceClock;
            if(workFrom==Page.Cup&&pilot.tour.Active){
                pilot.tour.slot=bench.active;Save();
            }
            sound.Cue(ClubCue.Save);Notice("方案 "+Slots[bench.active]+" 已保存至车库",1.94f);
            return true;
        }
        void LeavePanel(){
            Box(-edgeX-130,-edgeY-130,2180+edgeX*2,1340+edgeY*2,Shade(.644f));
            StudioPane(480,364,960,352,34,0,.926f);
            Type(question,545,402,830,62,FitLabel(question,35,830,Face.Medium),frost,Face.Medium);
            Type(details,546,479,834,55,FitLabel(details,22,834,Face.CN),mistGrey);
            Box(546,568,829*Reveal(.017f,.329f),1,Snow(.209f));
            if(Button(545,606,243,61,"继续改装",false,true,21)){Back();return;}
            if(Button(809,606,254,61,"放弃更改",false,true,21)){discard();return;}
            if(Button(1086,606,290,61,yesText,true,true,21))agreement();
        }
        void WorkshopSlots(){
            Word("调校方案",Bed,122,20,cloud);
            for(int i=0;i<3;i++){
                float x=190+i*55;
                bool ok=Hit(new Rect(x,109,48,48),out bool focus);
                float z=Held(i==bench.active),f=Hover(focus,ok);
                Panel(x,110,47,44,20,Snow(.079f+z*.886f+f*.134f));
                Title(Slots[i],x,109,46,44,20,Color.Lerp(frost,ink,z),Align.C);
                if(ok){bench.Switch(i);lastPreview=null;workClock=interfaceClock;workSlot=-1;SelectMark(bench.Edit,0);desk=Desk.None;flatSheet=false;}
            }
            if(Button(386,110,143,44,"复制到 "+Slots[(bench.active+1)%3],false,true,18)){
                previewCopy=(bench.active+1)%3;
                RequestConfirmation("复制调校方案","复制到方案 "+Slots[previewCopy]+" 并切换，保存后将覆盖目标方案。","复制方案",()=>{
                    bench.Duplicate(previewCopy);workSlot=-1;lastPreview=null;Change(Page.Parts);
                });
            }
            if(Button(543,110,129,44,"恢复原装",false,true,18)){
                RequestConfirmation("恢复原装","方案 "+Slots[bench.active]+" 将恢复出厂配置。保存前可以撤销。","恢复原装",()=>{
                    bench.Reset();lastPreview=null;Change(Page.Parts);
                });
            }
            Panel(54,166,636,58,29,Shade(.562f));
            for(int j=0;j<Parts.Length;j++){
                float stride=633f/Parts.Length;
                if(Tab(55+j*stride,166,stride,58,Parts[j],j==partTab,19))ChangePart(j);
            }
        }
        void CardIcon(string part,float x,float y,float size,float alpha=1){
            Image(pool,x-size*.55f,y+.237f*size,size*1.1f,size*.367f,Shade(.956f*alpha));
            Stamp("Part"+part,x,y,size,Snow(alpha),artwork:true);
        }
        bool PartTile(int j,string title,string part,float x,float y,float w,float h,bool chosen,out bool hot,int level=-1,string detail=null){
            bool ok=Hit(new Rect(x,y,w,h),out hot);
            float u=Hover(hot,ok),k=Held(chosen);
            float roll=EaseOut((interfaceClock-workClock-.024f*(j%5))/.269f);
            float keep=opacity;opacity*=roll;y+=13*(1-roll);
            float cy=y+h*.391f, size=h*.687f+u*7+k*5;
            float lift=(u+k)*1.51f;
            y-=lift;
            Panel(x+4,y+3,w-8,h-8,18,A(Color.Lerp(enamel,VFX.Hex(0x384d63),.68f*k+.31f*u),.69f+.265f*k));
            Rounded(fadeDown,x+4,y+3,w-8,h-8,18,Snow(.052f+.039f*u));
            Rim(x+4,y+3,w-8,h-8,18,Color.Lerp(Snow(.139f+.55f*u),A(honey,.842f),k),1.2f+.7f*k);
            CardIcon(part,x+w*.5f,cy-u*3,size,1f);
            if(level>=0){
                if(chosen)Stamp("Tick",x+21,y+19,17,honey);
                for(int t=1;t<=3;t++)Box(x+w-22,y+14+(t-1)*6,10,3.2f,level>=4-t?honey:Snow(.228f));
            }else if(k>.02f)Stamp("Tick",x+w-21,y+19,17,A(honey,k));
            Type(title,x+3,y+h-39,w-6,31,FitLabel(title,18,w-16,Face.CN),hot||chosen?porcelain:mistGrey,Face.CN,Align.C);
            if(detail!=null)Letter(detail,x+11,y+7,w-24,21,12.7f,mistGrey);
            opacity=keep;
            return ok;
        }
        void SectionTitle(string cn,string sub,float y){
            DisplayCN(cn,Bed,y,366,39,20.5f,frost);
            if(sub!=null)Timing(sub,Bed+242,y,360,39,15.5f,cloud,Align.R);
        }
        int Choices(float x,float y,float w,float h,string[] captions,int active,out int over){
            over=-1;int take=-1;float step=w/captions.Length;
            for(int i=0;i<captions.Length;i++){
                float left=x+i*step;
                bool press=Hit(new Rect(left,y,step,h),out bool focus);
                float u=Hover(focus,press),z=Held(active==i);
                Panel(left+3,y,step-6,h,16,Color.Lerp(Color.Lerp(smoke,VFX.Hex(0x425160),u),porcelain,z));
                var col=Color.Lerp(porcelain,nightInk,z);
                Type(captions[i],left,y-.5f,step,h,FitLabel(captions[i],20,step-26,Face.CN),col,Face.CN,Align.C);
                Rim(left+3,y,step-6,h,16,Snow(.041f+.51f*u));
                if(focus)over=i;
                if(press)take=i;
            }
            return take;
        }
        void PowerPanel(Setup edit){
            var labels=Current.Electric?ElectricParts:Mechanisms;
            bool jump=false;
            for(int i=0;i<Hardware.Length;i++){
                int level=UpgradeLevel(edit,i);
                // Moving across row two on the way to the grade selector
                // must never change the component selected in row one.
                if(PartTile(i,labels[i],Hardware[i],Bed-4+(i%4)*152.5f,244+(i/4)*135,152.5f,133,i==motorItem,out _,level)){
                    if(motorItem!=i){motorItem=i;hardwareClock=interfaceClock;}
                    jump=keyboard;
                }
            }
            float entrance=EaseOut((interfaceClock-hardwareClock)/.224f);
            int selectedLevel=UpgradeLevel(edit,motorItem);
            float keep=opacity;opacity*=entrance;
            Letter("0"+(motorItem+1)+"   /   08",Bed+5,527+12*(1-entrance),110,33,15,honey);
            Type("已选中    ·    选择下方等级试装",Bed+110,527,355,32,17,cloud);
            Type(labels[motorItem],Bed+5,560,389,39,26,porcelain,Face.Medium);
            Word(Current.eCVT&&motorItem==4?"降低旋转惯量，加快发动机对油门变化的响应。":
                Current.Electric&&motorItem<ElectricNotes.Length?ElectricNotes[motorItem]:Engineering[motorItem],Bed+5,608,18.5f,mistGrey);
            CardIcon(Hardware[motorItem],600-21*(1-entrance),576,116);
            opacity=keep;
            if(jump)selected=elements.Count+selectedLevel;
            int applied=Choices(Bed-3,666,SpaceWork+6,53,Grades,selectedLevel,out int over);
            if(applied>=0)Install(edit,motorItem,applied);
            else if(over>=0&&over!=selectedLevel){suggestion=edit.Copy();Install(suggestion,motorItem,over);}
            int phase=applied>=0?applied:over>=0?over:selectedLevel;
            var test=suggestion??edit;
            var result=new Spec(test);
            string note=motorItem switch{
                0=>"转速上限    "+result.limit.ToString("F0")+" rpm",
                1 when Current.Electric=>"回收上限    "+(46+5.8f*phase).ToString("F1")+" kW",
                2 when Current.Electric=>"电驱效率    "+(90.2f+1.1f*phase).ToString("F1")+" %",
                4 when Current.Electric=>"扭矩响应    "+(1000/(4.25f+1.4f*phase)).ToString("F0")+" ms",
                4 when Current.eCVT=>"发动机升转速率    "+(5160+430*phase)+" rpm/s",
                4=>"换挡时间    "+(result.shiftTime*1000).ToString("F0")+" ms",
                5=>"重心高度    "+(result.cg*1000).ToString("F0")+" mm",
                6=>"制动力矩    "+result.braking.ToString("F0")+" N·m",
                7=>"制动冷却    "+Grades[phase],
                _=>"功率质量比    "+(1000*result.hp/result.mass).ToString("F0")+" PS / t"};
            Word(note,Bed+4,755,19,pearl);
            Word((phase!=selectedLevel?"预览  ":"等级  ")+phase+" / 3",441,755,18,phase!=selectedLevel?honey:cloud,228,Align.R);
        }

        bool Dial(ref int target,string label,float y,int lo,int hi,string units="",string text=null,bool enabled=true,float h=53){
            return Range(Bed-9,y,SpaceWork+17,h,label,ref target,lo,hi,units,1,text,enabled);
        }
        // The fitted family is the navigation state. Hovering an alternative
        // updates both its PP and the graph without committing the setup.
        void Footprint(Setup edit){
            SectionTitle("轮胎配方","COMPOUNDS",239);
            int group=Compound.All[edit.tyre].DisplayRow;
            int tab=Choices(Bed-4,288,SpaceWork+8,45,Compound.Families,group,out int over);
            if(tab>=0&&tab!=group){
                int preferred=group<3?Array.IndexOf(Compound.Order,edit.tyre)%3:1;
                edit.tyre=Compound.Order[tab*3+(tab==3?0:preferred)];
                group=tab;hardwareClock=interfaceClock;
            }
            const int count=3;
            float stride=(SpaceWork+8)/count;
            for(int j=0;j<count;j++){
                int i=Compound.Order[3*group+j];
                var rubber=Compound.All[i];
                float x=Bed-4+j*stride;
                bool take=PartTile(j,rubber.name,"Tyre"+rubber.icon,x,345,stride,123,
                    edit.tyre==i,out bool preview,-1,rubber.code+(pilot.HasTyre(pilot.Parked,i)?"":"   "+Pilot.RubberPrice(i).ToString("N0")+" Cr."));
                if(take)edit.tyre=i;
                else if(preview&&i!=edit.tyre){suggestion=edit.Copy();suggestion.tyre=i;}
                float k=EaseOut((interfaceClock-workClock-.033f*j)/.38f);
                var tint=group==3?(j==0?mint:j==1?ice:honey):j==2?ruby:j==1?honey:porcelain;
                Box(x+12,379,20*k,2.7f,A(tint,k));
            }
            var part=suggestion??edit;
            var style=Compound.All[part.tyre];
            var fitted=spec;
            float y=475;
            void Bar(string caption,float value,float max,string display=null){
                float factor=EaseOut((interfaceClock-workClock-.122f)/.42f);
                Type(caption,Bed,y,151,33,18,cloud);
                Box(Bed+144,y+15,302,2.6f,Snow(.174f));
                Box(Bed+144,y+15,302*Mathf.Clamp01(value/max)*factor,2.6f,porcelain);
                Letter(display??value.ToString("0.00"),Bed+448,y,151,33,17,porcelain,Align.R);
                y+=34;
            }
            Bar("干地抓地力",fitted.Friction((Tyre)part.tyre,0),1.65f);
            Bar("湿地抓地力",fitted.Friction((Tyre)part.tyre,1),1.65f);
            Bar("磨损系数",style.wear,1.8f);
            Bar("工作胎温",style.ideal,121,$"{style.Low:0} – {style.High:0} °C");
            y+=5;
            Dial(ref edit.pressureF,"前轮冷胎压",y,160,285," kPa");
            Dial(ref edit.pressureR,"后轮冷胎压",y+55,160,285," kPa");
            Dial(ref edit.bias,"前轮制动力分配",y+110,48,78,"%");
        }
        void ThermalPlot(Spec candidate,Spec previous){
            var c=Compound.All[candidate.setup.tyre];
            const float x=785,y=842,w=400,h=79;
            float peak=MaxGrip(candidate),baseGrip=MaxGrip(previous);
            float ceiling=1.11f*Mathf.Max(peak,baseGrip);
            float MaxGrip(Spec s)=>s.Friction((Tyre)s.setup.tyre,0);
            Type("胎温与干地抓地力",x,799,213,32,17.5f,mistGrey);
            Letter(c.code+"    "+c.ideal.ToString("F0")+" °C",x+193,798,205,32,18,honey,Align.R);
            Box(x,y+h,w,1,Snow(.34f));
            Box(x+c.Low*w/160,y,(c.High-c.Low)*w/160,h,A(honey,.103f));
            for(int k=0;k<=4;k++){
                float xx=x+w*k*.25f;
                Box(xx,y,1,h,Snow(.124f));
                Letter((40*k).ToString()+"°",xx-34,y+h+5,68,24,14,cloud,Align.C);
            }
            void LineFor(Compound tyre,float rated,Color tint,float width){
                float Y(int t)=>y+h-h*Mathf.Clamp01((rated*tyre.Thermal(t)/ceiling-.49f)*1.94f);
                for(int t=4;t<=160;t+=4)
                    Line(x+w*(t-4)/160,Y(t-4),x+w*t/160,Y(t),width,tint);
            }
            if(candidate.setup.tyre!=previous.setup.tyre)LineFor(Compound.All[previous.setup.tyre],baseGrip,Snow(.396f),1.15f);
            LineFor(c,peak,ice,2.2f);
            Dot(x+c.ideal*w/160,y+h-h*Mathf.Clamp01((peak/ceiling-.49f)*1.94f),4.5f,honey);
        }
        void Suspension(Setup edit){
            SectionTitle("车高与定位","SUSPENSION GEOMETRY",239);
            float y=286;
            Dial(ref edit.ride,"车身高度",y,edit.MinRide,edit.MaxRide," mm");y+=55;
            Dial(ref edit.springF,"前弹簧刚度",y,60,165,"%");y+=55;
            Dial(ref edit.springR,"后弹簧刚度",y,60,165,"%");y+=55;
            Dial(ref edit.damping,"减震阻尼",y,60,165,"%");y+=55;
            Dial(ref edit.arb,"前防倾分配",y,10,90,"%");y+=55;
            Dial(ref edit.camberF,"前外倾角",y,0,edit.MaxCamber,"",(-edit.camberF*.1f).ToString("0.0")+"°");y+=55;
            Dial(ref edit.camberR,"后外倾角",y,0,edit.MaxCamber,"",(-edit.camberR*.1f).ToString("0.0")+"°");y+=55;
            Dial(ref edit.toeF,"前束角",y,-30,30,"",(edit.toeF*.01f).ToString("+0.00;-0.00;0.00")+"°");y+=55;
            Dial(ref edit.toeR,"后束角",y,-30,30,"",(edit.toeR*.01f).ToString("+0.00;-0.00;0.00")+"°");
        }
        void GearPanel(Setup t){
            bool four=Current.drive==Drive.AWD;
            float y=246,h=Mathf.Min(58,537f/(Current.Gears+(four?4:t.CanAngleKit?5:2)));
            Dial(ref t.finalDrive,"终传比",y,74,132,"",(t.finalDrive*Current.gearbox*.01f).ToString("0.000"),true,h);y+=h;
            for(int j=1;j<=Current.Gears;j++){
                int value=t.Gear(j);float mult=Current.ratios[j-1];
                int min=80,max=120;
                if(j<Current.Gears)min=Mathf.Max(min,Mathf.CeilToInt(Current.ratios[j]*t.Gear(j+1)/(.942f*mult)));
                if(j>1)max=Mathf.Min(max,Mathf.FloorToInt(Current.ratios[j-2]*t.Gear(j-1)*.942f/mult));
                if(Dial(ref value,Current.eCVT?"驱动电机减速比":Current.Electric?"单速减速齿比":j+" 挡齿比",y,min,max,"",(mult*value*.01f).ToString("0.000"),true,h))t.SetGear(j,value);
                y+=h;
            }
            Dial(ref t.lsd,"限滑差速器",y,0,100,"%",null,true,h);y+=h;
            if(Current.Electric){
                Dial(ref t.response,"松电门回收力度",y,0,100,"%",null,true,h);
                Word("电池接近满电时会减小回收力度，制动踏板仍可正常制动。",Bed+2,y+h+25,17.5f,mistGrey);
            }
            if(Current.eCVT){
                Dial(ref t.response,"松油回收力度",y,0,100,"%",null,true,h);
                Word("发动机转速随负荷连续调节。电量接近上限时，回收会减弱。",Bed+2,y+h+25,17.5f,mistGrey);
            }
            if(t.CanAngleKit){
                Select(Bed-9,y,SpaceWork+17,h,"差速器离合片",ref t.clutchLsd,LockPlates);y+=h;
                Select(Bed-9,y,SpaceWork+17,h,"转向套件",ref t.rack,SteeringRacks);y+=h;
                Toggle(Bed-9,y,SpaceWork+17,h,"独立漂移驾驶辅助",ref t.driftControls);
            }
            if(four){
                Select(Bed-9,y,SpaceWork+17,h,Current.ElectricFront?"混动前轴":"四驱控制",ref t.centre,Current.ElectricFront?Deployment:Centres);y+=h;
                if(t.centre==0)Dial(ref t.response,"前轴介入强度",y,0,100,"%",null,true,h);
                else Dial(ref t.driveSplit,Current.ElectricFront?"电驱扭矩占比上限":"前轴扭矩分配",y,5,75,"%",null,true,h);
            }
        }
        void AeroPanel(Setup edit){
            SectionTitle("空气动力套件","AERO PACKAGE",238);
            const float step=53;
            Select(Bed-8,286,SpaceWork+15,step,"前铲",ref edit.splitter,Lips);
            Select(Bed-8,339,SpaceWork+15,step,"侧裙",ref edit.skirts,Skirts);
            Select(Bed-8,392,SpaceWork+15,step,"后裙",ref edit.diffuser,Valances);
            Select(Bed-8,445,SpaceWork+15,step,"尾翼",ref edit.wing,Wings);
            Dial(ref edit.downforce,"尾翼下压力",498,0,100,"%",null,edit.wing!=0,step);
            if(edit.car==3)Select(Bed-8,551,SpaceWork+15,step,"折叠硬顶",ref edit.roof,Roofs);
            Word("时速 200 km/h 时的估算值",Bed+2,609,18,cloud);
            const float dynamicPressure=.5f*1.2f*55.56f*55.56f;
            GalleryDatum(Bed+2,643,"下压力",(dynamicPressure*spec.clA).ToString("F0"),"N",1);
            GalleryDatum(Bed+205,643,"风阻",(dynamicPressure*spec.cdA).ToString("F0"),"N",1);
            float balance=spec.clA>0?Mathf.Clamp01((spec.aeroZ+spec.rear)/Current.wheelbase):0;
            GalleryDatum(Bed+410,643,"前轴下压力占比",spec.clA>0?(100*balance).ToString("F1"):"—","%",1);
            Word("前铲增加前轴负荷。侧裙和扩散器能改善车底气流，过低则会失效。",Bed+2,751,17,pearl);
        }
        void FinishingPanel(Setup t,float y,int part,bool enabled=true){
            int n=part==0?8:24;
            int active=part==0?t.rimPaint:part==1?t.paint:t.accent;
            bool custom=(part==0?t.alloy:part==1?t.enamel:t.pearl)!=0;
            string title=part==0?"轮圈颜色":part==1?"车身颜色":"辅助色";
            string code=part==0?Rims[active]:Colours[active];
            if(custom){code="#"+Finishes.RGB(t,part==0?2:part-1).ToString("X6");active=-1;}
            float step=SpaceWork/8;
            Word(title,Bed+3,y,20,frost);
            Word(enabled?code:"原装材质",Bed+235,y,19,mistGrey,353,Align.R);
            float keep=opacity;
            for(int j=0;j<n;j++){
                float x=Bed+(j%8+.5f)*step,cy=y+76+(j/8)*69;
                bool press=Hit(new Rect(x-32,cy-32,64,64),out bool focus,false,enabled);
                float k=enabled?Hover(focus,press):0,z=enabled?Held(j==active):0;
                float show=EaseOut((interfaceClock-workClock-.099f-.014f*(j%8)-.039f*(j/8))/.241f);
                opacity=keep*show*(enabled?1:.27f);
                Swatch(j,x,cy+19*(1-show),21.65f,k,z,part==0?Finishes.Rim(j):Finishes.Get(j));
                if(press||focus&&j!=active){
                    var to=press?t:(suggestion=t.Copy());
                    if(part==0){to.rimPaint=j;to.alloy=0;}
                    else if(part==1){to.paint=j;to.enamel=0;to.flake=0;}
                    else{to.accent=j;to.pearl=0;}
                }
            }
            opacity=keep;
        }
        void ChooseWheelFinish(Setup edit,float y){
            int pick=Choices(Bed-3,y,SpaceWork+6,43,RimFinishes,edit.rimFinish,out int over);
            if(pick>=0)edit.rimFinish=pick;
            else if(over>=0&&over!=edit.rimFinish){
                suggestion=edit.Copy();suggestion.rimFinish=over;
            }
        }
        void WheelsPanel(Setup edit){
            SectionTitle("轮圈样式","WHEEL DESIGN",235);
            for(int i=0;i<Wheels.Length;i++){
                bool take=PartTile(i,Wheels[i],"Rim"+i,Bed-4+122*(i%5),276+96*(i/5),122,96,edit.rims==i,out bool preview);
                if(take)edit.rims=i;
                else if(preview&&i!=edit.rims){suggestion=edit.Copy();suggestion.rims=i;}
            }
            Word("表面工艺",Bed+3,570,19,frost);
            ChooseWheelFinish(edit,607);
            FinishingPanel(edit,657,0);
            var a=suggestion??edit;
            string tyre=$"胎宽   {Mathf.RoundToInt(Current.widthF*1000)+a.sectionF} / {Mathf.RoundToInt(Current.widthR*1000)+a.sectionR} mm";
            Word(tyre,Bed+3,767,18,cloud);
            Word("单轮簧下质量   "+a.Wheel.kg.ToString("+0.00;-0.00;±0.00")+" kg",Bed+222,767,18,a.Wheel.kg<0?frost:mistGrey,366,Align.R);
        }
        void PaintPanel(Setup edit){
            SectionTitle("漆面工艺","PAINT FINISH",244);
            for(int i=0;i<PaintFinishes.Length;i++){
                bool take=PartTile(i,PaintFinishes[i],"Coat"+i,Bed-4+122*i,297,122,142,edit.finish==i,out bool preview);
                if(take)edit.finish=i;
                else if(preview&&i!=edit.finish){suggestion=edit.Copy();suggestion.finish=i;}
            }
            FinishingPanel(edit,471,1);
            Word(edit.finish==3?"双色珠光的第二种颜色可在涂装页设置。":"拖动车身可观察漆面随视角变化的反光。",Bed+2,751,18,cloud);
        }
        void StripesPanel(Setup edit){
            SectionTitle("车身图案","LIVERY DESIGN",245);
            for(int i=0;i<Graphics.Length;i++){
                float x=Bed+i*(SpaceWork/7f),w=SpaceWork/7f;
                bool pick=Hit(new Rect(x,303,w,94),out bool on);
                float k=Held(i==edit.stripes),f=Hover(on,pick);
                Panel(x+2,306,w-4,84,16,Color.Lerp(smoke,smokeBlue,.679f));
                if(k+f>0)Rounded(fadeUp,x+2,306,w-4,84,16,Snow(.074f*f+.079f*k));
                Photo(Motif("Stripes"+i),x+w*.5f-35,312-f*3,70,70,Snow(.846f+.154f*f),13);
                Rim(x+2,306,w-4,84,16,Snow(.139f+.83f*k),1.6f);
                if(pick)edit.stripes=i;
                else if(on&&edit.stripes!=i){suggestion=edit.Copy();suggestion.stripes=i;}
            }
            Word(Graphics[(suggestion??edit).stripes],Bed+2,402,18,pearl);
            Dial(ref edit.number,"赛车号码",431,0,99,"",edit.number.ToString("D2"),edit.stripes>=4,52);
            FinishingPanel(edit,501,2);
            if(edit.SupportsTeam69){
                int pick=Choices(Bed-3,750,SpaceWork+6,44,TeamWraps,edit.Team69?1:0,out int over);
                if(pick>=0)edit.SelectTeamWrap(pick==1);
                else if(over>=0&&edit.Team69!=(over==1)){
                    suggestion=edit.Copy();suggestion.SelectTeamWrap(over==1);
                }
            }else Word("斜切竞速、三重折线和复古耐力包含车门号码。",Bed+2,762,18,cloud);
        }

        void Plot(bool transmission,float x,float y,float w,float h){
            float progress=EaseOut((interfaceClock-workClock-.067f)/.514f);
            var prior=beforePart??spec;
            for(int k=0;k<4;k++)Box(x,y+h*k/3,w,1,Snow(.153f));
            if(transmission&&Current.eCVT){
                float top=PowerSplit.Top(spec),span=Mathf.Max(top,PowerSplit.Top(prior));
                void DrawSplit(Spec s,bool saved){
                    float end=PowerSplit.Top(s)/span;
                    float lastY=0,lastX=0;
                    for(int i=0;i<=32;i++){
                        float u=Mathf.Min(progress,end)*i/32f;
                        float rpm=PowerSplit.EngineTarget(s,u*span/s.model.radiusF,1,true);
                        float py=y+h*(1-rpm/Mathf.Max(prior.limit,spec.limit));
                        if(i>0)Line(lastX,lastY,x+w*u,py,saved?1.86f:2.32f,saved?Snow(.312f):frost);
                        lastX=x+w*u;lastY=py;
                    }
                }
                DrawSplit(prior,true);DrawSplit(spec,false);
                Word("全油门目标转速",x,y+h+8,15,slate);
                Letter((top*3.6f).ToString("F0")+" km/h    ·    e-CVT",x,y+h+8,w,22,15,pearl,Align.R);
            }else if(transmission){
                float top=spec.SpeedInGear(Current.Gears,spec.limit)*3.6f;
                float vmax=Mathf.Max(top,prior.SpeedInGear(Current.Gears,prior.limit)*3.6f);
                void DrawBox(Spec s,bool saved){
                    float start=0;
                    for(int i=1;i<=Current.Gears;i++){
                        float end=s.SpeedInGear(i,s.limit)*3.6f/vmax;
                        float stop=Mathf.Min(end,progress);
                        float from=y+h*(1-start/end);
                        if(stop>start)Line(x+w*start,from,x+w*stop,y+h*(1-stop/end),saved?1.86f:2.32f,saved?Snow(.312f):frost);
                        if(!saved&&end<=progress)Letter(i.ToString(),x+w*end-14,y-25,30,20,13,cloud,Align.C);
                        start=end;
                    }
                }
                DrawBox(prior,true);DrawBox(spec,false);
                Letter("0",x,y+h+8,50,22,14,slate);
                Letter(top.ToString("F0")+" km/h    @    "+spec.limit.ToString("F0")+" rpm",x,y+h+8,w,22,15,pearl,Align.R);
            }else{
                float maxRev=Mathf.Max(prior.limit,spec.limit),power=Mathf.Max(prior.hp,spec.hp);
                float peak=0,savedPeak=0;
                float minRev=Current.Electric?0:850;
                for(int j=0;j<=41;j++){
                    peak=Mathf.Max(peak,spec.Torque(Mathf.Lerp(minRev,spec.limit,j/41f)));
                    savedPeak=Mathf.Max(savedPeak,prior.Torque(Mathf.Lerp(minRev,prior.limit,j/41f)));
                }
                float maxNm=Mathf.Max(peak,savedPeak);
                void Curve(Spec s,bool saved){
                    float px=x,py=y+h,ty=y+h;
                    for(int j=0;j<=41;j++){
                        float rpm=Mathf.Lerp(minRev,s.limit,j/41f);
                        float torque=s.Torque(rpm);
                        float bhp=torque*rpm/(SMath.Rpm*735.5f);
                        float ly=y+h*(1-torque/maxNm*.918f);
                        float hy=y+h*(1-bhp/power*.918f);
                        float f=x+w*(rpm-minRev)/(maxRev-minRev);
                        if(f>x+w*progress)break;
                        if(j>0){
                            Line(px,ty,f,ly,saved?1.17f:2.12f,saved?Snow(.212f):honey);
                            Line(px,py,f,hy,saved?1.17f:2.3f,saved?Snow(.262f):ice);
                        }
                        py=hy;ty=ly;px=f;
                    }
                }
                if(Mathf.Abs(prior.hp-spec.hp)>.1f)Curve(prior,true);
                Curve(spec,false);
                Box(x,y-16,18,2,ice);Letter("PS",x+25,y-27,68,22,14.5f,ice);
                Box(x+80,y-16,18,2,honey);Letter("N·m",x+105,y-27,75,22,14.5f,honey);
                Letter(peak.ToString("F0")+" N·m",x,y+h+6,w,22,15,honey);
                Letter(spec.limit.ToString("F0")+" rpm",x,y+h+6,w,22,15,cloud,Align.R);
            }
        }
        void PartMetric(float x,string label,float original,float target,float shown,string units,bool light=false){
            bool points=units=="PP";
            float diff=points?Mathf.Round((target-original)*100)*.01f:Mathf.Round(target)-Mathf.Round(original);
            float t=EaseOut((interfaceClock-valuesTime)/.188f);
            string format=points?"F2":"F0";
            string value=shown.ToString(format);
            int size=points?35:42;
            Type(label,x,816,185,32,18,mistGrey);
            Letter(value,x-1,844,170,63,size,frost);
            Letter(units,x+Measure(value,size)+8,865,56,39,16,cloud);
            Color c=(diff>0)^light?mint:ruby;
            if(Mathf.Abs(diff)>.004f){
                Letter(diff.ToString(points?"+0.00;-0.00":"+0;-0"),x,906+6*(1-t),101,35,18,A(c,t));
                Letter(original.ToString(format),x+(points?90:67),907,100,35,16,cloud);
            }else Box(x,924,20,1.1f,Snow(.421f));
        }
        void PartReadout(){
            var prior=beforePart??spec;
            float k=EaseOut((interfaceClock-workClock)/.36f);
            float off=(1-k)*26;
            var m=GUI.matrix;Push(0,off);
            StudioPane(742,775,1154,201,32,1,.882f);
            Box(1235,814,1,119,Snow(.15f));
            if(Mixing){
                var item=spec.setup;
                int rgb=PaintCode(item);
                string zone=inkZone==6?"贴花 "+(markIndex+1):TintZone[inkZone];
                if(inkZone==2)zone+="   /   "+RimFinishes[item.rimFinish];
                else if(inkZone==0)zone+="   /   "+PaintFinishes[item.finish];
                Letter("PAINT PREVIEW",779,821,373,34,15.7f,honey);
                Type(zone,778,859,335,36,21,porcelain);
                Timing("#"+rgb.ToString("X6"),778,899,289,31,19,cloud);
                Panel(1096,830,93,93,23,VFX.Hex(rgb));
                Rim(1096,830,93,93,23,Snow(.38f),1.6f);
            }else if(partTab==9)BodyData(spec,prior);
            else if(partTab==8)EngineeringReadout(spec,prior);
            else if(partTab==1)ThermalPlot(spec,prior);
            else if(partTab==0||partTab==3)Plot(partTab==3,782,831,402,95);
            else{
                var snippet=partTab switch{
                    1=>Tyres[spec.setup.tyre],2=>"车身高度  "+spec.setup.ride.ToString("+0;-0;0")+" mm",
                    4=>Valances[spec.setup.diffuser]+"  /  "+Wings[spec.setup.wing],5=>Wheels[spec.setup.rims]+"  ·  "+RimFinishes[spec.setup.rimFinish],
                    6=>PaintFinishes[spec.setup.finish]+"   "+(spec.setup.enamel!=0?"#"+Finishes.RGB(spec.setup,0).ToString("X6"):Colours[spec.setup.paint]),
                    7=>spec.setup.Team69?TeamWraps[1]:Graphics[spec.setup.stripes]+"   /   "+spec.setup.Layers+" 层",
                    10=>BodyStages[spec.setup.arches]+"   /   "+RideStages[spec.setup.strut],_=>Graphics[spec.setup.stripes]};
                Letter(TabHead[partTab],779,825,397,33,15.7f,honey);
                Type(snippet,778,865,404,54,25,porcelain);
                string plate=partTab switch{
                    1=>"Tyre"+Compound.All[spec.setup.tyre].icon,2=>"Coilovers",4=>"Spoiler",5=>"Rim"+spec.setup.rims,6=>"Coat"+spec.setup.finish,_=>null};
                if(partTab==10){
                    var t=spec.setup;
                    Dot(1168,878,24,VFX.Hex(Finishes.RGB(t,0)));
                    Rim(1144,854,48,48,24,Snow(.57f));
                    Dot(1188,901,11,VFX.Hex(Finishes.RGB(t,1)));
                }
                else if(plate!=null)CardIcon(plate,1137,875,117);
                else if(partTab!=7||!spec.setup.Team69)Stamp("Stripes"+spec.setup.stripes,1137,875,89,pearl,artwork:true);
            }
            PartMetric(1296,Current.eCVT||Current.PrototypeERS?"系统功率":"最大功率",prior.hp,spec.hp,dispHP,"PS");
            PartMetric(1480,"车重",prior.mass,spec.mass,dispMass,"kg",true);
            PartMetric(1672,"性能点数",prior.PP,spec.PP,dispIndex,"PP");
            GUI.matrix=m;
            float label=Reveal(.03f,.241f);
            bool preview=lastPreview!=null&&!WorkshopSession.Same(bench.Edit,lastPreview);
            bool changed=bench.Dirty;
            string state=Mixing?(compareSetup?"调色前":"调色预览"):compareSetup?"查看已存方案":preview?"预览零件":changed?"试装中":"已保存";
            float left=776;
            Panel(left,135,221,49,24,A(nightInk,.737f*label));
            Stamp(compareSetup?"Repeat":preview?"Frame":changed?"Works":"Tick",left+25,159,21,A(compareSetup?ice:honey,label));
            Type(state,left+47,135,178,48,19,Snow(label));
            if(MarkEdition){MarkBar();return;}
            if(partTab!=10&&desk==Desk.None&&Button(1412,135,201,49,"建议改装",false,true,19))ChangePart(10);
            if(Button(1631,135,212,49,partZoom?"查看整车":"查看细节",false,true,19)){
                partZoom=!partZoom;FramePart();
            }
        }
        void TuningScreen(){
            if(bench==null)return;
            Image(fadeRight,-edgeX,-edgeY,913+edgeX,1080+2*edgeY,Shade(.524f));
            StudioPane(28,90,688,888,36,0,.921f);
            Image(fadeUp,-edgeX,917,1920+edgeX*2,163+edgeY,Shade(.863f));
            Chrome(partTab==6||partTab==7?"涂装中心":"改装工坊",Current.make+"     "+Current.name+"     /     "+Current.code);
            if(page!=Page.Parts)return;
            if(controls.next||controls.prev){
                int step=controls.next?1:-1;
                if(desk==Desk.Mix&&inkZone!=6){
                    inkZone=Roll(inkZone,step,6);inkSource=-1;
                }else if(desk==Desk.None){
                    ChangePart(partTab+step);
                    selected=6+partTab;keyboard=true;
                }
            }
            if(paintReturning&&(controls.press||controls.navX!=0||controls.navY!=0||
                controls.accept||(paintReturnPoint-controls.pointer).sqrMagnitude>4))paintReturning=false;
            bool swatches=Mixing;
            if(swatches)InkHeader();else WorkshopSlots();
            if(page!=Page.Parts)return;
            var edit=bench.Edit.Copy();
            suggestion=null;
            var m=GUI.matrix;
            float a=opacity,u=EaseOut((interfaceClock-workClock)/.247f);
            opacity*=u;Push((1-u)*38*workDirection);
            WorkshopDesk(ref edit);
            GUI.matrix=m;opacity=a;
            if(page!=Page.Parts)return;
            Box(Bed,802,SpaceWork,1,Snow(.17f));
            if(swatches||Mixing){
                lastPreview=suggestion;
                if(desk==Desk.Mix){
                    Word("应用后，记得保存方案",Bed+1,915,18,cloud);
                    if(Button(355,899,316,59,"应用到方案 "+Slots[bench.active],true,true,20)){
                        edit.ApplyDesign(inkDraft);
                        if(!WorkshopSession.Same(bench.Edit,edit))bench.Set(edit);
                        BackDesk();
                    }
                    if(inkZone!=6)KeyHint(268,1013,controls.withPad?"LB RB":"Q  E","切换分区",77);
                    KeyHint(487,1013,controls.withPad?"L3":"TAB","按住对比",63);
                }
                PartReadout();Foot(true);return;
            }
            if(!WorkshopSession.Same(bench.Edit,edit)){
                bench.Set(edit,controls.drag&&dragging>=0&&!controls.press);
                suggestion=null;valuesTime=interfaceClock;
            }
            lastPreview=paintReturning?null:suggestion;
            if(Button(71,899,153,59,"撤销",false,bench.CanUndo,20,controls.withPad?"X":"R")||controls.recover&&bench.CanUndo){
                bench.Undo();lastPreview=null;workSlot=-1;
            }
            bool active=bench.Dirty;
            if(Button(238,899,162,59,"返回",false,true,20,BackKey)){Back();return;}
            if(page!=Page.Parts)return;
            if(Button(414,899,258,59,active?bench.Price>0?"保存    "+bench.Price.ToString("N0")+" Cr.":"保存方案":"已保存",true,active,21))OfferWork();
            PartReadout();
            KeyHint(268,1013,controls.withPad?"LB RB":"Q  E","切换分类",77);
            KeyHint(487,1013,controls.withPad?"L3":"TAB","按住对比",63);
            if(bench.CanUndo)KeyHint(725,1013,controls.withPad?"X":"R","撤销",56);
            Foot(true);
        }
    }
}
