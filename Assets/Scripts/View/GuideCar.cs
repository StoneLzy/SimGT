using UnityEngine;

namespace SimGT
{
    public sealed partial class RoadCar
    {
        int guideStep=-1;
        internal void GuideOpacity(float visibility)
        {
            int step=Mathf.RoundToInt(visibility*48);
            if(!ghost||step==guideStep)return;
            materials.FadeGuide(step/48f);
            guideStep=step;
        }

        static CarPose GuidePose(in TraceFrame p)
        {
            var q=new CarPose{
                center=p.centre.XYZ(p.y),pitch=p.pitch,roll=p.roll,yaw=p.yaw,
                speed=p.speed,gear=p.gear,rpm=p.rpm,throttle=p.gas,brake=p.brake,
                stopLight=p.stop,steer=p.steer,lampTravel=p.lamp,recordedLamps=true,
                heights=new Vector4(p.fl.height,p.fr.height,p.rl.height,p.rr.height),
                wheelTurn=new Vector4(p.fl.steer,p.fr.steer,p.rl.steer,p.rr.steer),
                wheelSpin=new Vector4(p.fl.spin,p.fr.spin,p.rl.spin,p.rr.spin),
                wheelRate=new Vector4(p.fl.omega,p.fr.omega,p.rl.omega,p.rr.omega),
                travel=new Vector4(p.fl.travel,p.fr.travel,p.rl.travel,p.rr.travel)
            };
            return q;
        }
        internal static bool GuideAt(GuideTrace tape,float seconds,out CarPose pose)
        {
            pose=default;
            if(!tape.Pair(seconds,out var a,out var b,out float t,out var offset,out var rise))return false;
            pose=CarPose.Interpolate(GuidePose(a),GuidePose(b),t,b.clock-a.clock);
            pose.center+=offset.XYZ(rise);
            return true;
        }
    }
}
