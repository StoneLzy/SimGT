using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] detailSets={"动力与配重","悬挂","差速器","制动与空力"};
        static readonly string[] turbos={"均衡","低转速","高转速"};
        static readonly string[] lagModes={"关闭","弱","强"};
        static readonly string[] padsMenu={"原装","街道","运动","耐力赛"};
        int detailSet;
        static string ModText(int value)=>value.ToString("+0;-0;0")+" %";
        void EngineeringPanel(Setup a){
            SectionTitle("精细调校","SETUP SHEET",236);
            int sel=Choices(Bed-4,285,SpaceWork+8,48,detailSets,detailSet,out _);
            if(sel>=0&&sel!=detailSet){detailSet=sel;hardwareClock=interfaceClock;}
            float y=352;
            string help;
            const float h=55;
            void Adjust(ref int raw,string label,int lo,int hi,bool enabled=true){
                Dial(ref raw,label,y,lo,hi,"",ModText(raw),enabled,h);y+=h;
            }
            void Choice(ref int value,string title,string[] options,bool enabled=true){
                Select(Bed-9,y,SpaceWork+17,h,title,ref value,options,enabled);y+=h;
            }
            switch(detailSet){
                case 0:
                    int power=100-a.powerCut;
                    if(Dial(ref power,Current.Electric?"电机输出上限":"电脑输出上限",y,50,100," %",null,true,h))a.powerCut=100-power;
                    y+=h;
                    if(!Current.Electric){
                        int airflow=100-a.restrictor;
                        if(Dial(ref airflow,"进气限流器",y,70,100," %",null,true,h))a.restrictor=100-airflow;
                        y+=h;
                    }
                    Dial(ref a.ballast,"配重质量",y,0,200," kg",null,true,h);y+=h;
                    string pos=a.ballastPosition==0?"中央":(a.ballastPosition<0?"前  ":"后  ")+Mathf.Abs(a.ballastPosition);
                    Dial(ref a.ballastPosition,"配重位置",y,-50,50,"",pos,a.ballast>0,h);y+=h;
                    if(Current.Electric){
                        Dial(ref a.response,"松电门回收力度",y,0,100," %",null,true,h);y+=h;
                        Choice(ref a.intake,"动能回收器",Grades);
                        Choice(ref a.exhaust,"逆变器",Grades);
                        help="电池接近满电时，能量回收会逐渐减弱。";
                    }else{
                        Choice(ref a.turbo,"涡轮套件",Grades);
                        Choice(ref a.turboBand,"增压特性",turbos,a.TurboFitted);
                        Choice(ref a.antiLag,"偏时点火",lagModes,a.TurboFitted);
                        help=a.TurboFitted?"偏时点火可在收油时维持增压，代价是额外油耗。":"限流对高转影响更大。安装涡轮后可调增压特性。";
                    }
                    break;
                case 1:
                    Adjust(ref a.bumpF,"前压缩阻尼",-35,40);
                    Adjust(ref a.bumpR,"后压缩阻尼",-35,40);
                    Adjust(ref a.reboundF,"前回弹阻尼",-35,40);
                    Adjust(ref a.reboundR,"后回弹阻尼",-35,40);
                    Adjust(ref a.barF,"前防倾杆刚度",-45,55);
                    Adjust(ref a.barR,"后防倾杆刚度",-45,55);
                    int rear=a.RearRide;
                    if(Dial(ref rear,"后轴高度调整",y,Mathf.Max(-38,a.ride-18),Mathf.Min(22,a.ride+18)," mm",null,true,h))a.rearHeight=rear-a.ride;
                    help="百分比基于悬挂页的设置。前轴高度调整为 "+a.ride+" mm。";
                    break;
                case 2:
                    bool lockable=a.lsd>0;
                    Dial(ref a.lsd,"限滑强度",y,0,100," %",null,true,h);y+=h;
                    Adjust(ref a.preload,"预紧力",-60,100,lockable);
                    Adjust(ref a.driveLock,"加速锁止",-60,80,lockable);
                    Adjust(ref a.coastLock,"减速锁止",-60,80,lockable);
                    if(Current.drive==Drive.AWD){
                        Adjust(ref a.frontLock,"前轴锁止修正",-60,100,lockable);
                        Choice(ref a.centre,Current.ElectricFront?"混动前轴":"四驱控制",Current.ElectricFront?Deployment:Centres);
                        if(a.centre==0)Dial(ref a.response,"前轴介入强度",y,0,100," %",null,true,h);
                        else Dial(ref a.driveSplit,Current.ElectricFront?"前轴电驱上限":"前轴扭矩分配",y,5,75," %",null,true,h);
                    }else{
                        Word(Current.drive==Drive.FF?"前轴驱动":"后轴驱动",Bed+4,625,18,cloud);
                        Word(Current.eCVT?"松油时前桥回收动能，较高预紧力会更早限制轮速差。":"收油和降挡影响减速锁止。较高预紧力会更早限制轮速差。",Bed+4,669,18.2f,pearl);
                    }
                    help=lockable?"提高锁止可减少内侧轮空转，但可能影响入弯。":"限滑强度为零，左右车轮可以自由差速。";
                    break;
                default:
                    Choice(ref a.pads,"刹车片",padsMenu);
                    Dial(ref a.bias,"前轴制动力",y,48,78," %",null,true,h);y+=h;
                    Adjust(ref a.handForce,"手刹力度",-40,40);
                    Choice(ref a.splitter,"前部套件",Lips);
                    Adjust(ref a.frontAero,"前下压力修正",-30,60,a.FrontDevice);
                    Choice(ref a.wing,"尾翼",Wings);
                    Dial(ref a.downforce,"尾翼角度设定",y,0,100," %",null,a.wing>0,h);
                    help=a.pads==3?"耐力刹车片需要热起来。冷车时请预留更多制动距离。":
                         a.FrontDevice?"增加前下压力能改善高速转向，也会增加风阻。":"安装前部套件后可以调节前下压力。";
                    break;
            }
            Type(help,Bed+3,747,SpaceWork-6,43,FitLabel(help,18,SpaceWork-10,Face.CN),cloud);
        }
        void EngineeringReadout(Spec now,Spec previous){
            const float x=779,w=412;
            if(detailSet==0){
                Letter("WEIGHT DISTRIBUTION",x,810,w,25,15,honey);
                float ratio=now.frontFraction;
                Word("前轴   "+(ratio*100).ToString("F1")+" %",x,854,18,pearl);
                Word((100-ratio*100).ToString("F1")+" %   后轴",x,854,18,pearl,w,Align.R);
                Panel(x,899,w,9,4,slate);
                Panel(x,899,w*ratio,9,4,ice);
                Dot(x+w*ratio,903.5f,7.3f,frost);
                Box(x+w*previous.frontFraction,888,2,30,honey);
                Word("重心高度    "+(now.cg*1000).ToString("F0")+" mm",x,919,17,mistGrey);
            }else if(detailSet==3){
                Letter("PAD RESPONSE",x,813,w,28,16,honey);
                var t=now.setup;
                Word("冷态  30°C",x,855,19,cloud);Word("热态  500°C",x+211,855,19,cloud);
                Title((t.PadGrip(30)*100).ToString("F0")+" %",x,889,173,49,30,frost);
                Title((t.PadGrip(500)*100).ToString("F0")+" %",x+211,889,173,49,30,frost);
            }else{
                var perf=now.Test;
                Letter("CHASSIS ESTIMATE",x,813,w,28,16,honey);
                Word("低速弯  75 km/h",x,855,19,cloud);Word("高速弯  190 km/h",x+211,855,19,cloud);
                Title(perf.corner.ToString("F2")+" g",x,889,173,49,30,frost);
                Title(perf.fastCorner.ToString("F2")+" g",x+211,889,173,49,30,frost);
            }
        }
    }
}
