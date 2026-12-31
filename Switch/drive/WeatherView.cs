using System;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using SimGT;

namespace SimGT
{
    // Scalar operations used by the common Sunlight model outside Unity.
    internal static class NxScalar
    {
        internal const float Deg2Rad=SMath.Rad;
        internal static float Atan2(float y,float x)=>MathF.Atan2(y,x);
        internal static float Sin(float x)=>MathF.Sin(x);
        internal static float Cos(float x)=>MathF.Cos(x);
        internal static float Clamp01(float x)=>SMath.Sat(x);
        internal static float Pow(float x,float n)=>MathF.Pow(x,n);
        internal static float Lerp(float a,float b,float r)=>SMath.Lerp(a,b,SMath.Sat(r));
        internal static int Min(int a,int b)=>Math.Min(a,b);
        internal static float Min(float a,float b)=>MathF.Min(a,b);
    }
}

// Radiance/Air and Radiance/Light have the same layout read by Atmosphere
// and Photometry. Only the lookup texture and a single cloud layer live on GPU.
internal static unsafe class WeatherView
{
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern int drive_sky(int n,int m,int k,byte* air,byte* front);
    [DllImport(Native)] static extern int drive_night(int course,byte* bank,int count);
    static int loaded=-1;
    static readonly Vector3[] direct,up;
    static readonly Vector2[] sites=new Vector2[6];
    static readonly int n,m,k,offset;
    static WeatherView(){
        using var stream=typeof(WeatherView).Assembly.GetManifestResourceStream("Air");
        using var a=new BinaryReader(stream);
        n=a.ReadInt32();m=a.ReadInt32();k=a.ReadInt32();
        if(n!=192 || m!=96 || k!=24)throw new InvalidDataException("Atmosphere dimensions");
        direct=new Vector3[k*2];up=new Vector3[k*2];
        for(int i=0;i<2*k;i++){
            a.ReadSingle();
            direct[i]=new Vector3(a.ReadSingle(),a.ReadSingle(),a.ReadSingle());
            up[i]=new Vector3(a.ReadSingle(),a.ReadSingle(),a.ReadSingle());
        }
        offset=checked((int)stream.Position);
        if(stream.Length-offset!=n*m*k*16)throw new InvalidDataException("Sky table");
        using var b=new BinaryReader(new MemoryStream(Drive.Data("Light")));
        for(int j=0;j<3;j++){
            b.BaseStream.Position+=5*4;
            for(int i=0;i<2;i++){
                float x=b.ReadSingle();b.ReadSingle();
                sites[j*2+i]=new Vector2(x,b.ReadSingle());
                b.BaseStream.Position+=(1+9*3)*4;
            }
        }
    }
    internal static void Upload(){
        byte[] air=Drive.Data("Air"),front=Drive.Data("Front");
        if(front.Length!=1024*1024*4)throw new InvalidDataException("Weather front");
        fixed(byte* a=air,b=front)
            if(drive_sky(n,m,k,a+offset,b)==0)throw new InvalidOperationException("Weather upload");
    }
    internal static void Prepare(int course,Sky sky,DayPart period){
        if(loaded==course || (sky==Sky.Day && period==DayPart.Noon && Tracks.Code[course]!="TK"))return;
        string key=Tracks.Code[course] switch {"NG" or "NN" or "NE"=>"NG",var code=>code};
        byte[] bank=Drive.Data(key+"Night");
        fixed(byte* p=bank)
            if(drive_night(course,p,bank.Length)==0)throw new InvalidDataException("Night field "+key);
        loaded=course;
    }
    static void Put(float* output,Vector3 colour){
        output[0]=colour.X;output[1]=colour.Y;output[2]=colour.Z;
    }
    internal static void Write(Session run,int course,float* q){
        q[0]=(int)run.sky;q[1]=(int)run.period;q[2]=Weather.LocalHour(run.period,run.time);
        q[3]=run.LightsAt(run.player)?1:0;
        q[31]=run.sky==Sky.Day && run.period==DayPart.Noon && Tracks.Code[course]!="TK"?0:1;
        if(q[31]==0)return;
        var e=run.player;
        var v=e.car;
        var w=Weather.At(run.sky,run.time,Tracks.Japan(course),run.period,v.position.x,v.position.z);
        var site=sites[Weather.Texture(run.sky,run.period)*2+Tracks.LightSite(course)];
        Put(q+4,Sunlight.Direction(w,site.X,site.Y));q[7]=w.night;
        Sunlight.Evaluate(w,direct,up,out var beam,out var dome,out int row,out float blend,out float gain);
        Put(q+8,beam);q[11]=w.evening;
        Put(q+12,dome);q[15]=w.overcast;
        q[16]=row;q[17]=blend;q[18]=w.haze;q[19]=gain;
        q[20]=w.windX;q[21]=w.windZ;q[22]=w.ceiling;q[23]=w.thickness;
        q[24]=w.cloud;q[25]=w.shower;q[26]=v.rain;q[27]=w.heavy;
        // Same dimmer schedule as NightRig.Dim.
        q[28]=MathF.Max(w.night,MathF.Max(.83f*w.heavy,.416f*SMath.Sat((8.5f-w.altitude)/4.9f)));
        q[29]=v.flood;q[30]=1-run.road.Roof(v.s,e.Guided);
        if(run.road.code=="TK"){
            // Original LightingRig.AdvanceSky, preset 2. Preserve a
            // positive activation flag; on Tokyo its value is extinction
            // per metre, not a fog factor per squared metre.
            float rainAir=SMath.Smooth(MathF.Max(w.shower,SMath.Sat((w.overcast-.41f)/.555f)));
            float fine=(1-w.night)*(1-w.evening)*SMath.Sat((.527f-w.cloud)*3.18f);
            float density=.000294f+.000381f*w.haze+.00013f*w.evening+.00025f*w.night;
            density+=.00062f*w.shower+.00109f*w.heavy;
            density*=1-.131f*fine;
            density+=.00212f*w.shower+.00211f*w.heavy+.0001f*w.shower*w.night;
            density*=1+w.airMass*SMath.Lerp(.259f,.166f,rainAir);
            q[31]=MathF.Max(.00001f,density);
        }
    }
}
