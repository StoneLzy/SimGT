using System.Collections;
using UnityEngine;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator InkChecks(){
            if(!Pilot.Trial)yield break;
            bool film=suite=="inkmovie";
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rig.film.fixedMeter=true;
            pilot.view=0;pilot.guide=false;pilot.braking=false;
            void Style(int n){pilot.art=rig.film.art=n;}
            if(!film){
                OpenSettings();optionTab=1;Style(1);yield return Expose("Ink-Options",46);Back();
                detailFrom=Page.Dealer;Change(Page.Showcase);ChangeCar(3);
                hidden=true;rotate=false;director.radius=7.07f;director.elevation=9;director.azimuth=38;
                yield return WaitFrames(42);
                foreach(int n in new[]{0,1,2}){Style(n);yield return Expose("Ink-Studio-"+n,8);}
                Change(Page.Home);
            }
            for(int v=0;v<2;v++){
                bool wet=v==1;
                ChangeCar(wet?0:2);
                pilot.plan=new WeekendPlan{course=wet?1:2,sky=wet?Sky.Rain:Sky.Day,period=wet?DayPart.Dusk:DayPart.Noon,grid=8,laps=2};
                Style(1);StartWeekend(true);yield return WaitPage(Page.Run);
                inspectionDt=.29f;while(!started||race.time<35)yield return null;
                if(!film)yield return Expose($"Ink-Race-{v}",3);
                inspectionDt=1/60f;
                Change(Page.Pause);StartReplay();hidden=true;
                if(film){
                    Style(wet?2:1);yield return Take(wet?"Inkwash":"Colour",(int)Viewpoint.Chase,12f,205);
                    Style(1);yield return Take(wet?"Storm":"Bend",(int)Viewpoint.Trackside,15f,180);
                }else{
                    foreach(var shot in new[]{(Viewpoint.Trackside,16.71f),(Viewpoint.Chase,7.6f),(Viewpoint.Cockpit,13.4f),(Viewpoint.Near,22.4f)}){
                        SetAngle(shot.Item1);Scrub(shot.Item2);yield return WaitFrames(9);
                        foreach(int n in new[]{0,1,2}){
                            Style(n);
                            yield return Expose($"Ink-{v}-{shot.Item1}-{n}",4);
                        }
                    }
                }
                Back();yield return ReturnToClub();
            }
            Style(0);
        }
    }
}
