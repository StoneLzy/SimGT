using static System.MathF;

namespace SimGT
{
    // Wheel designs in save ID order. kg and kg m² per corner at a 330 mm
    // rolling radius, relative to OEM. Dish depth, spoke mass and the outer
    // ring matter independently. Menu order has no physical significance.
    public readonly struct WheelDesign
    {
        public readonly string name;
        public readonly float kg,moment;
        WheelDesign(string label,float mass,float inertia){name=label;kg=mass;moment=inertia;}
        public static readonly WheelDesign[] All={
            new WheelDesign("原装",0,0),             new WheelDesign("分叉五辐",-.75f,-.034f),
            new WheelDesign("轻量六辐",-1.50f,-.073f),new WheelDesign("涡轮十辐",-.96f,-.050f),
            new WheelDesign("双星五辐",-1.12f,-.042f),new WheelDesign("深唇网格",.46f,.032f),
            new WheelDesign("复古八辐",-.34f,-.020f), new WheelDesign("宽面五辐",.18f,.011f),
            new WheelDesign("拉力多辐",-.70f,-.043f), new WheelDesign("导风盘",.72f,.040f),
            new WheelDesign("三叶星",-.17f,-.013f), new WheelDesign("弯刃七辐",-1.26f,-.066f),
            new WheelDesign("双六细辐",-1.05f,-.057f),new WheelDesign("旋翼盘",.21f,.017f),
            new WheelDesign("赛道九辐",-1.69f,-.081f)
        };
    }
    public sealed partial class Setup
    {
        public int skirts,diffuser;
        public WheelDesign Wheel=>WheelDesign.All[SMath.Limit(rims,0,WheelDesign.All.Length-1)];
    }
    // Coefficients are estimates for bolt-on parts, in square metres. A
    // rear diffuser shifts pressure rearward without acting as a second wing.
    public readonly struct GroundKit
    {
        public readonly float front,floor,rear,drag,mass;
        public GroundKit(Setup t, Model m){
            float width=ClampWidth(m.width);
            float rearRamp=t.diffuser==2?.117f:t.diffuser==1?.024f:0;
            float sides=t.skirts==2?.033f:t.skirts==1?.009f:0;
            float seal=1+.045f*t.skirts;
            float occlusion=1-.32f*SMath.Sat((-t.RearRide-48)/29f);
            front=t.splitter==2?.195f*width:t.splitter==1?.127f:0;
            rear=rearRamp*width*occlusion*seal;
            floor=sides*Min(1.15f,m.wheelbase/2.55f)*(1+.07f*t.splitter);
            drag=.056f*front+.0043f*t.diffuser+.0018f*t.skirts+.016f*rear;
            mass=(t.splitter==2?2.05f:t.splitter*1.25f)+t.skirts*1.35f+(t.diffuser==2?3.45f:t.diffuser*1.48f);
        }
        static float ClampWidth(float width)=>Max(.8f,Min(1.18f,width/1.82f));
    }
}
