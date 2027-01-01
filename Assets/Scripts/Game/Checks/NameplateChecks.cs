using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator NameplateChecks(){
            if(!Pilot.Trial)yield break;
            // A tag following a roof past the timing board at x=433
            // should reach zero before crossing, even on a bumpy road.
            float Edge(float x)=>Smooth01(RoofClearance(new Rect(x,340,165,35),false,false)/14);
            Verify(Edge(432)==0&&Edge(433)==0&&Mathf.Abs(Edge(440)-.5f)<.001f&&Edge(447)==1,
                "nameplates fade only on the clear side of timing");
            Verify(RoofClearance(new Rect(800,230,140,35),false,true)<0&&
                RoofClearance(new Rect(800,230,140,35),false,false)>14&&
                RoofClearance(new Rect(800,135,140,35),true,true)>14,"sector and replay keep separate margins");
            var oldPilot=JsonUtility.FromJson<Pilot>("{\"version\":10,\"rivals\":false}");
            oldPilot.Validate();
            Verify(oldPilot.soloNameplates&&!oldPilot.hideOnlineNameplates&&!oldPilot.rivals,
                   "v10 profiles gain independent nameplate defaults");
            OpenSettings();optionTab=2;
            yield return Expose("Options",34);
            Verify(pilot.soloNameplates&&!pilot.hideOnlineNameplates&&!pilot.replayNameplates,"solo and online on, replay opt-in");
            yield return DialogClick(794,262+14.5f*DrivingRowHeight);
#if SIMGT_ONLINE
            yield return DialogClick(794,262+15.5f*DrivingRowHeight);
            Verify(pilot.hideOnlineNameplates&&!pilot.soloNameplates,"two independent network and solo switches");
            yield return DialogClick(794,262+15.5f*DrivingRowHeight);
#endif
            var stored=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));stored.Validate();
            Verify(!stored.soloNameplates&&!stored.hideOnlineNameplates&&stored.rivals,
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
            Verify(!ShowDriverNames&&visibleRoofs==0,"offline opt-out");
            pilot.soloNameplates=true;
            yield return Expose("Chase",18);
            Verify(visibleRoofs>0&&visibleRoofs<=4,"near opponents tagged after green");
            for(int i=0;i<visibleRoofs;i++){
                int id=roofOrder[i];var label=roofLabels[id];
                Verify(id>0&&label.depth>0&&label.depth<LabelRange(Machine.Speed)&&label.text==race.field[id].name&&
                    label.rank==race.field[id].rank&&label.number==label.rank.ToString()&&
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
            Verify(page==Page.Playback&&!LiveLabels&&visibleRoofs==0,"replay labels hidden by default");
            SetAngle(Viewpoint.Chase);Scrub(tape.End-.02f);
            yield return WaitFrames(14);
            yield return DialogClick(1477,920);
            yield return Expose("Replay",18);
            Verify(pilot.replayNameplates&&TapeLabels&&visibleRoofs>0,"opt-in replay tags");
            for(int i=0;i<visibleRoofs;i++){
                int slot=roofOrder[i];
                Verify(slot!=subject&&roofLabels[slot].rank==tape.At(reelTime,slot).rank,"recorded position");
            }
            hidden=true;yield return WaitFrames(2);
            Verify(visibleRoofs==0,"clean replay hides labels");
            hidden=false;
            float savedTime=reelTime;
            Scrub(tape.Start);yield return WaitFrames(3);
            Verify(visibleRoofs==0,"no replay labels before GO");
            Scrub(savedTime);yield return WaitFrames(5);
            PhotoMode();yield return WaitFrames(2);
            Verify(page==Page.Photo&&!LiveLabels&&!TapeLabels&&visibleRoofs==0,"photo labels hidden");
            Back();Back();Back();
            pilot.view=0;director.Cut();yield return WaitFrames(18);
            Verify(page==Page.Run&&LiveLabels,"label layer resumes with live driving");
            pilot.soloNameplates=false;
            yield return WaitFrames(4);
            Verify(visibleRoofs==0,"labels leave when switched off");
        }
    }
}
