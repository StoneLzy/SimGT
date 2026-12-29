using UnityEngine;
using System;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        const int EchoSize=196;
        Texture2D echoMap;
        readonly Color32[] echoPixels=new Color32[EchoSize*EchoSize];
        static readonly float[] Ranges={2000,5000,10000};
        static readonly string[] PredictionLabels={"现在","+30 s","+60 s","+120 s"};
        static readonly int[] PredictionDelta={0,30,60,120};
        static readonly Color[] Returns={
            VFX.Hex(0x276ddd),VFX.Hex(0x32c8fa),VFX.Hex(0x42efc2),
            VFX.Hex(0xece779),VFX.Hex(0xff9848),VFX.Hex(0xf54a43)};
        float lastEcho=-2,radarStamp=-2;
        int echoLevel;
        // A fixed radar graticule and amount-to-colour table. The old
        // per-refresh path performed tens of thousands of sRGB conversions
        // and evaluated five sine waves at almost identical coordinates.
        Color32[] echoPalette;
        byte[] echoTicks,echoAlpha;
        const int echoGrid=EchoSize/2+1;
        readonly float[] echoRain=new float[echoGrid*echoGrid];
        void BuildScope(){
            const float half=EchoSize*.5f;
            echoTicks=new byte[EchoSize*EchoSize];echoAlpha=new byte[EchoSize*EchoSize];
            echoPalette=new Color32[256*32];
            var baseCol=VFX.Hex(0x112033);
            for(int u=0;u<256;u++){
                float q=u*(2f/255);
                float z=Mathf.Clamp(1.94f*q+Mathf.Max(0,q-1)*2.36f,0,4.999f);
                int l=(int)z;
                float t=Smooth01((z-l)*1.81f-.41f);
                Color c=Color.Lerp(baseCol,Color.Lerp(Returns[l],Returns[l+1],t),.842f*Smooth01(q*7));
                for(int j=0;j<32;j++)echoPalette[(u<<5)+j]=Color.Lerp(c,frost,j/31f).linear;
            }
            for(int j=0;j<EchoSize;j++)for(int i=0;i<EchoSize;i++){
                float x=i-half+.5f,y=j-half+.5f;
                int k=j*EchoSize+i;
                float r=Mathf.Sqrt(x*x+y*y);
                float f=Mathf.Clamp01(half-r);
                float rim=Mathf.Clamp01(1.85f-Mathf.Abs(half-1.5f-r));
                float ring=Mathf.Clamp01(1.245f-Mathf.Abs(half*.5f-r));
                float hair=Mathf.Min(Mathf.Abs(x),Mathf.Abs(y))<1?(r>90?.91f:.18f):0;
                echoTicks[k]=(byte)Mathf.RoundToInt(31*Mathf.Max(Mathf.Max(rim*.568f,ring*.275f),hair));
                echoAlpha[k]=(byte)Mathf.RoundToInt(225*f);
            }
        }
        // North up. The overview and forecast sample the same moving system
        // as the contact patches. Keep the driver at the exact centre.
        void SweepMap(Vector2 ctr,float radius){
            if(!echoMap)echoMap=new Texture2D(EchoSize,EchoSize,TextureFormat.RGBA32,false){
                name="Rain radar",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            if(echoPalette==null)BuildScope();
            lastEcho=race.time;
            const int half=EchoSize/2;
            float scale=radius/(half-1);
            Sky sky=race.sky;
            bool moving=sky==Sky.Dynamic||sky==Sky.Storm;
            float amount=Weather.Rate(sky,lastEcho);
            if(moving){
                for(int j=0;j<echoGrid;j++){
                    float z=ctr.y+scale*(2*j-half+.5f);
                    for(int i=0;i<echoGrid;i++)
                        echoRain[j*echoGrid+i]=Weather.Rate(sky,lastEcho,ctr.x+scale*(2*i-half+.5f),z);
                }
            }
            for(int j=0;j<EchoSize;j++){
                for(int i=0;i<EchoSize;i++){
                    int k=j*EchoSize+i;
                    if(echoAlpha[k]==0){echoPixels[k]=default;continue;}
                    float q=amount;
                    if(moving){
                        int a=(j>>1)*echoGrid+(i>>1),b=a+echoGrid;
                        q=echoRain[a];
                        if((i&1)>0)q=(q+echoRain[a+1])*.5f;
                        if((j&1)>0)q=.5f*(q+((i&1)>0?(echoRain[b]+echoRain[b+1])*.5f:echoRain[b]));
                    }
                    int p=Mathf.Clamp((int)(q*127.5f+.5f),0,255);
                    var c=echoPalette[(p<<5)+echoTicks[k]];
                    // Empty air is transparent. Only the range marks
                    // and actual returns need the full radar contrast.
                    float strength=Mathf.Clamp01(Mathf.Max(echoTicks[k]*(1f/17),q*7));
                    c.a=(byte)Mathf.RoundToInt(echoAlpha[k]*(.16f+.84f*strength));echoPixels[k]=c;
                }
            }
            var samples=race.road.nodes;
            for(int pass=0;pass<2;pass++){
                int w=pass==0?2:1;
                for(int s=0;s<samples.Length;s+=9){
                    var p=samples[s].p;
                    float x=(p.x-ctr.x)/scale,z=(p.z-ctr.y)/scale;
                    if(x*x+z*z>(half-3)*(half-3))continue;
                    int u=(int)(x+half),v=(int)(z+half);
                    for(int a=-w;a<=w;a++)for(int b=-w;b<=w;b++)
                        if(a*a+b*b<=w*w)echoPixels[(v+a)*EchoSize+u+b]=pass==0?Shade(.684f):frost;
                }
            }
            echoMap.SetPixels32(echoPixels);echoMap.Apply(false);
        }
        static string LocalTime(float hour){
            int m=Mathf.FloorToInt(hour*60+.001f)%1440;
            return (m/60).ToString("D2")+":"+(m%60).ToString("D2");
        }
        static string NowCast(Weather w){
            if(w.rainfall>1.19f)return "Storm";
            if(w.rainfall>.37f)return "Rain";
            if(w.rainfall>.042f)return "Overcast";
            if(w.overcast>.584f||w.cloud>.47f)return "Cloud";
            if(w.night>.5f)return "Moon";
            if(w.evening>.6f)return "Sunset";
            return "Sun";
        }
        void WeatherHUD(Vehicle v,float x,float y){
            var p=v.Mid;
            var clock=plan.TimeOfDay;
            if(echoLevel==3){
                if(interfaceClock-radarStamp<2.25f){
                    Type("天气雷达已收起",x+106,y+128,320,53,18,pearl,Face.CN,Align.R);
                }
                return;
            }
            var radius=Ranges[echoLevel];
            if(!echoMap||Mathf.Abs(race.time-lastEcho)>=.22f||race.time<lastEcho||lastEcho<0)
                SweepMap(new Vector2(p.x,p.z),radius);
            float k=EaseOut((interfaceClock-radarStamp)/.265f);
            float r=108-7*(1-k);
            float cx=x+78,cy=y+119;
            Image(echoMap,cx-r,cy-r,2*r,2*r,Color.white);
            float phi=Mathf.Atan2(v.Forward.x,v.Forward.z)*Mathf.Rad2Deg;
            Dot(cx,cy,6.6f,nightInk);
            Stamp("Caret",cx,cy,22,honey,phi+180);
            Letter("N",cx-16,y-13,32,23,15,frost,Align.C);
            Letter((controls.withPad?"L3 + ↓":"M")+"    "+(radius/1000).ToString("0")+" km",x-19,y+225,195,29,15,k<1?honey:pearl,Align.C);
            float ux=x+220;
            string hour=LocalTime(Weather.LocalHour(clock,race.time));
            Type("天气预报",ux,y+5,94,36,18.5f,pearl,Face.Medium);
            Letter(hour,ux+81,y+5,123,36,18.4f,frost,Align.R);
            Box(ux,y+47,204,1,Snow(.37f));
            for(int j=0;j<4;j++){
                float u=ux+24+j*52;
                var w=Weather.At(race.sky,race.time+PredictionDelta[j],race.road.Temperate,clock,p.x,p.z);
                rig.outlook.Apply(race.sky,ref w);
                var c=w.heavy>.263f?sun:w.shower>.061f?ice:frost;
                string icon=NowCast(w);
                foreach(var axis in CircleInk)
                    Stamp(icon,u+axis.x*2.85f,y+76.75f+axis.y*2.85f,34,Shade(.29f));
                Stamp(icon,u-1.25f,y+76,34,Shade(.87f));Stamp(icon,u+1.25f,y+76,34,Shade(.87f));
                Stamp(icon,u,y+74.75f,34,Shade(.87f));Stamp(icon,u,y+77.25f,34,Shade(.87f));
                Stamp(icon,u,y+76,34,c);
                Type(PredictionLabels[j],u-28,y+95,56,24,15.1f,j==0?frost:cloud,j==0?Face.Medium:Face.Inter,Align.C);
            }
            float film=0;
            for(int j=0;j<4;j++)film+=v.wheels[j].contact.Saturation*.25f;
            var tyre=race.Forecast(Player,race.time+15,p.x,p.z);
            Type("路面积水",ux,y+128,91,32,16.4f,cloud,Face.Medium);
            Letter(Mathf.RoundToInt(film*100)+"%",ux+74,y+128,130,32,16.5f,frost,Align.R);
            HudTrack(ux,y+162,204,4);
            Box(ux,y+162,204*Mathf.Clamp01(film),4,film>.736f?ice:frost);
            Type("建议用胎",ux,y+176,91,32,16.4f,cloud,Face.Medium);
            Type(Tyres[(int)tyre],ux+74,y+176,130,32,17.2f,Compound.All[(int)tyre].rain?ice:pearl,Face.Medium,Align.R);
            for(int i=0;i<6;i++)Box(ux+i*34,y+219,32,3,A(Returns[i],.79f));
        }
    }
}
