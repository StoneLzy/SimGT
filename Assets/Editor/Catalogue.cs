using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace SimGT.Editor
{
    public static class Catalogue
    {
        static Color32[] Read(RenderTexture output){
            var old=RenderTexture.active;
            RenderTexture.active=output;
            var tex=new Texture2D(output.width,output.height,TextureFormat.RGBA32,false,false);
            tex.ReadPixels(new Rect(0,0,output.width,output.height),0,0);tex.Apply();
            var pixels=tex.GetPixels32();RenderTexture.active=old;
            Object.DestroyImmediate(tex);return pixels;
        }
        static void WritePavilion(string directory){
            // Copy mip 2 of the actual HDR probe used by the dealership.
            // Mip 0 is far larger than the output thumbnails need.
            var source=Shader.GetGlobalTexture("_Environment") as RenderTexture;
            const int size=DealerPhotography.Size;
            if(!source||source.dimension!=TextureDimension.Cube||source.width!=size*4)
                throw new InvalidOperationException("Missing dealer light probe");
            var request=AsyncGPUReadback.Request(source,2,TextureFormat.RGBAHalf);
            request.WaitForCompletion();
            if(request.hasError||request.layerCount!=6)
                throw new InvalidOperationException("Failed to capture the six dealer probe faces");
            using var output=File.Create(Path.Combine(directory,"DealerProbe.bytes"));
            for(int face=0;face<6;face++){
                var bytes=request.GetData<byte>(face);
                if(bytes.Length!=size*size*8)throw new InvalidOperationException("Unexpected probe format");
                output.Write(bytes.ToArray(),0,bytes.Length);
            }
        }
        public static void Render(){
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("Catalogue photography");
            const int width=1536,height=608;
            // Render at double size. Resolve the matte and colour together,
            // avoiding pale fringes on paint against a dark menu background.
            string proof=Environment.GetEnvironmentVariable("SIMGT_PROOF");
            var destination=string.IsNullOrEmpty(proof)?"Assets/Resources/Insignia":proof;
            Directory.CreateDirectory(destination);
            const int site=-2;
            bool saveProbe=Environment.GetEnvironmentVariable("SIMGT_TUNERS")!="1";
            var output=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
            var matte=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear,4);
            var mask=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/Cutout.shader");
            using var rig=new LightingRig(root.transform,3);
            using var stage=new Scenery(root.transform,site);
            var cam=rig.camera;
            cam.enabled=false;cam.targetTexture=output;
            cam.aspect=(float)width/height;
            var alpha=VFX.Group("Object ID",root.transform).AddComponent<Camera>();
            alpha.enabled=false;
            rig.Conditions(site,Sky.Day);
            rig.film.bloom=.014f;rig.film.vignette=.059f;rig.film.saturation=.959f;
            rig.film.adaptation=0;rig.film.motion=0;rig.film.aperture=0;
            string key=Environment.GetEnvironmentVariable("SIMGT_MODELS");
            bool tuned=Environment.GetEnvironmentVariable("SIMGT_TUNERS")=="1";
            int count=tuned?Model.All.Length+DriftGarage.Models.Length+1:Model.All.Length;
            for(int offer=0;offer<count;offer++){
                bool attack=tuned&&offer==count-1;
                bool drift=!attack&&offer>=Model.All.Length;
                int id=attack?Array.FindIndex(Model.All,m=>m.file=="Altezza"):drift?Array.FindIndex(Model.All,m=>m.file==DriftGarage.Models[offer-Model.All.Length]):offer;
                var spec=attack?Coachbuilder.Attack(id):drift?DriftGarage.Make(id):tuned?Coachbuilder.Make(id):Setup.Factory(id);
                var m=Model.All[id];
                if(!string.IsNullOrEmpty(key)&&Array.IndexOf(key.Split(','),m.file)<0)continue;
                using var car=new RoadCar(root.transform,spec,true);
                rig.field=new[]{car};rig.FocusCar(car);
                float distance=DealerPhotography.Frame(cam,car,(float)width/height);
                cam.cullingMask=VFX.CarMask;cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.18f,.21f,.24f,0);
                rig.film.exposure=DealerPhotography.Exposure;
                rig.film.focalDistance=distance;
                car.Fit(spec);car.Pose(CarPose.Static(m));
                rig.Capture(Vector3.zero,Vector3.up,true,true);
                if(saveProbe){WritePavilion(destination);saveProbe=false;}
                cam.Render();cam.Render();
                var colour=Read(output);
                alpha.CopyFrom(cam);alpha.enabled=false;alpha.transform.SetPositionAndRotation(cam.transform.position,cam.transform.rotation);
                alpha.backgroundColor=Color.black;alpha.targetTexture=matte;
                alpha.allowHDR=false;alpha.depthTextureMode=DepthTextureMode.None;
                alpha.RenderWithShader(mask,"");
                var cutout=Read(matte);
                int pixels=0;
                for(int j=0;j<colour.Length;j++){
                    colour[j].a=cutout[j].r;
                    if(colour[j].a>0)pixels++;
                }
                if(pixels<width*height*.09f||pixels>width*height*.74f)throw new InvalidOperationException(m.file+" coverage "+pixels);
                var same=new Color32[width*height/4];
                for(int y=0;y<height;y+=2)for(int x=0;x<width;x+=2){
                    int offset=y*width+x;
                    Color sum=Color.clear;
                    float weight=0,alphaSum=0;
                    for(int n=0;n<4;n++){
                        Color c=colour[offset+n%2+(n/2)*width];
                        if(c.a<=0)continue;
                        sum+=c.linear*(c.a*c.a);weight+=c.a*c.a;alphaSum+=c.a;
                    }
                    if(weight==0)continue;
                    Color result=(sum/weight).gamma;
                    result.a=.25f*alphaSum;
                    same[y*width/4+x/2]=result;
                }
                var tex=new Texture2D(width/2,height/2,TextureFormat.RGBA32,false);
                tex.SetPixels32(same);tex.Apply();
                File.WriteAllBytes(Path.Combine(destination,(attack?"Attack":drift?"Drift":tuned?"Tuner":"Car")+m.file+".png"),tex.EncodeToPNG());
                Object.DestroyImmediate(tex);rig.FocusCar(null);rig.field=null;
                Debug.Log("Captured "+m.file+" • "+pixels+" covered pixels");
            }
            cam.targetTexture=null;alpha.targetTexture=null;
            RenderTexture.ReleaseTemporary(output);RenderTexture.ReleaseTemporary(matte);
            AssetDatabase.Refresh();
        }
    }
}
