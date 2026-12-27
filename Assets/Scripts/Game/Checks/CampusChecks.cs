using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void CheckStock(){
            var customer=new Pilot();customer.Validate();
            int id=5;
            var model=Setup.Factory(id);model.paint=7;
            var original=customer.credits;
            Verify(customer.Order(model)&&customer.car==id&&customer.vin==0&&customer.credits==original-ShowroomStock.Price(id),"vehicle delivered");
            var saved=customer.credits;
            Verify(!customer.Order(model)&&customer.credits==saved&&customer.Copies(id)==1,"insufficient balance does not charge");
            customer.credits+=ShowroomStock.Price(id);
            customer.Tune.springF=121;
            model.paint=1;
            Verify(customer.Order(model)&&customer.Copies(id)==2&&customer.vin==1,"second copy has a separate identity");
            int serial=customer.vin;
            customer.slots[customer.Parked]=2;customer.Tune.springF=146;
            customer.driven[customer.Parked]=199.2f;
            customer=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(customer));customer.Validate();
            Verify(customer.vin==serial&&customer.Slot==2&&customer.Tune.paint==1&&customer.Tune.springF==146&&customer.driven[customer.Parked]>199,"separate setup, paint and distance survived save");
            customer.Select(id);
            Verify(customer.Tune.springF==121&&customer.Tune.paint==7&&customer.Slot==0&&customer.driven[customer.Parked]==0,"first vehicle unchanged");
            var oldSave=new Pilot{version=5,car=5,credits=0,history=new CourseRecord[120]};
            oldSave.slots[5]=2;oldSave.Tune.ride=-14;
            oldSave.history[119]=new CourseRecord{best=122.314f};
            oldSave.Validate();oldSave.Validate();
            Verify(oldSave.CollectionCount==6&&oldSave.Tune.ride==-14&&oldSave.Slot==2&&oldSave.history[119].best>122&&oldSave.credits>0,"legacy fleet retained");
        }
        IEnumerator CampusCheck(){
            CheckStock();
            keyboard=true;
            if(suite=="mapmotion"){
                inspectionDt=1f/60;
                var folder=Path.Combine(inspectionOutput,"Map");
                Directory.CreateDirectory(folder);
                var wait=new WaitForEndOfFrame();
                for(int j=0;j<655;j++){
                    int k=j switch{46=>4,109=>7,148=>2,398=>1,463=>5,506=>3,588=>6,_=>-1};
                    if(k>=0){keyboard=true;selected=k;ChooseStation(k);}
                    if(j==205)Visit(2);
                    if(j==294)PreviewStock(5);
                    if(j==342){catalogueCar.paint=3;ShowPreview(catalogueCar);}
                    if(j==365)Back();
                    if(j==563)Visit(3);
                    if(j==578)CancelTrip();
                    yield return null;yield return wait;
                    var image=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(folder,j.ToString("D5")+".jpg"),image.EncodeToJPG(97));VFX.Drop(image);
                }
                Verify(page==Page.Home&&!travelling&&place==6,"zoom, enter, return, interrupt, select");
                yield break;
            }
            foreach(int i in new[]{0,2,1,4,6,3,7,5}){
                selected=i;keyboard=true;ChooseStation(i);
                yield return Expose("Map-"+Stations[i],21);
                Visit(i);var dest=i switch{0=>Page.World,1=>Page.Garage,2=>Page.Dealer,3 or 6=>Page.Parts,4=>Page.Cup,5=>Page.Showcase,_=>Page.Archive};
                yield return WaitPage(dest);
                yield return Expose("In-"+Stations[i],31);
                if(dest==Page.Dealer){
                    PreviewStock(5);
                    yield return Expose("Shop-R35",28);
                    BuyCurrent();yield return Expose("Confirm",6);
                    Back();Verify(page==Page.Dealer&&pilot.car!=5,"cancel order");
                    BuyCurrent();agreement.Invoke();
                    yield return Expose("Delivered",20);
                    Verify(page==Page.Garage&&pilot.car==5&&pilot.Copies(5)==1,"purchase switches to new car");
                    collectionMode=1;
                    yield return Expose("Free",8);
                }
                Back();
                if(page==Page.Races)Back();
                yield return WaitPage(Page.Home);
                yield return WaitFrames(41);
            }
            Visit(0);yield return WaitFrames(3);Back();yield return WaitFrames(10);
            Verify(!travelling&&page==Page.Home,"interrupted flight");
        }
    }
}
