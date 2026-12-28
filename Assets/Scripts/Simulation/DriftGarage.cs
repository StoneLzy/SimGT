using System;
using System.Collections.Generic;
using static SimGT.Stencil;

namespace SimGT
{
    // Local club cars, independently owned from the workshop suggestions
    // and the grip/road editions. All parts remain adjustable after delivery.
    public static class DriftGarage
    {
        public const string Group="漂移工房";
        public static readonly string[] Models={"Trueno","Altezza","E36","FD","Supra"};
        public static bool Includes(int car)=>Array.IndexOf(Models,Model.All[car].file)>=0;
        public static string Title(int car)=>Model.All[car].file switch{
            "Trueno"=>"赤松短轴","Altezza"=>"夜航四门","E36"=>"北环侧滑",
            "FD"=>"绯红转子","Supra"=>"涡流直六",_=>throw new ArgumentException("Unsupported drift chassis")};
        public static string Detail(int car)=>Model.All[car].file switch{
            "Trueno"=>"轻量短终传，二挡小半径练习，保留转速",
            "Altezza"=>"四门长轴，渐进增压，适合练习连续反打",
            "E36"=>"自然吸气直六，油门线性，适合中速长弯",
            "FD"=>"低惯量转子，快转向，适合左右连续换向",
            "Supra"=>"高增压直六，延长二三挡，适合大弧线",
            _=>throw new ArgumentException("Unsupported drift chassis")};
        public static Setup Make(int car){
            string model=Model.All[car].file;
            var t=Setup.Factory(car);
            t.rack=2;t.clutchLsd=2;t.driftControls=true;
            t.SelectArches(2);t.SelectStrut(1);
            t.ecu=t.intake=t.exhaust=3;t.weight=2;t.flywheel=1;
            t.cooling=3;t.brakes=2;t.pads=2;
            t.tyre=(int)Tyre.Drift;
            t.lsd=79;t.driveLock=33;t.coastLock=21;t.preload=48;
            t.ride=-26;t.finalDrive=110;t.handForce=25;
            t.camberF=30;t.camberR=10;t.toeF=-10;t.toeR=6;
            t.springF=120;t.springR=115;t.pressureF=204;t.pressureR=236;
            t.sectionR=0;t.sectionF=10;t.gear2=108;t.gear3=109;t.arb=44;
            t.downforce=22;t.splitter=t.skirts=t.diffuser=1;
            t.bumpR=-5;t.reboundR=8;t.rearHeight=2;t.clear=7;t.caliper=0xc13c22+1;
            const int cream=0xfff1da, graphite=0x171824, ochre=0xffac29, white=0xfafbf6;
            var marks=new List<Mark>(8);
            void Ink(int body,int pearl,int wheel,int rim,int number,int flake){
                t.enamel=body+1;t.pearl=pearl+1;t.alloy=wheel+1;t.number=number;t.rims=rim;
                t.flake=flake+1;t.finish=flake>20?1:0;
            }
            void Shape(Stencil kind,int rgb,int x,int y,int w,int h,int angle=0,string text="",bool top=false){
                marks.Add(new Mark{side=(int)(top?PlaneSide.Upper:PlaneSide.Left),pair=!top,
                    x=x,y=y,w=w,h=h,angle=angle,rgb=rgb,alpha=100,shape=(int)kind,text=text});
            }
            switch(model){
                case "Trueno":
                    t.rack=1;t.turbo=2;t.finalDrive=119;t.gear2=106;t.gear3=107;t.gear4=104;
                    t.springF=113;t.springR=114;t.damping=106;t.lsd=72;t.weight=3;
                    t.pressureR=246;t.camberF=25;t.camberR=5;t.sectionF=5;
                    Ink(0xffd8ad,0xe66534,0x4b3b34,6,86,9);
                    Shape(Band,0x732223,0,-241,1170,122);
                    Shape(Band,0xe55226,0,-159,1170,22);
                    Shape(Band,0x732223,0,-132,1170,10);
                    Shape(Stencil.Type,0x732223,-10,-64,192,68,0,"SLALOM 86");
                    Shape(Stencil.Type,cream,12,-230,134,39,0,"CLUB SPORT");
                    Shape(Band,0x732223,-310,296,15,331,0,"",true);
                    break;
                case "Altezza":
                    t.turbo=2;t.turboBand=1;t.camberF=34;t.camberR=11;
                    t.ride=-37;t.skirts=2;t.toeR=9;t.lsd=82;t.gear3=107;t.gear4=104;
                    t.antiLag=1;t.seatR=3;t.wing=1;
                    Ink(0x292447,0x8371ac,0xe1dada,5,16,74);
                    Shape(Wedge,0xc8b0f4,195,-176,774,86,13);
                    Shape(Band,0xb68cdc,349,-119,382,42,13);
                    Shape(Flash,0xdd5175,265,-105,568,96,12);
                    Shape(Stencil.Type,white,-84,-89,231,51,0,"MIDNIGHT");
                    Shape(Stencil.Type,0xeeb1b9,-120,-146,157,28,0,"SXE10  +  16");
                    Shape(Band,0xe68d90,210,322,19,251,-15,"",true);
                    break;
                case "E36":
                    t.turbo=0;t.gear2=105;t.finalDrive=113;t.clutchLsd=2;t.lsd=74;
                    t.toeF=-7;t.toeR=8;t.pressureR=229;t.camberF=32;t.flywheel=2;
                    t.damping=113;t.barF=-4;t.ride=-31;t.wing=1;
                    Ink(0x487060,0xcad6a2,0xf2dbc0,12,36,54);
                    Shape(Band,cream,0,-222,1130,60);
                    Shape(Band,ochre,0,-176,1130,11);
                    Shape(Band,graphite,36,-81,117,251);
                    Shape(Stencil.Type,cream,36,-73,87,138,0,"36");
                    Shape(Stencil.Type,graphite,-105,-216,135,36,0,"BAVARIA");
                    Shape(Band,cream,-165,350,71,282,0,"",true);
                    Shape(Band,ochre,-219,350,14,282,0,"",true);
                    break;
                case "FD":
                    t.turbo=1;t.turboBand=1;t.antiLag=1;t.reboundR=4;t.camberF=31;
                    t.lsd=78;t.pressureR=221;t.skirts=2;t.wing=1;t.seatR=2;t.flywheel=2;
                    t.rack=2;t.ride=-30;t.finalDrive=108;t.gear2=105;t.gear3=104;
                    Ink(0xb31f36,0xf05a37,0x453d3a,11,7,48);
                    Shape(Wedge,graphite,201,-87,670,240,11);
                    Shape(Band,ochre,232,-64,581,19,11);
                    Shape(Bars,cream,263,-49,107,247,-19);
                    Shape(Stencil.Type,cream,-66,-96,170,70,0,"R - 07");
                    Shape(Stencil.Type,cream,-67,-156,158,27,0,"TWIN ROTOR");
                    Shape(Wedge,graphite,134,299,325,347,-15,"",true);
                    Shape(Band,ochre,67,304,16,330,-15,"",true);
                    break;
                case "Supra":
                    t.turbo=3;t.weight=1;t.finalDrive=102;t.gear2=101;t.gear3=102;
                    t.camberF=37;t.camberR=12;t.wing=t.splitter=t.diffuser=t.skirts=2;
                    t.lsd=86;t.driveLock=40;t.coastLock=24;t.preload=55;
                    t.springF=131;t.springR=119;t.damping=121;t.reboundF=9;
                    t.ride=-29;t.pressureR=225;t.sectionF=20;t.sectionR=10;t.toeR=12;
                    Ink(0x265694,0x89c2e8,0xddddda,7,80,60);
                    t.bonnet=0x191e28+1;
                    Shape(Wedge,0x102041,104,-157,1053,260,7);
                    Shape(Wedge,white,56,-107,1055,93,9);
                    Shape(Flash,0x84e8f1,135,-128,701,117,9);
                    Shape(Band,graphite,-41,-72,109,224);
                    Shape(Stencil.Type,white,-41,-61,87,125,0,"80");
                    Shape(Stencil.Type,0x84e8f1,-39,-158,85,27,0,"JZA");
                    Shape(Stencil.Type,white,222,-61,170,39,9,"TWIN CAM");
                    Shape(Band,0x84e8f1,215,350,45,323,-10,"",true);
                    break;
                default:throw new ArgumentException("Unsupported drift chassis");
            }
            t.marks=marks.ToArray();t.NormaliseEngineering();t.NormaliseGears();t.NormaliseDesign();
            return t;
        }
    }
}
