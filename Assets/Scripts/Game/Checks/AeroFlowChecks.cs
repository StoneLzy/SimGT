using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class RoadCar
    {
        internal Bounds OldMotionBounds=>new Bounds(new Vector3(0,model.height*.5f+.061f,model.BumperBias),
            new Vector3(model.width+.348f,model.height+.128f,model.length+.326f));
        internal void ProbeMotionBounds(Bounds bounds)=>MotionBounds=bounds;

        // Measure only active body attachments. Wheels have their own
        // rotation volumes. The lens must remain independent of ground
        // depth, tyre rotation, cockpit detail and wheel LOD.
        internal bool CheckBodyLimits(StreamWriter csv){
            var old=OldMotionBounds;
            var box=MotionBounds;
            float roof=-1;
            string part="";
            foreach(var f in hull.GetComponentsInChildren<MeshFilter>()){
                if(f.transform.parent!=hull||!f.sharedMesh)continue;
                float edge=f.transform.localPosition.y+f.sharedMesh.bounds.max.y;
                if(edge>roof){roof=edge;part=f.name;}
            }
            float error=Mathf.Max(Mathf.Abs(old.min.y-box.min.y),Mathf.Abs(old.extents.x-box.extents.x),
                                  Mathf.Abs(old.extents.z-box.extents.z));
            float clearance=box.max.y-roof;
            csv.WriteLine(FormattableString.Invariant($"{model.file},{setup.wing},{part},{roof:F6},{old.max.y:F6},{box.max.y:F6},{1000*clearance:F4},{error*1000:F5}"));
            return roof>0&&clearance>.0179f&&error<.000001f;
        }

        internal Bounds RaisedArea(){
            var old=OldMotionBounds;
            bool first=true;
            Bounds area=default;
            foreach(var f in hull.GetComponentsInChildren<MeshFilter>()){
                if(f.transform.parent!=hull||!f.sharedMesh||!f.sharedMesh.isReadable)continue;
                var offset=f.transform.localPosition;
                if(offset.y+f.sharedMesh.bounds.max.y<old.max.y)continue;
                foreach(var vertex in f.sharedMesh.vertices){
                    var q=vertex+offset;
                    if(q.y<=old.max.y)continue;
                    if(first){area=new Bounds(q,Vector3.zero);first=false;}
                    else area.Encapsulate(q);
                }
            }
            return area;
        }
    }

    public sealed partial class ClubGame
    {
        // Follow the same launch with a stationary long lens. Keep the
        // subject's image scale constant across the former 146 and 160 m
        // cutoffs so a change in blur cannot be attributed to a mesh swap.
        IEnumerator LongLensChecks(){
            FramePacer.Set(-1);pilot.quality=3;rig.SetQuality(3);
            pilot.guide=false;pilot.mirror=false;pilot.braking=false;
            pilot.art=0;pilot.view=0;pilot.exposure=100;
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            pilot.plan=new WeekendPlan{laps=3,course=3,mode=Discipline.Sprint,level=3,
                grid=4,sky=Sky.Day,period=DayPart.Morning};
            inspectionDt=.35f;StartWeekend(true);
            yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
            while(!started||race.time<13)yield return null;
            Change(Page.Pause);StartReplay();
            hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;captureVideo=true;
            SetAngle(Viewpoint.Free);rig.film.fixedMeter=true;
            var actor=cars[0];var cam=rig.camera;var film=rig.film;
            const float start=9.5f;
            var p=tape.At(start,0).pose;
            var eye=p.center-p.Forward*91+p.Right*31+Vector3.up*65;
            var localCentre=new Vector3(0,actor.model.height*.5f+.061f,actor.model.BumperBias);
            float depth=0;
            void Follow(Camera lens){
                var ray=actor.hull.TransformPoint(localCentre)-eye;
                depth=ray.magnitude;
                lens.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(ray));
                lens.fieldOfView=2*Mathf.Atan(lens.pixelHeight/(2*depth*145f))*Mathf.Rad2Deg;
                film.focalDistance=depth;
            }
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"telephoto.csv"));
            log.WriteLine("pass,frame,reel_time,speed_kmh,depth_m,bin_m,fov,mesh,shot");
            int w=Mathf.Min(710,Screen.width),h=Mathf.Min(636,Screen.height);
            var crop=new Texture2D(w,h,TextureFormat.RGB24,false);
            var end=new WaitForEndOfFrame();
            film.edges.matchTrialLens=Follow;
            try{
                foreach(string test in new[]{"Sharp","Before","After","Repeat","TemporalOld","TemporalNew"}){
                    bool early=test=="Before"||test=="Repeat"||test=="TemporalOld";
                    bool temporal=test=="TemporalOld"||test=="TemporalNew";
                    pilot.antialiasing=temporal?EdgeResolve.Auto:EdgeResolve.Hardware;ApplySampling();
                    pilot.speedBlur=test!="Sharp";
                    film.shutterTestLimit=early?146:Mathf.Infinity;
                    director.PhotoDefault();Scrub(start);
                    yield return WaitFrames(12);play=true;
                    float[] distances={132,144,147,155,161,173,181};
                    int next=0,uncovered=0;
                    for(int n=1;n<=196;n++){
                        yield return null;yield return end;
                        var look=actor.hull.InverseTransformDirection(cam.transform.forward);
                        var half=actor.MotionBounds.extents;
                        float far=depth+Mathf.Abs(look.x)*half.x+Mathf.Abs(look.y)*half.y+Mathf.Abs(look.z)*half.z;
                        if(!early&&test!="Sharp"&&far>=80/film.ShutterScale)uncovered++;
                        bool shot=next<distances.Length&&depth>=distances[next];
                        log.WriteLine(FormattableString.Invariant($"{test},{n},{reelTime:F6},{actor.pose.speed*3.6f:F3},{depth:F4},{1/film.ShutterScale:F4},{cam.fieldOfView:F5},{actor.DrawnBands},{shot}"));
                        if(!shot)continue;
                        crop.ReadPixels(new Rect((Screen.width-w)/2,(Screen.height-h)/2,w,h),0,0,false);
                        crop.Apply(false,false);
                        File.WriteAllBytes(Path.Combine(inspectionOutput,$"tele-{next}-{test}.png"),crop.EncodeToPNG());
                        if(++next==distances.Length)break;
                    }
                    play=false;log.Flush();
                    Verify(next==distances.Length&&uncovered==0,$"long lens {test} samples={next} outside bins={uncovered}");
                }
            }finally{
                film.edges.matchTrialLens=null;film.shutterTestLimit=Mathf.Infinity;
                film.fixedMeter=false;VFX.Drop(crop);captureVideo=false;
            }
            Back();yield return ReturnToClub();
        }

        IEnumerator AeroFlowChecks(){
            FramePacer.Set(-1);pilot.quality=3;rig.SetQuality(3);
            pilot.guide=false;pilot.mirror=false;pilot.braking=false;
            pilot.art=0;pilot.view=0;pilot.exposure=100;
            using(var csv=new StreamWriter(Path.Combine(inspectionOutput,"aero.csv"))){
                csv.WriteLine("model,wing,highest_part,surface_m,previous_m,current_m,clearance_mm,lower_or_width_change_mm");
                for(int k=0;k<Model.All.Length;k++){
                    var setup=Setup.Factory(k);
                    using(var actor=new RoadCar(transform,setup,false)){
                        for(int fit=0;fit<=2;fit++){
                            setup.wing=fit;actor.Fit(setup);
                            Verify(actor.CheckBodyLimits(csv),$"motion volume {actor.model.file} {fit}");
                        }
                    }
                    yield return null;
                    if(k%8==7)yield return Resources.UnloadUnusedAssets();
                }
            }
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"motion.csv"));
            log.WriteLine("model,pass,frame,reel_time,speed_kmh,x,y,w,h,centre_x,centre_y,depth");
            var end=new WaitForEndOfFrame();
            foreach(var file in new[]{"Civic","Uno","Hybrid"}){
                int index=Array.FindIndex(Model.All,m=>m.file==file);
                ChangeCar(index);
                var setup=Setup.Factory(index);
                setup.wing=file=="Hybrid"?0:2;
                pilot.garage[pilot.SlotIndex]=setup;
                pilot.plan=new WeekendPlan{laps=3,course=3,mode=Discipline.Sprint,level=3,
                    grid=2,sky=Sky.Day,period=DayPart.Noon};
                inspectionDt=.35f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started||race.time<14)yield return null;
                Change(Page.Pause);StartReplay();
                hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;captureVideo=true;
                SetAngle(Viewpoint.Free);rig.film.fixedMeter=true;
                var actor=cars[0];var cam=rig.camera;
                actor.detailProbe=0;actor.SelectMesh(true,actor.pose.center,1100);
                var box=actor.MotionBounds;
                var support=actor.RaisedArea();
                Verify(support.center.y>actor.OldMotionBounds.max.y,$"raised attachment {file} {support.center}");
                int w=Mathf.Min(996,Screen.width),h=Mathf.Min(244,Screen.height/2);
                var crop=new Texture2D(w,h+96,TextureFormat.RGB24,false);
                foreach(string test in new[]{"Sharp","Before","After","Repeat","TemporalOld","TemporalNew"}){
                    bool early=test=="Before"||test=="Repeat"||test=="TemporalOld";
                    bool temporal=test=="TemporalOld"||test=="TemporalNew";
                    pilot.antialiasing=temporal?EdgeResolve.Auto:EdgeResolve.Hardware;ApplySampling();
                    pilot.speedBlur=test!="Sharp";
                    actor.ProbeMotionBounds(early?actor.OldMotionBounds:box);
                    director.PhotoDefault();director.azimuth=137;director.elevation=7.5f;
                    director.zoom=.965f;director.offset=new Vector2(0,.355f);
                    Scrub(file=="Hybrid"?7.25f:11.25f);
                    yield return WaitFrames(12);play=true;
                    for(int n=1;n<=26;n++){
                        yield return null;yield return end;
                        if(n!=12&&n!=19&&n!=26)continue;
                        var pixel=cam.WorldToScreenPoint(actor.hull.TransformPoint(support.center));
                        int x=Mathf.Clamp(Mathf.RoundToInt(pixel.x)-w/2,0,Screen.width-w);
                        int y=Mathf.Clamp(Mathf.RoundToInt(pixel.y)-h/2,0,Screen.height-h);
                        Verify(pixel.z>0&&pixel.x>x&&pixel.x<x+w&&pixel.y>y&&pixel.y<y+h,$"{file} {test} visible attachment {pixel}");
                        crop.ReadPixels(new Rect(x,y,w,h),0,96,false);
                        crop.ReadPixels(new Rect(x,0,w,96),0,0,false);
                        crop.Apply(false,false);
                        File.WriteAllBytes(Path.Combine(inspectionOutput,$"{file}-{n}-{test}.png"),crop.EncodeToPNG());
                        log.WriteLine(FormattableString.Invariant($"{file},{test},{n},{reelTime:F6},{actor.pose.speed*3.6f:F3},{x},{y},{w},{h},{pixel.x:F3},{pixel.y:F3},{pixel.z:F4}"));
                    }
                    play=false;log.Flush();
                }
                actor.detailProbe=-1;actor.ProbeMotionBounds(box);
                VFX.Drop(crop);
                captureVideo=false;rig.film.fixedMeter=false;Back();yield return ReturnToClub();
            }
        }
    }
}
