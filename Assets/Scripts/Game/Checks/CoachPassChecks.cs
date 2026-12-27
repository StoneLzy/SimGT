using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Alternate each compiled material path against the same generic
        // shader. Do not change render order, hardware AA, the ray mask,
        // lighting or any camera. Keyword changes precede the 42 warm frames.
        IEnumerator CoachPassChecks(){
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);
            pilot.guide=false;pilot.mirror=true;pilot.speedBlur=true;
            var shader=Resources.Load<Shader>("FX/Coachwork");
            var keys=new[]{"SG_NOCUT","SG_ENAMEL","SG_WINDOW","SG_CABIN"};
            bool beams=suite=="beamsplit";
            int originalGrid=rig.lampGrid;
            var order=beams?
                new[]{"Legacy","Facing","Both","Legacy","Both","Facing","Legacy"}:
                new[]{"Legacy","Shell","Tuned","Legacy","Tuned","Shell","Legacy"};
            const int frames=108;
            foreach(var (course,sky,period,lens,time) in new[]{
                (10,Sky.Storm,DayPart.Night,Viewpoint.Chase,.85f),
                (6,Sky.Day,DayPart.Noon,Viewpoint.Cockpit,7.07f),
                (3,Sky.Rain,DayPart.Morning,Viewpoint.Trackside,3.21f)}){
                string venue=Tracks.Code[course];
                pilot.plan=new WeekendPlan{laps=2,course=course,mode=Discipline.Sprint,
                    level=3,sky=sky,period=beams?DayPart.Night:period};
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.view=0;inspectionDt=.1875f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||race.time<13)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;SetAngle(lens);
                yield return WaitFrames(5);
                var body=Array.FindAll(Resources.FindObjectsOfTypeAll<Material>(),
                    m=>m&&m.shader==shader&&(m.hideFlags&HideFlags.DontSave)!=0);
                int paint=0,glass=0,trim=0,badges=0;
                bool ready=true;
                foreach(var mat in body){
                    float k=mat.GetVector("_Mat").x;
                    string actual=CoachPaint.Family(k);
                    if(actual=="SG_ENAMEL")paint++;
                    if(actual=="SG_WINDOW")glass++;
                    if(actual=="SG_CABIN")trim++;
                    if(k==10)badges++;
                    foreach(string id in keys)ready&=mat.IsKeywordEnabled(id)==(CoachPaint.Specialised&&id==actual);
                }
                Verify(shader&&shader.isSupported&&ready&&paint>0&&glass>0&&trim>0,
                    $"{venue} materials {body.Length} paint {paint} glass {glass} trim {trim} badges {badges}");
                void Apply(string mode){
                    if(beams){
                        rig.lampGrid=mode=="Legacy"?1:mode=="Facing"?2:3;
                        return;
                    }
                    bool matched=true;
                    foreach(var mat in body){
                        if(!mat)continue;
                        string family=CoachPaint.Family(mat.GetVector("_Mat").x);
                        string selected=family==null||mode=="Legacy"?null:mode=="Shell"?"SG_NOCUT":family;
                        if(family!=null){
                            foreach(var id in keys)mat.DisableKeyword(id);
                            if(selected!=null)mat.EnableKeyword(selected);
                        }
                        foreach(var id in keys)matched&=mat.IsKeywordEnabled(id)==(selected==id);
                    }
                    Verify(matched,venue+" active surface path "+mode);
                }
                int width=Mathf.Min(768,Screen.width),height=Mathf.Min(432,Screen.height);
                var area=new Rect((Screen.width-width)/2,Mathf.Max(0,(Screen.height-height)/2-120),width,height);
                var crop=new Texture2D(width,height,TextureFormat.RGB24,false);
                var finish=new WaitForEndOfFrame();
                try{
                    for(int i=0;i<order.Length;i++){
                        string id=$"{venue}-{i:00}-{order[i]}";
                        Apply(order[i]);Scrub(time);play=true;
                        yield return TestInterval(id,frames);
                        Verify(Mathf.Abs((reelTime-time)*60-(42+frames))<1.2f&&
                            QualitySettings.antiAliasing==4&&rig.quality==3&&race.field.Length==8,id+" fixed");
                        if(beams){
                            Vector4 lights=Shader.GetGlobalVector("_LightGrid");
                            Verify(lights.z==rig.lampGrid&&lights.w>0,id+" lamp grid");
                        }
                        // Four consecutive moving frames for photometry and
                        // temporal differences, all outside the rate sample.
                        for(int j=0;j<4;j++){
                            yield return null;yield return finish;
                            if(i>=3&&i!=6)continue;
                            crop.ReadPixels(area,0,0,false);
                            File.WriteAllBytes(Path.Combine(inspectionOutput,$"{id}-move{j}.png"),crop.EncodeToPNG());
                        }
                        play=false;
                        if(i<3||i==6)yield return Expose(id,5);
                        else {yield return WaitFrames(5);yield return finish;}
                        yield return null;
                    }
                }finally{
                    if(!beams)Apply(CoachPaint.Specialised?"Tuned":"Legacy");
                    rig.lampGrid=originalGrid;captureVideo=false;
                    VFX.Drop(crop);
                }
                Back();yield return ReturnToClub();
            }
        }
    }
}
