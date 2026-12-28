using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // QA only. Read full player frames after transparency, post and UI.
        // This is a fixed-time replay, never an FPS measurement.
        bool captureVideo;
        IEnumerator Take(string name,int view,float seconds,int frames,float arc=0){
            float startYaw=director.azimuth;
            string folder=Path.Combine(inspectionOutput,name);
            Directory.CreateDirectory(folder);
            captureVideo=true;
            inspectionDt=1f/60f;playAngle=view;rate=1;hidden=true;
            Scrub(seconds);
            yield return WaitFrames(7);
            float initial=reelTime;
            bool record=suite=="soundfilm"||suite=="lightfilm"||suite=="driftfilm";
            if(record){
                sound.FilmPrint(true);
                sound.Balance(pilot.audio,false);
                mixCapture.FilmStart();
            }
            play=true;
            int written=0;
            var ready=new WaitForEndOfFrame();
            for(int j=0;j<frames;j++){
                if(arc!=0)director.azimuth=startYaw+arc*SMath.Smooth((j+1f)/frames);
                if(suite=="ridefilm"&&view==(int)Viewpoint.Passenger){
                    float lean=SMath.Smooth((j-30)*.008f)*SMath.Smooth((frames-26-j)*.008f);
                    director.LookAt(new Vector2(65*lean*Mathf.Sign(cars[subject].model.driverX),5*lean));
                }
                yield return null;
                yield return ready;
                if(Mathf.Abs(reelTime-initial-(j+1)/60f)>.003f)break;
                if(record)mixCapture.Print(sound.motor);
                Texture2D image=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder,j.ToString("D5")+".jpg"),image.EncodeToJPG(97));
                VFX.Drop(image);
                written++;
            }
            play=false;captureVideo=false;
            if(record){
                sound.FilmPrint(false);
                Verify(mixCapture.Finish(inspectionOutput,name),name+" frame-synchronised sound");
            }
            Verify(written==frames,$"{name} captured {written} frames at 1/60 s");
            yield return null;
        }
    }
}
