using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Setup
    {
        // Additional section width in mm per tyre. Seat is the deviation in
        // mm from a flush installation. Zero offsets suit a new or old save.
        public int arches, strut, seatF, seatR, sectionF, sectionR;
        public int MinRide=>strut<=0?-38:Model.All[car].Competition?
            (strut==1?-43:-48):(strut==1?-58:-78);
        public int MaxRide=>strut<=0?22:strut==1?6:0;
        public int MaxCamber=>strut<=0?45:strut==1?51:62;
        public int MaxSection(bool front){
            if(arches<=0)return 0;
            float width=front?Model.All[car].widthF:Model.All[car].widthR;
            return System.Math.Min((int)(width*310/5)*5,BodyFit.Flare(Model.All[car],arches,front));
        }
        public int MaxSeat(bool front){
            if(arches<=0)return 0;
            return System.Math.Min(5,BodyFit.Flare(Model.All[car],arches,front)/4);
        }
        public int MinSeat(bool front){
            if(arches<=0)return 0;
            int gap=BodyFit.Flare(Model.All[car],arches,front)-(front?sectionF:sectionR)/2;
            return -System.Math.Min(14,gap);
        }
        public void SelectArches(int value){
            arches=Limit(value,0,3);
            seatF=seatR=0;
            sectionF=System.Math.Min(MaxSection(true),arches*10);
            sectionR=System.Math.Min(MaxSection(false),arches*10+(arches==3?10:0));
        }
        public void SelectStrut(int value){
            strut=Limit(value,0,2);
            ride=strut==2?(Model.All[car].Competition?-35:-61):strut==1?-32:0;
            rearHeight=strut==0?0:3;
            if(strut>0){
                springF=106+strut*9;springR=springF+3;damping=100+strut*8;
                if(strut==2)StanceAlignment();
                else{camberF=21;camberR=18;}
            }else{springF=springR=damping=100;camberF=15;camberR=12;}
        }
        // Seed static alignment when fitting the short body. Subsequent
        // manual adjustments always win, even after loading an older save.
        public void StanceAlignment(){
            var m=Model.All[car];
            bool smallTyre=m.widthF<=.195f;
            (camberF,camberR)=m.file switch{
                "Altezza"=>(57,60),"Kenmeri" or "Hako"=>(46,55),
                "Trueno" or "Corolla"=>(51,34),"Bug"=>(36,57),
                "E30" or "E36"=>(51,59),"Golf"=>(43,60),"LC500"=>(49,57),
                _ when m.Competition=>(34,28),_ when smallTyre=>(42,50),
                _ when m.drive==Drive.MR||m.drive==Drive.RR=>(44,42),
                _=>(48,54)
            };
        }
        public void NormaliseBody(){
            arches=Limit(arches,0,3);strut=Limit(strut,0,2);
            splitter=Limit(splitter,0,2);skirts=Limit(skirts,0,2);diffuser=Limit(diffuser,0,2);
            rims=Limit(rims,0,WheelDesign.All.Length-1);
            sectionF=Limit(sectionF,0,MaxSection(true));
            sectionR=Limit(sectionR,0,MaxSection(false));
            seatF=Limit(seatF,MinSeat(true),MaxSeat(true));
            seatR=Limit(seatR,MinSeat(false),MaxSeat(false));
            ride=Limit(ride,MinRide,MaxRide);
            camberF=Limit(camberF,0,MaxCamber);camberR=Limit(camberR,0,MaxCamber);
        }
        public bool SameBody(Setup b)=>arches==b.arches&&strut==b.strut&&skirts==b.skirts&&diffuser==b.diffuser&&
            seatF==b.seatF&&seatR==b.seatR&&sectionF==b.sectionF&&sectionR==b.sectionR;
    }

    // One geometry drives the contact patches, body shell, spray, shadows,
    // traffic envelopes and performance estimate. Distances in metres.
    public readonly struct BodyFit
    {
        public readonly float trackF,trackR,widthF,widthR,width,flareF,flareR;
        public readonly float mass,drag,bumpF,bumpR,extraF,extraR;
        public float Track=>(trackF+trackR)*.5f;
        public static int Flare(Model m,int style,bool front){
            int mm=style==0?0:style==1?(front?20:25):style==2?(front?35:45):(front?55:65);
            if(m.Competition||m.width>2.04f)mm=(mm*3/25)*5;
            else if(m.width<1.67f)mm=(mm*4/25)*5;
            return mm;
        }
        static float Bump(int ride,int strut){
            float travel=.068f+ride*.00067f;
            // A shorter cartridge regains some stroke but cannot recover
            // the tyre-to-liner gap at extreme ride heights.
            return Max(.013f,travel+Min(-Min(0,ride)*.00037f,strut*.007f)-
                Max(0,-ride-47)*.00049f);
        }
        public BodyFit(Setup a){
            var m=Model.All[a.car];
            flareF=Flare(m,a.arches,true)*.001f;flareR=Flare(m,a.arches,false)*.001f;
            widthF=m.widthF+.001f*a.sectionF;widthR=m.widthR+.001f*a.sectionR;
            trackF=m.trackF+2*flareF+.001f*(2*a.seatF-a.sectionF);
            trackR=m.trackR+2*flareR+.001f*(2*a.seatR-a.sectionR);
            width=m.width+2*Max(flareF,flareR);
            extraF=(widthF-m.widthF)/m.widthF;extraR=(widthR-m.widthR)/m.widthR;
            bumpF=Bump(a.ride,a.strut);bumpR=Bump(a.RearRide,a.strut);
            float extra=flareF+flareR;
            mass=extra*71+(a.sectionF+a.sectionR)*.112f+a.strut*.68f;
            drag=extra*.302f+.000114f*(a.sectionF+a.sectionR)+
                .00027f*(Max(0,a.seatF)+Max(0,a.seatR))+.00095f*Max(0,-a.MeanRide-44);
        }
        // Wider road tyres benefit from lower load sensitivity on a dry
        // road, but drainage and standing water work against them in rain.
        public float TreadScale(float water,int axle=-1){
            float growth=axle<0?(extraF+extraR)*.5f:axle==0?extraF:extraR;
            return 1+growth*(.15f-.296f*water);
        }
    }
}
