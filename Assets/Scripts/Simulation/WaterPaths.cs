using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Track the fraction of surface water dispersed by vehicles. Lateral
    // cells are 0.5 m, longitudinal cells are ~3.5 to 4 m. Raster density
    // is normalised by distance travelled, not the screen refresh rate.
    public sealed class WaterPaths
    {
        public const int Width=64;
        public readonly int rows;
        public readonly byte[] mask;
        readonly float[] film;
        readonly float scale;
        public int revision{get;private set;}
        public WaterPaths(Road road){
            rows=road.length<=2048?512:road.length<=4096?1024:2048;
            scale=(float)rows/road.length;
            film=new float[rows*Width];
            mask=new byte[film.Length];
        }
        int Cell(int row,int column)=>((row&(rows-1))*Width)+column;
        public float Displaced(float station,float offset){
            float x=Clamp(offset*2+31.5f,0,62.9999f),y=station*scale;
            int i=(int)x,j=(int)Floor(y);
            int a=Cell(j,i),b=Cell(j+1,i);
            float k=x-i;
            return Lerp(Lerp(film[a],film[a+1],k),Lerp(film[b],film[b+1],k),y-j);
        }
        void Touch(int p,float amount){
            float value=film[p];
            value+=amount*Max(0,1-value/.74f);
            film[p]=value;
            mask[p]=(byte)(value*255+.5f);
        }
        public void Pass(float s,float across,float distance,float strength){
            float x=across*2+31.5f,y=s*scale;
            int i=(int)x,j=(int)Floor(y);
            if(i<1||i>=Width-2||distance<.001f)return;
            float a=y-j,b=x-i;
            float gain=Min(1,distance*scale)*strength;
            for(int k=-1;k<=2;k++){
                float side=Max(0,1-Abs(k-b)*.673f);
                float op=gain*side*side;
                Touch(Cell(j,i+k),op*(1-a));
                Touch(Cell(j+1,i+k),op*a);
            }
            revision++;
        }
        public void Update(Session session)=>Update(session,session.ticks);
        internal void Update(Session session,int tick){
            if((tick&7)!=0)return;
            if((tick&63)==0){
                float rain=Weather.Rate(session.sky,tick*Step);
                float decay=Exp(-64*Step*(.011f+.206f*rain));
                for(int i=0;i<film.Length;i++){
                    if((i&511)==0&&(session.sky==Sky.Dynamic||session.sky==Sky.Storm)){
                        var point=session.road.At((i/Width+4)/scale).p;
                        float local=Weather.Rate(session.sky,tick*Step,point.x,point.z);
                        decay=Exp(-64*Step*(.011f+.206f*local+.197f*Max(0,local-1)));
                    }
                    float v=film[i]*decay;
                    if(v<.001f)v=0;
                    film[i]=v;
                    mask[i]=(byte)(v*255+.5f);
                }
                revision++;
            }
            foreach(var entry in session.field){
                if(entry.done||entry.Guided)continue;
                var v=entry.car;
                float speed=v.GroundSpeed;
                if(speed<2f||v.rain<.03f)continue;
                float dist=speed*8*Step;
                float gain=(.068f+.073f*Sat((speed-8f)/32))*(1.52f-.75f*v.rain)*(1-.37f*v.flood);
                float forward=v.Forward.Dot(v.current.t);
                float lateral=v.Forward.Dot(v.current.t.Right);
                for(int i=0;i<4;i++){
                    var wheel=v.wheels[i];
                    if(wheel.load<60||wheel.contact.type!=Surface.Road)continue;
                    float s=v.s+forward*wheel.z-lateral*wheel.x-.5f*dist;
                    float d=v.d+forward*wheel.x+lateral*wheel.z-session.road.At(s).line;
                    Pass(s,d,dist,gain*.5f*Clamp(wheel.width/.249f,.73f,1.27f));
                }
            }
        }
    }
}
