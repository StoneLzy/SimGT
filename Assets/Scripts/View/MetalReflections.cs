using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // Rasterise only the reflective skin in a tight, pixel-aligned crop.
    // Metal returns distance and triangle/instance ID. Both backends then
    // shade the hit with the very same HDR environment, decals and lights.
    internal sealed class MetalReflections:IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Instance {
            public Vector3 x,y,z,p;
            public int model,wing,splitter,mask;
        }
        readonly Instance[] fleet=new Instance[8];
        readonly RoadCar[] entrants=new RoadCar[8];
        readonly Rect[] boxes=new Rect[8];
        readonly float[] importance=new float[8];
        internal int Receivers{get;private set;}
        internal int Lines{get;private set;}
        static readonly int projection=Shader.PropertyToID("_OpticVP");
        readonly float[] eye=new float[3];
        IntPtr scene,callback;
        CommandBuffer buffer;
        Material start,resolve;
        sealed class Targets:IDisposable {
            public RenderTexture normals,hits,light;
            public IntPtr from,to;
            public Targets(int w,int h) {
                normals=CreateTarget(w,h,true);
                hits=CreateTarget(w,h,false);
                light=VFX.Target(w,h,0,"Reflected vehicle radiance",true,true);
                from=normals.GetNativeTexturePtr();
                to=hits.GetNativeTexturePtr();
            }
            static RenderTexture CreateTarget(int w,int h,bool normals){
                // The Metal kernel only returns a distance and an exact integer ID.
                // Keep all 32 bits of both, avoid writing two unused components.
                bool compact=!normals&&SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGFloat)&&
                    SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.RGFloat);
                var rt=new RenderTexture(w,h,normals?24:0,compact?RenderTextureFormat.RGFloat:RenderTextureFormat.ARGBFloat,
                   RenderTextureReadWrite.Linear) {
                       name=normals?"Reflection origins":"Metal intersections",enableRandomWrite=!normals,
                       filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,antiAliasing=1
                };
                rt.Create();
                return rt;
            }
            public void Dispose(){VFX.Release(ref normals);VFX.Release(ref hits);VFX.Release(ref light);}
        }
        readonly Targets[] sizes=new Targets[4];
        // A trailing pack or a side-on car typically fills a wide strip.
        // Fit the strip, not a nearly square dispatch. Preserve centre
        // alignment through mip 4 (deltas in multiples of 32), the ray
        // density of every tier and the ceiling for full-frame passes.
        readonly int[] widths={512,896,1344,1824},heights={224,472,656,1040};
        public bool Ready=>scene!=IntPtr.Zero;
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
        [DllImport("SimOptics")]static extern IntPtr SGStart([In]byte[] blob,int n);
        [DllImport("SimOptics")]static extern void SGStop(IntPtr scene);
        [DllImport("SimOptics")]static extern IntPtr SGEvent();
        [DllImport("SimOptics")]static extern IntPtr SGQueue(IntPtr scene,IntPtr input,IntPtr output,[In]float[] xyz,[In]Instance[] data,int count);
#endif
        public MetalReflections(byte[] data) {
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Metal||
               !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBFloat)||
               Environment.GetEnvironmentVariable("SIMGT_FORCE_BVH")=="1")return;
            try{
                callback=SGEvent();
                scene=SGStart(data,data.Length);
            }catch(Exception e) when (e is DllNotFoundException||e is EntryPointNotFoundException||e is BadImageFormatException){
                Debug.Log("SimGT triangle BVH fallback. "+e.Message);
            }
            if(!Ready){Debug.Log("SimOptics scene unavailable");return;}
            start=VFX.Paint("RayStart");
            resolve=VFX.Paint("ReflectedLight");
            buffer=new CommandBuffer{name="Metal secondary visibility"};
            Debug.Log("SimGT Metal ray tracing ready");
#endif
        }
        public void Car(int i,RoadCar car) {
            entrants[i]=car;
            var m=car.hull.localToWorldMatrix;
            fleet[i]=new Instance{x=m.GetColumn(0),y=m.GetColumn(1),z=m.GetColumn(2),p=m.GetColumn(3),
                model=car.setup.car,wing=car.setup.wing,splitter=car.setup.BodyOptions,mask=255};
        }
        static Rect Window(Camera cam,RoadCar car){
            if(car.Cockpit||(cam.cullingMask&(1<<car.root.layer))==0)return default;
            Vector3 relative=car.pose.center-cam.transform.position;
            if(Vector3.Dot(relative,cam.transform.forward)<-.6f*car.model.length)return default;
            int w=cam.pixelWidth,h=cam.pixelHeight;
            var model=car.model;
            float ceiling=Mathf.Max(model.height+.13f,car.MotionBounds.max.y);
            float x0=2,y0=2,x1=-1,y1=-1;
            bool front=false;
            var mat=cam.projectionMatrix*cam.worldToCameraMatrix*car.hull.localToWorldMatrix;
            for(int i=0;i<8;i++){
                var pt=new Vector4((i%2==0?-1:1)*(.184f+model.width*.5f),
                    (i&2)==0?-.135f:ceiling,model.BumperBias+((i&4)==0?-1:1)*(model.length*.5f+.18f),1);
                var a=mat*pt;
                front|=a.w>cam.nearClipPlane;
                a.w=Mathf.Max(cam.nearClipPlane,a.w);
                float u=.5f+.5f*a.x/a.w,v=.5f+.5f*a.y/a.w;
                x0=Mathf.Min(x0,u);y0=Mathf.Min(y0,v);
                x1=Mathf.Max(x1,u);y1=Mathf.Max(y1,v);
            }
            if(!front)return default;
            return Rect.MinMaxRect(Mathf.Max(0,Mathf.Floor(x0*w)-2),Mathf.Max(0,Mathf.Floor(y0*h)-2),
                Mathf.Min(w,Mathf.Ceil(x1*w)+2),Mathf.Min(h,Mathf.Ceil(y1*h)+2));
        }
        static Rect Combine(Rect a,Rect b){
            if(a.width<2||a.height<2)return b;
            return Rect.MinMaxRect(Mathf.Min(a.xMin,b.xMin),Mathf.Min(a.yMin,b.yMin),
                Mathf.Max(a.xMax,b.xMax),Mathf.Max(a.yMax,b.yMax));
        }
        // Use one acceleration structure, one origin pass and one dispatch.
        // Nearby visible panels share the focal crop. Do not stretch the
        // dispatch around a car outside the camera or an empty cockpit.
        Rect TargetsFor(Camera cam,int count,bool full){
            if(!full||count==1){
                var box=Window(cam,entrants[0]);
                if(box.width>1&&box.height>1)Receivers=1;
                return box;
            }
            // The largest visible surface owns the initial crop, irrespective
            // of grid position. Otherwise changing the subject can discard
            // the nearer, larger car and change the resolution of both.
            Rect area=default;
            float zoom=.5f*cam.pixelHeight/Mathf.Tan(Mathf.Deg2Rad*cam.fieldOfView*.5f);
            for(int i=0;i<count;i++){
                var car=entrants[i];
                var box=boxes[i]=Window(cam,car);
                float scale=zoom/Mathf.Max(.4f,(car.pose.center-cam.transform.position).magnitude);
                importance[i]=scale<(car.Traced?22:26)||box.width<12||box.height<8?0:
                    Mathf.Min(box.width*box.height,scale*scale*9f)*(car.Traced?1.1f:1);
            }
            int visible=0;
            for(int k=0;k<count&&visible<4;k++){
                int next=-1;float best=0;
                for(int i=0;i<count;i++){
                    if(importance[i]>best){next=i;best=importance[i];}
                }
                if(next<0)break;
                importance[next]=0;
                var test=Combine(area,boxes[next]);
                float share=best/(cam.pixelWidth*cam.pixelHeight);
                float budget=Mathf.Lerp(742000,cam.pixelWidth*cam.pixelHeight,Mathf.InverseLerp(.009f,.042f,share));
                if(visible>0&&test.width*test.height>Mathf.Max(budget,area.width*area.height*1.545f))continue;
                area=test;Receivers|=1<<next;visible++;
            }
            return area;
        }
        public bool Draw(Camera cam,RoadCar car,int count,bool self,int grade){
            Receivers=Lines=0;
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            if(count<=0||!Ready||car==null)return false;
            Rect viewport=TargetsFor(cam,count,grade==3);
            if(Receivers==0||viewport.width<2||viewport.height<2)return false;
            float density=grade==3?1f:.728f;
            int s=0;
            while(s<3&&(viewport.width*density>widths[s]||viewport.height*density>heights[s]))s++;
            var dst=sizes[s];
            if(dst==null){
                double begin=FramePacer.measuring?Time.realtimeSinceStartupAsDouble:0;
                dst=sizes[s]=new Targets(widths[s],heights[s]);
                if(FramePacer.measuring)ViewTrace.current.allocateMs=(Time.realtimeSinceStartupAsDouble-begin)*1000;
            }
            if(FramePacer.measuring){
                ViewTrace.current.cropW=(int)viewport.width;
                ViewTrace.current.cropH=(int)viewport.height;
                ViewTrace.current.rayW=dst.hits.width;
                ViewTrace.current.rayH=dst.hits.height;
                ViewTrace.current.receivers=Receivers;
            }
            Lines=heights[s];
            float w=Mathf.Max(viewport.width,widths[s]/density);
            float h=Mathf.Max(viewport.height,heights[s]/density);
            var clip=Matrix4x4.identity;
            clip.m00=cam.pixelWidth/w;clip.m11=cam.pixelHeight/h;
            clip.m03=(cam.pixelWidth-2*Mathf.Round(viewport.center.x))/w;
            clip.m13=(cam.pixelHeight-2*Mathf.Round(viewport.center.y))/h;
            Matrix4x4 vp=clip*GL.GetGPUProjectionMatrix(cam.projectionMatrix,false)*cam.worldToCameraMatrix;
            var point=cam.transform.position;
            eye[0]=point.x;eye[1]=point.y;eye[2]=point.z;
            fleet[0].mask=self?255:0;
            buffer.Clear();
            buffer.SetGlobalMatrix(projection,vp);
            buffer.SetRenderTarget(dst.normals);
            buffer.ClearRenderTarget(true,true,Color.clear);
            for(int i=0;i<count;i++){
                if((Receivers&(1<<i))==0)continue;
                foreach(var piece in entrants[i].specular){
                    if(piece.enabled&&piece.gameObject.activeInHierarchy)buffer.DrawRenderer(piece,start,0,0);
                }
            }
            var job=SGQueue(scene,dst.from,dst.to,eye,fleet,count);
            if(job==IntPtr.Zero)return false;
            buffer.IssuePluginEventAndData(callback,0,job);
            buffer.SetGlobalVector("_OpticFrom",point);
            buffer.SetGlobalVector("_HitSize",new Vector4(dst.hits.width,dst.hits.height,0,0));
            buffer.SetGlobalTexture("_OpticHits",dst.hits);
            buffer.Blit(dst.normals,dst.light,resolve,0);
            buffer.GenerateMips(dst.light);
            var active=RenderTexture.active;
            double submit=FramePacer.measuring?Time.realtimeSinceStartupAsDouble:0;
            Graphics.ExecuteCommandBuffer(buffer);
            if(FramePacer.measuring)ViewTrace.current.executeMs=(Time.realtimeSinceStartupAsDouble-submit)*1000;
            RenderTexture.active=active;
            Shader.SetGlobalMatrix(projection,vp);
            Shader.SetGlobalTexture("_OpticHits",dst.hits);
            Shader.SetGlobalTexture("_OriginSkin",dst.normals);
            Shader.SetGlobalTexture("_ReflectedLight",dst.light);
            return true;
#else
            return false;
#endif
        }
        public void Dispose(){
            buffer?.Release();
            VFX.Drop(start);VFX.Drop(resolve);
            foreach(var t in sizes)t?.Dispose();
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            if(Ready)SGStop(scene);
#endif
            scene=IntPtr.Zero;
        }
    }
}
