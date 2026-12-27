using UnityEngine;
using System.Collections;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator TrimCheck(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rotate=false;
            ChangeCar(5);Change(Page.Parts);ChangePart(8);
            var sample=bench.Edit.Copy();var stock=sample.Copy();
            sample.powerCut=8;sample.restrictor=3;sample.turboBand=1;sample.antiLag=1;
            sample.ballast=56;sample.ballastPosition=38;
            sample.bumpF=16;sample.bumpR=-5;sample.reboundF=3;sample.reboundR=8;
            sample.barF=-12;sample.barR=6;sample.rearHeight=11;
            sample.driveLock=13;sample.coastLock=-22;sample.frontLock=41;sample.preload=10;
            sample.handForce=-8;sample.pads=3;sample.frontAero=14;sample.splitter=1;sample.wing=2;
            bench.Set(sample);Verify(bench.Dirty,"detailed setup dirty");
            bench.Undo();Verify(WorkshopSession.Same(bench.Edit,stock),"restore original balance");
            bench.Set(sample);bench.Duplicate(1);
            Verify(WorkshopSession.Same(bench.Edit,sample),"advanced copy");
            bench.Undo();Verify(bench.active==0&&WorkshopSession.Same(bench.Edit,sample),"copy undo");
            for(detailSet=0;detailSet<4;detailSet++){
                yield return Expose("Trim-"+detailSet,detailSet==0?60:22);
                Verify(WorkshopSession.Same(spec.setup,sample),"preview "+detailSet);
            }
            detailSet=0;
            Verify(StoreWork(),"save workshop trim");
            var copy=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));
            copy.Validate();
            Verify(WorkshopSession.Same(copy.Tune,sample)&&!bench.Dirty,"saved fields");
            CloseWorkshop();yield return WaitFrames(15);
            pilot.plan=new WeekendPlan{course=0,sky=Sky.Day,grid=3,laps=2};
            StartWeekend(true);yield return WaitPage(Page.Run);
            inspectionDt=.18f;while(!started||race.time<4.7f)yield return null;
            Verify(Machine.spec.setup.SameEngineering(sample),"race uses saved trim");
            Verify(Mathf.Abs(Machine.spec.mass-new Spec(sample).mass)<.01f,"ballast in race");
            Change(Page.Pause);yield return ReturnToClub();
            foreach(int id in new[]{1,23,33}){
                ChangeCar(id);Change(Page.Parts);ChangePart(8);detailSet=0;
                yield return Expose("Trim-Car-"+id,44);
                Verify(spec.model==Model.All[id],"branch "+id);
                CloseWorkshop();yield return WaitFrames(4);
            }
        }
    }
}
