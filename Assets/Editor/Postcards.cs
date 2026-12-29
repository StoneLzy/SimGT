using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;

namespace SimGT.Editor
{
    public static class Postcards
    {
        // Shoot alternative views without touching the preview library.
        // One row per view: east, height, north, target XYZ, vertical fov.
        static void Scout(string folder,int course,Road road,LightingRig rig,Scenery stage,Precipitation drops,Camera camera,Texture2D tex,RenderTexture rt){
            var code=Tracks.Code[course];
            var rows=File.ReadAllLines(Path.Combine(folder,code+".txt"));
            int j=0;
            foreach(var line in rows){
                var parts=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length==0||line[0]=='#')continue;
                var row=Array.ConvertAll(parts,t=>float.Parse(t,System.Globalization.CultureInfo.InvariantCulture));
                Sky sky=row.Length>7?(Sky)(int)row[7]:Sky.Day;
                DayPart part=row.Length>8?(DayPart)(int)row[8]:DayPart.Noon;
                var p=new Vector3(row[0],row[1],row[2]);
                rig.Conditions(course,sky,part);
                stage.Animate(127.7f);
                camera.transform.position=p;
                camera.transform.LookAt(new Vector3(row[3],row[4],row[5]));
                camera.fieldOfView=row[6];
                var wth=Weather.At(sky,2,Tracks.Temperate(course),part,p.x,p.z);
                rig.TracksideExposure(road,wth,drops);camera.Render();
                var prev=RenderTexture.active;
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);tex.Apply(false);
                RenderTexture.active=prev;
                File.WriteAllBytes(Path.Combine(folder,code+"-"+j+++".jpg"),ImageConversion.EncodeToJPG(tex,92));
            }
        }
        [MenuItem("SimGT/Render circuit photographs")]
        public static void Render(){
            string output=Environment.GetEnvironmentVariable("SIMGT_CARD_DEST")??"Assets/Resources/Travel";
            string filter=Environment.GetEnvironmentVariable("SIMGT_CARDS")??"";
            Directory.CreateDirectory(output);
            var root=new GameObject("Travel photography");
            var rig=new LightingRig(root.transform,3);
            using var drops=new Precipitation(root.transform,null);
            int w=1600,h=900;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
            var camera=rig.camera;
            camera.enabled=false;camera.targetTexture=rt;camera.aspect=(float)w/h;
            var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
            string select=Environment.GetEnvironmentVariable("SIMGT_VENUES")??"";
            for(int course=0;course<Tracks.Count;course++){
                if(select.Length>0&&Array.IndexOf(select.Split(','),Tracks.Code[course])<0)continue;
                var road=VFX.Course(course);
                using var stage=new Scenery(root.transform,course);
                var folder=Environment.GetEnvironmentVariable("SIMGT_SCOUT");
                if(!string.IsNullOrEmpty(folder)){Scout(folder,course,road,rig,stage,drops,camera,tex,rt);continue;}
                foreach(var sky in Weather.Options)for(int tp=0;tp<Weather.Times;tp++){
                    var part=(DayPart)tp;
                    if(part==DayPart.Cycle)continue;
                    string key=Weather.CardKey(sky,part);
                    if(filter.Length>0&&Array.IndexOf(filter.Split(','),key)<0)continue;
                    rig.Conditions(course,sky,part);
                    stage.Animate(127.7f);
                    bool summit=course==3&&sky==Sky.Day&&part!=DayPart.Night;
                    Vector3 p=course switch {
                        0=>road.At(-107).Point3(-13,12.5f),
                        1=>road.At(2485).Point3(-35,17),
                        2=>road.At(-219).Point3(3.5f,4.33f),
                        4=>road.At(-93).Point3(-7.6f,7.31f),
                        5=>road.At(88).Point3(-5.51f,4.32f),
                        6=>road.At(917).Point3(4.7f,3.82f),
                        7=>road.At(-116).Point3(-5.2f,5.63f),
                        8=>road.At(65).Point3(-6.18f,4.57f),
                        9=>new Vector3(326,38.2f,-747),
                        10=>road.At(5258).Point3(-4.27f,5.45f),
                        11=>new Vector3(-205,93,-692),
                        12=>road.At(-187).Point3(-29,29),
                        // Karussell looking back across the concrete, GP timing tower,
                        // then the 24-hour return link with both circuits in view.
                        13=>road.At(12143).Point3(-1,5.2f),
                        14=>road.At(-142).Point3(-2,3.5f),
                        15=>road.At(-506).Point3(26,30.8f),
                        _=>summit?road.At(3600).Point3(0,1.57f):road.At(-64).Point3(-5.3f,2.64f)
                    };
                    Vector3 aim=course switch {
                        0=>road.At(-38).Point3(0,2),
                        1=>road.At(2500).Point3(0,2),
                        2=>road.At(-126).Point3(-4.3f,8.7f),
                        4=>road.At(1).Point3(1.43f,4.23f),
                        5=>road.At(223).Point3(2.31f,5.01f),
                        6=>road.At(1172).Point3(-1,11.2f),
                        7=>road.At(82).Point3(.6f,6.72f),
                        8=>road.At(216).Point3(1.07f,7.08f),
                        9=>new Vector3(301,13.5f,-514),
                        10=>new Vector3(-1093.4f,94.6f,81.1f),
                        11=>new Vector3(-66,37,-913),
                        12=>road.At(113).Point3(10,12),
                        13=>road.At(12112).Point3(-1.5f,1.8f),
                        14=>road.At(0).Point3(5,5.4f),
                        15=>road.At(-393).Point3(.7f,4.2f),
                        _=>summit?new Vector3(-18121.5f,1880,-1135.7f):road.At(24).Point3(1,6.32f)
                    };
                    // The corkscrew and the big wheel are unlit after dark.
                    // Compose around lane lights and the actual timing gantry.
                    bool night=part==DayPart.Night;
                    if(night&&course==1){p=road.At(-71).Point3(5,7);aim=road.At(84).Point3(0,4.5f);}
                    if(night&&course==2){p=road.At(65).Point3(-6,5);aim=road.At(230).Point3(0,4.3f);}
                    // After dark use the T13 chequered line on the Nordschleife.
                    // The 24h view looks back between the lit garages and grandstand.
                    if(night&&course==13){p=road.At(-14).Point3(-4,1.22f);aim=road.At(18).Point3(3.1f,.16f);}
                    if(night&&course==15){p=road.At(274).Point3(4,3.95f);aim=road.At(148).Point3(0,2.8f);}
                    camera.transform.position=p;
                    camera.transform.LookAt(aim);
                    camera.fieldOfView=course switch{
                        0=>35,1=>54,2=>41,4=>38,5=>31,6=>24,7=>31,8=>31,9=>39,10=>55.5f,11=>23,12=>34,
                        13=>night?31:38,14=>24.5f,15=>night?32:30.5f,_=>summit?23:32};
                    if(night&&course==1)camera.fieldOfView=35;
                    if(night&&course==2)camera.fieldOfView=31;
                    float t=sky==Sky.Dynamic?23:sky==Sky.Showers?47:sky==Sky.Clearing?68:2;
                    Weather wth=Weather.At(sky,t,Tracks.Temperate(course),part,p.x,p.z);
                    rig.TracksideExposure(road,wth,drops);
                    // Still-camera compensation only, before the film curve.
                    // Nothing here modifies a player's on-track metering.
                    if(night)rig.film.exposure*=course switch{1=>1.51f,2=>1.41f,11=>1.64f,_=>1};
                    camera.Render();
                    var prev=RenderTexture.active;
                    RenderTexture.active=rt;
                    tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply(false);
                    RenderTexture.active=prev;
                    string file=Path.Combine(output,road.code+"-"+key+".jpg");
                    File.WriteAllBytes(file,ImageConversion.EncodeToJPG(tex,91));
                    Debug.Log("Captured "+file);
                }
            }
            camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
            rig.Dispose();UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(root);
            if(output.StartsWith("Assets/"))AssetDatabase.Refresh();
        }
    }
}
