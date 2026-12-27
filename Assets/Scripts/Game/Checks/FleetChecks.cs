using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        bool IncludeTestModel(int id){
            var list=Environment.GetEnvironmentVariable("SIMGT_TEST_MODELS");
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-simModels");
            if(i>=0&&i+1<args.Length)list=args[i+1];
            return string.IsNullOrEmpty(list)||Array.IndexOf(list.Split(','),Model.All[id].file)>=0;
        }
        // Exercise the same delivery, setup validation, preview, serialization,
        // mesh switching and on-track code paths as a player. Trial profile only.
        IEnumerator CheckMotorPool(){
            if(!Pilot.Trial)throw new InvalidOperationException("Inspection profile required");
            pilot.quality=3;rig.SetQuality(3);inspectionDt=1/60f;
            var old=new Pilot{catalogue=6,slots=new int[7],driven=new float[7],registered=new bool[6],
                deliveries=new[]{2},vin=1,car=2,garage=new Setup[21],version=7};
            old.registered[2]=true;old.slots[6]=1;old.driven[6]=4721.5f;
            for(int i=0;i<21;i++)old.garage[i]=Setup.Factory(i<18?i/3:2);
            old.garage[19].paint=22;old.garage[19].ride=-27;
            old.Validate();old.Validate();
            Verify(old.Tune.ride==-27&&old.Tune.paint==22&&old.Slot==1&&old.vin==1&&
                   old.garage[18].car==6&&old.driven[old.Parked]==4721.5f,"1.8 duplicate VIN and tune migration");
            pilot.credits=100000000;
            for(int id=MotorPool.First;id<Model.All.Length;id++){
                if(!IncludeTestModel(id))continue;
                var m=Model.All[id];OpenDealer();PreviewStock(id,1);
                yield return Expose("Offer-"+m.file,43);
                Verify(display.model==m&&Profile(id)&&spec.model==m,"thumbnail and delivery preview "+m.file);
                var baseTune=Setup.Factory(id);var a=new Spec(baseTune);
                var credits=pilot.credits;
                CollectVehicle();
                Verify(page==Page.Garage&&Tune.car==id&&pilot.credits==credits-ShowroomStock.Price(id),"order "+m.file);
                var shop=new WorkshopSession(pilot);
                var b=baseTune.Copy();b.Preset(2);b.ecu=2;b.cooling=2;b.intake=2;b.exhaust=2;b.weight=2;
                b.turbo=1;b.brakes=3;b.flywheel=2;b.paint=8;b.accent=5;b.stripes=2;b.tyre=2;
                b.rims=1+id%4;b.wing=2;b.splitter=1;b.ride=-22;b.lsd=41;b.damping=123;b.rimPaint=3;
                b.springF=119;b.camberF=24;b.pressureR=222;b.toeF=-6;b.arb=65;b.finalDrive=108;
                b.SetGear(m.Gears,97);b.NormaliseGears();
                shop.Switch(1);shop.Set(b);shop.Duplicate(2);shop.Reset();shop.Undo();
                Verify(WorkshopSession.Same(shop.Edit,b)&&WorkshopSession.Same(pilot.Tune,baseTune),"undo and isolated slots "+m.file);
                Verify(shop.Store(),"commit "+m.file);
                var loaded=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));loaded.Validate();
                Verify(loaded.Slot==2&&WorkshopSession.Same(loaded.Tune,b)&&
                    WorkshopSession.Same(loaded.Prepared(id,pilot.vin,0),baseTune)&&
                    WorkshopSession.Same(loaded.Prepared(id,pilot.vin,1),b),"reload ABC "+m.file);
                Refresh();
                Verify(spec.hp>a.hp&&spec.mass<a.mass&&spec.clA>a.clA&&spec.ratios[1]!=a.ratios[1],"parts affect mechanics "+m.file);
                int n=0;bool valid=true;
                foreach(Transform wheel in display.rollers){
                    bool forged=false;
                    foreach(Transform obj in wheel){
                        if(!obj.gameObject.activeSelf)continue;
                        if(obj.name.StartsWith("OEM"))valid=false;
                        if(obj.name.StartsWith("Rim"))forged=true;
                    }
                    if(forged)n++;
                }
                Verify(n==4&&valid&&display.hull.Find("Blade")?.gameObject.activeSelf==true&&
                    display.hull.Find("Splitter")?.gameObject.activeSelf==true,"replace all four wheels and aero "+m.file);
                director.azimuth=138;director.elevation=13;director.radius=7.67f;
                yield return Expose("Tuned-"+m.file,42);
                if(m.Electric){
                    Change(Page.Parts);yield return WaitPage(Page.Parts);
                    ChangePart(0);motorItem=2;yield return Expose("Electric-Parts",42);
                    ChangePart(3);yield return Expose("Electric-Ratio",42);
                    Change(Page.Garage);yield return WaitPage(Page.Garage);
                }
                pilot.plan=new WeekendPlan{course=0,sky=Sky.Day,period=DayPart.Morning,laps=2,grid=4};
                pilot.view=0;pilot.guide=false;
                StartWeekend(true);yield return WaitPage(Page.Run);
                inspectionDt=.151f;while(!started||race.time<6)yield return null;
                Verify(cars[0].model==m&&cars[0].setup.rims==b.rims&&Machine.spec.model==m&&
                       Machine.spec.setup.ride==b.ride&&Machine.Kmh>20,"on track with tuning "+m.file);
                inspectionDt=1/60f;
                yield return Expose("Start-"+m.file,9);
                if(m.hasKers){
                    Machine.Reset(race.road.length-289,0,154f/3.6f);
                    inspectionDt=1/60f;
                    yield return Expose("Energy-"+m.file,17);
                }
                Change(Page.Pause);yield return ReturnToClub();
            }
        }
    }
}
