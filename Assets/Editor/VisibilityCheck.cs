using System;
using System.IO;
using UnityEngine;

namespace SimGT.Editor
{
    // The same road stations, lens, weather clock, physical eye and sky
    // capture for each pass. Includes the distant depth shell over Fuji.
    public static class VisibilityCheck
    {
        public static void Render(){
            string output=Path.Combine(".work","distance",Environment.GetEnvironmentVariable("SG_PASS")??"now");
            string only=Environment.GetEnvironmentVariable("SIMGT_VENUES")??"";
            Directory.CreateDirectory(output);
            var root=new GameObject("Atmosphere comparison");
            var rig=new LightingRig(root.transform,3);
            bool speed=Environment.GetEnvironmentVariable("SG_SPEED")=="1";
            int w=speed?1920:1536,h=w*9/16;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
            var camera=rig.camera;
            camera.enabled=false;camera.targetTexture=rt;camera.aspect=(float)w/h;
            var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            try{
                foreach(int course in new[]{3,2,6,1,0,4,5}){
                    if(only.Length>0&&Array.IndexOf(only.Split(','),Tracks.Code[course])<0)continue;
                    var road=VFX.Course(course);
                    using var stage=new Scenery(root.transform,course);
                    if(speed){
                        using var near=new VergeDetail(road);
                        rig.Conditions(course,Sky.Day,DayPart.Noon);
                        float kmh=course==1?210:300;
                        int side=course==1?1:-1;
                        int aboveThreshold=0,largestArea=0,changedFrames=0,maxGroups=0,minGroups=999,maxError=0,control=0;
                        long total=0;
                        byte[] baseline=new byte[w*h*3];
                        const int frames=240;
                        for(int i=0;i<frames;i++){
                            float s=(course==1?430f:course==0?386f:course==3?-487f:78f)+i*kmh/216;
                            float d=side*(road.At(s).width-.81f);
                            float t=41+i/60f;
                            stage.Animate(t);
                            camera.transform.position=road.At(s).Point3(d,.91f);
                            camera.transform.LookAt(road.At(s+19).Point3(d+side*.5f,.43f));
                            camera.fieldOfView=course==0?Mathf.Lerp(53,23,.5f-.5f*Mathf.Cos(2*Mathf.PI*i/frames)):57;
                            rig.AdvanceSky(Weather.At(Sky.Day,t,road.Temperate),0);
                            if(i==0)rig.Capture(camera.transform.position,Vector3.up,true);
                            void Grab(int q,bool reference){
                                near.Show(camera,q,reference);
                                camera.Render();
                                var old=RenderTexture.active;RenderTexture.active=rt;
                                image.ReadPixels(new Rect(0,0,w,h),0,0,false);
                                RenderTexture.active=old;
                            }
                            // Warm the exposure history before evaluating geometry.
                            if(i==0){Grab(3,false);Grab(3,false);}
                            Grab(3,false);
                            maxGroups=Math.Max(maxGroups,near.DrawnGroups);
                            minGroups=Math.Min(minGroups,near.DrawnGroups);
                            image.GetRawTextureData<byte>().CopyTo(baseline);
                            File.WriteAllBytes(Path.Combine(output,$"{road.code}-{i:D4}.jpg"),ImageConversion.EncodeToJPG(image,96));
                            Grab(3,true);
                            var data=image.GetRawTextureData<byte>();
                            int changed=0,above=0;
                            for(int j=0;j<baseline.Length;j++){
                                int diff=Math.Abs(data[j]-baseline[j]);
                                if(diff>3)above++;
                                if(diff>0){changed++;maxError=Math.Max(maxError,diff);}
                            }
                            if(changed>0)changedFrames++;
                            aboveThreshold+=above;largestArea=Math.Max(above,largestArea);
                            if(changed>10){
                                Grab(3,false);
                                var again=image.GetRawTextureData<byte>();
                                int mismatch=0;
                                for(int j=0;j<baseline.Length;j++)if(again[j]!=baseline[j])mismatch++;
                                Debug.Log($"Repeat {road.code} frame {i} initial {changed} self {mismatch}");
                            }
                            total+=changed;
                            if(i%40==0){
                                Grab(0,false);
                                var check=image.GetRawTextureData<byte>();
                                for(int j=0;j<baseline.Length;j++)if(Math.Abs(check[j]-baseline[j])>3)control++;
                                Debug.Log($"Verge {road.code} frame {i}, differences {changed}, control {control}");
                            }
                        }
                        Debug.Log($"Speedcheck {road.code} {kmh} km/h {frames} frames, groups {minGroups}..{maxGroups}, differing frames {changedFrames}, channels {total}, peak {maxError}, >3 {aboveThreshold} largest {largestArea}, control {control}");
                        continue;
                    }
                    if(Environment.GetEnvironmentVariable("SG_SHOULDER")=="1"){
                        using var near=new VergeDetail(road);
                        rig.Conditions(course,Sky.Day,DayPart.Noon);stage.Animate(127.7f);
                        int s=course switch{3=>-173,0=>540,1=>540,2=>540,4=>1900,_=>2240};
                        int side=course==1?1:-1;
                        for(int pose=0;pose<2;pose++){
                            float d=road.At(s).width+(pose==0?-.24f:2.89f);
                            var point=road.At(s).Point3(side*d,pose==0?.76f:.42f);
                            camera.transform.position=point;
                            camera.transform.LookAt(road.At(s+(pose==0?11:4)).Point3(side*(d+.41f),.11f));
                            camera.fieldOfView=pose==0?48:34;
                            rig.AdvanceSky(Weather.At(Sky.Day,2,road.Temperate),0);
                            rig.Capture(point,Vector3.up,true);
                            foreach(var detail in new[]{0,3}){
                                near.Show(camera,detail);
                                camera.Render();
                                var previous=RenderTexture.active;RenderTexture.active=rt;
                                image.ReadPixels(new Rect(0,0,w,h),0,0);image.Apply(false);
                                RenderTexture.active=previous;
                                File.WriteAllBytes(Path.Combine(output,$"{road.code}-{pose}-{detail}.jpg"),ImageConversion.EncodeToJPG(image,97));
                            }
                        }
                        continue;
                    }
                    (Vector3 eye,Vector3 aim,float degrees) View(int s,float d,float z,int t,float a,float b,float angle)=>
                        (road.At(s).Point3(d,z),road.At(t).Point3(a,b),angle);
                    var view=course switch{
                        0=>View(-107,-13,12.5f,-38,0,2,35),
                        1=>View(2485,-35,17,2500,0,2,54),
                        2=>View(-219,3.5f,4.33f,-126,-4.3f,8.7f,41),
                        3=>(road.At(3600).Point3(0,1.57f),new Vector3(-18121.5f,1880,-1135.7f),23f),
                        4=>View(-93,-7.6f,7.31f,1,1.43f,4.23f,38),
                        5=>View(88,-5.51f,4.32f,223,2.31f,5.01f,31),
                        _=>View(917,4.7f,3.82f,1172,-1,11.2f,24)
                    };
                    var (eye,look,lens)=view;
                    if(Environment.GetEnvironmentVariable("SG_LAYERS")=="1"){
                        void Snap(Sky sky,DayPart part,int seconds,int fog,string name){
                            rig.rainMist=fog;
                            rig.Conditions(course,sky,part);
                            stage.Animate(127.7f);
                            camera.transform.position=eye;camera.transform.LookAt(look);camera.fieldOfView=lens;
                            var wth=Weather.At(sky,seconds,Tracks.Temperate(course),part,eye.x,eye.z);
                            rig.AdvanceSky(wth,wth.water);
                            rig.Capture(eye,Vector3.up,true);camera.Render();
                            var prev=RenderTexture.active;RenderTexture.active=rt;
                            image.ReadPixels(new Rect(0,0,w,h),0,0);image.Apply(false);
                            RenderTexture.active=prev;
                            string dest=Path.Combine(output,$"{road.code}-{name}.jpg");
                            File.WriteAllBytes(dest,ImageConversion.EncodeToJPG(image,96));
                            Debug.Log($"Checked {dest} sun={wth.localHour:F2} mist={Shader.GetGlobalVector("_Mist").w:F6}");
                        }
                        foreach(int fog in new[]{0,1,2,3}){
                            Snap(Sky.Rain,DayPart.Noon,2,fog,"Rain"+fog);
                            Snap(Sky.Storm,DayPart.Noon,2,fog,"Storm"+fog);
                            Snap(Sky.Storm,DayPart.Night,6,fog,"Night"+fog);
                            Snap(Sky.Day,DayPart.Noon,2,fog,"Clear"+fog);
                        }
                        foreach(int t in new[]{0,30,100,200,335,370,395,445,590,685,719})
                            Snap(Sky.Day,DayPart.Cycle,t,2,"Cycle"+t);
                        continue;
                    }
                    foreach(var (sky,period,t) in new[]{
                       (Sky.Day,DayPart.Noon,2f),(Sky.Cloudy,DayPart.Noon,2f),(Sky.Rain,DayPart.Noon,2f),
                       (Sky.Storm,DayPart.Noon,2f),(Sky.Storm,DayPart.Night,6f),
                       (Sky.Dynamic,DayPart.Noon,57f),(Sky.Clearing,DayPart.Noon,49f),
                       (Sky.Showers,DayPart.Dusk,91f)}){
                        rig.Conditions(course,sky,period);stage.Animate(127.7f);
                        camera.transform.position=eye;camera.transform.LookAt(look);camera.fieldOfView=lens;
                        var front=Weather.At(sky,t,Tracks.Temperate(course),period,eye.x,eye.z);
                        rig.AdvanceSky(front,front.water);
                        rig.film.exposure=rig.metering;
                        rig.Capture(eye,Vector3.up,true);camera.Render();
                        var last=RenderTexture.active;RenderTexture.active=rt;
                        image.ReadPixels(new Rect(0,0,w,h),0,0);image.Apply(false);
                        RenderTexture.active=last;
                        string file=Path.Combine(output,$"{road.code}-{sky}"+(period==DayPart.Night?"-Night":"")+".jpg");
                        File.WriteAllBytes(file,ImageConversion.EncodeToJPG(image,95));
                        Debug.Log($"Captured {file} rain={front.shower:F2} mist={Shader.GetGlobalVector("_Mist"):F5}");
                    }
                }
            }finally{
                camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
                rig.Dispose();UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
