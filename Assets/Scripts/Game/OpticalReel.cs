using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Only public replay camera controls. Negative times pick distance
        // on the recording so the frame spans the selected track feature.
        IEnumerator OpticalReel(){
            bool movie=suite=="lightfilm";
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=true;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            foreach(var seg in new[]{
                ("01-Fuji",3,5,7,DayPart.Morning,Sky.Day,Viewpoint.Free,51.04f,204,27f,.82f,.998f,-18f),
                ("02-Forest",6,2,3,DayPart.Noon,Sky.Day,Viewpoint.Chase,20.47f,228,0,0,1,0),
                ("03-Chicane",1,5,7,DayPart.Dusk,Sky.Day,Viewpoint.Chase,10.98f,222,0,0,1,0),
                ("04-Rivazza",8,31,5,DayPart.Dusk,Sky.Day,Viewpoint.Free,56.84f,222,-35f,1.8f,1.137f,-28f),
                ("05-Cockpit",3,5,7,DayPart.Morning,Sky.Storm,Viewpoint.Cockpit,6.12f,222,0,0,1,0),
                ("06-City",10,2,3,DayPart.Night,Sky.Day,Viewpoint.Free,50.23f,252,25f,.6f,1.008f,-15f),
                ("07-Water",10,5,7,DayPart.Night,Sky.Storm,Viewpoint.Chase,11.38f,234,0,0,1,0),
                ("08-Passage",10,2,3,DayPart.Night,Sky.Day,Viewpoint.Chase,-5074.8f,330,0,0,1,0)}){
                var (label,venue,car,paint,time,conditions,view,begin,n,yaw,pitch,zoom,arc)=seg;
                ChangeCar(car);pilot.garage[pilot.SlotIndex]=Setup.Factory(car);
                pilot.garage[pilot.SlotIndex].paint=paint;
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,
                    sky=conditions,period=time};
                inspectionDt=.35f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started)yield return null;
                float duration=n/60f;
                while(page==Page.Run&&(begin>=0?race.time<begin+duration+2:
                    Player.car.s<(-begin+430)&&race.time<232))yield return null;
                Change(Page.Pause);StartReplay();
                hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;
                float start=begin>=0?begin:OnTape(-begin);
                Verify(start>=tape.Start&&start+duration<tape.End,label+" on tape");
                SetAngle(view);
                if(view==Viewpoint.Free){
                    director.PhotoDefault();
                    director.azimuth=yaw;director.elevation=pitch;director.zoom=zoom;
                    director.offset=new Vector2(yaw<0?-.24f:.24f,.172f);
                }
                if(movie){
                    yield return Take(label,(int)view,start,n,arc);
                }else{
                    captureVideo=true;
                    foreach(int percent in new[]{2,23,49,78,98}){
                        float u=percent*.01f;
                        if(arc!=0)director.azimuth=yaw+arc*SMath.Smooth(u);
                        Scrub(start+duration*u-.15f);play=true;director.Cut();
                        yield return Expose($"{label}-{percent:00}",9);play=false;
                    }
                    captureVideo=false;
                }
                Back();yield return ReturnToClub();
            }
        }
    }
}
