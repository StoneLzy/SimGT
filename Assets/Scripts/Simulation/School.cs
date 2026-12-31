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
        // One review note per interval between consecutive blue gates
        // (including the approach and exit), or per sector on a flying lap.
        public readonly string[] review;
        public float HalfWindow=>course==12?1.68f:2.64f;
        public float GateCentre(Road road,int index)
        {
            var sample=road.nodes[gates[index]];
            float edge=sample.width-HalfWindow;
            return Clamp(sample.line,-edge,edge);
        }
        public bool Stop=>box>0;
        public bool Lap=>start<0;
        // Wording is shared by Unity's academy and the native handheld HUD.
        public string Assignment=>Stop?"车身中心停在 "+box+" 米绿框内":
            Lap?"滚动发车，过线后计时一圈":gates.Length>0?"车身中心穿过 "+gates.Length+" 道蓝门":"通过方格旗标记";
        readonly Tyre? rubber;
        public Tyre Rubber=>rubber??(sky==Sky.Rain||sky==Sky.Storm?Tyre.Rain:
            Model.All[car].Competition?Tyre.RaceMedium:Tyre.Sport);
        public int Distance=>finish-Math.Max(start,0);

        public Lesson(int course,int car,int start,int finish,int kph,string title,string focus,string tip,
            Sky sky=Sky.Day,DayPart period=DayPart.Noon,int box=0,int[] gates=null,string[] review=null,Tyre? rubber=null)
        {
            this.course=course;this.car=car;this.start=start;this.finish=finish;
            this.kph=kph;this.title=title;this.focus=focus;this.tip=tip;
            this.sky=sky;this.period=period;this.rubber=rubber;this.box=box;this.gates=gates??Array.Empty<int>();
            this.review=review??Array.Empty<string>();
            if(this.review.Length!=0&&this.review.Length!=(Lap?3:this.gates.Length+1))
                throw new ArgumentException("Review notes must match the timed intervals.",nameof(review));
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
        public const int PageStages=5,Stages=PageStages*2,PerStage=10,Count=Stages*PerStage,ReferenceCar=2;
        public static readonly string[] Grades={"新手","初级","中级","高级","超级","新手","初级","中级","高级","超级"};
        public static readonly string[] Themes={"起步与转向","线路与抓地","长弯与衔接","重心与地形","整圈综合考核",
            "湿地与制动","因车制宜","变向与牵引","极限与落差","整圈大师考核"};
        public static readonly string[] Codes={"N","B","I","A","S","MN","MB","MI","MA","MS"};
        // Construct the two halves as methods. Static field order across
        // partial declarations need not match between player runtimes.
        static T[] Both<T>(T[] standard,T[] master){
            int size=PageStages*PerStage;
            if(standard.Length!=size||master.Length!=size)throw new InvalidOperationException("Incomplete licence book");
            var all=new T[Count];
            Array.Copy(standard,all,size);
            Array.Copy(master,0,all,size,size);
            return all;
        }
        public static string Code(int id)=>Codes[id/PerStage]+" · "+(id%PerStage+1).ToString("00");
        static Lesson Lap(int course,int car,string title,string focus,string tip,Sky sky=Sky.Day,DayPart period=DayPart.Noon,string[] review=null,Tyre? rubber=null)
            =>new Lesson(course,car,Road.FlyingEntry(Tracks.Code[course]),Tracks.Metres[course],
                Road.EntrySpeed(Tracks.Code[course],sky),title,focus,tip,sky,period,review:review,rubber:rubber);
        public static readonly Lesson[] Lessons=Both(StandardLessons(),MasterLessons());
        static Lesson[] StandardLessons()=>new Lesson[]{
            // N. A car stops when its reference point rests inside the box.
            new Lesson(3,18,30,222,0,"停在框内","全力起步，在指定区域内停稳",
                "直线加速。接近停车框时松开油门，持续制动至速度归零。",box:18),
            new Lesson(5,23,96,395,70,"把握刹车点","先加速，再精确停住",
                "电机起步很快，留意速度表。若冲出停车框，下次提早几个车位制动。",box:15),
            new Lesson(0,18,62,395,61,"第一道弧线","用熟悉的前驱小车，学会从外侧入弯",
                "从左侧向右侧弯心画一道弧线。先把方向放开，再让车向左侧白线靠近。"),
            new Lesson(0,7,42,386,0,"从静止到一号弯","完成起步和第一个右弯",
                "在左侧直线上完成主要减速。看到出口再增加油门，让车自然走宽。"),
            new Lesson(9,21,146,550,72,"找到弯心","贴近左侧内缘后驶向右侧",
                "进弯时看向内侧路肩的后半段。不要为了触碰路肩而过早转向。",period:DayPart.Morning,gates:new[]{405}),
            new Lesson(0,6,661,937,63,"稳住后轴","驾驶后驱车通过短右弯",
                "车身中心穿过蓝门，内侧车轮可以压路肩。出弯先回一点方向，再逐渐加油。",gates:new[]{829}),
            new Lesson(1,12,562,944,72,"前轮的工作量","减少驱动转向不足",
                "如果越踩油门车头越往外推，稍微收油，等车头指向出口再加速。"),
            new Lesson(7,19,130,724,90,"上坡制动","利用上坡减速，通过右弯",
                "坡顶会遮住出口。以右弯内侧路肩为参照，避免抢先切入。"),
            new Lesson(4,22,397,741,80,"慢弯的耐心","驶过右侧紧发夹",
                "保持在外侧，等车头接近弯心再收紧线路。油门太早会挤掉出口。",Sky.Cloudy),
            new Lesson(3,1,342,1087,101,"主直道尽头","从长直道进入下坡右弯",
                "把直道末端的大部分速度先减掉。右弯后仍在下坡，回正时再全油门。"),

            // B. Choose an entry line, protect the exit and transfer weight.
            new Lesson(2,9,330,956,132,"双弧一号弯","由高速右弯过渡到更紧的右弯",
                "第一段不要贴死内线。留出空间收紧第二段，等出口打开再加速。",gates:new[]{695,809}),
            new Lesson(1,25,183,658,105,"迟到的弯心","通过下坡左发夹",
                "第一次接近左内缘后让车略向外走，再对准第二段内缘。",period:DayPart.Dawn,gates:new[]{462}),
            new Lesson(7,14,1005,1738,108,"坡顶发夹","上坡制动，四驱出弯",
                "从左侧减速。车头转过坡顶后再利用四驱牵引，不要用油门硬推车头。"),
            new Lesson(10,38,98,718,97,"护墙之间","沿高架道路转左，保留外侧车身的空间",
                "用车道线判断入口。转弯时看向高架远处，过左门再回正，不要等到看见右墙才收油。",gates:new[]{422}),
            new Lesson(3,15,1352,1904,105,"湿地长弧","在积水的长右弯找出稳定的转向量",
                "先降低入口速度。车头向外走时稍微收油，等前轮恢复抓地再加速。",Sky.Rain,gates:new[]{1625}),
            new Lesson(14,36,4234,4762,116,"两次转向","穿过纽博格林大奖赛道的左、右减速弯",
                "早一点把速度降下来。通过左门后立刻松开左转，沿第二道门回到外侧。",gates:new[]{4532,4568}),
            new Lesson(2,8,2577,3157,123,"慢弯带刹车","从快速右弧切进左发夹",
                "开始向左转动方向盘时逐渐松刹车。中置车后轴很轻，别突然收油。"),
            new Lesson(9,2,1104,1917,137,"低抓地力下的四驱","用较硬的街胎转过左发夹，尽早回到直线",
                "四驱能帮你加速，不能替轮胎转向。用车头对准出口后再加油，发挥四轮的牵引力。",period:DayPart.Dusk,rubber:Tyre.SportHard),
            new Lesson(7,27,1830,2587,141,"下坡回头弯","在长直道末端控制大扭矩后驱车",
                "重刹时保持方向稳定，慢慢松开制动把车带向右侧。出弯在下坡，先收方向再加油。",Sky.Cloudy,gates:new[]{2209}),
            new Lesson(14,4,1337,2682,139,"从连弯到发夹","依次完成左、右变向与长直道末的急刹",
                "左弯不要贴得太早，留出后面右弯的入口。下坡重刹之后以更晚的弯心驶出发夹。",gates:new[]{1682,1850,2437}),

            // I. Set up the next corner before completing the first.
            new Lesson(0,0,337,1400,86,"发夹之间的连线","把左发夹的出口接到下一道右弯",
                "左发夹后别急着用完右侧路面。先把车身带回左侧，穿过第二道门。最后一个右发夹等车头转过来再加油。",gates:new[]{630,829,1207},
                review:new[]{
                    "在短右弯后半段开始减速，给左发夹留空间。",
                    "左发夹出口少向右跑，把车带回左侧再向右转。",
                    "两个浅左弯连成一条弧，回正时刹进右发夹。",
                    "先把车头转向出口，再逐渐踩满油门。"}),
            new Lesson(3,55,1034,2284,148,"长右弯的油门","在四百多米的右弧中控制转弯半径",
                "左弯后沿外侧进长右弯。第二道门先稳住油门，向第三道门逐渐收紧。出口留在右边，为左发夹减速。",gates:new[]{1303,1520,1740,2012},
                review:new[]{
                    "左弯先减到能顺利转入的速度，别急着贴内侧。",
                    "左弯后留在左边，给长右弯一个宽入口。",
                    "用油门调整半径，别在长右弯里反复加大转向。",
                    "把车带到右侧，直线制动后再切进左发夹。",
                    "出发夹先回正，让车自然移到右侧再加速。"}),
            new Lesson(5,40,1860,3200,157,"两次不同的右弯","辨认快慢弯，分别选择制动点",
                "左、右两道门只隔约四十米，进第一道门就看向第二道。后面两个右弯一快一慢，第二个要更早收油。",gates:new[]{2153,2194,2528,2885},
                review:new[]{
                    "第一次制动多留一点余量，把车身对准左门。",
                    "刚穿过左门就收回方向，尽快向右换向。",
                    "从右门出来及时放宽，争取多加一段速。",
                    "第二个右弯更紧，靠左再刹一次。",
                    "过慢右弯后逐渐减小转向，沿外侧加速。"}),
            new Lesson(2,15,937,2170,122,"上坡连续变向","用回正的时机掌握下一个弯的入口",
                "过每道门时看向下一道门，及时收回方向。最后一个右弯留在右侧，提早瞄准上坡长左弯的内缘。",gates:new[]{1103,1214,1361,1730},
                review:new[]{
                    "第一个左弯不要过早切入，留出右转空间。",
                    "车身越过左门就回正，别拖到右弯入口。",
                    "在右弯心开始看左门，方向带回中间再转左。",
                    "最后一个右弯守住右侧，给长左弯留宽度。",
                    "顺着上坡长左弯缓慢回正，逐渐增加油门。"}),
            new Lesson(1,2,2124,3160,116,"盲坡上的转向点","越过坡顶前完成减速，连过左右落差",
                "在坡顶前直线减速，向左穿第一道门。车头下沉时转向右门，再把视线移到坡下的长左弯。",gates:new[]{2468,2513,2761,3000},
                review:new[]{
                    "坡顶前就完成主要减速，左转时看向第一道门。",
                    "左门一过就转向右门，别等看清坡底再换向。",
                    "下坡时平顺放开刹车，把车头带向长左弯。",
                    "长左弯出口给下一个右弯留足入弯宽度。",
                    "右弯过后沿左侧加速，别让车尾摆动。"}),
            new Lesson(10,9,3683,4930,159,"护墙边的双左弯","用视线串联高架下坡，留出回正空间",
                "靠右进第一个左弯，第一道左门后稍微放开，再收紧通过第二道门。过墙边的右弯时再开足油门。",Sky.Cloudy,DayPart.Morning,gates:new[]{3940,4101,4318,4549},
                review:new[]{
                    "先把车带过浅右弯，视线移向左侧护墙。",
                    "留在右边刹车，两次左转共用一个入口。",
                    "下坡先放开一点方向，再切向第二道左门。",
                    "越过低点前收住出口，给右弯留出车宽。",
                    "车尾脱离护墙后，沿车道线加速。"}),
            new Lesson(6,28,2140,3500,164,"下坡循迹制动","用逐渐减小的制动力带车头入弯",
                "前三次变向保持连贯。下坡右发夹先直线重刹，随转向加深逐渐松开刹车，别让出口挤掉下一道左弯。",Sky.Cloudy,gates:new[]{2438,2523,2670,3067,3310},
                review:new[]{
                    "右弯转得稍晚一点，别把左弯入口挤掉。",
                    "过右门把视线移到左门，回正和转左连起来。",
                    "少吃左侧路肩，给最后一次右转留出加速空间。",
                    "在下坡直线加大制动，进入右发夹后缓慢松开。",
                    "右发夹少跑向左侧，尽快让车头转向左门。",
                    "下坡左弯后循序加油，让车沿外侧提速。"}),
            new Lesson(2,5,3020,4510,130,"阵雨中的双弯心","在逐渐湿滑的弧线中为直道保住初速",
                "直道上留意雨势。第一段左转后稍松方向，保住第二个弯心，等车头对准直道才加速。",Sky.Showers,gates:new[]{3355,3835,4015},
                review:new[]{
                    "浅右弯不要用尽路宽，提前看向左侧。",
                    "在右侧减速，轻轻收紧方向到第一道左门。",
                    "后半段再靠近内侧，出弯留一点湿地余量。",
                    "车头指向直道后放开方向，加速冲线。"},rubber:Tyre.Intermediate),
            new Lesson(11,43,103,1385,159,"湿地的长弧","在雨中把高速右弯接到长左弯",
                "右弯前提早减速，出弯别一路滑到左边。进长左弯后稳住方向，车头开始外推时先少给一点油。",Sky.Rain,period:DayPart.Morning,gates:new[]{599,900,1070},
                review:new[]{
                    "雨中右弯前提早松油门，车头转稳再给油。",
                    "出右弯留在路面中右侧，把长左弯的入口放宽。",
                    "长左弯里稳住方向，车头向外推时稍微收油。",
                    "等视线越过弯尾，才逐渐加深油门。"}),
            new Lesson(3,56,2350,4060,161,"上坡末段综合","沿五个弯连续爬升，争取直道初速",
                "重刹进急右弯，换向穿过左门。接下来的上坡左弯越走越紧，出口留在左侧，最后一次右转稍晚切入。",period:DayPart.Dusk,gates:new[]{2829,2897,3123,3660},
                review:new[]{
                    "浅右弯后靠左重刹，别把速度带进急右弯。",
                    "第一道门过后尽快向左换向，少压高路肩。",
                    "上坡右弯后段收紧，留一点油门余量。",
                    "左弯越走越紧，出口靠左再转进最后的右弯。",
                    "看见右弯尽头再放宽线路，尽早恢复全油门。"}),

            // A. Combine high speed with surface and load changes.
            new Lesson(5,41,3475,5700,201,"高速弯后的重刹","跑顺左右左组合，找到长右弯刹车点",
                "第三道门后逐渐回正，让直道上的车速充分提升。长右弯前一次踩足刹车，过第四道门再逐渐放宽线路。",gates:new[]{3958,4078,4147,5145,5380},
                review:new[]{
                    "长直道尽头先直线重刹，再朝左门转入。",
                    "左门后拉直，向右变向时把目光移到第三道门。",
                    "右弯末端少跑向左边，给最后的左转留出角度。",
                    "充分利用直道加速，靠左一次重刹进长右弯。",
                    "弯心过后线路逐渐打开，边回正边加速。",
                    "放宽到左侧路缘线内，沿直线尽早加足油门。"}),
            new Lesson(4,25,36,1507,132,"湿地下坡的车尾","用稳定的踏板动作控制中置车的后轴",
                "下坡右弯前先把速度降下来，转向时平顺松刹车。发夹出口轻带油门，向左换向时避免突然收油。",Sky.Rain,gates:new[]{265,641,870,1274},
                review:new[]{
                    "下坡前就收油制动，避免带着重刹往右转。",
                    "出弯靠左，入发夹时边加转向边松开刹车。",
                    "右发夹出口少跑向左侧，车尾稳住再转左。",
                    "沿下坡回正，给第二个左弯留出宽入口。",
                    "回正后沿上坡加速，小心湿滑的外侧路肩。"}),
            new Lesson(12,29,245,2135,255,"雨中的高倾角弯","在湿滑斜面维持车速，平顺过渡到平路",
                "进斜面前把车速降到约 260 km/h。沿五道蓝门保持小幅左转，倾角消退时逐渐回正，再加深油门。",Sky.Rain,period:DayPart.Dusk,gates:new[]{703,850,1090,1320,1473},
                review:new[]{
                    "在进入斜面前把车速降到约 260 km/h。",
                    "进斜面后小幅左转，避免为了追蓝门猛打方向。",
                    "稳住小幅左转，靠轻微收油抑制向外侧漂移。",
                    "看向远处的出口，用小幅度修正守住内线。",
                    "斜面即将结束，留一点转向余量给换坡。",
                    "随着倾角减小逐渐回正，路面放平后充分加速。"}),
            new Lesson(10,57,1393,3420,145,"高架桥的明暗交替","用车道线预判盲区，给外侧车尾留空间",
                "沿车道线看清下一个弯向。连续左弯后别贴右墙，下坡右弯一过就要向左换向，给车尾留出余量。",period:DayPart.Night,gates:new[]{1702,2199,2371,2657,2780,3123},
                review:new[]{
                    "看着车道线转进第一个右弯，车尾要离开左墙。",
                    "浅左弯后回到右侧，提前给上坡左弯减速。",
                    "先松一点方向再左转，防止车头推向外墙。",
                    "越过坡顶先收油，给下坡右弯留出制动距离。",
                    "穿过右门就开始回正，准备急促的左转。",
                    "过第二个左弯少向右跑，再转入最后的右弯。",
                    "让车头沿着车道线回正，别让尾部贴上外墙。"}),
            new Lesson(11,16,2390,4238,151,"坡顶制动与后轴","在长左弯后稳住经典赛车的车尾",
                "坡顶左弯后只有很短的直线。方向回正时加强制动，慢右弯出口先浅踩油门，等车尾稳定再接连续左弯。",gates:new[]{2715,3049,3345,3504,3854},
                review:new[]{
                    "浅左弯后小幅右转，坡顶前稳住车尾。",
                    "上坡左弯后段收紧线路，提前看向右发夹。",
                    "方向一回正就加大制动，慢右弯缓缓松刹车。",
                    "右弯后移到路面中间，再向左边的弯心转入。",
                    "两段左弧之间松一点方向，提速时别甩尾。",
                    "最后一段左弯逐渐回正，沿直道加深油门。"}),
            new Lesson(6,34,650,1750,185,"谷底压缩与卸载","在上坡段完成转向，防止越顶时推头",
                "穿过谷底左门时收油减速，利用上坡右弯把车头对准第三道门。坡顶车身变轻，只留很小的转向修正。",gates:new[]{1067,1155,1296},
                review:new[]{
                    "下坡加速后在谷底左弯入口开始收油减速。",
                    "上坡右转尽量一次完成，车头瞄准坡顶左门。",
                    "坡顶前松开右转，车身变轻时只做小幅修正。",
                    "越过坡顶逐步回正，出弯后尽快恢复全油门。"}),
            new Lesson(9,45,3190,5245,207,"灯下的递减半径","在连续右弯中分次减速，衔接反向发夹",
                "长左弯后，右弯一个比一个紧。穿过第二道门就准备再次制动，第三道门后及时回正，接左发夹。",period:DayPart.Night,gates:new[]{3693,4250,4383,4611,5130},
                review:new[]{
                    "左转前一次重刹，避免提早切入长左弯。",
                    "放宽长左弯出口，接下来的浅右弯少打方向。",
                    "第二道门后继续减速，为最紧的右弯留余量。",
                    "急右弯出口收住方向，稍晚切入反向左发夹。",
                    "第一个右弯别用尽路宽，给最后一次右转留空间。",
                    "过弯心后释放方向，沿左侧加速冲线。"}),
            new Lesson(7,5,1765,3470,178,"暴雨中的抓地余量","分开制动和转向，连过下坡双左弯",
                "大直道末段提前重刹，先把车速降到能转过急右弯。接下来的两个左弯分别收油，别用四驱硬推车头。",Sky.Storm,gates:new[]{2209,2768,3051,3184},
                review:new[]{
                    "在直线提早制动，第一道门前把车头稳住。",
                    "下坡提前给左弯减速，别一边重刹一边急转。",
                    "两段左弯之间再次收油，等待前轮恢复抓地。",
                    "过左门后及时回正，轻柔地把车带进右弯。",
                    "右转角度减小时再加深油门，避免湿地推头。"}),
            new Lesson(2,31,3450,5770,176,"极速与低速的转换","从双弯心加速到高速左弯，再重刹变向",
                "第二道门后尽早回正加速。高速左弯出口拉直车身再重刹，第一下右转要给最后的左门留出角度。",gates:new[]{3835,4015,4962,5385,5439},
                review:new[]{
                    "留在右侧制动，进长左弯时别急着切到最内侧。",
                    "第一个弯心后略放开方向，再向左贴近第二个。",
                    "出左弯尽早回正，高速直道尽头先收油再转左。",
                    "高速左弯出来要拉直重刹，把车头对准右门。",
                    "右门一过就往左换向，别让车跳过路肩。",
                    "顺着下坡右弯逐渐减小方向，早点把油门踩足。"}),
            new Lesson(13,41,12380,14985,175,"北环 · 山脊考核","把爬坡、盲弯和连续下坡连成一段",
                "上坡时越过第一道左门，借坡顶之前的右弧摆正车头。陡下坡提前减速，两道右弯之间不要急于开足油门。",period:DayPart.Morning,gates:new[]{12615,12858,12951,13095,13528,13659,13856,14090,14298,14491,14798},
                review:new[]{
                    "过浅右弯后从右侧切向第一道左门。",
                    "沿坡向上，第二个左弯稍晚接近内侧。",
                    "越过左门就松方向，给上坡右弯留空间。",
                    "看向坡顶，轻轻补油让车头保持指向。",
                    "下坡先让车身落稳，再切入左弯。",
                    "左门后及时摆正，沿坡转入右弯。",
                    "两次右转之间留足再次减速的距离。",
                    "下坡重刹尽量放在直线，避免急转。",
                    "穿过左门收回方向，给低点右弯留宽度。",
                    "顺着回升的坡度转右，别急于开足油门。",
                    "靠右收油，向左侧内缘平顺切入。",
                    "松开左转，穿过最后的浅右弧。"}),

            // S. Link the skills under one continuous lap clock.
            Lap(0,6,"筑波 · 保住惯性","小排量后驱车的整圈出弯速度",
                "两个发夹尽量少修方向。第二个发夹晚一点切入，争取整条直道的加速。最后的长右弯稳住油门再向外放。",
                review:new[]{
                    "第一个左发夹的入口别太急，出口留在左侧。",
                    "两段浅左弯后先回正重刹，慢右弯争取早加速。",
                    "长右弯稳住中段速度，出口逐渐回正。"}),
            Lap(1,26,"拉古纳 · 盲坡","在山顶和下坡找到固定的制动参照",
                "前半圈每次右转后都看向上坡出口。越过山顶前就减速，左、右换向下坡，最后的急左弯不要过早转入。",period:DayPart.Morning,
                review:new[]{
                    "大左发夹不要过早贴内侧，连过两个右弯。",
                    "连续上坡前把方向松开，争取更多爬坡速度。",
                    "坡顶前刹好车，先左后右下坡，末弯晚一点切入。"}),
            Lap(4,1,"布兰兹 · 雨线","让前驱车的前轮轮流承担转向和驱动",
                "雨中第一段下坡提早收油。驶出发夹时方向回正多少，油门就多给多少。最后的长右弯留出湿滑的外侧路面。",Sky.Rain,
                review:new[]{
                    "下坡首弯前就减速，湿地发夹出口等前轮回正。",
                    "长左弯出口平稳加油，直道尽头提早收油上坡。",
                    "两次右转后及时回正，终点前的长右弯少修方向。"}),
            Lap(3,58,"富士 · 直道初速","用四驱车把末段五个弯接上主直道",
                "一号弯尽头看向坡下出口。中段长右弯保留车速，最后一组上坡弯先收紧左弯，给终点前的右弯留宽度。",
                review:new[]{
                    "主直道尽头直线重刹，转进下坡右弯后缓松刹车。",
                    "长右弯内用油门控制半径，为左发夹留右侧路面。",
                    "末段上坡左弯靠内收紧，最后右弯稍晚转入。"}),
            Lap(10,5,"东京 · 夜间精度","借车道线判断车宽，全圈避开两侧护墙",
                "出弯时让车尾也留在白线内。高架上的连续左弯不要用完出口，最后一组变向保持小幅度，避免车尾扫墙。",period:DayPart.Night,
                review:new[]{
                    "前半段沿车道线判断弯向，低处制动要留余量。",
                    "上坡双左弯后少贴右墙，及时转进下坡右弯。",
                    "桥上连续换向要平顺，最后右弯给车尾留空间。"}),
            Lap(8,51,"伊莫拉 · 后置引擎","在高路肩和下坡保持后轴稳定",
                "前两组减速弯让车身落稳再补油。下坡进连续左弯前拉直车身制动，入弯缓松刹车，避免车尾突然转出。",Sky.Cloudy,
                review:new[]{
                    "第一组左、右、左逐次提速，第二组先照顾右弯。",
                    "上坡发夹耐心等车头转过来，下坡右弯提早刹车。",
                    "越过减速弯路肩等车身落稳，再加速进下坡双左弯。"}),
            Lap(9,47,"亚斯 · 夜间重刹","用赛车控制长直道两端的制动与牵引",
                "发夹出口提前回正，为长直道积累速度。直道尽头左、右换向前完成重刹，末段的慢右弯不要过早切入。",period:DayPart.Night,
                review:new[]{
                    "首弯晚一点向左切入，给上坡连弯留下加速空间。",
                    "两个长直道的出口都要回正加速，减速弯先重刹。",
                    "末段连续右弯分次收油，第三个右弯最紧。"}),
            Lap(11,34,"海岸 · 暴雨耐力","在暴雨中连贯驾驶大马力后驱赛车",
                "两个长左弯都要控制右脚。慢右弯前先直线减速，出弯等车尾站稳，再沿最后一段长左弧逐步加速。",Sky.Storm,
                review:new[]{
                    "湿地首个右弯提早减速，保住接下来长左弯的入口。",
                    "慢右弯刹稳再转，坡顶长左弯保持平顺的转向。",
                    "最后一次急右转后轻给油，沿两段左弯逐渐提速。"}),
            Lap(2,17,"铃鹿 · 全速变向","从连续上坡弯到高速重刹的整圈考核",
                "上坡弯群以回正时机控制节奏。双弯心左弯优先保住第二个出口，高速左弯后把车拉直再刹进减速弯。",
                review:new[]{
                    "上坡变向时及时回正，长左弯出口尽早加速。",
                    "发夹后两段右弧连起来，双弯心左弯优先保住出口。",
                    "高速左转后拉直制动，减速弯右转后及时向左换向。"}),
            Lap(6,33,"斯帕 · 雨过天晴","在仍有积水的赛道上跑完逐渐转干的一圈",
                "雨势先停，路面还会湿一段时间。头一段提早刹车，观察积水和抓地变化，逐步提高中后段弯速。",Sky.Clearing,DayPart.Dusk,
                review:new[]{
                    "起步路段仍湿，坡顶前留足横向抓地。",
                    "雨停之后仍有水膜，双左弯不要抢油。",
                    "路面渐干，末段重刹后注意回正再加速。"},rubber:Tyre.Intermediate)
        };
    }
}
