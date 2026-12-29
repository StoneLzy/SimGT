using UnityEngine;

namespace SimGT
{
    // The two reflector positions in each pair are mirrored about the
    // longitudinal axis. The beam tilts with the sprung mass under braking.
    public sealed class VehicleLights : System.IDisposable
    {
        static readonly Vector3[] low={
            new(.593f,.671f,1.802f),new(.516f,.589f,1.983f),
            new(.581f,.626f,2.048f),new(.677f,.597f,2.029f),
            new(.607f,.660f,1.792f),new(.682f,.679f,2.016f)
        };
        // Outer glass at the left/right optical axes, in millimetres from
        // the chassis datum. An enclosed projector may be 14 cm inside.
        // The external light path starts at the cover, not the inner cup.
        // Tests/LampPorts.py checks these against the full geometry.
        static readonly ushort[] exitZ={
            1795,1952,2056,2120,1766,2005,1947,1711,1901,1914,1971,1900,1456,
            1812,1995,1619,1846,2069,1776,1955,1856,1798,1678,1842,1882,1776,
            1858,1997,1936,2165,1989,2069,1986,2362,1864,1770,1871,1662,1952,
            2043,1879,1876,1955,1868,2031,2082,1976,1934,2040,1957,2020,1783,1922,1939,1879,1821,
            1926,1968,2006,1995,2038,2177,2512,1851,1638,1551,1996
        };
        internal static Vector3 Projector(int id){
            int j=id-MotorPool.First;
            var centre=j<0?low[id]:new Vector3(MotorPool.BeamX[j],MotorPool.BeamY[j],MotorPool.BeamZ[j]);
            if(id<exitZ.Length)centre.z=exitZ[id]*.001f;
            return centre;
        }
        // Extent of the lit window, in metres relative to the road beam.
        // XY are half sizes. A negative X identifies a rectangular lens.
        // ZW shift the centroid for lamps with several illuminated bowls.
        // Keep unpowered main beams and indicators outside this envelope.
        internal static Vector4 LitWindow(int id){
            int j=id-MotorPool.First;
            if(j<0)return id switch{
                0=>new(-.094f,.051f,0,0),1=>new(-.112f,.069f,0,0),
                2=>new(-.093f,.049f,0,0),3=>new(.081f,.058f,0,0),
                4=>new(.097f,.097f,0,0),_=>new(.073f,.055f,0,0)
            };
            float w=MotorPool.BeamW[j],h=MotorPool.BeamH[j];
            // Match the banks in Projector.cginc. Values below correspond
            // to emitting elements, not to the bounding box of the fairing.
            return id switch{
                17=>new(-.113f,.152f,.041f,.004f),
                18=>new(.101f,.096f,0,0),
                22=>new(.080f,.074f,0,0),
                31=>new(.081f,.077f,0,0),
                33=>new(-.112f,.151f,-.013f,-.002f),
                34=>new(-.139f,.050f,-.011f,.006f),
                42=>new(-.065f,.044f,.031f,.010f),
                43=>new(-.110f,.066f,.001f,.001f),
                44=>new(-.122f,.033f,0,0),
                45=>new(-.140f,.037f,-.101f,-.011f),
                47=>new(-.091f,.042f,0,0),
                48=>new(-.106f,.043f,.061f,.016f),
                49=>new(-.053f,.033f,.026f,.008f),
                52=>new(-.106f,.024f,-.073f,-.011f),
                55=>new(-.0483f,.0305f,-.0009f,.0013f),
                60=>new(-.173f,.078f,.093f,0),
                61=>new(-.094f,.087f,-.014f,-.005f),
                62=>new(-.194f,.046f,.014f,-.014f),
                66=>new(-.059f,.033f,.032f,.006f),
                _=>new(MotorPool.Raise[j]>0&&id!=7||id==14||id==20?-w:w,h,0,0)
            };
        }
        static readonly Vector3[] stop={
            new(.524f,.724f,-2.035f),new(.653f,.874f,-1.812f),
            new(.562f,.844f,-2.222f),new(.769f,.855f,-1.881f),
            new(.574f,.516f,-2.014f),new(.636f,.891f,-2.182f)
        };
        internal static Vector3 BrakeCentre(int id){
            int j=id-MotorPool.First;
            return j<0?stop[id]:new Vector3(MotorPool.TailX[j],MotorPool.TailY[j],MotorPool.TailZ[j]);
        }
        readonly Vector4[] front=new Vector4[8],tail=new Vector4[8],heading=new Vector4[8],side=new Vector4[8],colour=new Vector4[8];
        readonly RoadCar[] owners=new RoadCar[8];
        // Two extra rows hold the small left/right fore-aft differences of
        // the moulded glass. The paired road pattern uses the centre plane.
        readonly Vector4[] ports=new Vector4[10];
        static readonly int portID=Shader.PropertyToID("_BeamPort");
        readonly Vector4[] windows=new Vector4[8];
        static readonly int windowID=Shader.PropertyToID("_BeamWindow");
        readonly Vector4[] shutters=new Vector4[16];
        static readonly int maskID=Shader.PropertyToID("_BeamObstacles");
        static readonly int headID=Shader.PropertyToID("_RoadLights");
        static readonly int stopID=Shader.PropertyToID("_RoadStops");
        static readonly int axisID=Shader.PropertyToID("_LightAxis");
        static readonly int sideID=Shader.PropertyToID("_LightAcross");
        static readonly int tintID=Shader.PropertyToID("_BeamColour");
        static readonly int countID=Shader.PropertyToID("_LightCount");
        static readonly int gridID=Shader.PropertyToID("_LightGrid");
        static readonly int binsID=Shader.PropertyToID("_LightCells");
        static readonly int originID=Shader.PropertyToID("_LightEye");
        const int cells=64;
        const float cell=2.5f, span=cell*cells, height=8;
        readonly byte[] bits=new byte[cells*cells];
        Texture2D sectors,distribution;
        static readonly int patternID=Shader.PropertyToID("_BeamPhotometry");
        // Continuous approximation to the angular spread of dipped beams.
        // Store two square-root intensity profiles, sampled on the tangent
        // plane, with additional resolution at the horizon. The profile is
        // authored for the game, it is not a measured factory lamp file.
        static Texture2D MakePattern(){
            const int w=224,h=144;
            var data=new byte[w*h*2];
            float Lobe(float u,float v)=>Mathf.Exp(-.69314718f*(u*u+v*v));
            for(int j=0;j<h;j++){
                float y=2*(j+.5f)/h-1;
                float down=y*.043f/(1-Mathf.Abs(y));
                float vertical=Mathf.InverseLerp(.486f,.296f,down)*Mathf.InverseLerp(-.033f,-.01f,down);
                for(int k=0;k<w;k++){
                    float x=((k+.5f)/w-.5f)*.94f;
                    float shoulder=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.003f,.091f,x));
                    float edge=.0098f-.0123f*shoulder;
                    float ac=Mathf.SmoothStep(0,1,Mathf.InverseLerp(edge-.0094f,edge+.0076f,down));
                    float spread=Lobe((x-.012f)/.184f,(down-.027f)/.043f);
                    float core=Lobe((x-.017f)/.073f,(down-.0198f)/.0158f);
                    float verge=Lobe((x-.092f)/.193f,(down-.034f)/.047f);
                    float pool=Lobe(x/.286f,(down-.069f)/.094f);
                    float fill=Lobe(x/.331f,(down-.14f)/.168f);
                    float weight=vertical*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.467f,.324f,Mathf.Abs(x)));
                    float a=weight*((.014f+.986f*ac)*(.543f*core+.344f*spread+.092f*verge)+
                        Mathf.Clamp01(down*33f+.284f)*(.041f*pool+.004f*fill));
                    float b=weight*((.011f+.989f*ac)*(.287f*core+.418f*spread+.076f*verge)+
                        Mathf.Clamp01(down*28f+.346f)*(.056f*pool+.006f*fill));
                    int o=2*(j*w+k);
                    data[o]=(byte)Mathf.RoundToInt(255*Mathf.Sqrt(Mathf.Clamp01(a)));
                    data[o+1]=(byte)Mathf.RoundToInt(255*Mathf.Sqrt(Mathf.Clamp01(b)));
                }
            }
            var map=new Texture2D(w,h,TextureFormat.RG16,false,true){
                name="Dipped beam angular distribution",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            map.SetPixelData(data,0);map.Apply(false,true);
            return map;
        }

        // Conservative projection of an emitter pair into the XZ plane.
        // Across a cell (and the whole vertical slab), bound the extreme
        // possible dot products. The actual falloff remains per fragment.
        void Mark(Vector3 origin,Vector3 lamp,Vector3 f,Vector3 s,int id,bool lowBeam){
            float longError=(Mathf.Abs(f.x)+Mathf.Abs(f.z))*(cell*.501f)+Mathf.Abs(f.y)*height+.012f;
            float sideError=(Mathf.Abs(s.x)+Mathf.Abs(s.z))*(cell*.501f)+Mathf.Abs(s.y)*height+.012f;
            float range=lowBeam?throwDistance:6.95f;
            float baseWidth=(lowBeam?heading[id].w+.33f:side[id].w+.52f)+sideError;
            float flare=lowBeam?.47f:1.20f;
            var local=lamp-origin;
            var up=Vector3.Cross(f,s);
            // The front projector has a vertical cut-off. Rear spill has
            // none. Bound its lateral projection over the same height slab.
            float radius=lowBeam?throwDistance*1.2f+3:12.5f+Mathf.Sqrt(up.x*up.x+up.z*up.z)*
                (Mathf.Abs(local.y)+height+12.5f)/Mathf.Max(.001f,Mathf.Abs(up.y));
            int x0=Mathf.Max(0,Mathf.FloorToInt((local.x-radius)/cell));
            int x1=Mathf.Min(cells-1,Mathf.FloorToInt((local.x+radius)/cell));
            int z0=Mathf.Max(0,Mathf.FloorToInt((local.z-radius)/cell));
            int z1=Mathf.Min(cells-1,Mathf.FloorToInt((local.z+radius)/cell));
            byte bit=(byte)(1<<id);
            for(int row=z0;row<=z1;row++){
                float dz=(row+.5f)*cell-local.z;
                float axial=f.z*dz-f.y*local.y;
                float lateral=s.z*dz-s.y*local.y;
                for(int col=x0;col<=x1;col++){
                    float dx=(col+.5f)*cell-local.x;
                    float z=f.x*dx+axial;
                    if(z< -longError||z>range+longError)continue;
                    if(Mathf.Abs(s.x*dx+lateral)>baseWidth+(z+longError)*flare)continue;
                    bits[row*cells+col]|=bit;
                }
            }
        }
        void Group(Vector3 eye,int method){
            if(!sectors)sectors=new Texture2D(cells,cells,TextureFormat.R8,false,true){
                name="Local lamp visibility",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            Vector3 a=new Vector3(eye.x-span*.5f,eye.y,eye.z-span*.5f);
            System.Array.Clear(bits,0,bits.Length);
            for(int i=0;i<count;i++){
                if(front[i].w>0)Mark(a,front[i],heading[i],side[i],i,true);
                Mark(a,tail[i],-(Vector3)heading[i],side[i],i,false);
            }
            sectors.SetPixelData(bits,0);sectors.Apply(false,false);
            Shader.SetGlobalTexture(binsID,sectors);
            Shader.SetGlobalVector(originID,eye);
            Shader.SetGlobalVector(gridID,new Vector4(1/span,height,method,(1<<count)-1));
        }
        // The air and the ground use the same live dipped-beam photometry,
        // wheel travel, cut-off side and occluding cars. No frame allocations.
        internal int Emitters=>count;
        internal void BindLighting(ComputeShader shader,int k){
            shader.SetInt("_Emitters",count);
            shader.SetVectorArray(headID,front);shader.SetVectorArray(stopID,tail);
            shader.SetVectorArray(axisID,heading);shader.SetVectorArray(sideID,side);
            shader.SetVectorArray(maskID,shutters);shader.SetVectorArray(tintID,colour);
            shader.SetVector(gridID,Shader.GetGlobalVector(gridID));
            shader.SetVector(originID,Shader.GetGlobalVector(originID));
            shader.SetTexture(k,binsID,sectors?sectors:Texture2D.blackTexture);
            shader.SetTexture(k,patternID,distribution?distribution:Texture2D.blackTexture);
        }
        public void Dispose(){if(sectors)VFX.Drop(sectors);if(distribution)VFX.Drop(distribution);}

        int count;
        float throwDistance=33;
        float dippedGain=1;
        internal bool HasLowBeam{get;private set;}
        bool broadcast;
        void Include(RoadCar car,Vector3 eye,int quality){
            if(car==null||count==8||!car.root||!car.root.activeInHierarchy||car.ghost)return;
            var pose=car.pose;
            bool reversing=pose.gear==0&&car.model.HasReversingLamp;
            if(car.Beam<=.001f&&pose.stopLight<.01f&&!reversing)return;
            float range=(pose.center-eye).sqrMagnitude;
            float far=Mathf.Lerp(quality>=2?65:34,149,(throwDistance-33)/73);
            if(!broadcast&&range>=far*far)return;
            float power=broadcast?1:Mathf.Clamp01((far-Mathf.Sqrt(range))*.108f);
            power*=1-car.passage;
            int id=car.setup.car;
            int j=id-MotorPool.First;
            var head=Projector(id);
            var brake=BrakeCentre(id);
            var tr=car.hull;
            var raised=head;
            head=car.HeadlampCenter(raised);
            float pitch=0;
            if(car.Beam>.001f&&car.Beam<.999f&&(id==0||j>=0&&MotorPool.Raise[j]>0)){
                Vector3 direction=car.HeadlampCenter(raised+Vector3.forward)-head;
                pitch=Mathf.Clamp(-direction.y/Mathf.Max(.1f,direction.z),0,.17f);
            }
            float aperture=j<0?id==0?.38f:.315f:
                Mathf.Clamp((MotorPool.BeamW[j]+MotorPool.BeamH[j])*2.55f,.228f,.491f);
            ports[count]=new Vector4(aperture,pitch,0,0);
            windows[count]=LitWindow(id);
            ports[8+(count>>2)][count&3]=id switch {32=>-.004f,39=>-.00176f,50=>.00712f,_=>0};
            var radiance=tr.TransformPoint(0,head.y,head.z);
            var backing=tr.TransformPoint(0,brake.y,brake.z);
            Vector4 f=tr.forward,s=tr.right;
            f.w=head.x;s.w=brake.x;
            heading[count]=f;side[count]=s;
            float bulb=j>=0?(MotorPool.Bulb[j]==0?.752f:1.061f):id switch{0=>.753f,1=>.782f,4=>.717f,5=>1.109f,3=>1.072f,_=>1};
            var light=new Vector4(radiance.x,radiance.y,radiance.z,power*car.Beam*bulb*dippedGain);
            HasLowBeam|=light.w>.001f;
            var rear=new Vector4(backing.x,backing.y,backing.z,power*(car.Beam*.062f+pose.stopLight*.76f));
            front[count]=light;tail[count]=rear;owners[count]=car;
            bool filament=j>=0?MotorPool.Bulb[j]==0:id==0||id==1||id==4;
            // The sign is handedness, the absolute value is colour.
            float hand=j>=0?(car.model.driverX>0?-1:1):id<=2?-1:1;
            colour[count]=new Vector4(hand*(id==34?1.278f:filament?1.236f:id==2?1.03f:.948f),filament?1:0,
                id==34?.214f:id==4?.615f:filament?.706f:id==2?.994f:1.144f,reversing?power:0);
            count++;
        }
        // Find the two most important silhouettes crossed by each projector
        // pair. Project the mask separately for each of the two lamp centres
        // in the shader, so staggered cars still let light between them.
        void Barriers(RoadCar[] field){
            for(int i=0;i<count;i++){
                int j=i*2;
                shutters[j]=shutters[j+1]=Vector4.zero;
                if(field==null||front[i].w<.001f)continue;
                Vector3 axis=heading[i],right=side[i],up=Vector3.Cross(axis,right);
                float first=1e4f,second=first;
                foreach(var car in field){
                    if(car==null||car==owners[i]||!car.root||car.ghost||car.passage>.38f)continue;
                    var pose=car.pose;var size=car.model;
                    Vector3 centre=pose.center+pose.Forward*size.BumperBias+Vector3.up*(size.height*.45f);
                    Vector3 ray=centre-(Vector3)front[i];
                    float along=Vector3.Dot(ray,axis),across=Vector3.Dot(ray,right);
                    if(along<1.7f||along>throwDistance||Mathf.Abs(across)>2.3f+along*.413f)continue;
                    if(Mathf.Abs(Vector3.Dot(ray,up))>size.height*.597f+along*.02f)continue;
                    float span=.485f*(Mathf.Abs(Vector3.Dot(right,pose.Forward))*size.length+
                        Mathf.Abs(Vector3.Dot(right,pose.Right))*size.width);
                    float score=along+5.1f*Mathf.Max(0,Mathf.Abs(across)-span);
                    float near=Mathf.Max(.041f,along-.475f*(Mathf.Abs(Vector3.Dot(axis,pose.Forward))*size.length+
                        Mathf.Abs(Vector3.Dot(axis,pose.Right))*size.width));
                    var obstacle=new Vector4(along,across,span,1/along);
                    if(score<first){
                        shutters[j+1]=shutters[j];second=first;
                        ports[i].w=ports[i].z;ports[i].z=near;
                        shutters[j]=obstacle;first=score;
                    }else if(score<second){shutters[j+1]=obstacle;second=score;ports[i].w=near;}
                }
            }
            Shader.SetGlobalVectorArray(maskID,shutters);
            Shader.SetGlobalVectorArray(portID,ports);
            Shader.SetGlobalVectorArray(windowID,windows);
        }
        internal float ProjectorReach{get;private set;}
        static readonly int projectorId=Shader.PropertyToID("_ProjectorReach");
        public void Upload(RoadCar subject,RoadCar[] field,Vector3 eye,Sky sky,bool workshop,int quality,int method,float night=0,bool longLens=false,float shower=-1,float evening=0){
            broadcast=longLens;
            // Keep sunset projection independent of the night sky and
            // street light controls. The light grid must cover the same
            // distance as the receiving surfaces, also during time lapse.
            float twilight=Mathf.Clamp01((evening-.34f*(1-night))/.66f);
            ProjectorReach=Mathf.Clamp01(night+.81f*twilight);
            Shader.SetGlobalFloat(projectorId,ProjectorReach);
            throwDistance=33+73*ProjectorReach;
            // Convert only the forward projector into the night exposure.
            // The covered lens, tail and stop lights keep their own outputs.
            // Water already returns a strong specular image at grazing angles.
            float dark=Mathf.SmoothStep(0,1,ProjectorReach);
            dippedGain=shower<0?1:1+dark*Mathf.Lerp(1.28f,.18f,Mathf.SmoothStep(0,1,shower));
            HasLowBeam=false;
            count=0;
            if((quality>0||ProjectorReach>.001f)&&!workshop){
                Include(subject,eye,quality);
                if(field!=null)
                    for(int j=0;j<field.Length;j++)
                        if(subject!=field[j])Include(field[j],eye,quality);
            }
            Shader.SetGlobalInt(countID,count);
            if(count==0)return;
            if(!distribution){
                distribution=MakePattern();
                Shader.SetGlobalTexture(patternID,distribution);
            }
            Barriers(field);
            if(method>0&&SystemInfo.SupportsTextureFormat(TextureFormat.R8))Group(eye,method);
            else Shader.SetGlobalVector(gridID,new Vector4(0,0,0,(1<<count)-1));
            Shader.SetGlobalVectorArray(headID,front);
            Shader.SetGlobalVectorArray(stopID,tail);
            Shader.SetGlobalVectorArray(axisID,heading);
            Shader.SetGlobalVectorArray(sideID,side);
            Shader.SetGlobalVectorArray(tintID,colour);
        }
    }
}
