using System;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // A chassis id and VIN identify a delivery. Replacing its A/B/C
        // sheet in place is common, so keep a deep copy of the visual fields.
        // The cache never holds a second live garage or a loaded car mesh.
        sealed class GaragePortraitCache : IDisposable
        {
            const int Capacity=24,Width=480,Height=190,Layer=15;
            sealed class Entry
            {
                public int serial,slot,seen,retry;
                public Setup build;
                public Registration plate;
                public RenderTexture image;
                public void Release(){
                    if(image){image.Release();VFX.Drop(image);}
                    image=null;
                }
            }
            readonly List<Entry> items=new List<Entry>(Capacity);
            readonly List<Renderer> renderers=new List<Renderer>(128);
            readonly List<int> layers=new List<int>(128);
            Camera camera;
            Material print;
            Entry loading;
            ResourceRequest request;
            int next;
            bool warned;

            public Texture Request(int serial,int slot,Setup build,Registration plate){
                Entry item=null,oldest=null;
                int frame=Time.frameCount;
                for(int i=0;i<items.Count;i++){
                    var candidate=items[i];
                    if(candidate.serial==serial&&candidate.slot==slot&&candidate.build.car==build.car){
                        item=candidate;
                        break;
                    }
                    if(candidate!=loading&&(oldest==null||candidate.seen<oldest.seen))oldest=candidate;
                }
                if(item==null){
                    if(items.Count<Capacity){item=new Entry();items.Add(item);}
                    else{
                        if(oldest==null||oldest.seen==frame)return null;
                        item=oldest;item.Release();item.build=null;
                    }
                    item.serial=serial;item.slot=slot;
                }
                item.seen=frame;
                if(item.build==null||!item.plate.Equals(plate)||!StillWears(build,item.build)){
                    item.Release();item.build=build.Copy();item.plate=plate;item.retry=0;
                }
                return item.image&&item.image.IsCreated()?item.image:null;
            }

            // Consume at most one visible request. While a rail is scrolling
            // no requests for off-screen rows are retained in a work queue.
            public void Tick(ClubGame game,bool showroom){
                int frame=Time.frameCount;
                if(!showroom){
                    if(request!=null&&request.isDone){request=null;loading=null;}
                    return;
                }
                if(frame<next)return;
                Entry job=null;
                if(request!=null){
                    if(!request.isDone)return;
                    if(loading.seen>=frame-3&&request.asset)job=loading;
                    request=null;loading=null;
                }
                bool borrow=false;
                var live=game.display;
                if(job==null){
                    for(int i=0;i<items.Count;i++){
                        var entry=items[i];
                        if(frame-entry.seen>3||entry.retry>frame||entry.image&&entry.image.IsCreated())continue;
                        if(live!=null&&live.root&&live.root.activeInHierarchy&&!live.Cockpit&&
                            live.setup.car==entry.build.car&&StillWears(live.setup,entry.build)){
                            job=entry;borrow=true;break;
                        }
                        if(job==null||entry.seen>job.seen)job=entry;
                    }
                    if(job==null)return;
                    if(!borrow){
                        // VFX.Package can then obtain the already-resident asset.
                        request=Resources.LoadAsync<ModelAsset>("Models/"+Model.All[job.build.car].file);
                        request.priority=-10;
                        loading=job;return;
                    }
                }
                next=frame+4;
                try{
                    if(borrow)Capture(live,job);
                    else{
                        using var car=new RoadCar(game.transform,job.build,true,false,.16f);
                        car.Register(job.plate);
                        Capture(car,job);
                    }
                }catch(Exception error){
                    job.Release();job.retry=frame+300;
                    if(!warned){warned=true;Debug.LogWarning("Garage portrait for "+job.build.car+": "+error);}
                }
            }
            void Prepare(){
                if(!print)print=VFX.Paint("GaragePrint");
                if(camera)return;
                var go=new GameObject("Garage portrait camera"){hideFlags=HideFlags.HideAndDontSave};
                go.SetActive(false);
                camera=go.AddComponent<Camera>();camera.enabled=false;
                camera.cullingMask=1<<Layer;
                camera.clearFlags=CameraClearFlags.SolidColor;
                // Same neutral backing as Catalogue. The zero alpha remains
                // available for the cutout while the glass sees a studio wall.
                camera.backgroundColor=new Color(.18f,.21f,.24f,0);
                camera.useOcclusionCulling=false;camera.allowMSAA=false;
                camera.depthTextureMode=DepthTextureMode.None;
                camera.nearClipPlane=.15f;camera.farClipPlane=42;
                go.SetActive(true);
            }
            void Capture(RoadCar car,Entry item){
                Prepare();
                var m=car.model;
                float aspect=Width/(float)Height;
                var target=new Vector3(0,m.height*(m.file=="Altezza"?.414f:.478f),m.BumperBias);
                float distance=m.length*2.48f;
                var eye=new Vector3(1f,.167f,.657f).normalized;
                camera.transform.SetPositionAndRotation(target+eye*distance,Quaternion.LookRotation(-eye));
                camera.aspect=aspect;
                camera.fieldOfView=2*Mathf.Atan2(Mathf.Max(m.height*.70f,m.length*.575f/aspect),distance)*Mathf.Rad2Deg;
                camera.allowHDR=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf);
                var format=camera.allowHDR?RenderTextureFormat.ARGBHalf:RenderTextureFormat.ARGB32;
                var previous=RenderTexture.active;
                var source=RenderTexture.GetTemporary(Width*2,Height*2,24,format,RenderTextureReadWrite.Linear);
                try{
                    // Borrow the matching display without ever re-fitting it,
                    // changing the main camera or modifying the lighting rig.
                    car.root.GetComponentsInChildren<Renderer>(false,renderers);
                    foreach(var renderer in renderers){
                        var obj=renderer.gameObject;
                        layers.Add(obj.layer);
                        if(((1<<obj.layer)&VFX.CarMask)!=0)obj.layer=Layer;
                    }
                    camera.targetTexture=source;
                    camera.Render();
                    item.Release();
                    item.image=new RenderTexture(Width,Height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                        hideFlags=HideFlags.DontSave,name="Garage "+m.file+" "+item.serial+"/"+item.slot,
                        filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                    if(!item.image.Create())throw new InvalidOperationException("Garage image allocation");
                    UnityEngine.Graphics.Blit(source,item.image,print,0);
                }finally{
                    for(int i=layers.Count-1;i>=0;i--)if(renderers[i])renderers[i].gameObject.layer=layers[i];
                    layers.Clear();renderers.Clear();
                    camera.targetTexture=null;RenderTexture.active=previous;
                    RenderTexture.ReleaseTemporary(source);
                }
            }
            public void Dispose(){
                foreach(var item in items)item.Release();
                items.Clear();loading=null;request=null;
                if(camera)VFX.Drop(camera.gameObject);
                VFX.Drop(print);camera=null;print=null;
            }
        }
    }
}
