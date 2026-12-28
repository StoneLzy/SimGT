using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Freeze the road, exposure, lighting, viewing angle and paint.
        // Exchange a full-resolution subject for the same model in the
        // traffic layer, including normal LOD selection and trace priority.
        IEnumerator LensFleetChecks(bool sweep=false,int sampleDistance=46,bool headlights=false,bool moving=false){
            bool detail=sweep&&sampleDistance==4;
            FramePacer.Set(-1);pilot.quality=3;rig.SetQuality(3);
            pilot.antialiasing=moving?EdgeResolve.Auto:EdgeResolve.Hardware;ApplySampling();
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=moving;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            var end=new WaitForEndOfFrame();
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"lenses.csv"));
            log.WriteLine("file,sky,model,role,face,metres,state,side,part_tier,bands,traced,beam,brake,source_gain,x0,y0,x1,y1,ppm,water,time,phase,age,dx,dy,speed,range");
            foreach(Sky weather in sweep?new[]{Sky.Day}:new[]{Sky.Day,Sky.Storm}){
                pilot.plan=new WeekendPlan{laps=3,course=moving?3:10,mode=Discipline.Sprint,level=3,
                    grid=2,sky=weather,period=DayPart.Night};
                inspectionDt=.35f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started||race.time<13)yield return null;
                Change(Page.Pause);StartReplay();
                hidden=true;play=false;rate=1;inspectionDt=1f/60;captureVideo=true;subject=0;
                SetAngle(Viewpoint.Chase);Scrub(8.91f);
                var film=rig.film;var cam=rig.camera;
                film.fixedMeter=true;effects.spray.enabled=false;
                if(effects.rain!=null)effects.rain.enabled=false;
                yield return WaitFrames(8);
                var observer=cars[0];
                for(int i=1;i<cars.Length;i++)cars[i].root.SetActive(false);
                var actors=new RoadCar[2];actors[1]=observer;
                RoadCar target=null;
                bool hero=true,front=false;
                int state=0,distance=46,phase=0;
                float across=0,range=0;
                void Attach(Camera lens){
                    var p=frame[0].pose;
                    var m=target.model;
                    // At 78 m the forward camera crosses the outside
                    // wall of this bend. Turn the parked pair together,
                    // using the clear sight line of the rear test.
                    if(front&&distance==78&&!moving)p.yaw+=Mathf.PI;
                    p.lampTravel=state==0?(MotorPool.Retractable(target.setup.car)?.78f:0):1;
                    p.recordedLamps=true;p.stopLight=state==2?1:0;p.gear=state==3?0:1;
                    p.heights+=CarPose.Static(m).heights-CarPose.Static(observer.model).heights;
                    target.Pose(p);
                    var hull=target.hull;
                    int sign=front?1:-1;
                    Vector3 reference=hull.TransformPoint(0,.714f,m.BumperBias+sign*m.length*.5f);
                    range=distance-(moving?.38f*phase:0);
                    Vector3 offset=sign*range*hull.forward+across*hull.right;
                    Vector3 eye=reference+offset+.57f*hull.up;
                    // A tracking pan across the Fuji straight exercises
                    // the temporal filter with moving lamps.
                    Vector3 aim=reference+(moving?.024f*(phase-23.5f):0)*hull.right;
                    lens.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye,hull.up));
                    lens.fieldOfView=36;film.aperture=0;film.focalDistance=(reference-eye).magnitude;
                    if(sweep&&!moving){
                        // Move only the pixel grid. Keep world lights and
                        // view axes fixed, repeat phase 0 on the R35.
                        lens.ResetProjectionMatrix();
                        var projection=lens.projectionMatrix;
                        int j=phase%8;
                        projection.m02+=2f*((3*j+4)%8-4)/(8*lens.pixelWidth);
                        projection.m12+=2f*((j+4)%8-4)/(8*lens.pixelHeight);
                        lens.projectionMatrix=projection;
                    }
                    // The second car remains behind the lens. Keep its
                    // headlamps on so that they illuminate a preceding car
                    // identically on both runs.
                    var follower=frame[0].pose;
                    follower.yaw=p.yaw;
                    follower.center=eye+sign*3.12f*hull.forward-1.284f*hull.up;
                    follower.recordedLamps=true;follower.lampTravel=1;follower.stopLight=0;follower.gear=1;
                    observer.Pose(follower);
                    rig.FocusCar(hero?target:observer);
                }
                try{
                    for(int id=0;id<Model.All.Length;id++){
                        if(!sweep&&!IncludeTestModel(id))continue;
                        if(moving&&headlights&&id is not (3 or 5 or 23))continue;
                        if(moving&&!headlights&&id is not (0 or 5 or 7 or 29 or 36))continue;
                        if(detail&&id is not (4 or 6 or 12 or 16 or 17 or 23 or 29 or 30 or 33 or 35))continue;
                        var setup=Setup.Factory(id);setup.paint=7;
                        using(var main=new RoadCar(transform,setup,true))
                        using(var traffic=new RoadCar(transform,setup,false)){
                            bool close=id==0||id==2||id==3||id==5||id==10||id==11||id==16||
                                       id==23||id==29||id==30||id==31||id==34||id>=38;
                            int[] metres=close&&!sweep?new[]{7,19,46,78}:new[]{sampleDistance};
                            bool paired=true;
                            foreach(int d in metres){
                                distance=d;across=d==7?2.54f:d==19?1.38f:0;
                                float ppm=Screen.height*.5f/Mathf.Tan(Mathf.Deg2Rad*18)/distance;
                                int w=Mathf.Min(Screen.width,2*Mathf.CeilToInt(ppm*(moving?2.76f:1.725f))+16);
                                int h=Mathf.Min(Screen.height,2*Mathf.CeilToInt(ppm*.825f)+14);
                                int x=(Screen.width-w)/2,y=(Screen.height-h)/2;
                                var crop=new Texture2D(w,h,TextureFormat.RGB24,false);
                                foreach(bool head in new[]{false,true}){
                                    if(sweep&&head!=headlights)continue;
                                    front=head;
                                    foreach(bool player in new[]{true,false}){
                                        if(sweep&&player!=detail)continue;
                                        hero=player;
                                        target=actors[0]=hero?main:traffic;
                                        main.root.SetActive(hero);traffic.root.SetActive(!hero);
                                        rig.field=actors;film.edges.matchTrialLens=Attach;
                                        int stages=detail?4:front?2:3;
                                        const int frames=48;
                                        int count=moving?stages*frames:detail?stages:sweep?stages*(id==5?9:8):stages+(id==5?1:0);
                                        for(int image=0;image<count;image++){
                                            phase=moving?image%frames:sweep?image/stages:0;
                                            int shot=moving?image/frames:sweep?image%stages:image;
                                            state=shot==stages?1:shot;
                                            if(!moving||phase==0)director.Cut();
                                            if(moving&&phase==0){
                                                play=false;Scrub(8.91f);
                                                for(int k=0;k<10;k++){yield return null;yield return end;}
                                                play=true;
                                            }
                                            yield return null;yield return end;
                                            string face=front?"Head":"Tail",role=hero?"Own":"Other";
                                            string tag=weather+"-"+target.model.file+"-"+role+"-"+face+"-"+distance+"-"+shot;
                                            if(sweep)tag+="-"+phase;
                                            float energy=0;
                                            Vector3 a=default,b=default;
                                            if(state!=0){
                                                var lights=Shader.GetGlobalVectorArray(front?"_RoadLights":"_RoadStops");
                                                var forward=Shader.GetGlobalVectorArray("_LightAxis");
                                                var side=Shader.GetGlobalVectorArray("_LightAcross");
                                                int slot=hero?0:1;
                                                var source=lights[slot];
                                                Vector3 delta=(Vector3)side[slot]*(front?forward[slot].w:side[slot].w);
                                                a=cam.WorldToScreenPoint((Vector3)source-delta);
                                                b=cam.WorldToScreenPoint((Vector3)source+delta);
                                                energy=source.w;
                                                paired&=a.z>0&&b.z>0&&energy>0&&target.Beam>.999f;
                                            }
                                            int tier=(target.DrawnBands>>2)&3;
                                            paired&=!hero||tier==0;
                                            crop.ReadPixels(new Rect(x,y,w,h),0,0,false);
                                            File.WriteAllBytes(Path.Combine(inspectionOutput,tag+".png"),crop.EncodeToPNG());
                                            float density=ppm*distance/range;
                                            var edge=film.edges;
                                            if(moving)paired&=edge.Age==phase+11;
                                            log.WriteLine(FormattableString.Invariant($"{tag},{weather},{target.model.file},{role},{face},{distance},{shot},{across:F2},{tier},{target.DrawnBands},{(target.Traced?1:0)},{target.Beam:F6},{target.pose.stopLight:F6},{energy:F6},{a.x-x:F4},{a.y-y:F4},{b.x-x:F4},{b.y-y:F4},{density:F4},{rig.roadFilm:F5},{reelTime:F5},{phase},{edge.Age},{edge.Offset.x:F6},{edge.Offset.y:F6},{frame[0].pose.speed:F5},{range:F3}"));
                                            if(moving&&phase==frames-1)play=false;
                                        }
                                    }
                                }
                                VFX.Drop(crop);
                            }
                            film.edges.matchTrialLens=null;rig.field=cars;
                            log.Flush();
                            Verify(paired,"paired lamp roles "+weather+" "+target.model.file);
                        }
                        if(id%8==7){
                            yield return Resources.UnloadUnusedAssets();
                            // The async operation can resume before rendering.
                            // Start the next ten-frame warm-up at the same
                            // frame boundary as all other moving captures.
                            if(moving)yield return end;
                        }
                    }
                }finally{
                    film.edges.matchTrialLens=null;film.fixedMeter=false;
                    if(sweep)cam.ResetProjectionMatrix();
                    effects.spray.enabled=true;
                    if(effects.rain!=null)effects.rain.enabled=true;
                    rig.field=cars;captureVideo=false;
                    for(int i=1;i<cars.Length;i++)cars[i].root.SetActive(true);
                }
                Back();yield return ReturnToClub();
            }
        }
    }
}
