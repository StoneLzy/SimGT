using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Run only in an isolated inspection player via -simCheck -simSuite.
        IEnumerator EvolutionChecks(){
            if(!Pilot.Trial)yield break;
            int Id(string key)=>Array.FindIndex(Model.All,m=>m.file==key);
            int sx=Id("Altezza"),gt=Id("FerrariGT3"),wide=Id("Evo9Wide");
            int group=Array.IndexOf(Edition.Groups,Coachbuilder.AttackGroup);
            var attack=Edition.InGroup(sx,group);
            pilot.credits=50000000;pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.exposure=100;pilot.speedBlur=false;pilot.art=0;
            if(suite=="fleet44"||suite=="evo-cabin"||suite=="fleetmirrors"){
                bool mirrors=suite=="fleetmirrors";
                string requested=Environment.GetEnvironmentVariable("SIMGT_MIRROR_MODELS");
                var keys=mirrors?(string.IsNullOrEmpty(requested)?Array.ConvertAll(Model.All,m=>m.file):requested.Split(','))
                    :suite=="fleet44"?new[]{"Mazda787B","Ferrari499P","Porsche963","Z432","Z240","AZ1","Prius"}
                    :new[]{"Evo3","Evo9","EvoX","Evo9Wide","FerrariGT3"};
                foreach(var key in keys){
                    int id=Id(key);
                    var delivered=id==wide?Edition.For(wide,false).build.Copy():Setup.Factory(id);
                    if(id==gt)delivered.SelectTeamWrap(true);
                    pilot.plan=new WeekendPlan{laps=2,course=0,mode=Discipline.Sprint,level=2,sky=Sky.Day,period=DayPart.Noon};
                    pilot.registered[id]=true;
                    ChangeCar(id);pilot.garage[pilot.SlotIndex]=delivered;
                    pilot.tyreStock[pilot.Parked]|=1<<delivered.tyre;
                    pilot.view=3;inspectionDt=.10f;StartWeekend(true);
                    yield return WaitPage(Page.Run,1800);
                    if(page!=Page.Run)yield break;
                    for(int i=0;i<540&&(!started||race.time<1);i++)yield return null;
                    Verify(started&&Machine.spec.setup.car==id&&Machine.spec.setup.Team69==(id==gt),"race setup "+key);
                    inspectionDt=1f/60;hidden=mirrors;yield return Expose(key+"-Cabin",mirrors?6:12);
                    if(suite=="fleet44")Verify(rig.RearView&&rig.RearView.IsCreated(),"rear camera "+key);
                    if(!mirrors){
                        pilot.view=0;director.Cut();yield return Expose(key+"-Race",22);
                    }else{
                        Verify(rig.RearView&&rig.RearView.IsCreated(),"rear camera "+key);
                        hidden=false;
                    }
                    Change(Page.Pause);yield return ReturnToClub();
                }
                yield break;
            }
            if(suite=="evo-track"){
                pilot.plan=new WeekendPlan{laps=2,course=0,mode=Discipline.Sprint,level=2,sky=Sky.Day,period=DayPart.Dusk};
                ChangeCar(sx);pilot.garage[pilot.SlotIndex]=attack.build.Copy();
                pilot.tyreStock[pilot.Parked]|=1<<attack.build.tyre;
                inspectionDt=.125f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                for(int i=0;i<720&&(!started||race.time<5);i++)yield return null;
                Verify(started&&Machine.spec.setup.Built3S&&Machine.spec.PP>=700,"attack on track "+Machine.spec.PP);
                yield return Expose("Altezza-Race",2);yield break;
            }
            if(suite=="evolution"){
                var shelf=Array.Find(ShowroomCatalogue.brands[0],s=>s.title=="MITSUBISHI");
                Verify(shelf!=null&&shelf.Includes(Id("Evo3"))&&shelf.Includes(Id("Evo9"))&&shelf.Includes(Id("EvoX"))&&
                    !shelf.Includes(wide)&&!ShowroomCatalogue.all.Includes(wide),"dealer three road cars, widebody at tuner");
                Verify(attack.attack&&attack.spec.PP>=700&&attack.spec.hp>600&&attack.Bit==4,"attack PP "+attack.rating);
                Verify(!Setup.Factory(sx).Built3S&&!Edition.For(sx,false).build.Built3S&&!Edition.For(sx,true).build.Built3S,"factory, street and drift preserved");
                Verify(shelf.Matches(wide)&&Array.Exists(ShowroomCatalogue.classes,s=>s.title=="性能车"&&s.Matches(wide)),"garage includes the tuner widebody under Mitsubishi and performance");
                OpenDealer();DirectoryPage(1,0);yield return Expose("Asia",51);
                ApplyShelf(shelf);yield return WaitFrames(15);
                PreviewStock(Id("Evo9"),1);yield return Expose("Mitsubishi",36);
                OpenSalon();EnterCollection(group,wide);yield return Expose("Widebody",136);
                Verify(offer.car==wide&&offer.spec.setup.rims==0&&customShelf.Contains(sx),"two tuner offers and original deep dish wheels");
                ShowEdition(sx);yield return Expose("Shark",136);
                Verify(offer==attack&&catalogueCar.Built3S&&!compareFactory,"attack showcased");
                CompareEdition(true);Verify(!display.setup.Built3S,"comparison returns to OEM");
                CompareEdition(false);Verify(display.setup.Built3S,"comparison restores attack");
                var test=new Pilot{credits=10000000};
                test.Validate();
                foreach(var item in new[]{Edition.For(wide,false),Edition.For(sx,false),Edition.For(sx,true),attack}){
                    int price=test.Quote(item,true);
                    Verify(test.Purchase(item,true,price)&&test.Licensed(item)&&WorkshopSession.Same(item.build,test.Tune),"purchase "+item.portrait);
                    test=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(test));test.Validate();
                    Verify(test.Licensed(item)&&WorkshopSession.Same(item.build,test.Tune)&&test.Quote(item,false)==0,"reload "+item.portrait);
                }
                Verify(test.tunerRights[sx]==7&&new Spec(test.Tune).PP>=700,"independent licences and PP after reload");
                LeaveSalon();Change(Page.Home);ChangeCar(gt);
                pilot.registered[gt]=true;Change(Page.Parts);ChangePart(7);
                TestPoint(970,351);yield return WaitFrames(29);
                yield return DialogClick(510,772,14);TestPoint(971,350);yield return Expose("Livery",18);
                Verify(bench.Edit.Team69&&bench.Dirty&&display.setup.Team69,"select #69 in workshop");
                Verify(bench.Store()&&pilot.Tune.Team69,"store #69");
                var saved=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));saved.Validate();
                Verify(saved.Tune.Team69&&new Spec(saved.Tune).PP==new Spec(Setup.Factory(gt)).PP,"reload #69 without PP change");
                yield return DialogClick(193,772,8);TestPoint(970,351);yield return WaitFrames(9);
                Verify(!bench.Edit.Team69&&bench.Dirty&&!display.setup.Team69&&!StillWears(bench.Edit,pilot.Tune),"restore original wrap and refresh portrait");
                bench.Undo();Verify(bench.Edit.Team69,"undo wrap change");
                Change(Page.Home);
            }
            detailFrom=Page.Dealer;Change(Page.Showcase);rotate=false;hidden=true;
            garageSlide=0;rig.film.fixedMeter=true;
            foreach(string name in new[]{"Evo3","Evo9","EvoX","Evo9Wide","Altezza","FerrariGT3"}){
                int id=Id(name);var t=Setup.Factory(id);
                if(name=="Evo9Wide")t=Edition.For(id,false).build.Copy();
                if(id==sx)t=attack.build.Copy();
                if(id==gt)t.SelectTeamWrap(true);
                ChangeCar(id);pilot.garage[pilot.SlotIndex]=t.Copy();
                ShowPreview(t);display.Pose(CarPose.Static(Current));
                Verify(display.setup.car==id&&display.setup.Team69==(id==gt),"mounted "+name);
                Verify(display.CorrectTags(false),"custom number plate "+name);
                foreach(var shot in suite=="evo-detail"?new[]{"Front","Rear","Wheel","Lamp","Dark","Back","Side"}:new[]{"Front","Rear"}){
                    bool light=shot=="Dark"||shot=="Back";
                    SetDarkRoom(light);if(light)display.MoveLights(0);
                    director.feature=Vector3.zero;
                    director.azimuth=shot switch{"Rear"=>-145,"Back"=>171,"Side"=>86,"Lamp"=>30,"Wheel"=>65,"Dark"=>21,_=>38};
                    director.elevation=shot=="Side"?3:shot=="Dark"?4:shot=="Wheel"?3:7.4f;
                    director.radius=Current.length*(shot=="Side"?1.59f:1.46f);
                    if(shot=="Lamp"){director.feature=new Vector3(.51f,-.074f,Current.length*.43f);director.radius=2.48f;}
                    if(shot=="Wheel"){director.feature=new Vector3(Current.width*.415f,-.211f,Current.wheelbase*.5f-Current.BumperBias);director.radius=2.45f;}
                    director.Cut();director.Studio(display,0,0,false,true);
                    yield return Expose(name+"-"+shot,shot=="Front"||light?26:10);
                }
                SetDarkRoom(false);
            }
            director.feature=Vector3.zero;rig.film.fixedMeter=false;
        }
    }
}
