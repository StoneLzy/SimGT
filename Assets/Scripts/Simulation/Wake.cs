using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Single wake model shared by the driver, opponents and brake guidance.
    // 'draft' is dimensionless. Network prediction already carries this state.
    internal static class Wake
    {
        internal static float Coverage(Vehicle follower,Vehicle leader,float gap)
        {
            if(gap<=0||gap>=58)return 0;
            float breadth=.5f*(follower.spec.fit.width+leader.spec.fit.width);
            float side=Abs(follower.d-leader.d);
            if(side>breadth+.9f)return 0;
            float clearance=gap-.5f*(follower.spec.model.length+leader.spec.model.length);
            // Air recovers with distance. An overlapping car pulls out of
            // the pocket smoothly, including a non-contact pass on one line.
            float distance=Max(0,clearance);
            float coverage=Smooth((clearance+2.4f)/2.4f)*
                Smooth((53-distance)/39)/(1+.019f*distance);
            float span=breadth+.016f*distance;
            coverage*=1-Smooth(side/span);
            float tow=Smooth((leader.GroundSpeed-6)/23)*Smooth((follower.GroundSpeed-3)/18);
            return coverage*tow;
        }
        internal static float Drag(float flow)=>1-.221f*flow;
        internal static float Load(float flow)=>1-.162f*flow;
        // Reduced front load moves the pressure centre aft. Keep it within
        // the wheelbase even for an extreme rear-biased wing adjustment.
        internal static float Centre(Spec spec,float flow){
            if(flow<=0||spec.clA<=0)return spec.aeroZ;
            return Max(-spec.rear,spec.aeroZ-.033f*flow*spec.model.wheelbase*Smooth(spec.clA/.92f));
        }
    }

    public sealed partial class Session
    {
        // Sample all pairs before any car has advanced. Both halves of an
        // overtake use the same time, regardless of roster or grid order.
        void UpdateWake()
        {
            if(field.Length<2)return;
            foreach(var e in field){
                var car=e.car;
                if(e.Guided||e.done||e.rescueWait>0||car.GroundSpeed<3){car.draft=0;continue;}
                float air=0;
                foreach(var q in field){
                    if(q==e||q.Guided||q.done||q.rescueWait>0)continue;
#if SIMGT_ONLINE
                    if(room!=null&&room.Gone(q.id))continue;
#endif
                    float gap=road.Signed(q.car.s-car.s);
                    if(gap>0&&gap<58)air=Max(air,Wake.Coverage(car,q.car,gap));
                }
                // 60 Hz. Build over ~0.12 s and clear twice as quickly on
                // pulling out. A train of cars cannot stack drag reductions.
                car.draft=Lerp(car.draft,air,air>car.draft?.1297f:.2425f);
                if(car.draft<.00001f)car.draft=0;
            }
        }
    }
}
