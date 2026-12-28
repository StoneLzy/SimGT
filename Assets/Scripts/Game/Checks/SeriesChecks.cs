using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator ClubTitles(){
            pilot.quality=3;rig.SetQuality(3);pilot.view=0;pilot.guide=false;
            FramePacer.Set(60);
            ChangeCar(5);Change(Page.Cup);
            if(suite=="cupfilm"){yield return CupPreview();yield break;}
            if(suite=="cupclub"){
                // Start with a genuine nine-slot shape, including an
                // unfinished championship and a saved personal finish.
                var previous=new Pilot{version=9,seasons=new Series[9],finishes=new int[9],
                    tour=new Series{cup=8,round=2,car=33,slot=1,level=3}};
                previous.tour.points[0]=29;previous.finishes[7]=2;
                previous=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(previous));previous.Validate();
                Verify(previous.tour.cup==8&&previous.tour.round==2&&previous.tour.points[0]==29&&
                    previous.finishes[7]==2&&previous.seasons.Length==Championship.All.Length,"existing 9-cup progress");
                previous.SelectCup(9);
                Verify(previous.tour.round==0&&previous.tour.Group.Count==8&&
                    previous.tour.Group.tracks[0]==8&&previous.tour.Group.tracks[3]==7,"new championship is independent");
                previous.SelectCup(8);
                Verify(previous.tour.points[0]==29&&previous.tour.car==33,"previous cup retained after switch");
                for(int j=0;j<3;j++){
                    var p=new Pilot{version=8,plan=new WeekendPlan{level=j},tour=new Series{round=2,level=j,car=5}};
                    p.tour.points[0]=33;
                    p=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(p));p.Validate();
                    Debug.Log($"SEASON v{p.version} plan{p.plan.level} cup{p.tour.cup} round{p.tour.round} pts{p.tour.points[0]} level{p.tour.level} slot{p.tour.slot}");
                    Verify(p.version==Pilot.CurrentVersion&&p.plan.level==2*j&&p.tour.level==2*j&&p.tour.points[0]==33&&p.tour.round==2,"2.5 difficulty and points "+j);
                    p.SelectCup(1);p.StoreCup(new Series{cup=1,car=18,round=1,slot=1,level=3});
                    p.tour.points[0]=15;
                    p=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(p));p.Validate();
                    Debug.Log($"SEASON v{p.version} plan{p.plan.level} cup{p.tour.cup} round{p.tour.round} pts{p.tour.points[0]} level{p.tour.level} slot{p.tour.slot}");
                    Verify(p.tour.cup==1&&p.tour.round==1&&p.tour.points[0]==15&&p.tour.slot==1,"separate slot after reload "+j);
                    p.SelectCup(0);Verify(p.tour.points[0]==33,"return to open cup "+j);
                }
                for(int i=0;i<Championship.All.Length;i++){
                    FocusCup(i);yield return Expose("League-"+i,46);
                    Verify(cupBuild!=null&&cupLine.Length==pilot.tour.Count&&pilot.tour.Group.Allows(cupCar),"entrant selection "+i);
                    int was=cupCar;NextCupEntry(1);yield return WaitFrames(2);
                    Verify(cupCar!=was&&cupLine[0]==cupCar&&PrepareSeason().car==cupCar,"cycle entry "+i);
                }
                FocusCup(1);SetCupEntry(21);
                CupWorkshop();yield return WaitFrames(10);
                Verify(page==Page.Parts&&Tune.car==21&&bench.Current,"cup to workshop");
                Tune.tyre=8;Tune.weight=1;Refresh();
                Verify(StoreWork(),"save dedicated entry");CloseWorkshop();yield return Expose("League-Entry",38);
                Verify(page==Page.Cup&&cupCar==21&&cupBuild.setup.tyre==8&&cupBuild.setup.weight==1,"garage setup reaches grid");
                yield break;
            }
            FocusCup(1);SetCupEntry(19);pilot.plan.level=2;
            testDrive=default;assistCheck=true;inspectionDt=.62f;
            for(int j=0;j<4;j++){
                StartCup();yield return WaitPage(Page.Run,1800);
                Verify(race.field.Length==6&&Player.car.spec.setup.car==19&&race.difficulty==2,"round "+j+" entry list");
                while(!started&&page==Page.Run)yield return null;
                while(page==Page.Run&&race.time<4.5f)yield return null;
                if(j==0){inspectionDt=1f/60;yield return Expose("League-Pack",15);inspectionDt=.62f;}
                while(page==Page.Run&&race.time<1000)yield return null;
                Verify(page==Page.Finish,"flag "+j);
                if(page!=Page.Finish)break;
                for(int a=0;a<1000&&!scored;a++)yield return null;
                Verify(scored&&pilot.tour.round==j+1&&pilot.tour.points[0]>0&&pilot.tour.history[j]==Player.rank,"classification round "+j);
                if(j==0||j==3)yield return Expose("League-Result-"+j,48);
                yield return AfterSeason();
                yield return Expose("League-Standings-"+j,46);
                int pts=pilot.tour.points[0];FocusCup(4);yield return WaitFrames(2);FocusCup(1);
                Verify(pilot.tour.points[0]==pts&&pilot.tour.car==19&&pilot.tour.round==j+1,"independent cup "+j);
            }
            Verify(ShowingResults&&pilot.finishes[1]>=1&&pilot.finishes[1]<=6,"season best");
            assistCheck=false;testDrive=default;
        }
        IEnumerator CupPreview(){
            string folder=Path.Combine(inspectionOutput,"Season");Directory.CreateDirectory(folder);
            var wait=new WaitForEndOfFrame();int n=0;
            foreach(int id in new[]{1,3,7,8}){
                FocusCup(id);
                for(int j=0;j<132;j++){
                    if(j==69)NextCupEntry(1);
                    yield return null;yield return wait;
                    var image=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(folder,(n++).ToString("D5")+".jpg"),image.EncodeToJPG(94));
                    VFX.Drop(image);
                }
            }
        }
    }
}

