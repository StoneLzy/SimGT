using System;
using UnityEngine;
using UnityEngine.Rendering;
using GraphicsFormat=UnityEngine.Experimental.Rendering.GraphicsFormat;
using GraphicsFormatUsage=UnityEngine.Experimental.Rendering.GraphicsFormatUsage;

namespace SimGT
{
    public sealed partial class LightingRig:IDisposable
    {
        readonly GameObject holder;
        readonly Light key;
        readonly CommandBuffer vergeShadows=new CommandBuffer{name="Bind venue shadows"};
        readonly Camera probe,mirror,rear;
        internal PassingCars passing;
        readonly Material skyMat;
        readonly Photometry environment;
        internal readonly Atmosphere skyField;
        bool foothills;
        public Weather climate{get;private set;}
        Vector4 skyBearing;
        public float roadFilm{get;private set;}
        public float metering{get;private set;}
        readonly RayScene rays;
        readonly FlakeLight flakeLight=new FlakeLight();
        readonly VehicleLights lamps=new VehicleLights();
        readonly NightRig darkness=new NightRig();
        internal readonly TyreContact contact=new TyreContact();
        internal readonly SunCache horizon=new SunCache();
        internal readonly CircuitBounce bounce=new CircuitBounce();
        internal readonly RoadBounce roadLight=new RoadBounce();
        RoadCar subject;
        public RoadCar[] field;
        public bool tracing=true;
        // Internal override for a matched, same-time render cost comparison.
        internal int glassTest;
        internal bool lightTest;
        // 1 uses the visibility grid, 2 rejects back faces, 3 also
        // rejects a pair of exactly black photometric samples.
        internal int lampGrid=3;
        internal int probeTest;
        internal RoadCar rayLeadTest;
        internal string passTest;
        internal bool baseShadowRange,rangeOnlyCheck;
        static readonly Vector3 DrivingSplits=new Vector3(.076f,.212f,.493f);
        bool focusCascades;
        // Shadow cascades are linear metres, independent of the apparent
        // size of a car. In a narrow replay shot keep the focal group on
        // the live side of the 72% transition to the static terrain atlas.
        // Use a plateau rather than continuously scaling an orthographic
        // shadow frustum through the same corner as a car approaches.
        float ShadowReach(Vector3 anchor,bool editorial){
            float reach=SunCoverage(anchor,editorial,out float longShot);
            if(passTest=="Shadow")reach=0;
            bool focusMap=quality>0&&reach>0&&longShot>0&&!rangeOnlyCheck;
            if(focusMap){
                // A long throw alone spreads the same shadow texels over
                // hundreds of metres. Reserve one cascade around the real
                // focal plane and shoulder room for a wheel-to-wheel battle.
                float z=Mathf.Clamp(Vector3.Dot(anchor-camera.transform.position,camera.transform.forward),12,reach*.83f);
                float radius=Mathf.Clamp(14f+z*Mathf.Tan(.5f*Mathf.Deg2Rad*camera.fieldOfView),16,41);
                float near=Mathf.Max(6,z-radius);
                float end=Mathf.Min(reach*.89f,z+radius);
                near=Mathf.Min(near,end-3);
                Vector3 tight=new Vector3(near*.38f,near,end)/reach;
                if(!focusCascades&&quality==1)QualitySettings.shadowCascades=4;
                QualitySettings.shadowCascade4Split=Vector3.Lerp(DrivingSplits,tight,longShot);
            }else if(focusCascades){
                QualitySettings.shadowCascade4Split=DrivingSplits;
                if(quality<=1)QualitySettings.shadowCascades=2;
            }
            focusCascades=focusMap;
            return reach;
        }
        float SunCoverage(Vector3 anchor,bool editorial,out float longShot){
            longShot=0;
            if(studio)return 32;
            float normal=quality==3?208:quality==2?148:quality==1?98:62;
            if(!editorial||baseShadowRange||key.shadows==LightShadows.None)return normal;
            float span=Vector3.Distance(anchor,camera.transform.position);
            float longLens=Mathf.SmoothStep(0,1,Mathf.InverseLerp(39,14,camera.fieldOfView));
            float follow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.39f,.69f,span/normal));
            longShot=longLens*Mathf.SmoothStep(0,1,Mathf.InverseLerp(33,65,span));
            return Mathf.Lerp(normal,quality>=2?448:394,longLens*follow);
        }
        internal bool planar=true,mirrorDetail=true,intermediate=true;
        public bool HardwareRays=>rays.Hardware;
        internal int ReceiverCount=>rays.ReceiverCount;
        internal int TraceLines=>rays.TraceLines;
        public void FocusCar(RoadCar car){
            if(subject!=car)refreshRear=true;
            subject=car;
            rays.Focus(rayLeadTest??car,field,tracing?quality:0);
        }
        RenderTexture cube,surface,feed,port,starboard;
        readonly int[] sideFrame={-1,-1};
        public readonly Camera camera;
        public readonly FilmLook film;
        public int quality{get;private set;}
        public int rainMist=2;
        public Sky weather{get;private set;}
        public bool studio{get;private set;}
        public bool gallery{get;private set;}
        internal bool ViewingLights{get;private set;}
        bool refreshRoom;
        Color roomKey,roomDome,roomFloor;
        // Switch actual light sources. Recapture the environment and the
        // paint-light convolution only once, when a bank of lights changes.
        internal void RoomLights(bool dark){
            if(!studio||ViewingLights==dark)return;
            ViewingLights=dark;refreshRoom=true;
            Shader.SetGlobalFloat("_StudioDark",dark?1:0);
            Shader.SetGlobalVector("_SunEnergy",dark?new Color(.084f,.095f,.117f):roomKey);
            Shader.SetGlobalVector("_SkyEnergy",dark?new Color(.089f,.105f,.137f):roomDome);
            Shader.SetGlobalVector("_BounceEnergy",dark?new Color(.027f,.029f,.035f):roomFloor);
            Shader.SetGlobalVector("_RainState",dark?new Vector4(0,0,1,0):Vector4.zero);
            film.bloom=dark?.098f:gallery?.046f:.081f;
            film.Cut(false);
        }
        public bool Temperate{get;private set;}
        public bool seeBehind;
        public RenderTexture RearView=>feed;
        public Vector3 focus;
        bool dirty=true;
        int face,frame;
        Vector3 origin;
        readonly Vector4[] captures=new Vector4[6];
        static readonly int faceOrigins=Shader.PropertyToID("_FaceCentres");
        static readonly int rearImage=Shader.PropertyToID("_RearImage"),
            leftImage=Shader.PropertyToID("_LeftImage"),rightImage=Shader.PropertyToID("_RightImage"),
            floorImage=Shader.PropertyToID("_FloorMirror"),paintImage=Shader.PropertyToID("_Environment");
        float captureClock=-1;
        bool complete;
        int captureSize;
        Quaternion rearRotation;
        Vector3 rearPos;
        // Global shader bindings alone do not keep textures alive when a venue unloads.
        static Texture2D numberStrip;
        internal static Texture2D Numbers=>numberStrip?numberStrip:numberStrip=VFX.Surface("Numbers");
        public LightingRig(Transform parent,int setting)
        {
            holder=VFX.Group("Photography",parent);
            environment=new Photometry();skyField=new Atmosphere();rays=new RayScene();
            key=VFX.Group("Sun",holder.transform).AddComponent<Light>();
            key.type=LightType.Directional;key.shadowStrength=.91f;
            key.color=Color.white;key.intensity=1;
            key.shadowBias=.052f;key.shadowNormalBias=.235f;key.shadowNearPlane=.134f;
            key.renderMode=LightRenderMode.ForcePixel;
            RenderSettings.sun=key;
            vergeShadows.SetGlobalTexture("_VergeMask",BuiltinRenderTextureType.CurrentActive);
            key.AddCommandBuffer(LightEvent.AfterScreenspaceMask,vergeShadows);
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.312f,.371f,.466f);
            skyMat=VFX.Paint("Sky");
            Shader.SetGlobalTexture("_Numbers",Numbers);
            RenderSettings.skybox=skyMat;
            camera=Lens("Track camera");camera.gameObject.tag="MainCamera";
            var surface=camera.gameObject.AddComponent<SurfaceOcclusion>();surface.enabled=false;
            film=camera.gameObject.AddComponent<FilmLook>();camera.enabled=true;
            surface.owner=film;film.surface=surface;
            film.rainAir=new RainVolume(camera,lamps);
            camera.cullingMask=VFX.AllMask;
            probe=Lens("Paint reflections");
            probe.cullingMask=VFX.SceneryMask;
            // A distant detail can be smaller than a texel in a paint probe.
            // Cull by distance from its common eye so the six faces agree.
            var reaches=new float[32];
            reaches[VFX.Fine]=96;reaches[VFX.Bark]=92;reaches[VFX.Compact]=152;
            probe.layerCullSpherical=true;probe.layerCullDistances=reaches;
            probe.nearClipPlane=.071f;
            mirror=Lens("Planar reflections");
            rear=Lens("Interior mirror");
            rear.cullingMask=VFX.SceneryMask|(1<<VFX.Cars);
            rear.fieldOfView=30;rear.farClipPlane=260;
            SetQuality(setting);
        }
        Camera Lens(string name)
        {
            var c=VFX.Group(name,holder.transform).AddComponent<Camera>();
            c.enabled=false;c.clearFlags=CameraClearFlags.Skybox;
            c.allowDynamicResolution=false;c.allowHDR=true;c.allowMSAA=false;
            c.nearClipPlane=.083f;c.farClipPlane=3200;
            c.renderingPath=RenderingPath.Forward;
            c.useOcclusionCulling=false;
            return c;
        }
        public void SetQuality(int option)
        {
            quality=film.quality=Mathf.Clamp(option,0,3);
            darkness.Quality(quality);
            Shader.SetGlobalFloat("_LensGrade",quality);
            QualitySettings.pixelLightCount=1;
            QualitySettings.shadows=quality==0?ShadowQuality.HardOnly:ShadowQuality.All;
            QualitySettings.shadowCascades=quality<=1?2:4;
            QualitySettings.shadowCascade2Split=.26f;
            QualitySettings.shadowCascade4Split=DrivingSplits;focusCascades=false;
            QualitySettings.shadowResolution=quality==0?ShadowResolution.Medium:quality==1?ShadowResolution.High:ShadowResolution.VeryHigh;
            QualitySettings.shadowProjection=ShadowProjection.StableFit;
            QualitySettings.anisotropicFiltering=AnisotropicFiltering.ForceEnable;
            QualitySettings.antiAliasing=quality==0?0:quality==1?2:4;
            QualitySettings.softParticles=false;
            QualitySettings.lodBias=quality<=1?.77f:1.5f;
            key.shadows=quality==0?LightShadows.Hard:LightShadows.Soft;
            key.shadowCustomResolution=quality==0?1024:quality==1?2048:4096;
            camera.allowMSAA=quality>0;
            dirty=true;
        }
        internal SkyVariation outlook;
        public void Conditions(int venue,Sky sky,DayPart part=DayPart.Noon,int skySerial=0)
        {
            bool tuner=venue==Scenery.TunerBay;
            studio=venue<0;gallery=venue==-2;Temperate=Tracks.Temperate(venue);weather=sky;
            ViewingLights=refreshRoom=false;
            Shader.SetGlobalFloat("_StudioDark",0);
            foothills=venue==3;
            darkness.Prepare(holder.transform,venue,sky,part);
            darkness.Quality(quality);
            roadLight.Reset();
            bounce.Prepare(venue);
            bool dusk=!studio&&(sky==Sky.Sunset||part==DayPart.Dusk),wet=!studio&&Weather.StartWet(sky);
            var bearing=skyBearing=environment.Light(venue,sky,part);
            outlook=new SkyVariation(venue,skySerial);
            horizon.Prepare(venue,sky,part,outlook);
            Vector3 light=tuner?new Vector3(.587f,.867f,.272f):gallery?DealerPhotography.Direction:studio?new Vector3(.281f,1,.363f):(Vector3)bearing;
            light.Normalize();
            key.transform.rotation=Quaternion.LookRotation(-light);
            Color sun=studio?new Color(.319f,.341f,.381f):wet?new Color(.168f,.188f,.234f):
                dusk?new Color(3.621f,1.759f,.653f):new Color(2.243f,2.089f,1.858f);
            Color skyFill=studio?new Color(.331f,.389f,.476f):wet?new Color(.619f,.698f,.841f):
                dusk?new Color(.458f,.494f,.719f):new Color(.613f,.733f,.878f);
            Color ground=studio?new Color(.079f,.091f,.113f):wet?new Color(.163f,.165f,.174f):
                dusk?new Color(.19f,.149f,.127f):new Color(.298f,.284f,.247f);
            Color fog=studio?new Color(.221f,.232f,.25f,0):wet?new Color(.497f,.536f,.614f,.00414f):
                dusk?new Color(.859f,.509f,.304f,.0011f):new Color(.598f,.749f,1.008f,.0007f);
            if(gallery){
                sun=DealerPhotography.Key;
                skyFill=DealerPhotography.Sky;
                ground=DealerPhotography.Bounce;
            }
            if(tuner){
                // Warmer cross-key separates body contours from dark steel.
                // Retain neutral overheads for comparing paint and wraps.
                sun=new Color(.507f,.464f,.407f);
                skyFill=new Color(.422f,.455f,.505f);
                ground=new Color(.124f,.132f,.142f);
            }
            if(studio){roomKey=sun;roomDome=skyFill;roomFloor=ground;}
            Shader.SetGlobalVector("_SunDir",light);
            Shader.SetGlobalVector("_SunEnergy",sun);
            Shader.SetGlobalVector("_SkyEnergy",skyFill);
            Shader.SetGlobalVector("_BounceEnergy",ground);
            Shader.SetGlobalVector("_Mist",fog);
            Shader.SetGlobalFloat("_InStudio",gallery?2:studio?1:0);
            Shader.SetGlobalVector("_Climate",new Vector4(wet?1:0,dusk?1:0,Temperate?0:1,bearing.w));
            Shader.SetGlobalFloat("_LensGrade",quality);
            film.exposure=studio?1.034f:wet?1.16f:dusk?1.02f:.807f;
            film.tint=wet?new Color(1.042f,1f,.95f):dusk?new Color(1.008f,1f,.977f):new Color(1.018f,1,.977f);
            film.bloom=tuner?.055f:gallery?.046f:studio?.081f:dusk?.131f:.066f;
            film.vignette=tuner?.289f:gallery?.223f:studio?.429f:0;
            film.saturation=studio?1.034f:wet?.941f:1.029f;
            film.contrast=studio?.048f:.064f;
            film.edges.wetCoverage=0;
            film.rain=0;film.motion=0;film.aperture=0;
            key.shadows=quality==0?LightShadows.Hard:LightShadows.Soft;
            key.shadowStrength=wet?.47f:dusk?.938f:.988f;
            camera.farClipPlane=studio?57:4110;
            probe.farClipPlane=studio?48:592;
            frame=0;dirty=true;seeBehind=false;
            skyField.Location(venue,part);skyField.Reset();film.Cut(!studio);
            Shader.SetGlobalVector("_IncomingFill",Vector3.one);
            Shader.SetGlobalVector("_RainState",Vector4.zero);
            Shader.SetGlobalFloat("_RainAir",0);
            Shader.SetGlobalVector("_Celestial",new Vector4(1,0,0,0));
            if(!studio)AdvanceSky(Weather.At(sky,0,Temperate,part),Weather.Film(sky,0));
            else{
                metering=1;
                Shader.SetGlobalFloat("_RaceClock",0);
                Shader.SetGlobalVector("_SkyState",Vector4.zero);
            }
        }
        Vector3 indirectSun,indirectDirect,indirectDome;
        public float shelter;
        public void AdvanceSky(Weather w,float surfaceWater,float roof=0){
            shelter=roof;
            Shader.SetGlobalFloat("_LensShelter",roof);
            // Clear highland mornings. The stochastic cloud layer still
            // advances with the wind. Storms close in at lower elevation.
            if(foothills){
                float open=(1-w.overcast)*(weather==Sky.Cloudy?.14f:1);
                w.cloud=Mathf.Max(.12f,w.cloud-open*Mathf.Lerp(.249f,.105f,w.evening)*(1-w.night));
                w.haze=Mathf.Max(.062f,w.haze-.232f*open);
                w.ceiling+=1106*open;
            }
            outlook.Apply(weather,ref w);
            climate=w;roadFilm=surfaceWater;
            // Rain on the body precedes standing water. The reflective
            // film persists for a while after a shower has moved on.
            film.edges.wetCoverage=Mathf.Max(w.shower,surfaceWater);
            Shader.SetGlobalVector("_RainWind",new Vector4(w.rainMove.x,w.rainMove.z,w.rainDrift.x,w.rainDrift.z));
            darkness.Dim(w);
            if(Weather.MixedSky(weather))environment.Front(w.overcast);
            if(Weather.MixedSky(weather)||weather==Sky.Rain||weather==Sky.Storm)environment.Overcast(w);
            Shader.SetGlobalFloat("_CloudCover",w.overcast);
            Shader.SetGlobalVector("_RainState",new Vector4(w.heavy,w.flood,w.night,weather==Sky.Dynamic?1:0));
            Shader.SetGlobalVector("_Celestial",new Vector4(Mathf.Cos(w.azimuth),Mathf.Sin(w.azimuth),w.blueHour,
                weather==Sky.Storm?1.57f:weather==Sky.Dynamic?1.18f:1));
            skyField.Sun(w,skyBearing,out var direction,out var direct,out var fill);
            key.transform.rotation=Quaternion.LookRotation(-direction);
            film.solar=direction;
            film.glare=new Color(1,Mathf.Sqrt(direct.y/direct.x),Mathf.Sqrt(direct.z/direct.x),1);
            film.solarStrength=(1-w.night)*(1-w.overcast)*Mathf.Lerp(.73f,.952f,w.evening);
            // At complete overcast the solar disc no longer casts a
            // distinct penumbra. Diffuse sky visibility, car grounding and
            // the depth-aware contact pass still operate in the downpour.
            float directFraction=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.976f,w.overcast));
            var shadowMode=directFraction<=.0001f?LightShadows.None:quality==0?LightShadows.Hard:LightShadows.Soft;
            Shader.SetGlobalFloat("_VergeShadows",shadowMode==LightShadows.None?0:1);
            if(key.shadows!=shadowMode)key.shadows=shadowMode;
            key.shadowStrength=Mathf.Lerp(.977f,.46f,w.overcast)*directFraction*(1-.41f*w.night);
            horizon.Update(w,skyBearing,quality,passTest=="Horizon"||passTest=="Shadow"?0:key.shadowStrength);
            Shader.SetGlobalVector("_SunDir",direction);
            Shader.SetGlobalVector("_SunEnergy",direct);
            Shader.SetGlobalVector("_SkyEnergy",fill);
            indirectSun=direction;indirectDirect=direct;indirectDome=fill;
            int bank=Weather.Texture(weather,w.period);
            Vector3 reference=bank==2?new Vector3(.492f,.568f,.764f):
                bank==1?new Vector3(.433f,.398f,.387f):new Vector3(.561f,.656f,.96f);
            if(Weather.MixedSky(weather))reference=Vector3.Lerp(reference,new Vector3(.492f,.568f,.764f),w.overcast);
            Shader.SetGlobalVector("_IncomingFill",new Vector3(fill.x/reference.x,fill.y/reference.y,fill.z/reference.z));
            Shader.SetGlobalVector("_Climate",new Vector4(surfaceWater,w.evening,Temperate?0:1,skyBearing.w-w.azimuth*.15915494f));
            // A rain veil is illuminated by the same dome as the road. Dry
            // highland mist and rain do not accumulate as separate passes.
            float rainAir=Mathf.SmoothStep(0,1,Mathf.Max(w.shower,Mathf.InverseLerp(.41f,.965f,w.overcast)));
            float fine=(1-w.night)*(1-w.evening)*Mathf.Clamp01((.527f-w.cloud)*3.18f);
            Vector3 veil=Vector3.Lerp(new Vector3(.723f,.882f,1.116f),new Vector3(1.05f,.622f,.337f),w.evening);
            veil=Vector3.Scale(veil,Vector3.Lerp(Vector3.one,new Vector3(.883f,.991f,1.168f),w.blueHour*(1-w.overcast)));
            veil=Vector3.Lerp(veil,new Vector3(.0031f,.0042f,.00721f)+new Vector3(.0045f,.0037f,.00355f)*Shader.GetGlobalFloat("_SkyTown"),w.night);
            var scattered=Vector3.Scale(fill,new Vector3(.683f,.664f,.619f))*(1-.127f*w.heavy)*(1-.539f*w.night);
            // The long wet path also receives some light from the city.
            // It vanishes in a rural sky, and never changes asphalt albedo.
            float city=Shader.GetGlobalFloat("_SkyTown")*w.night;
            var returnLight=Shader.GetGlobalVector("_CloudReturn");
            scattered+=new Vector3(.00337f*returnLight.x,.00309f*returnLight.y,
                .00327f*returnLight.z)*city;
            veil=Vector3.Lerp(veil,scattered,rainAir);
            float density=.000294f+.000381f*w.haze+.00013f*w.evening+.00025f*w.night;
            density+=.00062f*w.shower+.00109f*w.heavy;
            density*=1-.131f*fine;
            // Visibility changes extinction only. Keep the same in-scatter
            // colour and a single optical path, including across the horizon.
            // Calibrated to the old ordinary and heavy rain transmission.
            float strength=rainMist switch {0=>0,1=>.48f,2=>1,_=>1.53f};
            density+=strength*(.00212f*w.shower+.00211f*w.heavy+.0001f*w.shower*w.night);
            // Condensed moisture changes the path length, not an extra
            // full-screen layer. Honour the selected rain visibility preset.
            density*=1+w.airMass*Mathf.Lerp(.259f,.166f,rainAir);
            Shader.SetGlobalVector("_Mist",new Vector4(veil.x,veil.y,veil.z,density));
            Shader.SetGlobalFloat("_RainAir",rainAir);
            // Calibrate the incident light before local adaptation. The
            // target is deliberately low at night. Do not bring a gap
            // between illuminated stands up to the tail light level.
            metering=Mathf.Lerp(Mathf.Lerp(.692f+.086f*fine,1.074f,w.evening),.963f,w.overcast);
            float darkExposure=1.748f+.291f*w.shower+.121f*w.heavy;
            metering=Mathf.Lerp(metering*(1+.132f*w.heavy),darkExposure,w.night);
            film.exposure=metering;
            film.tint=Color.white;
            film.saturation=Mathf.Lerp(.985f+.014f*fine,.943f,w.shower)-.014f*w.heavy-.028f*w.night;
            film.bloom=Mathf.Lerp(.069f,.107f,w.evening)+.038f*w.heavy+.059f*w.night;
        }
        // Meter each new composition with the same sky, road bounce and
        // local shelter as a stationary trackside camera. Never carry an
        // exposure or temporal history from a different photoday.
        public void TracksideExposure(Road road,Weather sky,Precipitation drops){
            Vector3 eye=camera.transform.position;
            int sample=0;
            float best=float.MaxValue;
            for(int j=0;j<road.length;j++){
                float dist=(road.nodes[j].Point3()-eye).sqrMagnitude;
                if(dist<best){best=dist;sample=j;}
            }
            var surface=road.nodes[sample].Point3();
            roadLight.Locate(road,new Motion(new CarPose{center=surface},sample));
            float shelter=best<49?road.Roof(sample,false):0;
            AdvanceSky(sky,sky.water,shelter);
            film.Cut(true);film.exposure=metering;film.inkTime=sky.clock;
            film.Shutter(camera,null,0,sky.clock,true,false);
            drops.Trackside(climate);
            Capture(eye,Vector3.up,true,true);
        }
        internal Rect cabinPane;
        bool refreshRear,rearOwn;
        public void Behind(Vector3 p,Quaternion q,Rect pane=default,bool includeOwn=false){
            refreshRear|=!seeBehind||rearOwn!=includeOwn;
            rearOwn=includeOwn;
            rearPos=p;rearRotation=q;seeBehind=true;
            cabinPane=pane;
        }
        public void Capture(Vector3 anchor,Vector3 normal,bool all=false,bool closeShot=false,bool chase=false)
        {
            if(refreshRoom){all=true;refreshRoom=false;}
            if(FramePacer.measuring)ViewTrace.current.camera=Time.realtimeSinceStartupAsDouble;
            focus=anchor;
            // All secondary cameras render in physical metres. Apply the
            // long-lens grade to the final image once, after every capture.
            Shader.SetGlobalVector("_LensPath",Vector4.zero);
            subject?.GlassView(false);
            if(studio)subject?.SelectMesh(true,Vector3.zero,0);
            else if(field!=null){
                float size=Mathf.Min(1540,camera.pixelHeight)*.5f/Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
                size*=quality>=3?1:quality>=2?.814f:.631f;
                Vector3 view=camera.transform.position;
                if(passTest=="Pack")size=0;
                foreach(var car in field)if(car!=null&&car.root)car.SelectMesh(car==subject,view,size,intermediate,closeShot,chase);
            }
            if(!studio){
                skyField.simpleClouds=passTest=="CloudShade";
                skyField.Draw(anchor,climate,quality);
                // The projected cloud texture must be from this timestamp,
                // including the first frame after scrubbing a replay.
                bool useField=bounce.Active&&quality>0&&passTest!="Bounce";
                if(useField)bounce.Relight(indirectSun,indirectDirect,indirectDome,climate,darkness.Power,roadFilm);
                Shader.SetGlobalFloat("_TransferActive",useField?1:0);
            }
            if(FramePacer.measuring)ViewTrace.current.sky=Time.realtimeSinceStartupAsDouble;
            float magnification=studio?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(46f,13f,camera.fieldOfView));
            bool telephoto=closeShot&&magnification>0;
            Vector3 gridOrigin=telephoto?anchor:camera.transform.position;
            if(studio)film.ContactBeforeAir(false);
            contact.Upload(field,studio,passTest);
            darkness.Shadows(field,gridOrigin,studio||passTest=="Cast"?0:quality);
            if(passTest=="Masts")Shader.SetGlobalFloat("_VenuePower",0);
            if(ViewingLights)lamps.Upload(subject,null,gridOrigin,weather,false,quality,0,1);
            else lamps.Upload(subject,field,gridOrigin,weather,studio||lightTest,lightTest?0:quality,lampGrid,
                climate.night,telephoto,climate.shower,climate.evening);
            roadLight.Relight(lamps,quality,climate,roadFilm,studio||passTest=="Ground"||passTest=="Bounce"||lightTest);
            camera.depthTextureMode=film.art>0||quality>=2||roadFilm>.032f||film.aperture>.003f||!studio&&quality>0?DepthTextureMode.Depth:DepthTextureMode.None;
            float range=ShadowReach(anchor,closeShot);
            Shader.SetGlobalFloat("_CascadeExtent",range);
            // Secondary captures reuse the baked visibility field instead
            // of rendering four new cascade sets for every mirror/cube face.
            QualitySettings.shadowDistance=0;
            if(FramePacer.measuring)ViewTrace.current.lamps=Time.realtimeSinceStartupAsDouble;
            try {
            if(dirty||!cube||!cube.IsCreated()){
                captureSize=studio?(quality<2?256:1024):quality==3?512:quality>=1?256:128;
                Shader.SetGlobalFloat("_ProbeWidth",captureSize);
                ReleaseViews();
                cube=VFX.Target(captureSize,captureSize,16,"Reflection capture",true,true,true);
                all=true;dirty=false;
            }
            Shader.SetGlobalVector("_LookFocus",anchor);
            Shader.SetGlobalVector("_ProbeRoad",normal);
            frame++;
            // WetPassChecks holds the last valid texture for one diagnostic
            // interval. Game cameras always leave passTest null.
            if((!studio||all)&&passTest!="FreezeProbe"){
                Vector3 centre=anchor+Vector3.up*(studio?1.029f:1.25f);
                float travel=(centre-origin).sqrMagnitude;
                bool frozen=travel<.000001f&&captureClock==climate.clock&&!studio;
                if(travel>25||frozen&&!complete)all=true;
                if(all||!frozen&&probeTest!=3&&frame%(quality<2?3:1)==0){
                    origin=centre;captureClock=climate.clock;
                    probe.transform.SetPositionAndRotation(origin,Quaternion.identity);
                    face=(face+1)%6;
                    int mask=1<<face;
                    if(quality>=2&&probeTest!=1){
                        // Refresh the entire horizon at once in a close-up.
                        // On a chase camera the opposing pairs move together,
                        // with the zenith and road following on alternate ticks.
                        int vertical=1<<(2+(frame&1));
                        // In a downpour the wet film is already filtering
                        // the capture. Sample opposing directions together.
                        // Keep the capture origin of each face for projection.
                        bool panorama=quality==3&&closeShot&&climate.heavy<.214f;
                        int sides=panorama?51:(frame&1)==0?3:48;
                        mask=sides|(quality==3?vertical:(frame&1)==0?0:frame%4==1?4:8);
                    }
                    if(all||probeTest==2)mask=63;
                    complete=mask==63;
                    Shader.SetGlobalTexture(paintImage,(Texture)null);
                    Shader.SetGlobalFloat("_EnvPass",1);
                    try{
                        Shader.EnableKeyword("SG_CAPTURE_VIEW");
                        probe.RenderToCubemap(cube,mask);
                    }finally{
                        Shader.DisableKeyword("SG_CAPTURE_VIEW");
                        Shader.SetGlobalFloat("_EnvPass",0);
                    }
                    for(int side=0;side<6;side++)if((mask&(1<<side))!=0)captures[side]=origin;
                    Shader.SetGlobalVectorArray(faceOrigins,captures);
                    cube.GenerateMips();
                    flakeLight.Update(cube);
                    Shader.SetGlobalTexture(paintImage,cube);
                    Shader.SetGlobalVector("_ProbeOrigin",origin);
                }
            }
            if(FramePacer.measuring)ViewTrace.current.probe=Time.realtimeSinceStartupAsDouble;
            if(seeBehind&&passTest!="FreezeRear"){
                bool cockpit=subject!=null&&subject.hull&&subject.Cockpit;
                if(!feed||!feed.IsCreated()){
                    VFX.Release(ref feed);
                    feed=RearTarget(quality>=2?704:480,quality>=2?172:116,"Mirror");
                    refreshRear=true;
                }
                if(all||refreshRear||frame%2==0||quality==3){
                    rear.cullingMask=VFX.SceneryMask|(1<<VFX.Cars)|(rearOwn?1<<VFX.Own:0);
                    rear.fieldOfView=cockpit?19.7f:30f;
                    rear.targetTexture=feed;rear.aspect=(float)feed.width/feed.height;
                    rear.transform.SetPositionAndRotation(rearPos,rearRotation);
                    RenderRear(rearImage);
                }
                Shader.SetGlobalTexture(rearImage,feed);
                if(cockpit&&passTest!="FreezeSide"){
                    SideView(-1,ref port,all||refreshRear);
                    SideView(1,ref starboard,all||refreshRear);
                }
                refreshRear=false;
            }
            if(FramePacer.measuring)ViewTrace.current.rear=Time.realtimeSinceStartupAsDouble;
            bool reflections=studio||planar&&roadFilm>.032f&&quality>0&&passTest!="Floor";
            Shader.SetGlobalFloat("_MirrorsActive",reflections?1:0);
            if(reflections&&passTest!="FreezeFloor")Planar(anchor,normal,all);
            if(FramePacer.measuring)ViewTrace.current.floor=Time.realtimeSinceStartupAsDouble;
            }finally{
                if(mirrorDetail&&field!=null)foreach(var car in field)if(car!=null)car.PrimaryMesh();
                QualitySettings.shadowDistance=range;
            }
            if(telephoto){
                // Optical treatment depends on the lens, not an object ID.
                // Keep rain and spray between cars, and preserve extinction
                // throughout the background behind the group.
                float zone=Mathf.Min(380,4.96f/Mathf.Tan(.5f*camera.fieldOfView*Mathf.Deg2Rad));
                float strength=magnification*(.917f-.088f*climate.shower-.042f*climate.heavy);
                Shader.SetGlobalVector("_LensPath",new Vector4(zone,strength,magnification,climate.night));
            }
            rays.Draw(camera,studio,quality);
            if(FramePacer.measuring)ViewTrace.current.rays=Time.realtimeSinceStartupAsDouble;
            if(passTest!=null)camera.cullingMask&=~(passTest switch{
                "Fleet"=>1<<VFX.Cars,"Bodies"=>VFX.CarMask,"Grass"=>VFX.SceneryMask,
                "Walls"=>VFX.BuildingMask,"Road"=>1<<VFX.Floor,_=>0});
            if(!studio&&subject!=null&&subject.Cockpit)subject.GlassView(true,glassTest==1||glassTest==0&&subject.WetGlass);
            passing?.Render(camera,PassingCars.Lens.Primary);
        }
        void ReflectSize(Camera lens,float footprint){
            if(!mirrorDetail||studio||field==null)return;
            float size=lens.targetTexture.height*.5f*footprint/Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);
            Vector3 pos=lens.transform.position;
            foreach(var car in field)if(car!=null&&car.root)car.CaptureMesh(pos,size);
        }
        void RenderRear(int image){
            // A runtime branch in the car shader still leaves its texture
            // slot bound. Never sample and render into the same view.
            Shader.SetGlobalTexture(image,Texture2D.blackTexture);
            Shader.SetGlobalFloat("_ReflectPass",1);
            try{
                rear.ResetProjectionMatrix();
                ReflectSize(rear,.95f);
                Shader.EnableKeyword("SG_CAPTURE_VIEW");
                passing?.Render(rear,PassingCars.Lens.Rear);
                rear.Render();
            }finally{
                rear.targetTexture=null;
                Shader.DisableKeyword("SG_CAPTURE_VIEW");
                Shader.SetGlobalFloat("_ReflectPass",0);
            }
        }
        static RenderTexture RearTarget(int width,int height,string label){
            // Keep the near plane close enough for the driver's own door.
            // A 16-bit perspective depth buffer can collapse the front and
            // back of distant signs into one bin when looking backwards.
            const GraphicsFormat depth=GraphicsFormat.D32_SFloat;
            if(SystemInfo.IsFormatSupported(depth,GraphicsFormatUsage.Render)){
                var desc=new RenderTextureDescriptor(width,height,RenderTextureFormat.ARGBHalf,0){
                    depthStencilFormat=depth,useMipMap=false,autoGenerateMips=false,msaaSamples=1
                };
                var target=new RenderTexture(desc){
                    name=label,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                };
                if(target.Create())return target;
                VFX.Release(ref target);
            }
            return VFX.Target(width,height,24,label,true);
        }
        void SideView(int side,ref RenderTexture output,bool all)
        {
            // Place each lens just behind its own mirror in sprung-body
            // space. A close pass therefore moves across the side window
            // at a different time from the central rear-view image.
            int index=side<0?0:1;
            if(!subject.mirrors.Side(side,out var local))return;
            var hull=subject.hull;
            Vector3 w=camera.WorldToViewportPoint(hull.TransformPoint(local));
            if(w.z<.01f||w.x<-.135f||w.x>1.135f||w.y<-.2f||w.y>1.2f)return;
            if(!output||!output.IsCreated()){
                VFX.Release(ref output);
                int size=quality==3?464:quality==2?352:240;
                output=RearTarget(size,size*2/3,side<0?"Left mirror":"Right mirror");
                all=true;
            }
            int image=side<0?leftImage:rightImage;
            int period=quality>=3?1:quality==2?2:3;
            if(all||frame-sideFrame[index]>=period){
                sideFrame[index]=frame;
                rear.cullingMask=VFX.SceneryMask|VFX.CarMask;
                rear.fieldOfView=34.7f;
                local.z-=.124f;
                local.x=side*Mathf.Max(Mathf.Abs(local.x),subject.model.width*.5f+.056f);
                rear.targetTexture=output;rear.aspect=(float)output.width/output.height;
                rear.transform.SetPositionAndRotation(hull.TransformPoint(local),hull.rotation*Quaternion.Euler(4.86f,180-side*16.2f,0));
                RenderRear(image);
            }
            Shader.SetGlobalTexture(image,output);
        }
        void Planar(Vector3 p,Vector3 n,bool all)
        {
            int w=Mathf.Clamp(camera.pixelWidth*(studio?2:1)/3,384,quality==3?1536:quality>0?992:640);
            int h=Mathf.Max(128,Mathf.RoundToInt(w/camera.aspect));
            if(!surface||!surface.IsCreated()||surface.width!=w||surface.height!=h){
                VFX.Release(ref surface);
                surface=VFX.Target(w,h,24,"Surface reflection",true,true);
                all=true;
            }
            if(!studio&&!all&&frame%(quality>2?1:2)!=0)return;
            mirror.CopyFrom(camera);mirror.enabled=false;
            mirror.targetTexture=surface;
            mirror.depthTextureMode=DepthTextureMode.None;
            mirror.cullingMask=VFX.BuildingMask|VFX.CarMask;
            mirror.allowMSAA=false;
            float subjectDistance=Vector3.Distance(camera.transform.position,p);
            mirror.farClipPlane=studio?48:Mathf.Max(114f,subjectDistance+76f);
            mirror.useOcclusionCulling=false;
            n.Normalize();
            float d=-Vector3.Dot(n,p);
            Matrix4x4 r=Matrix4x4.identity;
            for(int i=0;i<3;i++){
                for(int j=0;j<3;j++)r[i,j]-=2*n[i]*n[j];
                r[i,3]=-2*n[i]*d;
            }
            mirror.transform.position=r.MultiplyPoint(camera.transform.position);
            mirror.transform.rotation=camera.transform.rotation;
            var view=camera.worldToCameraMatrix*r;
            mirror.worldToCameraMatrix=view;
            // At grazing angles an oblique near plane can intersect the
            // far corners of a narrow telephoto frustum. Clip in world
            // space for the surface render and retain a regular frustum
            // for culling, the projection and Unity's shadow queries.
            mirror.aspect=camera.aspect;
            mirror.ResetProjectionMatrix();
            // The menu camera composes around the panel with an off-axis
            // frustum. Retain the exact screen transform on the reflected
            // lens, including during the shift to a full-screen inspection.
            // Its depth row stays separate for the shorter reflection range.
            if(studio){
                Matrix4x4 lens=mirror.projectionMatrix,source=camera.projectionMatrix;
                lens.SetRow(0,source.GetRow(0));
                lens.SetRow(1,source.GetRow(1));
                mirror.projectionMatrix=lens;
            }
            Shader.SetGlobalVector("_WetClipPlane",new Vector4(n.x,n.y,n.z,d-.009f));
            bool inv=GL.invertCulling;
            Shader.SetGlobalTexture(floorImage,Texture2D.blackTexture);
            Shader.SetGlobalFloat("_ReflectPass",1);
            try {
                // Wet tarmac samples a rough, filtered reflection. Its
                // visible footprint is smaller than the planar buffer.
                ReflectSize(mirror,.527f);
                Shader.EnableKeyword("SG_PLANE_VIEW");
                passing?.Render(mirror,PassingCars.Lens.Water);
                GL.invertCulling=!inv;mirror.Render();
            }
            finally{
                mirror.targetTexture=null;
                Shader.DisableKeyword("SG_PLANE_VIEW");
                GL.invertCulling=inv;Shader.SetGlobalFloat("_ReflectPass",0);
                Shader.SetGlobalVector("_WetClipPlane",Vector4.zero);
            }
            surface.GenerateMips();
            Shader.SetGlobalMatrix("_PlaneVP",mirror.projectionMatrix*view);
            Shader.SetGlobalTexture(floorImage,surface);
        }
        void ReleaseViews(){
            rear.targetTexture=mirror.targetTexture=null;
            void Drop(int id,ref RenderTexture view){
                if(view&&Shader.GetGlobalTexture(id)==view)Shader.SetGlobalTexture(id,(Texture)null);
                VFX.Release(ref view);
            }
            Drop(paintImage,ref cube);Drop(floorImage,ref surface);
            Drop(rearImage,ref feed);Drop(leftImage,ref port);Drop(rightImage,ref starboard);
        }
        public void Dispose(){
            if(key)key.RemoveCommandBuffer(LightEvent.AfterScreenspaceMask,vergeShadows);
            vergeShadows.Release();
            holder.SetActive(false);
            ReleaseViews();
            if(RenderSettings.skybox==skyMat)RenderSettings.skybox=null;
            film.rainAir?.Dispose();
            horizon.Dispose();roadLight.Dispose();bounce.Dispose();rays.Dispose();flakeLight.Dispose();environment.Dispose();skyField.Dispose();lamps.Dispose();darkness.Dispose();VFX.Drop(skyMat);VFX.Drop(holder);
        }
    }
}
