using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Setup catalogueCar;
        Page catalogueFrom;
        int collectionMode;
        float orderTime=-20,modelTime=-20;
        bool factoryRun;
        static readonly int[] stockPalette={2,5,7,6,1,0,3,9,11,20,17,21};
        int displayIndex=-1,railStart=-1;
        readonly System.Collections.Generic.List<int> stock=new System.Collections.Generic.List<int>(36);
        float railMotion,railVelocity,rollTime;
        int railHot=-1;
        // A step from a controller, key or wheel is a useful prediction. A
        // pointer simply crossing the carousel isn't. Allow at most one
        // unconsumed model per rail, never a queue of the entire collection.
        int aheadStep,aheadFrame,garageAhead=-1,dealerAhead=-1;
        bool showroomChanged;
        void PrepareNeighbour(bool dealer,int index,int inList){
            if(aheadStep==0||Time.frameCount<=aheadFrame)return;
            int step=aheadStep;aheadStep=0;
            if(SystemInfo.systemMemorySize<8192||stock.Count<2||stock[inList]!=index||
               uiMeter!=null&&uiMeter.noReadAhead)return;
            int row=stock[Roll(inList,step,stock.Count)];
            int id=dealer?row:pilot.ChassisOf(row);
            if(display==null||display.model==Model.All[id]||id==garageAhead||id==dealerAhead)return;
            ref int reserved=ref (dealer?ref dealerAhead:ref garageAhead);
            if(reserved>=0)return;
            // Load the native mesh package only. No extra RoadCar, textures,
            // materials, ray scene or thumbnail work on the render thread.
            reserved=id;
            Resources.LoadAsync<ModelAsset>("Models/"+Model.All[id].file);
        }
        void Exchange(int next,int sign=0){
            aheadStep=Math.Sign(sign);aheadFrame=Time.frameCount;
            if(page==Page.Dealer||page==Page.Garage){
                if(displayIndex!=next)materialGlass?.Exchange(sign==0?next-displayIndex:sign);
            }
            displayIndex=next;
        }
        readonly Texture2D[] modelPhotos=new Texture2D[Model.All.Length];
        Texture2D Profile(int id)=>modelPhotos[id]??=Motif("Car"+Model.All[id].file);
        void ModelPhoto(int id,float x,float y,float width,Color color){
            Texture2D tex=InSalon&&(page==Page.Dealer||drivePlan!=null||factoryRun)?Motif(Edition.InGroup(id,tunerGroup)?.portrait??"Car"+Model.All[id].file):Profile(id);
            if(tex){
                Image(pool,x,y+width*.231f,width,width*.18f,Shade(.76f*color.a));
                Photo(tex,x,y,width,width*.39583333f,color);
            }else Stamp("Dealer",x+width*.5f,y+.19f*width,width*.38f,color);
        }
        // Stock and VIN-specific setups have separate caches. Only changed
        // builds run the virtual acceleration test, never the whole carousel.
        readonly string[] stockRatings=new string[Model.All.Length];
        Spec[] rowBuilds=Array.Empty<Spec>();
        string[] rowRatings=Array.Empty<string>();
        string CardRating(bool dealer,int row){
            if(dealer&&InSalon)return Edition.InGroup(row,tunerGroup).rating;
            if(dealer)return stockRatings[row]??=new Spec(Setup.Factory(row)).PP.ToString("F2");
            if(row>=rowBuilds.Length){
                Array.Resize(ref rowBuilds,pilot.slots.Length);
                Array.Resize(ref rowRatings,pilot.slots.Length);
            }
            var build=pilot.garage[row*3+pilot.slots[row]];
            if(rowBuilds[row]==null||!WorkshopSession.Same(rowBuilds[row].setup,build)){
                rowBuilds[row]=new Spec(build);
                rowRatings[row]=rowBuilds[row].PP.ToString("F2");
            }
            return rowRatings[row];
        }
        void PPBadge(string rating,float x,float y,bool selected,float scale=1){
            float w=111*scale,h=30*scale;
            float radius=8*scale;
            Panel(x,y,w,h,radius,selected?VFX.Hex(0x112649):A(carbon,.962f));
            Rim(x,y,w,h,radius,Snow(selected?.326f:.232f));
            Letter("PP",x+8*scale,y,24*scale,h,14.3f*scale,selected?pearl:cloud,Align.C);
            Timing(rating,x+32*scale,y-.5f,w-40*scale,h,17.5f*scale,frost,Align.R);
        }
        void OpenDealer(){
            tunerGroup=-1;compareFactory=false;offer=null;showroomReturn=null;
            catalogueFrom=page;displayIndex=-1;railStart=-1;
            ResumeDealer();
            Change(Page.Dealer,1);
        }
        void PreviewStock(int car,int sign=0){
            if(InSalon){ShowEdition(car,sign);return;}
            if(page==Page.Dealer&&catalogueCar?.car==car)return;
            DisplayStock(Setup.Factory(car),sign);
        }
        void ShowPreview(Setup settings){
            spec=new Spec(settings);
            if(garageAhead==settings.car)garageAhead=-1;
            if(dealerAhead==settings.car)dealerAhead=-1;
            if(display==null||display.model!=Current){
                if(page==Page.Garage||page==Page.Dealer)showroomChanged=true;
                display?.Dispose();
                // The constructor already fits the build and places all four
                // wheels. Repeating it was allocating a second set of trim
                // and paint data on the very first frame of every new car.
                display=new RoadCar(transform,settings,true,false,.16f);
                display.Register(Registration.ForCar(pilot.card,settings.car,0));
            }else{
                display.Fit(settings);
                display.Pose(CarPose.Static(Current));
            }
        }
        void RotateStand(){
            director.azimuth=41.5f;director.elevation=8.75f;director.radius=7.27f;
            modelTime=interfaceClock;rotate=false;
        }
        void BrowseStock(int dx){
            if(InSalon){
                ShowEdition(customShelf[Roll(customShelf.IndexOf(catalogueCar.car),dx,customShelf.Count)],dx);return;
            }
            int j=showroomShelf.Next(catalogueCar.car,dx);
            PreviewStock(j,dx);
        }
        void ReturnDealer(){
            ChangeCar(pilot.car,pilot.vin);RotateStand();
            Save();Change(catalogueFrom);
        }
        void CollectVehicle(){
            var receipt=JsonUtility.ToJson(pilot);
            if(!pilot.Order(catalogueCar)){Change(Page.Dealer);Notice("当前余额不足");return;}
            if(!pilot.Save()){
                var audio=pilot.audio;
                pilot=JsonUtility.FromJson<Pilot>(receipt);pilot.Validate();pilot.audio=audio;
                Change(Page.Dealer);Notice("交付未保存，积分已退回",4);return;
            }
            ChangeCar(pilot.car,pilot.vin);
            orderTime=interfaceClock;RotateStand();railStart=-1;
            collectionMode=0;Change(Page.Garage,1);
            sound.Cue(ClubCue.Purchase);
        }
        static string DriveNote(Model m)=>m.eCVT?"前驱混动 · e-CVT 无级变速":
            m.frontERS?"时速超过 190 km/h 可启用前轴电驱":
            m.rearERS?"后驱混动 · 后轴制动回收":"";
        static string DriveCaption(Model m)=>m.frontERS?"MR + e-AWD":m.drive.ToString();
        void BuyCurrent(){
            string price=ShowroomStock.Price(catalogueCar.car).ToString("N0");
            RequestConfirmation("确认购车","支付 "+price+" Cr. 购买 "+Current.make+"  "+Current.name+
                (pilot.Copies(catalogueCar.car)>0?"，另存为独立车辆。":"。")+DriveNote(Current),"确认交付",CollectVehicle);
        }
        void TestModel(){
            drivePlan=(lastDrive??pilot.plan).Copy();
            drivePlan.mode=Discipline.TimeTrial;drivePlan.grid=1;
            WorldOverview(true);
        }
        WeekendPlan drivePlan,lastDrive;
        WeekendPlan ChartPlan=>drivePlan??pilot.plan;
        void StartDrive(){
            factoryRun=true;
            plan=drivePlan;lastDrive=drivePlan.Copy();drivePlan=null;
            submitted=catalogueCar.Copy();series=null;
            entryEnergy=-1;drySelection=Compound.All[submitted.tyre].rain?-1:submitted.tyre;
            if(pilot.automaticWet)submitted.tyre=Weather.GridTyre(plan.sky,submitted.tyre);
            Begin(false);
        }
        void CreditLine(float x,float y,float width=320){
            Letter("Cr.",x,y,width,38,19,cloud);
            Title(pilot.credits.ToString("N0"),x+43,y,width-43,38,24,porcelain);
        }
        // Use one uninterrupted backdrop for the stock, collection and tuned views.
        // Fade into the bodywork instead of putting a rectangular wall over the car.
        Texture2D galleryMask;
        void GalleryShade(){
            // The exhibition hall has a white wall behind the last column of specifications.
            // Hold a flat toe under that text, then roll off before reaching the car.
            if(!galleryMask)galleryMask=Pattern(256,2,(x,y)=>1-Smooth01((x-.341f)/.659f));
            Image(galleryMask,-edgeX,-edgeY,944+edgeX,1080+2*edgeY,A(carbon,.892f));
            Image(fadeRight,-edgeX,-edgeY,855+edgeX,1080+2*edgeY,A(carbon,.557f));
            Image(fadeUp,-edgeX,463,1920+edgeX*2,303,A(carbon,.94f));
            Box(-edgeX,766,1920+edgeX*2,314+edgeY,A(carbon,.94f));
            Box(75,765,1770,1,Snow(.24f));
        }
        bool RailFocus=>selected>=0&&selected<old.Count&&old[selected].selector&&
            old[selected].rect.width>1520&&old[selected].rect.y>700;
        void VehicleRail(bool dealer){
            int count=dealer?Model.All.Length:pilot.slots.Length;
            int index=dealer?catalogueCar.car:GarageRow;
            const float x=87,y=792,w=1746,h=165;
            stock.Clear();
            if(dealer&&InSalon)stock.AddRange(customShelf);
            else if(dealer)stock.AddRange(showroomShelf.cars);
            else for(int i=0;i<count;i++)if(EligibleRow(i)&&(collectionMode==1||pilot.Owned(i)))stock.Add(i);
            int visible=Mathf.Min(7,stock.Count),inList=Mathf.Max(0,stock.IndexOf(index));
            PrepareNeighbour(dealer,index,inList);
            int first=Mathf.Clamp(inList-visible/2,0,Mathf.Max(0,stock.Count-visible));
            float step=w/Mathf.Max(6,visible),pad=0;
            if(visible<6){
                step=Mathf.Min(321,step*1.07f);
                pad=(w-visible*step)*.5f;
            }
            if(railStart<0||Math.Abs(first-railMotion)>4||pageAge<.035f){railMotion=first;railVelocity=0;}
            railStart=first;
            railMotion=Mathf.SmoothDamp(railMotion,first,ref railVelocity,.108f,34,uiDt);
            int go=-1,arrow=0;
            bool request=Hit(new Rect(x,y-16,w,h+22),out bool focused,true);
            if(focused&&!keyboard&&Mathf.Abs(controls.wheel)>.13f)arrow=-Math.Sign(controls.wheel);
            if(focused&&keyboard)arrow=tweak;
            var pos=controls.pointer;
            float landing=Reveal(.053f,.427f);
            var matrix=GUI.matrix;
            Push(0,(1-landing)*39);
            float oldAlpha=opacity;opacity*=landing;
            for(int j=Math.Max(first-2,0);j<Math.Min(stock.Count,first+visible+2);j++){
                int row=stock[j],id=dealer?row:pilot.ChassisOf(row);
                var car=Model.All[id];
                float u=x+pad+(j-railMotion)*step,cx=u+step*.5f;
                if(u+step<x||u>x+w)continue;
                float edge=Mathf.Min(u+step-x,x+w-u);
                float up=EaseOut((pageAge-.084f-.027f*Math.Max(0,j-first))/.317f);
                opacity=oldAlpha*landing*up*Smooth01(edge/step);
                bool under=!keyboard&&focused&&pos.x>=u&&pos.x<u+step;
                bool active=row==index;
                bool highlight=under||keyboard&&focused&&active;
                if(under&&request)go=row;
                if(highlight&&railHot!=row){railHot=row;rollTime=interfaceClock;}
                float over=highlight?EaseOut((interfaceClock-rollTime)/.159f):0;
                float z=active?EaseOut((interfaceClock-modelTime)/.31f):0;
                float d=-(4*over+z*5)+(1-up)*28;
                var cardInk=Color.Lerp(active||highlight?frost:cloud,carbon,z);
                if(active||highlight){
                    Panel(u+5,778,step-10,187,13,active?A(porcelain,z):Snow(.112f*over));
                    Rim(u+5,778,step-10,187,13,Snow(.59f*over),1.6f);
                }

                bool registered=dealer?InSalon?pilot.Licensed(Edition.InGroup(id,tunerGroup)):pilot.Copies(id)>0:pilot.Owned(row);
                float makeX=registered?36:20;
                if(registered)LocationGlyph(44,u+23,y+10,19,cardInk);
                float leftWidth=step-makeX-126;
                Letter(car.make,u+makeX,y-6,leftWidth,31,FitLabel(car.make,15,leftWidth),cardInk);
                float size=Mathf.Min(step-34,213)+z*6+over*5;
                var tint=Snow(active||highlight?1:.91f);
                if(dealer)ModelPhoto(id,cx-size*.5f,y+33+d,size,tint);
                else GaragePortrait(row,cx-size*.5f,y+33+d,size,tint);
                PPBadge(CardRating(dealer,row),u+step-122,y-5,active,.95f);
                int serial=dealer?0:pilot.Serial(row);
                string label=car.name+(serial==0?"":"  #"+serial.ToString("D2"));
                Letter(label,u+10,y+117+d*.37f,step-20,32,FitLabel(label,19,step-28),cardInk,Align.C);
            }

            opacity=oldAlpha;GUI.matrix=matrix;
            if(stock.Count>visible){
                for(int k=-1;k<=1;k+=2){
                    float posX=k<0?48:1872;
                    if(Hit(new Rect(posX-33,y-12,66,172),out bool hvr))arrow=k;
                    Angle(posX,y+78,23,k,hvr?porcelain:cloud,hvr?3:2);
                }
            }
            if(arrow!=0){
                if(dealer)BrowseStock(arrow);else CycleGarage(arrow);
            }else if(go>=0&&go!=index){
                if(dealer)PreviewStock(go);else DriveRow(go);
            }
            Letter((inList+1).ToString("D2")+"   /   "+stock.Count.ToString("D2"),1689,692,151,57,17.5f,pearl,Align.R);
        }
        void CycleGarage(int dx){
            int row=GarageRow,count=pilot.slots.Length;
            for(int i=0;i<count;i++){
                row=Roll(row,dx,count);
                if(EligibleRow(row)&&(collectionMode==1||pilot.Owned(row))){DriveRow(row,dx);return;}
            }
            if(ChoosingCup&&collectionMode==0){
                collectionMode=1;Notice("本组暂无已收藏车辆");
            }
        }
        void DriveRow(int row,int sign=0){
            if(row==GarageRow||!EligibleRow(row))return;
            Exchange(row,sign);
            if(ChoosingEntry){PreviewEntry(row);return;}
            ChangeCar(pilot.ChassisOf(row),pilot.Serial(row));RotateStand();Save();
        }
        void GalleryDatum(float x,float y,string name,string value,string units,float u){
            float keep=opacity;opacity*=u;
            Word(name,x,y+11*(1-u),18,mistGrey);
            float v=y+26+12*(1-u);
            int size=units=="PP"?28:32;
            Timing(value,x,v,145,51,size,porcelain);
            Letter(units,x+Measure(value,size,Face.Timing)+7,v+9,59,43,15.5f,cloud);
            opacity=keep;
        }
        void Market(bool dealer){
            int id=dealer?catalogueCar.car:pilot.ChassisOf(GarageRow);
            int price=ShowroomStock.Price(id);
            int copies=pilot.Copies(id);
            if(displayIndex<0)displayIndex=dealer?id:GarageRow;
            GalleryShade();
            Chrome(dealer?"汽车展厅":ChoosingCup?"锦标赛选车":ChoosingEntry?"赛事选车":"车库",null);
            if(!dealer&&page!=Page.Garage)return;
            CreditLine(1532,24);
            if(dealer){
                if(page!=Page.Dealer)return;
                ShelfSelector();if(DirectoryOpen)return;
                if(Button(1584,109,275,62,"改装车商店",false,true,23)){OpenSalon();return;}
            }else{
                Panel(69,110,304,56,13,Snow(.064f));
                if(Tab(69,110,144,56,"已收藏",collectionMode==0)){
                    collectionMode=0;railStart=-1;
                    if(!pilot.Owned(GarageRow))CycleGarage(1);
                }
                if(Tab(215,110,158,56,"全部车型",collectionMode==1)){collectionMode=1;railStart=-1;}
                Letter(pilot.CollectionCount+" CARS",393,116,105,46,16,cloud,Align.R);
                if(ChoosingEntry)Letter(ChoosingCup?pilot.tour.Group.title+"    /    仅显示可参赛车辆":"预览车辆，确认后选用",545,114,744,50,20,pearl);
                if(Button(1536,109,322,62,"车辆总览",false,true,23,controls.withPad?"X":"R")){OpenGarageIndex();return;}
            }
            float age=Mathf.Min(pageAge,interfaceClock-modelTime);
            float k=EaseOut(age/.31f);
            float u=75-(1-k)*26;
            float oldAlpha=opacity;opacity*=k;
            string maker=Current.make+"    /    "+Current.year;
            if(!dealer&&pilot.Serial(GarageRow)>0)maker+="    /    #"+pilot.Serial(GarageRow);
            Letter(maker,u+2,200,448,39,FitLabel(maker,20,446,Face.Medium),mistGrey);
            CourseName(Current.name,u-1,228,499,87,73,frost);
            Letter(Current.code+"     ·     "+DriveCaption(Current)+"     ·     "+Current.transmission,u+3,316,450,33,19,pearl);
            Box(78,375,422*EaseOut(age/.39f),1,Snow(.222f));
            GalleryDatum(77,402,Current.eCVT||Current.PrototypeERS?"系统功率":"最大功率",spec.hp.ToString("F0"),"PS",EaseOut((age-.023f)/.342f));
            GalleryDatum(231,402,"车重",spec.mass.ToString("F0"),"kg",EaseOut((age-.056f)/.342f));
            GalleryDatum(388,402,"性能点数",spec.PP.ToString("F2"),"PP",EaseOut((age-.081f)/.342f));
            Letter(spec.setup.Built3S?"3S-GE   2.0 L   I4   TURBO":Current.engine,78,489,456,33,18,mistGrey);
            opacity=oldAlpha;
            Box(78,544,422,1,Snow(.172f));
            if(dealer){
                Word("车身颜色",77,566,19,mistGrey);
                Word(Colours[catalogueCar.paint],241,566,19,frost,258,Align.R);
                for(int i=0;i<stockPalette.Length;i++){
                    int key=stockPalette[i];
                    float x=92+i*35.67f,y=626;
                    bool change=Hit(new Rect(x-17,y-21,34,43),out bool active);
                    Swatch(key,x,y,12.86f,Hover(active,change),Held(catalogueCar.paint==key),Finishes.Get(key));
                    if(change){catalogueCar.paint=key;ShowPreview(catalogueCar);RememberStock();}
                }
                Letter("Cr.",77,693,80,57,21,cloud);Title(price.ToString("N0"),121,683,260,66,36,frost);
                if(copies>0)Word("已收藏 "+copies+" 辆",320,704,18,pearl,179,Align.R);
                if(Button(818,682,211,60,"全景赏车"))ViewCar();
                if(Button(1042,682,207,60,"免费试驾"))TestModel();
                if(pilot.credits>=price){
                    if(Button(1262,682,279,60,copies==0?"购入车辆":"再购一辆",true))BuyCurrent();
                }else Button(1262,682,279,60,"还差 "+(price-pilot.credits).ToString("N0")+" Cr.",false,false,20);
            }else{
                Word("长度  "+(Current.length*1000).ToString("F0")+" mm       轴距  "+(Current.wheelbase*1000).ToString("F0")+" mm",78,566,19,mistGrey);
                string tenure=pilot.Owned(GarageRow)?"已收藏":"自由试驾";
                Word(tenure+"     /     调校方案  "+Slots[pilot.slots[GarageRow]],78,613,20,frost);
                LightType(pilot.driven[GarageRow].ToString("N1")+" km",75,682,415,61,34,porcelain);
                if(Button(816,682,199,60,"全景赏车")){ViewCar();return;}
                if(ChoosingEntry){
                    if(Button(1031,682,206,60,"取消换车",shortcut:BackKey)){CloseEntryGarage(false);return;}
                    if(Button(1253,682,292,60,"确认选用",true,shortcut:controls.withPad?"MENU":"SPACE")){CloseEntryGarage(true);return;}
                }else{
                    if(Button(1031,682,206,60,"前往展厅")){OpenDealer();return;}
                    if(Button(1253,682,292,60,"进入改装工坊",true)){ChangePart(0);Change(Page.Parts,1);return;}
                }
                if(!ChoosingEntry&&interfaceClock-orderTime<3.1f){
                    float a=Smooth01((interfaceClock-orderTime)*4)*Smooth01((orderTime+3.1f-interfaceClock)*3);
                    Panel(1014,137+24*(1-a),388,57,28,A(nightInk,.84f*a));Stamp("Tick",1071,165+24*(1-a),24,A(honey,a));
                    Type("车辆已交付至车库",1090,138+24*(1-a),282,55,23,Snow(a),Face.CN,Align.C);
                }
            }
            VehicleRail(dealer);
            KeyHint(287,1013,controls.withPad?"LB RB":"Q  E",RailFocus||ChoosingEntry?"切换车型":dealer?"切换筛选":"切换收藏范围",76);
            KeyHint(505,1013,controls.withPad?"X":"R",dealer?"筛选车型":"车辆总览",52);
            if(ChoosingEntry){
                string key=controls.withPad?RailFocus?"A":"MENU":RailFocus?"ENTER / SPACE":"SPACE";
                KeyHint(762,1013,key,"确认选用",153);
            }
            Foot(true);
        }
        void GarageScreen(){
            if(InGarageIndex){GarageIndexScreen();return;}
            if(!pilot.Owned(GarageRow))collectionMode=1;
            Market(false);
        }
        void DealerScreen(){if(InSalon)SalonScreen();else if(DirectoryOpen)DealerDirectory();else Market(true);}
    }
}
