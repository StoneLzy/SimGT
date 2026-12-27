using UnityEngine;
using System.Collections;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        MixCapture mixCapture;
        IEnumerator AudioLab(){
            FramePacer.Set(60);inspectionDt=1/60f;
            var source=music.source;
            yield return WaitFrames(35);
            Verify(source.isPlaying&&source.loop&&source.clip&&Mathf.Abs(source.clip.length-115.048f)<.05f,
                "original loaded, looped, 115.048 s");
            Verify(music.starts==1&&source.gameObject!=sound.gameObject,"single announcement, separate music bus");
            Verify(!pilot.audio.external&&!music.PauseOnQuit,"local player does not control system playback");
            var migrated=JsonUtility.FromJson<AudioPreferences>("{\"revision\":1,\"engine\":75,\"external\":true}");
            migrated.Validate();
            Verify(migrated.engine==75&&migrated.external&&migrated.pauseOnExit,"volume and source survive audio migration");
            yield return Expose("Original",16);
            int starts=music.starts;
            if(source.clip){
                Debug.Log("MIX clip "+source.clip.samples+" at "+source.clip.frequency+" "+source.clip.loadType+" gain "+source.volume);
                source.time=source.clip.length-1.02f;
                mixCapture.Begin(3.8f);
                yield return WaitFrames(27);
                Change(Page.Garage);
                yield return WaitFrames(12);sound.Cue(430);
                yield return WaitFrames(53);
                Verify(music.starts==starts+1,"loop announced once");
                starts=music.starts;
                Change(Page.Home);
                yield return WaitFrames(21);
                TestPoint(1420,910+edgeY,true);
                yield return WaitFrames(6);
                Verify(page==Page.Setup&&optionTab==4,"open player via title");
                if(page!=Page.Setup)OpenRadio();
                yield return Expose("Audio",44);
                Verify(music.starts==starts&&music.Playing,"music continued across pages");
                yield return WaitFrames(38);
                Verify(mixCapture.Finish(inspectionOutput,"Loop"),"actual listener music and menu cues");
                TestPoint(1419,543,true);yield return WaitFrames(33);
                Verify(!source.isPlaying&&music.Paused,"pause from transport");
                TestPoint(1419,543,true);yield return WaitFrames(32);
                Verify(source.isPlaying&&music.starts==starts,"resume without duplicate");
                source.time=40.22f;
            }
            TestPoint(1404,746,true);yield return WaitFrames(2);
            Verify(music.External&&music.Waiting,"explicit connect request only");
            music.Simulate(ClubMusic.Mode.Denied,"","",0,0);
            yield return Expose("Consent",25);
            Verify(!source.isPlaying&&!music.Ready&&music.State==ClubMusic.Mode.Denied,"denied permission leaves transport recoverable");
            music.Simulate(ClubMusic.Mode.Playing,"Harbour Run","SimGT",41,115.2);
            // A deterministic mock label. No system metadata or cover is
            // ever consumed by an inspection profile.
            byte[] label=new byte[256*256*4];
            for(int i=0;i<256*256;i++){
                int u=i%256,v=i/256;
                bool sun=(u-162)*(u-162)+(v-158)*(v-158)<1764;
                bool land=v<87+15*Mathf.Sin(u*.041f);
                label[i*4]=(byte)(land?26:sun?252:Mathf.Clamp(263-.65f*v,0,250));
                label[i*4+1]=(byte)(land?42:sun?223:143+v*.17f);
                label[i*4+2]=(byte)(land?69:sun?135:v*.905f);
                label[i*4+3]=255;
            }
            music.PutCover(label);
            yield return Expose("Connected",33);
            Verify(music.Artwork,"cover ready for current song");
            Verify(music.Blending&&!source.isPlaying&&music.starts==starts+1,"external player solo");
            Verify(music.PauseOnQuit,"connected user gets exit pause by default");
            pilot.audio.pauseOnExit=false;
            Verify(!music.PauseOnQuit,"opt out leaves Music alone");
            pilot.audio.pauseOnExit=true;
            music.Simulate(ClubMusic.Mode.Paused,"Harbour Run","SimGT",42,115.2);
            yield return WaitFrames(5);
            music.Simulate(ClubMusic.Mode.Playing,"Harbour Run","SimGT",42,115.2);
            Verify(music.starts==starts+1,"same metadata on resume");
            music.Simulate(ClubMusic.Mode.Playing,"夜港巡航    /    Harbour Run   –   This is a long title with extra text","SimGT    •    原声试听",3,115.2);
            Verify(!music.Artwork,"old cover cleared before next track");
            yield return Expose("Metadata",10);
            Verify(music.starts==starts+2,"next track announced once");
            music.PutCover(label);injectCursor=false;Back();
            yield return Expose("Home-Music",53);
            music.UseLocal();
            Verify(music.Waiting,"pause before going local");
            music.Simulate(ClubMusic.Mode.Paused,"Harbour Run","SimGT",25,115.2,54,ClubMusic.Pause);
            yield return WaitFrames(24);
            Verify(!music.External&&music.source.isPlaying,"local music restored");
            pilot.plan=new WeekendPlan{mode=Discipline.TimeTrial,course=0,sky=Sky.Day,laps=1};
            ChangeCar(2);
            pilot.aids.abs=false;
            pilot.mirror=true;
            StartWeekend();
            yield return WaitPage(Page.Run);
            if(page!=Page.Run)yield break;
            inspectionDt=1/15f;
            testDrive=new Command{throttle=1,analog=true};
            for(int i=0;i<170&&!started;i++)yield return null;
            yield return WaitFrames(20);
            Verify(!source.isPlaying&&source.volume<.003f,"menu bus silent in driving");
            inspectionDt=1/60f;
            mixCapture.Begin(10.7f);
            music.Simulate(ClubMusic.Mode.Playing,"Harbour Run","SimGT",.4,115.2);
            music.PutCover(label);yield return Expose("Driving-Music",43);
            Verify(music.Blending&&sound.motor.level>0&&sound.motor.listening<1,"listening mix, car and external playback");
            yield return WaitFrames(69);
            Change(Page.Pause);
            yield return Expose("Pause-Music",43);
            Change(Page.Run);
            music.Simulate(ClubMusic.Mode.Paused,"Harbour Run","SimGT",4.5,115.2);
            yield return WaitFrames(45);
            Verify(!music.Blending&&sound.motor.listening==1,"normal mix after external pause");
            testDrive=new Command{brake=1,analog=true};
            yield return WaitFrames(25);
            yield return Expose("Braking",4);
            yield return WaitFrames(184);
            Verify(mixCapture.Finish(inspectionOutput,"Driving"),"real listener acceleration, brake, pause, stop");
            StartReplay();yield return WaitFrames(20);
            Verify(page==Page.Playback&&play&&sound.motor.level>0,"replay sound");
            if(page==Page.Playback){
                ToggleReplay();yield return WaitFrames(8);
                Verify(sound.motor.level==0,"replay pause mutes vehicle");
            }
        }
    }
}
