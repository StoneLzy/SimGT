using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static bool NativeLayout(in Part part){
            var m=part.mesh;
            return m&&m.GetVertexBufferStride(0)==36&&
                m.GetVertexAttributeFormat(UnityEngine.Rendering.VertexAttribute.Normal)==UnityEngine.Rendering.VertexAttributeFormat.Float32&&
                m.GetVertexAttributeFormat(UnityEngine.Rendering.VertexAttribute.TexCoord0)==UnityEngine.Rendering.VertexAttributeFormat.Float32&&
                (Application.isEditor||m.isReadable!=part.releaseAfterLoad);
        }

        IEnumerator SceneCacheChecks(){
            FramePacer.Set(-1);
            for(int venue=0;venue<Tracks.Count;venue++){
                var pack=VFX.Package(Tracks.Asset[venue]);
                // Reattach the *same* asset so CPU-read consumers must still
                // work after the first visit, even without an intervening load.
                for(int visit=1;visit<=2;visit++){
                    using(var current=new Scenery(transform,venue,true)){
                        current.root.SetActive(false);
                        int done=0;
                        while(done<pack.parts.Length){
                            done=current.Attach(pack,done,Time.realtimeSinceStartupAsDouble+.008);
                            yield return null;
                        }
                        bool ok=true;int preserved=0;long faces=0;
                        foreach(var piece in pack.parts){
                            ok&=NativeLayout(piece);
                            faces+=piece.mesh.GetIndexCount(0)/3;
                            if(piece.surface is "Grove" or "Branch" or "Paddock"||
                                piece.name.EndsWith("Pit markings",System.StringComparison.Ordinal)||
                                piece.name.StartsWith("Park •",System.StringComparison.Ordinal)){
                                preserved++;
                                ok&=piece.mesh.isReadable&&
                                    piece.mesh.indexFormat==UnityEngine.Rendering.IndexFormat.UInt32;
                            }
                        }
                        current.Animate(3.2f*visit);
                        Verify(ok&&faces>0,$"SCENECACHE {pack.name} visit {visit} groups {pack.parts.Length} faces {faces} cpu {preserved}");
                    }
                    yield return null;
                }
                pack=null;
                yield return Resources.UnloadUnusedAssets();
            }
        }

        // Sample after the replay capture, outside the measured interval.
        // These are candidate draws from the main camera frustum. Shadow,
        // mirror, probe and driver-side occlusion decisions are separate.
        void TrackLedger(string key,int venue){
            var planes=GeometryUtility.CalculateFrustumPlanes(rig.camera);
            var parts=VFX.Package(Tracks.Asset[venue]).parts;
            long faces=0,vertices=0,bytes=0,cpu=0,nearFaces=0;
            int compact=0,near=0;
            bool layout=true;
            foreach(var piece in parts){
                var mesh=piece.mesh;
                layout&=NativeLayout(piece);
                bool narrow=mesh.indexFormat==UnityEngine.Rendering.IndexFormat.UInt16;
                long indices=mesh.GetIndexCount(0);
                long size=mesh.GetVertexBufferStride(0)*(long)mesh.vertexCount+(narrow?2:4)*indices;
                vertices+=mesh.vertexCount;faces+=indices/3;bytes+=size;
                if(narrow)compact++;
                if(mesh.isReadable)cpu+=size;
                var bounds=mesh.bounds;bounds.center+=piece.pivot;
                if(GeometryUtility.TestPlanesAABB(planes,bounds)){near++;nearFaces+=indices/3;}
            }
            Verify(layout,key+" full precision terrain and CPU access");
            Debug.Log($"LEDGER {key} {Tracks.Asset[venue]} {parts.Length} {compact} {faces} {vertices} {bytes} {cpu} {near} {nearFaces}");
        }

        // Same profile, simulation step, entrants, weather seed and cuts
        // between builds. The frame time itself is measured by a wall clock.
        // track60 is the companion live run and has no fixed step override.
        IEnumerator MatchedDrive(){
            bool capped=suite=="track60",shortRun=suite=="matchfast";
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=true;
            pilot.guide=false;pilot.speedBlur=true;
            FramePacer.Set(capped?60:-1);
            var window=Screen.mainWindowDisplayInfo;
            Debug.Log($"PACING panel {window.width}x{window.height} monitor {window.refreshRate.value:F1} requested {FramePacer.Rate} quality {rig.quality}");
            foreach(var item in new[]{
                (10,Sky.Storm,DayPart.Night,"TK-rain"),
                (6,Sky.Day,DayPart.Noon,"SP-clear"),
                (3,Sky.Rain,DayPart.Morning,"FJ-wet"),
                (12,Sky.Day,DayPart.Dusk,"DY-sunset"),
                (10,Sky.Day,DayPart.Night,"TK-night")}){
                var (venue,conditions,period,key)=item;
                if(shortRun&&venue!=10&&venue!=6)continue;
                pilot.plan=new WeekendPlan{laps=2,course=venue,mode=Discipline.Sprint,
                    level=3,sky=conditions,period=period};
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.view=0;inspectionDt=.1875f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started)yield return null;
                Verify(rig.quality==3&&race.field.Length==8&&FramePacer.Rate==(capped?60:-1),key+" maximum 8 cars");
                if(capped){
                    inspectionDt=0;
                    yield return TestInterval(key+"-drive",1020);
                    pilot.view=3;director.Cut();
                    yield return TestInterval(key+"-driver",840);
                    Change(Page.Pause);yield return ReturnToClub();
                    continue;
                }
                while(race.time<19.375f&&page==Page.Run)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;
                foreach(var lens in new[]{Viewpoint.Chase,Viewpoint.Cockpit,Viewpoint.Trackside}){
                    if(shortRun&&lens!=Viewpoint.Chase)continue;
                    float t=lens==Viewpoint.Cockpit?7.07f:lens==Viewpoint.Trackside?3.21f:.85f;
                    SetAngle(lens);Scrub(t);play=true;
                    yield return TestInterval(key+"-"+lens,shortRun?192:360);
                    play=false;
                    Verify(Mathf.Abs((reelTime-t)*60-(42+(shortRun?192:360)))<1.2f,key+" fixed clock "+lens);
                    if(!shortRun){
                        yield return Expose(key+"-"+lens,3);
                        TrackLedger(key+"-"+lens,venue);
                    }
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
