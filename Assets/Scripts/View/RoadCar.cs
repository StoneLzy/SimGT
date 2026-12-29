using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    public struct CarPose
    {
        public Vector3 center;
        public float yaw, pitch, roll, steer, brake, stopLight, speed, rpm, throttle, fuelFraction, skid;
        // Only the cabin wheel and the driver's grip use this signed offset.
        // Static models and older ghost formats naturally default to zero.
        internal float handwheelOffset;
        public Vector4 heights, wheelSpin, wheelRate, wheelTurn, travel, water, film, residue, rotor;
        public float lift,boost,lapClock,lampTravel,energy,driftAngle;
        internal float electrical,rotorSpeed;
        public Vector4 screenWater;
        public float wiperRate,wetFeed;
        public float frontShare,driveTorque,kerbAudio,looseAudio,impact;
        public ContactSound contactSound;
        public bool recordedLamps;
        // One-based to keep zero-initialised studio poses and old ghosts on
        // the selected setup. The pit crew can carry a different set.
        internal byte fittedTyre,freshTyre;
        public int gear;
        public Quaternion Orientation=>VFX.Attitude(yaw,pitch,roll);
        public Quaternion Heading=>Quaternion.Euler(0,yaw*Mathf.Rad2Deg,0);
        public Vector3 Forward=>Heading*Vector3.forward;
        public Vector3 Right=>Heading*Vector3.right;
        public static CarPose Static(Model m)
        {
            return new CarPose{heights=new Vector4(m.radiusF,m.radiusF,m.radiusR,m.radiusR),fuelFraction=1,gear=1};
        }
        public static CarPose Get(Entrant e){
            var v=e.car;
            var p=new CarPose{center=v.Mid.XYZ(v.height+v.pitch*v.bodyCenter),
                fittedTyre=(byte)(1+(int)v.tyre),freshTyre=(byte)(e.TyreWork?1+(int)e.order:0),
                roll=v.roll,pitch=v.pitch,yaw=v.yaw,steer=v.steer,brake=Mathf.Max(v.brake,v.handbrake),stopLight=v.stopLight,
                handwheelOffset=v.displayedRack-v.steer,
                driftAngle=v.spec.setup.driftControls&&v.vf>0?Mathf.Atan2(v.vr,v.vf)*Mathf.Rad2Deg:0,
                rpm=v.rpm,speed=v.Speed,gear=v.gear,throttle=v.throttle,fuelFraction=v.Remaining,energy=v.spec.model.Hybrid?v.kers.Fill:v.Remaining,skid=v.skid,
                screenWater=new Vector4(e.wipers.Turns,e.wipers.Gap,e.wipers.Film,e.wipers.Flow),
                wetFeed=e.wipers.Incident,wiperRate=e.wipers.Frequency,
                contactSound=e.Guided?default:ContactSound.Capture(v),impact=v.impact,
                frontShare=v.coupling.share,driveTorque=v.DriveTorque,kerbAudio=v.rumble,looseAudio=v.roadNoise,
                boost=v.spec.model.Electric?v.battery.NetKW/(v.battery.regen>0?46+5.8f*v.spec.setup.intake:v.spec.hp*.7355f):v.boost,lapClock=e.lapTime,lampTravel=e.lampTravel,recordedLamps=e.lampTravel>=0};
            if(v.spec.model.eCVT||v.spec.model.PrototypeERS){
                p.electrical=v.kers.Display*1000/v.kers.Power;
                // The 963 MGU runs with the rear gearbox input. Front MGU
                // pitch follows wheel speed. Its 499P reduction is estimated.
                p.rotorSpeed=v.spec.model.rearERS?p.rpm:
                    .5f*(v.wheels[0].omega+v.wheels[1].omega)*SMath.Rpm*(v.spec.model.eCVT?v.spec.ratios[1]:6);
            }
            float carry=e.Guided?v.road.FilmExposure(v.s,true):1;
            for(int i=0;i<4;i++){
                var w=v.wheels[i];
                p.heights[i]=w.y+w.radius;p.rotor[i]=w.RotorTemperature;
                p.water[i]=w.water*carry;
                p.residue[i]=e.Guided||e.done?0:w.tread.Residue;
                p.film[i]=e.Guided?v.rain*.83f*carry:w.contact.film;
                p.wheelSpin[i]=w.angle;p.wheelRate[i]=w.omega;p.wheelTurn[i]=w.steer;p.travel[i]=w.travel;
            }
            if(e.TyreWork)p.lift=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min((e.boxTime-.46f)*2.9f,(5.408f-e.boxTime)*3.21f)));
            return p;
        }
        static float Angle(float a,float b,float k)=>a+SMath.WrapAngle(b-a)*k;
        public static CarPose Interpolate(CarPose a,CarPose b,float k,float period=SMath.Step){
            if((a.center-b.center).sqrMagnitude>120)return b;
            var p=new CarPose{center=Vector3.LerpUnclamped(a.center,b.center,k),
                fittedTyre=k<.5f?a.fittedTyre:b.fittedTyre,freshTyre=k<.5f?a.freshTyre:b.freshTyre,
                yaw=Angle(a.yaw,b.yaw,k),pitch=Angle(a.pitch,b.pitch,k),roll=Angle(a.roll,b.roll,k),
                driftAngle=Mathf.LerpUnclamped(a.driftAngle,b.driftAngle,k),
                wheelRate=Vector4.LerpUnclamped(a.wheelRate,b.wheelRate,k),
                rotor=Vector4.LerpUnclamped(a.rotor,b.rotor,k),
                screenWater=Vector4.LerpUnclamped(a.screenWater,b.screenWater,k),
                wiperRate=Mathf.LerpUnclamped(a.wiperRate,b.wiperRate,k),
                wetFeed=Mathf.LerpUnclamped(a.wetFeed,b.wetFeed,k),
                wheelTurn=Vector4.LerpUnclamped(a.wheelTurn,b.wheelTurn,k),travel=Vector4.LerpUnclamped(a.travel,b.travel,k),
                heights=Vector4.LerpUnclamped(a.heights,b.heights,k),
                water=Vector4.LerpUnclamped(a.water,b.water,k),
                film=Vector4.LerpUnclamped(a.film,b.film,k),
                residue=Vector4.LerpUnclamped(a.residue,b.residue,k),
                stopLight=Mathf.LerpUnclamped(a.stopLight,b.stopLight,k),
                speed=Mathf.LerpUnclamped(a.speed,b.speed,k),brake=Mathf.LerpUnclamped(a.brake,b.brake,k),
                throttle=Mathf.LerpUnclamped(a.throttle,b.throttle,k),rpm=Mathf.LerpUnclamped(a.rpm,b.rpm,k),
                steer=Mathf.LerpUnclamped(a.steer,b.steer,k),lift=Mathf.LerpUnclamped(a.lift,b.lift,k),
                handwheelOffset=Mathf.LerpUnclamped(a.handwheelOffset,b.handwheelOffset,k),
                boost=Mathf.LerpUnclamped(a.boost,b.boost,k),
                contactSound=ContactSound.Blend(a.contactSound,b.contactSound,k),impact=Mathf.LerpUnclamped(a.impact,b.impact,k),
                kerbAudio=Mathf.LerpUnclamped(a.kerbAudio,b.kerbAudio,k),looseAudio=Mathf.LerpUnclamped(a.looseAudio,b.looseAudio,k),
                frontShare=Mathf.LerpUnclamped(a.frontShare,b.frontShare,k),
                driveTorque=Mathf.LerpUnclamped(a.driveTorque,b.driveTorque,k),
                lampTravel=Mathf.LerpUnclamped(a.lampTravel,b.lampTravel,k),recordedLamps=b.recordedLamps,
                lapClock=b.lapClock<a.lapClock?b.lapClock:Mathf.LerpUnclamped(a.lapClock,b.lapClock,k),
                electrical=Mathf.LerpUnclamped(a.electrical,b.electrical,k),
                rotorSpeed=Mathf.LerpUnclamped(a.rotorSpeed,b.rotorSpeed,k),
                energy=Mathf.LerpUnclamped(a.energy,b.energy,k),fuelFraction=Mathf.LerpUnclamped(a.fuelFraction,b.fuelFraction,k),skid=b.skid,gear=b.gear};
            // At 40 Hz a road wheel can advance more than half a turn.
            // Recover the winding number nearest to the measured shaft speed.
            for(int i=0;i<4;i++){
                float spin=.5f*(a.wheelRate[i]+b.wheelRate[i])*period;
                float arc=spin+SMath.WrapAngle(b.wheelSpin[i]-a.wheelSpin[i]-spin);
                p.wheelSpin[i]=a.wheelSpin[i]+arc*k;
            }
            return p;
        }
    }

    public static class Finishes
    {
        public static readonly int[] colors={
            0xDA2920,0xCB1017,0xF2F2EC,0x134DB6,0xFAAD17,0xF1EEDF,0x191a1d,0xb0b1b2,
            0x176654,0x7FAFA7,0x56368A,0x272F48,0xE64711,0x147BB6,0x0D3745,0x94A19B,
            0xB0DB2D,0x6F1831,0x8895AA,0xF4BED0,0xEDCC73,0x26362C,0x6C87D2,0xFB6327
        };
        public static readonly int[] rims={0x35373d,0xc8cbd1,0x737885,0xc79859,0xf2eee8,0x835c38,0xb3211c,0x38364a};
        public static Color Get(int i)=>VFX.Hex(colors[SMath.Limit(i,0,colors.Length-1)]);
        public static Color Rim(int i)=>VFX.Hex(rims[SMath.Limit(i,0,rims.Length-1)]);
        public static int RGB(Setup t,int zone){
            int ink=t.Ink(zone);
            return ink!=0?ink-1:zone switch{
                1=>colors[t.accent],2=>rims[t.rimPaint],3=>0xb92820,
                4 or 5=>RGB(t,0),_=>colors[t.paint]
            };
        }
        public static Color Pigment(Setup t,int zone){
            if(zone>=3&&t.Ink(zone)==0)return Color.clear;
            return VFX.Hex(RGB(t,zone));
        }
        public static float Reference(int car)=>car>=MotorPool.First?MotorPool.Reference[car-MotorPool.First]:car switch{0=>208f/255f,1=>1,2=>188f/255f,3=>201f/255f,4=>162f/255f,_=>190f/255f};
    }

    public sealed class CoachPaint:IDisposable
    {
        readonly Dictionary<string,Material> paints=new Dictionary<string,Material>();
        readonly List<Material> brakes=new List<Material>(),windows=new List<Material>(),mirrors=new List<Material>();
        readonly List<Material> reverseOptics=new List<Material>();
        readonly List<Material> exposed=new List<Material>();
        static readonly int filmID=Shader.PropertyToID("_BodyFilm");
        Vector4 film;
        float previousStop=-1;
        bool previousReverse;
        static readonly int reverseID=Shader.PropertyToID("_Reverse");
        static readonly int stopID=Shader.PropertyToID("_Brake");
        Setup setup;
        readonly bool ghost;
        VinylPress press;
        float lamps;
        Texture2D originalWrap,teamWrap;
        Texture2D WrapMap(){
            if(setup.Team69){
                if(!teamWrap)teamWrap=Resources.Load<Texture2D>("CarMaps/FerrariGT3_69");
                if(teamWrap)return teamWrap;
            }
            if(!originalWrap)originalWrap=Resources.Load<Texture2D>("CarMaps/FerrariGT3_16");
            return originalWrap;
        }
        public CoachPaint(Setup setup,bool ghost,float head){this.setup=setup;this.ghost=ghost;lamps=head;}
        public void FadeGuide(float strength){
            if(!ghost)return;
            foreach(var m in paints.Values)m.SetFloat("_Alpha",.28f*strength);
            foreach(var m in windows)m.SetFloat("_Alpha",.091f*strength);
        }
        public void Finish(Setup t){
            setup=t;
            if(!ghost&&t.Layers>0){
                press??=new VinylPress(true);
                press.Bake(t);
            }else if(press!=null){press.Dispose();press=null;}
            foreach(var pair in paints){
                if(!ghost&&t.SupportsTeam69&&pair.Key.EndsWith("@FerrariGT3_16",StringComparison.Ordinal))
                    pair.Value.mainTexture=WrapMap();
                Colours(pair.Value);
            }
        }
        public void Headlight(float output){
            lamps=output;
            foreach(var m in paints.Values)m.SetFloat("_Head",output);
            smallTailGain=1;
        }
        float smallTailGain=1;
        internal void TinyPositionLamp(float pixels){
            // The 787B has separate 39 mm tall red position lights. Keep
            // the unresolved filament visible through the tinted cover.
            // Neither the brake circuit nor road illumination is changed.
            if(ghost||lamps<=0)return;
            float gain=1+2.45f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.13f,.61f,pixels));
            if(gain==smallTailGain||!paints.TryGetValue("Stop",out var tail))return;
            smallTailGain=gain;
            tail.SetFloat("_Head",lamps*gain);
        }
        public static bool Reflective(float k)=>k==1||k==2||k==3||k==4||k==8||k==9||k==11||k==14||k==30||k==40;
        internal static bool Specialised{get;}=true;
        // Material family is fixed at creation. Changing livery, wheels or
        // paint finish does not change the alpha cutout or shading family.
        internal static string Family(float k)=>k switch{
            1 or 2=>"SG_ENAMEL",3=>"SG_WINDOW",12=>"SG_CABIN",
            // Lens emitters retain their existing full optical program.
            // Badges alone need its alpha rejection.
            5 or 6 or 7 or 10 or 15 or 16 or >=20 and <=25 or >=34 and <=38=>null,
            _=>"SG_NOCUT"
        };
        public void Rays(bool on,bool hits){
            foreach(var mat in paints.Values){
                float k=mat.GetVector("_Mat").x;
                if(!Reflective(k))continue;
                if(on&&!hits)mat.EnableKeyword("SGTRACE");else mat.DisableKeyword("SGTRACE");
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
                if(on&&hits)mat.EnableKeyword("SG_HIT_MAP");else mat.DisableKeyword("SG_HIT_MAP");
#endif
            }
        }
        public void Lights(float stop,bool reverse){
            if(previousReverse!=reverse){
                previousReverse=reverse;
                foreach(var m in reverseOptics)m.SetFloat(reverseID,reverse?1:0);
            }
            if(previousStop==stop)return;
            previousStop=stop;
            for(int j=0;j<brakes.Count;j++)brakes[j].SetFloat(stopID,stop);
        }
        // Use the same accumulated air travel in live racing and in replay.
        // A car parked under cover dries even if other cars are in rain.
        public void Water(CarPose p){
            Vector4 state=p.screenWater.z<.001f?Vector4.zero:
                new Vector4(p.screenWater.z,p.screenWater.w,Mathf.Clamp01(p.speed*.018f),p.wetFeed);
            if(state==film)return;
            film=state;
            for(int j=0;j<exposed.Count;j++)exposed[j].SetVector(filmID,film);
        }
        public void Windscreen(bool cockpit){
            foreach(var mat in windows)mat.SetFloat("_Alpha",cockpit?.069f:ghost?.091f:.953f);
            foreach(var mat in paints.Values)mat.SetFloat("_CabinView",cockpit?1:0);
        }
        void Contour(Material mat,Model model){
            var fit=new BodyFit(setup);
            mat.SetVector("_Fender",new Vector4(fit.flareF,fit.flareR,model.wheelbase*.5f,model.width*.5f));
            mat.SetVector("_Tub",new Vector4(model.radiusF,model.radiusR,
                Mathf.Max(0,-setup.ride-30)*.00082f,Mathf.Max(0,-setup.RearRide-30)*.00082f));
        }
        void Colours(Material mat){
            var model=Model.All[setup.car];
            Contour(mat,model);
            if(ghost)return;
            mat.SetColor("_CarPaint",Finishes.Pigment(setup,0));
            mat.SetColor("_Accent",Finishes.Pigment(setup,1));
            if(mat.HasProperty("_Bonnet")){
                bool roof=mat.name=="Roof"||mat.name=="DarkRoof";
                if(roof){
                    var p=mat.GetVector("_Mat");p.x=setup.canopy!=0?1:0;mat.SetVector("_Mat",p);
                }
                mat.SetColor("_Bonnet",Finishes.Pigment(setup,4));
                mat.SetColor("_Canopy",Finishes.Pigment(setup,5));
                mat.SetColor("_CaliperInk",Finishes.Pigment(setup,3));
                // Preserve the source livery on delivery. Repainting uses a
                // per-car base colour mask below the existing lettering.
                float team=0;
                if((model.file is "MustangGT3" or "M4GT3" or "AMGGT3" or "SupraGT300" or "CorvetteGT3" or "FerrariGT3"
                    or "Mazda787B" or "Ferrari499P" or "Porsche963")
                    &&mat.GetVector("_Mat").x==2){
                    int original=MotorPool.Paint[setup.car-MotorPool.First];
                    team=setup.enamel!=0||setup.paint!=original||setup.bonnet!=0||setup.canopy!=0||setup.stripes!=0?(setup.Team69?3:2):1;
                }
                mat.SetVector("_CoatTuning",new Vector4(setup.clear*.0037f,setup.flake!=0?1:0,team,setup.rimFinish));
                mat.SetVector("_PanelFlags",new Vector4(press!=null?1:0,
                    setup.bonnet!=0||setup.canopy!=0?1:0,model.BumperBias-model.length*.5f,roof?1:0));
                mat.SetTexture("_Transfers",press?.Map);
            }
            // Default paint recipes. A solid red, a metallic blue and a
            // high-aluminium silver must not share a white body highlight.
            float particles=setup.paint switch{7=>.94f,18 or 20=>.66f,
                3=>setup.car==2?.738f:.54f,8 or 11 or 13 or 17 or 22=>.39f,
                6 or 15 or 21=>.214f,10 or 14=>.49f,_=>0};
            mat.SetFloat("_Aluminium",setup.flake>0?(setup.flake-1)*.01f:particles);
            mat.SetColor("_Alloy",Finishes.Pigment(setup,2));
            mat.SetVector("_BrightPart",new Vector4(setup.alloy!=0?8:setup.rimPaint,
                .25f*(model.widthF+model.widthR),model.BumperBias-model.length*.5f,setup.rims));
            mat.SetVector("_Kit",new Vector4(setup.finish,setup.stripes,model.width,model.height));
            mat.SetFloat("_Reference",Finishes.Reference(setup.car));
            mat.SetFloat("_CarLength",model.length);
            mat.SetFloat("_Model",setup.car);
            int j=setup.car-MotorPool.First;
            if(j>=0){
                mat.SetVector("_Reflector",new Vector4(MotorPool.BeamX[j],MotorPool.BeamY[j],MotorPool.BeamW[j],MotorPool.BeamH[j]));
                mat.SetVector("_Lens",new Vector4(MotorPool.TailX[j],MotorPool.TailY[j],MotorPool.BackX[j],MotorPool.BackY[j]));
                mat.SetVector("_Blades",new Vector4(MotorPool.Bulb[j],MotorPool.Design[j],MotorPool.Ring[j],MotorPool.Raise[j]));
            }
            mat.SetFloat("_Number",setup.number);
        }
        public Material Get(string surface){
            if(paints.TryGetValue(surface,out var m))return m;
            var pieces=surface.Split('@');
            var key=pieces[0];
            // The R8 prototype has a second, opaque reflector shell in
            // front of the source. Shade its real silhouette as a lamp too.
            if(setup.car==30&&key=="Cup")key="Low";
            bool lamp=key=="Low"||key=="PopLamp";
            m=VFX.Paint(ghost?"GhostCoach":lamp?"LampAssembly":"Coachwork");
            m.name=surface;
            if(!ghost&&pieces.Length>1)m.mainTexture=pieces[1]=="FerrariGT3_16"?WrapMap():
                Resources.Load<Texture2D>("CarMaps/"+pieces[1]);
            // This grille is authored as a translucent screen. Preserve
            // its wire coverage and horse motif at the imported cutoff.
            if(!ghost&&surface=="Badges@MustangGT3_48")m.SetFloat("_MaskClip",.105f);
            Vector4 prop=key switch{
                "Roof" or "DarkRoof"=>new Vector4(0,.257f,.246f,0),
                "Factory" when pieces.Length>1=>new Vector4(2,.229f,.238f,0),
                "Paint" or "Factory"=>new Vector4(1,.267f,.22f,0),
                "Wrap"=>new Vector4(2,.229f,.238f,0),
                "Glass"=>new Vector4(3,0,.094f,0),
                "Carbon" or "FactoryBase"=>new Vector4(4,.204f,.361f,0),
                "Brake" or "StopBar"=>new Vector4(5,.351f,.211f,0),
                "LensMap"=>new Vector4(6,.11f,.21f,0),
                "Lamp" or "LED"=>new Vector4(7,.136f,.178f,.18f),
                "Clear"=>new Vector4(8,.31f,.106f,0),
                "Metal" or "Tool"=>new Vector4(9,1,.209f,0),
                "Exhaust"=>new Vector4(40,1,.217f,0),
                "Badges"=>new Vector4(10,.19f,.314f,0),
                "Registration"=>new Vector4(0,.105f,.303f,0),
                "Mirror"=>new Vector4(11,1,.2f,0),
                "SideMirror"=>new Vector4(30,1,.11f,0),
                "Interior" or "Hand" or "Suit"=>new Vector4(12,.014f,.728f,.047f),
                "Rubber"=>new Vector4(13,.016f,.748f,0),
                "Rim"=>new Vector4(14,.733f,.245f,0),
                "Optic"=>new Vector4(15,.37f,.166f,0),
                "Tail"=>new Vector4(16,.35f,.136f,0),
                "ClearRed"=>new Vector4(19,.206f,.125f,0),
                "RoundStop"=>new Vector4(20,.225f,.313f,0),
                "TurnDisc"=>new Vector4(21,.213f,.319f,0),
                "FogRear"=>new Vector4(22,.267f,.344f,0),
                "Reverse" or "TailClear"=>new Vector4(23,.603f,.327f,0),
                "Indicator"=>new Vector4(24,.235f,.296f,0),
                "Projector"=>new Vector4(25,.73f,.214f,0),
                "Insignia"=>new Vector4(26,.172f,.207f,.187f),
                "Pressed"=>new Vector4(28,.473f,.211f,0),
                "PopLamp"=>new Vector4(27,.413f,.223f,0),
                "Ceramic"=>new Vector4(28,.084f,.289f,0),
                "Polarised"=>new Vector4(29,.582f,.126f,0),
                "Weatherstrip"=>new Vector4(32,0,.821f,0),
                "Rotor"=>new Vector4(31,.623f,.434f,0),
                "FixedBobbins"=>new Vector4(0,.521f,.395f,0),
                "Low"=>new Vector4(33,.582f,.189f,0),
                "Cluster"=>new Vector4(34,.312f,.17f,0),
                "Stop"=>new Vector4(35,.274f,.163f,0),
                "Back"=>new Vector4(36,.526f,.211f,0),
                "Strip"=>new Vector4(37,.246f,.156f,0),
                "Position"=>new Vector4(38,.372f,.207f,0),
                "Seal" or "Bottom"=>new Vector4(32,0,.757f,0),
                "Cup"=>new Vector4(9,.816f,.227f,0),
                "Disc"=>new Vector4(39,1,.33f,0),
                "Contrast" or "Smoke"=>new Vector4(0,.179f,.29f,0),
                "Dials"=>new Vector4(0,0,.71f,1.07f),
                "Caliper"=>new Vector4(41,.099f,.271f,0),
                _=>new Vector4(0,.09f,.502f,.006f)
            };
            bool transparent=key=="Glass"||key=="Clear"||key=="ClearRed";
            if(ghost){
                m.renderQueue=transparent?3005:3001;
                m.SetFloat("_Alpha",key=="Glass"?.091f:.28f);
            }else if(transparent){
                m.SetInt("_Src",(int)BlendMode.SrcAlpha);m.SetInt("_Dst",(int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_Depth",0);
                m.SetOverrideTag("RenderType","Transparent");
                m.renderQueue=transparent?3005:3001;
                m.SetFloat("_Alpha",1f);
                // The R35 uses closed, solid panes. Looking through both
                // surfaces as unconnected sheets doubles the reflected sky.
                if(key=="Glass"&&setup.car==5)m.SetInt("_Cull",(int)CullMode.Back);
            }
            if(key=="Glass")windows.Add(m);
            if(key=="Mirror"||key=="SideMirror")mirrors.Add(m);
            if(prop.x==34||prop.x==35||prop.x==37||prop.x==5||prop.x==6||prop.x==16||prop.x==19||prop.x==20)brakes.Add(m);
            if(prop.x==34||prop.x==36||prop.x==23||prop.x==6||prop.x==16){
                reverseOptics.Add(m);m.SetFloat(reverseID,previousReverse?1:0);
            }
            if(ghost){
                m.SetVector("_Mat",prop);
                m.SetFloat("_Head",lamps);
                Colours(m);
                paints[surface]=m;
                return m;
            }
            if(key=="Hand"||key=="Suit"||key=="Interior"||key=="Carbon"||key=="FactoryBase"){
                string tile=key=="Suit"?"Nomex":(key=="Carbon"||key=="FactoryBase")?"Twill":"Hide";
                m.SetTexture("_FinishMap",Resources.Load<Texture2D>("Radiance/"+tile));
                m.SetFloat("_Textile",key=="Suit"?1:0);
            }else if(prop.x==1||prop.x==2||prop.x==3||prop.x==8||prop.x==19){
                m.SetTexture("_FinishMap",Shader.GetGlobalTexture("_Drops"));
                exposed.Add(m);
                m.SetVector(filmID,film);
            }
            m.SetVector("_Mat",prop);
            if(Specialised&&!lamp&&Family(prop.x) is string family)m.EnableKeyword(family);
            m.SetFloat("_Head",lamps);
            Colours(m);
            paints[surface]=m;
            return m;
        }
        public void Dispose(){
            press?.Dispose();press=null;
            foreach(var m in paints.Values)VFX.Drop(m);
            paints.Clear();
        }
    }

    public sealed partial class RoadCar : IDisposable
    {
        public readonly GameObject root;
        public readonly Transform hull;
        public readonly Transform[] hubs=new Transform[4],rollers=new Transform[4];
        readonly List<Transform> spokes=new List<Transform>(),extra=new List<Transform>();
        internal Vector3 Handwheel=>steering.Count>0?steering[0].position:hull.position;
        readonly List<Transform> steering=new List<Transform>();
        readonly List<Transform> lamps=new List<Transform>();
        readonly List<GameObject> fromWorks=new List<GameObject>();
        GameObject factoryNumber;
        readonly Transform[] needles=new Transform[5];
        Material readout;
        static readonly int dataKey=Shader.PropertyToID("_Data"),activeKey=Shader.PropertyToID("_Data2");
        // The scales correspond to the printed faces in instruments.py and
        // components.py. Past the end-stop, the digital HUD keeps counting.
        static readonly float[] speedRange={180,240,240,360,300,340};
        static readonly float[] rpmRange={9000,10000,10000,10000,8000,8000};
        readonly Transform shadow;
        internal readonly Vector4[] sole=new Vector4[4];
        internal Vector3 groundGrade;
        bool surfaceContact;
        internal void GroundReceiver(bool value){
            if(!shadow||value==surfaceContact)return;
            surfaceContact=value;
            shadow.gameObject.SetActive(!value);
            for(int i=0;i<4;i++)tyreShade[i].gameObject.SetActive(!value);
        }
        internal MeshRenderer wheelhouse;
        readonly Transform[] tyreShade=new Transform[4];
        readonly CoachPaint materials;
        internal readonly List<MeshRenderer> specular=new List<MeshRenderer>();
        readonly struct Detail {
            public readonly MeshFilter filter;
            readonly Mesh full,close,medium,far;
            public Detail(MeshFilter part,Mesh original,Mesh near,Mesh tour,Mesh distant){
                filter=part;full=original;close=near;medium=tour;far=distant;
            }
            public Mesh At(int index)=>index==0?full:index==1?close:index==2?medium:far;
        }
        // The lacquer, the wheel faces and the cabin occupy very different
        // amounts of screen space. Avoid replacing the entire vehicle on
        // one frame, and keep hidden cabin geometry cheaper than the shell.
        readonly struct Bands {
            public readonly int shell,trim,wheel,cabin;
            public Bands(int all){shell=trim=wheel=cabin=all;}
            public Bands(int body,int fixtures,int rollers,int inside){
                shell=body;trim=fixtures;wheel=rollers;cabin=inside;
            }
            public int Code=>shell|(trim<<2)|(wheel<<4)|(cabin<<6);
        }
        readonly List<Detail> panels=new List<Detail>(),fixtures=new List<Detail>(),
            rims=new List<Detail>(),cabin=new List<Detail>();
        readonly List<Renderer> instruments=new List<Renderer>();
        readonly List<GameObject> hardtop=new List<GameObject>();
        ModelAsset detailClose,detailNear,detailFar;
        Bands selected,applied,driving;
        int level=>selected.shell;
        internal const int ChaseProbe=-2;
        internal int detailProbe=-1;
        internal int DrawnMesh=>applied.shell;
        internal int DrawnBands=>applied.Code;
        internal int LensBands=>selected.Code;
        bool detailLoaded;
        // Lens edges and rim faces alias first. Some bodies also batch the
        // chrome nameplate, door handles and exhaust lips into one winding.
        // Preserve these on the first step, within a per-mesh budget.
        static bool PreserveClose(Part p){
            int cut=p.surface.IndexOf('@');
            string kind=cut<0?p.surface:p.surface.Substring(0,cut);
            int budget=kind switch{
                "Badges" or "Insignia" or "StopBar" or "Lamp" or "LED" or "Stop" or "Brake" or
                "TailClear" or "Tail" or "ClearRed" or "Clear" or "Indicator" or "Signal" or
                "FogRear" or "Position" or "PopLamp" or "Cluster" or "RoundStop" or "Reverse" or
                "Low" or "LensMap" or "Optic" or "Reflector" or "Cup" or "Seal" or "Projector" or
                "Decals" or "Strip"=>14000,
                "Metal" or "Chrome" when !p.name.StartsWith("OEM",StringComparison.Ordinal)&&
                    !p.name.StartsWith("Steering",StringComparison.Ordinal)=>92000,
                "Rim"=>9500,"Factory"=>21000,_=>0
            };
            return budget>0&&p.mesh.GetIndexCount(0)<=budget*3;
        }
        static int ChaseBand(List<Detail> parts,int threshold){
            long saved=0;
            foreach(var piece in parts)
                saved+=(long)piece.At(0).GetIndexCount(0)-piece.At(1).GetIndexCount(0);
            return saved>=threshold*3?1:0;
        }
        List<Detail> DetailSet(Part p){
            if(p.name.StartsWith("OEM",StringComparison.Ordinal))return rims;
            if(p.name.StartsWith("Steering",StringComparison.Ordinal)||p.name.StartsWith("Cabin",StringComparison.Ordinal)||
                p.surface.StartsWith("Interior",StringComparison.Ordinal)&&model.file!="Ferrari")return cabin;
            if(p.surface.StartsWith("Wrap",StringComparison.Ordinal)||p.surface.StartsWith("Factory",StringComparison.Ordinal)||
                p.surface.StartsWith("Paint",StringComparison.Ordinal)||p.surface=="Glass"||p.surface=="Roof"||
                p.surface=="DarkRoof"||p.surface=="Contrast")return panels;
            return fixtures;
        }
        internal void LoadDetails(){
            if(detailLoaded)return;
            detailLoaded=true;
            detailClose=Resources.Load<ModelAsset>("Models/"+model.file+"Close");
            detailNear=Resources.Load<ModelAsset>("Models/"+model.file+"Tour");
            detailFar=Resources.Load<ModelAsset>("Models/"+model.file+"Field");
            var original=VFX.Package(model.file);
            if(!detailClose||detailClose.parts.Length!=original.parts.Length||!detailNear||!detailFar||original.parts.Length!=detailNear.parts.Length||original.parts.Length!=detailFar.parts.Length)return;
            var index=new Dictionary<Mesh,int>(original.parts.Length);
            for(int i=0;i<original.parts.Length;i++)index[original.parts[i].mesh]=i;
            foreach(var part in root.GetComponentsInChildren<MeshFilter>(true)){
                var src=part.sharedMesh;
                if(!src||!index.TryGetValue(src,out int i))continue;
                var p=original.parts[i];
                // Bolt-on hardware owns its mesh across all camera bands.
                if(p.name=="Splitter")continue;
                if(p.surface=="Dials"||p.surface=="Telemetry"||p.surface=="SweepA"||p.surface=="SweepB"||p.name.EndsWith("Needle",StringComparison.Ordinal)){
                    instruments.Add(part.GetComponent<MeshRenderer>());continue;
                }
                if(src.vertexCount<85)continue;
                var close=detailClose.parts[i];
                var mid=detailNear.parts[i];
                var low=detailFar.parts[i];
                if(p.name!=close.name||close.surface!=p.surface||p.name!=mid.name||p.name!=low.name||
                    mid.surface!=p.surface||low.surface!=p.surface||p.pivot!=close.pivot||p.pivot!=mid.pivot||p.pivot!=low.pivot)continue;
                var a=close.mesh?close.mesh:src;
                var b=mid.mesh?mid.mesh:a;
                var c=low.mesh?low.mesh:b;
                if(a!=src&&PreserveClose(p))a=src;
                if(c!=src)DetailSet(p).Add(new Detail(part,src,a,b,c));
            }
            // Keep the chosen road car stable over FOV changes, suspension
            // movement and free-look. A lightly modelled group stays on the
            // original if switching saves too few triangles to be worthwhile.
            driving=new Bands(ChaseBand(panels,35000),ChaseBand(fixtures,48000),
                ChaseBand(rims,32000),ChaseBand(cabin,8000));
        }
        // The rear bumper can be over 2 metres closer than the car centre.
        // Compute distance to the oriented metric envelope of the sprung body
        // so a tail-following camera and a pass from the side agree.
        float Projected(Vector3 eye,float resolution){
            var p=hull.InverseTransformPoint(eye);
            float x=Mathf.Max(0,Mathf.Abs(p.x)-fit.width*.5f);
            float y=Mathf.Max(0,Mathf.Abs(p.y-model.height*.5f)-model.height*.5f);
            float z=Mathf.Max(0,Mathf.Abs(p.z-model.BumperBias)-model.length*.5f);
            return resolution/Mathf.Max(1,Mathf.Sqrt(x*x+y*y+z*z));
        }
        static int Tier(float size,int last,float close,float tour,float field,bool intermediate){
            if(size>close*(last==0?.835f:1))return 0;
            if(size>tour*(last<=1?.835f:1))return intermediate?1:0;
            return field<=0||size>field*(last<=2?.835f:1)?2:3;
        }
        public void SelectMesh(bool main,Vector3 eye,float resolution,bool intermediate=true,bool broadcast=false,bool chase=false){
            if(setup.car==60)materials.TinyPositionLamp(resolution>0?.039f*Projected(eye,resolution):2);
            if(!detailLoaded&&(!main||broadcast||chase||detailProbe!=-1))LoadDetails();
            Bands next;
            if(detailProbe>=0)next=new Bands(detailProbe);
            else if(main&&(chase||detailProbe==ChaseProbe)&&intermediate)next=driving;
            else if(main&&(!broadcast||!intermediate))next=default;
            else {
                float size=Projected(eye,resolution);
                next=main?new Bands(
                    Tier(size,selected.shell,277,108,0,true),
                    Tier(size,selected.trim,334,149,0,true),
                    Tier(size,selected.wheel,312,128,0,true),
                    Tier(size,selected.cabin,365,164,0,true)):
                    new Bands(
                    Tier(size,selected.shell,614,183,67,intermediate),
                    Tier(size,selected.trim,747,241,93,intermediate),
                    Tier(size,selected.wheel,688,217,82,intermediate),
                    Tier(size,selected.cabin,852,309,127,intermediate));
            }
            if(next.Code==selected.Code)return;
            bool hide=next.shell==3;
            if(hide!=(level==3)){
                foreach(var item in instruments)item.enabled=!hide;
                driver?.Distance(hide);
            }
            selected=next;UseMesh(next);
        }
        static void Apply(List<Detail> set,int from,int to){
            if(from==to)return;
            foreach(var part in set){
                var mesh=part.At(to);
                if(!ReferenceEquals(mesh,part.At(from)))part.filter.sharedMesh=mesh;
            }
        }
        void UseMesh(Bands next){
            if(next.Code==applied.Code)return;
            Apply(panels,applied.shell,next.shell);
            Apply(fixtures,applied.trim,next.trim);
            Apply(rims,applied.wheel,next.wheel);
            if(setup.rims>0)FitForging(next.wheel);
            Apply(cabin,applied.cabin,next.cabin);
            if((next.trim==3)!=(applied.trim==3))ShowEmblems(next.trim<3);
            applied=next;
        }
        // Mirrors use their own lens footprint. Their temporary changes never
        // modify hysteresis, instruments or the primary camera's selection.
        internal void CaptureMesh(Vector3 eye,float resolution){
            float size=Projected(eye,resolution);
            UseMesh(new Bands(Mathf.Max(selected.shell,size>580?0:size>182?1:size>64?2:3),
                Mathf.Max(selected.trim,size>722?0:size>232?1:size>86?2:3),
                Mathf.Max(selected.wheel,size>656?0:size>214?1:size>77?2:3),
                Mathf.Max(selected.cabin,size>823?0:size>290?1:size>118?2:3)));
        }
        internal void PrimaryMesh()=>UseMesh(selected);
        readonly Glazing glazing;
        public bool WetGlass=>pose.screenWater.z>.008f;
        public void GlassView(bool primary,bool wet=false)=>glazing?.Cabin(primary&&Cockpit,wet);
        RacingDriver driver;
        readonly Material ambient,patch;
        bool wasRaised;
        readonly Mesh plane;
        readonly int layer;
        public readonly bool ghost;
        public readonly Model model;
        public Setup setup{get;private set;}
        public BodyFit fit{get;private set;}
        public CarPose pose{get;private set;}
        public bool Cockpit{get;private set;}
        public bool LowBeam{get;private set;}
        public float Beam{get;private set;}
        float lampTravel;
        public Transform wing,lip,blade;
        // Dimensions in axle coordinates. Read before LOD selection so
        // a distant substitute never changes the contact footprint.
        internal Vector2 lipReach;
        // The roof in the catalogue excludes antennas and bolted-on aero.
        // Cache upper supports once, before any distance-dependent swaps.
        // The shutter uses only the fitted parts. Neither width nor the
        // lower edge of the motion volume changes when adding a rear wing.
        float fixedTop,hardtopHeight,stockTop,spoilerTop,bladeTop;
        internal Bounds MotionBounds{get;private set;}
        public Vector3 SeatPoint(Viewpoint mode){
            // Measurements use car-local space. Preserve the driver's side
            // of the donor interior. The Spider's bulkhead is just behind the seats.
            float side=model.driverX;
            // A single-seat prototype has a fixed on-board mount. Keep the
            // lens just under the central intake and ahead of the bulkhead.
            if(!model.hasPassenger&&mode==Viewpoint.Centre)return hull.TransformPoint(-.058f,model.eye+.046f,.364f);
            if(mode==Viewpoint.Passenger&&model.hasPassenger)return hull.TransformPoint(-side,model.eye-.006f,model.seat+(setup.car==3?.142f:-.064f));
            if(mode==Viewpoint.Centre)return hull.TransformPoint(-side*.138f,model.eye+.031f,model.seat-(setup.car==3?.174f:.331f));
            return hull.TransformPoint(side,model.eye,model.seat);
        }
        internal readonly MirrorLayout mirrors;
        public RoadCar(Transform parent,Setup t,bool owned=true,bool ghost=false,float headlight=.1f)
        {
            this.ghost=ghost;
            setup=t.Copy();model=Model.All[t.car];
            materials=new CoachPaint(t,ghost,headlight);
            layer=owned?VFX.Own:VFX.Cars;
            root=VFX.Group(model.name,parent,layer);
            hull=VFX.Group("Chassis",root.transform,layer).transform;
            var data=VFX.Package(model.file);
            mirrors=MirrorLayout.For(data);
            MeshFilter fixedLens=null;
            if(!ghost)glazing=new Glazing(t.car);
            for(int i=0;i<4;i++){
                hubs[i]=VFX.Group("Upright "+i,root.transform,layer).transform;
                rollers[i]=VFX.Group("Axle "+i,hubs[i],layer).transform;
            }
            foreach(var p in data.parts){
                if(p.surface=="Telemetry"){
                    if(!ghost){
                        readout=VFX.Paint("Telemetry");
                        readout.SetTexture("_Numbers",LightingRig.Numbers);
                        var panel=VFX.Draw(hull,p.name,p.mesh,readout,layer,false,false).transform;
                        panel.localPosition=p.pivot;
                        if(p.name.StartsWith("Steering ",StringComparison.Ordinal))steering.Add(panel);
                    }
                    continue;
                }
                if(p.surface=="SweepA"||p.surface=="SweepB"){
                    if(!ghost){
                        var blade=p.surface=="SweepA"?glazing.left:glazing.right;
                        var r=VFX.Draw(hull,p.name,p.mesh,blade,layer,false);
                        r.localBounds=new Bounds(new Vector3(0,1,.63f),new Vector3(1.96f,1.15f,1.9f));
                    }
                    continue;
                }
                bool wheel=p.name.StartsWith("OEM",StringComparison.Ordinal);
                if(p.name=="Roundel")continue;
                if(ghost&&(p.surface.StartsWith("Interior",StringComparison.Ordinal)||p.name=="Cabin"||p.name=="Instruments"||p.name=="Mirror"))continue;
                if(wheel){
                    int k=p.name[3]-'0';
                    var trs=Make(p,FixedBrake(p)?hubs[k]:rollers[k]);
                    RegisterTyre(trs,p,k,false);
                    if(!ghost&&IsDisc(p))RegisterRotor(trs,k,false);
                    fromWorks.Add(trs.gameObject);
                    continue;
                }
                var tr=Make(p,hull);
                // The factory #54 boards are a separate mesh. The #69 team
                // wrap already carries its own race numbers on the body.
                if(p.surface=="Badges@FerrariGT3_7")factoryNumber=tr.gameObject;
                if(!ghost&&ImportedTag(model.file,p))importedTags.Add(tr.gameObject);
                tr.localPosition=p.pivot;
                float top=p.mesh.bounds.max.y+p.pivot.y;
                bool roof=p.name.StartsWith("Hardtop ",StringComparison.Ordinal);
                if(roof){hardtop.Add(tr.gameObject);hardtopHeight=Mathf.Max(hardtopHeight,top);}
                if(p.surface=="Glass")glazing?.Bind(tr.GetComponent<MeshRenderer>());
                if(p.name.StartsWith("Steering",StringComparison.Ordinal))steering.Add(tr);
                if(p.name.StartsWith("Lift",StringComparison.Ordinal))lamps.Add(tr);
                if(p.name.StartsWith("Shell Low",StringComparison.Ordinal))fixedLens=tr.GetComponent<MeshFilter>();
                bool stock=p.surface=="Factory"||p.surface.StartsWith("Factory@",StringComparison.Ordinal)||p.surface=="FactoryBase"||p.surface=="StopBar"||p.name=="Wing badge";
                if(stock){extra.Add(tr);stockTop=Mathf.Max(stockTop,top);}
                else if(!roof&&p.name!="Spoiler"&&p.name!="Blade")fixedTop=Mathf.Max(fixedTop,top);
                switch(p.name){
                    case "Spoiler":wing=tr;spoilerTop=top;break;
                    case "Blade":blade=tr;bladeTop=top;break;
                    case "Splitter":
                        lip=tr;
                        Bounds sk=p.mesh.bounds;
                        lipReach=new Vector2(Mathf.Max(Mathf.Abs(sk.min.x+p.pivot.x),Mathf.Abs(sk.max.x+p.pivot.x)),
                            sk.max.z+p.pivot.z);
                        break;
                    case "SpeedNeedle":needles[0]=tr;break;
                    case "RevNeedle":needles[1]=tr;break;
                    case "FuelNeedle":needles[2]=tr;break;
                    case "BoostNeedle":needles[3]=tr;break;
                    case "LapNeedle":needles[4]=tr;break;
                }
            }
            if(!ghost){
                CompleteHubs();
                MountEmblems(fixedLens);
                // The fitted arch belongs to the body, not the removable
                // rotating assembly. Both showroom mirrors and road cameras
                // see the same recessed, opaque underbody.
                foreach(var part in VFX.Package("Wheelhouses").parts){
                    if(part.name!=model.file)continue;
                    wheelhouse=VFX.Draw(hull,"Wheel wells and floor",part.mesh,materials.Get("Bottom"),layer,false);
                    // The 499P and 963 have open aero channels at both axles.
                    // The generic liner would protrude through their original shells.
                    wheelhouse.enabled=model.file is not ("Ferrari499P" or "Porsche963");
                    break;
                }
                ambient=VFX.Paint("Veil",2);ambient.SetFloat("_Strength",.921f);ambient.renderQueue=2470;
                patch=VFX.Paint("Veil",6);patch.SetFloat("_Strength",.964f);patch.renderQueue=2471;
                plane=VFX.Rectangle();
                shadow=VFX.Draw(root.transform,"Floor occlusion",plane,ambient,VFX.Effects,false,false).transform;
                shadow.localScale=new Vector3(model.width*1.59f,1,model.length*1.281f);
                for(int i=0;i<4;i++){
                    tyreShade[i]=VFX.Draw(root.transform,"Contact",plane,patch,VFX.Effects,false,false).transform;
                    tyreShade[i].localScale=new Vector3((i<2?model.widthF:model.widthR)*2.348f,1,.707f);
                }
            }
            Fit(t);Pose(CarPose.Static(model));
            LowBeam=headlight>.5f;lampTravel=-1;
            MoveLights(0);
        }
        Transform Make(Part p,Transform where){
            bool solid=p.surface!="Glass"&&p.surface!="Clear"&&p.surface!="ClearRed"&&p.surface!="Mirror";
            bool cast=solid&&!ghost&&p.surface!="Interior"&&p.surface!="Dials"&&p.surface!="Badges";
            string finish=p.surface;
            if(finish=="Metal"){
                if(p.name.StartsWith("Exhaust",StringComparison.Ordinal))finish="Exhaust";
                else if(p.name=="Rotor"||p.name.EndsWith(" Rotor",StringComparison.Ordinal)||
                    p.name.StartsWith("OEM",StringComparison.Ordinal)&&IsDisc(p))finish="Disc";
            }
            var material=materials.Get(finish);
            if(p.surface.StartsWith("Low",StringComparison.Ordinal))material.SetFloat("_Socket",p.pivot.y);
            var piece=VFX.Draw(where,p.name,p.mesh,material,layer,cast);
            if(CoachPaint.Reflective(material.GetVector("_Mat").x))specular.Add(piece);
            return piece.transform;
        }
        // The texture binding is appended to the material name. It changes
        // the finish, never the part's parent or rotation axis.
        static bool FixedBrake(Part p)=>p.surface=="Caliper"||p.surface=="FixedBobbins"||
            p.surface.StartsWith("Caliper@",StringComparison.Ordinal)||p.surface.StartsWith("FixedBobbins@",StringComparison.Ordinal)||
            p.name=="Caliper"||p.name.EndsWith(" Caliper",StringComparison.Ordinal);
        // Keep four mesh filters for the mounted rims, never one
        // renderer per possible menu choice. Discs and hubs stay attached.
        MeshFilter[] rimCentres;
        Mesh[,] designs;
        Mesh mounted;
        void FitForging(int band){
            if(rimCentres==null||setup.rims<=0)return;
            var face=designs[setup.rims-1,Mathf.Max(0,band-1)];
            if(ReferenceEquals(mounted,face))return;
            mounted=face;
            for(int i=0;i<4;i++)rimCentres[i].sharedMesh=face;
        }
        void Forged(){
            var kit=VFX.Package("Wheel");
            rimCentres=new MeshFilter[4];
            designs=new Mesh[WheelDesign.All.Length-1,3];
            foreach(var p in kit.parts){
                if(!p.name.StartsWith("Rim",StringComparison.Ordinal))continue;
                int level=p.name.EndsWith("Field",StringComparison.Ordinal)?2:p.name.EndsWith("Tour",StringComparison.Ordinal)?1:0;
                int index=int.Parse(p.name.Substring(3,p.name.Length-3-(level==2?5:level==1?4:0)));
                designs[index,level]=p.mesh;
            }
            for(int j=0;j<designs.GetLength(0);j++)for(int l=0;l<3;l++)
                if(!designs[j,l])throw new InvalidOperationException("Missing wheel centre "+j+" LOD "+l);
            for(int i=0;i<4;i++){
                float w=(i<2?model.widthF:model.widthR)/.248f,r=(i<2?model.radiusF:model.radiusR)/.334f;
                foreach(var p in kit.parts){
                    if(p.name.StartsWith("Rim",StringComparison.Ordinal)&&p.name!="Rim0")continue;
                    // This legacy plate embossed a fixed four-groove tyre
                    // even on slicks. The rubber now carries its own tread.
                    if(p.name=="Sidewall"&&!ghost)continue;
                    var tr=Make(p,FixedBrake(p)?hubs[i]:rollers[i]);
                    RegisterTyre(tr,p,i,true);
                    if(p.name=="Rim0")rimCentres[i]=tr.GetComponent<MeshFilter>();
                    tr.localScale=new Vector3(i%2==0?-w:w,r,r);
                    if(!ghost&&p.name=="Rotor")RegisterRotor(tr,i,true);
                    spokes.Add(tr);
                }
            }
        }
        public void Fit(Setup t)
        {
            setup=t.Copy();setup.NormaliseBody();setup.NormaliseDesign();fit=new BodyFit(setup);materials.Finish(setup);
            if(shadow)shadow.localScale=new Vector3(fit.width*1.59f,1,model.length*1.281f);
            for(int i=0;i<4;i++){
                float width=i<2?fit.widthF:fit.widthR;
                hubs[i].localScale=new Vector3(width/(i<2?model.widthF:model.widthR),1,1);
                if(tyreShade[i])tyreShade[i].localScale=new Vector3(width*2.348f,1,.707f);
            }
            float highest=Mathf.Max(fixedTop,t.wing==2?bladeTop:t.wing==1?spoilerTop:stockTop);
            if(t.Hardtop)highest=Mathf.Max(highest,hardtopHeight);
            float ceiling=Mathf.Max(model.height+.125f,highest+.018f);
            MotionBounds=new Bounds(new Vector3(0,.5f*(ceiling-.003f),model.BumperBias),
                                    new Vector3(fit.width+.348f,ceiling+.003f,model.length+.326f));
            if(wing)wing.gameObject.SetActive(t.wing==1);
            if(blade)blade.gameObject.SetActive(t.wing==2);
            FitLowerParts();
            foreach(var piece in extra)piece.gameObject.SetActive(t.wing==0);
            if(factoryNumber)factoryNumber.SetActive(!t.Team69);
            foreach(var part in hardtop)part.SetActive(t.Hardtop);
            foreach(var part in fromWorks)part.SetActive(t.rims==0);
            if(t.rims!=0&&spokes.Count==0)Forged();
            if(setup.rims!=0)FitForging(applied.wheel);
            foreach(var part in spokes)part.gameObject.SetActive(setup.rims!=0);
            mountedCompound=-1;DressTyres(setup.tyre);
        }
        internal bool Traced{get;private set;}
        bool hitMap;
        public void Rays(bool on,bool hits=false){
            if(Traced==on&&hitMap==hits)return;
            Traced=on;hitMap=hits;materials.Rays(on,hits);
        }
        public void SeatDriver(DriverCard profile=null){
            if(driver!=null||steering.Count==0||ghost)return;
            driver=new RacingDriver(hull,steering[0].localPosition,setup.car,materials,layer,profile);
            driver.Cockpit(driverEye);Pose(pose);
        }
        public void ToggleLights()=>LowBeam=!LowBeam;
        public void MoveLights(float dt){
            float goal=LowBeam?1:0;
            if(lampTravel==goal)return;
            ApplyLights(dt<=0||lampTravel<0?goal:Mathf.MoveTowards(lampTravel,goal,dt*HeadlampLinkage.Speed(setup.car)));
        }
        public Vector3 HeadlampCenter(Vector3 deployed){
            if(lamps.Count==0||lampTravel>=.999f)return deployed;
            // The photometric position is surveyed with the bucket open.
            // Rotate it about the same hinge as the cover and reflector.
            var pivot=lamps[0].localPosition;
            float degrees=setup.car<MotorPool.First?31:MotorPool.Raise[setup.car-MotorPool.First];
            float angle=degrees*(1-HeadlampLinkage.Angle(setup.car,lampTravel));
            return pivot+Quaternion.Euler(angle,0,0)*(deployed-pivot);
        }
        void ApplyLights(float position){
            if(lampTravel==position)return;
            lampTravel=position;
            if(retainer)retainer.enabled=applied.trim<3&&position>.02f;
            float travel=HeadlampLinkage.Angle(setup.car,lampTravel);
            float degrees=setup.car<MotorPool.First?31:MotorPool.Raise[setup.car-MotorPool.First];
            var spin=Quaternion.Euler(-degrees*travel,0,0);
            for(int i=0;i<lamps.Count;i++)lamps[i].localRotation=spin;
            Beam=lamps.Count>0?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.789f,.995f,lampTravel)):travel;
            materials.Headlight(Beam);
        }
        bool driverEye;
        public void Inside(bool inside,bool driverSeat=true){
            bool hide=inside&&driverSeat;
            if(driverEye!=hide){driverEye=hide;driver?.Cockpit(hide);}
            if(inside==Cockpit)return;
            Cockpit=inside;materials.Windscreen(inside);GlassView(false);
        }
        public void Pose(CarPose p){
            pose=p;
            DressTyres(p.fittedTyre>0?p.fittedTyre-1:setup.tyre);
            if(p.recordedLamps)ApplyLights(p.lampTravel);
            materials.Water(p);
            glazing?.Water(p.screenWater,p.wiperRate,p.wetFeed,p.speed);
            float drop=setup.MeanRide*.001f;
            Vector3 pos=p.center+Vector3.up*(drop+.144f*p.lift);
            float rake=(setup.ride-setup.RearRide)*.001f/model.wheelbase;
            hull.SetPositionAndRotation(pos,VFX.Attitude(p.yaw,p.pitch+rake,p.roll));
            var right=p.Right;var fwd=p.Forward;
            float baseH=(p.heights.x+p.heights.y+p.heights.z+p.heights.w)*.25f-.5f*(model.radiusF+model.radiusR);
            float tiltF=(p.heights.y-p.heights.x)/fit.trackF,tiltR=(p.heights.w-p.heights.z)/fit.trackR;
            float slope=((p.heights.x+p.heights.y-p.heights.z-p.heights.w)*.5f+model.radiusR-model.radiusF)/model.wheelbase;
            var ground=VFX.Attitude(p.yaw,slope,(tiltF+tiltR)*.5f);
            Vector3 axle=ground*Vector3.right;
            Vector3 normal=ground*Vector3.up;
            groundGrade=new Vector3((tiltF+tiltR)*.5f,slope,baseH);
            if(shadow&&!surfaceContact){
                var mid=p.center+fwd*model.BumperBias;
                mid.y=baseH+.018f+slope*model.BumperBias;
                shadow.SetPositionAndRotation(mid,ground);
                if(p.lift>0||wasRaised){
                    patch.SetFloat("_Strength",.964f-.716f*p.lift);
                    ambient.SetFloat("_Strength",.921f-.243f*p.lift);
                    wasRaised=p.lift>0;
                }
            }
            for(int i=0;i<4;i++){
                bool front=i<2;int dir=i%2==0?-1:1;
                var h=hubs[i];
                if(!ghost)RotorColour(i,p.rotor[i]);
                float x=.5f*dir*(front?fit.trackF:fit.trackR);
                // The horizontal tyre span contracts on steep banking.
                // Lift the hub along the road normal, preserving the
                // contact patch and shadow at the measured road height.
                float radius=front?model.radiusF:model.radiusR;
                float tilt=front?tiltF:tiltR;
                Vector3 footprint=p.center+axle*x+fwd*(model.wheelbase*(front?.5f:-.5f));
                footprint.y=p.heights[i]-radius+tilt*x*(Vector3.Dot(axle,right)-1);
                Vector3 hub=footprint+normal*(radius+.096f*p.lift);
                float camber=(front?setup.camberF:setup.camberR)*.1f+p.travel[i]*13f;
                float rotation=(Mathf.Atan(p.roll)*.55f+Mathf.Atan(tilt)*.45f-Mathf.Atan((tiltF+tiltR)*.5f))*Mathf.Rad2Deg+camber*dir;
                var turn=Quaternion.AngleAxis(p.wheelTurn[i]*Mathf.Rad2Deg,Vector3.up);
                h.SetPositionAndRotation(hub,ground*turn*Quaternion.AngleAxis(rotation,Vector3.forward));
                rollers[i].localRotation=Quaternion.AngleAxis(p.wheelSpin[i]*Mathf.Rad2Deg,Vector3.right);
                if(hubRotation[i])hubRotation[i].localRotation=rollers[i].localRotation;
                var tangent=ground*(turn*Vector3.forward);
                sole[i]=new Vector4(footprint.x,footprint.z,tangent.x,tangent.z);
                if(!surfaceContact&&tyreShade[i]){
                    tyreShade[i].SetPositionAndRotation(footprint+normal*.0105f,ground*turn);
                }
            }
            if(p.gear>=0){
                float angle=-(p.steer+p.handwheelOffset)*13.3f*Mathf.Rad2Deg;
                var axis=RacingDriver.SteeringAxis(setup.car);
                if(level<2)driver?.Pose(p,angle);
                for(int j=0;j<steering.Count;j++)steering[j].localRotation=Quaternion.AngleAxis(angle,axis);
                void Angle(int index,float value){
                    if(needles[index])needles[index].localRotation=Quaternion.AngleAxis(133-266*Mathf.Clamp01(value),Vector3.forward);
                }
                Angle(0,p.speed*3.6f/(setup.car<speedRange.Length?speedRange[setup.car]:MotorPool.MaxSpeed[setup.car-MotorPool.First]));
                Angle(1,p.rpm/(setup.car<rpmRange.Length?rpmRange[setup.car]:MotorPool.MaxRPM[setup.car-MotorPool.First]));
                Angle(2,p.fuelFraction);
                Angle(3,p.boost);
                if(needles[4])needles[4].localRotation=Quaternion.AngleAxis(-6*p.lapClock,Vector3.forward);
            }
            if(readout&&level<2){
                float scale=model.sequential?model.limit:setup.car<rpmRange.Length?rpmRange[setup.car]:MotorPool.MaxRPM[setup.car-MotorPool.First];
                if(model.PrototypeERS||model.file=="Mazda787B")scale=model.limit+110*setup.ecu;
                readout.SetVector(dataKey,new Vector4(model.sequential?p.energy:p.boost,p.throttle,p.rpm/scale,p.speed*3.6f));
                readout.SetVector(activeKey,new Vector4(p.rpm>=20||model.Direct&&driver!=null?1:0,p.gear,p.fuelFraction,setup.car));
            }
            materials.Lights(p.stopLight,p.gear==0&&model.HasReversingLamp);
        }
        public void Dispose(){
            root.SetActive(false);VFX.Drop(root);glazing?.Dispose();materials.Dispose();
            VFX.Drop(lowerAssembly);VFX.Drop(panelMesh);VFX.Drop(imprint);
            VFX.Drop(ambient);VFX.Drop(patch);VFX.Drop(plane);VFX.Drop(readout);
        }
    }
}
