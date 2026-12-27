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
                var store=Open();
                var p=store.Read();
                Verify(!store.ReadOnly&&store.Message==null&&p.Tune.car==p.car,"empty installation");
                p.credits=431255;p.card.name="车手 29";p.wins=6;p.Tune.paint=19;
                p.plan.course=10;p.plan.level=4;p.tour.round=2;p.tour.points[0]=35;
                p.Record(p.car,10,Sky.Storm,DayPart.Night).best=95.31f;
                Verify(store.Write(p)&&File.Exists(file),"initial save");
                var snapshot=File.ReadAllText(file);
                bool Intact(Pilot q)=>q.credits==431255&&q.wins==6&&q.card.name=="车手 29"&&
                    q.Tune.paint==19&&q.plan.course==10&&q.plan.level==4&&q.tour.round==2&&q.tour.points[0]==35&&
                    q.Record(q.car,10,Sky.Storm,DayPart.Night).best==95.31f;
                Verify(Intact(Open().Read()),"profile, tuning, championship and night lap round trip");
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
            }finally{Directory.Delete(sandbox,true);}
        }
    }
}
