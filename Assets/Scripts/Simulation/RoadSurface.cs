using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Road
    {
        // One lateral section for every metre of either side. Keep the same
        // order of operations as circuits.py and the two runoff() builders.
        // A geometric kerb, a flat painted extension, a verge, then a trap.
        struct Strip
        {
            public float start,end;
            public Surface first,last;
            public bool Raised=>start>0;
        }
        readonly Strip[] strips;
        int Key(int i,int dir)=>2*Index(i)+(dir>0?1:0);
        public bool HasKerb(int i,int dir)=>strips[Key(i,dir)].Raised;
        public float RunoffStart(int i,int dir)=>strips[Key(i,dir)].start;
        public float Shoulder(int i,int dir){
            ref var r=ref strips[Key(i,dir)];
            if(r.first==Surface.Grass)return r.end;
            if(r.first==Surface.Escape||r.first==Surface.Pit)return -r.end;
            return r.start;
        }
        bool ServiceEdge(int i,int dir){
            float s=Signed(i);
            if(dir!=(code=="YM"&&s>=420?-1:side))return false;
            if(code=="SP"&&i>=337&&i<450||code=="YM"&&i>=345&&i<704)return false;
            if(Superspeedway&&s>=entryDivider&&s<=exitDivider)return false;
            if(Abs(nodes[i].lane)>1)return true;
            return s>entryOpen&&s<entryDivider||s>exitDivider&&s<exitOpen;
        }
        Strip[] BuildStrips(){
            var data=new Strip[2*length];
            for(int i=0;i<length;i++)for(int dir=-1;dir<=1;dir+=2){
                int key=Key(i,dir);
                ref var a=ref nodes[i];ref var b=ref nodes[(i+1)%length];
                float room=(dir<0?a.left:a.right)-a.width;
                float next=(dir<0?b.left:b.right)-b.width;
                bool pit=ServiceEdge(i,dir);
                bool raised=!pit&&room>1.16f&&PaintedCorner(i,dir);
                float start=raised?(Min(room,next)>2.71f?2.48f:1.13f):0;
                Surface outer=pit?Surface.Pit:(code=="YM"||code=="TK")||room-start<1.23f?Surface.Escape:
                    !Gravel(i,dir)?(Superspeedway?Surface.Escape:Surface.Grass):code=="LS"?Surface.Sand:Surface.Gravel;
                Strip row=new Strip{start=start,first=outer,last=outer,end=999};
                if(Superspeedway&&outer==Surface.Gravel)row.last=Surface.Grass;
                if(outer==Surface.Gravel){
                    if(shoulders!=null){
                        float split=shoulders[key];
                        row.end=Clamp(Abs(split),start,room);
                        if(row.end>start+.01f)row.first=split<0?Surface.Escape:Surface.Grass;
                    }else if((code=="SZ"||code=="FJ")&&Min(room,next)-start>5){
                        row.end=start+Min(.49f*(Min(room,next)-start),code=="SZ"?2.41f:11.67f);
                        row.first=code=="SZ"?Surface.Grass:Surface.Escape;
                    }
                }
                data[key]=row;
            }
            return data;
        }

        // The nominal transverse profile is shared with the red/white
        // concrete mesh. The 1.35 m paint strip outside it is nearly flat.
        public static float KerbTop(float x){
            if(x<=0||x>=1.13f)return 0;
            if(x<.14f)return .002f+x*(.039f/.14f);
            if(x<.97f)return .041f+(x-.14f)*(.006f/.83f);
            return .002f+(1.13f-x)*(.045f/.16f);
        }
        static float Area(float delta,float half)=>Smooth(.5f+.5f*delta/half);
        static void Material(ref Contact c,Surface s,float f){
            switch(s){
                case Surface.Grass:c.grass+=f;break;
                case Surface.Sand:c.sand+=f;break;
                case Surface.Gravel:c.gravel+=f;break;
                case Surface.Escape:case Surface.Pit:c.escape+=f;break;
            }
        }
        static void ShoulderPatch(ref Contact c,in Strip row,float x,float width,float weight,ref float lip,ref float slope){
            float outside=Area(x,width)*weight;
            float afterKerb=row.Raised?Area(x-1.13f,width)*weight:outside;
            float afterPaint=row.Raised?Area(x-row.start,width)*weight:outside;
            float trap=row.end>=999?0:Area(x-row.end,width)*weight;
            c.kerb+=outside-afterKerb;
            c.paint+=afterKerb-afterPaint;
            c.escape+=afterKerb-afterPaint;
            Material(ref c,row.first,afterPaint-trap);
            Material(ref c,row.last,trap);
            if(row.Raised&&x<1.13f+width){
                // Finite tyre width rounds the ramp, so an individual
                // tyre climbs progressively even on an oblique crossing.
                float a=KerbTop(x-width*.75f), b=KerbTop(x+width*.75f);
                lip+=weight*(.22f*(a+b)+.56f*KerbTop(x));
                slope+=weight*(b-a)/(1.5f*width);
            }
        }


        // Positive inset is measured from the asphalt towards the centre.
        // Match circuits.py and oval.py, including both lower yellow bands.
        public float EdgeInset(int dir)=>!Superspeedway?.079f:dir>0?.0655f:-.2175f;
        public Contact Ground(V2 pos,float guess,bool service=false,float water=0,WaterPaths paths=null,
            float excess=0,float halfWidth=.105f,float halfLength=.08f)
        {
            float s=Project(pos,guess,out float d,out Sample a);
            float edge=Abs(d)-a.width;
            int i=Index((int)Floor(s)),dir=d<0?-1:1;
            float track=d-a.line;
            var c=new Contact{type=service?Surface.Pit:Surface.Road,h=a.Elevation(d),edge=edge,slope=a.SlopeAt(d),
                station=s,roadAcross=a.t.Right,beyondLine=edge+EdgeInset(dir)};
            if(!service&&edge>-.233f-halfWidth){
                // Edge-line paint spans 154 mm, centred 156 mm inside.
                if(!Superspeedway)c.paint=Area(edge+.233f,halfWidth)-Area(edge+.079f,halfWidth);
                else if(dir>0)c.paint=Area(edge+.1645f,halfWidth)-Area(edge+.0655f,halfWidth);
                else c.paint=Area(edge+.231f,halfWidth)-Area(edge+.073f,halfWidth)
                            +Area(edge-.0665f,halfWidth)-Area(edge-.2175f,halfWidth);
                c.h+=.0016f*c.paint;
                if(edge> -halfWidth){
                    ref var row=ref strips[Key(i,dir)];
                    if(edge>0)c.type=!row.Raised||edge>=row.start?(edge>=row.end?row.last:row.first):
                        edge<1.13f?Surface.Kerb:Surface.Escape;
                    float lip=0,gradient=0;
                    float u=s-Floor(s);
                    // Give a leading or trailing kerb joint a finite approach
                    // length (tyre radius and the contact length both matter).
                    float reach=halfLength+.096f;
                    float mix=.5f*Smooth(1-Min(u,1-u)/reach);
                    ShoulderPatch(ref c,row,edge,halfWidth,1-mix,ref lip,ref gradient);
                    if(mix>0)ShoulderPatch(ref c,strips[Key(i+(u<.5f?-1:1),dir)],edge,halfWidth,mix,ref lip,ref gradient);
                    // Millimetre seams, not an entire new step every metre.
                    float joint=1-Smooth(Min(u,1-u)/(.052f+halfLength));
                    c.h+=lip-.0036f*joint*c.kerb+.003f*c.escape;
                    c.slope+=a.t.Right*(dir*gradient*.58f);
                    c.rough=c.kerb*(.44f+.56f*joint);
                    if(c.Loose>.0001f){
                        float broad=Sin(s*1.73f+d*1.37f),small=Sin(s*4.77f-d*2.91f),fine=Sin(s*8.11f+d*3.41f);
                        c.h+=(.0096f*broad+.0063f*small+.0029f*fine-.009f)*c.grass
                            +(.0063f*broad+.009f*small+.0041f*fine-.014f)*c.gravel
                            +(.0072f*broad+.0044f*small+.0016f*fine-.018f)*c.sand;
                        c.rough+=c.Loose*(.52f+.31f*small+.17f*fine);
                    }
                }
            }
            if(!service&&code!="LAB"){
                float lane=1-Smooth((Abs(track)-.39f)/2.91f);
                c.rubber=lane*c.Sealed;
                // Spatial road texture wraps on the timing line. Measured
                // grades and bank are still the main displacement.
                float wave=2*PI*s/length;
                float relief=Sin(wave*Round(length/7.1f)+d*.91f)+.47f*Sin(wave*Round(length/3.14f)-d*.53f);
                c.h+=relief*(code=="LS"||code=="BH"?.00117f:.00078f)*(1-c.Loose);
            }
            float exposure=water>0&&(parkBore||service)?FilmExposure(service?guess:s,service):1;
            water*=exposure;
            if(paths!=null&&water>0)water*=1-paths.Displaced(s,track)*c.Sealed;
            c.film=water;
            c.flood=excess*water*water;
            c.pool=c.Sealed*Puddle(s,track,water,c.flood)*exposure;
            return c;
        }
    }
}
