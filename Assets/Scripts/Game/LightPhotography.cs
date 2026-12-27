using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // A sequence of normal race starts with repeatable replay cuts.
        // Use the same cameras and PNG export as a player. No test light,
        // render-scale override, editor camera, car teleport or grade.
        void ReadReflections(string label){
            // Capture the unconstrained linear RGB the coat actually sees.
            // Retain the inverse depth channel so that a bright cluster can
            // be distinguished from lamps in front of a distant building.
            var target=Shader.GetGlobalTexture("_Environment") as RenderTexture;
            if(!target||target.dimension!=UnityEngine.Rendering.TextureDimension.Cube){
                Verify(false,"environment is a cube");return;
            }
            var previous=RenderTexture.active;
            int size=target.width;
            var pixels=new Texture2D(size,size,TextureFormat.RGBAHalf,false,true);
            try{
                using var stream=File.Create(Path.Combine(inspectionOutput,label+"-"+size+".rgba16f"));
                for(var s=0;s<6;s++){
                    UnityEngine.Graphics.SetRenderTarget(target,0,(CubemapFace)s);
                    pixels.ReadPixels(new Rect(0,0,size,size),0,0,false);
                    var bytes=pixels.GetRawTextureData();
                    stream.Write(bytes,0,bytes.Length);
                }
                Verify(stream.Length==size*size*48L,"six complete half float faces "+label);
            }finally{
                RenderTexture.active=previous;
                VFX.Drop(pixels);
            }
        }

        // The reflection target is scene-linear, coverage premultiplied and
        // independent of exposure. Compare equal visibility at identical cuts.
        Vector4[] SecondaryLight(string key, Vector4[] baseline=null){
            var target=Shader.GetGlobalTexture("_ReflectedLight") as RenderTexture;
            Verify(target&&target.IsCreated(),"secondary target "+key);
            if(!target||!target.IsCreated())return null;
            var packet=UnityEngine.Rendering.AsyncGPUReadback.Request(target,0,TextureFormat.RGBAFloat);
            packet.WaitForCompletion();
            Verify(!packet.hasError,"secondary readback "+key);
            if(packet.hasError)return null;
            var pixels=packet.GetData<Vector4>();
            if(baseline!=null&&baseline.Length!=pixels.Length){
                Verify(false,"secondary target stable "+key);return null;
            }
            int valid=0,bad=0,moved=0,changed=0;
            double sum=0,delta=0;
            float peak=0;
            for(int j=0;j<pixels.Length;j++){
                var p=pixels[j];
                if(!(p.w>=0&&p.w<=1&&p.x>=0&&p.y>=0&&p.z>=0&&p.x<65504&&p.y<65504&&p.z<65504))bad++;
                if(p.w>0)valid++;
                sum+=p.x*.2126+p.y*.7152+p.z*.0722;
                if(baseline==null)continue;
                var e=p-baseline[j];
                if(e.w!=0)moved++;
                float d=Mathf.Max(Mathf.Abs(e.x),Mathf.Max(Mathf.Abs(e.y),Mathf.Abs(e.z)));
                if(d>1e-6f)changed++;
                delta+=d;peak=Mathf.Max(peak,d);
            }
            Debug.Log($"SECONDARY {key} pixels {pixels.Length} hits {valid} invalid {bad} moved {moved} changed {changed} y {sum:F6} delta {delta:F6} max {peak:F6}");
            Verify(bad==0&&valid>0&&sum>0,"secondary radiance "+key);
            if(baseline!=null){
                Verify(moved==0,"secondary coverage "+key);
                return null;
            }
            var copy=new Vector4[pixels.Length];pixels.CopyTo(copy);return copy;
        }

        IEnumerator RoadPhotography(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.speedBlur=true;pilot.art=0;
            pilot.mirror=false;pilot.braking=false;
            bool port=suite=="port";
            bool optics=suite=="focus";
            bool atlas=suite=="reflectionAtlas";
            bool shortRun=atlas||suite=="portraits"||suite=="transport";
            foreach(var row in new[]{
                (10,2,3,DayPart.Night,Sky.Day,"Shiba"),
                (10,5,7,DayPart.Night,Sky.Storm,"Harbour"),
                (10,35,2,DayPart.Dusk,Sky.Day,"Express"),
                (9,16,5,DayPart.Night,Sky.Day,"Yas"),
                (6,2,3,DayPart.Noon,Sky.Day,"Ardennes"),
                (3,5,7,DayPart.Morning,Sky.Day,"Fuji"),
                (12,35,0,DayPart.Dusk,Sky.Day,"Bank"),
                (2,8,1,DayPart.Morning,Sky.Day,"East"),
                (1,35,12,DayPart.Noon,Sky.Day,"Monterey"),
                (11,2,2,DayPart.Dawn,Sky.Day,"Victoria"),
                (7,4,2,DayPart.Noon,Sky.Cloudy,"Alps"),
                (4,5,17,DayPart.Morning,Sky.Rain,"Kent"),
                (5,3,0,DayPart.Morning,Sky.Day,"Lombardy"),
                (8,31,5,DayPart.Dusk,Sky.Day,"Rivazza"),
                (0,0,4,DayPart.Dusk,Sky.Day,"Ibaraki")}){
                var (venue,car,paint,time,sky,key)=row;
                if(suite=="boulevard"&&venue!=10)continue;
                if(optics&&key!="Shiba"&&key!="Harbour"&&key!="Fuji"&&key!="Rivazza")continue;
                if(port&&key!="Shiba"&&key!="Harbour"&&key!="Fuji"&&key!="Ardennes")continue;
                if(atlas&&key!="Shiba"&&key!="Harbour"&&key!="Yas")continue;
                if(shortRun&&!atlas&&key!="Shiba"&&key!="Express"&&key!="Ardennes"&&key!="Yas"&&key!="Bank")continue;
                if(suite=="daylight"&&(time==DayPart.Night||venue==10||sky!=Sky.Day))continue;
                if(suite=="colours"&&venue!=10&&venue!=3&&venue!=12)continue;
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,sky=sky,period=time};
                ChangeCar(car);pilot.garage[pilot.SlotIndex]=Setup.Factory(car);
                pilot.garage[pilot.SlotIndex].paint=paint;
                pilot.view=0;inspectionDt=.35f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started)yield return null;
                while(race.time<(port?185f:shortRun?29f:64f)&&page==Page.Run)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;
                SetAngle(Viewpoint.Free);director.PhotoDefault();
                int i=0;
                foreach(var shot in new[]{
                    (5.77f,33f,3f,1.063f), (11.41f,-148f,4f,1.022f), (16.71f,-35f,1.2f,1.15f),
                    (22.52f,47f,8f,1.27f),(33.52f,-46f,1f,1.083f),(45.65f,146f,2f,1.16f),
                    (52.71f,16f,.2f,.951f),(58.67f,-51f,1.7f,1.129f),
                    (OnTape(4148),159f,1f,.982f),(OnTape(4760),-39f,1f,.932f),
                    (OnTape(5352),151f,2f,1.176f),(OnTape(5814),-141f,-1f,.974f)}){
                    var (sec,yaw,pitch,zoom)=shot;
                    if(i>=(shortRun?4:port?12:8))break;
                    i++;
                    if(sec<.6f||sec>tape.End-.02f)continue;
                    director.azimuth=yaw;director.elevation=pitch;director.zoom=zoom;
                    director.offset=new Vector2((yaw<0?-1:1)*.24f,.172f);
                    director.tilt=i%3==0?-1.81f:0;
                    Scrub(sec-.185f);play=true;
                    yield return Expose($"{key}-{i:00}",11);
                    play=false;
                    if(optics&&(i==2||i==7||i==8)){
                        Debug.Log($"FOCUS {key}-{i:00} FOV {rig.camera.fieldOfView:F2} focus {rig.film.focalDistance:F2} rad {rig.film.maxDisc:F2}");
                        Verify(rig.film.maxDisc>.15f,"focus plane "+key);
                        foreach(bool flat in new[]{true,false}){
                            rig.film.defocusTest=flat;
                            Scrub(sec-.185f);play=true;director.Cut();
                            yield return Expose($"{key}-{i:00}"+(flat?"-Pin":"-Repeat"),11);
                            play=false;
                        }
                    }
                    if(atlas&&i==4){
                        director.Cut();yield return Expose(key+"-Locked",6);
                        ReadReflections(key);
                    }
                    if(suite=="transport"&&i==4){
                        Verify(rig.bounce.Active,"diffuse coefficients present "+key);
                        rig.film.fixedMeter=true;
                        director.Cut();yield return Expose(key+"-Full",6);
                        rig.passTest="Bounce";director.Cut();
                        yield return Expose(key+"-Dome",6);
                        rig.passTest=null;director.Cut();
                        yield return Expose(key+"-Repeat",6);
                        if(rig.HardwareRays&&Shader.GetGlobalFloat("_NativeTrace")>.5f){
                            var baseline=SecondaryLight(key+"-Lit");
                            try{
                                Shader.SetGlobalFloat("_TrialFlatReturn",1);
                                director.Cut();yield return Expose(key+"-Direct",6);
                                SecondaryLight(key+"-Direct",baseline);
                            }finally{Shader.SetGlobalFloat("_TrialFlatReturn",0);}
                            director.Cut();yield return Expose(key+"-Again",6);
                            SecondaryLight(key+"-Again",baseline);
                        }
                        rig.film.fixedMeter=false;
                    }
                }
                if(!shortRun){
                    SetAngle(Viewpoint.Chase);
                    foreach(int s in new[]{8,24,44,57}){
                        Scrub(s);play=true;yield return Expose($"{key}-Road-{s:00}",8);play=false;
                    }
                    if(optics)Verify(rig.film.maxDisc==0,"driving remains sharp "+key);
                    SetAngle(Viewpoint.Trackside);
                    Scrub(16.84f);play=true;yield return Expose(key+"-Field",5);
                    play=false;
                }
                Verify(rig.film.response.active&&rig.film.hasDistribution,"optical path "+key);
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
