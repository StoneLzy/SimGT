// The simulation is independent of Unity and rendering cadence. Distances in
// metres, angles in radians, +Z north, +X east, positive yaw clockwise.
using System;
using System.IO;
using static System.MathF;

namespace SimGT
{
    public static class SMath
    {
        public const float MaxFrame = .12f;
        public const float G = 9.80665f, Rad = PI/180, Step = 1f/240f, Rpm = 60/(PI*2);
        public static float Sat(float x) => x<=0 ? 0 : x>=1 ? 1 : x;
        public static float Clamp(float x, float lo, float hi) => x<lo?lo:x>hi?hi:x;
        public static int Limit(int x,int lo,int hi) => x<lo?lo:x>hi?hi:x;
        public static float Approach(float a, float b, float max) => a<b?Min(a+max,b):Max(a-max,b);
        public static float Lerp(float a, float b, float t) => a+(b-a)*t;
        public static float Smooth(float t) { t=Sat(t);return t*t*(3-2*t); }
        public static float Inverse(float a, float b, float x) => Sat((x-a)/(b-a));
        public static float Wrap(float a, float length) => a-Floor(a/length)*length;
        public static float WrapAngle(float a) => Wrap(a+PI,2*PI)-PI;
        public static float Sq(float a) => a*a;
    }

    public struct V2
    {
        public float x,z;
        public V2(float x,float z) {this.x=x;this.z=z;}
        public static V2 Heading(float angle) => new V2(Sin(angle),Cos(angle));
        public V2 Right => new V2(z,-x);
        public float Angle => Atan2(x,z);
        public float Sq => x*x+z*z;
        public float Length => Sqrt(Sq);
        public V2 Unit => this/Max(.0001f,Length);
        public float Dot(V2 b) => x*b.x+z*b.z;
        public float Cross(V2 b) => z*b.x-x*b.z;
        public static V2 operator+(V2 a,V2 b) => new V2(a.x+b.x,a.z+b.z);
        public static V2 operator-(V2 a,V2 b) => new V2(a.x-b.x,a.z-b.z);
        public static V2 operator-(V2 a) => new V2(-a.x,-a.z);
        public static V2 operator*(V2 a,float b) => new V2(a.x*b,a.z*b);
        public static V2 operator*(float b,V2 a) => a*b;
        public static V2 operator/(V2 a,float b) => new V2(a.x/b,a.z/b);
        public override string ToString() => $"({x:0.00}, {z:0.00})";
    }

    public enum Surface { Road, Kerb, Grass, Gravel, Pit, Escape, Sand }
    public struct Sample
    {
        public V2 p,t;
        public float height, k, width, bank, grade, left, right, lane, laneScale, line, lineK;
        public V2 Point(float offset) => p+t.Right*offset;
        // Banking is a slope, tan(theta). Keep it unclamped at a
        // superspeedway. A tangent join rounds the foot of the banking
        // into the level apron and the flat pit lane. Blender uses the
        // identical section in SourceArt/speedway.py.
        internal bool oval,carousel;
        // Same concrete trough profile as SourceArt/eifel.py. The wheel
        // near the inner seam rides a different crossfall from its partner.
        static float Trough(float slope,float x){
            float weight=SMath.Sat((-slope-.134f)/.059f);
            if(weight==0)return 0;
            if(x>=0)return -.054f*Min(x,5.2f)*weight;
            float s=Sin(PI*SMath.Sat(1+x/4.4f));
            return -.196f*s*s*weight;
        }
        internal float bankRate;
        public float Elevation(float offset){
            if(carousel&&bank<-.134f)return height-bank*offset+Trough(bank,offset);
            if(!oval||offset>=-width)return height-bank*offset;
            float u=SMath.Sat(1+(offset+width)/1.24f);
            return height+bank*(width+.62f-.62f*u*u);
        }
        public float Crossfall(float offset){
            if(carousel&&bank<-.134f)return bank-(Trough(bank,offset+.08f)-Trough(bank,offset-.08f))/.16f;
            return oval?bank*SMath.Sat(1+(offset+width)/1.24f):bank;
        }
        public float Longitudinal(float offset){
            if(carousel){
                float dh=bank<-.133f?(Trough(bank+bankRate,offset)-Trough(bank-bankRate,offset))*.5f:0;
                return (grade-bankRate*offset+dh)/Max(.42f,1-k*offset);
            }
            if(!oval)return grade;
            float run=Max(.33f,1-k*offset);
            if(offset>=-width)return (grade-bankRate*offset)/run;
            float a=SMath.Sat(1+(offset+width)/1.24f);
            return a*(grade+bankRate*(width+.62f*(1-a)))/run;
        }
        public V2 SlopeAt(float offset)=>t*Longitudinal(offset)-t.Right*Crossfall(offset);
        public V2 Slope => t*grade-t.Right*bank;
        public V2 Ideal => Point(line);
        public V2 Pit => Point(lane);
    }
    public struct Contact
    {
        public Surface type;
        public float h,edge,pool,film,flood;
        internal float station;
        internal float beyondLine;
        internal V2 roadAcross;
        // A rounded contact rectangle in the wheel's own axes. A wheel
        // centre can already be over the kerb while some tread is legal.
        public bool OutsideLine(V2 heading,float halfWidth,float halfLength){
            if(beyondLine<=0)return false;
            if(beyondLine>halfWidth+halfLength+.003f)return true;
            float corner=.24f*MathF.Min(halfWidth,halfLength);
            float reach=(halfWidth-corner)*MathF.Abs(heading.Right.Dot(roadAcross))+
                (halfLength-corner)*MathF.Abs(heading.Dot(roadAcross))+corner;
            float cross=slope.Dot(roadAcross);
            return beyondLine>.003f+reach/MathF.Sqrt(1+cross*cross);
        }
        // Normalised areas under the contact patch. The residual is asphalt.
        public float kerb,paint,grass,gravel,sand,escape,rubber,rough;
        public float Loose=>grass+gravel+sand;
        public float Sealed=>SMath.Sat(1-Loose-kerb-escape);
        public float Saturation=>SMath.Sat(.513f*film+.168f*pool+.319f*flood);
        public V2 slope;
    }
    public sealed partial class Road
    {
        public readonly Sample[] nodes;
        readonly float[] pitArc;
        // Also store arc length down the service road. In a tight bend two
        // metres of circuit station can be less than one metre of pit lane.
        public float PitArc(float station)
        {
            float x=SMath.Clamp(station-entry,0,pitArc.Length-1);
            int i=Math.Min((int)x,pitArc.Length-2);
            return SMath.Lerp(pitArc[i],pitArc[i+1],x-i);
        }
        public readonly int length,side,entry,exit,box,sector1,sector2;
        public bool Japan => code=="TC"||code=="SZ"||code=="FJ";
        public bool Temperate => code!="LS";
        public const int ParkEntry=4490,ParkExit=5186;
        public readonly bool parkBore;
        // Ambient rain can continue outside while tyre tracks dry inside.
        // Each contact uses the same 52 m carry-in / 27 m windblown apron
        // as the water shader. Rainfall at eye height stops much sooner.
        public float FilmExposure(float station,bool service=false){
            // The pit exit passes below the circuit. The main straight
            // and the identical station on the service rail stay independent.
            if(service&&code=="YM")return 1-.942f*Roof(station,true);
            if(!parkBore)return 1;
            float u=Wrap(station);
            return 1-.98f*SMath.Smooth((u-ParkEntry)/52)*SMath.Smooth((ParkExit-u)/27);
        }
        public float Roof(float station,bool service=false){
            if(parkBore){
                float u=Wrap(station);
                return SMath.Smooth((u-ParkEntry+4)/14)*SMath.Smooth((ParkExit-u+4)/14);
            }
            if(service&&code=="YM"){
                float u=Signed(station);
                return SMath.Smooth((u-352)/12)*SMath.Smooth((490-u)/12);
            }
            return 0;
        }
        public bool ApproachTunnel(float station,bool service){
            if(parkBore){float s=Wrap(station);return s>ParkEntry-61&&s<ParkExit+33;}
            if(service&&code=="YM"){float s=Signed(station);return s>313&&s<510;}
            return false;
        }
        public readonly int entryOpen,entryDivider,exitDivider,exitOpen;
        public readonly int limitIn,limitOut;
        // Centre of the car must cross the edge into the painted branch.
        // Two tyres brushing a white line or a kerb on the racing line
        // must never steal control. At a late turn-in the legal strip
        // narrows to the track side of the physical divider.
        public bool InPitMouth(float station,float lateral,in Sample sample){
            float d=lateral*side;
            if(d<sample.width+.51f)return false;
            float s=Signed(station);
            // A gap in the crash barrier can extend past the speed board.
            // End the entry funnel upstream, leaving room for assisted
            // braking even on a last-moment turn. Collision geometry is
            // independent of this test and stays open over the whole gap.
            if(s<entryOpen||s>=Min(entryDivider-1.5f,limitIn-16f))return false;
            float lane=sample.lane*side;
            float wall=side>0?sample.right:sample.left;
            float inside=Min(lane-2.5f,wall-.84f);
            return lane>=sample.width-.3f&&d>=inside&&d<=Max(lane+3.4f,wall+1.1f);
        }
        public float AlignDistance(float station){
            float end=entryDivider-5;
            if(link!=null&&linkStart<0)end=Min(end,linkStart-1);
            return SMath.Clamp(end-station,4,37);
        }
        public float CollisionLimit(float station,float sign,in Sample sample){
            float wall=sign>0?sample.right:sample.left;
            if(sign!=side)return wall;
            float s=Signed(station);
            if(s<entryOpen||s>=entryDivider)return wall;
            // The player can move into the branch before the projected
            // chassis hits the short end of the dividing wall.
            return Max(wall+1.7f,side*sample.lane+(ClubApron?3.1f:4.17f));
        }
        public readonly bool Superspeedway;
        public bool ClubApron => code=="TC";
        public float GridLine=>code=="NN"?104:code=="NG"||code=="NE"?260:code=="SZ"?300:code=="FJ"?307:code=="SP"?124:code=="MN"?309:code=="RB"?121:code=="IM"?218:code=="YM"?115:code=="TK"?82:code=="PI"?88:0;
        public float GridPitch=>code=="FJ"?8.05f:GridLine>0?8:8.7f;
        public float MergeHold => ClubApron?26:code=="LS"?32:69;
        // Short endurance events compress distance. A longer event on
        // the same course must not extend the life of each set of tyres.
        public float EnduranceWear=>SMath.Clamp(7450f/Max(1,length),1.15f,2.45f);
        public readonly string code;
        public float Stall(int car){
            if(code=="LS")return box+(car switch{0=>0,1=>-24,2=>25,_=>-24*(car-1)});
            return box+((car+1)/2)*(car%2==0?1:-1)*(ClubApron?20.8f:26);
        }
        // The short Japanese apron has the team consoles on the inside.
        // The bay and the moving lane must fit between them and the garage.
        // These dimensions also drive Blender's swept-clearance check.
        public float FastLane(float station,float lane){
            if(!ClubApron)return lane;
            float blend=SMath.Smooth((station+104)/34)*SMath.Smooth((111-station)/16);
            return SMath.Lerp(lane,12.91f+.23f*SMath.Smooth((station-31)/52),blend);
        }
        public float Bay(float station,float stall,float lane){
            float fast=FastLane(station,lane);
            float u=SMath.Sat((17.4f-Abs(station-stall))/16.5f);
            float eased=u*u*u*(10+u*(-15+6*u));
            return SMath.Lerp(fast,ClubApron?16.196f:lane+side*3.7f,eased);
        }
        // A pit route that cuts inside a tight hairpin cannot be represented
        // as a normal offset of the race line. The optional link uses race
        // station for timing and its own arc length for speed and spacing.
        readonly Sample[] link;
        readonly int linkStart;
        readonly float[] shoulders;
        public bool OnLink(float s)=>link!=null&&s>=linkStart&&s<=linkStart+link.Length-1;
        public V2 ServicePoint(float s,float offset){
            if(!OnLink(s))return At(s).Point(offset);
            float x=s-linkStart;
            int i=Math.Min(link.Length-2,(int)x);
            return link[i].p*(i+1-x)+link[i+1].p*(x-i);
        }
        public void ServiceProfile(float s,float offset,in Sample main,out float height,out float grade,out float bank){
            if(!OnLink(s)){ height=main.Elevation(offset);grade=main.Longitudinal(offset);bank=main.Crossfall(offset);return; }
            float x=s-linkStart;
            int i=Math.Min(link.Length-2,(int)x);
            ref var a=ref link[i];ref var b=ref link[i+1];
            height=SMath.Lerp(a.height,b.height,x-i);
            grade=SMath.Lerp(a.grade,b.grade,x-i);
            bank=SMath.Lerp(a.bank,b.bank,x-i);
        }
        readonly byte[] basins;
        // Bilinear sampling of the 50 cm drainage field. The paint shader
        // uses the same source on its G channel, with fine aggregate added.
        public float Retention(float station,float across){
            if(basins==null)return 0;
            float u=SMath.Clamp(31.5f+2f*across,0,62.999f);
            float v=Wrap(station)*2;
            int row=(int)v,col=(int)u;
            int a=(row<length*2?row:0)*64+col;
            int b=a+64<basins.Length?a+64:col;
            float p=SMath.Lerp(basins[a],basins[a+1],u-col);
            float q=SMath.Lerp(basins[b],basins[b+1],u-col);
            return SMath.Lerp(p,q,v-row)*(1f/255f);
        }
        public float Puddle(float station,float across,float wet,float excess=0){
            if(wet<.001f||basins==null)return 0;
            float water=Retention(station,across)-(1-wet)*.323f-.024f+.153f*excess;
            return wet*SMath.Smooth((water-.421f)/.261f);
        }
        public Road(byte[] bytes,string code,byte[] drainage=null,byte[] space=null)
        {
            this.code=code;parkBore=code=="TK";Superspeedway=code=="DY";
            using var r=new BinaryReader(new MemoryStream(bytes));
            uint format=r.ReadUInt32();
            if(format!=0x32544753&&format!=0x33544753) throw new InvalidDataException("Wrong road format");
            length=r.ReadInt32(); side=r.ReadInt32();entry=r.ReadInt32();exit=r.ReadInt32();
            (entryOpen,entryDivider,exitDivider,exitOpen)=PitOpenings(code,entry,exit);
            (limitIn,limitOut)=PitRegulations.Lines(code,entry,exit);
            box=r.ReadInt32();sector1=r.ReadInt32();sector2=r.ReadInt32();
            if(drainage!=null&&drainage.Length!=length*128)throw new InvalidDataException("Wrong drainage grid");
            basins=drainage;
            if(space!=null&&space.Length!=8*(length+exit-entry+1))throw new InvalidDataException("Wrong acoustic map");
            soundMap=space;
            nodes=new Sample[length];
            for(int i=0;i<length;i++)nodes[i]=new Sample{
                p=new V2(r.ReadSingle(),r.ReadSingle()),height=r.ReadSingle(),
                t=new V2(r.ReadSingle(),r.ReadSingle()),k=r.ReadSingle(),
                width=r.ReadSingle(),bank=r.ReadSingle(),grade=r.ReadSingle(),
                left=r.ReadSingle(),right=r.ReadSingle(),lane=r.ReadSingle(),laneScale=r.ReadSingle(),
                line=r.ReadSingle(),lineK=r.ReadSingle()
            };
            if(Superspeedway||code=="NN"||code=="NE")for(int i=0;i<length;i++){
                nodes[i].oval=Superspeedway;
                nodes[i].carousel=!Superspeedway;
                nodes[i].bankRate=.5f*(nodes[Index(i+1)].bank-nodes[Index(i-1)].bank);
            }
            if(format==0x33544753){
                linkStart=r.ReadInt32();int count=r.ReadInt32();
                if(count!=0){
                    if(count<3||linkStart<entry||linkStart+count>exit+1)throw new InvalidDataException("Service link bounds");
                    link=new Sample[count];
                    for(int i=0;i<count;i++)link[i]=new Sample{
                        p=new V2(r.ReadSingle(),r.ReadSingle()),height=r.ReadSingle(),bank=r.ReadSingle()};
                    for(int i=0;i<count;i++){
                        ref var a=ref link[Math.Max(0,i-1)];ref var b=ref link[Math.Min(count-1,i+1)];
                        link[i].grade=(b.height-a.height)/Max(.01f,(b.p-a.p).Length);
                    }
                }
                shoulders=new float[2*length];
                for(int i=0;i<shoulders.Length;i++)shoulders[i]=r.ReadSingle();
            }
            if(r.BaseStream.Position!=bytes.Length)throw new InvalidDataException("Truncated road data");
            strips=BuildStrips();
            pitArc=new float[Math.Max(2,exit-entry+1)];
            for(int i=1;i<pitArc.Length;i++)
                pitArc[i]=pitArc[i-1]+(PitPath(entry+i)-PitPath(entry+i-1)).Length;
            pitBendSpeed2=PitBends();
        }
        public int Index(int i) { if(i>=length)i%=length;else if(i<0)i=(i%length+length)%length;return i; }
        public float Wrap(float s) => SMath.Wrap(s,length);
        public float Signed(float s) => Wrap(s+.5f*length)-.5f*length;
        public Sample At(float distance)
        {
            float s=Wrap(distance);
            if(s>=length)s=0;
            int i=(int)s;
            if(i>=length)i=0;
            int j=i==length-1?0:i+1;
            ref Sample a=ref nodes[i];ref Sample b=ref nodes[j];
            float u=s-i;float v=1-u;
            return new Sample {
                p=a.p*v+b.p*u, t=a.t*v+b.t*u,
                height=a.height*v+b.height*u,bank=a.bank*v+b.bank*u,
                grade=a.grade*v+b.grade*u,k=a.k*v+b.k*u,
                oval=Superspeedway,carousel=a.carousel,bankRate=a.bankRate*v+b.bankRate*u,
                left=a.left*v+b.left*u,right=a.right*v+b.right*u,
                width=a.width*v+b.width*u,lane=a.lane*v+b.lane*u,
                laneScale=a.laneScale*v+b.laneScale*u,line=a.line*v+b.line*u,lineK=a.lineK*v+b.lineK*u
            };
        }

        // Project onto the current centreline branch, even when a second
        // section of the circuit runs only a few metres away.
        public float Project(V2 pos,float guess,out float offset,out Sample hit)
        {
            float s=guess;
            hit=At(s);
            for(int j=0;j<3;j++){
                V2 q=pos-hit.p;
                float along=q.Dot(hit.t);
                if(Abs(along)<.0003f)break;
                s+=SMath.Clamp(along/Max(.26f,1-hit.k*q.Dot(hit.t.Right)),-5,5);
                hit=At(s);
            }
            offset=(pos-hit.p).Dot(hit.t.Right);
            return s;
        }
        bool PaintedCorner(int i,int sideOfCorner)
        {
            i=Index(i);
            ref Sample a=ref nodes[i];
            return a.k*sideOfCorner>.0075f ||
                   nodes[Index(i-22)].k*sideOfCorner<-.0115f ||
                   nodes[Index(i+20)].k*sideOfCorner<-.012f;
        }
        public bool Gravel(int i,int dir)
        {
            i=Index(i);
            if(shoulders!=null)return Abs(shoulders[2*i+(dir>0?1:0)])<100;
            if(code=="SZ")return dir<0?
                i>=632&&i<945||i>=1166&&i<1299||i>=1493&&i<1704||i>=2237&&i<2473||
                i>=3012&&i<3440||i>=5354&&i<5403:
                i>=1004&&i<1168||i>=1292&&i<1441||i>=1712&&i<2052||i>=2816&&i<3004||
                i>=3695&&i<4149||i>=4933&&i<5242||i>=5413&&i<5482;
            if(code=="FJ")return dir<0?
                i>=659&&i<861||i>=1450&&i<1883||i>=2162&&i<2608||i>=2779&&i<2852||
                i>=3036&&i<3199||i>=3618&&i<3836:
                i>=1190&&i<1365||i>=1871&&i<2058||i>=2861&&i<2989||i>=3296&&i<3491;
            return !Japan ? (dir<0?nodes[i].left:nodes[i].right)>16 :
                (dir<0&&(i>1670&&i<1898||i>168&&i<302||i>1114&&i<1275)) ||
                (dir>0&&i>568&&i<690);
        }
    }
}
