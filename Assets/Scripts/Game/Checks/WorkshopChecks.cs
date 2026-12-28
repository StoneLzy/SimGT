using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        bool injectCursor,injectedCompare,injectedPress;
        Vector2 cursorLocation;
        void TestPoint(float x,float y,bool tap=false){
            injectCursor=true;cursorLocation=new Vector2(x,y);injectedPress=tap;
        }
        void InjectMenu(){
            controls.press=injectedPress;injectedPress=false;
            controls.drag=controls.accept=controls.released=false;
            controls.pointed=true;controls.pointer=cursorLocation;controls.rank=injectedCompare;
        }
        static float CategoryX(int index)=>55+(index+.5f)*633/Parts.Length;
        void CheckWorkshopPrompt(string origin){
            Verify(page==Page.Confirm&&confirmFrom==Page.Parts&&bench!=null&&bench.Dirty&&
                question=="保存改装方案？"&&!string.IsNullOrWhiteSpace(details)&&
                yesText=="保存并离开"&&agreement!=null&&discard!=null&&old.Count==3,
                "three labelled workshop choices from "+origin);
        }
        IEnumerator PartFilm(){
            ChangeCar(5);Visit(3);yield return WaitPage(Page.Parts);
            TestPoint(869,298);
            string path=Path.Combine(inspectionOutput,"Workshop");
            Directory.CreateDirectory(path);
            var wait=new WaitForEndOfFrame();
            for(int j=0;j<954;j++){
                switch(j){
                    case 49:TestPoint(305,328);break;
                    case 84:TestPoint(596,318);break;
                    case 111:TestPoint(596,318,true);break;
                    case 116:TestPoint(323,689);break;
                    case 141:TestPoint(601,689);break;
                    case 180:TestPoint(601,689,true);break;
                    case 197:TestPoint(869,298);injectedCompare=true;break;
                    case 235:injectedCompare=false;break;
                    case 259:TestPoint(CategoryX(4),198,true);break;
                    case 311:TestPoint(578,398,true);break;
                    case 349:TestPoint(578,398,true);break;
                    case 393:TestPoint(CategoryX(5),198,true);break;
                    case 445:TestPoint(393,371,true);break;
                    case 477:TestPoint(331,732,true);break;
                    case 537:TestPoint(CategoryX(6),198,true);break;
                    case 585:TestPoint(258,548);break;
                    case 617:TestPoint(336,548,true);break;
                    case 650:TestPoint(258,366,true);break;
                    case 687:TestPoint(CategoryX(7),198,true);break;
                    case 741:TestPoint(536,345,true);break;
                    case 777:TestPoint(909,382);injectedCompare=true;break;
                    case 824:injectedCompare=false;break;
                    case 879:TestPoint(573,932,true);break;
                }
                yield return null;yield return wait;
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(path,j.ToString("D5")+".jpg"),shot.EncodeToJPG(97));
                VFX.Drop(shot);
            }
            Verify(!bench.Dirty&&pilot.Tune.turbo==3&&pilot.Tune.rims==2&&pilot.Tune.wing==2&&pilot.Tune.paint==3&&pilot.Tune.stripes==5,"recorded workshop choices persisted");
            injectCursor=false;
        }
        IEnumerator WorkshopCheck(){
            ChangeCar(5);Visit(3);yield return WaitPage(Page.Parts);
            TestPoint(884,302);
            var original=pilot.Tune.Copy();
            yield return Expose("Engine",43);
            for(int slot=0;slot<8;slot++){
                TestPoint(141+slot%4*152,311+slot/4*135,true);
                yield return WaitFrames(2);
                TestPoint(141+(slot+1)%4*152,441);
                yield return WaitFrames(2);
                Verify(motorItem==slot,"powertrain click survives pointer crossing row "+slot);
            }
            TestPoint(594,310,true);yield return WaitFrames(3);
            TestPoint(606,686);
            yield return Expose("Turbo",18);
            Verify(spec.hp>Current.hp*1.31f&&bench.Edit.turbo==0&&pilot.Tune.turbo==0,"hover turbo stays off draft and save");
            TestPoint(606,686,true);yield return WaitFrames(4);
            Verify(bench.Edit.turbo==3&&pilot.Tune.turbo==0,"stage turbo only");
            TestPoint(930,310);injectedCompare=true;
            yield return Expose("Original",19);
            Verify(spec.hp==Current.hp&&bench.Edit.turbo==3,"baseline under held compare");
            injectedCompare=false;
            yield return WaitFrames(6);
            Verify(spec.hp>Current.hp*1.31f,"compare released restores staged vehicle");
            var copy=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));
            copy.Validate();
            Verify(WorkshopSession.Same(original,copy.Tune),"profile snapshot cannot leak pending parts");
            for(int i=1;i<Parts.Length;i++){
                TestPoint(CategoryX(i),188,true);
                yield return WaitFrames(3);
                Verify(partTab==i,"workshop tab "+i);
                if(i==4){
                    var kit=bench.Edit.Copy();kit.wing=2;kit.splitter=1;bench.Set(kit);
                }
                if(i==5){TestPoint(393,371,true);yield return WaitFrames(4);}
                if(i==6){TestPoint(111,684,true);yield return WaitFrames(4);}
                if(i==7){TestPoint(540,344,true);yield return WaitFrames(4);}
                TestPoint(908,361);
                yield return Expose(Parts[i],41);
            }
            Verify(bench.Edit.rims==2&&bench.Edit.paint==16&&bench.Edit.stripes==5,"rims paint and livery staged by input");
            var applied=bench.Edit.Copy();
            bench.Duplicate(2);bench.Reset();bench.Undo();
            Verify(WorkshopSession.Same(bench.Edit,applied)&&bench.active==2,"copy and undo factory reset");
            bench.Undo();Verify(bench.active==0&&WorkshopSession.Same(bench.Edit,applied),"undo duplicate");
            TestPoint(303,928,true);yield return Expose("Unsaved",24);
            CheckWorkshopPrompt("home");
            var draft=bench;
            TestPoint(668,637,true);yield return WaitFrames(22);
            Verify(page==Page.Parts&&bench==draft&&WorkshopSession.Same(bench.Edit,applied)&&
                agreement==null&&discard==null,"continue keeps all changes in the same draft");
            // The two-button copy dialog must not affect a later exit.
            TestPoint(464,131,true);yield return WaitFrames(21);
            Verify(page==Page.Confirm&&discard==null&&old.Count==2&&yesText=="复制方案","copy confirmation isolated");
            Back();yield return WaitFrames(22);
            Verify(page==Page.Parts&&bench==draft&&bench.active==0,"cancel copy, preserve active slot");
            Back();yield return WaitFrames(21);
            CheckWorkshopPrompt("after copy");
            TestPoint(918,634,true);yield return WaitPage(Page.Home);
            Verify(WorkshopSession.Same(original,pilot.Tune),"cancel leaves original intact");
            yield return WaitFrames(36);
            Visit(6);yield return WaitPage(Page.Parts);yield return WaitFrames(22);
            bench.Set(applied);
            TestPoint(545,927,true);yield return WaitFrames(7);
            Verify(WorkshopSession.Same(applied,pilot.Tune)&&!bench.Dirty,"save commits active slot");
            Back();yield return WaitPage(Page.Home);
            Verify(WorkshopSession.Same(applied,spec.setup)&&bench==null,"clean exit bypasses prompt");
            yield return WaitFrames(30);
            // Seed an unrelated prompt to catch accidental reuse of its title,
            // callback or origin if another confirmation was opened first.
            bool ranWrongAction=false;
            RequestConfirmation("退出游戏","保存方案","保存并退出",()=>ranWrongAction=true);
            yield return WaitFrames(18);Back();yield return WaitFrames(20);
            Change(Page.Garage);yield return WaitFrames(24);
            ChangePart(0);Change(Page.Parts);yield return WaitFrames(21);
            var next=pilot.Tune.Copy();next.paint=(next.paint+7)%Colours.Length;
            bench.Set(next);Back();yield return Expose("SaveFromGarage",23);
            CheckWorkshopPrompt("garage");
            TestPoint(1215,636,true);yield return WaitPage(Page.Garage,36);
            Verify(!ranWrongAction&&bench==null&&WorkshopSession.Same(next,pilot.Tune)&&
                agreement==null&&discard==null,"save & leave commits exactly one garage setup");
            if(page!=Page.Garage)yield break;
            Change(Page.Cup);FocusCup(1);SetCupEntry(21);
            CupWorkshop();yield return WaitFrames(24);
            var cupOriginal=pilot.Tune.Copy();
            var entry=cupOriginal.Copy();entry.paint=(entry.paint+1)%Colours.Length;
            bench.Set(entry);Back();yield return WaitFrames(21);
            CheckWorkshopPrompt("cup");
            Back();yield return WaitFrames(24);
            Verify(page==Page.Parts&&WorkshopSession.Same(entry,bench.Edit),"back from prompt resumes editing");
            Back();yield return WaitFrames(23);
            TestPoint(918,634,true);yield return WaitPage(Page.Cup,45);
            Verify(bench==null&&WorkshopSession.Same(cupOriginal,pilot.Tune)&&discard==null,"discard returns to original cup entry");
            injectCursor=false;
        }
    }
}
