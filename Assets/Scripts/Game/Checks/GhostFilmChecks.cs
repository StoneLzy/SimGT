using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Observe the linear history before pause panels and HUD. A projected
        // search window is used ONLY for readback. No production geometry is
        // drawn with it. Sample both Y conventions on reversed render targets.
        IEnumerator GhostFilmChecks(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;pilot.antialiasing=EdgeResolve.Temporal;
            pilot.view=0;pilot.mirror=false;pilot.aids=Instructor.Controls;ApplyOptions();
            for(int i=0;i<20;i++){Book.times[i]=DrivingSchool.Marks[i].silver;Book.medals[i]=2;}
            Book.follow=true;Book.advance=8;
            OpenAcademy();
            foreach(int id in new[]{20,5}){
                string label=id==20?"I01":"N06";
                inspectionDt=.12f;
                SetLesson(id);StartLesson(id);yield return WaitStudy();
                if(page!=Page.Run)yield break;
                instructor=Goals.Teacher(Machine);
                for(int i=0;i<120&&(!started||race.time<1);i++)yield return null;
                Verify(ghost!=null&&ghost.root.activeSelf,"active "+label);
                if(!ghost?.root)yield break;
                int size=Mathf.Min(386,Screen.height-8);
                var scan=new Texture2D(size,size,TextureFormat.RGBAFloat,false,true);
                int frames=0,invalid=0,freeze=0,missing=0,blank=0,marked=0,pausedJitter=0;
                float peak=0;
                var eof=new WaitForEndOfFrame();
                var edges=rig.film.edges;
                for(int f=0;f<138;f++){
                    inspectionDt=1f/(f%5==0?43:f%5==2?70:60);
                    if(page==Page.Assessment){Verify(false,"driver left valid ghost test "+label+" "+attempt.reason);break;}
                    if(f==99)Change(Page.Pause);
                    yield return eof;
                    if(f==23||f==95||f==105||f==137)EdgeShot(label+"-"+f);
                    var history=edges.History;
                    if(!history||!ghost.root.activeInHierarchy||!edges.TemporalFrame){
                        if(missing==0||missing==10)Debug.Log($"GHOST-GAP {label} f={f} active={ghost.root.activeInHierarchy} history={history!=null} temporal={edges.TemporalFrame} sep={(ghost.pose.center-frame[0].pose.center).magnitude} time={race.time} phase={page} verdict={attempt.reason} clock={PlaybackTime(out _)}");
                        missing++;yield return null;continue;
                    }
                    var point=rig.camera.WorldToViewportPoint(ghost.pose.center+Vector3.up*.68f);
                    int left=Mathf.Clamp((int)(point.x*history.width)-size/2,0,history.width-size);
                    int bottom=Mathf.Clamp((int)(point.y*history.height)-size/2,0,history.height-size);
                    int blacks=0,tags=0;
                    var was=RenderTexture.active;
                    try{
                        RenderTexture.active=history;
                        scan.ReadPixels(new Rect(left,bottom,size,size),0,0,false);
                        var px=scan.GetRawTextureData<Color>();
                        for(int j=0;j<px.Length;j++){
                            var c=px[j];float power=c.r+c.g+c.b;
                            if(!(power>=-.01f&&power<80)||!(Mathf.Abs(c.a)<65504))invalid++;
                            if(power<.004f)blacks++;
                            if(c.a<0)tags++;
                        }
                    }finally{RenderTexture.active=was;}
                    float dark=blacks/(float)(size*size);
                    peak=Mathf.Max(peak,dark);
                    if(dark>.36f)blank++;
                    if(tags>40)marked++;
                    if(f>100){
                        freeze++;
                        if(edges.Offset.sqrMagnitude>0)pausedJitter++;
                    }
                    frames++;
                    yield return null;
                }
                VFX.Drop(scan);
                Debug.Log($"GHOST-FILM {label} frames={frames} missing={missing} black={peak:P2} invalid={invalid} marked={marked} pause={pausedJitter}/{freeze}");
                Verify(frames>=128&&invalid==0&&blank==0,"finite ghost bounds "+label);
                Verify(marked>105&&freeze>30&&pausedJitter==0,"per-pixel guide tag / paused projection "+label);
                if(page==Page.Pause)Change(Page.Run);
            }
            yield return ReturnToClub();
        }
    }
}
