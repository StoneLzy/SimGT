using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // A fixed transform in the sprung chassis makes the painted panels
        // stationary. The reflected car still moves as the road banks, so
        // record both projection matrices for geometric registration.
        IEnumerator RainTraceChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=true;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            pilot.garage[pilot.SlotIndex].paint=7;
            pilot.plan=new WeekendPlan{laps=3,course=10,mode=Discipline.Sprint,
                level=3,grid=8,sky=Sky.Storm,period=DayPart.Night};
            inspectionDt=.35f;StartWeekend(true);
            yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
            while(!started||race.time<18)yield return null;
            Change(Page.Pause);StartReplay();
            hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;captureVideo=true;
            SetAngle(Viewpoint.Free);director.PhotoDefault();
            var actor=cars[0];var cam=rig.camera;var film=rig.film;
            film.fixedMeter=true;
            // Choose a side facing the track centre and avoid shooting
            // through traffic. Use a single timestamp for every take.
            float start=9.5f,side=1,best=-1e6f;
            for(float t=8.5f;t<14;t+=.25f){
                var m=tape.At(t+.4f,0);var p=m.pose.center;
                var section=race.road.At(m.station);
                float off=(new V2(p.x,p.z)-section.p).Dot(section.t.Right);
                float sign=off>0?-1:1;
                Vector3 boom=m.pose.Right*(4.2f*sign)-m.pose.Forward*8.3f;
                float clearance=6;
                for(int j=1;j<cars.Length;j++){
                    Vector3 q=tape.At(t+.4f,j).pose.center-p;
                    Vector3 projected=boom*Mathf.Clamp01(Vector3.Dot(boom,q)/boom.sqrMagnitude);
                    clearance=Mathf.Min(clearance,(q-projected).magnitude);
                }
                float score=clearance-.15f*Mathf.Abs(t-9.5f)-Mathf.Max(0,Mathf.Abs(off+4.2f*sign)-section.width+1);
                if(score>best){best=score;start=t;side=sign;}
            }
            void Attach(Camera lens){
                Vector3 eye=actor.hull.TransformPoint(new Vector3(4.2f*side,1.79f,-8.3f));
                Vector3 target=actor.hull.TransformPoint(new Vector3(0,.14f,-.25f));
                lens.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,actor.hull.up));
                lens.fieldOfView=36;film.aperture=0;film.focalDistance=(target-eye).magnitude;
            }
            var wait=new WaitForEndOfFrame();
            int h=Screen.height,w=Screen.width;
            int cw=Mathf.Min(w,Mathf.RoundToInt(h*.75556f)),ch=Mathf.RoundToInt(h*.65556f);
            int cx=(w-cw)/2,cy=Mathf.RoundToInt(h*.08519f);
            var crop=new Texture2D(cw,ch,TextureFormat.RGB24,false);
            Texture2D plane=null;
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"raintrace.csv"));
            log.Write("pass,frame,time,station,speed_kmh,night,hour,rain,film,sun,sky,age,dx,dy,faces,ray_cars,native,plane,screen_w,screen_h,x,y,w,h,mirror_w,mirror_h");
            foreach(string prefix in new[]{"body","wet"})
                for(int i=0;i<16;i++)log.Write(","+prefix+i);
            log.WriteLine();
            void Record(Matrix4x4 m){
                for(int j=0;j<16;j++)log.Write(","+m[j/4,j%4].ToString("G9",CultureInfo.InvariantCulture));
            }
            bool veilWasDisabled=film.rainAir.disabled;
            film.edges.matchTrialLens=Attach;
            try{
                foreach(string name in new[]{"Base","Probe","Floor","Rays","Hardware","Veil","Race","Repeat"}){
                    bool particles=name=="Race";
                    film.rainAir.disabled=!particles&&name!="Veil";
                    effects.rain.enabled=effects.spray.enabled=particles;
                    rig.probeTest=name=="Probe"?2:0;
                    rig.passTest=name=="Floor"?"Floor":null;
                    rig.tracing=name!="Rays";
                    pilot.antialiasing=name=="Hardware"?EdgeResolve.Hardware:EdgeResolve.Auto;
                    ApplySampling();Scrub(start);
                    // Equal even takes preserve opposite-face parity.
                    for(int i=0;i<12;i++){yield return null;yield return wait;}
                    play=true;
                    bool correct=true,mirror=false;
                    for(int i=1;i<=36;i++){
                        yield return null;yield return wait;
                        if(i<=12)continue;
                        int n=i-12;
                        var edge=film.edges;
                        var weather=rig.climate;
                        var here=actor.hull.localToWorldMatrix;
                        var body=cam.projectionMatrix*cam.worldToCameraMatrix*here;
                        var wet=Shader.GetGlobalMatrix("_PlaneVP")*here;
                        var image=Shader.GetGlobalTexture("_FloorMirror") as RenderTexture;
                        mirror=Shader.GetGlobalFloat("_MirrorsActive")>.5f;
                        var centres=Shader.GetGlobalVectorArray("_FaceCentres");
                        var origin=Shader.GetGlobalVector("_ProbeOrigin");
                        int mask=0;
                        for(int j=0;j<centres.Length;j++)
                            if(((Vector3)(centres[j]-origin)).sqrMagnitude<.000001f)mask|=1<<j;
                        int mw=image?image.width:0,mh=image?image.height:0;
                        float sun=Shader.GetGlobalVector("_SunEnergy").y;
                        float sky=Shader.GetGlobalVector("_SkyEnergy").y;
                        int native=Shader.GetGlobalFloat("_NativeTrace")>.5f?1:0;
                        log.Write(FormattableString.Invariant($"{name},{n},{reelTime:F7},{frame[0].station:F5},{actor.pose.speed*3.6f:F4},{weather.night:F7},{weather.localHour:F7},{weather.rainfall:F7},{rig.roadFilm:F7},{sun:G9},{sky:G9},{edge.Age},{edge.Offset.x:F6},{edge.Offset.y:F6},{mask},{rig.ReceiverCount},{native},{(mirror?1:0)},{w},{h},{cx},{cy},{cw},{ch},{mw},{mh}"));
                        Record(body);Record(wet);log.WriteLine();
                        correct&=Mathf.Abs((reelTime-start)*60-i)<.06f&&mirror==(name!="Floor")&&
                                 (name!="Probe"||mask==63)&&(name!="Rays"||rig.ReceiverCount==0);
                        crop.ReadPixels(new Rect(cx,cy,cw,ch),0,0,false);
                        var file=Path.Combine(inspectionOutput,$"{name}-{n:00}");
                        File.WriteAllBytes(file+".png",crop.EncodeToPNG());
                        if(name=="Base"&&image&&mirror){
                            // Retain just the vicinity of the vehicle in the
                            // untonemapped planar pass, before road ripples.
                            if(!plane)plane=new Texture2D(mw/2,mh*3/4,TextureFormat.RGBAHalf,false,true);
                            var prior=RenderTexture.active;
                            try{
                                RenderTexture.active=image;
                                plane.ReadPixels(new Rect(mw/4,0,plane.width,plane.height),0,0,false);
                                File.WriteAllBytes(file+".half",plane.GetRawTextureData());
                            }finally{RenderTexture.active=prior;}
                        }
                    }
                    play=false;log.Flush();
                    Verify(correct,"paired wet reflection frames "+name);
                }
            }finally{
                film.edges.matchTrialLens=null;film.fixedMeter=false;
                film.rainAir.disabled=veilWasDisabled;
                effects.rain.enabled=effects.spray.enabled=true;
                rig.probeTest=0;rig.passTest=null;rig.tracing=true;captureVideo=false;
                if(plane)VFX.Drop(plane);
                VFX.Drop(crop);
            }
            Back();yield return ReturnToClub();
        }
    }
}
