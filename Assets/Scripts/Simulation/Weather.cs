using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Time / position queries are analytic and side-effect free. The radar,
    // a remote AI car and a rewound camera can query the same rain cell.
    // One distance unit is one metre. +X east and +Z north, as on Road.
    public struct Weather
    {
        public const int Count=8;
        public const int Times=6;
        public const float DaySeconds=720;
        public const float Period=354;
        public static readonly Sky[] Options={Sky.Day,Sky.Cloudy,Sky.Rain,Sky.Storm,Sky.Showers,Sky.Clearing,Sky.Dynamic};
        public float clock,cloud,shower,haze,evening,altitude,windX,windZ,ceiling,thickness,water,overcast;
        public float heavy,night,blueHour,azimuth,rainfall,localHour,flood;
        public DayPart period;
        // Optical quantities, independent of the racing surface programme.
        internal float deckShade,airMass,skyWarmth;
        internal V2 rainMove,rainDrift;
        public static bool Evolving(Sky sky)=>sky==Sky.Clearing||sky==Sky.Showers||sky==Sky.Dynamic;
        public static bool MixedSky(Sky sky)=>sky==Sky.Cloudy||Evolving(sky);
        public static bool WetWeekend(Sky sky)=>sky==Sky.Rain||sky==Sky.Storm||Evolving(sky);
        public static bool StartWet(Sky sky)=>WetWeekend(sky)&&sky!=Sky.Dynamic;
        public static bool Headlamps(Sky sky,DayPart part)=>WetWeekend(sky)||sky==Sky.Sunset||
            part==DayPart.Dawn||part==DayPart.Dusk||part==DayPart.Night||part==DayPart.Cycle;
        public static float LocalHour(DayPart part,float seconds)=>Wrap(Hour(part)+Max(0,seconds)*(part==DayPart.Cycle?24/DaySeconds:1/3600f),24);
        public static bool AutomaticLights(Sky sky,DayPart part,float t){
            if(part!=DayPart.Cycle)return Headlamps(sky,part);
            float hour=LocalHour(part,t);
            return hour<6.65f||hour>17.67f||WetWeekend(sky);
        }
        // Older records use "Sunset" to mean a clear evening. No other
        // condition or clock setting is allowed to reuse that key.
        public static Sky Canonical(Sky sky,DayPart part)=>sky==Sky.Day&&part==DayPart.Dusk?Sky.Sunset:sky;
        public static DayPart ClockFor(Sky sky,DayPart part)=>sky==Sky.Sunset?DayPart.Dusk:part;
        public static string CardKey(Sky sky,DayPart part){
            if(part==DayPart.Cycle)part=DayPart.Dawn;
            if(sky==Sky.Sunset||sky==Sky.Day&&part==DayPart.Dusk)return "Sunset";
            if(part==DayPart.Noon)return sky.ToString();
            return sky+"-"+part;
        }
        public static float Hour(DayPart part)=>part switch{
            DayPart.Cycle=>5.333333f,DayPart.Dawn=>5.333333f,DayPart.Morning=>8.5f,DayPart.Dusk=>17.666667f,DayPart.Night=>21,_=>12};
        public static int Texture(Sky sky,DayPart part){
            if(sky==Sky.Rain||sky==Sky.Storm)return 2;
            return sky==Sky.Sunset||part==DayPart.Dusk||part==DayPart.Dawn?1:0;
        }
        // Vary the arrival of the rain across the width of the front.
        // The same phase function is used for water and precipitation.
        public static float Passage(float x,float z){
            float u=x*.0111f-z*.00586f, v=x*.00119f+z*.00216f;
            return u+2.36f*Sin(v)+.947f*Sin(v*2.97f)+.528f*Sin(v*5.13f);
        }
        static float Band(float t,float start,float attack,float stop,float release)
            =>Smooth((t-start)/attack)*(1-Smooth((t-stop)/release));
        static float DynamicRate(float t,float x,float z){
            float q=Wrap(t-Passage(x,z),Period);
            float a=Band(q,16,20,54,20);
            float b=Band(q,168,36,248,23);
            if(a+b==0)return 0;
            float trough=.903f+.085f*Sin(q*.213f-z*.004f-x*.0023f)+.047f*Sin(q*.433f+x*.002f-z*.012f);
            return Max(0,trough*(a*(1.17f+.636f*Band(q,31,9,46,11))+b*(.824f+.667f*Band(q,216,14,233,16))));
        }
        // The response is scaled to the short length of a single event.
        // An intensity of one is the original steady rain programme.
        public static float Rate(Sky sky,float seconds,float x=0,float z=0){
            float t=Max(0,seconds);
            switch(sky){
                case Sky.Dynamic:return DynamicRate(t,x,z);
                case Sky.Storm:return 1.692f+.107f*Sin(t*.159f+x*.0036f-z*.00617f)+.064f*Sin(t*.357f+z*.0083f);
                case Sky.Showers:return Band(t,13,34,84,27);
                case Sky.Clearing:return 1-Smooth((t-6)/35);
                case Sky.Rain:return 1;
                default:return 0;
            }
        }
        // Excess after the surface film reaches saturation. A short cloudburst
        // does not fill the drainage depressions instantly and the deepest
        // pools outlast the rain. The same envelope is evaluated by the road
        // shader in world space when a front is moving across the venue.
        public static float Flood(Sky sky,float seconds,float x=0,float z=0){
            if(sky==Sky.Storm)return 1;
            if(sky!=Sky.Dynamic)return 0;
            float q=Wrap(Max(0,seconds)-Passage(x,z),Period);
            return .938f*Band(q,37,17,56,42)+.562f*Band(q,224,17,243,45);
        }
        public static int GridTyre(Sky sky,int selected){
            if(!WetWeekend(sky)||Compound.All[selected].rain)return selected;
            // The start grid has no earlier pit opportunity. A fast-moving
            // front can cover the circuit before the first lap is over.
            var first=Recommend(sky,0);
            if(first==Tyre.Sport&&Film(sky,57)>.68f)return (int)Tyre.Intermediate;
            return first==Tyre.Sport?selected:(int)first;
        }
        public static Tyre Recommend(Sky sky,float pitExit,float x=0,float z=0){
            float start=Film(sky,pitExit,x,z),mid=Film(sky,pitExit+27,x,z),end=Film(sky,pitExit+65,x,z);
            float film=start*.42f+mid*.34f+end*.24f;
            if(film>.664f||Max(start,mid)>.864f)return Tyre.Rain;
            return film>.35f||Max(start,mid)>.52f?Tyre.Intermediate:Tyre.Sport;
        }
        // Saturation trails the leading edge, and the retained water
        // drains for over a minute after the last drops. The local line
        // cleared by tyres is resolved separately in WaterPaths.
        public static float Film(Sky sky,float t,float x=0,float z=0){
            if(sky==Sky.Rain||sky==Sky.Storm)return 1;
            if(sky==Sky.Dynamic){
                float q=Wrap(t-Passage(x,z),Period);
                return Band(q,18,34,67,87)+.968f*Band(q,172,58,262,82);
            }
            if(sky==Sky.Clearing)
                return (1-.86f*Smooth((t-25)*.00847f))*(1-Smooth((t-137)*.0089f));
            if(sky==Sky.Showers){
                float build=Smooth((t-17)/49);
                float letUp=Smooth((t-103)/112);
                return (.055f+.945f*build)*(1-.678f*letUp);
            }
            return 0;
        }
        public static Weather At(Sky sky,float seconds,bool japan,DayPart part=DayPart.Noon,float x=0,float z=0){
            float t=Max(0,seconds);
            part=ClockFor(sky,part);
            float rate=Rate(sky,t,x,z),wet=Sat(rate),heavy=Sat((rate-1)*1.432f);
            float storm=wet;
            if(sky==Sky.Clearing)storm=1-Smooth((t-14)/72);
            else if(sky==Sky.Showers)storm=(.196f+.804f*Smooth((t-1)/36))*(1-.854f*Smooth((t-94)/52));
            else if(sky==Sky.Dynamic){
                // The anvil arrives before the rain. Its scale is much
                // broader than a car or one particular corner of a track.
                float q=Wrap(t-.279f*Passage(x,z),Period);
                storm=Sat(.986f*Band(q,2,26,71,34)+.974f*Band(q,141,46,267,41));
                storm=Max(storm,.89f*wet);
            }
            float dusk=part==DayPart.Dusk?1:part==DayPart.Dawn?.835f:part==DayPart.Morning?.235f:0;
            float night=part==DayPart.Night?1:0;
            float blueHour=part==DayPart.Dawn?1:0;
            float hour=LocalHour(part,t);
            bool cycle=part==DayPart.Cycle;
            if(cycle){
                // 120:1 race clock. Both sides of midnight meet on the
                // same solar arc, even while seeking backwards in a replay.
                float edge=Abs(hour-12f);
                night=Smooth((edge-6.29f)/1.41f);
                dusk=Smooth((edge-3.32f)/2.67f)*(1-night);
                blueHour=(hour<12?dusk:0);
            }
            // Fraction of diffuse cloud cover is independent of rainfall.
            // Dry cumulus can shade the whole circuit without wetting tyres.
            float broken=sky==Sky.Cloudy?.76f+.061f*Sin(t*.0206f+.74f):0;
            if(Evolving(sky))broken=.78f*Smooth(storm*3.35f);
            float cover=Lerp(Lerp(.177f+.059f*dusk,.748f,broken),.914f,storm);
            float drift=Sin(.0129f*t+.43f);
            float veil=Lerp(Lerp(japan?.142f:.098f,.41f,broken),.93f,storm);
            if(sky==Sky.Cloudy)storm=.338f+.074f*Sin(t*.028f+.52f);
            float elevation=part switch{
                DayPart.Dawn=>3.13f+Min(6.72f,t*.013f),
                DayPart.Morning=>23.45f+Min(6.45f,t*.005f),
                DayPart.Dusk=>Max(2.35f,6.66f-.0117f*t),
                DayPart.Night=>27.6f,
                _=>47.87f-Min(4.3f,t*.003f)};
            if(cycle)elevation=2.07f+49.7f*Max(0,Cos((hour-12)*PI/13.35f))+night*22.74f*Smooth((Abs(hour-12)-7.16f)/3.8f);
            return new Weather {
                clock=t,period=part,night=night,blueHour=blueHour,heavy=heavy,rainfall=rate,
                localHour=hour,altitude=elevation,
                azimuth=cycle?(12-hour)*PI/12:part==DayPart.Dawn?3.121f:part==DayPart.Morning?1.093f:part==DayPart.Night?-.769f:0,
                cloud=Sat(cover+.047f*drift+.079f*heavy+.108f*night*(1-storm)*(1-broken)),
                shower=wet,water=Film(sky,t,x,z),flood=Flood(sky,t,x,z),overcast=storm,
                haze=Sat(veil+.037f*drift+.053f*heavy),evening=dusk,
                windX=-8.11f*t+103*Sin(.018f*t),windZ=3.96f*t,
                ceiling=1760-994*storm-223*heavy-225*broken*(1-storm),thickness=1630+510*storm+181*heavy
            };
        }
    }
}
