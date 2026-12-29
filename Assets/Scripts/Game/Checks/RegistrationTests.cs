using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Explicit allow-list: a missing bracket on any other model must fail.
        static bool RaceNumbersOnly(string key)=>key is "Mazda787B" or "Ferrari499P" or "Porsche963";

        // Record both ends even on cars with a single bracket. Looking only
        // at the configured mounts misses displaced and baked-in donor tags.
        IEnumerator PlateStudy(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.exposure=100;pilot.speedBlur=false;pilot.art=0;
            detailFrom=Page.Dealer;Change(Page.Showcase);rotate=false;hidden=true;
            garageSlide=0;rig.film.fixedMeter=true;
            var sample=new Registration{style=1,text="SIM-GT"};
            for(int i=0;i<Model.All.Length;i++){
                if(!IncludeTestModel(i))continue;
                ChangeCar(i);display.Fit(Setup.Factory(i));display.Pose(CarPose.Static(Current));
                var sites=RoadCar.PlateSites(Current.file);
                bool unplated=RaceNumbersOnly(Current.file);
                Verify(unplated?sites.tail.w==0&&sites.nose.w==0:sites.tail.w>.13f,"registration brackets "+Current.file);
                foreach(bool front in new[]{false,true}){
                    var bracket=front?sites.nose:sites.tail;
                    director.azimuth=front?0:180;
                    director.elevation=3f;director.radius=3.5f;
                    director.feature=new Vector3(0,Mathf.Clamp(bracket.centre.y,.38f,.72f)-.692f,
                        (front?1:-1)*(Current.length*.5f-.33f));
                    director.Cut();director.Studio(display,0,0,false,true);
                    string key=Current.file+(front?"-Nose":"-Tail");
                    bool TagsAcrossViews(bool factory){
                        bool correct=display.CorrectTags(factory);
                        foreach(float resolution in new[]{800f,260f,91f,30f}){
                            display.CaptureMesh(display.hull.position+Vector3.forward*4,resolution);
                            correct&=display.CorrectTags(factory);
                        }
                        display.PrimaryMesh();
                        return correct&&display.CorrectTags(factory);
                    }
                    display.Register(new Registration{style=Registration.Factory});
                    yield return Expose(key+"-Factory",10);
                    Verify(TagsAcrossViews(true),"original tag only "+key);
                    display.Register(sample);rig.film.edges.Cut();
                    yield return Expose(key+"-Custom",8);
                    if(unplated)Verify(TagsAcrossViews(true)&&display.registration.style==Registration.Factory&&
                        !display.plateRenderer,"untouched race numbers "+key);
                    else Verify(TagsAcrossViews(false)&&display.registration.Equals(sample),
                        "custom registration "+key);
                }
            }
            director.feature=Vector3.zero;rig.film.fixedMeter=false;
        }

        IEnumerator RegistrationTests(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            // Load the shipped atlas through the same stamper as the in-game plates.
            Texture2D stamp=null;
            foreach(float aspect in new[]{2.04f,3.62f}){
                PlateStamp.Print(ref stamp,new Registration{style=0,text="I"},aspect);
                var colour=stamp.GetPixels32();
                int WidthAt(int row){
                    int count=0;
                    for(int x=stamp.width/2-52;x<stamp.width/2+52;x++)
                        if(colour[row*stamp.width+x].r<125)count++;
                    return count;
                }
                int centre=stamp.height/2,span=aspect<2.86f?40:50;
                int stem=WidthAt(centre);
                Verify(stem>=16&&WidthAt(centre+span)>2*stem&&WidthAt(centre-span)>2*stem,
                    $"registration I keeps cap and foot at aspect {aspect}");
            }
            VFX.Drop(stamp);
            var old=JsonUtility.FromJson<Pilot>("{\"version\":9,\"card\":{\"name\":\"森川\",\"number\":24}}");
            old.Validate();
            Verify(old.card.name=="森川"&&old.card.plate.CanUse,"legacy driver and default number plate");
            var corrupted=new Registration{style=-6,region=654,text="Ａｂ４９099-5$"};
            corrupted.Validate();
            Verify(corrupted.text=="AB49099-"&&corrupted.style==0,"bound unsupported and wide characters");
            ChangeCar(5);OpenProfile();
            yield return Expose("Profile",24);
            TestPoint(1383,896,true);yield return WaitFrames(6);
            Verify(plateOpen,"open registration from profile");
            TestPoint(58,97);injectCursor=false;
            if(!plateOpen)yield break;
            for(int i=0;i<Registration.Options.Length;i++){
                plateDraft=new Registration{style=i,region=2,text=i switch{
                    2=>"B705GT",3=>"AD12345",4=>"718",6=>"CIRCUIT",_=>"GT-350"}};
                plateDraft.Validate();
                yield return Expose("Style-"+i,7);
                Verify(display.plateRenderer&&display.plateRenderer.enabled==(i!=Registration.Factory),"select style "+i);
            }
            Back();yield return WaitFrames(5);
            Verify(!plateOpen&&page==Page.Profile&&outfit.plate.Equals(pilot.card.plate),"cancel without profile mutation");
            BeginPlate();plateDraft=new Registration{style=2,region=0,text=""};plateNew=true;
            SetPlateText("ａ３５０ＧＴ");yield return WaitFrames(4);
            Verify(plateDraft.text=="A350GT"&&plateDraft.CanUse,"serial filtered and complete");
            FinishPlate(true);CloseProfile(true);yield return WaitFrames(12);
            var saved=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));saved.Validate();
            Verify(saved.card.plate.Equals(pilot.card.plate)&&display.registration.Equals(saved.card.plate),"profile persists plate");
            string savedId=pilot.card.plate.text;
            for(int k=0;k<Model.All.Length;k++){
                if(!IncludeTestModel(k))continue;
                ChangeCar(k);OpenProfile();BeginPlate();
                var points=RoadCar.PlateSites(display.model.file);
                yield return Expose("Rear-"+k,9);
                if(RaceNumbersOnly(display.model.file))
                    Verify(points.tail.w==0&&points.nose.w==0&&plateOpen&&!display.plateRenderer&&
                        display.CorrectTags(true)&&plateDraft.text==savedId,"profile and race numbers "+display.model.file);
                else Verify(points.tail.w>.13f&&display.plateRenderer&&display.registration.text==savedId&&
                    display.plateRenderer.enabled&&display.plateRenderer.transform.parent==display.hull,"rear "+display.model.file);
                if(points.nose.w>0){
                    plateNose=true;yield return Expose("Front-"+k,6);
                    Verify(points.nose.normal.z>.76f&&points.tail.normal.z<-.76f,"facing "+display.model.file);
                }
                FinishPlate(false);CloseProfile(false);
                yield return WaitFrames(1);
            }
            ChangeCar(2);
            pilot.plan=new WeekendPlan{course=2,sky=Sky.Day,period=DayPart.Noon,grid=8,laps=2};
            pilot.view=0;StartWeekend(true);yield return WaitPage(Page.Run);
            var ids=new HashSet<string>();
            for(int i=0;i<race.field.Length;i++){
                var car=cars[i];
                if(RaceNumbersOnly(car.model.file))Verify(!car.plateRenderer&&car.CorrectTags(true),"grid race numbers "+i);
                else Verify(car.CorrectTags(false)&&ids.Add(car.registration.text),"registration on grid "+i);
            }
            inspectionDt=.19f;while(!started||race.time<6.4f)yield return null;
            yield return Expose("Run",4);
            Change(Page.Pause);StartReplay();hidden=true;Scrub(3.41f);
            yield return Expose("Replay",12);
            Verify(cars[0].registration.text==savedId&&cars[0].plateRenderer.enabled,"personal plate in instant replay");
        }
    }
}
