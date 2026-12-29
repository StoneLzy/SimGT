using System;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    // The viewpoint and lens are also stored in SourceArt/Blender/baybase.py.
    // A baked first-hit depth per texel makes moving vehicles go behind
    // trees, buildings and suspension cables without loading the whole city.
    public sealed class Harbour : IDisposable
    {
        [Serializable] sealed class Mark {public string id="";public float[] point=null;}
        // Unity JsonUtility has no jagged arrays. Bay export stores each
        // coordinate in a simple x,y,z triplet.
        [Serializable] sealed class Spot {public float x=0,y=0,z=0;}
        [Serializable] sealed class Route {
            public string name="";
            public Spot[] pts=null;
            public bool loop=false;
        }
        [Serializable] sealed class Coast {public Mark[] markers=null;public Route[] roads=null;}
        sealed class Lane {
            public Vector3[] samples;
            public float[] metres;
            public float Length=>metres[metres.Length-1];
            public Lane(Spot[] road,bool circuit) {
                samples=new Vector3[road.Length+(circuit?1:0)];metres=new float[samples.Length];
                for(int j=0;j<samples.Length;j++){
                    var p=road[j%road.Length];samples[j]=new Vector3(p.x,p.z,p.y);
                    if(j>0)metres[j]=metres[j-1]+Vector3.Distance(samples[j],samples[j-1]);
                }
            }
            public Vector3 At(float s) {
                s=Mathf.Repeat(s,Length);
                int k=Array.BinarySearch(metres,s);
                if(k>=0)return samples[k];
                k=~k;
                return Vector3.Lerp(samples[k-1],samples[k],Mathf.InverseLerp(metres[k-1],metres[k],s));
            }
        }
        struct Traveller {
            public Lane route;
            public Transform motor;
            public float speed,start;
        }
        readonly List<Traveller> traffic=new List<Traveller>();
        readonly Dictionary<string,Vector3> markers=new Dictionary<string,Vector3>();
        readonly GameObject root;
        readonly Camera aerial;
        public readonly LensGlass Glass;
        readonly PanelOutput panel;
        public void Range(bool composite,float paper=100){panel.enabled=composite;panel.paper=paper;}
        readonly Material ocean;
        readonly Material[] paints;
        readonly Texture2D depth;
        readonly Mesh panorama;
        const int layer=21;
        const float margin=1.16f,half=.7f;
        Vector2 offset;
        float clock,scale=1;
        bool moving;
        public Harbour(Transform parent) {
            root=VFX.Group("Koyo Bay",parent,layer);
            var obj=VFX.Group("Overlook",root.transform,layer);
            aerial=obj.AddComponent<Camera>();
            Glass=obj.AddComponent<LensGlass>();
            panel=obj.AddComponent<PanelOutput>();
            Range(PanelOutput.UsesHDR||PanelOutput.NeedsSDR(100));
            aerial.nearClipPlane=1;aerial.farClipPlane=33500;
            aerial.clearFlags=CameraClearFlags.SolidColor;
            aerial.backgroundColor=Color.black;
            aerial.allowMSAA=false;aerial.allowHDR=false;
            aerial.useOcclusionCulling=false;aerial.cullingMask=1<<layer;
            aerial.transform.SetPositionAndRotation(new Vector3(0,248,-768),Quaternion.Euler(18.75f,0,0));
            var front=Resources.Load<Texture2D>("Travel/Afternoon");
            var map=Resources.Load<TextAsset>("Travel/HarbourDepth");
            depth=new Texture2D(front.width,front.height,TextureFormat.RHalf,false,true){
                name="Koyo • visibility",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Point};
            depth.LoadRawTextureData(map.GetData<byte>());depth.Apply(false,true);
            Resources.UnloadAsset(map);
            ocean=VFX.Paint("Harbour",-1,front);
            ocean.SetTexture("_FirstHit",depth);
            panorama=VFX.Rectangle();
            panorama.bounds=new Bounds(Vector3.zero,Vector3.one*2300);
            VFX.Draw(root.transform,"Koyo • shore",panorama,ocean,layer,false,false);
            var ink=new[]{0xf5f7fb,0x0e45b7,0xfdcc25,0xff3725,0xf4f2e0,0x384560,0xacced9,0xf04d16};
            paints=new Material[ink.Length];
            for(int j=0;j<ink.Length;j++){
                paints[j]=VFX.Paint("Promenade");paints[j].SetColor("_Paint",VFX.Hex(ink[j]));
            }
            var streets=JsonUtility.FromJson<Coast>(Resources.Load<TextAsset>("Travel/Coast").text);
            foreach(var m in streets.markers)markers.Add(m.id,new Vector3(m.point[0],m.point[2],m.point[1]));
#if SIMGT_ONLINE
            markers["Online"]=markers["School"];
            markers["School"]=Vector3.Lerp(markers["Race"],markers["Archive"],.47f);
#endif
            markers["Team"]=Vector3.Lerp(markers["Cups"],markers["Archive"],.53f);
            var source=VFX.Package("Aerial");
            int id=0;
            foreach(var road in streets.roads){
                // No teleporting at open ends. Use only continuous loops.
                if(!road.loop)continue;
                bool race=road.name=="Raceway";
                var lane=new Lane(road.pts,true);
                int count=race?8:road.name=="Loop"?9:6;
                for(int j=0;j<count;j++){
                    var part=source.parts[(j+id*4)%source.parts.Length];
                    var mesh=VFX.Draw(root.transform,part.name,part.mesh,paints[id%paints.Length],layer,false,false);
                    float phase=race?(j%4)*.013f+(j/4)*.304f:(j+.26f*Mathf.Sin(6.12f*id))/(float)count;
                    traffic.Add(new Traveller{motor=mesh.transform,route=lane,start=(.105f+phase)*lane.Length,
                        speed=race?38.4f:road.name=="Loop"?12.3f:10.2f});
                    id++;
                }
            }
            root.SetActive(false);
        }
        public void Active(bool visible){
            if(root.activeSelf==visible)return;
            root.SetActive(visible);
            if(!visible)moving=false;
        }
        public Vector2 Point(string key){
            var p=aerial.WorldToScreenPoint(markers[key]);
            return (new Vector2(p.x,Screen.height-p.y)-Actions.Origin)/Actions.Scale;
        }
        public void Frame(string target,float dt,bool fixedTime,float approach,float impulse) {
            clock=fixedTime?2.31f:clock+dt;
            float unit=Actions.Scale,wide=Screen.width/unit,high=Screen.height/unit;
            float fill=Mathf.Clamp(Mathf.Max(wide/2160,high/1206),1,1.146f);
            float k=Mathf.Clamp01(1-Mathf.Exp(-dt*7.8f));
            float flow=fixedTime?0:.0036f*Mathf.Sin(.197f*clock);
            scale=!moving||fixedTime?fill:Mathf.Lerp(scale,fill+flow+.036f+.025f*impulse,k);
            float z=scale*(1+1.77f*approach);
            aerial.ResetProjectionMatrix();
            aerial.fieldOfView=2*Mathf.Atan(half*high/(1920*z))*Mathf.Rad2Deg;
            Vector2 aim=new Vector2(960,540)-Point(target);
            var sway=new Vector2(6*Mathf.Sin(clock*.122f),4*Mathf.Sin(clock*.19f));
            var pan=Vector2.ClampMagnitude(aim*(.094f/(1+1.77f*approach)),61)+sway;
            offset=Vector2.Lerp(offset,pan,k);
            if(!moving||fixedTime)offset=Vector2.zero;
            moving=true;
            float w=1920*z*margin,h=1080*z*margin;
            Vector2 crop=Vector2.Lerp(offset,aim,approach);
            float dx=Mathf.Max(0,(w-wide)*.5f-1),dy=Mathf.Max(0,(h-high)*.5f-1);
            crop.x=Mathf.Clamp(crop.x,-dx,dx);crop.y=Mathf.Clamp(crop.y,-dy,dy);
            var projection=aerial.projectionMatrix;
            projection.m02=-2*crop.x/wide;projection.m12=2*crop.y/high;
            aerial.projectionMatrix=projection;
            ocean.SetVector("_Window",new Vector4(wide/w,high/h,.5f-crop.x/w,.5f+crop.y/h));
            ocean.SetFloat("_Clock",clock);
            foreach(var traveller in traffic){
                float q=traveller.start+clock*traveller.speed;
                var p=traveller.route.At(q);
                var direction=traveller.route.At(q+1.7f)-traveller.route.At(q-1.7f);
                if(direction.sqrMagnitude>.001f)
                    traveller.motor.SetPositionAndRotation(p+Vector3.up*.17f,Quaternion.LookRotation(direction));
            }
        }
        public void Dispose(){
            VFX.Drop(root);VFX.Drop(panorama);VFX.Drop(depth);VFX.Drop(ocean);
            foreach(var mat in paints)VFX.Drop(mat);
        }
    }
}
