using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // All corruption and recovery exercises run in a fresh, isolated
        // inspection directory. The real profile is never copied here.
        IEnumerator ProfileChecks(){
            if(!Pilot.Trial)throw new InvalidOperationException("Inspection profile required");
            string sandbox=Path.Combine(inspectionOutput,"Profile-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(sandbox);
            string file=Path.Combine(sandbox,"Driver.json");
            string previous=file+".previous",pending=file+".pending";
            ProfileStore Open()=>new ProfileStore(file);
            try{
#if SIMGT_PREVIEW
                string previousRoot=Path.Combine(sandbox,"Club-4-beta");
                string previewRoot=Path.Combine(sandbox,"Club-4-preview");
                Directory.CreateDirectory(previousRoot);
                Verify(Pilot.SeedDirectory(sandbox)==Path.Combine(sandbox,"Club"),"preview can inherit a legacy profile");
                string oldFile=Path.Combine(previousRoot,"Driver.json");
                string oldData=JsonUtility.ToJson(new Pilot{version=9,credits=431260,displayRange=0});
                File.WriteAllText(oldFile,oldData);
                string target=Path.Combine(previewRoot,"Driver.json");
                ProfileStore Preview()=>new ProfileStore(target,Pilot.SeedDirectory(sandbox));
                var preview=Preview();
                var copy=preview.Read();
                Verify(copy.credits==431260&&copy.displayRange==Pilot.StandardRange&&File.ReadAllText(target+".v9")==oldData,
                    "preview imports the 4.1.1 profile before migration");
                copy.credits++;
                Verify(preview.Write(copy)&&Preview().Read().credits==431261&&File.ReadAllText(oldFile)==oldData,
                    "preview progress never writes back to 4.1.1");
#elif SIMGT_COMBINED
                string stable=Path.Combine(sandbox,"Club-4-2");
                Directory.CreateDirectory(stable);
                string source=Path.Combine(stable,"Driver.json");
                string data=JsonUtility.ToJson(new Pilot{credits=431260});
                File.WriteAllText(source,data);
                var merged=new ProfileStore(Path.Combine(sandbox,"Club-Combined","Driver.json"),Pilot.SeedDirectory(sandbox));
                var imported=merged.Read();
                Verify(imported.credits==431260,"combined player imports current single-player save");
                imported.credits++;
                Verify(merged.Write(imported)&&File.ReadAllText(source)==data,"combined progression never overwrites standalone save");
#elif SIMGT_ONLINE
                Verify(Pilot.SeedDirectory(sandbox)==null,"online does not import offline saves");
#endif
                var store=Open();
                var p=store.Read();
                Verify(!store.ReadOnly&&store.Message==null&&p.Tune.car==p.car,"empty installation");
                Verify(p.displayRange==Pilot.StandardRange,"first launch uses SDR");
                foreach(int mode in new[]{-1,0,1,2,3}){
                    var priorRange=new Pilot{version=9,displayRange=mode,hdrPaper=95,hdrHighPeak=620};
                    priorRange.Validate();
                    Verify(priorRange.displayRange==(mode==2?2:Pilot.StandardRange)&&priorRange.hdrPaper==95&&
                        priorRange.hdrHighPeak==620,"display migration and calibration "+mode);
                    priorRange.displayRange=0;
                    priorRange=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(priorRange));priorRange.Validate();
                    Verify(priorRange.displayRange==0,"explicit Auto after migration");
                }
                p.credits=431255;p.card.name="车手 29";p.wins=6;p.Tune.paint=19;
                p.plan.course=10;p.plan.level=4;p.tour.round=2;p.tour.points[0]=35;
                p.Record(p.car,10,Sky.Storm,DayPart.Night).best=95.31f;
                Verify(store.Write(p)&&File.Exists(file),"initial save");
                var snapshot=File.ReadAllText(file);
                string beta=Path.Combine(sandbox,"Beta");
                ProfileStore Beta()=>new ProfileStore(Path.Combine(beta,"Driver.json"),sandbox);
                const string lap="Ghost-test.lap";
                File.WriteAllText(Path.Combine(sandbox,lap),"original lap");
                File.WriteAllText(Path.Combine(sandbox,"unrelated.txt"),"ignore this");
                var branch=Beta();var inherited=branch.Read();
                Verify(!branch.ReadOnly&&inherited.credits==p.credits&&inherited.card.name==p.card.name&&
                    File.ReadAllText(Path.Combine(beta,lap))=="original lap"&&!File.Exists(Path.Combine(beta,"unrelated.txt")),
                    "beta inherits only profile and lap records");
                inherited.credits+=25;
                File.WriteAllText(Path.Combine(beta,lap),"beta lap");
                Verify(branch.Write(inherited)&&Beta().Read().credits==p.credits+25&&
                    File.ReadAllText(file)==snapshot&&File.ReadAllText(Path.Combine(sandbox,lap))=="original lap"&&
                    File.ReadAllText(Path.Combine(beta,lap))=="beta lap","stable and beta saves remain independent on relaunch");
                bool Intact(Pilot q)=>q.credits==431255&&q.wins==6&&q.card.name=="车手 29"&&
                    q.Tune.paint==19&&q.plan.course==10&&q.plan.level==4&&q.tour.round==2&&q.tour.points[0]==35&&
                    q.Record(q.car,10,Sky.Storm,DayPart.Night).best==95.31f;
                Verify(Intact(Open().Read()),"profile, tuning, championship and night lap round trip");
                string pretty=JsonUtility.ToJson(p,true);
                File.WriteAllText(file,pretty);
                Verify(snapshot.Length<pretty.Length&&Intact(Open().Read()),"compact and indented profiles read identically");
                File.WriteAllText(file,snapshot);
                p.credits++;
                Verify(store.Write(p)&&File.ReadAllText(previous)==snapshot,"backup before replacement");
                string newer=File.ReadAllText(file);
                File.WriteAllText(pending,snapshot);
                Verify(Open().Read().credits==431256,"committed profile preferred to pending file");
                File.WriteAllText(file,"{\"version\":9,\"garage\":[");
                File.WriteAllText(pending,newer);
                var interrupted=File.ReadAllText(file);
                store=Open();p=store.Read();
                Verify(!store.ReadOnly&&Intact(p)&&store.Message!=null&&File.ReadAllText(file)==interrupted,
                    "recover last committed backup without writing on load");
                p.wins++;
                Verify(store.Write(p)&&File.ReadAllText(file+".damaged")==interrupted&&
                    File.ReadAllText(previous)==snapshot&&Open().Read().wins==7,"repair preserves backup");
                Verify(store.Write(p)&&Open().Read().wins==7,"repeat save after recovery");
                yield return null;
                File.Delete(file);File.Delete(previous);
                File.WriteAllText(pending,snapshot);
                store=Open();p=store.Read();
                Verify(Intact(p)&&store.Write(p)&&File.ReadAllText(pending)==snapshot&&Intact(Open().Read()),
                    "interrupted first commit preserves pending source");
                File.WriteAllText(file,"{}");File.WriteAllText(previous,"");File.WriteAllText(pending,"[");
                store=Open();p=store.Read();
                Verify(store.ReadOnly&&store.Message!=null&&!store.Write(p)&&File.ReadAllText(file)=="{}"&&
                    File.ReadAllText(previous)==""&&File.ReadAllText(pending)=="[","unreadable files protected");
                var future="{\"version\":999,\"car\":2,\"credits\":3653}";
                File.WriteAllText(file,future);File.WriteAllText(previous,snapshot);
                store=Open();p=store.Read();
                Verify(store.ReadOnly&&!store.Write(p)&&File.ReadAllText(file)==future&&
                    File.ReadAllText(previous)==snapshot,"future version protected from downgrade");
                var legacy="{\"version\":6,\"car\":2,\"credits\":41036}";
                File.WriteAllText(file,legacy);
                store=Open();p=store.Read();
                Verify(!store.ReadOnly&&p.version==Pilot.CurrentVersion&&p.credits==41036&&
                    File.ReadAllText(file+".v6")==legacy,"legacy migration with original copy");
                Verify(store.Write(p)&&Open().Read().credits==41036,"legacy profile resaved");
                Verify(Pilot.Trial&&pilot.Save()&&File.ReadAllText(file+".v6")==legacy,
                    "inspection save remains isolated");

                // Emulate the old 38-model catalogue with a second example of
                // the starter car parked after it. Only synthetic data here.
                const int old=38;
                p=new Pilot();p.Validate();p.ReceiveExtraCar(2);p.Select(2,1);
                int extra=p.Parked;
                p.slots[extra]=2;p.Tune.paint=13;p.driven[extra]=123.45f;
                p.tyreStock[extra]|=1<<3;
                int stock=p.tyreStock[extra];
                p.catalogue=old;
                Array.Copy(p.garage,extra*3,p.garage,old*3,3);
                Array.Resize(ref p.garage,(old+1)*3);
                p.slots[old]=p.slots[extra];Array.Resize(ref p.slots,old+1);
                p.driven[old]=p.driven[extra];Array.Resize(ref p.driven,old+1);
                p.tyreStock[old]=stock;Array.Resize(ref p.tyreStock,old+1);
                Array.Resize(ref p.registered,old);Array.Resize(ref p.tunerRights,old);
                File.WriteAllText(file,JsonUtility.ToJson(p));
                store=Open();p=store.Read();
                bool Selected(Pilot q)=>q.car==2&&q.vin==1&&q.Parked==Model.All.Length&&q.Slot==2&&
                    q.Tune.paint==13&&q.driven[q.Parked]==123.45f&&q.tyreStock[q.Parked]==stock;
                Verify(!store.ReadOnly&&Selected(p)&&p.Prepared(old,0,2).car==old,
                    "expanded catalogue preserves duplicate serial, selected tune, tyres and odometer");
                Verify(p.UnlockMissingModels()==Model.All.Length-1&&p.Copies(2)==2&&p.UnlockMissingModels()==0,
                    "legacy collection unlocks missing models only");
                p.ReceiveExtraCar(2);
                Verify(store.Write(p)&&Selected(p=Open().Read())&&p.Copies(2)==3&&p.CollectionCount==Model.All.Length+2,
                    "second gift independent after expanded catalogue save and reload");
            }finally{Directory.Delete(sandbox,true);}
        }
    }
}
