using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Same fixed lenses before and after a stadium light bake. Aim at
        // both decks of T1, the backs of two seating structures, the
        // parking aprons and open water. The local reflection probe and
        // culling origin still follow a real replay near the measured point.
        IEnumerator LandBankChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            var args=Environment.GetCommandLineArgs();
            int filter=Array.IndexOf(args,"-landsite");
            var sites=filter>=0&&filter+1<args.Length?args[filter+1].Split(','):new[]{"YM","DY"};
            var cam=rig.camera;
            Vector3 anchor=default,look=default;
            float fov=47;
            bool plain=false,mute=false;
            int vehicleLamps=0;
            Vector4 casters=default;
            void Restore(Camera current){
                if(current!=cam||!mute)return;
                Shader.SetGlobalInt("_LightCount",vehicleLamps);
                Shader.SetGlobalVector("_CasterArea",casters);
                mute=false;
            }
            void Survey(Camera current){
                if(current!=cam)return;
                current.transform.SetPositionAndRotation(anchor,Quaternion.LookRotation(look-anchor));
                current.fieldOfView=fov;current.ResetProjectionMatrix();
                current.cullingMask=VFX.SceneryMask;
                if(plain&&!mute){
                    vehicleLamps=Shader.GetGlobalInt("_LightCount");
                    casters=Shader.GetGlobalVector("_CasterArea");
                    Shader.SetGlobalInt("_LightCount",0);
                    FloodShadows.Clear();
                    mute=true;
                }
                effects.verge.Show(current,3);
            }
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"sightlines.csv"));
            log.WriteLine("label,site,station,x,y,z,lens,targetX,targetY,targetZ,tapeStation,exposure");
            foreach(var code in sites)
            for(int pass=0;pass<(code=="YM"?3:1);pass++){
                bool noon=pass!=0;
                plain=noon||code=="DY";
                if(code!="YM"&&code!="DY"){Verify(false,"unmapped stand "+code);continue;}
                int venue=Array.IndexOf(Tracks.Code,code);
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,
                    grid=4,sky=pass==2?Sky.Rain:Sky.Day,period=noon?DayPart.Noon:DayPart.Night};
                inspectionDt=.47f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                int end=noon?579:code=="YM"?4821:4008;
                while(page==Page.Run&&(!started||Player.car.s<end&&race.time<285))yield return null;
                Verify(page==Page.Run,code+" bank test active in "+page);if(page!=Page.Run)yield break;
                Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                inspectionDt=1f/60;captureVideo=true;subject=0;
                SetAngle(Viewpoint.Chase);
                var road=race.road;
                Vector3 Fixed(float s,float d,float y)=>road.At(s).Point(d).XYZ(y);
                Vector3 Lower(float s,float eyeline){
                    var main=road.At(s);
                    road.ServiceProfile(s,main.lane,main,out float h,out _,out _);
                    return road.ServicePoint(s,main.lane).XYZ(h+eyeline);
                }
                IEnumerator View(string label,int s,Vector3 eye,Vector3 aim,float angle=47){
                    float t=OnTape(s);
                    float actual=tape.At(t,0).station;
                    Verify(Mathf.Abs(actual-s)<1.7f,code+" light anchor "+label);
                    Scrub(t);director.Cut();
                    anchor=eye;look=aim;fov=angle;
                    string key=code+"-"+label;
                    yield return Expose(key,11);
                    log.WriteLine(FormattableString.Invariant($"{key},{code},{s},{eye.x:F3},{eye.y:F3},{eye.z:F3},{fov:F1},{aim.x:F3},{aim.y:F3},{aim.z:F3},{actual:F3},{rig.film.exposure:F4}"));
                }
                Camera.onPreCull+=Survey;Camera.onPostRender+=Restore;
                try{
                    if(noon){
                        foreach(int s in pass==1?new[]{392,460,479}:new[]{392,460})
                            yield return View((pass==1?"Clear-":"Rain-")+s,s,Lower(s,1.244f),Lower(s+10,1.072f),56);
                    }else if(code=="YM"){
                        // The actual covered branch, the same x/z on the
                        // race deck, both transitions and a reversed view.
                        foreach(int s in new[]{329,348,361,377,392,410,425,442,453,460,468,479,493}){
                            Verify(road.OnLink(s),"Yas service path "+s);
                            yield return View("Lower-"+s,s,Lower(s,1.244f),Lower(s+10,1.072f),56);
                        }
                        yield return View("Lower-return",466,Lower(466,1.434f),Lower(455,1.1f),54);
                        // Keep Lower unchanged for comparison with b312.
                        // Isolate illumination from the fixed light banks.
                        plain=true;
                        foreach(int s in new[]{361,392,442,460,479})
                            yield return View("Plain-"+s,s,Lower(s,1.244f),Lower(s+10,1.072f),56);
                        foreach(int s in new[]{371,408,418,425,433})
                            yield return View("Deck-"+s,s,road.At(s).Point3(0,1.5f),road.At(s+19).Point3(0,.92f));
                        yield return View("Stand-front",1539,Fixed(1521,-2,3),Fixed(1539,24,4));
                        yield return View("Stand-under",1539,Fixed(1539,36,3),Fixed(1539,22.8f,3.47f));
                        yield return View("Stand-back",1539,Fixed(1539,103,10),Fixed(1545,46,7));
                        yield return View("South-bank",3423,Fixed(3428,37,4.3f),Fixed(3423,28.5f,.63f));
                        yield return View("Water",4694,new Vector3(236,4,-386),new Vector3(231.68f,-2.21f,-410.65f));
                    }else{
                        // Open and enclosed faces of the stepped concourse.
                        yield return View("Stand-front",3548,Fixed(3531,-4.5f,3.7f),Fixed(3548,14.1f,5.5f));
                        yield return View("Stand-under",3548,Fixed(3548,29,3.42f),Fixed(3548,14.1f,4.78f),57);
                        yield return View("Stand-side",3548,Fixed(3515,42,9.5f),Fixed(3548,37,8.74f));
                        yield return View("Stand-entrance",3632,Fixed(3632,148,14),Fixed(3632,89,18));
                        yield return View("Stand-back",3954,Fixed(3954,132,23),Fixed(3910,73,15));
                        yield return View("Stand-concourse",3910,Fixed(3914,54,5),Fixed(3913,18,5),57);
                        yield return View("Pit-front",3945,Fixed(3920,-57,4.3f),Fixed(3945,-68.5f,2.61f));
                        yield return View("Pit-back",3945,Fixed(3945,-101,7.3f),Fixed(3945,-68.5f,1.73f));
                        yield return View("Water",2982,Fixed(2975,105,15),Fixed(2982,47,1.27f));
                        yield return View("Lake",2102,Fixed(2081,-137,9.22f),Fixed(2102,-88,1.164f));
                        yield return View("Camping",589,Fixed(568,-6,4.57f),Fixed(589,-33,3.64f));
                    }
                    log.Flush();
                }finally{
                    Camera.onPreCull-=Survey;Camera.onPostRender-=Restore;
                    Restore(cam);
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }

        // The bank survey is a free lens. This pass drives through the
        // same gate with the actual service-lane state and rain shelter.
        IEnumerator LandExitChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            int course=Array.IndexOf(Tracks.Code,"YM");
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"landexit.csv"));
            log.WriteLine("label,station,body_y,eye_y,inside,roof,global_water,precipitation,falling,exposure,local_film,wheel_film,wheel_water");
            for(int pass=0;pass<3;pass++){
                string mode=pass==0?"Clear":pass==1?"Rain":"Night";
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.plan=new WeekendPlan{course=course,laps=3,mode=Discipline.Endurance,
                    grid=4,level=3,period=pass==2?DayPart.Night:DayPart.Noon,
                    sky=pass==0?Sky.Day:Sky.Rain};
                inspectionDt=.461f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(page==Page.Run&&!started)yield return null;
                Verify(page==Page.Run,"Yas test active in "+page);if(page!=Page.Run)yield break;
                if(Player.service==Service.None)race.Request(true);
                while(!Player.InBox&&race.time<410&&page==Page.Run)yield return null;
                Verify(Player.InBox,$"Yas garage {mode} page={page} time={race.time:F2} station={Player.car.s:F2} service={Player.service}");
                if(!Player.InBox)yield break;
                var road=race.road;
                float start=road.length*Mathf.Round(Player.car.s/road.length);
                float stop=race.time;
                while(Player.Guided&&race.time<stop+117&&page==Page.Run)yield return null;
                Verify(Player.stops==1&&!Player.Guided,"Yas exit "+mode);
                Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                inspectionDt=1f/60;captureVideo=true;subject=0;
                foreach(int s in pass==0?new[]{392,460}:pass==1?new[]{329,392,460,508}:new[]{392,460,479}){
                    bool cabin=s==460;
                    SetAngle(cabin?Viewpoint.Cockpit:Viewpoint.Chase);
                    Scrub(OnTape(start+s));director.Cut();
                    string key="YM-"+mode+"-"+s+(cabin?"-Cockpit":"-Chase");
                    yield return Expose(key,11);
                    var car=frame[0];
                    float station=road.Signed(car.station);
                    float body=car.pose.center.y,eye=rig.camera.transform.position.y;
                    float falling=Shader.GetGlobalVector("_SkyState").y*(1-Shader.GetGlobalFloat("_LensShelter"));
                    float local=rig.roadFilm*road.FilmExposure(car.station,car.serviceLane);
                    float wheel=car.pose.film.x,water=car.pose.water.x;
                    Verify(road.FilmExposure(car.station)>.999f,"Yas deck outside roof "+key);
                    Verify(car.serviceLane&&Mathf.Abs(station-s)<1.65f,"Yas service station "+key);
                    Verify(Mathf.Abs(road.Roof(station,true)-rig.shelter)<.025f,"Yas lens cover "+key);
                    if(s>=365&&s<=472){
                        Verify(rig.shelter>.998f&&eye>body+.17f&&eye<body+3.73f,"Yas driver below slab "+key);
                        if(pass>0){
                            Verify(falling<.025f,"Yas indoor rain "+key);
                            Verify(local<.061f&&wheel<.065f&&water<.071f,"Yas covered film "+key);
                        }
                    }
                    if((s==329||s==508)&&pass>0)Verify(rig.shelter<.01f&&rig.climate.rainfall>.05f&&falling>.025f,"Yas outdoor rain "+key);
                    log.WriteLine(FormattableString.Invariant($"{key},{station:F3},{body:F3},{eye:F3},{car.serviceLane},{rig.shelter:F4},{rig.roadFilm:F4},{rig.climate.rainfall:F4},{falling:F4},{rig.film.exposure:F4},{local:F4},{wheel:F4},{water:F4}"));
                }
                log.Flush();captureVideo=false;Back();yield return ReturnToClub();
            }
        }

        // Use the actual imported cone rings, the R35's dimensions and its
        // recorded yaw. A lane-centre test by itself misses the initial
        // blending manoeuvre when a driver checks into the pits at speed.
        IEnumerator PitPostChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            var args=Environment.GetCommandLineArgs();
            int ix=Array.IndexOf(args,"-landsite");
            var sites=ix>=0&&ix+1<args.Length?args[ix+1].Split(','):new[]{"TC","BH","LS","RB","SP"};
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"pitposts.csv"));
            log.WriteLine("site,lead_m,tail_m,samples,clearance_m,closest_m,cone,half_length,half_width");
            foreach(string code in sites){
                int venue=Array.IndexOf(Tracks.Code,code);
                int lead=code switch{"TC"=>-288,"BH"=>-337,"LS"=>-390,"RB"=>-433,"SP"=>-194,_=>0};
                if(lead==0||venue<0){Verify(false,"unknown cone site "+code);continue;}
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.plan=new WeekendPlan{course=venue,laps=3,mode=Discipline.Endurance,
                    grid=4,level=3,period=DayPart.Noon,sky=Sky.Day};
                inspectionDt=.531f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                var road=race.road;
                var part=Array.Find(VFX.Package(Tracks.Asset[venue]).parts,
                    p=>p.surface=="Mark"&&p.name.EndsWith("Pit markings",StringComparison.Ordinal));
                bool readable=part.mesh&&part.mesh.isReadable&&part.mesh.vertexCount>=1056;
                Verify(readable,code+" three-tier pit markers");if(!readable)yield break;
                var vertices=part.mesh.vertices;
                var cones=new Vector3[11];
                for(int i=0;i<11;i++){
                    int start=vertices.Length-1056+96*i;
                    for(int j=0;j<8;j++)cones[i]+=vertices[start+j]*.125f;
                    Verify(Mathf.Abs(Vector3.Distance(cones[i],vertices[start])-.156f)<.001f,code+" base ring "+i);
                    cones[i]+=part.pivot;
                }
                while(page==Page.Run&&!started)yield return null;
                if(Player.service==Service.None)race.Request(true);
                while(!Player.InBox&&race.time<415&&page==Page.Run)yield return null;
                Verify(Player.InBox,code+" arrived in bay");if(!Player.InBox)yield break;
                var model=Player.car.spec.model;
                float lap=road.length*Mathf.Round(Player.car.s/road.length);
                int tail=road.entryDivider-2;
                float begin=OnTape(lap+lead-12),end=OnTape(lap+tail+12);
                float gap=float.PositiveInfinity,worst=0;
                int index=-1,count=0;
                for(float t=begin;t<=end;t+=1f/120){
                    var motion=tape.At(t,0);
                    if(!motion.serviceLane)continue;
                    var pose=motion.pose;
                    Vector3 f=pose.Forward,r=pose.Right;
                    for(int j=0;j<cones.Length;j++){
                        var delta=cones[j]-pose.center;
                        float x=Mathf.Max(0,Mathf.Abs(Vector3.Dot(r,delta))-.5f*model.width);
                        float z=Mathf.Max(0,Mathf.Abs(Vector3.Dot(f,delta))-.5f*model.length);
                        float space=Mathf.Sqrt(x*x+z*z)-.156f;
                        if(space<gap){gap=space;worst=road.Signed(motion.station);index=j;}
                    }
                    count++;
                }
                Verify(index>=0&&count>=36&&gap>.075f,$"{code} service body clearance {gap:F3} at {worst:F1}");
                log.WriteLine(FormattableString.Invariant($"{code},{lead},{tail},{count},{gap:F4},{worst:F3},{index},{model.length*.5f:F4},{model.width*.5f:F4}"));
                log.Flush();
                Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                inspectionDt=1f/60;captureVideo=true;subject=0;
                foreach(int station in new[]{lead-9,lead+1,(lead+tail)/2}){
                    SetAngle(station==lead-9?Viewpoint.Cockpit:Viewpoint.Chase);
                    Scrub(OnTape(lap+station));director.Cut();
                    yield return Expose(code+"-Post-"+(-station),9);
                    Verify(frame[0].serviceLane&&Mathf.Abs(road.Signed(frame[0].station)-station)<.25f,
                        code+" active service capture "+station);
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }

        // These are player replay cameras. The probe, rain, local light
        // grids, cascade origin and wet planar mirror all follow the car.
        IEnumerator LandWeatherChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-landsite");
            string[] sites=index>=0&&index+1<args.Length?args[index+1].Split(','):new[]{"RB","SP","FJ","PI","LS","YM","DY"};
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"landweather.csv"));
            log.WriteLine("site,period,sky,station,tape,exposure,film,kmh");
            foreach(string code in sites){
                int venue=Array.IndexOf(Tracks.Code,code);
                if(venue<0){Verify(false,"weather location "+code);continue;}
                int[] stations=code switch{
                    "RB"=>new[]{329,739,852,1210,1320,1500},"SP"=>new[]{327,732,912,1080,1270,1532},
                    "FJ"=>new[]{356,512,659,1276,3137,3598,3667},"LS"=>new[]{136,423,1360,1545,2124},
                    "PI"=>new[]{235,541,920,1102,1532},"YM"=>new[]{324,594,688,796,1057,1531,1742},
                    "DY"=>new[]{171,589,1037,1367,1710,2114},"TK"=>new[]{193,568,5212,5610,5716,5780},
                    _=>new[]{183,446,610,866,1302}};
                var period=code switch{"SP" or "DY" or "YM"=>DayPart.Night,"PI"=>DayPart.Morning,
                    "FJ" or "LS"=>DayPart.Dusk,_=>DayPart.Noon};
                var sky=code switch{"SP" or "RB"=>Sky.Storm,"LS" or "DY"=>Sky.Day,_=>Sky.Rain};
                int car=Array.FindIndex(Model.All,m=>m.file=="LMP");
                ChangeCar(car);pilot.garage[pilot.SlotIndex]=Setup.Factory(car);
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,grid=4,sky=sky,period=period};
                inspectionDt=.45f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(page==Page.Run&&(!started||Player.car.s<stations[stations.Length-1]+160&&race.time<224))yield return null;
                Verify(page==Page.Run,code+" weather test active in "+page);if(page!=Page.Run)yield break;
                Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                inspectionDt=1f/60;captureVideo=true;subject=0;
                SetAngle(Viewpoint.Chase);
                foreach(int s in stations){
                    float t=OnTape(s);
                    var sample=tape.At(t,0);
                    Verify(Mathf.Abs(sample.station-s)<1.7f,code+" wet survey "+s);
                    Scrub(t);director.Cut();
                    string label=code+"-"+period+"-"+sky+"-"+s;
                    yield return Expose(label,13);
                    if(sky!=Sky.Day){
                        Verify(rig.roadFilm>.032f,code+" wet mirror active "+rig.roadFilm);
                        CheckRoadMirror(label);
                    }
                    log.WriteLine(FormattableString.Invariant($"{code},{period},{sky},{s},{t:F2},{rig.film.exposure:F4},{rig.roadFilm:F4},{(tape.At(t+.05f,0).station-sample.station)*72:F2}"));
                }
                log.Flush();captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
