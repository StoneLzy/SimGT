using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator GarageIndexChecks(){
            if(!Pilot.Trial)yield break;
            pilot.credits=7891000;
            Verify(pilot.Order(Setup.Factory(2)),"initial Skyline");
            var tuned=Edition.For(2,false);
            Verify(pilot.Purchase(tuned,true, pilot.Quote(tuned,true)),"second Skyline with tuned order");
            int custom=pilot.Parked,serial=pilot.vin;
            Verify(serial>0&&CardRating(false,2)!=CardRating(false,custom),"same chassis retains two performance values");
            ChangeCar(2);collectionMode=1;Change(Page.Garage,3);
            yield return Expose("Garage",42);
            yield return DialogClick(1685,135);
            int expected=0;
            for(int row=0;row<pilot.slots.Length;row++){
                bool listed=!Model.All[pilot.ChassisOf(row)].TunerOnly||pilot.Owned(row);
                if(listed)expected++;
                Verify(caseRows.Contains(row)==listed,"garage eligibility for VIN row "+row);
            }
            Verify(InGarageIndex&&CasePages>2&&caseRows.Count==expected,"overview contains each available VIN exactly once");
            if(!InGarageIndex)yield break;
            yield return Expose("Index",14);
            int first=casePage;
            yield return DialogClick(1812,141);
            Verify(casePage==Roll(first,1,CasePages)&&pilot.Parked==2,"paging preserves car");
            yield return Expose("Index-Turn",14);
            yield return DialogClick(1287,139);
            Verify(caseTab==3,"open sorting");yield return Expose("Ordering",18);
            yield return DialogClick(614,326);
            Verify(caseOrder==1,"sort by current tune");
            for(int i=1;i<caseRows.Count;i++)if(rowBuilds[caseRows[i-1]].PP<rowBuilds[caseRows[i]].PP){
                Verify(false,"descending PP order");break;
            }
            yield return Expose("Index-PP",18);
            yield return DialogClick(616,136);
            yield return Expose("Marques",16);
            Verify(marqueSheet&&marqueSheet.width==marqueSheet.height&&marqueSheet.width>=512,"manufacturer sheet available");
            int found=0;
            foreach(var manufacturer in caseMakes){
                int cell=MarqueOf(manufacturer.title);
                if(cell<0)continue;
                Verify(cell<=16&&(found&(1<<cell))==0,"distinct maker badge "+manufacturer.title);
                found|=1<<cell;
            }
            Verify(found==0x1ffff&&MarqueOf("MITSUBISHI")==16,"sixteen atlas badges plus the IX MR badge");
            int n=1+caseMakes.FindIndex(b=>b.title=="NISSAN");
            yield return DialogClick(247+356.6f*(n%5),281+151*(n/5));
            Verify(caseMake?.title=="NISSAN"&&caseRows.Contains(2)&&caseRows.Contains(custom),"Nissan filter includes independent VINs");
            yield return DialogClick(142,136);
            Verify(caseScope==0&&caseRows.Count==pilot.Copies(2),"ownership and marque intersection");
            yield return Expose("Twins",18);
            yield return DialogClick(911,137);
            Verify(caseTab==2,"group filter");
            Back();Verify(caseTab==0&&caseOpen&&selected==4,"back restores exact filter focus");
            Back();Verify(!caseOpen&&page==Page.Garage&&pilot.Parked==2&&selected==caseFocus,"cancel preserves original VIN and focus");
            yield return WaitFrames(12);
            OpenGarageIndex();yield return WaitFrames(20);
            int ix=caseRows.IndexOf(custom);
            Verify(ix>=0,"visible custom VIN");
            if(ix<0)yield break;
            yield return DialogClick(247+(ix%5)*356.6f,318+252*(ix/5),32);
            Verify(!caseOpen&&page==Page.Garage&&pilot.Parked==custom&&pilot.vin==serial&&
                CardRating(false,custom)==spec.PP.ToString("F2"),"selected modified VIN and performance points");
            yield return Expose("Chosen",19);
            injectCursor=false;
        }
    }
}
