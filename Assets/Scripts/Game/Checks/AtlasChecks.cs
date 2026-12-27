using UnityEngine;
using System.Collections;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator AtlasChecks(){
            FramePacer.Set(60);
            pilot.plan=new WeekendPlan{course=2,mode=Discipline.TimeTrial,period=DayPart.Morning,sky=Sky.Dynamic,laps=1};
            int parked=pilot.car;
            Visit(0);yield return WaitPage(Page.World,138);
            if(page!=Page.World)yield break;
            TestPoint(0,0);yield return Expose("World",61);
            Verify(Locations.Length==Tracks.Count&&atlasArea==GroupOf(2),"global catalogue");
            Verify(reliefPrint&&reliefPrint.mainTexture&&reliefPrint.GetTexture("_Detail"),"offline world and regional relief");
            int count=0;
            var visited=new bool[Tracks.Count];
            for(int i=0;i<Sites.Length;i++){
                bool nearby=Sites[i].Nearby;
                var rect=PinBox(i);
                Verify(rect.yMax<753&&rect.xMin>20&&rect.xMax<1900&&Motif("Nation"+Nations[AtPin(i)])!=null,"world marker clear of tray, flag loaded "+i);
                for(int j=0;j<i;j++)Verify(!rect.Overlaps(PinBox(j)),"world labels "+i+","+j);
                TestPoint(rect.center.x,rect.center.y);
                yield return WaitFrames(22);
                Verify(atlasArea==i,"hover "+i);
                if(i==0||i==3)yield return Expose("Focus"+i,8);
                var pin=RegionMark(i);
                if(i==0)TestPoint(pin.x,pin.y,true);
                else TestPoint(rect.center.x,rect.center.y,true);
                yield return WaitFrames(4);
                Verify(page==(nearby?Page.Region:Page.Races)&&atlasArea==i,"direct / expand "+i);
                if(page!=(nearby?Page.Region:Page.Races))yield break;
                TestPoint(5,417);
                if(nearby){
                    if(i==3)yield return Expose("Zoom",16);
                    yield return Expose("Zone"+i,58);
                }
                for(int j=0;j<Sites[i].venues.Length;j++){
                    int c=Sites[i].venues[j];
                    Verify(!visited[c]&&GroupOf(c)==i,"unique circuit "+c);visited[c]=true;
                    if(nearby){
                        var p=Marker(c);var label=PinBox(j);
                        Verify(p.x>70&&p.x<1810&&p.y>121&&p.y<755,"in frame "+c);
                        for(int k=0;k<j;k++)Verify(!label.Overlaps(PinBox(k)),"local labels "+i+","+j+","+k);
                        if(j==0)TestPoint(p.x,p.y,true);
                        else TestPoint(label.center.x,label.center.y,true);
                        yield return WaitFrames(5);
                    }
                    Verify(page==Page.Races&&pilot.plan.course==c&&pilot.plan.TimeOfDay==DayPart.Morning&&
                        pilot.car==parked&&pilot.plan.sky==Sky.Dynamic,"select without losing settings "+c);
                    if(page!=Page.Races)yield break;
                    if(i==0)yield return Expose("Event"+i,48);
                    if(j==0)TestPoint(949,852,true);
                    else Back();
                    yield return WaitFrames(8);
                    Verify(page==(nearby?Page.Region:Page.World)&&onChart==c&&atlasArea==i,"reopen selected course "+c);
                    count++;
                }
                TestPoint(4,422);
                if(nearby)Back();
                yield return WaitFrames(39);
                Verify(page==Page.World&&atlasArea==i,"return to active pin "+i);
            }
            Verify(count==Tracks.Count,"every track visited");
            var japan=PinBox(GroupOf(2)).center;
            TestPoint(japan.x,japan.y);yield return WaitFrames(19);
            var course=ChoiceRect(1).center;
            TestPoint(course.x,course.y,true);yield return WaitFrames(6);
            Verify(page==Page.Races&&pilot.plan.course==Sites[GroupOf(2)].venues[1],"skip local map from preview");
            Back();yield return WaitFrames(45);
            Verify(page==Page.World,"skipping local map also skips it on return");
            var cal=PinBox(GroupOf(1)).center;
            TestPoint(cal.x,cal.y);yield return WaitFrames(22);
            var opt=EventRect(2).center;TestPoint(opt.x,opt.y,true);yield return WaitFrames(6);
            Verify(page==Page.Races&&pilot.plan.mode==Discipline.Endurance&&pilot.plan.course==1,"event shortcut");
            Back();yield return WaitFrames(18);Back();yield return WaitFrames(25);
            Verify(page==Page.Home&&!materialGlass.HasPlate&&rig.camera.cullingMask!=0,"release atlas");
        }
    }
}
