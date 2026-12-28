using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // All edits are inspection-only. Each driving shot is printed from
        // the race tape, including the actual wheel, surface and engine mix.
        IEnumerator ClubRoadPrints(){
            if(!Pilot.Trial||!inspecting)yield break;
            if(reelGroups.Contains("portrait")){yield return PortraitChecks();yield break;}
            reelGroup="club";
            director.BroadcastSeed=0;
            foreach(var shot in new[]{
                ("Kenmeri",2,"Kenmeri",0,DayPart.Morning,Sky.Day,Viewpoint.Free,6.4f,366,148f,3.6f,1.17f,47f),
                ("Yaris",4,"Yaris",3,DayPart.Noon,Sky.Day,Viewpoint.Free,11.2f,246,-141f,4f,1.11f,23f),
                ("GRYaris",4,"GRYaris",0,DayPart.Morning,Sky.Day,Viewpoint.Free,9.7f,362,-142f,3.6f,1.095f,29f),
                ("GRYarisBend",0,"GRYaris",0,DayPart.Noon,Sky.Day,Viewpoint.Trackside,6.5f,381,0f,0f,1f,0f),
                ("Supra",3,"Supra",-1,DayPart.Noon,Sky.Day,Viewpoint.Free,13.42f,394,38f,2f,1.09f,-55f),
                ("Altezza",10,"Altezza",-1,DayPart.Dusk,Sky.Day,Viewpoint.Free,10.3f,366,-122f,2.5f,1.12f,-41f),
                ("AMGGT",6,"AMGGT",5,DayPart.Noon,Sky.Day,Viewpoint.Free,16.4f,384,135f,3f,1.065f,37f),
                ("LC500",9,"LC500",0,DayPart.Dusk,Sky.Day,Viewpoint.Free,12.93f,356,122f,1.8f,1.15f,24f),
                ("RaceStart",5,"MustangGT3",0,DayPart.Morning,Sky.Day,Viewpoint.Trackside,1.35f,422,0f,0f,1f,0f),
                ("GridPass",6,"M4GT3",0,DayPart.Morning,Sky.Day,Viewpoint.Chase,18.2f,388,0f,0f,1f,0f),
                ("Ferrari",8,"FerrariGT3",0,DayPart.Noon,Sky.Day,Viewpoint.Free,9.51f,360,16f,1.15f,1.19f,38f),
                ("Banking",12,"CorvetteGT3",0,DayPart.Dusk,Sky.Day,Viewpoint.Free,15.4f,408,-32f,2.7f,1.225f,38f),
                ("OnOval",12,"M4GT3",0,DayPart.Noon,Sky.Day,Viewpoint.Trackside,17.9f,414,0f,0f,1f,0f),
                ("NightRain",10,"Trueno",0,DayPart.Night,Sky.Storm,Viewpoint.Trackside,5.47f,420,0f,0f,1f,0f),
                ("WetChase",10,"R35",7,DayPart.Night,Sky.Storm,Viewpoint.Chase,11.28f,375,0f,0f,1f,0f),
                ("WetCabin",3,"R35",7,DayPart.Morning,Sky.Storm,Viewpoint.Cockpit,5.35f,372,0f,0f,1f,0f),
                ("NightCity",10,"R34",3,DayPart.Night,Sky.Day,Viewpoint.Free,50.23f,412,25f,1.1f,1.07f,-23f),
                ("Sunset",3,"SupraGT300",0,DayPart.Dusk,Sky.Day,Viewpoint.Trackside,11.2f,428,0f,0f,1f,0f),
                ("Coast",11,"GT3RS",3,DayPart.Morning,Sky.Day,Viewpoint.Free,22.4f,410,129f,4f,1.21f,-32f)
            }){
                var (label,course,key,paint,time,weather,angle,start,frames,yaw,tilt,zoom,arc)=shot;
                if(reelGroups.Count>0&&!reelCuts.ContainsKey(reelGroup+"/"+label))continue;
                int car=Array.FindIndex(Model.All,m=>m.file==key);
                if(car<0)throw new InvalidOperationException(key);
                ChangeCar(car);
                pilot.garage[pilot.SlotIndex]=paint<0?Coachbuilder.Make(car):Setup.Factory(car);
                if(paint>=0)pilot.Tune.paint=paint;
                Refresh();
                pilot.plan=new WeekendPlan{laps=3,course=course,grid=8,level=3,
                    mode=Discipline.Sprint,sky=weather,period=time};
                inspectionDt=.25f;
                StartWeekend(true);
                yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(page==Page.Run&&(!started||race.time<start+frames*PrintStep+3))yield return null;
                if(page!=Page.Run){Verify(false,label+" drive");yield break;}
                Change(Page.Pause);StartReplay();play=false;
                yield return ReelShot(label,angle,start,frames,yaw,tilt,zoom,arc);
                Back();yield return ReturnToClub();
            }
            Verify(reelCuts.Count==0,"club cuts printed");
        }

        // Keep the UI timeline at exactly the same cadence as the car shots.
        IEnumerator ClubExhibit(){
            if(!Pilot.Trial||!inspecting)yield break;
            if(reelGroups.Contains("story")){
                yield return DeliveryFilm();
                yield return AcademyFilm();
                Verify(reelCuts.Count==0,"all story scenes captured");yield break;
            }
            if(reelGroups.Contains("pedals")){yield return PedalComparison();yield break;}
            recordingReel=true;
            inspectionDt=PrintStep;
            var ready=new WaitForEndOfFrame();
            IEnumerator Scene(string key,int n,Action<int> move=null,bool track=false){
                string dest=Path.Combine(inspectionOutput,key);
                Directory.CreateDirectory(dest);
                if(track)OpenReelSound();
                for(int i=0;i<n;i++){
                    move?.Invoke(i);
                    yield return null;yield return ready;
                    if(track)mixCapture.Print(sound.motor);
                    var image=ScreenCapture.CaptureScreenshotAsTexture();
                    try{File.WriteAllBytes(Path.Combine(dest,i.ToString("D5")+".jpg"),image.EncodeToJPG(98));}
                    finally{VFX.Drop(image);}
                }
                if(track){
                    sound.FilmPrint(false);
                    Verify(mixCapture.Finish(inspectionOutput,key)&&mixCapture.Count==n*1600,key+" live stereo");
                }
                File.WriteAllText(Path.Combine(inspectionOutput,key+".done"),n.ToString());
                yield return null;
            }
            pilot.UnlockMissingModels();
            if(reelCuts.Remove("profile/Plate")){
                // Use the live profile editor, including its normal plate layout,
                // font and model-specific mounting point. No user save is made.
                int slot=Array.FindIndex(Model.All,m=>m.file=="E36");
                ChangeCar(slot);
                pilot.garage[pilot.SlotIndex]=Setup.Factory(slot);
                Refresh();
                OpenProfile();
                yield return WaitFrames(25);
                BeginPlate();
                plateDraft=new Registration{style=0,text="M3-94"};
                plateNew=true;plateAngle=-13;plateZoom=1.08f;
                yield return WaitFrames(26);
                const string serial="SIM-GT";
                int visited=0;
                yield return Scene("Plate",246,i=>{
                    float u=SMath.Smooth(Mathf.InverseLerp(4,242,i));
                    plateAngle=Mathf.Lerp(-13,8,u);
                    plateZoom=Mathf.Lerp(1.08f,.81f,u);
                    int frame=i-18, k=frame-13;
                    if(k>=0&&k%8==0&&k/8<serial.Length){
                        // Selecting a new style highlights the whole number.
                        int c=k/8;
                        SetPlateText(plateNew?serial.Substring(0,c+1):serial[c].ToString());
                    }
                    if(frame==33||frame>=72&&frame<=186&&(frame-72)%19==0){
                        NextRegistration(1);
                        // Respect each format's alphabet and number length.
                        switch(plateDraft.style){
                            case 2:SetPlateText("A036GT");break;
                            case 3:SetPlateText("AD036GT");break;
                            case 4:SetPlateText("3686");break;
                            case 5:SetPlateText(serial);break;
                        }
                    }
                    visited|=1<<plateDraft.style;
                });
                Verify(visited==(1<<Registration.Options.Length)-1,"all plate finishes and original");
                Verify(plateOpen&&plateDraft.text==serial&&plateDraft.style==0&&
                    display.registration.Equals(plateDraft)&&display.plateRenderer.enabled,
                    "E36 registration matches the road shot");
                FinishPlate(true);
                Verify(outfit.plate.text==serial&&outfit.plate.style==0,"personal plate applied");
                CloseProfile(false);
                recordingReel=false;
                yield break;
            }
            ChangeCar(Array.FindIndex(Model.All,m=>m.file=="GRYaris"));
            OpenTitle();
            for(int j=0;j<160&&opening&&!openingHadFrame;j++)yield return null;
            Verify(openingHadFrame&&!openingPoster,"live title print");
            if(reelCuts.Remove("title/coda")){
                // Capture the same unattended title a player sees on launch.
                int errors=0;
                yield return Scene("Title",348,i=>{
                    if(!opening||openingTail>=0)errors++;
                });
                Debug.Log($"TITLE CODA t={openingTime:F4} lost={errors}");
                Verify(opening&&openingTail<0&&errors==0&&openingTime>5.65f,"complete prologue and start pulse");
                inspectionDt=PrintStep;recordingReel=false;
                yield break;
            }
            yield return Scene("Title",350,i=>{if(i==251)LeaveTitle();});
            Change(Page.Garage,3);
            yield return WaitFrames(31);
            yield return Scene("Collection",290,i=>{
                if(i==53)OpenGarageIndex();
                if(i==165&&InGarageIndex)casePage=Roll(casePage,1,CasePages);
            });
            if(InGarageIndex)Back();
            Change(Page.Home);
            OpenDealer();
            yield return WaitFrames(24);
            yield return Scene("Dealer",242,i=>{
                if(i==96||i==179)BrowseStock(1);
            });
            Back();Change(Page.Home);
            ChangeCar(Array.FindIndex(Model.All,m=>m.file=="Altezza"));
            OpenSalonFromMap();rotate=false;
            yield return WaitFrames(40);
            yield return Scene("Salon",330,i=>{
                if(i==115)CompareEdition(true);
                if(i==195)CompareEdition(false);
                director.azimuth=52f-31f*SMath.Smooth(i/329f);
            });
            Back();Change(Page.Home);
            OpenSettings();optionTab=0;selected=7;
            yield return Scene("Assist",418,i=>{
                if(i==42)pilot.aids.corner=2;
                if(i==95){selected=8;pilot.aids.slowing=2;}
                if(i==163){optionTab=2;selected=3;}
                if(i==246)pilot.guideStyle=1;
                if(i==309){optionTab=5;selected=6;}
            });
            Back();Change(Page.Home);
            pilot.view=0;pilot.guide=pilot.brakeArea=true;
            pilot.guideStyle=0;pilot.brakeLine=pilot.goldGuide=false;
            pilot.aids=Instructor.Controls;
            ChangeCar(1);
            pilot.plan=new WeekendPlan{course=3,mode=Discipline.Free,sky=Sky.Day,period=DayPart.Noon};
            Change(Page.Races,1);
            yield return Scene("Free",175);
            StartWeekend();yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            instructor=new Instructor(Machine,Instructor.Skill(2),level:2);
            inspectionDt=.08333f;
            while(page==Page.Run&&Machine.s<364f&&race.time<38f)yield return null;
            inspectionDt=PrintStep;
            int line=0,zone=0;
            yield return Scene("Guide",580,i=>{
                if(effects.DrawingLine)line++;
                if(effects.Marking)zone++;
            },true);
            Debug.Log($"ROAD GUIDE line={line} zone={zone} station={Machine.s:F1}");
            instructor=null;
            Change(Page.Pause);yield return ReturnToClub();
            Change(Page.Home);
            pilot.guide=false;ChangeCar(2);
            pilot.plan=new WeekendPlan{mode=Discipline.Sprint,course=2,sky=Sky.Day,period=DayPart.Morning,
                level=3,laps=2,grid=8,directing=true};
            inspectionDt=.12f;
            StartWeekend();yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            while(page==Page.Run&&(!started||race.time<1.7f))yield return null;
            inspectionDt=PrintStep;
            Verify(race.directing,"pit wall on air");
            yield return Scene("Team",460,i=>{
                if(i==65)SendTeam(2);
            },true);
            Change(Page.Pause);yield return ReturnToClub();
            Change(Page.Home);
            OpenAcademy();SetLesson(0);selected=6;
            yield return Scene("Academy",300,i=>{
                if(i==97)SetLesson(14);
                if(i==191)SetLesson(49);
            });
            SetLesson(0);StartLesson(0);
            yield return WaitPage(Page.Run,1500);
            if(page!=Page.Run)yield break;
            inspectionDt=.1f;
            for(int i=0;i<128&&!started;i++)yield return null;
            attempt=new LessonRun(exercise);
            race.time=Goals.At(3)-.038f;
            Machine.Reset(exercise.finish+.32f,0,0);
            attempt.Sample(race,exercise.finish-.01f,StudyLimit);
            inspectionDt=PrintStep;
            CompleteStudy();
            Verify(attempt.Valid&&response.rank==3,"gold ceremony print");
            yield return Scene("Gold",240);
            yield return ReturnToClub();
        }
    }
}
