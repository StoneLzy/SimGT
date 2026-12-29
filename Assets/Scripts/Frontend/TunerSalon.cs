using System;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        int tunerGroup=-1,salonFocus;
        bool InSalon=>tunerGroup>=0;
        int DealerVenue=>InSalon?Scenery.TunerBay:-2;
        bool DriftShelf=>tunerGroup==Edition.Groups.Length-1;
        readonly List<int> customShelf=new List<int>(22);
        Setup showroomReturn;
        Edition offer;
        bool compareFactory;
        Spec originalSpec;

        void OpenSalon(){
            salonFocus=selected;
            showroomReturn=catalogueCar.Copy();
            ResumeSalon();
        }
        void OpenSalonFromMap(){
            // No hidden trip through the dealer. An empty return build here
            // means Back should restore the user's actual garage selection.
            catalogueFrom=Page.Home;
            showroomReturn=null;displayIndex=railStart=-1;
            showroomShelf=ShowroomCatalogue.all;directoryMode=0;
            catalogueCar=Setup.Factory(pilot.car);
            ResumeSalon();
        }
        void EnterCollection(int index,int id=-1){
            if(id<0)id=catalogueCar.car;
            tunerGroup=Roll(index,0,Edition.Groups.Length);
            directoryMode=0;railStart=-1;customShelf.Clear();
            if(DriftShelf){
                foreach(string name in DriftGarage.Models){
                    int i=Array.FindIndex(Model.All,m=>m.file==name);
                    if(i>=0)customShelf.Add(i);
                }
            }else for(int i=0;i<Model.All.Length;i++)
                if(Coachbuilder.Collection(i)==Edition.Groups[tunerGroup]||
                   (Coachbuilder.HasAttack(i)&&Edition.Groups[tunerGroup]==Coachbuilder.AttackGroup))customShelf.Add(i);
            if(customShelf.Count==0){LeaveSalon();return;}
            if(!customShelf.Contains(id))id=customShelf[0];
            ShowEdition(id);
            Change(Page.Dealer,tunerGroup+1);
        }
        void LeaveSalon(){
            var held=showroomReturn;
            tunerGroup=-1;compareFactory=false;offer=null;originalSpec=null;
            showroomReturn=null;customShelf.Clear();railStart=-1;
            catalogueCar=null;
            if(held==null){ReturnDealer();return;}
            Exchange(held.car);catalogueCar=held;ShowPreview(held);RotateStand();
            Change(Page.Dealer,salonFocus);
        }
        void ShowEdition(int id,int direction=0){
            var next=Edition.InGroup(id,tunerGroup);
            if(next==null||!customShelf.Contains(id))return;
            Exchange(id,direction);
            offer=next;catalogueCar=offer.build.Copy();compareFactory=false;
            pilot.salonModel=Model.All[id].file;
            pilot.salonGroup=Edition.Groups[tunerGroup];
            originalSpec=new Spec(Setup.Factory(id));
            ShowPreview(catalogueCar);
            RotateStand();
            director.azimuth=48.5f;director.elevation=8.12f;
        }
        void CompareEdition(bool factory){
            if(factory==compareFactory||offer==null)return;
            compareFactory=factory;
            ShowPreview(compareFactory?originalSpec.setup:catalogueCar);
        }
        void OrderEdition(bool whole){
            CompareEdition(false);
            var item=offer;
            int target=pilot.KitTarget(item.car);
            int price=pilot.Quote(item,whole);
            if(price>pilot.credits||!whole&&target<0)return;
            string serial=target>=0&&pilot.Serial(target)>0?"  #"+pilot.Serial(target).ToString("D2"):"";
            string message="支付 "+price.ToString("N0")+" Cr.，";
            if(whole)message+="交付 "+Current.name+"「"+item.title+"」整车，独立入库。含套件、涂装和轮胎。";
            else message=(price==0?"已拥有，免付费。":message+"永久解锁本车型套件。")+
                "将「"+item.title+"」装入 "+Current.code+serial+" 方案 "+Slots[pilot.KitSlot(target)]+" 的草稿，工坊保存后生效。";
            RequestConfirmation(whole?"购买改装整车":price==0?"重新装配":"购买改装套件",
                message+(whole?DriveNote(Current):""),whole?"确认交付":price==0?"进入工坊":"购买并试装",()=>DeliverEdition(item,whole,price));
        }
        void DeliverEdition(Edition item,bool whole,int price){
            var backup=JsonUtility.ToJson(pilot);
            if(offer!=item||!pilot.Purchase(item,whole,price)){
                Change(Page.Dealer);Notice("订单已变化，请重新确认");return;
            }
            if(!pilot.Save()){
                var audio=pilot.audio;
                pilot=JsonUtility.FromJson<Pilot>(backup);pilot.Validate();pilot.audio=audio;
                Change(Page.Dealer);Notice("交付未保存，原车辆和积分已恢复",4);return;
            }
            tunerGroup=-1;offer=null;showroomReturn=null;compareFactory=false;originalSpec=null;
            collectionMode=0;railStart=displayIndex=-1;
            ChangeCar(pilot.car,pilot.vin);RotateStand();Change(Page.Garage,1);
            if(whole)orderTime=interfaceClock;
            else{
                ChangePart(item.drift?3:9);Change(Page.Parts,1);
                bench.Switch(pilot.KitSlot(pilot.Parked));
                bench.Set(item.build);
                DisplayWorkingCar();
                Notice("已装入方案 "+Slots[bench.active]+" 草稿，可撤销或保存",3.4f);
            }
            sound.Cue(ClubCue.Purchase);
        }
        void SalonScreen(){
            GalleryShade();
            Chrome("改装车商店");CreditLine(1532,24);
            if(!InSalon||page!=Page.Dealer||offer==null)return;
            Letter("TUNER COLLECTION",506,24,352,38,17.5f,cloud);
            Panel(619,101,1033,70,15,A(carbon,.852f));
            for(int i=0;i<Edition.Groups.Length;i++){
                if(Tab(626+i*204,108,203,56,Edition.Groups[i],tunerGroup==i,21)){
                    if(tunerGroup!=i){EnterCollection(i);return;}
                }
            }
            if(Button(1671,104,205,63,showroomReturn==null?"返回首页":"返回展厅",false,true,21,BackKey)){LeaveSalon();return;}
            var a=offer.build;
            int kit=pilot.Quote(offer,false),all=pilot.Quote(offer,true);
            int row=pilot.KitTarget(offer.car);
            bool owned=pilot.Licensed(offer);
            float age=Mathf.Min(pageAge,interfaceClock-modelTime);
            float k=EaseOut(age/.298f);
            float u=72-(1-k)*24;
            float oldAlpha=opacity;opacity*=k;
            Letter(Current.make+"    /    "+Current.year,u+1,123,452,34,18,cloud);
            CourseName(Current.name,u-1,156,461,69,53,porcelain);
            Letter(Current.code+"    ·    "+DriveCaption(Current)+"    ·    "+Current.transmission,u+2,223,455,36,19,pearl);
            DisplayCN(offer.title,u,277,393,49,31,frost);
            Word(offer.detail,u+1,337,17.5f,porcelain,460);
            Box(u,382,454,1,Snow(.19f));
            GalleryDatum(u,398,Current.eCVT||Current.PrototypeERS?"系统功率":"最大功率",spec.hp.ToString("F0"),"PS",EaseOut((age-.03f)/.31f));
            GalleryDatum(u+155,398,"车重",spec.mass.ToString("F0"),"kg",EaseOut((age-.05f)/.31f));
            GalleryDatum(u+311,398,"性能点数",spec.PP.ToString("F2"),"PP",EaseOut((age-.08f)/.31f));
            string wheels=WheelDesign.All[spec.setup.rims].name;
            string rubber=Compound.All[spec.setup.tyre].name;
            Word(rubber+"   /   "+wheels+(offer.drift&&!compareFactory?"   /   "+a.LockDegrees.ToString("F0")+"° 大转角":""),
                u+1,487,18.5f,pearl,461);
            if(compareFactory)Word("对比中    当前显示原厂车",u+1,535,19,honey);
            else{
                float gain=offer.spec.PP-originalSpec.PP;
                Letter("PP     "+originalSpec.PP.ToString("F2")+"     →     "+offer.rating,u+1,521,310,52,19,cloud);
                Timing(gain.ToString("+0.00;-0.00;0.00"),u+295,521,158,52,21,gain>=0?mint:honey,Align.R);
            }
            opacity=oldAlpha;
            Box(73,586,453,1,Snow(.18f));
            Word("改装套件",73,615,20,pearl);
            if(owned)Type("已拥有",295,596,231,60,22,mint,Face.Medium,Align.R);
            else Timing("Cr.   "+kit.ToString("N0"),257,596,269,60,24,pearl,Align.R);
            Word("整车交付价",73,678,21,frost);
            Timing("Cr.   "+all.ToString("N0"),236,656,290,65,35,porcelain,Align.R);
            if(Button(614,682,193,60,compareFactory?"显示改装":"对比原厂",false,true,21))CompareEdition(!compareFactory);
            if(Button(821,682,160,60,"全景赏车",false,true,21)){CompareEdition(false);ViewCar();return;}
            if(Button(995,682,170,60,"免费试驾",false,true,21)){CompareEdition(false);TestModel();return;}
            string action=row<0?"需先拥有此车":owned?"重新装配":kit>pilot.credits?"套件积分不足":"购买套件";
            if(Button(1179,682,200,60,action,false,row>=0&&kit<=pilot.credits,20)){OrderEdition(false);return;}
            if(Button(1393,682,246,60,pilot.credits<all?"还差 "+(all-pilot.credits).ToString("N0")+" Cr.":"购买整车",true,pilot.credits>=all,21)){
                OrderEdition(true);return;
            }
            VehicleRail(true);
            KeyHint(287,1013,controls.withPad?"LB RB":"Q  E",RailFocus?"切换车型":"切换系列",76);
            KeyHint(505,1013,controls.withPad?"X":"R","切换系列",52);
            Foot(true);
        }
    }
}
