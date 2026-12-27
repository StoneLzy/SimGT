using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Distances are in metres. Strength describes material and coverage,
    // before spreading loss. Separate side paths stay attached to the road
    // when the camera orbits the car, even in a recorded pit stop.
    public struct AcousticSpace
    {
        public float left,right,height,leftGain,rightGain,topGain;
        public float diffuse,enclosure;
        public V2 axis;

        // Equivalent reflected source relative to the microphone. Delay
        // is excess path length over the dry sound. A broadcast camera on
        // the other side of a wall must not hear a negative delay.
        public void Path(bool positive,V2 mic,float up,V2 ear,out float extra,out float pan,out float gain){
            float d=positive?right:left;
            var delta=axis*(positive?2*d:-2*d)-mic;
            float direct=Sqrt(mic.Sq+up*up);
            float bounce=Sqrt(delta.Sq+up*up);
            pan=Clamp(delta.Dot(ear)/Max(1,bounce),-.91f,.91f);
            extra=Clamp(bounce-direct,.89f,95f);
            float opposite=Smooth((d+.8f-(positive?1:-1)*mic.Dot(axis))/1.71f);
            gain=(positive?rightGain:leftGain)*opposite*Min(1,(3.5f+direct)/(3.5f+bounce));
        }
    }

    public sealed partial class Road
    {
        readonly byte[] soundMap;
        public AcousticSpace Space(float station,V2 source,bool pit=false)
        {
            float s=pit?Signed(station):Wrap(station);
            if(pit&&(s<entry||s>exit)){pit=false;s=Wrap(station);}
            var node=At(s);
            var axis=node.t.Right;
            var origin=node.p;
            if(pit){
                origin=ServicePoint(s,FastLane(s,node.lane));
                float u=Max(entry,s-1),v=Min(exit,s+1);
                axis=(ServicePoint(v,FastLane(v,At(v).lane))-ServicePoint(u,FastLane(u,At(u).lane))).Unit.Right;
            }
            float offset=(source-origin).Dot(axis);
            if(soundMap==null)return new AcousticSpace{axis=axis};
            int j=(int)Floor(s);float mix=s-j;
            int a=8*(pit?length+j-entry:Index(j));
            int b=pit?System.Math.Min(a+8,soundMap.Length-8):8*Index(j+1);
            float Read(int lane)=>Lerp(soundMap[a+lane],soundMap[b+lane],mix);
            float low=Read(2)/255,high=Read(5)/255;
            float leftW=Read(1)/255,rightW=Read(4)/255;
            float aperture=Read(7)/255,tunnel=Roof(s,pit);
            // A short bridge gives a ceiling return. Long tails require
            // side walls AND sustained cover, not just a timing gantry.
            float enclosure=Max(tunnel,aperture*Min(low,high)*.55f);
            return new AcousticSpace{
                left=Max(.7f,Read(0)*.25f+offset),leftGain=leftW,
                right=Max(.7f,Read(3)*.25f-offset),rightGain=rightW,
                height=Max(1.2f,Read(6)*.125f),topGain=aperture,
                diffuse=Sat(.45f*(low+high)+.16f*Min(low,high)),enclosure=enclosure,axis=axis
            };
        }
    }
}
