using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator NameplateChecks(){
            if(!Pilot.Trial)yield break;
            var oldPilot=JsonUtility.FromJson<Pilot>("{\"version\":10,\"rivals\":false}");
            oldPilot.Validate();
            Verify(!oldPilot.soloNameplates&&!oldPilot.hideOnlineNameplates&&!oldPilot.rivals,
                   "v10 profiles gain independent nameplate defaults");
            OpenSettings();optionTab=2;
            yield return Expose("Options",34);
#if SIMGT_ONLINE
            yield return DialogClick(794,768);
            yield return DialogClick(794,809);
            Verify(pilot.hideOnlineNameplates&&pilot.soloNameplates,"two independent network and solo switches");
            yield return DialogClick(794,809);
#else
            yield return DialogClick(794,794);
#endif
            var stored=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));stored.Validate();
            Verify(stored.soloNameplates&&!stored.hideOnlineNameplates&&stored.rivals,
                   "driver label switches persist without changing standings");
            Back();pilot.soloNameplates=true;pilot.view=0;
            pilot.plan=new WeekendPlan{course=3,mode=Discipline.Sprint,sky=Sky.Day,grid=8,period=DayPart.Noon};
            inspectionDt=.24f;StartWeekend(true);
            yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
            bool countdownClean=true;
            for(int i=0;i<450&&(!started||race.GreenClock<1.45f);i++){
                if(!started||race.GreenClock<1.18f)countdownClean&=!LiveLabels&&visibleRoofs==0;
                yield return null;
            }
            Verify(countdownClean,"no labels on the grid or over GO");
            Verify(started&&race.GreenClock>1.2f,"nameplate test crossed start");
            pilot.soloNameplates=false;
            inspectionDt=1/60f;
            yield return Expose("Disabled",8);
            Verify(!ShowDriverNames&&visibleRoofs==0,"offline default off");
            pilot.soloNameplates=true;
            yield return Expose("Chase",18);
            Verify(visibleRoofs>0&&visibleRoofs<=4,"near opponents tagged after green");
            for(int i=0;i<visibleRoofs;i++){
                int id=roofOrder[i];var label=roofLabels[id];
                Verify(id>0&&label.depth>0&&label.depth<LabelRange(Machine.Speed)&&label.text==race.field[id].name&&
                    label.rect.xMin>=24-edgeX&&label.rect.xMax<=1896+edgeX&&label.rect.yMin>=190&&label.rect.yMax<=704,
                    "visible driver inside HUD bounds");
                if(i>0)Verify(label.priority>=roofLabels[roofOrder[i-1]].priority,"closest stable labels first");
                for(int j=0;j<i;j++)
                    Verify(!label.rect.Overlaps(roofLabels[roofOrder[j]].rect),"clear space between tags");
            }
            float limit=LabelRange(42);
            Verify(LabelRange(0)<limit&&limit<LabelRange(66)&&InLabelRange(limit,limit-2,true)&&
                !InLabelRange(limit,limit-2,false)&&!InLabelRange(limit,limit+1,true),"speed and distance hysteresis");
            var body=cars[0];var m=body.model;
            var centre=body.hull.TransformPoint(new Vector3(0,m.height*.52f,m.BumperBias));
            var half=body.hull.forward*m.length*.72f;
            Verify(!RoofInSight(1,centre-half,centre+half),"a blocking car hides the label");
            bool done=Player.done;
            Player.done=true;
            Verify(!LiveLabels&&visibleRoofs==0,"finish flag clears the label layer");
            Player.done=done;
            pilot.view=3;director.Cut();
            yield return Expose("Cockpit",21);
            hud=false;
            yield return Expose("Clean",8);
            Verify(!LiveLabels&&visibleRoofs==0,"clean HUD clears the label layer");
            hud=true;
            Change(Page.Pause);yield return WaitFrames(2);
            Verify(!LiveLabels&&visibleRoofs==0,"paused labels hidden");
            StartReplay();yield return WaitFrames(2);
            Verify(page==Page.Playback&&!LiveLabels&&visibleRoofs==0,"replay labels hidden");
            PhotoMode();yield return WaitFrames(2);
            Verify(page==Page.Photo&&!LiveLabels&&visibleRoofs==0,"photo labels hidden");
            Back();Back();Back();
            pilot.view=0;director.Cut();yield return WaitFrames(18);
            Verify(page==Page.Run&&LiveLabels,"label layer resumes with live driving");
            pilot.soloNameplates=false;
            yield return WaitFrames(4);
            Verify(visibleRoofs==0,"labels leave when switched off");
        }
    }
}
