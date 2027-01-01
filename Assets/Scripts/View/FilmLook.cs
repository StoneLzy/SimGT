using UnityEngine;

namespace SimGT
{
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public sealed class FilmLook : MonoBehaviour
    {
        Material film;
        readonly Diffraction diffraction=new();
        internal readonly EdgeResolve edges=new();
        internal RainVolume rainAir;
        internal SurfaceOcclusion surface;
        internal bool lateContactTest;
        internal bool surfacePrepared{get;private set;}
        // No extra colour pass in a showroom, on the low tiers or in a
        // clear, dry race. The original pass remains the fallback there.
        internal void ContactBeforeAir(bool suspended){
            if(surface)surface.enabled=suspended&&exterior&&processing&&!referenceChart&&
                quality>=2&&contact>.001f&&!lateContactTest;
        }
        internal readonly SunColumns sunlight=new();
        float priorExposure,priorAperture,priorFocus;
        void OnPreCull(){
            surfacePrepared=false;
            if(!lens)lens=GetComponent<Camera>();
            // The car can be parked while photo controls are moving.
            // A new exposure or focus rack invalidates an exact hold.
            if(exterior&&edges.stopped&&(Mathf.Abs(exposure-priorExposure)>.0001f||
                Mathf.Abs(aperture-priorAperture)>.0001f||Mathf.Abs(focalDistance-priorFocus)>.001f))
                edges.Cut();
            priorExposure=exposure;priorAperture=aperture;priorFocus=focalDistance;
            edges.Begin(lens,processing&&!referenceChart,exterior,quality,art);
            rainAir?.Render(quality,exterior&&processing&&!referenceChart);
        }
        void OnPostRender(){edges.Restore(lens);}
        internal readonly ColourVolume response=new();
        void OutputMode(float limit){response.Bind(film,exterior&&art==0,limit,DiffuseWhite);}
        // Only the floating mirror uses this surround. Keep the glass and
        // field of view fixed, reserving extra space outside for the shell.
        const float MirrorMargin=16f/116f;
        internal void DrawMirror(Rect bounds,RenderTexture feed,float alpha){
            if(!feed||!feed.IsCreated()||bounds.width<=0||bounds.height<=0||alpha<=0)return;
            float pad=bounds.height*MirrorMargin;
            if(!film||!processing){
                Color old=GUI.color;
                float edge=pad*.46f;
                GUI.color=new Color(.014f,.018f,.024f,alpha);
                GUI.DrawTexture(new Rect(bounds.x-edge,bounds.y-edge,bounds.width+2*edge,bounds.height+2*edge),
                    Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,Color.white,0,edge*1.5f);
                GUI.color=new Color(1,1,1,alpha);
                GUI.DrawTextureWithTexCoords(bounds,feed,new Rect(1,0,-1,1));
                GUI.color=old;
                return;
            }
            film.SetFloat("_MirrorBlend",alpha);
            film.SetVector("_GlassSize",new Vector4(bounds.width,bounds.height,pad,116f/bounds.height));
            // The material is shared with several full-screen blits. Set
            // the actual feed's filter footprint for this HUD draw.
            static float Step(float span,int pixels){
                float scale=pixels/span;
                float reduce=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,1.25f,scale));
                return reduce*Mathf.Min(.25f/span,.74f/pixels);
            }
            film.SetVector("_RearStep",new Vector4(Step(bounds.width,feed.width),Step(bounds.height,feed.height),0,0));
            Graphics.DrawTexture(new Rect(bounds.x-pad,bounds.y-pad,bounds.width+2*pad,bounds.height+2*pad),feed,film,18);
        }
        RenderTexture meter,history,next,histogram;
        ComputeShader measure;
        int measurePass;
        float elapsed;
        bool cut=true;
        public bool exterior;
        public Vector3 solar;
        public Color glare;
        public float solarStrength=1f;
        void Glare(RenderTexture src,RenderTexture test){
            float gain=0;
            if(test&&exterior&&Vector3.Dot(solar,lens.transform.forward)>.2f){
                var p=lens.WorldToViewportPoint(lens.transform.position+solar*3000f);
                if(p.x>0&&p.x<1&&p.y>0&&p.y<1){
                    // Project angular separations into the current off-axis
                    // lens, not a hard-coded screen-space halo diameter.
                    var m=lens.projectionMatrix;
                    film.SetVector("_Solar",new Vector4(p.x,p.y,2/m.m00,2/m.m11));
                    film.SetVector("_SunWhite",glare);
                    Graphics.Blit(src,test,film,6);
                    film.SetTexture("_SunTransmission",test);
                    gain=solarStrength;
                }
            }
            film.SetFloat("_SolarStrength",gain);
        }
        public float adaptation=1;
        public void Cut(bool outdoor){exterior=outdoor;cut=true;continuous=false;hulls=0;edges.cabin=false;edges.Cut();}
        void AllocateStatistics(){
            if(!SystemInfo.supportsComputeShaders||
                !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBFloat))return;
            measure=Resources.Load<ComputeShader>("FX/Measurement");
            if(!measure||!measure.HasKernel("Measure"))return;
            measurePass=measure.FindKernel("Measure");
            if(!measure.IsSupported(measurePass))return;
            histogram=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){
                enableRandomWrite=true,name="Trimmed scene statistics",filterMode=FilterMode.Point
            };
            if(!histogram.Create())VFX.Release(ref histogram);
        }
        internal bool hasDistribution=>histogram&&histogram.IsCreated();
        void Adapt(RenderTexture src){
            bool automatic=exterior&&quality>0&&adaptation>.001f;
            film.SetFloat("_Auto",automatic?adaptation:0);
            if(!automatic)return;
            if(!meter){
                meter=VFX.Target(64,64,0,"Photometer",true,true);
                AllocateStatistics();
                history=VFX.Target(2,1,0,"Previous exposure");
                next=VFX.Target(2,1,0,"Current exposure");
                history.filterMode=next.filterMode=FilterMode.Point;
                cut=true;
            }
            Graphics.Blit(src,meter,film,4);
            if(hasDistribution){
                measure.SetTexture(measurePass,"_Samples",meter);
                measure.SetTexture(measurePass,"_Average",histogram);
                measure.Dispatch(measurePass,1,1,1);
            }else meter.GenerateMips();
            film.SetTexture("_LightMeter",hasDistribution?histogram:meter);
            film.SetFloat("_MeterMip",hasDistribution?0:6);
            film.SetFloat("_MeterTime",fixedMeter||cut||!Application.isPlaying?-1:Mathf.Clamp(elapsed,0,.096f));
            Graphics.Blit(history,next,film,5);
            (history,next)=(next,history);
            film.SetTexture("_Adaptation",history);
            cut=false;
        }
        public float exposure=1.02f, aperture, focalDistance=5, motion, rain, saturation=1.015f;
        public float bloom=.079f, vignette=.264f, contrast=.096f;
        public Color tint=Color.white;
        public int quality=2,art,displayRange=Pilot.StandardRange;
        internal int preferredPeak,preferredScene;
        internal int DiffuseWhite=>HdrLevels.Track(displayRange,preferredScene);
        internal float Headroom{get;private set;}=1;
        internal bool exportPhoto,sampleOutput;
        internal Texture2D exported;
        internal RenderTexture Reading=>history;
        internal RenderTexture sample;
        internal Texture2D referenceChart;
        internal string outputEncoding;
        float DisplayLimit(){
            if(Application.isEditor||art!=0||!exterior||displayRange==1)return 1;
            if(!PanelOutput.UsesHDR)return 1;
            int white=DiffuseWhite;
            return Mathf.Clamp(HdrLevels.Peak(displayRange,preferredPeak,white)/(float)white,1,6.25f);
        }
        internal void ColourTest(Texture src,RenderTexture dst,float limit,bool analytic){
            response.Bind(film,!analytic,limit);
            Graphics.Blit(src,dst,film,8);
            OutputMode(Headroom);
        }
        void Export(RenderTexture source,RenderTexture graded=null){
            exportPhoto=false;
            var prior=RenderTexture.active;
            var still=RenderTexture.GetTemporary(source.width,source.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            RenderTexture photograph=null;
            try{
                // SDR uses exactly the stabilised screen result with no
                // interface. An HDR panel needs a separate SDR roll-off.
                if(graded&&Headroom==1)edges.Photograph(graded,still,film,true);
                else{
                    OutputMode(1);
                    diffraction.Resolve(film);
                    if(edges.Active){
                        photograph=LensBuffer(source.width,source.height);
                        Graphics.Blit(source,photograph,film,2);
                        edges.Photograph(photograph,still,film,false);
                    }else Graphics.Blit(source,still,film,2);
                }
                RenderTexture.active=still;
                VFX.Drop(exported);
                exported=new Texture2D(source.width,source.height,TextureFormat.RGB24,false);
                exported.ReadPixels(new Rect(0,0,source.width,source.height),0,0,false);
                exported.Apply(false);
            }finally{
                OutputMode(Headroom);
                RenderTexture.active=prior;
                if(photograph)RenderTexture.ReleaseTemporary(photograph);
                RenderTexture.ReleaseTemporary(still);
            }
        }
        public float travelling,inkTime;
        public float contact=1.083f;
        Camera lens;
        public bool processing=true;

        // World points share one previous projection. Moving rigid bodies
        // instead reproject through their own previous sprung-body pose.
        // Compact oriented boxes prevent camera travel smearing nearby cars.
        const int maxCars=8;
        Matrix4x4 previousVP,background;
        readonly Matrix4x4[] poses=new Matrix4x4[maxCars],bounds=new Matrix4x4[maxCars],velocities=new Matrix4x4[maxCars];
        readonly Vector4[] spheres=new Vector4[maxCars];
        readonly Vector4[] wheelHub=new Vector4[maxCars*4],shaft=new Vector4[maxCars*4],roll=new Vector4[maxCars];
        // Three conservative lists intersected by a fragment. An 8-bit
        // mask fits exactly in a float. No texture upload or per-frame GC.
        // Bins 0..31 are columns, 32..47 rows, 48..127 depth. Start at
        // 2 m per bin, stretching only when a car is visible beyond 160 m.
        readonly Vector4[] candidates=new Vector4[32];
        readonly Vector2[] shutterSpan=new Vector2[maxCars];
        float shutterFar;
        internal float ShutterScale{get;private set;}=.5f;
        internal float shutterTestLimit=Mathf.Infinity; // Matched replay control.
        void Span(int first,int count,float lo,float hi,int bit){
            int start=Mathf.Clamp(Mathf.FloorToInt(lo-.015f),0,count-1)+first;
            int end=Mathf.Clamp(Mathf.FloorToInt(hi+.015f),0,count-1)+first;
            for(int i=start;i<=end;i++)candidates[i>>2][i&3]+=bit;
        }
        float BoundShutter(Matrix4x4 vp,Vector3 centre,Vector3 extents,int bit,Matrix4x4 prior,bool measure){
            // Project all corners in exactly the same off-axis lens used
            // by vertexAt. When crossing the eye, retain the entire screen.
            float left=32,right=0,bottom=16,top=0,near=float.MaxValue,far=0,shift=0;
            for(int j=0;j<8;j++){
                var point=new Vector4(centre.x+((j&1)==0?-extents.x:extents.x),
                    centre.y+((j&2)==0?-extents.y:extents.y),centre.z+((j&4)==0?-extents.z:extents.z),1);
                Vector4 q=vp*point;
                if(measure&&q.w>.31f&&Mathf.Abs(q.x)<q.w*1.4f&&Mathf.Abs(q.y)<q.w*1.4f){
                    Vector4 then=prior*point;
                    if(then.w>.31f){
                        float dx=(q.x/q.w-then.x/then.w)*.5f;
                        float dy=(q.y/q.w-then.y/then.w)*.5f;
                        shift=Mathf.Max(shift,dx*dx+dy*dy);
                    }
                }
                near=Mathf.Min(q.w,near);far=Mathf.Max(q.w,far);
                if(q.w<=.01f){left=bottom=0;right=32;top=16;continue;}
                float x=16+16*q.x/q.w,y=8+8*q.y/q.w;
                left=Mathf.Min(x,left);right=Mathf.Max(x,right);
                bottom=Mathf.Min(y,bottom);top=Mathf.Max(y,top);
            }
            Span(0,32,left,right,bit);Span(32,16,bottom,top,bit);
            shutterSpan[hulls]=new Vector2(near,far);
            shutterFar=Mathf.Max(shutterFar,far);
            return Mathf.Sqrt(shift);
        }
        float previousClock;
        int hulls,fieldFrame;
        bool continuous;
        public void Shutter(Camera cam,RoadCar[] field,float dt,float clock,bool jump,bool blur){
            // A hard edit has no meaningful prior exposure. Entering a
            // tunnel at speed still uses temporal adaptation.
            edges.matchTrialLens?.Invoke(cam);
            elapsed=dt;
            if(jump)cut=true;
            bool temporal=EdgeResolve.Mode(edges.setting,quality,art)==EdgeResolve.Temporal;
            bool active=(blur&&quality>0||temporal)&&field!=null;
            bool ready=active&&continuous&&!jump&&dt>.00001f&&dt<.1f;
            continuous=active;motion=0;
            float interval=clock-previousClock;previousClock=clock;
            if(Mathf.Abs(interval)>.18f)ready=false;
            if(!ready)edges.Cut();
            if(!active)return;
            edges.stopped=ready&&interval==0;edges.cabin=false;
            edges.bodyShift=-1;edges.centralShift=float.MaxValue;
            float best=240;
            fieldFrame=Time.frameCount;
            var view=cam.transform;
            var eye=view.position;
            var orientation=Quaternion.Inverse(view.rotation);
            background=previousVP*view.localToWorldMatrix;
            Matrix4x4 presentVP=EdgeResolve.FacingForward(cam.projectionMatrix);
            if(ready)System.Array.Clear(candidates,0,candidates.Length);
            hulls=0;shutterFar=0;
            float limit=Mathf.Min(cam.farClipPlane+3,shutterTestLimit);
            for(int i=0;i<field.Length&&i<maxCars;i++){
                var car=field[i];
                if(car==null||!car.hull)continue;
                if(car.Cockpit)edges.cabin=true;
                // Both current and previous poses are local to their
                // own lens. A small dashboard never travels through a
                // world-space round trip at several kilometres of offset.
                var now=Matrix4x4.TRS(orientation*(car.hull.position-eye),
                    orientation*car.hull.rotation,Vector3.one);
                if(ready&&car.passage==0&&(cam.cullingMask&(1<<car.root.layer))!=0){
                    var m=car.model;
                    var box=car.MotionBounds;
                    var centre=box.center;
                    Vector3 c=now.MultiplyPoint3x4(centre);
                    var half=box.extents;
                    float sqr=half.sqrMagnitude;
                    float y=Mathf.Max(c.z,0)/cam.projectionMatrix.m11;
                    if(c.z> -3&&c.z<limit&&Mathf.Abs(c.x)<y*cam.aspect+5&&Mathf.Abs(c.y)<y+4){
                        var fromCamera=now.inverse;
                        float distance=c.sqrMagnitude;
                        bool central=temporal&&distance<240&&c.z>1.8f&&
                            Mathf.Abs(c.x)<.56f*y*cam.aspect&&Mathf.Abs(c.y)<.74f*y;
                        float drift=BoundShutter(presentVP*now,centre,half,1<<hulls,
                            poses[i],central||temporal&&distance<best);
                        if(central)edges.centralShift=Mathf.Min(edges.centralShift,drift*cam.pixelWidth);
                        if(temporal&&distance<best){
                            best=distance;
                            edges.bodyShift=drift*cam.pixelWidth;
                        }
                        spheres[hulls]=new Vector4(c.x,c.y,c.z,sqr);
                        bounds[hulls]=Matrix4x4.Scale(new Vector3(1/half.x,1/half.y,1/half.z))*Matrix4x4.Translate(-centre)*fromCamera;
                        velocities[hulls]=poses[i]*fromCamera;
                        roll[hulls]=car.pose.wheelRate*interval;
                        for(int j=0;j<4;j++){
                            int id=hulls*4+j;
                            var hub=car.hubs[j];
                            Vector3 spindle=orientation*(hub.position-eye);
                            Vector3 axis=view.InverseTransformDirection(hub.right);
                            float r=j<2?m.radiusF:m.radiusR,w=j<2?car.fit.widthF:car.fit.widthR;
                            wheelHub[id]=new Vector4(spindle.x,spindle.y,spindle.z,(r+.015f)*(r+.015f));
                            shaft[id]=new Vector4(axis.x,axis.y,axis.z,w*.5f+.021f);
                        }
                        hulls++;
                    }
                }
                poses[i]=presentVP*now;
            }
            // A telephoto subject may still span hundreds of pixels at
            // several hundred metres. The lists are only a broad phase,
            // so a change in bin scale never changes the final OBB test.
            ShutterScale=Mathf.Min(.5f,79.96f/Mathf.Max(1,shutterFar));
            for(int i=0;i<hulls;i++){
                var span=shutterSpan[i]*ShutterScale;
                Span(48,80,span.x,span.y,1<<i);
            }
            previousVP=cam.projectionMatrix*cam.worldToCameraMatrix;
            // A short physical shutter, capped during slow motion and cuts.
            if(ready&&blur&&quality>0)motion=Mathf.Min(.83f,.00625f/dt);
        }
        void Velocity(){
            film.SetVector("_SpeedRay",new Vector4(motion,.0174f,edges.TemporalFrame?1:0,ShutterScale));
            if(motion<=0&&!edges.TemporalFrame)return;
            film.SetMatrix("_StaticVP",edges.TemporalFrame?edges.WorldToLast:background);
            int count=fieldFrame==Time.frameCount?hulls:0;
            film.SetInt("_BodyCount",count);
            if(count==0)return;
            film.SetMatrixArray("_BodyVP",velocities);
            film.SetMatrixArray("_Box",bounds);
            film.SetVectorArray("_Hull",spheres);
            film.SetVectorArray("_ShutterBins",candidates);
            film.SetVectorArray("_AxleHub",wheelHub);
            film.SetVectorArray("_AxleDir",shaft);
            film.SetVectorArray("_Rotation",roll);
        }

        internal RenderTextureFormat encoding;
        internal bool defocusTest,fixedMeter;
        internal float maxDisc {get;private set;}
        RenderTexture negative,defocused;

        static RenderTexture LensBuffer(int w,int h){
            var image=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            image.filterMode=FilterMode.Bilinear;image.wrapMode=TextureWrapMode.Clamp;
            return image;
        }
        RenderTexture Focus(RenderTexture source,Matrix4x4 projection){
            maxDisc=0;
            film.SetVector("_SignedRadii",Vector4.zero);
            if(!exterior||art>0||aperture<=.001f||defocusTest||quality<2)return source;
            // Thin lens, dimensions in metres. A 36 mm gate varies in
            // height with the aspect ratio. Measure the actual projection
            // after the replay director has framed the moving field.
            float height=.036f*source.height/source.width;
            float focal=.5f*height*Mathf.Abs(projection.m11);
            float focus=Mathf.Max(focal+.18f,focalDistance);
            float night=Shader.GetGlobalVector("_RainState").z;
            float fStop=Mathf.Lerp(3.24f,1.87f,night)/Mathf.Max(.071f,aperture);
            fStop=Mathf.Max(fStop,Mathf.Lerp(1.12f,3.65f,Mathf.InverseLerp(.062f,.461f,focal)));
            float rad=source.height*focal*focal/(2*height*fStop*(focus-focal));
            float cap=Mathf.Clamp(source.height*.0087f,4.2f,16.8f);
            // Never spend more than the available sampling density,
            // including when a trackside camera pans through a close pass.
            maxDisc=Mathf.Min(cap,rad);
            film.SetVector("_SignedRadii",new Vector4(Mathf.Max(.0001f,rad),cap,0,0));
            int w=(source.width+1)/2,h=(source.height+1)/2;
            negative=LensBuffer(source.width,source.height);
            Graphics.Blit(source,negative,film,10);
            var half=LensBuffer(w,h);
            try{
                Graphics.Blit(negative,half,film,11);
                defocused=LensBuffer(w,h);
                Graphics.Blit(half,defocused,film,12);
                film.SetTexture("_LensDisc",defocused);
            }finally{RenderTexture.ReleaseTemporary(half);}
            return negative;
        }
        void EndFocus(){
            if(negative)RenderTexture.ReleaseTemporary(negative);
            if(defocused)RenderTexture.ReleaseTemporary(defocused);
            negative=defocused=null;
        }
        RenderTextureFormat depthFormat;
        RenderTexture BuildOcclusion(RenderTexture src,Matrix4x4 proj,bool active){
            film.SetVector("_ClipTransform",new Vector4(1/proj.m00,1/proj.m11,proj.m02,proj.m12));
            RenderTexture contactMap=null;
            film.SetFloat("_OcclusionStrength",active&&quality>=2?contact:0);
            if(active&&quality>=2&&contact>0){
                int w=Mathf.Max(32,src.width/2),h=Mathf.Max(32,src.height/2);
                contactMap=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.RGHalf);
                contactMap.filterMode=FilterMode.Bilinear;
                if(depthFormat==0)
                    depthFormat=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R16)?
                        RenderTextureFormat.R16:RenderTextureFormat.RFloat;
                var geometry=RenderTexture.GetTemporary(w,h,0,depthFormat,RenderTextureReadWrite.Linear);
                geometry.filterMode=FilterMode.Point;
                Graphics.Blit(src,geometry,film,7);
                film.SetTexture("_OccluderDepth",geometry);
                Graphics.Blit(src,contactMap,film,3);
                RenderTexture.ReleaseTemporary(geometry);
                film.SetTexture("_Occlusion",contactMap);
            }
            return contactMap;
        }
        internal bool PrepareSurface(RenderTexture src,RenderTexture dst){
            if(!exterior||!processing||referenceChart||quality<2||contact<=0||lateContactTest)return false;
            if(!film)film=VFX.Paint("Film");
            if(!lens)lens=GetComponent<Camera>();
            var proj=edges.TemporalFrame?edges.Original:lens.projectionMatrix;
            var map=BuildOcclusion(src,proj,true);
            try{
                // This pass writes only surface visibility. The regular
                // camera and the defocus path must both skip the late copy.
                Graphics.Blit(src,dst,film,17);
                surfacePrepared=true;
            }finally{if(map)RenderTexture.ReleaseTemporary(map);}
            return true;
        }

        void OnRenderImage(RenderTexture src,RenderTexture dst)
        {
            encoding=src.format;
            if(referenceChart){
                outputEncoding=dst?dst.graphicsFormat.ToString():"swapchain";
                Graphics.Blit(referenceChart,dst);return;
            }
            if(!processing){Graphics.Blit(src,dst);return;}
            if(!film)film=VFX.Paint("Film");
            if(!lens)lens=GetComponent<Camera>();
            var proj=edges.TemporalFrame?edges.Original:lens.projectionMatrix;
            sunlight.Render(lens,film,proj,quality,exterior&&art==0);
            var contactMap=BuildOcclusion(src,proj,!surfacePrepared);
            film.SetFloat("_Outdoor",exterior?1:0);
            Adapt(src);
            RenderTexture disk=null;
            if(exterior&&quality>0&&solarStrength>.001f)
                disk=RenderTexture.GetTemporary(1,1,0,RenderTextureFormat.ARGBHalf);
            Glare(src,disk);
            film.SetFloat("_Exposure",exposure);
            film.SetFloat("_BloomPower",bloom);
            film.SetFloat("_RainView",rain);
            film.SetFloat("_GuideVisible",edges.guide?1:0);
            Velocity();
            film.SetVector("_Finish",new Vector4(tint.r,tint.g,tint.b,vignette));
            film.SetVector("_FilmControls",new Vector4(saturation,contrast,.0032f,focalDistance));
            film.SetFloat("_Defocus",defocusTest?0:aperture);
            src=Focus(src,proj);
            diffraction.Gather(src,film,quality,exterior&&art==0);
            if(art>0){
                film.EnableKeyword("SG_PRINT");
                float velocity=exterior?Mathf.SmoothStep(0,1,Mathf.InverseLerp(23f,64f,travelling)):0;
                film.SetVector("_InkView",new Vector4(art==2?1:0,velocity,inkTime,
                    Mathf.Max(.065f,Mathf.Tan(lens.fieldOfView*Mathf.PI/360f)*2.04f)));
            }else film.DisableKeyword("SG_PRINT");
            Headroom=DisplayLimit();
            OutputMode(Headroom);
            if(exportPhoto&&!edges.Active)Export(src);
            diffraction.Resolve(film);
            if(sampleOutput){
                if(!sample||sample.width!=src.width||sample.height!=src.height){
                    VFX.Release(ref sample);
                    sample=VFX.Target(src.width,src.height,0,"Pre-display measurement");
                }
                Graphics.Blit(src,sample,film,2);
            }else if(sample)VFX.Release(ref sample);
            if(edges.Active){
                var graded=sampleOutput?sample:LensBuffer(src.width,src.height);
                try{
                    if(!sampleOutput)Graphics.Blit(src,graded,film,2);
                    edges.Output(graded,dst,film,Headroom);
                    if(exportPhoto)Export(src,graded);
                }finally{
                    if(!sampleOutput)RenderTexture.ReleaseTemporary(graded);
                }
            }else Graphics.Blit(src,dst,film,2);
            if(disk)RenderTexture.ReleaseTemporary(disk);
            EndFocus();
            diffraction.End();
            if(contactMap)RenderTexture.ReleaseTemporary(contactMap);
        }
        void OnDisable(){sunlight.Release();edges.Release(lens);EndFocus();diffraction.Release();response.Release();VFX.Release(ref histogram);VFX.Release(ref sample);VFX.Drop(exported);exported=null;VFX.Release(ref meter);VFX.Release(ref history);VFX.Release(ref next);VFX.Drop(film);}
    }
}
