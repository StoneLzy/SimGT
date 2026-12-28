using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // The counters cover the complete frame, including shadows and
        // mirrors, not just the vehicle parts in the primary camera.
        sealed class FleetMeter : IDisposable
        {
            struct Sample {
                internal long batches,draws,passes,triangles,vertices;
                internal Vector3 eye,forward;
                internal float time,ms,gpu,fov;
                internal ulong bands;
            }
            readonly ProfilerRecorder batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count");
            readonly ProfilerRecorder draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
            readonly ProfilerRecorder passes=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count");
            readonly ProfilerRecorder triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
            readonly ProfilerRecorder vertices=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Vertices Count");
            readonly Sample[] samples;
            internal FleetMeter(int count){samples=new Sample[count];}
            static long Last(ProfilerRecorder counter)=>counter.Valid&&counter.Count>0?counter.LastValue:-1;
            internal void Read(int tick,float ms,double gpu,float time,Camera lens,RoadCar[] actors){
                ref var s=ref samples[tick];
                s.time=time;s.ms=ms;s.gpu=(float)gpu;
                s.eye=lens.transform.position;s.forward=lens.transform.forward;s.fov=lens.fieldOfView;
                s.batches=Last(batches);s.draws=Last(draws);s.passes=Last(passes);
                s.triangles=Last(triangles);s.vertices=Last(vertices);
                for(int i=0;i<actors.Length;i++)s.bands|=(ulong)actors[i].DrawnBands<<(i*8);
            }
            internal bool Matched(FleetMeter baseline){
                for(int i=0;i<samples.Length;i++){
                    var a=samples[i];var b=baseline.samples[i];
                    if(a.ms<=0||Mathf.Abs(a.time-b.time)>.0005f||Mathf.Abs(a.fov-b.fov)>.001f||
                        (a.eye-b.eye).sqrMagnitude>.0001f||(a.forward-b.forward).sqrMagnitude>.000001f)return false;
                }
                return true;
            }
            internal void Write(string folder,string label){
                var rows=new StringBuilder("frame,time_s,frame_ms,gpu_ms,batches,draws,setpass,triangles,vertices,actor_lods_hex,eye_x,eye_y,eye_z,fov\n");
                int index=0;
                foreach(var s in samples)
                    rows.AppendFormat(CultureInfo.InvariantCulture,"{0},{1:F6},{2:F4},{3:F4},{4},{5},{6},{7},{8},{9:X16},{10:F4},{11:F4},{12:F4},{13:F4}\n",
                        ++index,s.time,s.ms,s.gpu,s.batches,s.draws,s.passes,s.triangles,s.vertices,s.bands,s.eye.x,s.eye.y,s.eye.z,s.fov);
                File.WriteAllText(Path.Combine(folder,label+"-render.csv"),rows.ToString());
            }
            internal string Combine(string label,FleetMeter other){
                var paired=new Sample[samples.Length+other.samples.Length];
                samples.CopyTo(paired,0);other.samples.CopyTo(paired,samples.Length);
                double Mean(Func<Sample,long> read){
                    double sum=0;int count=0;
                    foreach(var s in paired){long v=read(s);if(v>=0){sum+=v;count++;}}
                    return count>0?sum/count:-1;
                }
                float[] ms=Array.ConvertAll(paired,s=>s.ms);
                float[] gpu=Array.ConvertAll(Array.FindAll(paired,s=>s.gpu>0),s=>s.gpu);
                Array.Sort(ms);Array.Sort(gpu);
                float P(int percentile)=>ms[ms.Length*percentile/100];
                string result=FormattableString.Invariant($"{label},{ms.Length},{P(50):F3},{P(95):F3},{P(99):F3},{ms[ms.Length-1]:F3},{(gpu.Length==0?-1:gpu[gpu.Length/2]):F3},{Mean(s=>s.batches):F1},{Mean(s=>s.draws):F1},{Mean(s=>s.passes):F1},{Mean(s=>s.triangles):F0},{Mean(s=>s.vertices):F0}");
                Debug.Log("FLEET "+result);
                return result;
            }
            public void Dispose(){
                batches.Dispose();draws.Dispose();passes.Dispose();triangles.Dispose();vertices.Dispose();
            }
        }

        RoadCar[] BenchCars(int[] ids){
            var actors=new RoadCar[ids.Length];
            for(int i=0;i<actors.Length;i++){
                var actor=actors[i]=new RoadCar(transform,Setup.Factory(ids[i]),i==0);
                actor.SeatDriver(i==0?pilot.card:null);
                actor.LoadDetails();
                actor.root.SetActive(false);
            }
            return actors;
        }

        // One launch and a single deterministic replay. Only the rendered
        // roster changes. Preserve wheel travel while allowing for tyre size.
        void BenchPoses(Motion[] source,RoadCar[] reference){
            int n=cars.Length;
            for(int i=0;i<n;i++){
                var a=CarPose.Static(reference[i].model).heights;
                var b=CarPose.Static(cars[i].model).heights;
                var spin=source[i].pose.wheelSpin;
                for(int j=i;j<source.Length;j+=n){
                    var old=source[j];var p=old.pose;
                    p.heights+=b-a;
                    for(int w=0;w<4;w++){
                        float ratio=a[w]/b[w];p.wheelRate[w]*=ratio;
                        if(j>=n)spin[w]+=SMath.WrapAngle(p.wheelSpin[w]-source[j-n].pose.wheelSpin[w])*ratio;
                    }
                    p.wheelSpin=spin;
                    tape.samples[j]=new Motion(p,old.station,old.pit,old.serviceLane,old.feeding);
                }
            }
        }

        IEnumerator FleetBenchChecks(){
            bool comparison=suite!="fleetdetail";
            // Follow the same car slot on identical laps with a customer racing
            // field, or a mixed field with the last two catalogue additions.
            int[] roster=suite=="fleetgt"?new[]{44,45,46,47,48,49,50,51}:
                suite=="fleetmix"?new[]{44,46,41,42,43,45,51,52}:null;
            int additions=roster?.Length??Math.Min(6,Model.All.Length-38);
            if(comparison&&additions<4){
                Verify(false,"fleetbench requires at least four new production models");
                yield break;
            }
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.braking=false;pilot.mirror=true;pilot.art=0;
            pilot.view=0;pilot.speedBlur=true;pilot.exposure=100;rig.film.fixedMeter=true;
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            pilot.plan=new WeekendPlan{laps=2,course=3,mode=Discipline.Sprint,level=3,
                grid=8,sky=Sky.Day,period=DayPart.Dusk};
            inspectionDt=.24f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            while(!started||race.time<11)yield return null;
            Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
            inspectionDt=1f/60;captureVideo=true;
            SetAngle(Viewpoint.Chase);
            var saved=cars;
            Verify(cars.Length==8&&tape.written<Replay.capacity,"eight-car unwrapped replay");
            if(cars.Length!=8||tape.written>=Replay.capacity)yield break;
            var recorded=new Motion[tape.written*cars.Length];
            Array.Copy(tape.samples,recorded,recorded.Length);
            foreach(var actor in saved)actor.root.SetActive(false);
            int[] ids={10,4,8,1,6,16,2,5};
            var old=BenchCars(ids);
            if(roster!=null)ids=roster;
            else for(int i=0;i<additions;i++)ids[ids.Length-additions+i]=38+i;
            var next=comparison?BenchCars(ids):old;
            string[] tags=comparison?new[]{"Legacy",roster!=null?suite:"New"+additions}:new[]{"Original","Road"};
            float orbit=0;
            // The driver's seat and bumper offsets cannot move this camera.
            // Both runs have exactly the same road coverage and focal length.
            void MatchedLens(Camera cam){
                var p=frame[subject].pose;
                var q=Quaternion.Euler(0,p.yaw*Mathf.Rad2Deg+orbit,0);
                Vector3 eye=p.center+q*new Vector3(0,1.94f,-6.21f);
                Vector3 aim=p.center+q*new Vector3(0,.637f,3.046f);
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                cam.fieldOfView=52.5f;
            }
            void Grid(int group,int follow){
                foreach(var actor in cars)actor.root.SetActive(false);
                rig.field=cars=group==0?old:next;
                subject=follow;
                foreach(var actor in cars){actor.root.SetActive(true);actor.detailProbe=-1;}
                cars[follow].detailProbe=comparison||group==1?RoadCar.ChaseProbe:0;
                BenchPoses(recorded,saved);
                rig.film.Cut(true);
            }
            rig.film.edges.matchTrialLens=MatchedLens;
            try{
                string Describe(RoadCar[] actors)=>string.Join(" ",Array.ConvertAll(actors,a=>a.model.file));
                string description=$"Fuji dusk, fixed 60 Hz replay, quality 3, {rig.camera.pixelWidth}x{rig.camera.pixelHeight}, {SystemInfo.graphicsDeviceName}\n{tags[0]} {Describe(old)}\n{tags[1]} {Describe(next)}\n";
                File.WriteAllText(Path.Combine(inspectionOutput,"rosters.txt"),description);
                Debug.Log("FLEET "+description);
                foreach(int follow in comparison?new[]{7}:new[]{7,6,5,4}){
                    foreach(float angle in comparison?new[]{0f}:new[]{0f,44f}){
                        orbit=angle;
                        for(int group=0;group<2;group++){
                            Grid(group,follow);
                            Scrub(4.35f);
                            yield return Expose($"{cars[follow].model.file}-{angle}-{tags[group]}",14);
                            foreach(var actor in cars)
                                Verify(actor.BindingsCorrect()&&actor.DrawnBands==actor.LensBands,
                                    "primary mesh restored "+actor.model.file+" "+actor.DrawnBands);
                        }
                    }
                }
                orbit=0;
                const int frames=240;
                var measurements=new FleetMeter[4];
                for(int pass=0;pass<4;pass++){
                    int group=pass==0||pass==3?0:1;
                    Grid(group,7);
                    Scrub(2.05f);play=true;
                    string key=$"{tags[group]}-{pass}";
                    using var meter=measurements[pass]=new FleetMeter(frames);
                    yield return TestInterval(key,frames,false,meter);
                    play=false;
                    meter.Write(inspectionOutput,key);
                    Verify(meter.Matched(measurements[0]),key+" matched clock and lens");
                }
                const string columns="roster,frames,p50_ms,p95_ms,p99_ms,max_ms,gpu_p50_ms,batches_mean,draws_mean,setpass_mean,triangles_mean,vertices_mean";
                File.WriteAllLines(Path.Combine(inspectionOutput,"summary.csv"),new[]{
                    columns,measurements[0].Combine(tags[0],measurements[3]),measurements[1].Combine(tags[1],measurements[2])});
            }finally{
                rig.film.edges.matchTrialLens=null;
                rig.field=cars=saved;
                Array.Copy(recorded,tape.samples,recorded.Length);
                foreach(var actor in saved)actor.root.SetActive(true);
                foreach(var actor in old)actor.Dispose();
                if(comparison)foreach(var actor in next)actor.Dispose();
                captureVideo=false;
            }
            Back();yield return ReturnToClub();
        }
    }
}
