using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator InviteChecks()
        {
            var before=new Pilot{version=9,seasons=new Series[13],finishes=new int[13],
                tour=new Series{cup=12,car=35,round=2,slot=1,level=3,startMode=2}};
            before.tour.history[0]=4;before.tour.history[1]=2;before.tour.points[0]=25;
            before.finishes[3]=1;before.finishes[12]=3;
            before.seasons[8]=new Series{cup=8,car=32,round=1,slot=2};
            before.seasons[8].points[0]=15;
            var restored=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(before));restored.Validate();
            Verify(restored.seasons.Length==Championship.All.Length&&restored.tour.cup==12&&
                restored.tour.car==35&&restored.tour.points[0]==25&&restored.tour.history[1]==2&&
                restored.tour.startMode==2&&restored.tour.round==2&&restored.finishes[3]==1&&
                restored.finishes[12]==3,"13-slot pilot keeps standings and start");
            restored.SelectCup(8);
            Verify(restored.tour.slot==2&&restored.tour.points[0]==15&&restored.tour.car==32,"other active season");
            Verify(Championship.All.Length<=cupNames.Length&&Championship.All.Length>=15,"visible invitation names");
            for(int k=Championship.ToyotaClub;k<Championship.All.Length;k++){
                restored.SelectCup(k);
                var g=restored.tour.Group;
                Verify(g.Invitation&&restored.tour.round==0&&restored.finishes[k]==0,"blank invitation "+k);
                var season=new Series{cup=k,car=g.models[2],round=2,registered=6};
                season.points[5]=28;
                restored.StoreCup(season);
                restored=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(restored));restored.Validate();
                var old=restored.tour;
                var grid=EntryList.Roster(old.car,k,old.Count);
                Verify(old.Count==6&&old.Plan().Count==6&&grid.Length==6&&grid[5]==g.models[5]&&
                    old.points[5]==28&&old.Position(5)==1,"locked six cars after update "+k);
            }
            restored.SelectCup(12);
            Verify(restored.tour.points[0]==25,"new seasons independent");
            pilot.view=0;pilot.guide=false;Change(Page.Cup);
            for(int k=Championship.ToyotaClub;k<Championship.All.Length;k++){
                FocusCup(k,true);
                var g=pilot.tour.Group;
                SetCupEntry(k==Championship.ToyotaClub?38:g.models[g.Count-1]);
                yield return Expose("Invite-"+k,42);
                Verify(CupCount==g.Count&&cupLine.Length==g.Count&&cupLine[0]==cupCar&&
                    cupLine.Distinct().Count()==g.Count&&cupLine.All(g.Allows),"complete field "+k);
                Debug.Log($"INVITE {k} {g.category} {cupCar} {cupTarget:F1} PP "+
                    string.Join(", ",cupLine.Select((id,i)=>Model.All[id].file+" "+fieldPP[i].ToString("F1"))));
                if(k==Championship.ToyotaClub){
                    float starter=cupTarget;SetCupEntry(39);yield return Expose("Invite-Supra",32);
                    Verify(cupTarget>starter+60&&cupLine[0]==39,"Yaris to Supra retunes challengers");
                }
                if(g.Count>6){
                    int chosen=cupCar;
                    pilot.StoreCup(new Series{cup=k,round=4,registered=6,car=g.models[2]});
                    FocusCup(k);yield return WaitFrames(3);
                    Verify(CupCount==6&&cupLine.Length==6&&ShowingResults,"old season field "+k);
                    FocusCup(k,true);SetCupEntry(chosen);yield return WaitFrames(3);
                    Verify(CupCount==g.Count&&cupLine.Length==g.Count&&!CupFixed,"full restart "+k);
                }
            }
            var expected=(int[])cupLine.Clone();
            var pp=(float[])fieldPP.Clone();
            OpenGrid();yield return Expose("Invite-Grid",35);
            Verify(gridPlan.Count==expected.Length&&gridCar.car==expected[0],"selected grid");
            gridPlan.startMode=2;gridPlan.directing=true;inspectionDt=.075f;
            EnterGrid();yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            var entries=race.field;
            Verify(race.rolling&&race.directing&&entries.Length==expected.Length,"rolling team race");
            for(int i=0;i<Math.Min(entries.Length,expected.Length);i++){
                var spec=entries[i].car.spec;
                Verify(spec.setup.car==expected[i]&&Mathf.Abs(spec.PP-pp[i])<.02f,"grid matches entry PP "+i);
            }
            while(page==Page.Run&&race.GreenClock<3)yield return null;
            inspectionDt=1f/60;
            yield return Expose("Invite-Start",18);
        }
    }
}
