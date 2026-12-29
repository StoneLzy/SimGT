using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        int doorFrame;
        void DoorLens(){
            var camera=rig.camera;
            var target=new Vector3(0,.737f,0);
            int side=doorFrame%2==0?1:-1;
            int shot=doorFrame/2;
            Vector3 position=shot switch{
                0=>new Vector3(side*5.83f,1.379f,.83f),
                1=>new Vector3(side*3.89f,1.127f,3.554f),
                2=>new Vector3(side*2.389f,.88f,-1.422f),
                3=>new Vector3(side*3.214f,.542f,.12f),
                _=>new Vector3(side*2.812f,2.482f,1.226f)};
            if(shot>1)target=new Vector3(side*.76f,.73f,-.049f);
            camera.transform.position=position;
            camera.transform.LookAt(target);rig.film.aperture=0;
            camera.ResetProjectionMatrix();camera.fieldOfView=shot==0?26.6f:shot==2?38.8f:31f;
        }
        IEnumerator DoorChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            ChangeCar(6);OpenDealer();yield return Expose("AE-Showroom",50);
            Change(Page.Showcase);detailFrom=Page.Dealer;rotate=false;hidden=true;garageSlide=0;
            rig.film.fixedMeter=true;
            for(int i=0;i<10;i++){
                doorFrame=i;
                if(i==6){catalogueCar.paint=3;ShowPreview(catalogueCar);}
                director.Cut();yield return Expose("AE-Door-"+i,13);
            }
        }
        IEnumerator PassageChecks(){
            FramePacer.Set(60);
            pilot.quality=3;rig.SetQuality(3);ChangeCar(5);
            int[] ids={0,6,2};
            int round=0;
            foreach(int course in ids){
                pilot.plan=new WeekendPlan{course=course,sky=round==0?Sky.Day:round==1?Sky.Storm:Sky.Day,period=round==1?DayPart.Night:round==0?DayPart.Noon:DayPart.Dusk,grid=8};
                float startTime=Time.realtimeSinceStartup;
                StartWeekend(true);
                int lastPhase=0,n=0;float fraction=0;
                while(page==Page.Busy&&n++<1100){
                    Verify(fraction<=loadAmount&&loadAmount<=1,"load progress "+n);
                    fraction=loadAmount;
                    int phase=loadAmount<.12f?0:loadAmount<.398f?1:loadAmount<.73f?2:3;
                    if(phase>lastPhase){
                        lastPhase=phase;yield return Expose("Passage-"+course+"-"+phase,0);
                    }
                    yield return null;
                }
                Verify(page==Page.Run&&frame.Length==8&&stage.venue==course&&rig.film.processing,"race visible");
                Debug.Log("PASSAGE "+course+" "+n+" frames "+(Time.realtimeSinceStartup-startTime)+" s including PNG capture");
                yield return Expose("Live-"+course,16);
                Change(Page.Pause);LeaveEvent();
                while(page==Page.Busy&&loadAmount<.8f)yield return null;
                if(page==Page.Busy)yield return Expose("Home-"+course,0);
                yield return WaitPage(Page.Home);yield return WaitFrames(8);
                round++;
            }
        }
        IEnumerator RetailChecks(){
            if(!Pilot.Trial)yield break;
            pilot.credits=328000;pilot.plan=new WeekendPlan{course=0,sky=Sky.Day,period=DayPart.Noon,mode=Discipline.Sprint};
            FramePacer.Set(60);
            ChangeCar(2);OpenDealer();
            yield return Expose("Lobby",34);
            yield return DialogClick(282,139);
            Verify(DirectoryOpen&&directoryMode==1&&directoryRegion==0,"Asia opens from Nissan");
            if(!DirectoryOpen)yield break;
            yield return Expose("Asia",16);
            yield return DialogClick(1278,193);
            yield return Expose("Europe",18);
            Verify(directoryRegion==1,"European makers");
            yield return DialogClick(1635,196);yield return Expose("America",23);
            yield return DialogClick(1516,503);
            Verify(!DirectoryOpen&&showroomShelf.title=="FORD"&&stock.Count==Array.FindAll(Model.All,m=>m.make=="FORD").Length&&stock.Count>=3,"American Ford dealer");
            yield return Expose("Ford",19);
            for(int i=0;i<6;i++){
                BrowseStock(1);yield return WaitFrames(2);
                Verify(Current.make=="FORD"&&showroomShelf.Includes(catalogueCar.car),"filtered rotation");
            }
            yield return DialogClick(459,141);yield return Expose("Classes",21);
            yield return DialogClick(961,780);yield return Expose("Sports",21);
            Verify(showroomShelf.byClass&&showroomShelf.title=="跑车","sports category");
            yield return DialogClick(132,136);
            Verify(stock.Count==ShowroomCatalogue.all.cars.Length,"clear filter");
            foreach(var region in ShowroomCatalogue.brands){
                foreach(var shelf in region)foreach(int car in shelf.cars){
                    Verify(region[0].Includes(car)&&(shelf==region[0]||Model.All[car].make==shelf.title),"manufacturer "+car);
                    Verify(shelf.Next(shelf.Next(car,1),-1)==car,"reverse selection "+car);
                }
            }
            for(int i=0;i<Model.All.Length;i++){
                int n=0;
                for(int j=1;j<ShowroomCatalogue.classes.Length;j++)if(ShowroomCatalogue.classes[j].Includes(i))n++;
                Verify(Model.All[i].TunerOnly?n==0:n>=1,"classified "+Model.All[i].file);
            }
            DirectoryPage(1,0);yield return DialogClick(1367,737);
            ApplyShelf(Array.Find(ShowroomCatalogue.brands[0],s=>s.title=="TOYOTA"));PreviewStock(6);
            Verify(showroomShelf.Includes(6)&&showroomShelf.title==Current.make,"Toyota shelf matches preview");
            catalogueCar.paint=3;ShowPreview(catalogueCar);
            long oldCredits=pilot.credits;int oldCar=pilot.car;
            float distance=pilot.driven[6];
            yield return Expose("Toyota",32);
            yield return DialogClick(1141,719);
            yield return Expose("Testing",42);
            Verify(page==Page.World&&drivePlan!=null,"choose a venue");
            if(drivePlan==null)yield break;
            Back();yield return WaitFrames(8);
            Verify(page==Page.Dealer&&catalogueCar.car==6&&catalogueCar.paint==3,"cancel free drive");
            TestModel();yield return WaitFrames(49);
            var pin=PinBox(GroupOf(2));yield return DialogClick(pin.center.x,pin.center.y,45);
            Verify(page==Page.Region,"regional test-drive pins");
            var index=Array.IndexOf(Sites[atlasArea].venues,3);
            if(index<0)yield break;
            var area=ChoiceRect(index);yield return DialogClick(area.center.x,area.center.y,23);
            Verify(page==Page.Races&&drivePlan.course==3&&pilot.plan.course==0,"select Fuji without changing race");
            if(page!=Page.Races)yield break;
            drivePlan.period=DayPart.Dusk;drivePlan.sky=Sky.Dynamic;
            yield return Expose("TrialTime",46);
            yield return DialogClick(1493,886,2);
            yield return WaitPage(Page.Run,1200);
            if(page!=Page.Run)yield break;
            Verify(factoryRun&&race.TimeTrial&&frame.Length==1&&Chassis==6&&race.road.code=="FJ"&&
                race.sky==Sky.Dynamic&&submitted.paint==3&&plan.TimeOfDay==DayPart.Dusk,"factory test in selected conditions");
            yield return Expose("DemoDrive",64);
            Change(Page.Pause);yield return Expose("DemoPause",23);
            LeaveEvent();yield return WaitPage(Page.Dealer);
            Verify(!factoryRun&&pilot.credits==oldCredits&&pilot.car==oldCar&&showroomShelf.title=="TOYOTA"&&
                pilot.driven[6]==distance&&catalogueCar.paint==3&&catalogueCar.car==6&&pilot.plan.course==0,"return unchanged");
            yield return Expose("Returned",44);
            TestModel();yield return WaitFrames(8);
            Verify(drivePlan.course==3&&drivePlan.period==DayPart.Dusk&&drivePlan.sky==Sky.Dynamic,"drive setup preserved");
            Back();yield return WaitFrames(10);
        }
    }
}
