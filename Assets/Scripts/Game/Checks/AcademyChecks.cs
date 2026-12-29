using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // These suites are reachable only from an isolated -simCheck profile.
        // Score an ordinary controlled run, then a demonstration, and make
        // sure a retry cannot duplicate the two final deliveries.
        IEnumerator AcademyChecks()
        {
            pilot.aids=Instructor.Controls;pilot.aids.corner=3;pilot.aids.slowing=3;
            pilot.view=0;pilot.guide=true;pilot.mirror=true;
            var legacy=new Pilot{school=null};legacy.Validate();
            Verify(legacy.school.times.Length==DrivingSchool.Count&&legacy.school.Unlocked==0,"legacy school state");
            yield return Expose("Centre",16);
            Verify(old.Count>11,"academy reachable from home after the existing stations");
            OpenAcademy();
            yield return Expose("Academy",36);
            SetLesson(49);selected=15;
            yield return Expose("MasterPreview",36);
            StartLesson(49);
            Verify(page==Page.Academy&&!InStudy,"locked grade cannot start");
            SetLesson(0);selected=6;
            long credits=pilot.credits;int carsBefore=pilot.CollectionCount,parked=pilot.Parked;
            for(int i=1;i<10;i++){Book.times[i]=DrivingSchool.Marks[i].gold;Book.medals[i]=3;}
            int laps=pilot.cleanLaps;
            inspectionDt=.16f;
            StartLesson(0);
            yield return WaitStudy();
            if(page!=Page.Run)yield break;
            Verify(!observe&&race.guidanceLocked&&Machine.spec.setup.car==18&&
                referenceLap!=null&&ghost!=null&&race.field.Length==1,"solo student, loan, blocked servos and non-contact reference");
            instructor=Goals.Teacher(Machine);
            while(page==Page.Run&&race.time<6.3f)yield return null;
            inspectionDt=.022f;
            yield return Expose("Approach",10);
            Change(Page.Pause);
            yield return Expose("AcademyPause",33);
            Change(Page.Run);inspectionDt=.2f;
            yield return WaitPage(Page.Assessment,180);
            if(page!=Page.Assessment)yield break;
            yield return Expose("Award",46);
            Verify(PresentingLicence&&licenceGrade==0,"licence follows the last required lesson, including out-of-order completion");
            licenceAge=3.50f;yield return Expose("Granted",2);
            Verify(licencePress!=null&&licencePress.Honours,"one ceremony when pass and all gold arrive together");
            Verify(attempt.Valid&&response.rank==3&&Book.Unlocked==1,"first stop gold and grade unlock "+attempt.reason);
            Verify(response.gift>=0&&response.goldGift>=0&&pilot.CollectionCount==carsBefore+2&&pilot.Parked==parked,"both delivery tiers preserve selected VIN");
            Verify(pilot.credits>credits&&pilot.cleanLaps==laps&&best==null&&currentLap==null,"award never writes lap best");
            var stored=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));stored.Validate();
            Verify(stored.school.Unlocked==1&&stored.school.medals[0]==3&&stored.school.times[0]==Book.times[0]&&stored.credits==pilot.credits,"save reload of lesson result");
            var again=stored.LessonResult(0,attempt);
            Verify(again.paid==0&&again.gift<0&&again.goldGift<0&&stored.CollectionCount==pilot.CollectionCount,"retry does not mint duplicate awards");
            yield return LicenceDeliveryChecks();
            credits=pilot.credits;
            StartLesson(4,true);yield return WaitStudy();
            if(page!=Page.Run)yield break;
            Verify(observe&&instructor!=null&&ghost==null,"demonstration owns controls");
            while(page==Page.Run&&Machine.s<341)yield return null;
            inspectionDt=.022f;
            yield return Expose("Gate",8);
            inspectionDt=.2f;
            yield return WaitPage(Page.Assessment,180);
            if(page!=Page.Assessment)yield break;
            Verify(!PresentingLicence,"no new licence on demo");
            Verify(attempt.Valid&&attempt.passed==1&&Book.times[4]==DrivingSchool.Marks[4].gold&&pilot.credits==credits,"demo crossed actual gate, no award");
            StartReplay();yield return WaitPage(Page.Playback);
            Back();Verify(page==Page.Assessment,"result returns from replay");
            yield return ReturnToClub();
            Verify(page==Page.Academy&&!InStudy&&markers==null,"training cleanup");
            Back();Verify(page==Page.Home,"academy back to source");
        }

        IEnumerator GuideChecks()
        {
            pilot.plan=new WeekendPlan{course=0,sky=Sky.Day,mode=Discipline.TimeTrial};
            pilot.aids=Instructor.Controls;pilot.view=0;Book.advance=6;
            Change(Page.Races,1);yield return Expose("TimeTrial",38);
            OpenGuides();yield return Expose("References",35);
            int parked=pilot.Parked;float km=pilot.driven[parked];
            int cleanCount=pilot.cleanLaps;
            inspectionDt=.14f;
            pilot.ghost=false;
            StartStandard(0,1);
            yield return WaitStudy();
            if(page!=Page.Run)yield break;
            instructor=new Instructor(Machine,Instructor.Skill(2),level:2);
            Verify(StandardRun&&!pilot.ghost&&ReferenceOn&&race.guidanceLocked&&referenceLap!=null&&
                Mathf.Abs(referenceLap.duration-courses[0].GhostTime(1))<.0005f,"standard reference matches physical data");
            bool premature=ghost==null||ghost.root.activeSelf;
            yield return Expose("UntimedFinalTurn",24);
            while(page==Page.Run&&!Player.started&&race.time<race.road.ApproachLimit){
                if(ghost!=null&&ghost.root.activeSelf)premature=true;
                yield return null;
            }
            Verify(Player.started&&!premature,"no ghost in the untimed approach");
            inspectionDt=.025f;
            yield return Expose("StandardLap",15);
            Verify(ghost!=null&&ghost.root.activeSelf,"visible leading reference on the timed lap");
            inspectionDt=.67f;yield return WaitPage(Page.Assessment,300);
            if(page!=Page.Assessment)yield break;
            Verify(attempt.Valid&&response.rank>=2&&Book.standard[0]>0&&pilot.cleanLaps==cleanCount&&pilot.driven[parked]==km,"independent challenge history");
            yield return Expose("BenchmarkResult",43);
            yield return ReturnToClub();
            Verify(page==Page.Guides&&!InStudy&&!pilot.ghost,"challenge returns without overriding personal preferences");
            Back();Verify(page==Page.Races,"guide settings back to race");
            pilot.ghost=true;Book.reference=3;Book.resetAtSector=true;
            pilot.plan.sky=Sky.Rain;pilot.plan.period=DayPart.Night;
            pilot.plan.course=3;
            ChangeCar(1);pilot.garage[pilot.SlotIndex]=Setup.Factory(1);pilot.Tune.ecu=2;
            pilot.Tune.tyre=(int)Tyre.Rain;
            inspectionDt=.17f;
            StartWeekend();yield return WaitPage(Page.Run);
            if(page!=Page.Run)yield break;
            instructor=new Instructor(Machine,Instructor.Skill(1),level:1);
            Verify(!InStudy&&!race.guidanceLocked&&Machine.spec.setup.ecu==2&&loadedPace==2&&
                referenceLap!=null&&best==null&&currentLap!=null,
                "custom tune and wet advanced reference next to independent PB recorder");
            while(page==Page.Run&&!Player.started&&race.time<race.road.ApproachLimit)yield return null;
            inspectionDt=.04f;yield return Expose("Personalised",18);
            bool correctGuide=ghost!=null&&ghost.root.activeSelf;
            if(correctGuide){
                var renderers=ghost.root.GetComponentsInChildren<MeshRenderer>();
                correctGuide=renderers.Length>0;
                foreach(var piece in renderers){
                    var mat=piece.sharedMaterial;
                    correctGuide&=mat&&mat.shader.name=="SimGT/Reference car"&&mat.shader.isSupported&&
                        mat.GetFloat("_Alpha")<=.281f&&piece.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                Debug.Log($"REFERENCE {renderers.Length} surfaces, separation {(ghost.pose.center-Machine.position.XYZ(ghost.pose.center.y)).magnitude:F2} m");
            }
            Verify(correctGuide,"separate transparent body and wheels, no ghost shadow");
            Change(Page.Pause);ToggleReference();yield return WaitFrames(2);
            Verify(!pilot.ghost&&ghost!=null&&!ghost.root.activeSelf,"hide reference immediately");
            Change(Page.Pause);ToggleReference();
            inspectionDt=.135f;
            while(page==Page.Run&&Player.lapTime<19&&(!ghost.root.activeSelf||ghost.pose.stopLight<.5f))yield return null;
            Verify(ghost.root.activeSelf&&ghost.pose.stopLight>=.5f,"wet reference at first braking zone");
            inspectionDt=1f/60;yield return Expose("ReferenceBrake",4);
            inspectionDt=.81f;
            while(page==Page.Run&&Player.completed==0&&race.time<348)yield return null;
            Verify(Player.completed==1&&best!=null&&best.time>0&&referenceLap!=null&&
                referenceLap.duration+.1f<best.time,"personal best recorded alongside faster advanced reference");
            if(best!=null&&referenceLap!=null){
                // A saved PB must support the same visual offset and sector
                // restart as an instructor reference, without retiming splits.
                referenceLap=null;
                while(page==Page.Run&&Player.sector==0&&race.time<418)yield return null;
                float at=PlaybackTime(out float fade);
                float expected=frame[0].pose.lapClock-Player.split1-best.Delta(race.road.sector1,0)+Book.advance*.1f;
                Verify(Player.sector==1&&Mathf.Abs(at-expected)<.001f&&fade>=0&&fade<=1,"personal sector reset");
            }
            yield return ReturnToClub();
        }

        IEnumerator CertificateChecks()
        {
            // Run the witnesses under the same arithmetic backend as the
            // shipped player, independently of UI speed and frame pacing.
            var roads=courses;
            var work=Task.Run(()=>{
                var rows=new string[DrivingSchool.Count+3*Tracks.Count];
                for(int i=0;i<DrivingSchool.Count;i++){
                    var lesson=DrivingSchool.Lessons[i];
                    var path=GuideTrace.Example(roads[lesson.course],i);
                    var mark=DrivingSchool.Marks[i];
                    bool passed=path!=null&&mark.Medal(path.duration)==3;
                    rows[i]=(passed?"OK ":"FAIL ")+DrivingSchool.Code(i)+" "+(path?.duration??0).ToString("F4")+" / "+mark.gold;
                }
                for(int i=0;i<Tracks.Count;i++)for(int k=0;k<3;k++){
                    var road=roads[i];var path=GuideTrace.Benchmark(road,Setup.Factory(DrivingSchool.ReferenceCar),Sky.Day,DayPart.Noon,-1,k);
                    float booked=road.GhostTime(k);
                    bool passed=path!=null&&Mathf.Abs(path.duration-booked)<.0005f&&
                        road.GhostPace(road.sector1,k,out var one)&&road.GhostPace(road.sector2,k,out var two)&&
                        Mathf.Abs(path.TimeAt(road.sector1)-one.elapsed)<.0005f&&
                        Mathf.Abs(path.TimeAt(road.sector2)-two.elapsed)<.0005f;
                    rows[DrivingSchool.Count+i*3+k]=(passed?"OK ":"FAIL ")+Tracks.Code[i]+" "+k+" "+(path?.duration??0).ToString("F4")+" / "+booked;
                }
                return rows;
            });
            while(!work.IsCompleted)yield return null;
            if(work.IsFaulted){Verify(false,work.Exception.ToString());yield break;}
            foreach(string row in work.Result)Verify(row.StartsWith("OK ",StringComparison.Ordinal),row);
        }
    }
}
