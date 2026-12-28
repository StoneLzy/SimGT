using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Runs only in an isolated driver profile. Check purchase semantics
        // independently of the rail and then exercise the actual buttons.
        IEnumerator TunerChecks(){
            if(!Pilot.Trial)yield break;
            int count=0;
            for(int id=0;id<Model.All.Length;id++){
                for(int mode=0;mode<2;mode++){
                    bool drift=mode==1;
                    var card=Edition.For(id,drift);
                    if(card==null){Verify(drift&&!DriftGarage.Includes(id),"no cross-fit "+id);continue;}
                    var name=card.portrait;
                    Verify(card.car==id&&card.spec.model==Model.All[id]&&Array.IndexOf(Edition.Groups,card.collection)>=0&&
                        card.build.Layers>=1&&card.build.driftControls==drift&&card.spec.PP>100&&Motif(name)!=null,"edition "+name);
                    var owner=new Pilot{credits=0};
                    owner.Select(id);owner.registered[id]=false;
                    var old=owner.Tune;
                    old.number=82;old.paint=17;old.ecu=1;
                    var kept=old.Copy();owner.driven[id]=13.5f;
                    int bill=owner.Quote(card,true);
                    Verify(!owner.Purchase(card,true,bill)&&!owner.Licensed(card)&&owner.credits==0,"insufficient "+name);
                    owner.credits=100000000;
                    Verify(!owner.Purchase(card,true,bill-1)&&!owner.Purchase(card,false,card.kit),"stale or no vehicle "+name);
                    Verify(owner.Purchase(card,true,bill)&&owner.vin==1&&owner.Copies(id)==1&&owner.credits==100000000-bill&&
                        owner.Quote(card,false)==0&&owner.HasTyre(owner.Parked,card.build.tyre)&&WorkshopSession.Same(owner.Tune,card.build)&&
                        WorkshopSession.Same(old,kept)&&owner.driven[id]==13.5f,"complete purchase "+name);
                    owner.Tune.marks[0].x+=12;owner.Tune.number=67;
                    Verify(owner.Tune.marks[0].x!=card.build.marks[0].x&&
                        WorkshopSession.Same(owner.Prepared(id,1,2),Setup.Factory(id)),"independent copies "+name);
                    int quote=owner.Quote(card,true);
                    Verify(quote==ShowroomStock.Price(id)&&owner.Purchase(card,true,quote)&&owner.vin==2&&owner.Copies(id)==2&&
                        owner.Prepared(id,1,0).number==67&&owner.KitTarget(id)==owner.Parked,"VIN "+name);
                    var saved=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(owner));saved.Validate();
                    Verify(saved.Licensed(card)&&saved.vin==2&&WorkshopSession.Same(saved.Tune,card.build)&&
                        WorkshopSession.Same(saved.Prepared(id,0,0),kept)&&saved.Prepared(id,1,0).number==67,"reload "+name);
                    count++;if(count%3==0)yield return null;
                }
            }
            Verify(count==Model.All.Length+DriftGarage.Models.Length,"catalogue size "+count);
            pilot.credits=10000000;
            pilot.registered[0]=true;
            ChangeCar(0);pilot.Tune.ecu=1;
            var baseCar=pilot.Tune.Copy();var normal=pilot.aids.Copy();
            OpenDealer();yield return Expose("Tuner-Entry",28);
            Verify(stage.venue==-2,"retail pavilion");
            yield return DialogClick(1710,136,38);
            Verify(page==Page.Dealer&&InSalon&&catalogueCar.car==0,"salon access");if(!InSalon)yield break;
            yield return Expose("Tuner-First",18);
            Verify(stage.venue==Scenery.TunerBay,"tuner has separate workshop");
            yield return DialogClick(901,714,19);
            Verify(page==Page.Showcase&&stage.venue==Scenery.TunerBay,"tuner inspection");
            hidden=true;rotate=false;
            director.azimuth=38;director.elevation=7.5f;director.radius=7.91f;
            yield return Expose("Tuner-Wide",31);
            SetDarkRoom(true);display.MoveLights(0);
            yield return Expose("Tuner-Night",12);
            Verify(display.LowBeam&&rig.ViewingLights&&stage.venue==Scenery.TunerBay,"tuner low beam");
            SetDarkRoom(false);hidden=false;Back();yield return WaitFrames(14);
            Verify(page==Page.Dealer&&InSalon&&stage.venue==Scenery.TunerBay,"restore tuner inspection");
            for(int i=0;i<Edition.Groups.Length;i++){
                yield return DialogClick(715+204*i,132,23);
                Verify(tunerGroup==i&&offer.collection==Edition.Groups[i],"salon group "+i);
                yield return Expose("Tuner-Family-"+i,12);
            }
            ShowEdition(0);yield return Expose("Tuner-Drift",34);
            yield return DialogClick(686,711,20);
            Verify(compareFactory&&WorkshopSession.Same(spec.setup,Setup.Factory(0))&&catalogueCar.driftControls,"compare stock");
            yield return Expose("Tuner-Compare",14);
            Verify(stage.venue==Scenery.TunerBay,"factory comparison stays in tuner bay");
            yield return DialogClick(1274,715);
            VisibleDialog("购买改装套件",Page.Dealer);
            yield return Expose("Tuner-Package",20);
            long before=pilot.credits;
            Back();yield return WaitFrames(16);
            Verify(before==pilot.credits&&!pilot.Licensed(offer)&&!compareFactory,"cancel kit");
            yield return DialogClick(1274,715);
            var copy=offer;
            yield return DialogClick(1150,629,23);
            if(page!=Page.Parts){Verify(false,"fit in workshop");yield break;}
            Verify(bench.active==1&&bench.CanUndo&&WorkshopSession.Same(bench.Edit,copy.build)&&bench.Price==0&&
                pilot.credits==before-copy.kit&&pilot.Licensed(copy)&&WorkshopSession.Same(pilot.Tune,baseCar),"stage kit in B");
            yield return Expose("Tuner-Installed",20);
            ChangePart(1);yield return Expose("Tuner-Tyres",29);
            bench.Undo();
            Verify(WorkshopSession.Same(bench.Edit,Setup.Factory(0)),"undo installed kit");
            bench.Set(copy.build);
            Verify(StoreWork()&&WorkshopSession.Same(pilot.Tune,copy.build)&&WorkshopSession.Same(pilot.Prepared(0,0,0),baseCar),"save kit in B");
            CloseWorkshop();yield return WaitFrames(10);
            OpenDealer();yield return WaitFrames(6);OpenSalon();EnterCollection(4);ShowEdition(0);
            yield return Expose("Tuner-Owned",28);
            before=pilot.credits;yield return DialogClick(1274,715);
            VisibleDialog("重新装配",Page.Dealer);Back();yield return WaitFrames(8);
            Verify(pilot.credits==before&&offer==copy&&pilot.Quote(offer,false)==0,"kit ownership");
            int saloon=Array.FindIndex(Model.All,m=>m.file=="Altezza");
            ShowEdition(saloon);yield return Expose("Tuner-Altezza",35);
            yield return DialogClick(1060,715,36);
            Verify(page==Page.World&&drivePlan!=null&&catalogueCar.driftControls,"free drift drive");
            if(page!=Page.World||drivePlan==null)yield break;
            EnterCourse(0);drivePlan.sky=Sky.Day;drivePlan.period=DayPart.Noon;
            yield return Expose("Tuner-Route",44);
            yield return DialogClick(1493,880,2);yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            Verify(factoryRun&&Machine.spec.setup.driftControls&&Machine.tyre==Tyre.Drift&&Machine.aids.tc==0&&
                Machine.aids.stability==0&&Machine.aids.abs&&pilot.aids.tc==normal.tc&&pilot.aids.stability==normal.stability,
                "drift trial aids, normal profile retained");
            yield return Expose("Tuner-Run",50);
            Change(Page.Pause);OpenSettings();yield return Expose("Tuner-Aids",30);Back();yield return WaitFrames(2);
            LeaveEvent();yield return WaitPage(Page.Dealer,1500);
            Verify(!factoryRun&&InSalon&&offer.car==saloon&&WorkshopSession.Same(offer.build,catalogueCar)&&
                WorkshopSession.Same(spec.setup,catalogueCar)&&pilot.credits==before,"trial restores edition");
            yield return Expose("Tuner-Returned",21);
            Verify(stage.venue==Scenery.TunerBay,"tuner trial restores workshop");
            yield return DialogClick(1515,715);
            VisibleDialog("购买改装整车",Page.Dealer);
            yield return Expose("Tuner-Confirm",13);
            Verify(stage.venue==Scenery.TunerBay,"tuner purchase stays in workshop");
            copy=offer;int total=pilot.Quote(copy,true);
            yield return DialogClick(1150,629,32);
            Verify(page==Page.Garage&&!InSalon&&pilot.car==saloon&&WorkshopSession.Same(pilot.Tune,copy.build)&&
                pilot.credits==before-total&&pilot.Copies(saloon)==1&&pilot.Licensed(copy)&&pilot.HasTyre(pilot.Parked,(int)Tyre.Drift),
                "complete car delivered");
            yield return Expose("Tuner-Delivery",18);
            OpenDealer();var remembered=catalogueCar.Copy();yield return WaitFrames(5);OpenSalon();
            Verify(catalogueCar.car==saloon&&DriftShelf,"remember drift edition");
            yield return WaitFrames(4);
            Verify(stage.venue==Scenery.TunerBay,"remembered tuner enters workshop");
            BrowseStock(1);Back();yield return WaitFrames(4);
            Verify(stage.venue==-2,"dealer leaves workshop");
            Verify(!InSalon&&page==Page.Dealer&&WorkshopSession.Same(remembered,catalogueCar)&&!catalogueCar.driftControls,"restore dealer");
            Back();yield return WaitFrames(4);
        }
    }
}
