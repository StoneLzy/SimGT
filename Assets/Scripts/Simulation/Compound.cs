using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Reference grip at operating temperature. Dry reference values are
    // scaled by the chassis calibration. Wet evacuation is set by the tread.
    public readonly struct Compound
    {
        public readonly string code,name;
        public readonly int family,icon;
        public readonly float grip,wet,ideal,wear,angle,ratio;
        public readonly float window,heatRate,relax,channels,waterLoss;
        public bool rain=>family==3;
        public bool slick=>family==2;
        public bool intermediate=>code=="IM";
        public bool drift=>family==4;
        public int DisplayRow=>drift?3:family;
        public float Low=>ideal-window;
        public float High=>ideal+window;
        Compound(string code,string name,int family,int icon,float grip,float wet,float ideal,
            float window,float wear,float angle,float ratio,float heatRate,float relax,float channels,float waterLoss){
            this.code=code;this.name=name;this.family=family;this.icon=icon;
            this.grip=grip;this.wet=wet;this.ideal=ideal;this.window=window;
            this.wear=wear;this.angle=angle*Rad;this.ratio=ratio;
            this.heatRate=heatRate;this.relax=relax;this.channels=channels;this.waterLoss=waterLoss;
        }
        public static readonly Compound[] All={
            new Compound("CM","舒适中胎",0,0,.973f,.807f,51,24,.414f,9.43f,.134f,.847f,1.156f,.557f,.146f),
            new Compound("SM","运动中胎",1,1,1.176f,.787f,77,18,.790f,8.1f,.112f,1f,1,.268f,.213f),
            new Compound("RS","赛车软胎",2,2,1.462f,.474f,86,12,1.69f,7.12f,.102f,1.36f,.90f,0,.341f),
            new Compound("RH","赛车硬胎",2,3,1.302f,.574f,99,19,.625f,7.59f,.109f,.973f,.96f,0,.309f),
            new Compound("W","全雨胎",3,4,1.02f,1.005f,61,17,1.19f,8.8f,.141f,1.22f,1.092f,1,.094f),
            new Compound("CH","舒适硬胎",0,0,.898f,.763f,56,26,.284f,9.9f,.14f,.773f,1.216f,.483f,.154f),
            new Compound("CS","舒适软胎",0,0,1.038f,.83f,49,20,.568f,8.97f,.129f,.963f,1.118f,.521f,.149f),
            new Compound("SH","运动硬胎",1,1,1.104f,.811f,80,22,.576f,8.43f,.12f,.929f,1.044f,.365f,.191f),
            new Compound("SS","运动软胎",1,1,1.243f,.716f,72,16,1.085f,7.82f,.11f,1.164f,.97f,.196f,.243f),
            new Compound("RM","赛车中胎",2,2,1.383f,.525f,92,15,1.065f,7.34f,.105f,1.167f,.933f,0,.324f),
            new Compound("IM","半雨胎",3,4,1.088f,.895f,68,16,1.033f,8.24f,.126f,1.143f,1.051f,.72f,.135f),
            // Club dry drift compound. The broad high-slip curve is in the
            // wheel solver. Heat-soaked rubber still degrades and loses grip.
            new Compound("DR","漂移胎",4,1,1.051f,.696f,89,32,.543f,10.65f,.149f,1.073f,1.082f,.287f,.231f)
        };
        public static readonly int[] Order={5,0,6,7,1,8,3,9,2,10,4,11};
        public static readonly string[] Families={"舒适胎","运动胎","赛车光头胎","雨胎与漂移胎"};
        public static Tyre Next(Tyre tyre,int step){
            int n=Order.Length;
            int index=Array.IndexOf(Order,(int)tyre);
            return (Tyre)Order[((index+step)%n+n)%n];
        }
        public float SurfaceGrip(float dry,float film){
            float wetness=Sat(film);
            float value=Lerp(dry,wet,wetness);
            if(intermediate)value+=.225f*4*wetness*(1-wetness);
            if(slick)value-=.079f*4*wetness*(1-wetness);
            return value;
        }
        public float BaseGrip(float film)=>SurfaceGrip(grip,film);
        public float Thermal(float celsius){
            float delta=(celsius-ideal)/window;
            // Hot tread breaks away more rapidly. The warm-up penalty
            // outside the working window is stronger on racing slicks.
            float cold=slick?.032f:family==0?.011f:.0188f;
            float hot=rain?.031f:family==0?.018f:.024f;
            return Clamp(1-Sq(delta)*(delta<0?cold:hot)-.024f*Max(0,delta-1.43f),slick?.612f:rain?.66f:.713f,1);
        }
        public float FilmHeat(float film){
            float dry=1-Smooth(film/(intermediate?.34f:.58f));
            return rain?1+Sq(dry)*(intermediate?.53f:.97f):1;
        }
        public float HydroLoss=>.234f-.119f*channels;
    }
}
