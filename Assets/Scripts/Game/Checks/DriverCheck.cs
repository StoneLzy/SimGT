using UnityEngine;
using System.Collections;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator DriverCheck(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            var legacy=JsonUtility.FromJson<Pilot>("{\"version\":9,\"car\":2,\"credits\":41036}");
            legacy.Validate();
            Verify(legacy.card!=null&&legacy.credits==41036&&legacy.card.name=="DRIVER","legacy profile");
            Verify(DriverCard.Filter("  GT!  超级车手01234")=="GT 超级车手0","name validation");
            yield return Expose("Driver-Map",60);OpenProfile();
            yield return Expose("Driver-Base",41);
            EditName();
            foreach(char c in "阿泽 71")AddLetter(c);
            yield return Expose("Driver-Type",22);FinishName(true);
            outfit.number=71;outfit.decoration=2;outfit.ink=7;outfit.helmet=3;
            outfit.seams=5;outfit.gloves=0;outfit.visor=2;outfit.overall=3;
            Garment(0);fittingRoom.turn=-27;
            yield return Expose("Driver-Helmet",63);
            fittingRoom.turn=187;
            yield return Expose("Driver-Back",60);
            fittingRoom.turn=18;Garment(1);
            yield return Expose("Driver-Overall",68);
            outfit.ink=10;outfit.gloves=5;outfit.seams=0;outfit.overall=7;
            yield return Expose("Driver-Suit",34);ChoosePortrait(1);
            yield return Expose("Driver-Jacket",46);
            CloseProfile(true);
            var saved=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));
            saved.Validate();
            Verify(pilot.card.Same(saved.card)&&saved.card.name=="阿泽 71"&&saved.card.number==71,"complete kit roundtrip");
            OpenProfile();outfit.number=16;outfit.gloves=8;
            yield return WaitFrames(3);CloseProfile(false);
            Verify(saved.card.Same(pilot.card)&&display.root.activeSelf&&page==Page.Home,"cancel edits and restore showroom");
            ChangeCar(3);
            pilot.plan=new WeekendPlan{course=2,sky=Sky.Day,period=DayPart.Noon,grid=6,laps=2};
            pilot.view=0;StartWeekend(true);yield return WaitPage(Page.Run);
            Verify(race.field[0].name=="阿泽 71"&&race.field[1].name!="阿泽 71","player identity");
            for(int i=0;i<2;i++){
                int hats=0;
                foreach(var r in cars[i].root.GetComponentsInChildren<MeshRenderer>(true)){
                    if(r.name!="Helmet")continue;
                    var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);
                    var u=block.GetVector("_Uniform");
                    if(i==0?u.x==1&&u.z==71:u.x==0)hats++;
                }
                Verify(hats>0,"driver uniform "+i);
            }
            inspectionDt=.19f;while(!started||race.time<6.4f)yield return null;
            yield return Expose("Driver-Race",3);
            Change(Page.Pause);StartReplay();hidden=true;Scrub(3.41f);
            yield return Expose("Driver-Playback",8);
            Back();yield return ReturnToClub();
        }
    }
}
