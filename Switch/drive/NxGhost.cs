using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Globalization;

namespace SimGT
{
    // Platform adapters for the desktop's Recorder.cs. The 30 Hz sampling,
    // start crossing, storage format, lap timing and interpolation still live there.
    internal static class NXReplayMath {
        public static int Clamp(int n,int a,int b)=>Math.Clamp(n,a,b);
        public static float Clamp(float n,float a,float b)=>Math.Clamp(n,a,b);
        public static float Clamp01(float n)=>Math.Clamp(n,0,1);
        public static int Min(int a,int b)=>Math.Min(a,b);
        public static int Max(int a,int b)=>Math.Max(a,b);
        public static float Max(float a,float b)=>Math.Max(a,b);
        public static int FloorToInt(float n)=>(int)MathF.Floor(n);
        public static int RoundToInt(float n)=>(int)MathF.Round(n);
        public static float Cos(float n)=>MathF.Cos(n);
        public static float Sin(float n)=>MathF.Sin(n);
        public const float PI=MathF.PI;
        public static float SmoothStep(float a,float b,float n){n=Clamp01(n);return a+(b-a)*n*n*(3-2*n); }
        public static float InverseLerp(float a,float b,float n)=>a==b?0:Clamp01((n-a)/(b-a));
        public static float Lerp(float a,float b,float n)=>a+(b-a)*Clamp01(n);
    }
    public struct NXPose3 {
        public float x,y,z;
        public NXPose3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static NXPose3 operator+(NXPose3 a,NXPose3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
    }
    public struct NXQuad {
        float a,b,c,d;
        public float this[int i]{readonly get=>i==0?a:i==1?b:i==2?c:d;
            set{if(i==0)a=value;else if(i==1)b=value;else if(i==2)c=value;else d=value;}}
    }
    public struct CarPose {
        public NXPose3 center;
        public float yaw,pitch,roll,brake,stopLight,steer,lapClock;
        public NXQuad heights,wheelTurn,wheelSpin,wheelRate;
        public static CarPose Get(Entrant e){
            var v=e.car;var c=v.Mid;
            var p=new CarPose{center=new(c.x,v.height+v.pitch*v.bodyCenter,c.z),yaw=v.yaw,pitch=v.pitch,roll=v.roll,
                brake=Math.Max(v.brake,v.handbrake),stopLight=v.stopLight,steer=v.steer,lapClock=e.lapTime};
            for(int i=0;i<4;i++){var w=v.wheels[i];p.heights[i]=w.y+w.radius;p.wheelSpin[i]=w.angle;p.wheelTurn[i]=w.steer;p.wheelRate[i]=w.omega;}
            return p;
        }
        public static CarPose Interpolate(CarPose a,CarPose b,float t,float period=SMath.Step){
            float L(float x,float y)=>x+(y-x)*t;
            float A(float x,float y)=>x+SMath.WrapAngle(y-x)*t;
            var x=b.center.x-a.center.x;var y=b.center.y-a.center.y;var z=b.center.z-a.center.z;
            if(x*x+y*y+z*z>120)return b;
            var p=new CarPose{center=new(L(a.center.x,b.center.x),L(a.center.y,b.center.y),L(a.center.z,b.center.z)),
                yaw=A(a.yaw,b.yaw),pitch=A(a.pitch,b.pitch),roll=A(a.roll,b.roll),steer=L(a.steer,b.steer),
                brake=L(a.brake,b.brake),stopLight=L(a.stopLight,b.stopLight),lapClock=b.lapClock<a.lapClock?b.lapClock:L(a.lapClock,b.lapClock)};
            for(int i=0;i<4;i++){float travel=(a.wheelRate[i]+b.wheelRate[i])*.5f*period;
                p.wheelSpin[i]=a.wheelSpin[i]+(travel+SMath.WrapAngle(b.wheelSpin[i]-a.wheelSpin[i]-travel))*t;
                p.heights[i]=L(a.heights[i],b.heights[i]);p.wheelTurn[i]=L(a.wheelTurn[i],b.wheelTurn[i]);p.wheelRate[i]=L(a.wheelRate[i],b.wheelRate[i]);}
            return p;
        }
    }
    internal static class NXReplayLog {
        public static void LogWarning(string warning){
            NXGhostFile.Warning=warning;
#if !SWITCH_NX
            Console.Error.WriteLine(warning);
#endif
        }
    }
    internal static unsafe class NXGhostFile {
#if SWITCH_NX
        const string Native="__Internal";
#else
        const string Native="simdrive";
#endif
        [DllImport(Native)] static extern int drive_ghost_read(int key,byte* dst,int bytes);
        [DllImport(Native)] static extern int drive_ghost_save(int key,byte* src,int bytes);
        internal static string Warning;
        static MemoryStream pending;static string pendingName;
        static int Key(string name)=>int.Parse(name,CultureInfo.InvariantCulture);
        internal static bool Exists(string name)=>drive_ghost_read(Key(name),null,0)>0;
        internal static Stream OpenRead(string name){
            int key=Key(name),size=drive_ghost_read(key,null,0);
            if(size<24||size>2*1024*1024)throw new InvalidDataException("Invalid lap size");
            var b=new byte[size];fixed(byte* p=b)if(drive_ghost_read(key,p,size)!=size)throw new IOException("Failed to read lap");
            return new MemoryStream(b,false);
        }
        internal static Stream Create(string name){pendingName=name;pending=new MemoryStream();return pending;}
        internal static void Commit(string tmp,string to){
            if(pending==null||tmp!=to+".pending"||pendingName!=tmp)throw new IOException("No pending lap");
            var bytes=pending.ToArray();pending=null;pendingName=null;
            fixed(byte* p=bytes)if(drive_ghost_save(Key(to),p,bytes.Length)!=1)throw new IOException("Previous lap retained");
        }
    }
    public sealed partial class Pilot {
        public static bool Trial=>false;
        public static string GhostName(int car,int course,Sky sky,DayPart period=DayPart.Noon)=>
            Tracks.RecordIndex(car,course,Weather.Canonical(sky,period),period).ToString(CultureInfo.InvariantCulture);
        public static void Commit(string temp,string path)=>NXGhostFile.Commit(temp,path);
    }
}
