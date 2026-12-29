using System;
using System.Collections.Generic;
using static SimGT.Purpose;
using static SimGT.Stencil;

namespace SimGT
{
    // One finished car per chassis. BuildBook's two parts recipes remain
    // independent and neither the player's garage nor a saved ABC slot is
    // ever used as the source of a dealer car.
    public static class Coachbuilder
    {
        const string Pass="山路俱乐部",City="城市巡游",Classic="经典复兴",CircuitRoom="赛道工坊";
        const int Cream=0xeee6cd,White=0xf3f3ed,Ink=0x191d24,Coal=0x333639,Silver=0xbcc2c4,
                  Gold=0xd39944,Copper=0xb77950,Scarlet=0xd54134,Lemon=0xfbcd46,Steel=0x808995;

        readonly struct Edition
        {
            public readonly string group,title,detail;
            public readonly Suggestion recipe;
            public readonly int body,ink,wheel,flake,number;
            public Edition(string group,string title,string detail,Purpose use,int stage,int turbo,int wing,
                int rim,int arch,int ride,int gear,int body,int ink,int wheel,int flake,int number){
                this.group=group;this.title=title;this.detail=detail;
                recipe=new Suggestion(title,detail,use,stage,turbo,wing,rim,arch,ride,gear,2,0);
                this.body=body;this.ink=ink;this.wheel=wheel;this.flake=flake;this.number=number;
            }
        }

        // Base engineering uses the same validated compound, charging, pad and
        // damper rules as a workshop build. Details below are tuned individually.
        static Edition For(string key)=>key switch{
            "FD"       =>new(Pass,"雾岭","石灰色宽翼与铜色六辐，保留双涡轮的中段推力",Bend,2,0,2,2,2,-32,107,0x919b9c,0x173643,0xac7241,29,13),
            "Civic"    =>new(CircuitRoom,"海风练习车","蓝色下摆配柠黄车顶，轻量化前驱与密齿三四挡",Sprint,2,0,1,8,1,-31,114,0x0c4487,0xf2cc42,White,12,16),
            "R34"      =>new(Pass,"霜白","灰蓝细双线与石墨轮圈，后偏四驱配中段增压",Bend,2,1,0,12,1,-23,102,0xe1e6e4,0x1d6077,0x515861,37,34),
            "Ferrari"  =>new(City,"柠檬海岸","明黄敞篷配深钛分叉轮圈，减轻飞轮与排气负担",Street,2,0,0,1,1,-25,99,0xefbd2c,0x3c3030,0x464241,13,45),
            "Turbo"    =>new(Classic,"冰川公路","冰蓝车身与浅金门槛线，后轴加宽配保守增压",Vintage,1,0,0,5,1,-20,103,0x437291,0xebd098,0xbd9352,64,76),
            "R35"      =>new(CircuitRoom,"银箭试验车","银灰半罩与赤色切线，双涡轮提压配强化冷却",Speed,3,2,0,7,2,-26,94,0xabb1b5,0xbc3127,0x565455,79,35),
            "Trueno"   =>new(Pass,"枫坡","朱红黑裙与八辐小轮圈，高转自吸配近齿尾牙",Bend,2,0,0,6,1,-33,116,0xb7281b,0x252426,0x474548,4,86),
            "Roadster" =>new(Classic,"纸白小跑","复古双圆号牌和草绿腰线，轻飞轮配短行程悬挂",Vintage,1,0,0,6,1,-31,111,0xeae4d5,0x205445,Silver,6,55),
            "NSX"      =>new(Pass,"铃鹿蓝","钴蓝中置自吸与亮银细辐，强化后束兼顾出弯",Bend,2,0,0,11,1,-22,105,0x15569e,0xd3e3e4,Silver,58,30),
            "E36"      =>new(Pass,"森林赛段","深蓝车漆配琥珀切角，直六缩短终传并提升回弹",Bend,2,0,1,14,1,-35,109,0x213e70,0xe29734,Steel,47,36),
            "Kenmeri"  =>new(Classic,"银座展车","松石绿配青铜宽轮眉，直六保留自吸与机械限滑",Vintage,2,0,1,6,2,-32,111,0x154f48,0xc49243,0xb99452,29,73),
            "Stingray" =>new(CircuitRoom,"盐湖冲刺","橄榄缎面与炭黑导流盘，轻量自吸八缸配长终传",Speed,2,0,1,9,2,-23,92,0x586542,0xe7e3cd,0x3d4240,24,71),
            "Cooper"   =>new(Classic,"草场周日","湖蓝车身与奶油车顶，前驱小排量配密齿和轻轮圈",Vintage,2,0,0,6,1,-18,117,0x277973,0xf2e9d1,Cream,5,12),
            "Corolla"  =>new(Classic,"后巷方盒","烟灰金属漆与落日色腰线，轻量车身加强后轴限滑",Vintage,2,0,0,5,1,-36,115,0x555c5c,0xd97535,0xb39971,43,70),
            "Quattro"  =>new(Pass,"碎石弯道","象牙白底与琥珀色翼子板，长行程四驱平衡牵引",Rally,2,1,0,8,1,11,112,0xe9e5d8,0xe8ae29,0xeee8d7,4,22),
            "Elise"    =>new(Pass,"青鸟","碧蓝小跑配青柠单线，轻量轮圈和后轴循迹设定",Bend,1,0,0,2,0,-17,109,0x127496,0xb8dc44,0x344346,28,82),
            "FordGT"   =>new(Classic,"银幕长跑","银色底漆与深酒红双带，长齿比八缸兼顾耐久",Long,0,0,0,0,0,-6,96,0xb9bbb9,0x762f35,0x6c6c67,69,61),
            "LeMans"   =>new(CircuitRoom,"阿登雨线","深海蓝车顶和白色肩线，混动原型车的湿地齿比",Long,0,0,0,0,0,-4,103,0xd4dad9,0x125173,0x60656a,52,2),
            "Fit"      =>new(Pass,"港口绕桩","藏青前舱与淡黄车身，短齿比配轻飞轮和前限滑",Bend,2,0,0,2,1,-28,118,0xf3ca4c,0x213850,0x374452,6,15),
            "Golf"     =>new(City,"红砖街区","胭脂红与网格深唇轮圈，短避震保留前驱响应",Low,1,0,0,5,2,-57,104,0xad211b,0x272b2c,0xc0b6a9,12,84),
            "Uno"      =>new(City,"棕榈街","墨绿车漆和抛光三叶轮圈，降低重心并缩短尾牙",Low,1,0,0,10,1,-53,112,0x194b3a,0xa4d1ab,0xbabbba,62,21),
            "Swift"    =>new(City,"薄荷信号","薄荷与深灰分色，轻轮圈和短终传适合连续低速弯",Street,1,0,0,11,1,-34,110,0x93b6ae,0x293d43,0x414c51,32,83),
            "Abarth"   =>new(CircuitRoom,"山鹰杯","红黑车身配白色多辐，低惯量增压与前轮抓地强化",Sprint,2,1,1,8,1,-29,108,0xc92d20,0x212328,White,9,59),
            "City"     =>new(City,"电波","暖灰车身与荧光细节，导风盘轮圈配平顺电门响应",Street,1,0,0,13,1,-31,103,0x838688,0xd8ed57,0x2a3338,56,24),
            "Hako"     =>new(Classic,"白桦直六","米白车漆和黑色轮唇，轻量自吸配近齿山路设定",Vintage,2,0,0,6,2,-31,112,0xe6e3d6,0x792e2a,0x393937,4,10),
            "MR2"      =>new(CircuitRoom,"反打计时","白色短车头配橘色侧鳍，低转增压与后轮前束",Sprint,2,1,2,2,2,-28,108,0xf0ede3,0xf86623,0x3b3c3a,8,20),
            "Mustang"  =>new(Classic,"公路铁灰","钨灰车身与哑铜机盖线，保留大排量自然吸气",Bend,1,0,0,7,1,-33,101,0x565555,0xba8358,0x695c53,63,67),
            "R8"       =>new(City,"铝翼","冷银车壳与蓝黑侧翼，四驱直喷八缸配轻量轮圈",Street,2,0,1,11,1,-24,102,0x9da4a9,0x20394b,Silver,81,42),
            "SVJ"      =>new(City,"白昼流星","珍珠白与浅铜肩线，保留十二缸和原厂空气动力",Street,1,0,0,12,0,-12,97,0xe7e7e1,0xbc8e66,0xa47956,38,77),
            "E30"      =>new(Classic,"莱茵房车","乳白车身与错位斜色块，高转四缸配强化防倾杆",Sprint,2,0,0,5,1,-30,111,0xecece6,0x28456c,0xb8b9b9,6,90),
            "LMP"      =>new(CircuitRoom,"河岸短道","青蓝楔形与橘色鼻尖，开放式原型车偏重低速牵引",Circuit,0,0,0,0,0,-11,114,0xe1e2df,0x007381,0x656567,16,8),
            "GT1"      =>new(CircuitRoom,"长尾月光","瓷白长尾与紫色外肩，低阻前翼配长挡高温制动",Long,0,0,0,0,0,-7,92,0xeeeef0,0x53365e,0xa5a9b1,18,25),
            "LMS"      =>new(CircuitRoom,"赤岩北环","绯红车身和高亮导向条，抬高底盘适应起伏路肩",Long,0,0,0,0,0,-3,104,0xb31d21,0xffcf42,0x444649,24,32),
            "Hybrid"   =>new(CircuitRoom,"银石回收","深石墨环带与蓝白车鼻，混动原型车的中速弯设定",Circuit,0,0,0,0,0,-10,106,0x282f3a,0x63b9cb,0x6d7278,46,19),
            "EcoGT"    =>new(CircuitRoom,"大西洋夜航","海军蓝车身配荧光橙偏置条，长直道和夜间耐久设定",Long,0,0,0,0,0,-6,95,0x132743,0xf76727,0x42444a,47,66),
            "Carrera"  =>new(City,"玄武蓝","蓝灰金属车漆与亮黑轮圈，保留四驱和宽后胎",Street,1,0,1,12,1,-25,99,0x405866,0xc2c3bc,0x292d31,79,92),
            "Savanna"  =>new(Pass,"夜峠转子","黑紫车漆配琥珀侧纹，单涡轮短挡强化出弯响应",Bend,2,1,1,4,2,-29,110,0x292630,0xe5aa39,0x7d745e,46,7),
            "Bug"      =>new(Classic,"海湾直线","金属海蓝配象牙色圆点，空气冷却后驱和轻飞轮",Vintage,2,0,0,7,1,-28,107,0x367fa1,0xefe5c5,0xccc0a9,57,64),
            "Yaris"    =>new(City,"热带微光","浅钛底色配古铜小轮圈，沉稳前桥与灵活后防倾",Street,1,0,0,2,1,-36,107,0xa4a29b,0x364747,0x977151,69,18),
            "Supra"    =>new(Pass,"黄铜直六","金铜车身配深色机盖，保留中段扭矩和长六挡",Bend,2,2,0,4,2,-28,102,0xb78a45,0x292e35,0x3e4348,71,80),
            "Altezza"  =>new(City,"银杏大道","雾银与深唇网格轮圈，前后负外倾保留高转自吸",Low,1,0,0,5,2,-61,105,0x9a9a9f,0x552d3c,0xbfc1c7,74,20),
            "AMGGT"    =>new(CircuitRoom,"林间疾走","缎面苔绿配黑色多辐，适度增压和强化冷却",Sprint,2,1,0,14,1,-21,104,0x578239,0x20271f,0x303332,28,17),
            "LC500"    =>new(City,"月白长途","月灰车漆配玫瑰铜细节，保留自吸八缸和十挡巡航",Street,1,0,0,1,1,-28,98,0xbac0c3,0xb67157,0x59595e,77,50),
            "GRYaris"  =>new(Pass,"雪国折返","白红车身与蓝灰引擎盖，四驱前后均衡和长行程悬挂",Rally,1,0,0,8,1,8,110,0xedece5,0xbf2926,White,6,24),
            "MustangGT3"=>new(CircuitRoom,"双桥耐久","水泥灰和橙色导向条，保留自然吸气与长六挡",Long,0,0,0,0,0,-6,97,0xa7a69f,0xea6939,0x5b6068,52,65),
            "M4GT3"    =>new(CircuitRoom,"月夜排位","深紫金属车身配薄荷色前角，后轴给油柔和",Circuit,0,0,0,0,0,-8,107,0x573876,0x70d4b9,0x444753,64,46),
            "MaseratiGT3"=>new(CircuitRoom,"海岸双弧","海蓝车身与白色翼肩，低拖曳配强化冷却",Long,0,0,0,0,0,-5,93,0x116c9f,0xecece9,0x959ba2,73,2),
            "AMGGT3"   =>new(CircuitRoom,"晨雾长跑","石墨银长车鼻保留柠黄翼尖，侧排八缸配长尾牙",Long,0,0,0,0,0,-5,95,0x898d95,0xffd234,0x34373a,81,8),
            "SupraGT300"=>new(CircuitRoom,"富士东麓","青瓷色地与朱红折线，缩短中段齿比加快出弯",Circuit,0,0,0,0,0,-7,104,0x8bc4bf,0xd91f29,0x32383b,35,77),
            "CorvetteGT3"=>new(CircuitRoom,"海湾夜班","冷蓝外壳配橙色侧标，加强后轴牵引与长距离制动",Long,0,0,0,0,0,-4,98,0x155888,0xf68a24,0x919498,42,81),
            "FerrariGT3"=>new(CircuitRoom,"赤道弯心","黑樱桃车身配象牙色双肩，强化前轴响应与高速下压力",Circuit,0,0,0,0,0,-6,106,0x591625,0xe7dac3,0x9c7441,59,54),
            "GT3RS"    =>new(CircuitRoom,"北环试车日","松针绿双层翼与淡金轮圈，高速弯强化后轴稳定性",Circuit,1,0,2,12,1,-13,102,0x165549,0xe5b656,0xb69357,49,92),
            "M3Comp"   =>new(Pass,"蓝岭公路","淡紫蓝双腰线配碳黑车顶，双涡轮偏重中段响应",Bend,2,1,1,14,2,-29,106,0x606ac3,0xdeebb9,0x444651,68,80),
            "SLS"      =>new(Classic,"银翼巡游","冰银车身配红色细线与复古圆形车号，保留自吸八缸",Bend,1,0,1,12,1,-21,103,0xb5c2c9,0xb6272e,0x454b51,68,71),
            "Mazda787B"=>new(CircuitRoom,"四转子长夜","炭灰底与明橙鼻翼，长挡传动与耐久硬胎",Long,0,0,0,0,0,-4,96,0x232a33,0xf26c17,0xb09d75,24,55),
            "Ferrari499P"=>new(CircuitRoom,"山谷红线","深红主色与浅金翼面，高速弯强化前部下压力",Circuit,0,0,0,0,0,-8,104,0x8a101b,0xe7c575,0xb0aeaa,18,50),
            "Porsche963"=>new(CircuitRoom,"南堤晨雾","冰蓝底与深蓝短条，后轴牵引与长程制动设定",Long,0,0,0,0,0,-4,95,0x91bfcf,0x082e47,0x405256,40,5),
            "Z432"=>new(Classic,"橙色直六","橙色车身配黑机盖与双腰线，保留六缸的高转特性",Bend,2,0,0,4,1,-19,109,0xf28a2a,0x22252a,0x565350,8,32),
            "Z240"=>new(Classic,"港湾青蓝","午夜蓝宽轮眉与淡金轮圈，白色门号和低位细线",Sprint,2,0,0,11,0,-20,104,0x103358,0xebdeae,0xb3915b,30,24),
            "AZ1"=>new(Pass,"小翼夜行","白色车顶与红色腰线，改善轻量中置车的重心转移",Bend,1,1,1,4,1,-12,105,0xeff1e9,0xcc1832,0x292f3c,13,1),
            "Prius"=>new(City,"湖蓝通勤","细密银色轮圈配双蓝腰线，降低车高并改善横向支撑",Street,1,0,0,5,0,-21,102,0xe8ece5,0x216681,0x969da4,24,30),
            "Evo3"     =>new(Classic,"雪原三号","白底绯红车侧与白色多辐轮圈，短终传配等比分配四驱",Rally,1,1,0,4,0,10,106,0xf0eee5,0xb72521,0xeeefef,8,3),
            "Evo9"     =>new(Pass,"榛名九号","琥珀黄与熏黑轮圈，密齿六挡和提前介入的增压",Bend,2,1,0,12,1,-22,105,0xf7ae18,0x262a33,0x454650,33,9),
            "EvoX"     =>new(City,"最后一程","深红珍珠漆与黑色车顶，五挡长终传保留公路巡航能力",Street,2,1,0,0,0,-16,96,0x991f22,0xb6b8ba,0x504e4e,62,10),
            "Evo9Wide" =>new(CircuitRoom,"筑波宽体","专属宽体车壳、深唇轮圈与加宽后轮距，强化增压与散热",Sprint,3,3,0,0,0,-9,96,0x11546e,0x98e7d0,0xb6bcc1,68,91),
            "GRSupra"  =>new(Pass,"箱根拂晓","钛银车身配绯红双线，八挡街车为山路出弯调校增压",Bend,2,1,1,12,1,-28,106,0xbec4c9,0xc61631,0x45484f,56,90),
            "AMGGT16"  =>new(City,"黑森林夜行","深青金属漆配暖金腰线，拉长七挡降低巡航转速",Street,2,1,0,11,1,-22,99,0x103b3b,0xd4ad70,0x947857,60,16),
            _=>throw new ArgumentOutOfRangeException(nameof(key),key,"No coachbuilt specification")
        };

        public static string Title(int car)=>For(Model.All[car].file).title;
        public static string Detail(int car)=>For(Model.All[car].file).detail;
        public static string Collection(int car)=>For(Model.All[car].file).group;

        public static bool HasAttack(int car)=>Model.All[car].file=="Altezza";
        public const string AttackGroup=CircuitRoom;
        public const string AttackName="咬地鲨";
        public const string AttackDetail="锻造 3S 高增压套件，长一挡与加宽后胎改善出弯牵引";
        public static Setup Attack(int car){
            if(!HasAttack(car))throw new ArgumentException("SXE10 required",nameof(car));
            var t=new Suggestion(AttackName,AttackDetail,Sprint,3,3,2,11,3,-28,87,3,1).Assemble(car);
            t.forged3S=true;t.turboBand=2;t.cooling=3;t.antiLag=1;
            t.gear1=83;t.gear2=94;t.gear3=101;t.gear4=97;t.gear5=93;t.gear6=86;
            t.tyre=(int)Tyre.RaceMedium;t.sectionF=45;t.sectionR=65;t.seatR=-2;
            t.camberF=25;t.camberR=18;t.toeF=-3;t.toeR=14;t.bias=66;t.pads=2;
            t.downforce=84;t.frontAero=42;t.lsd=40;t.driveLock=10;t.coastLock=-9;t.clutchLsd=1;
            t.springF=132;t.springR=123;t.barR=-6;t.reboundR=7;t.response=41;
            t.number=70;t.enamel=0x17354f+1;t.pearl=0xb8e1ee+1;t.alloy=0xc5cbd0+1;
            t.finish=1;t.flake=56;t.clear=4;t.caliper=0xff683d+1;t.canopy=0x101c28+1;
            void Side(Stencil shape,int rgb,int x,int y,int w,int h,int angle=0,string label=""){
                t.AddMark(new Mark{side=(int)PlaneSide.Left,pair=true,shape=(int)shape,
                    x=x,y=y,w=w,h=h,angle=angle,rgb=rgb,alpha=100,text=label});
            }
            Side(Wedge,0x528395,140,-154,690,153,9);
            Side(Band,0xbae9f5,130,-191,720,10,8);
            Side(Band,0xfd693a,130,-206,720,5,8);
            Side(Plate,White,-47,-63,97,210,0,"70");
            Side(Stencil.Type,White,113,-93,174,35,0,"SXE10");
            t.NormaliseSpec();return t;
        }
        public static Setup Make(int car){
            var model=Model.All[car];var edition=For(model.file);
            var t=edition.recipe.Assemble(car);
            // Colours here are sRGB. Setup stores 1+RGB because zero means
            // "inherit OEM"; transfer colours use literal RGB instead.
            int a=edition.ink;
            t.number=edition.number;t.enamel=edition.body+1;t.pearl=a+1;t.alloy=edition.wheel+1;
            t.finish=edition.flake>=21?1:0;t.flake=edition.flake+1;
            t.stripes=0;t.bonnet=0;t.canopy=0;t.clear=3;
            var marks=new List<Mark>(10);
            void Panel(Stencil kind,int colour,int x,int y,int w,int h,int angle=0,int alpha=100,
                       PlaneSide side=PlaneSide.Left,string label=""){
                marks.Add(new Mark{side=(int)side,pair=side==PlaneSide.Left,shape=(int)kind,
                    x=x,y=y,w=w,h=h,angle=angle,rgb=colour,alpha=alpha,text=label});
            }
            void Top(int colour,int x,int y,int w,int h,int angle=0,int alpha=100){
                Panel(Band,colour,x,y,w,h,angle,alpha,PlaneSide.Upper);
            }
            void Line(int colour,int y,int width=12,int angle=0,int len=1080,int x=0){
                Panel(Band,colour,x,y,len,width,angle);
            }
            void TypeLine(string text,int colour,int x,int y,int w,int h=37){
                Panel(Stencil.Type,colour,x,y,w,h,0,100,PlaneSide.Left,text);
            }
            void Roundel(int fill,int rim,int x,int y,int w=106){
                int h=(int)Math.Round(w*model.length/model.height);
                Panel(Ellipse,rim,x,y,w+8,h+(int)Math.Round(8*model.length/model.height));
                Panel(Plate,fill,x,y,w,h,0,100,PlaneSide.Left,t.number.ToString("D2"));
            }
            void Tag(int fill,int colour,int x,int y,int w=91,int h=223){
                Panel(Band,fill,x,y,w,h);Panel(Band,a,x,y+h/2-14,w,28);
                TypeLine(t.number.ToString("D2"),colour,x,y-13,w-16,h-59);
            }
            void Kit(int front,int side,int rear){t.splitter=front;t.skirts=side;t.diffuser=rear;}
            void Hood(int colour){t.bonnet=colour+1;}
            void Roof(int colour){t.canopy=colour+1;}
            // A few fine lines use different panel centres on purpose. Shape
            // coordinates are local to the panel and independent of screen size.
            switch(model.file){
                case "FD":
                    Kit(2,1,2);t.lsd=41;t.cooling=3;t.frontAero=19;t.toeR=11;
                    Panel(Wedge,a,122,-237,644,173,5);Line(Copper,-226,13,5,574,119);
                    Top(a,246,307,74,275,-8);Top(Copper,292,310,11,275,-8);
                    TypeLine("13B",Cream,129,-193,59,41);break;
                case "Civic":
                    Kit(1,2,1);Roof(a);t.SetGear(3,105);t.SetGear(4,108);t.driveLock=13;t.barR=16;t.caliper=Scarlet+1;
                    Panel(Wedge,a,205,18,667,291,13);Panel(Band,a,312,85,485,210,13);
                    Line(White,-231,16,4);Line(a,-273,39,4);
                    Tag(White,Ink,-21,-87);Top(White,-188,307,28,265);Top(a,-123,307,80,265);break;
                case "R34":
                    Kit(1,1,1);t.centre=1;t.driveSplit=29;t.frontLock=-6;t.turboBand=1;
                    Line(a,-199,18,1);Line(Steel,-227,9,1);
                    Panel(Bars,a,154,-150,61,56);TypeLine("RB26",a,85,-157,68);
                    Top(a,-271,313,18,241);break;
                case "Ferrari":
                    Kit(1,0,1);t.roof=2;t.flywheel=2;t.exhaust=2;t.caliper=a+1;t.clear=10;
                    Line(a,-252,16,0,399,3);Line(Cream,-225,8,0,337,-23);
                    Top(a,178,301,39,232,-4);Top(Cream,209,304,10,231,-4);break;
                case "Turbo":
                    t.toeR=17;t.camberR=23;t.turboBand=0;t.pads=1;t.sectionR=t.MaxSection(false);
                    Line(a,-169,32);Line(a,-204,9);
                    Panel(Band,edition.body,3,-166,163,48);
                    TypeLine("TURBO 3.0",Cream,4,-167,147,38);break;
                case "R35":
                    Kit(1,1,2);Hood(0x45474b);t.driveSplit=32;t.turboBand=2;t.cooling=3;t.brakes=3;t.downforce=31;
                    Panel(Band,a,156,-153,42,468,-27);Panel(Band,White,197,-139,12,480,-27);
                    Panel(Wedge,Coal,-41,-248,462,99,1);TypeLine("VR38",White,103,-244,69);
                    Top(a,213,324,19,315,-5);break;
                case "Trueno":
                    Kit(1,0,0);t.lsd=48;t.preload=6;t.turbo=0;t.flywheel=3;t.sectionR=5;
                    Line(a,-294,260);Line(Cream,-134,9);Line(Ink,-110,9);
                    TypeLine("TWIN CAM",Cream,42,-207,118,32);Panel(Bars,Scarlet,125,-207,29,29);break;
                case "Roadster":
                    t.flywheel=3;t.lsd=42;t.strut=1;t.damping=110;
                    Line(a,-209,21);Line(a,-243,8);Roundel(Cream,a,-19,-99,105);
                    Top(a,-99,318,37,298);Top(a,-58,318,13,298);break;
                case "NSX":
                    Kit(1,1,0);Roof(Ink);t.toeR=17;t.coastLock=-8;t.exhaust=2;t.clear=8;
                    Panel(Wedge,a,16,-277,423,73,0);Line(0x2377a1,-223,9,0,438,15);
                    Panel(Bars,Silver,168,-147,44,55);break;
                case "E36":
                    Kit(1,1,0);t.reboundF=17;t.reboundR=14;t.barF=5;t.driveLock=12;
                    Panel(Band,a,207,-192,79,348,-32);Panel(Band,0x6492ac,137,-212,29,352,-32);
                    Line(White,-258,9,0,300,-77);TypeLine("3.0",White,-161,-176,56,44);break;
                case "Kenmeri":
                    Kit(1,0,0);t.lsd=47;t.preload=9;t.camberF=24;t.camberR=22;t.exhaust=2;
                    Line(a,-94,46);Line(Cream,-61,8);Line(a,-265,18);
                    Roundel(Cream,a,1,-90,123);Top(a,0,329,154,319);Top(Cream,-95,329,12,319);break;
                case "Stingray":
                    Kit(1,1,1);t.finish=2;t.clear=-20;t.cooling=3;t.weight=2;t.downforce=16;
                    Top(Ink,-161,0,186,1050);Top(a,-52,0,19,1040);
                    Panel(Bars,Ink,-184,-115,73,96);Line(a,-257,12,0,426);break;
                case "Cooper":
                    Roof(a);t.weight=1;t.flywheel=2;t.SetGear(2,104);t.barR=11;
                    Roundel(Cream,Ink,-49,-91,168);Line(a,-281,16);
                    Top(a,121,315,75,341);Top(a,-121,315,75,341);break;
                case "Corolla":
                    t.lsd=50;t.weight=2;t.preload=11;t.damping=108;
                    Line(a,-106,31,1);Line(0xe6ab54,-71,14,1);Line(0x742e2c,-144,18,1);
                    Panel(Band,edition.body,150,-95,139,105);TypeLine("KE70",Cream,148,-93,90,44);break;
                case "Quattro":
                    t.centre=1;t.driveSplit=47;t.antiLag=1;t.bumpF=-14;t.bumpR=-12;t.response=61;
                    Panel(Band,a,321,-101,339,471,-22);Panel(Band,0x9c2b24,126,-109,28,493,-22);
                    Panel(Band,Ink,73,-112,33,508,-22);Line(Ink,-279,26);Tag(White,Ink,-57,-74);
                    Top(a,313,352,236,326);Top(Ink,-263,308,32,284);break;
                case "Elise":
                    Kit(1,0,0);t.camberR=19;t.toeR=15;t.preload=-11;t.weight=1;
                    Top(a,101,0,42,1050);Top(White,139,0,10,1050);
                    Panel(Wedge,a,31,-261,370,86,3);Panel(Bars,a,191,-124,52,68);break;
                case "FordGT":
                    t.stripes=1;t.tyre=(int)Tyre.SportSoft;t.finalDrive=96;t.barF=4;t.bias=59;
                    Line(a,-249,29);Roundel(Cream,Ink,-46,-58,121);
                    Panel(Plate,Cream,0,284,235,110,0,100,PlaneSide.Upper,"61");break;
                case "LeMans":
                    t.stripes=2;t.tyre=(int)Tyre.Intermediate;t.bumpF=-8;t.bumpR=-6;t.frontAero=12;
                    t.downforce=61;t.reboundR=1;t.coastLock=-9;Roof(a);
                    // The side pod and nose already carry the #2 race number.
                    // Keep both exposed, including the cutout at the duct.
                    Panel(Wedge,a,178,-319,708,116,2);Line(White,-271,10,2,681,174);
                    Top(a,295,327,66,291);Top(0x53bed6,337,326,11,289);break;
                case "Fit":
                    Kit(1,0,0);Hood(a);t.driveLock=12;t.lsd=41;t.barR=17;t.flywheel=3;t.SetGear(2,107);
                    Panel(Band,a,-162,-208,43,229,-17);Panel(Band,White,-119,-203,19,215,-17);
                    Line(a,-280,12);TypeLine("1.5 S",Ink,41,-211,94,42);break;
                case "Golf":
                    Kit(1,0,0);t.StanceAlignment();t.seatF=0;t.seatR=1;t.clear=8;
                    Line(a,-152,26);Line(Cream,-182,8);
                    Panel(Grid,a,162,-234,89,72,0,82);break;
                case "Uno":
                    Kit(0,1,0);t.StanceAlignment();t.sectionF=5;t.sectionR=5;t.seatF=0;t.seatR=0;
                    Line(a,-125,11);Line(0xe2ddae,-146,7);Panel(Band,edition.body,150,-135,96,43);
                    TypeLine("MILLE",Cream,153,-135,83,34);break;
                case "Swift":
                    Kit(1,1,0);Roof(a);t.springR=119;t.barR=12;t.damping=112;
                    Panel(Wedge,a,128,-239,581,111,4);Line(Cream,-224,11,4,465,94);
                    Panel(Bars,a,-164,-110,44,48);break;
                case "Abarth":
                    Kit(1,1,1);Roof(a);t.driveLock=18;t.turboBand=1;t.camberF=29;t.barR=14;
                    Panel(Band,a,281,-174,242,454,-36);Panel(Grid,White,179,-114,126,109,0,83);
                    Line(a,-268,74);Tag(Cream,Ink,-43,-59,113,235);
                    Top(a,-130,335,89,260,-11);break;
                case "City":
                    Kit(0,1,0);Roof(0x151b20);t.turbo=t.exhaust=t.flywheel=0;t.response=45;t.brakes=1;
                    Line(a,-227,13);Panel(Band,a,155,-179,12,102,-17);Panel(Ring,a,125,-159,22,55);
                    TypeLine("EV",a,85,-163,40,35);break;
                case "Hako":
                    Kit(1,0,0);t.flywheel=3;t.lsd=42;t.SetGear(2,104);t.SetGear(3,104);t.caliper=Coal+1;
                    Line(a,-113,15,1);Line(Ink,-135,8,1);
                    Panel(Wedge,a,251,-173,236,81,5);TypeLine("S20",Ink,-127,-223,64,44);break;
                case "MR2":
                    Kit(2,1,2);t.turboBand=1;t.toeR=18;t.coastLock=-8;t.downforce=71;
                    Panel(Wedge,a,186,-135,358,324,15);Panel(Wedge,Ink,148,-227,312,141,5);
                    Tag(Ink,White,-57,-100);Top(a,-239,305,94,251,-13);Top(Ink,-166,309,17,242,-13);break;
                case "Mustang":
                    Kit(1,0,0);t.lsd=44;t.preload=12;t.exhaust=2;t.brakes=3;t.bias=64;
                    Top(0x282728,0,0,263,1110);Top(a,-151,0,13,1110);Top(a,151,0,13,1110);
                    Line(a,-232,23);Line(Ink,-258,9);TypeLine("390",Cream,127,-175,56,45);break;
                case "R8":
                    Kit(1,0,1);t.driveSplit=18;t.damping=111;t.exhaust=2;
                    Panel(Band,a,186,28,106,559,-12);Panel(Band,Silver,121,6,14,507,-12);
                    Line(a,-272,12,0,361,-52);break;
                case "SVJ":
                    Kit(0,0,0);Roof(Ink);t.driveSplit=28;t.exhaust=1;t.clear=8;
                    Panel(Wedge,a,74,-224,435,99,4);Panel(Wedge,Ink,85,-254,382,58,3);
                    Top(a,-256,309,23,186,-21);Top(a,256,309,23,186,21);break;
                case "E30":
                    Kit(1,1,0);t.barF=7;t.barR=12;t.lsd=49;t.SetGear(3,105);
                    Panel(Band,a,233,-33,157,528,-28);Panel(Band,0x45a6b5,117,-96,41,521,-28);
                    Panel(Band,Scarlet,78,-120,23,499,-28);Line(a,-272,35);
                    Tag(White,Ink,-78,-78,94,248);Top(a,-225,325,92,313,-26);Top(Scarlet,-138,339,38,313,-26);break;
                case "LMP":
                    t.stripes=3;t.tyre=(int)Tyre.RaceMedium;t.downforce=79;t.frontAero=35;t.driveLock=9;t.lsd=45;
                    Panel(Wedge,a,37,-133,745,213,-4);Panel(Wedge,0xe96422,224,-133,391,94,2);
                    Top(0xe96422,0,425,199,143);Top(Ink,93,299,16,250);
                    Tag(White,Ink,-43,-128,107,304);break;
                case "GT1":
                    t.stripes=2;t.downforce=21;t.frontAero=-8;t.brakes=3;t.pads=3;t.toeR=14;
                    Panel(Wedge,a,292,-232,471,122,7);Panel(Wedge,0xb0739e,274,-264,419,64,7);
                    Top(a,305,309,85,344,-10);Top(0xad718d,-305,309,44,344,10);break;
                case "LMS":
                    t.stripes=3;t.tyre=(int)Tyre.RaceMedium;t.bumpF=-13;t.bumpR=-10;t.reboundF=3;t.downforce=59;
                    Panel(Band,Ink,278,-73,91,460,-23);Line(a,-314,15,-2);Line(Ink,-351,37,-2);
                    Top(a,296,284,41,248,14);break;
                case "Hybrid":
                    t.stripes=1;t.tyre=(int)Tyre.RaceMedium;t.downforce=69;t.frontAero=29;
                    t.reboundF=8;t.reboundR=11;t.barR=5;t.SetGear(4,103);
                    Panel(Wedge,White,152,-245,631,128,3);Line(a,-266,22,3);
                    Top(White,0,389,278,177);Top(a,0,380,103,276);break;
                case "EcoGT":
                    t.stripes=3;t.cooling=3;t.turboBand=2;t.downforce=24;t.SetGear(6,97);
                    Panel(Wedge,a,245,-76,516,126,10);Line(White,-197,12,6,707,153);
                    Line(0x5288ad,-263,37,2);Tag(White,Ink,-58,-86,99,252);
                    Top(White,303,0,14,1120);break;
                case "Carrera":
                    Kit(1,1,1);t.toeR=14;t.driveSplit=27;t.sectionR=t.MaxSection(false);t.camberR=20;t.clear=9;
                    Line(a,-247,18,1,445,-2);Line(0x243640,-272,23,1,465,1);
                    Panel(Bars,a,-151,-177,35,66);break;
                case "Savanna":
                    Kit(1,1,1);t.cooling=3;t.turboBand=1;t.lsd=45;t.flywheel=2;
                    Panel(Wedge,a,117,-228,629,104,2);Line(0x995327,-270,18,2,589,103);
                    TypeLine("ROTARY",Cream,94,-134,109,32);Top(a,-236,301,18,254);break;
                case "Bug":
                    Kit(0,0,0);t.flywheel=3;t.weight=2;t.camberR=29;t.toeR=14;t.rearHeight=8;
                    Line(a,-106,12);Roundel(a,0x234553,-36,-13,129);
                    Panel(Ellipse,a,0,288,278,122,0,96,PlaneSide.Upper);
                    Panel(Star,0x254f6c,0,291,161,68,0,100,PlaneSide.Upper);break;
                case "Yaris":
                    Kit(1,1,0);t.barR=10;t.bumpF=3;t.springF=108;t.springR=113;t.pressureR=209;
                    Line(a,-247,16,1,483);Line(Copper,-269,8,1,429,-23);
                    Panel(Bars,a,171,-164,39,40);break;
                case "Supra":
                    Kit(1,1,1);Hood(a);t.turboBand=0;t.lsd=45;t.cooling=3;t.SetGear(6,96);t.clear=12;
                    Panel(Wedge,a,156,-203,668,177,6);Line(Cream,-178,10,6,492,153);
                    Top(Gold,0,306,22,264);TypeLine("JZA80",Cream,96,-215,103,39);break;
                case "Altezza":
                    Kit(1,1,1);t.StanceAlignment();t.seatF=-2;t.seatR=0;t.sectionR=20;t.exhaust=2;t.caliper=a+1;t.clear=12;
                    Line(a,-246,19,1,501);Line(Cream,-222,8,1,451,-19);
                    Panel(Diamond,a,142,-157,21,67);TypeLine("RS 200",a,72,-158,96,30);break;
                case "AMGGT":
                    Kit(2,1,1);t.finish=2;t.clear=-19;t.turboBand=1;t.cooling=3;t.frontAero=12;t.toeR=15;
                    Top(a,175,298,64,368,-6);Top(0xb4d366,218,296,13,368,-6);
                    Line(a,-235,59,1,569);Panel(Bars,0xabc552,-166,-229,55,43);
                    TypeLine("V8",White,129,-229,42,36);break;
                case "LC500":
                    Kit(1,1,1);Roof(0x202630);t.exhaust=2;t.toeR=12;t.clear=12;
                    t.SetGear(9,99);t.SetGear(10,97);
                    Panel(Wedge,a,79,-259,611,61,4);Line(0x343941,-272,9,4,534,37);
                    Panel(Band,a,196,-126,12,84,-41);break;
                case "MustangGT3":
                    t.downforce=44;t.frontAero=12;t.toeR=13;t.cooling=3;t.coastLock=-6;
                    Top(a,184,357,49,285);Top(White,218,357,8,285);
                    Line(a,-303,21,1,413,18);Line(White,-276,7,1,422,16);break;
                case "M4GT3":
                    t.tyre=(int)Tyre.RaceMedium;t.downforce=72;t.frontAero=31;t.driveLock=-8;t.reboundR=11;
                    Top(a,354,385,145,151,-16);Top(Ink,268,379,15,178,-16);
                    Panel(Wedge,a,316,-57,205,96,-11);Line(a,-339,12,-2,788);break;
                case "MaseratiGT3":
                    t.downforce=31;t.frontAero=4;t.cooling=3;t.lsd=46;t.barF=5;
                    Top(a,303,339,98,247,-21);Top(0x52bdd3,358,350,13,231,-21);
                    Panel(Wedge,0x102e4a,215,-169,549,167,9);Line(a,-245,14,9,430,180);
                    Tag(White,Ink,-37,-71,92,236);break;
                case "AMGGT3":
                    t.frontAero=14;t.downforce=47;t.coastLock=-5;t.cooling=3;t.toeR=9;
                    Top(Ink,267,318,91,322,-7);Top(a,319,314,13,324,-7);
                    Line(a,-256,14,-2,687,43);Panel(Band,Ink,-293,-101,18,108,-17);break;
                case "SupraGT300":
                    t.frontAero=24;t.downforce=62;t.barR=7;t.reboundF=9;t.SetGear(3,105);t.SetGear(4,103);
                    Top(White,324,327,90,281,-15);Top(a,267,326,19,292,-15);
                    Panel(Wedge,Ink,246,-202,421,69,11);Line(a,-226,13,11,319,232);break;
                case "CorvetteGT3":
                    t.downforce=68;t.frontAero=19;t.lsd=55;t.cooling=3;t.driveLock=7;t.toeR=15;
                    Top(a,91,370,34,192);Top(White,121,370,10,192);
                    Panel(Wedge,a,-332,68,153,92,27);Line(White,-299,10,-1,570,-68);break;
                case "FerrariGT3":
                    t.downforce=76;t.frontAero=34;t.barF=5;t.reboundF=11;t.coastLock=-8;t.tyre=(int)Tyre.RaceMedium;
                    Top(a,353,234,74,224,16);Top(Copper,301,249,12,239,16);
                    Panel(Band,a,346,-137,43,102,-27);Line(Copper,-277,12,3,708,54);break;
                case "GT3RS":
                    Kit(2,1,2);t.toeR=17;t.camberF=29;t.camberR=23;t.frontAero=24;t.downforce=73;t.reboundR=9;
                    Top(a,271,341,39,246,-14);Top(Cream,294,345,8,243,-14);
                    Panel(Band,a,-326,-26,25,111,-19);Line(a,-293,12,0,457,-63);
                    Roundel(Cream,a,-47,6,78);break;
                case "SLS":
                    Kit(1,1,1);t.lsd=39;t.toeR=11;t.reboundR=10;t.springF=115;t.caliper=a+1;
                    Top(a,129,302,24,345);Top(Ink,147,302,6,345);
                    Line(a,-252,13,0,419,-12);Line(Ink,-270,5,0,419,-12);
                    Roundel(Cream,Ink,-35,-42,79);break;
                case "Mazda787B":
                    t.cooling=2;t.reboundR=3;t.downforce=42;
                    Top(a,217,262,19,415,9);Top(White,230,266,4,415,9);
                    Line(a,-220,12,2,403,137);break;
                case "Ferrari499P":
                    t.cooling=2;t.frontAero=14;t.downforce=67;t.toeR=11;
                    Top(a,-256,323,17,268,-13);Top(White,-270,325,5,268,-13);
                    Line(a,-229,11,4,445,-72);break;
                case "Porsche963":
                    t.cooling=2;t.downforce=45;t.coastLock=-5;t.bumpR=-4;
                    Top(a,234,283,48,345,8);Top(White,201,283,7,345,8);
                    Line(a,-265,13,-4,573,11);break;
                case "Z432":
                    Hood(Ink);Kit(1,1,1);t.lsd=32;t.caliper=Coal+1;
                    Line(a,-176,28);Line(a,-144,6);
                    Roundel(Cream,Ink,-37,-40,99);break;
                case "Z240":
                    Kit(1,1,1);t.lsd=36;t.cooling=1;t.toeR=12;
                    Line(a,-237,12);Line(White,-252,4);
                    Roundel(White,Ink,-38,-41,110);break;
                case "AZ1":
                    Kit(1,1,1);t.lsd=23;t.turboBand=1;t.cooling=1;Roof(White);
                    Line(a,-198,28,-4,797,-32);Line(Ink,-219,6,-4,797,-32);
                    Top(a,188,277,36,263,-5);Top(Ink,214,277,7,263,-5);break;
                case "Prius":
                    Kit(1,1,1);t.lsd=14;t.caliper=Steel+1;
                    Line(a,-219,23,5,843,-26);Line(0x70babf,-192,8,5,843,-26);
                    Top(a,-259,317,12,291,7);break;
                case "Evo3":
                    t.centre=1;t.driveSplit=50;t.turboBand=1;t.cooling=2;t.antiLag=1;
                    Panel(Wedge,a,135,-98,715,207,10);Line(Ink,-201,16,10,638,137);
                    Roundel(White,Ink,-55,-63,95);Top(a,-212,278,41,298,12);break;
                case "Evo9":
                    Kit(1,1,1);t.centre=1;t.driveSplit=41;t.turboBand=1;t.cooling=2;t.frontLock=-8;t.lsd=38;
                    Roof(Ink);Line(a,-212,20,1,647,-5);Line(White,-230,5,1,647,-5);
                    Panel(Band,a,-292,-135,28,122,-17);break;
                case "EvoX":
                    Kit(1,1,1);t.centre=1;t.driveSplit=44;t.cooling=2;t.turboBand=1;
                    Roof(Ink);Line(a,-197,9,2,675,-17);Line(Coal,-214,13,2,675,-17);
                    Top(a,217,288,10,230,-7);break;
                case "Evo9Wide":
                    // This car already carries the artist's flares, splitter,
                    // skirts and diffuser. Do not stack a procedural kit on it.
                    Kit(0,0,0);t.centre=1;t.driveSplit=38;t.turboBand=2;t.cooling=3;
                    t.tyre=(int)Tyre.RaceMedium;t.brakes=3;t.camberF=24;t.camberR=21;t.toeR=13;t.lsd=44;
                    Roof(Ink);Line(a,-197,17,2,522,-15);Line(White,-215,5,2,522,-15);
                    Top(a,-217,298,25,305,7);Top(White,-196,299,6,305,7);
                    Tag(White,Ink,-47,-62,107,213);break;
                case "GRSupra":
                    Kit(1,1,2);t.cooling=2;t.turboBand=1;t.toeR=12;t.lsd=39;t.caliper=a+1;
                    Roof(Ink);Top(a,248,321,24,348,-6);Top(Ink,225,321,6,348,-6);
                    Line(a,-208,17,0,525,-33);Line(Ink,-226,5,0,525,-33);
                    Panel(Band,a,-249,-158,14,68,-24);break;
                case "AMGGT16":
                    Kit(1,1,1);t.response=46;t.turboBand=1;t.cooling=2;t.toeR=12;t.driveLock=-4;
                    t.SetGear(7,97);t.caliper=Coal+1;
                    Top(a,-254,327,11,283,8);Top(Cream,-240,329,4,283,8);
                    Line(a,-160,9,3,607,-43);Line(Cream,-175,4,3,438,-63);
                    Panel(Band,a,-247,-153,14,66,-22);break;
                case "M3Comp":
                    Kit(1,2,2);t.lsd=48;t.cooling=3;t.driveLock=-5;t.camberF=24;t.toeR=12;t.turboBand=1;
                    Roof(Ink);Top(a,282,354,26,235,-11);
                    Panel(Wedge,0x263450,33,-231,527,89,4);
                    Line(a,-220,10,4,534,31);Line(0xbac1fd,-204,4,4,386,-43);
                    Panel(Band,Ink,317,-109,39,154,-27);break;
                case "GRYaris":
                    t.centre=1;t.driveSplit=49;t.antiLag=1;t.turboBand=1;t.cooling=2;t.bumpF=-15;t.bumpR=-12;
                    Hood(0x334354);Roof(Ink);Panel(Wedge,a,121,-116,821,255,9);
                    Panel(Wedge,0x263b50,241,-193,568,181,8);Line(White,-216,11,8,539,176);
                    Tag(White,Ink,-79,-71,115,241);Top(a,159,337,42,275,-21);break;
            }
            t.marks=marks.ToArray();
            t.NormaliseGears();t.NormaliseEngineering();t.NormaliseDesign();
            return t;
        }
    }
}
