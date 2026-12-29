using System;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // This is an overlay on the existing garage. All entries are row IDs.
        // Looking through or cancelling a filter never materialises another car,
        // changes a VIN, edits a setup or writes a save.
        const int CaseColumns=5,CaseCapacity=15,CaseFirst=6;
        static readonly string[] Ordering={"厂商","PP  从高到低","PP  从低到高","出厂年份","里程"};
        readonly List<int> caseRows=new List<int>(64);
        readonly List<StockShelf> caseMakes=new List<StockShelf>(28);
        bool caseOpen;
        int caseScope,caseOrder,casePage,caseFocus,caseTab;
        float caseStamp,caseWheel;
        StockShelf caseClass,caseMake;
        bool InGarageIndex=>page==Page.Garage&&caseOpen;
        int CasePages=>Mathf.Max(1,(caseRows.Count+CaseCapacity-1)/CaseCapacity);
        int CaseVisible=>Mathf.Min(CaseCapacity,caseRows.Count-casePage*CaseCapacity);
        void OpenGarageIndex(){
            if(caseMakes.Count==0){
                foreach(var region in ShowroomCatalogue.brands){
                    for(int i=1;i<region.Length;i++)caseMakes.Add(region[i]);
                }
                caseMakes.Sort((a,b)=>string.CompareOrdinal(a.title,b.title));
            }
            caseFocus=selected;caseOpen=true;caseScope=collectionMode;
            caseTab=0;
            // Preserve sorting between visits. If another garage action has moved
            // the player outside the remembered filters, reveal that VIN again.
            if(caseMake!=null&&!caseMake.Matches(pilot.ChassisOf(GarageRow)))caseMake=null;
            if(caseClass!=null&&!caseClass.Matches(pilot.ChassisOf(GarageRow)))caseClass=null;
            if(!pilot.Owned(GarageRow))caseScope=1;
            RebuildGarageIndex();
        }
        void LeaveGarageIndex(int row=-1){
            if(row<0&&caseTab>0){
                int focus=caseTab+2;
                caseTab=0;caseStamp=interfaceClock;
                Change(Page.Garage,focus);
                return;
            }
            caseOpen=false;caseTab=0;
            if(row>=0){
                collectionMode=caseScope;railStart=-1;
                DriveRow(row);
            }
            Change(Page.Garage,ChoosingEntry&&row>=0?EntryRail:caseFocus);
        }
        int CompareGarageRows(int a,int b){
            var m=Model.All[pilot.ChassisOf(a)];var n=Model.All[pilot.ChassisOf(b)];
            int order=caseOrder switch{
                1=>rowBuilds[b].PP.CompareTo(rowBuilds[a].PP),
                2=>rowBuilds[a].PP.CompareTo(rowBuilds[b].PP),
                3=>n.year.CompareTo(m.year),
                4=>pilot.driven[b].CompareTo(pilot.driven[a]),
                _=>0};
            if(order!=0)return order;
            order=string.CompareOrdinal(m.make,n.make);
            if(order==0)order=string.CompareOrdinal(m.name,n.name);
            return order==0?a.CompareTo(b):order;
        }
        void RebuildGarageIndex(){
            caseRows.Clear();
            for(int r=0;r<pilot.slots.Length;r++){
                if(!EligibleRow(r)||caseScope==0&&!pilot.Owned(r))continue;
                int car=pilot.ChassisOf(r);
                if(caseClass!=null&&!caseClass.Matches(car))continue;
                if(caseMake!=null&&!caseMake.Matches(car))continue;
                if(caseOrder==1||caseOrder==2)CardRating(false,r);
                caseRows.Add(r);
            }
            caseRows.Sort(CompareGarageRows);
            int pos=Mathf.Max(0,caseRows.IndexOf(GarageRow));
            caseTab=0;casePage=pos/CaseCapacity;caseStamp=interfaceClock;
            Change(Page.Garage,CaseFirst+pos%CaseCapacity);
        }
        void TurnGaragePage(int direction){
            if(CasePages<2||caseTab!=0)return;
            int at=selected-CaseFirst;
            if(at<0||at>=CaseVisible)at=0;
            casePage=Roll(casePage,direction,CasePages);
            caseStamp=interfaceClock;
            Change(Page.Garage,CaseFirst+Mathf.Min(CaseVisible-1,at));
        }
        void NavigateGarage(){
            if(EntryShortcut())return;
            if(controls.recover){
                if(caseOpen)LeaveGarageIndex();else OpenGarageIndex();
                return;
            }
            int next=controls.prev?-1:controls.next?1:0;
            if(!caseOpen){
                if(next==0)return;
                if(RailFocus||ChoosingEntry){CycleGarage(next);return;}
                collectionMode=1-collectionMode;railStart=-1;
                if(collectionMode==0&&!pilot.Owned(GarageRow))CycleGarage(1);
                MenuFocus(1+collectionMode);return;
            }
            if(caseTab!=0){
                if(next!=0){
                    sound.Cue(ClubCue.Move);
                    OpenIndexChoice(1+Roll(caseTab-1,next,3));
                }
                return;
            }
            if(next==0&&Mathf.Abs(controls.wheel)>.11f&&interfaceClock>=caseWheel){
                next=-Math.Sign(controls.wheel);caseWheel=interfaceClock+.177f;
            }
            if(next!=0)TurnGaragePage(next);
        }
        void OpenIndexChoice(int tab){
            if(caseTab==tab){LeaveGarageIndex();return;}
            caseTab=tab;caseStamp=interfaceClock;
            int current=tab==1?caseMake==null?0:1+caseMakes.IndexOf(caseMake):
                tab==2?Math.Max(0,Array.IndexOf(ShowroomCatalogue.classes,caseClass)):caseOrder;
            Change(Page.Garage,CaseFirst+current);
        }
        int ChoiceMatches(StockShelf shelf,bool byBrand){
            StockShelf other=byBrand?caseClass:caseMake;
            int n=0;
            for(int r=0;r<pilot.slots.Length;r++){
                if(!EligibleRow(r)||caseScope==0&&!pilot.Owned(r))continue;
                int id=pilot.ChassisOf(r);
                if(other!=null&&!other.Matches(id)||shelf!=null&&!shelf.Matches(id))continue;
                n++;
            }
            return n;
        }
        bool IndexFilter(float x,float w,int mode,string field,string value){
            const float y=105,h=68;
            bool tap=Hit(new Rect(x,y,w,h),out bool hot);
            float focus=Hover(hot,tap);
            bool chosen=caseTab==mode;
            Panel(x,y,w,h,13,chosen?porcelain:Snow(.076f+focus*.095f));
            Rim(x,y,w,h,13,Snow(.113f+.619f*focus));
            Type(field,x+21,y,62,h,18,chosen?enamel:mistGrey);
            Type(value,x+89,y,w-142,h,FitLabel(value,21,w-145,Face.Medium),chosen?carbon:porcelain,Face.Medium);
            LocationGlyph(33,x+w-32,y+h*.5f,23,chosen?stationRed:frost,chosen?-90:90);
            if(tap)OpenIndexChoice(mode);
            return tap;
        }
        void GarageChoices(){
            bool make=caseTab==1,group=caseTab==2;
            int count=make?caseMakes.Count+1:group?ShowroomCatalogue.classes.Length:Ordering.Length;
            int cols=make?5:group?3:5;
            int rows=(count+cols-1)/cols;
            float h=Mathf.Min(make?139:214,(741-14*(rows-1))/(float)rows);
            float w=(1768-15*(cols-1))/(float)cols;
            for(int i=0;i<count;i++){
                float x=76+(w+15)*(i%cols),y=217+(h+14)*(i/cols);
                StockShelf entry=i==0?null:make?caseMakes[i-1]:group?ShowroomCatalogue.classes[i]:null;
                string text=make?entry?.title??"全部品牌":group?entry?.title??"全部组别":Ordering[i];
                bool active=make?caseMake==entry:group?caseClass==entry:caseOrder==i;
                int n=make||group?ChoiceMatches(entry,make):-1;
                bool tap=Hit(new Rect(x,y,w,h),out bool hot);
                float z=Hover(hot,tap);
                var ink=active?carbon:n==0?slate:porcelain;
                Panel(x,y,w,h,15,active?porcelain:Color.Lerp(A(enamel,.86f),VFX.Hex(0x27395a),z));
                Rim(x,y,w,h,15,Snow(.12f+.67f*z));
                float left=24;
                if(make&&entry!=null){
                    int badge=MarqueOf(entry.title);
                    if(badge>=0)CarBadge(badge,x+57,y+h*.5f,81,ink);
                    else ModelPhoto(entry.featured,x+10,y+h*.5f-18,92,Snow(.941f));
                    left=111;
                }
                DisplayCN(text,x+left,y+h*.5f-(n<0?24:43),w-left-22,48,
                    FitLabel(text,make?23:26,w-left-24,Face.DisplayCN),ink);
                if(n>=0)Type(n+" 辆",x+left+1,y+h*.5f+7,w-left-67,38,18,active?enamel:cloud);
                if(active||hot)LocationGlyph(active?44:33,x+w-39,y+h-34,24,active?stationRed:porcelain);
                if(!tap)continue;
                if(make)caseMake=entry;else if(group)caseClass=entry;else caseOrder=i;
                RebuildGarageIndex();return;
            }
        }
        bool GarageTile(int row,float x,float y,float width,float height,int j){
            int model=pilot.ChassisOf(row),vin=pilot.Serial(row);
            var car=Model.All[model];
            bool current=row==GarageRow;
            bool tap=Hit(new Rect(x,y,width,height),out bool hot);
            float hover=Hover(hot,tap);
            float intro=EaseOut((interfaceClock-caseStamp-.014f*(j%CaseColumns)-.027f*(j/CaseColumns))/.203f);
            float keep=opacity;opacity*=intro;
            y+=(1-intro)*14-3*hover;
            var ink=Color.Lerp(frost,carbon,hover);
            var quiet=Color.Lerp(mistGrey,enamel,hover);
            var paper=Color.Lerp(A(enamel,.942f),porcelain,hover);
            Panel(x,y,width,height,16,paper);
            Rounded(fadeDown,x,y,width,height,16,Snow(.048f));
            Rim(x,y,width,height,16,Snow(current?.74f:.125f+hover*.81f),current?1.9f:1.18f);
            if(current)LocationGlyph(44,x+26,y+29,20,Color.Lerp(frost,stationRed,hover));
            float shift=current?44:22;
            Letter(car.make,x+shift,y+11,width-shift-143,38,FitLabel(car.make,17,width-shift-143),ink);
            PPBadge(CardRating(false,row),x+width-132,y+14,hot||current);
            float tw=Mathf.Min(271,width*.807f)+12*hover;
            GaragePortrait(row,x+(width-tw)*.5f,y+105-tw*.199f,tw,Snow(1));
            string name=car.name+(vin==0?"":"  #"+vin.ToString("D2"));
            Type(name,x+17,y+151,width-34,42,FitLabel(name,22,width-38,Face.Medium),ink,Face.Medium,Align.C);
            string detail=pilot.Owned(row)?"方案 "+Slots[pilot.slots[row]]+"    /    "+pilot.driven[row].ToString("N1")+" km":"自由试驾";
            Type(car.year+"     ·     "+detail,x+15,y+191,width-30,31,17,quiet,Face.CN,Align.C);
            opacity=keep;
            if(tap)LeaveGarageIndex(row);
            return tap;
        }
        void GarageIndexScreen(){
            Dark(.64f);
            Box(-edgeX,-edgeY,1920+2*edgeX,1080+2*edgeY,A(carbon,.773f));
            Chrome("车库");if(!InGarageIndex)return;
            Box(396,32,1,25,Snow(.3f));
            DisplayCN("车辆总览",430,17,350,54,25,frost);
            if(ChoosingEntry)Letter("选择车辆预览，再确认选用",635,17,680,54,19,pearl);
            CreditLine(1532,24);
            Panel(76,105,331,68,14,Snow(.066f));
            for(int i=0;i<2;i++){
                if(Tab(80+i*162,110,162,58,i==0?"已收藏":"全部车型",caseScope==i)){
                    if(caseScope!=i){caseScope=i;RebuildGarageIndex();}
                    return;
                }
            }
            if(IndexFilter(424,370,1,"品牌",caseMake?.title??"全部品牌")||
                IndexFilter(811,278,2,"组别",caseClass?.title??"全部组别")||
                IndexFilter(1106,366,3,"排序",Ordering[caseOrder]))return;
            if(caseTab>0){
                GarageChoices();
            }else{
                const float w=341.6f,h=237;
                for(int i=0;i<CaseVisible;i++){
                    float x=76+(w+15)*(i%CaseColumns),y=217+(h+15)*(i/CaseColumns);
                    if(GarageTile(caseRows[casePage*CaseCapacity+i],x,y,w,h,i))return;
                }
                if(caseRows.Count==0){
                    DisplayCN("没有匹配车型",425,489,1070,87,41,porcelain,Align.C);
                    if(Button(825,610,270,68,"清除筛选",true)){
                        caseClass=caseMake=null;caseScope=1;RebuildGarageIndex();return;
                    }
                }
                if(CasePages>1){
                    for(int k=-1;k<=1;k+=2){
                        float cx=k<0?1636:1814;
                        bool tap=Hit(new Rect(cx-33,105,66,68),out bool hot);
                        float focus=Hover(hot,tap);
                        Panel(cx-31,108,62,62,13,Snow(.08f+.171f*focus));
                        Rim(cx-31,108,62,62,13,Snow(.125f+.71f*focus));
                        LocationGlyph(k<0?46:33,cx,139,33,porcelain);
                        if(tap){TurnGaragePage(k);return;}
                    }
                    Timing((casePage+1)+"  /  "+CasePages,1667,105,116,68,22,porcelain,Align.C);
                    KeyHint(269,1013,controls.withPad?"LB RB":"Q  E","切换页",78);
                }
            }
            if(caseTab!=0)KeyHint(269,1013,controls.withPad?"LB RB":"Q  E","切换筛选",78);
            KeyHint(508,1013,controls.withPad?"X":"R",caseTab!=0?"返回列表":"返回车库",52);
            Type(caseRows.Count+" 辆",1497,105,91,68,20,cloud,Face.CN,Align.C);
            Foot();
        }
    }
}
