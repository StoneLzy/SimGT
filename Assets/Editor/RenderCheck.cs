using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System;
using System.IO;
using Object=UnityEngine.Object;

namespace SimGT.Editor
{
    // GPU-only offline check using exactly the same real-time assets, materials
    // and cameras as the game. Invoke with -executeMethod SimGT.Editor.RenderCheck.Run.
    public static class RenderCheck
    {
        static void Save(Camera c,string dir,string file)
        {
            var t=c.targetTexture;
            var old=RenderTexture.active;
            c.Render();
            RenderTexture.active=t;
            var tex=new Texture2D(t.width,t.height,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,t.width,t.height),0,0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir,file+".png"),tex.EncodeToPNG());
            Object.DestroyImmediate(tex);RenderTexture.active=old;
            Debug.Log("Captured "+file);
        }
        // Parallel light strips reveal discontinuities in the curvature of
        // a pressed panel, independently of the scene capture or hit buffer.
        static Cubemap InspectionLights(){
            const int N=384;
            var map=new Cubemap(N,TextureFormat.RGBAHalf,true);
            var pixels=new Color[N*N];
            for(int f=0;f<6;f++){
                for(int y=0;y<N;y++)for(int x=0;x<N;x++){
                    float u=2*(x+.5f)/N-1,v=2*(y+.5f)/N-1;
                    float h=(f==2?1:f==3?-1:-v)/Mathf.Sqrt(1+u*u+v*v);
                    float e=.022f+5.88f*Mathf.SmoothStep(0,1,Mathf.Clamp01((Mathf.Cos(33*h)-.34f)*4.5f));
                    pixels[y*N+x]=new Color(e,e,e,1);
                }
                map.SetPixels(pixels,(CubemapFace)f);
            }
            map.Apply();return map;
        }
        // The same body, focal length, exposure and sun for every sample.
        // Changing the colour must not change the exposure measurement.
        static void Swatches(Transform root,LightingRig rig,string path,bool extended){
            rig.SetQuality(3);
            var cam=rig.camera;
            var t=Setup.Factory(5);
            using var car=new RoadCar(root,t);
            car.SeatDriver();
            rig.field=new[]{car};
            rig.tracing=true;
            foreach(int course in new[]{0,-1}){
                using var venue=new Scenery(root,course);
                Road road=course<0?null:VFX.Course(course);
                foreach(var sky in course<0||!extended?new[]{Sky.Day}:new[]{Sky.Day,Sky.Sunset,Sky.Rain}){
                    rig.Conditions(course,sky);
                    rig.film.adaptation=0;
                    if(course>=0)rig.AdvanceSky(Weather.At(sky,17.4f,true),Weather.Film(sky,17.4f));
                    int v=0;
                    foreach(var eye in new[]{new Vector3(-6.87f,1.4f,9.89f),new Vector3(7.08f,1.5f,-9.3f),
                           new Vector3(-10.2f,1.29f,-1.58f),new Vector3(.16f,2.26f,-7.21f),new Vector3(-2.19f,1.25f,2.35f)}){
                        if(v>=2&&(!extended||sky!=Sky.Day))break;
                        var pose=CarPose.Static(car.model);
                        if(course>=0){
                            var e=new Entrant(0,"TEST",new Vehicle(road,t,new Assists()),1);
                            e.car.Reset(new[]{83,1372,1578,461,83}[v],0,0);
                            pose=CarPose.Get(e);
                        }
                        var p=pose.center;
                        var rot=pose.Orientation;
                        var aim=p+rot*(v==4?new Vector3(-.836f,.801f,1.07f):new Vector3(0,.695f,car.model.BumperBias));
                        var point=p+rot*eye;
                        if(course<0&&v<4||v==2)point=Vector3.Lerp(aim,point,v==2?.546f:.69f);
                        cam.transform.position=point;
                        cam.transform.LookAt(aim);
                        float half=new[]{1.306f,1.34f,1.61f,1.04f,.313f}[v];
                        cam.fieldOfView=2*Mathf.Atan2(half,Vector3.Distance(point,aim))*Mathf.Rad2Deg;
                        rig.film.focalDistance=(point-aim).magnitude;
                        rig.film.exposure=rig.metering;
                        string shot=(course<0?"Studio":sky.ToString())+"-"+v++;
                        foreach(var paint in new[]{(7,0),(1,0),(6,0),(2,0),(3,1),(7,1),(3,2),(10,3),(7,4)}){
                            if(v>2&&paint.Item1!=7||sky!=Sky.Day&&paint.Item2>0)continue;
                            if(!extended&&paint.Item1!=7&&paint.Item1!=1&&paint.Item1!=6)continue;
                            t.paint=paint.Item1;t.finish=paint.Item2;t.accent=8;
                            car.Fit(t);car.Pose(pose);
                            rig.FocusCar(car);rig.Capture(p,Vector3.up,true);
                            Save(cam,path,shot+"-"+t.paint+"-"+t.finish);
                        }
                    }
                }
            }
            rig.film.adaptation=1;rig.field=null;
        }
        public static void Run()
        {
            Debug.Log("SimGT GPU "+SystemInfo.graphicsDeviceType+" "+SystemInfo.graphicsDeviceName);
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
                throw new Exception("Graphics device required for render test.");
            string path=Environment.GetEnvironmentVariable("SIMGT_CAPTURE")??".work/Frames";
            Directory.CreateDirectory(path);
            string checks=Environment.GetEnvironmentVariable("SIMGT_SET")??"studio,track";
            int width=int.Parse(Environment.GetEnvironmentVariable("SIMGT_WIDTH")??"1440");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("Inspection");
            var target=RenderTexture.GetTemporary(width,Mathf.RoundToInt(width*.5625f),24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
            var rig=new LightingRig(root.transform,2);
            var cam=rig.camera;cam.enabled=false;cam.targetTexture=target;cam.aspect=(float)target.width/target.height;
            if(checks.Contains("swatch"))Swatches(root.transform,rig,path,checks.Contains("series"));
            if(checks.Contains("panels")){
                rig.SetQuality(3);
                var strip=InspectionLights();
                var road=VFX.Course(0);
                using var venue=new Scenery(root.transform,0);
                rig.Conditions(0,Sky.Day);
                var t=Setup.Factory(5);
                using var car=new RoadCar(root.transform,t);
                car.SeatDriver();
                var e=new Entrant(0,"TEST",new Vehicle(road,t,new Assists()),1);
                rig.field=new[]{car};
                int k=0;
                foreach(var eye in new[]{
                    new Vector3(-7.8f,3.12f,-6.61f),new Vector3(-7.5f,1.56f,-3.11f),new Vector3(7.44f,1.72f,4.37f),
                    new Vector3(6.13f,1.841f,-9.727f),new Vector3(-2.68f,1.338f,-7.371f),
                    new Vector3(-3.47f,1.491f,8.387f),new Vector3(-9.02f,4.71f,11.78f),
                    new Vector3(4,2,-2.728f),new Vector3(-8,.727f,1.6f)
                }){
                    int station=k<3?1372:k<6?83:1578;
                    e.car.Reset(station,0,25);
                    var state=new Motion(e);
                    car.Pose(state.pose);
                    var p=state.pose.center;
                    var rot=state.pose.Orientation;
                    var aim=p+rot*new Vector3(0,.673f,car.model.BumperBias);
                    var point=p+rot*eye;
                    cam.transform.position=point;
                    cam.transform.LookAt(aim);
                    float span=Mathf.Abs(eye.normalized.x)*1.009f+1.123f;
                    cam.fieldOfView=2*Mathf.Atan2(span,Vector3.Distance(aim,point))*Mathf.Rad2Deg;
                    rig.film.focalDistance=(point-aim).magnitude;
                    rig.film.exposure=rig.metering;
                    foreach(bool trace in new[]{true,false}){
                        rig.tracing=trace;rig.FocusCar(car);rig.Capture(p,Vector3.up,true);
                        Save(cam,path,"R35-"+k+(trace?"-ray":"-scene"));
                    }
                    var env=Shader.GetGlobalTexture("_Environment");
                    Shader.SetGlobalTexture("_Environment",strip);
                    Save(cam,path,"R35-"+k+"-bars");
                    Shader.SetGlobalTexture("_Environment",env);
                    k++;
                }
                Object.DestroyImmediate(strip);
                rig.tracing=true;rig.field=null;
            }
            if(checks.Contains("roof")){
                rig.SetQuality(3);
                var t=Setup.Factory(3);
                using(var venue=new Scenery(root.transform,-1)){
                    rig.Conditions(-1,Sky.Day);
                    using var car=new RoadCar(root.transform,t);
                    car.SeatDriver();
                    rig.FocusCar(car);
                    foreach(int top in new[]{1,2}){
                        t.roof=top;car.Fit(t);
                        int j=0;
                        foreach(var eye in new[]{
                            new Vector3(5.33f,1.34f,.163f),new Vector3(3.68f,1.98f,4.69f),
                            new Vector3(-3.96f,2.42f,-4.81f),new Vector3(-.7f,2.55f,-1.28f),
                            new Vector3(2.59f,1.253f,.237f),new Vector3(-.025f,1.467f,-3.126f)}){
                            cam.transform.position=eye;
                            cam.transform.LookAt(new Vector3(0,j<3?.742f:1.039f,j<3?car.model.BumperBias:0));
                            cam.fieldOfView=j<3?30:26;
                            rig.Capture(Vector3.zero,Vector3.up,true);
                            Save(cam,path,"Spider-"+top+"-"+j++);
                        }
                    }
                }
                using(var venue=new Scenery(root.transform,1)){
                    rig.Conditions(1,Sky.Rain);
                    t.roof=1;
                    var road=VFX.Course(1);
                    using var car=new RoadCar(root.transform,t,true,false,.99f);
                    car.SeatDriver();rig.field=new[]{car};
                    var e=new Entrant(0,"RAIN",new Vehicle(road,t,new Assists(),1),1);
                    e.car.Reset(2484,1.5f,25);
                    var state=new Motion(e);car.Pose(state.pose);
                    var director=new Director(rig);var pilot=new Pilot();
                    rig.AdvanceSky(Weather.At(Sky.Rain,11.73f,false),1);
                    foreach(Viewpoint angle in new[]{Viewpoint.Chase,Viewpoint.Cockpit}){
                        director.Cut();director.Track(road,state,car,pilot,angle,false,0);
                        Save(cam,path,"Spider-"+angle);
                    }
                    rig.field=null;
                }
            }
            if(checks.Contains("pair")){
                using var venue=new Scenery(root.transform,-1);
                rig.SetQuality(3);rig.Conditions(-1,Sky.Day);
                var blue=Setup.Factory(2);blue.paint=6;blue.finish=1;
                var amber=Setup.Factory(3);amber.paint=4;amber.stripes=1;amber.accent=1;
                using var lead=new RoadCar(root.transform,blue);
                using var rival=new RoadCar(root.transform,amber,false);
                rig.field=new[]{lead,rival};
                int index=0;
                foreach(float offset in new[]{-.74f,1.02f}){
                    var pose=CarPose.Static(rival.model);pose.center=new Vector3(3.143f,0,offset);
                    rival.Pose(pose);
                    cam.transform.position=new Vector3(1.811f,1.031f,-.963f);
                    cam.transform.LookAt(new Vector3(.851f,.817f,.057f));cam.fieldOfView=45;
                    foreach(bool use in new[]{false,true}){
                        rig.tracing=use;rig.FocusCar(lead);rig.Capture(Vector3.zero,Vector3.up,true);
                        Save(cam,path,"Reflect-"+index+"-"+(use?"Trace":"Probe"));
                    }
                    index++;
                }
                cam.transform.position=new Vector3(1.703f,1.127f,4.379f);
                cam.transform.LookAt(new Vector3(1.21f,.647f,.071f));cam.fieldOfView=45;
                rig.Capture(Vector3.zero,Vector3.up,true);
                Save(cam,path,"Reflect-wide");rig.field=null;
            }
            if(checks.Contains("studio")){
                using var venue=new Scenery(root.transform,-1);
                rig.Conditions(-1,Sky.Day);
                foreach(var car in checks.Contains("all")?new[]{0,1,2,3,4,5}:new[]{2,0,3}){
                    var t=Setup.Factory(car);
                    if(checks.Contains("tune")){t.stripes=5;t.wing=2;t.rims=3;t.splitter=1;t.ride=-17;t.finish=1;}
                    using var viz=new RoadCar(root.transform,t);
                    rig.FocusCar(viz);
                    if(checks.Contains("detail")){
                        var state=CarPose.Static(viz.model);
                        for(int j=0;j<4;j++){
                            bool rear=j==0||j==3;
                            var side=rear?-1:1;
                            state.stopLight=state.brake=j==3?1:0;
                            state.gear=j==3?0:1;
                            viz.Pose(state);
                            var spot=new Vector3(.286f,.682f,viz.model.BumperBias+side*(.5f*viz.model.length-.19f));
                            cam.transform.position=spot+new Vector3(.349f,.179f,side*1.712f);
                            cam.transform.LookAt(spot);cam.fieldOfView=32;
                            if(j==2){
                                spot=new Vector3(.5f*viz.model.width,viz.model.radiusF,.5f*viz.model.wheelbase);
                                cam.transform.position=spot+new Vector3(1.381f,.262f,.662f);
                                cam.transform.LookAt(spot);cam.fieldOfView=33;
                            }
                            rig.Capture(Vector3.zero,Vector3.up,true);
                            Save(cam,path,"Inspect-"+car+"-"+j);
                        }
                        viz.Pose(CarPose.Static(viz.model));
                        viz.ToggleLights();
                        for(int j=0;j<3;j++){
                            if(j!=0&&car!=0&&j!=2)continue;
                            viz.MoveLights(j==0?.196f:0);
                            cam.transform.position=new Vector3(j==2?.373f:1.862f,j==2?.855f:1.272f,j==2?3.39f:4.712f);
                            cam.transform.LookAt(new Vector3(j==2?.428f:0,.641f,j==2?1.83f:.511f));cam.fieldOfView=j==2?27:26;
                            rig.Capture(Vector3.zero,Vector3.up,true);
                            Save(cam,path,"Lamps-"+car+"-"+j);
                        }
                        viz.ToggleLights();viz.MoveLights(0);
                    }
                    foreach(var k in new[]{0,1}){
                        cam.transform.position=new Vector3(4.651f,1.635f,k==0?5.694f:-5.671f);
                        cam.transform.LookAt(new Vector3(0,.72f,viz.model.BumperBias));cam.fieldOfView=24;
                        rig.Capture(Vector3.zero,Vector3.up,true);
                        Save(cam,path,"Bay-"+car+"-"+k);
                    }
                }
            }
            if(checks.Contains("mount")){
                rig.SetQuality(3);
                var road=VFX.Course(3);
                using var site=new Scenery(root.transform,3);
                foreach(var sky in checks.Contains("weather")?new[]{Sky.Day,Sky.Sunset,Sky.Rain}:new[]{Sky.Day}){
                    rig.Conditions(3,sky);
                    foreach(int s in new[]{0,1675,1710,1732,1977,2806,2903,2935,2970,3409,3580,3600}){
                        var p=road.At(s).Point3(0,s==0?33.5f:1.55f);
                        cam.transform.position=p;
                        cam.transform.LookAt(new Vector3(-18121.5f,1852,-1135.7f));
                        cam.fieldOfView=24;
                        rig.Capture(p,Vector3.up,true);
                        Save(cam,path,"GP-FJ-"+sky+"-"+s);
                    }
                }
            }
            if(checks.Contains("east")){
                rig.SetQuality(3);
                for(int site=2;site<Tracks.Count;site++){
                    var road=VFX.Course(site);
                    using var venue=new Scenery(root.transform,site);
                    var director=new Director(rig);
                    var pilot=new Pilot{quality=3};
                    var t=Setup.Factory(5);
                    using var car=new RoadCar(root.transform,t);
                    car.SeatDriver();
                    var e=new Entrant(0,"TEST",new Vehicle(road,t,new Assists()),1);
                    rig.FocusCar(car);
                    int[] points=site==2?
                        new[]{-200,-104,-39,41,216,280,545,699,1048,1290,1691,2209,2410,2479,2505,2534,2571,2878,3500,3793,4241,4887,4915,5011,5310,5457}:
                        new[]{-556,-374,-222,-37,60,231,285,499,628,714,865,1040,1192,1447,1710,1878,2125,2430,2734,2821,2892,3089,3251,3454,3655};
                    foreach(var sky in checks.Contains("weather")?new[]{Sky.Day,Sky.Rain,Sky.Sunset}:new[]{Sky.Day}){
                        rig.Conditions(site,sky);
                        venue.Animate(42);
                        foreach(int s in points){
                            float station=s<0?road.length+s:s;
                            if(sky!=Sky.Day&&s>321&&s<2300&&s%2==0)continue;
                            e.car.Reset(station,0,43);
                            var state=new Motion(e);car.Pose(state.pose);
                            var at=road.At(s);
                            if(checks.Contains("hero")){
                                director.Cut();
                                director.Track(road,state,car,pilot,Viewpoint.Chase,false,0);
                            }else{
                                car.root.SetActive(false);
                                cam.transform.position=at.Point3(0,1.49f);
                                cam.transform.LookAt(road.At(s+31).Point3(0,2.29f));
                                cam.fieldOfView=43;
                                rig.Capture(at.Point3(),Vector3.up,true);
                            }
                            Save(cam,path,"GP-"+road.code+"-"+sky+"-"+s);
                        }
                    }
                }
            }
            if(checks.Contains("grove")){
                rig.SetQuality(3);
                for(int venueIndex=0;venueIndex<2;venueIndex++){
                    var road=VFX.Course(venueIndex);
                    using var venue=new Scenery(root.transform,venueIndex);
                    foreach(var sky in checks.Contains("weather")?new[]{Sky.Day,Sky.Rain,Sky.Sunset}:new[]{Sky.Day}){
                        rig.Conditions(venueIndex,sky);
                        foreach(int s in venueIndex==0?new[]{56,155,271,444,768,1265,1441}:new[]{354,1541,2145,2336,2434,2484,2558,2667,2798}){
                            var at=road.At(s);
                            var view=road.At(s+31);
                            float right=venueIndex==0?(s<200?6:0):0;
                            cam.transform.position=at.Point3(0,1.49f);
                            cam.transform.LookAt(view.Point3(right,2.4f));
                            cam.fieldOfView=33;
                            rig.Capture(at.Point3(),Vector3.up,true);
                            Save(cam,path,"Grove-"+road.code+"-"+sky+"-"+s);
                            if((s==155||s==2484)&&checks.Contains("light")){
                                rig.film.contact=0;
                                Save(cam,path,"Open-"+road.code+"-"+sky+"-"+s);
                                rig.film.contact=1.083f;
                            }
                        }
                    }
                }
            }
            if(checks.Contains("track")){
                for(int course=0;course<2;course++){
                    var road=VFX.Course(course);
                    using var venue=new Scenery(root.transform,course);
                    foreach(var sky in checks.Contains("weather")?new[]{Sky.Day,Sky.Rain,Sky.Sunset}:new[]{Sky.Day}){
                        rig.Conditions(course,sky);
                        int car=course==0?0:2;
                        var t=Setup.Factory(car);
                        using var viz=new RoadCar(root.transform,t,true,false,sky==Sky.Day?.04f:1);
                        viz.SeatDriver();
                        rig.FocusCar(viz);
                        var v=new Vehicle(road,t,new Assists());
                        var entrant=new Entrant(0,"TEST",v,1);
                        foreach(float s in course==0?new float[]{-48,224,828,1270}:new float[]{-67,478,2421,2516,2850}){
                            v.Reset(s,0);
                            var p=CarPose.Get(entrant);viz.Pose(p);
                            cam.transform.position=p.center+p.Orientation*new Vector3(0,1.871f,-6.47f);
                            cam.transform.LookAt(p.center+p.Orientation*new Vector3(0,.607f,3.07f));
                            cam.fieldOfView=54;
                            rig.Capture(p.center,p.Orientation*Vector3.up,true);
                            Save(cam,path,road.code+"-"+sky+"-"+(int)s);
                        }
                    }
                }
            }
            if(checks.Contains("transition")){
                var road=VFX.Course(0);
                using var stage=new Scenery(root.transform,0);
                rig.SetQuality(3);
                var t=Setup.Factory(2);t.paint=3;
                using var car=new RoadCar(root.transform,t,true,false,.98f);
                car.SeatDriver();rig.field=new[]{car};
                var e=new Entrant(0,"RAIN",new Vehicle(road,t,new Assists()),1);
                e.car.Reset(-47,2.23f,28);
                var state=new Motion(e);car.Pose(state.pose);
                var director=new Director(rig);
                var pilot=new Pilot();
                foreach(var sky in new[]{Sky.Showers,Sky.Clearing}){
                    rig.Conditions(0,sky);
                    foreach(int clock in new[]{1,27,47,66,98,150,252}){
                        var w=Weather.At(sky,clock,true);
                        rig.AdvanceSky(w,w.water);
                        foreach(Viewpoint view in new[]{Viewpoint.Chase,Viewpoint.Cockpit}){
                            director.Cut();director.Track(road,state,car,pilot,view,false,0);
                            Save(cam,path,sky+"-"+view+"-"+clock);
                        }
                    }
                }
                rig.field=null;
            }
            if(checks.Contains("flare")){
                for(int place=0;place<=1;place++){
                    var road=VFX.Course(place);
                    using var venue=new Scenery(root.transform,place);
                    rig.Conditions(place,Sky.Sunset);
                    var director=new Director(rig);var pilot=new Pilot();
                    var t=Setup.Factory(2);
                    using var car=new RoadCar(root.transform,t,true,false,.98f);
                    car.SeatDriver();rig.field=new[]{car};
                    var e=new Entrant(0,"TEST",new Vehicle(road,t,new Assists()),1);
                    foreach(int station in place==0?new[]{1856,1874,1887,1901,1917}:new[]{-97,-67,-20,24,88,147,190,232,286,360,419,1226,1310,1462}){
                        e.car.Reset(station,road.At(station).line,31);
                        e.car.steer=Mathf.Clamp(e.car.current.lineK*3.6f,-.1f,.1f);
                        var state=new Motion(e);
                        car.Pose(state.pose);
                        rig.AdvanceSky(Weather.At(Sky.Sunset,19,place==0),0);
                        director.Cut();director.Track(road,state,car,pilot,Viewpoint.Cockpit,false,0);
                        Save(cam,path,"Sun-"+road.code+"-"+station);
                        if(checks.Contains("compare")){
                            rig.film.solarStrength=0;
                            Save(cam,path,"Bare-"+road.code+"-"+station);
                        }
                    }
                    rig.field=null;
                }
            }
            if(checks.Contains("storm")){
                var road=VFX.Course(0);
                using var venue=new Scenery(root.transform,0);
                rig.Conditions(0,Sky.Rain);
                var director=new Director(rig);var pilot=new Pilot();
                var t=Setup.Factory(2);t.paint=1;
                using var leader=new RoadCar(root.transform,t,false,false,.98f);
                var lead=new Entrant(1,"GT",new Vehicle(road,t,new Assists()),1);
                lead.car.Reset(847,road.At(847).line,24);
                leader.Pose(CarPose.Get(lead));
                for(int j=0;j<6;j++){
                    t=Setup.Factory(j);
                    using var car=new RoadCar(root.transform,t,true,false,.98f);
                    car.SeatDriver();rig.field=new[]{car,leader};
                    var e=new Entrant(0,"TEST",new Vehicle(road,t,new Assists()),1);
                    e.car.Reset(829,road.At(829).line,24);e.car.steer=.044f;
                    var state=new Motion(e);car.Pose(state.pose);
                    for(int i=0;i<4;i++){
                        float clock=(5f+i*.164f)/.812f-.129f*j;
                        rig.AdvanceSky(Weather.At(Sky.Rain,clock,true),1);
                        director.Cut();director.Track(road,state,car,pilot,Viewpoint.Cockpit,false,0);
                        Save(cam,path,"Glass-"+j+"-"+i);
                    }
                    car.Inside(false);
                    cam.transform.position=state.pose.center+state.pose.Orientation*new Vector3(.513f,1.63f,2.41f);
                    cam.transform.LookAt(state.pose.center+state.pose.Orientation*new Vector3(0,1.07f,.632f));cam.fieldOfView=36;
                    rig.Capture(state.pose.center,Vector3.up,true);
                    Save(cam,path,"Sweep-"+j);rig.field=null;
                }
            }
            if(checks.Contains("cabin")){
                var road=VFX.Course(0);
                using var venue=new Scenery(root.transform,0);
                rig.Conditions(0,Sky.Day);
                var director=new Director(rig);
                var pilot=new Pilot();
                var yellow=Setup.Factory(3);yellow.paint=4;
                using var pursuing=new RoadCar(root.transform,yellow,false,false,1);
                pursuing.root.SetActive(checks.Contains("mirror"));
                pursuing.SeatDriver();
                var back=new Entrant(1,"CHASER",new Vehicle(road,yellow,new Assists()),2);
                for(int i=0;i<Model.All.Length;i++){
                    var t=Setup.Factory(i);
                    using var car=new RoadCar(root.transform,t);
                    car.SeatDriver();
                    var e=new Entrant(0,"TEST",new Vehicle(road,t,new Assists()),1);
                    e.car.Reset(-64,0);
                    var state=new Motion(e);
                    car.Pose(state.pose);
                    back.car.Reset(-71.1f,Mathf.Sign(car.model.driverX)*2.966f);
                    pursuing.Pose(CarPose.Get(back));
                    if(pursuing.root.activeSelf)rig.field=new[]{car,pursuing};
                    director.Cut();
                    director.Track(road,state,car,pilot,Viewpoint.Cockpit,false,0);
                    Save(cam,path,"Cabin-"+i);
                    if(checks.Contains("instruments")&&(i==2||i==3||i==5)){
                        var test=state.pose;
                        test.rpm=6270;test.speed=44.7f;test.throttle=.63f;test.boost=.86f;
                        car.Pose(test);
                        string vehicle=i==2?"34":i==3?"458":"35";
                        var at=car.hull.TransformPoint(i==2?new Vector3(-.027f,.921f,.488f):
                            i==3?new Vector3(-.343f,.853f,.686f):new Vector3(-.016f,.877f,.329f));
                        cam.transform.position=at+car.hull.TransformDirection(i==3?0:i==2?.089f:-.117f,.091f,-.387f);
                        cam.transform.LookAt(at);cam.fieldOfView=i==3?39:26;
                        rig.Capture(test.center,Vector3.up,true);Save(cam,path,"Data-"+vehicle);
                        director.Cut();director.Track(road,state,car,pilot,Viewpoint.Cockpit,false,0);
                        Save(cam,path,"Dashboard-"+vehicle);car.Pose(state.pose);
                    }
                    if(checks.Contains("mirror")){
                        int step=0;
                        foreach(float distance in new[]{18,8,4.7f,2.55f}){
                            back.car.Reset(-64-distance,Mathf.Sign(car.model.driverX)*(distance>13?.52f:2.966f));
                            pursuing.Pose(CarPose.Get(back));director.Cut();
                            director.Track(road,state,car,pilot,Viewpoint.Cockpit,false,0);
                            Save(cam,path,"Mirror-"+i+"-"+step++);
                        }
                        rig.field=null;pursuing.root.SetActive(false);
                    }
                    if(checks.Contains("driver")){
                        var turn=state.pose;turn.steer=.121f;turn.speed=24;turn.rpm=6240;
                        car.Pose(turn);
                        rig.Capture(turn.center,turn.Orientation*Vector3.up,true);
                        Save(cam,path,"CabinTurn-"+i);
                        if(checks.Contains("locks")&&(i==2||i==3)){
                            int k=0;
                            foreach(float lockAngle in new[]{-250,-205,-120,-90,-56,0,21,55,85,102,117,133,147,163,184,216,270,315,440}){
                                turn.steer=lockAngle/(13.3f*Mathf.Rad2Deg);
                                car.Pose(turn);
                                Save(cam,path,"Lock-"+i+"-"+(k++).ToString("00"));
                            }
                        }
                        car.Inside(false);
                        cam.transform.position=turn.center+turn.Orientation*new Vector3(car.model.driverX+Mathf.Sign(car.model.driverX)*1.23f,1.32f,1.46f);
                        cam.transform.LookAt(car.SeatPoint(Viewpoint.Cockpit));cam.fieldOfView=29;
                        rig.Capture(turn.center,turn.Orientation*Vector3.up,true);
                        Save(cam,path,"Driver-"+i);
                    }
                    pursuing.root.SetActive(checks.Contains("mirror"));
                }
            }
            if(checks.Contains("pit")){
                for(int course=checks.Contains("newpit")?2:0;course<(checks.Contains("newpit")?4:2);course++){
                    var road=VFX.Course(course);
                    using var venue=new Scenery(root.transform,course);
                    rig.Conditions(course,Sky.Day);
                    var director=new Director(rig);
                    var pilot=new Pilot();
                    var t=Setup.Factory(course==0?2:3);
                    using var car=new RoadCar(root.transform,t);
                    using var team=new ServiceTeam(root.transform);
                    car.SeatDriver();
                    var e=new Entrant(0,"TEST",new Vehicle(road,t,new Assists()),1);
                    var d=road.Bay(road.box,road.box,road.At(road.box).lane);
                    e.car.Reset(road.box,d);
                    e.service=Service.Stop;
                    foreach(var step in new[]{.25f,1.11f,1.75f,2.36f,2.88f,3.52f,4.2f,5.41f}){
                        e.boxTime=step;
                        var state=new Motion(e);
                        car.Pose(state.pose);
                        team.Show(new[]{car},new[]{state});
                        director.Cut();
                        director.Track(road,state,car,pilot,Viewpoint.Chase,false,0);
                        Save(cam,path,"Stop-"+course+"-"+Mathf.RoundToInt(step*100));
                    }
                }
            }
            cam.targetTexture=null;RenderTexture.ReleaseTemporary(target);
            rig.Dispose();
            Object.DestroyImmediate(root);
        }
    }
}
