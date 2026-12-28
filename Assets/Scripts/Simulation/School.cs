using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Index is a persistent result key. Course positions are centreline metres
    // on the actual tapes, independent of the grid and of the camera pose.
    public sealed class Lesson
    {
        public readonly string title,focus,tip;
        public readonly int course,car,start,finish,kph,box;
        public readonly Sky sky;
        public readonly DayPart period;
        public readonly int[] gates;
        public float HalfWindow=>course==12?1.68f:2.64f;
        public float GateCentre(Road road,int index)
        {
            var sample=road.nodes[gates[index]];
            float edge=sample.width-HalfWindow;
            return Clamp(sample.line,-edge,edge);
        }
        public bool Stop=>box>0;
        public bool Lap=>start<0;
        public Tyre Rubber=>sky==Sky.Rain||sky==Sky.Storm?Tyre.Rain:Model.All[car].Competition?Tyre.RaceMedium:Tyre.Sport;
        public int Distance=>finish-Math.Max(start,0);

        public Lesson(int course,int car,int start,int finish,int kph,string title,string focus,string tip,
            Sky sky=Sky.Day,DayPart period=DayPart.Noon,int box=0,int[] gates=null)
        {
            this.course=course;this.car=car;this.start=start;this.finish=finish;
            this.kph=kph;this.title=title;this.focus=focus;this.tip=tip;
            this.sky=sky;this.period=period;this.box=box;this.gates=gates??Array.Empty<int>();
        }
        public Setup Loan()
        {
            var t=Setup.Factory(car);
            t.tyre=(int)Rubber;
            return t;
        }
        public void Grid(Session s)
        {
            // Keep normal steering, ABS and transmission options. The two
            // optional coaching servos cannot drive a scored exercise for us.
            s.guidanceLocked=true;
            if(Lap)return;
            var e=s.player;
            var v=e.car;
            var node=s.road.At(start);
            float offset=Stop?0:node.line;
            var point=node.Point(offset);
            v.rain=Weather.Film(sky,0,point.x,point.z);
            v.flood=Weather.Flood(sky,0,point.x,point.z);
            v.Reset(start,offset,kph/3.6f);
            e.started=true;e.lapStart=0;
            e.sector=start<s.road.sector1?0:start<s.road.sector2?1:2;
            e.lowBeam=s.LightsAt(e);e.lampTravel=e.lowBeam?1:0;
            if(s.paths!=null){
                e.incomingWater=Weather.Rate(sky,0,v.position.x,v.position.z)*(1-s.road.Roof(start));
                e.wipers.Prime(car,0,e.incomingWater);
            }
        }
    }

    public static partial class DrivingSchool
    {
        public const int Stages=5,PerStage=10,Count=Stages*PerStage,ReferenceCar=2;
        public static readonly string[] Grades={"新手","初级","中级","高级","大师"};
        public static readonly string[] Themes={"起步与制动","循迹与出弯","组合弯线路","极限与天气","整圈考核"};
        public static readonly string[] Codes={"N","B","I","A","M"};
        public static string Code(int id)=>Codes[id/PerStage]+" · "+(id%PerStage+1).ToString("00");
        static Lesson Lap(int course,int car,string title,string focus,string tip,Sky sky=Sky.Day,DayPart period=DayPart.Noon)
            =>new Lesson(course,car,Road.FlyingEntry(Tracks.Code[course]),Tracks.Metres[course],
                Road.EntrySpeed(Tracks.Code[course],sky),title,focus,tip,sky,period);
        public static readonly Lesson[] Lessons={
            // N. A car stops when its reference point rests inside the box.
            new Lesson(3,18,30,222,0,"停在框内","全力起步，在指定区域内停稳",
                "直线加速。接近停车框时松开油门，持续制动至速度归零。",box:18),
            new Lesson(5,23,96,395,70,"把握刹车点","先加速，再精确停住",
                "电机起步很快，留意速度表。若冲出停车框，下次提早几个车位制动。",box:15),
            new Lesson(3,1,70,438,112,"高速急停","在更短的框内完成高速制动",
                "车速翻倍时制动距离远不止翻倍。保持直线，一次踩足刹车。",box:12),
            new Lesson(0,7,42,386,0,"从静止到一号弯","完成起步和第一个右弯",
                "在左侧直线上完成主要减速。看到出口再增加油门，让车自然走宽。"),
            new Lesson(9,21,146,550,72,"找到弯心","贴近左侧内缘后驶向右侧",
                "进弯时看向内侧路肩的后半段。不要为了触碰路肩而过早转向。",period:DayPart.Morning,gates:new[]{405}),
            new Lesson(0,6,661,937,63,"稳住后轴","驾驶后驱车通过短右弯",
                "后轮同时负责加速和横向抓地。先回一点方向，再逐渐加油。",gates:new[]{829}),
            new Lesson(1,12,562,944,72,"前轮的工作量","减少驱动转向不足",
                "如果越踩油门车头越往外推，稍微收油，等车头指向出口再加速。"),
            new Lesson(7,19,130,724,90,"上坡制动","利用上坡减速，通过右弯",
                "坡顶会遮住出口。以右弯内侧路肩为参照，避免抢先切入。"),
            new Lesson(4,22,397,741,80,"慢弯的耐心","驶过右侧紧发夹",
                "保持在外侧，等车头接近弯心再收紧线路。油门太早会挤掉出口。",Sky.Cloudy),
            new Lesson(3,1,342,1087,101,"主直道尽头","从长直道进入下坡右弯",
                "把直道末端的大部分速度先减掉。右弯后仍在下坡，回正时再全油门。"),

            // B. Single corners with increasing speed and weight transfer.
            new Lesson(2,9,330,956,132,"双弧一号弯","由高速右弯过渡到更紧的右弯",
                "第一段不要贴死内线。留出空间收紧第二段，等出口打开再加速。",gates:new[]{695,809}),
            new Lesson(1,25,183,658,105,"迟到的弯心","通过下坡左发夹",
                "第一次接近左内缘后让车略向外走，再对准第二段内缘。",period:DayPart.Dawn,gates:new[]{462}),
            new Lesson(7,14,1005,1738,108,"坡顶发夹","上坡制动，四驱出弯",
                "从左侧减速。车头转过坡顶后再利用四驱牵引，不要用油门硬推车头。"),
            new Lesson(4,26,70,470,109,"越过盲坡","在坡顶前完成主要减速",
                "右弯后路面突然下降。在车轮卸载前转好车头，谷底压缩时轻柔回正。"),
            new Lesson(3,15,1352,1843,112,"长弧的平衡","守住高速右弯的半径",
                "先用稳定的小油门保持车身平衡。方向盘越打越多，通常说明入弯太快。"),
            new Lesson(0,36,981,1568,92,"为直道做准备","延后转向，优先右发夹出口速度",
                "在左侧收好速度，等车头指向远处直道再增加增压负荷。",gates:new[]{1209}),
            new Lesson(2,8,2577,3157,123,"慢弯带刹车","从快速右弧切进左发夹",
                "开始向左转动方向盘时逐渐松刹车。中置车后轴很轻，别突然收油。"),
            new Lesson(9,2,1104,1917,137,"紧弯后的长直道","晚切左发夹，尽早拉直车身",
                "先摆正车辆，把弯心留在后半段。少损失一点出口速度，整条直道都会受益。",period:DayPart.Dusk),
            new Lesson(11,27,1535,2131,132,"高扭矩后驱","控制慢速右弯的后轮滑移",
                "二挡附近扭矩充足。若后轮开始横移，减小油门并沿出口回正。",Sky.Cloudy),
            new Lesson(5,4,4613,5650,166,"长右弯加速","用稳定油门带过逐渐打开的弯道",
                "入弯后不要突然卸掉后轴负荷。过了最紧处，随着半径增大逐步开油。"),

            // I. Link corners. The exit of one turn is the next turn's entry.
            new Lesson(0,0,337,925,86,"左右节奏","从连续变向过渡到两个慢弯",
                "减小第一次转向，把车摆到更有利的一侧。发夹之间留一次明确的回正。"),
            new Lesson(2,15,891,1834,123,"上坡连续弯","保持左右变向的节奏",
                "每次过弯前先看下一个弯心。逐次减小多余修正，保留最后左弯的空间。",gates:new[]{1103,1214,1361,1726}),
            new Lesson(8,9,388,1118,139,"三段变向","穿过左、右、左组合弯",
                "在左弯前一次完成大部分制动。切入时避开高路肩，最后一弯优先加速。"),
            new Lesson(5,8,3672,4418,158,"快速切线","稳定越过左、右、左高速组合",
                "先处理最紧的左弯。第二段让车略离开内侧，确保最后一次向左时可以开油。"),
            new Lesson(1,2,2119,2904,112,"落差与盲弯","通过山顶急左急右和下坡长弯",
                "坡顶前减到可控速度，左转后提早看右侧出口。落地压缩时不要急打方向。",gates:new[]{2468,2513}),
            new Lesson(3,35,2519,3362,151,"低速组合与上坡","在急右后连接左、右和上坡右弯",
                "第一个右弯要慢，别压上高内缘。把下一次加速留给车身回正的瞬间。"),
            new Lesson(6,28,2153,2897,159,"放弃第一个弯","为最后右弯留出更大半径",
                "先进入右、左弯，第二次转向后不要全速向外冲，留出最后一个右弯的入口。",Sky.Cloudy),
            new Lesson(2,5,3677,4419,143,"双弯心长左弯","控制中段速度，尽早拉直出弯",
                "第一个左弧允许向外漂一点。第二个左弧再贴向内侧，保持直道初速。",gates:new[]{3945}),
            new Lesson(7,0,3410,4254,158,"下坡双右","精确衔接两次右转",
                "快速右弯后尽早摆到左侧。最后右弯仍在下坡，刹车比平路再提前一点。",period:DayPart.Morning),
            new Lesson(8,3,2090,3106,129,"坡底重心转换","下坡左弯后攀过右侧复合弯",
                "顺着落差逐步制动。先通过第一段右弧，再收紧内侧，避免在坡底猛打方向。"),

            // A. Weather, light, banking and speed.
            new Lesson(3,2,84,533,118,"湿地刹车标记","在雨中完成精确停车",
                "雨胎也需要更长距离。以停车框剩余米数为参照，在直线状态下持续制动。",Sky.Rain,DayPart.Morning,16),
            new Lesson(4,6,411,1120,72,"细雨中的后驱车","平顺通过湿地右、左慢弯",
                "湿路肩很滑，优先保留干净的沥青接触。轻踩油门，等车身摆正再加速。",Sky.Rain),
            new Lesson(12,32,319,1956,211,"高倾角弯道","稳定通过倾斜弯道和回正过渡",
                "沿内侧保留安全距离，方向保持连续。倾角消退时逐渐松开转向，不去追逐护墙。",period:DayPart.Dusk,gates:new[]{757,1100,1330,1490}),
            new Lesson(10,2,1393,2501,133,"灯下的墙面","穿越狭窄城市高架的连续弧线",
                "看向灯光照到的远处路面。弯心处离墙保留半个车宽，避免在阴影中追着护栏开。",period:DayPart.Night,gates:new[]{1702,2199,2371}),
            new Lesson(11,16,2380,3732,155,"旧赛车与坡顶","控制重刹车前后的车尾",
                "上坡左弯为之后的慢右弯留出制动空间。先让车身回正，再施加较大的制动力。"),
            new Lesson(6,34,698,1905,152,"压缩与卸载","在谷底入弯，越过快速坡顶",
                "入谷时从左侧穿过，沿坡向右爬升。上坡阶段完成主要转向，坡顶只做小修正。",gates:new[]{1067,1155,1296}),
            new Lesson(9,32,3833,4800,134,"夜间寻找制动点","穿过泛光灯下的低速弯群",
                "提前看前方路缘，不依赖灯光亮度判断距离。慢右弯出口不要过早贴到左边。",period:DayPart.Night),
            new Lesson(7,5,1765,3273,161,"暴雨中的下坡","在积水和坡度变化中保持抓地",
                "提前直线减速，给轮胎留出排水时间。在下坡左弧保持小油门，避开外侧积水。",Sky.Storm),
            new Lesson(2,31,4466,5705,198,"高速到极慢速","左弧后准确制动，穿过减速弯",
                "高速左弯后尽快拉直车辆。以右弯入口为基准制动，第一段宁慢一点，也要保住第二段。"),
            new Lesson(6,33,4110,5579,170,"耐力原型车","在变向中管理高速下压力",
                "高速弯有额外的空气动力抓地。进入更慢的右弯时，及时补上机械抓地需要的减速。",period:DayPart.Dusk),

            // M. Warm-up to the line, then exactly one clean lap.
            Lap(0,6,"筑波 · 惯性","用小排量后驱车保留速度",
                "最慢的两个发夹决定起步加速。少做多余修正，特别留意最后右弯的出弯速度。"),
            Lap(1,26,"拉古纳 · 坡度","盲坡上下的整圈节奏",
                "前半圈提前给制动点留出余量。山顶左、右组合后，在下坡时稳住后轴。",period:DayPart.Morning),
            Lap(4,1,"布兰兹 · 湿线","驾驶前驱车完成干净的雨圈",
                "慢弯出口的前轮需要兼顾转向和驱动。用较浅的油门走完最后一点弧线。",Sky.Rain),
            Lap(3,2,"富士 · 刹车点","权衡直道初速和末段慢弯",
                "一号弯不要过度减速。抓紧最后上坡路段的弯心，沿主直道右弯出口平稳加速。"),
            Lap(10,5,"东京 · 夜行","在城市围墙内保持全程精度",
                "用车道线辅助判断车宽。连续起伏中少做突然修正，车尾和墙面之间也要留出空间。",period:DayPart.Night),
            Lap(8,3,"伊莫拉 · 轻触","高路肩与坡地上的中置跑车",
                "避免用两只内侧车轮同时压过陡峭路肩。下坡先卸掉速度，再逐步增加转向。",Sky.Cloudy),
            Lap(9,32,"亚斯 · 入夜","用赛车完成慢弯和长直道的衔接",
                "发夹后尽早拉直出弯，长直道尽头保留刹车余量。最后一段不要在窄弯追求过早加速。",period:DayPart.Night),
            Lap(11,34,"海岸 · 暴雨","暴雨中完成整圈后驱赛车考核",
                "雨胎仍怕急转和积水。长左弯保持均匀油门，右侧发夹尽可能先直线减速。",Sky.Storm),
            Lap(2,17,"铃鹿 · 连贯","用原型车跑过高速与极慢组合",
                "前半圈用转向节奏换取平均速度。长左弯出口提前回正，最后减速弯别越过界线。"),
            Lap(6,33,"斯帕 · 最终考核","在高低落差中完成一整圈",
                "第一发夹出弯决定上坡初速。高速段保持耐心，最后右、左减速弯仍要完整留在场内。",period:DayPart.Dusk)
        };
    }
}
