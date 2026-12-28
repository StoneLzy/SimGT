using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        bool hudTextHold,hudTextStock;
        IEnumerator HudTextChecks(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            IEnumerator Pair(string tag){
                hudTextHold=true;
                float clock=race!=null?race.time:0;
                hudTextStock=true;yield return Expose(tag+"-stock",2);
                hudTextStock=false;yield return Expose(tag+"-formed",2);
                Verify(race==null||race.time==clock,tag+" identical simulation clock");
                hudTextHold=false;
            }
            string[] names={"\u5c9a\u9f98\u00c9ric","\u9234\u6728\u30e6\u30a6","Bj\u00f6rn"};
            try{
                Verify(!UseMenuGlyphs(Face.Instruments)&&!UseMenuGlyphs(Face.Grid),"instrument and starting cuts preserved");
                OpenProfile();yield return WaitFrames(24);
                foreach(string value in names){
                    outfit.name="DRIVER";EditName();InsertName(value);
                    Verify(DriverCard.Filter(value)==value&&entry==value,"profile keeps "+value);
                    if(value==names[0]){
                        Verify(!menuGlyphs.Layout(value,Face.Medium,32,out _),"native fallback for unbaked driver name");
                        yield return Pair("ProfileName");
                    }
                    FinishName(true);
                    Verify(outfit.name==value,"driver name round trip "+value);
                }
                CloseProfile(false);
                pilot.card.name=names[0];pilot.view=0;
                pilot.plan=new WeekendPlan{course=0,mode=Discipline.Sprint,grid=8,sky=Sky.Day,period=DayPart.Morning};
                testDrive=new Command{throttle=.65f};StartWeekend();
                yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                Verify(Player.name==pilot.card.name,"race preserves multilingual player name");
                yield return WaitFrames(19);
                yield return Pair("Countdown");
                for(int i=0;i<310&&(!started||race.GreenClock<2.4f);i++)yield return null;
                Verify(started&&race.GreenClock>=2,"live gauges at race speed");
                yield return Pair("Race");
                Change(Page.Pause);StartReplay();play=false;
                yield return WaitFrames(32);
                Verify(page==Page.Playback,"replay text");
                yield return Pair("Replay");
                PhotoMode();yield return WaitFrames(32);
                yield return Pair("Photo");
                Change(Page.Pause);
                yield return ReturnToClub();
            }finally{hudTextHold=hudTextStock=false;}
        }
    }
}
