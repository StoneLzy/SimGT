using System;

namespace SimGT
{
    // Shared by Unity and the native Switch frontend. Keep presentation data
    // beside the desktop UI, independent of fonts, input APIs and rendering.
    public sealed partial class ClubGame
    {
        internal static readonly string[] Tyres=Array.ConvertAll(Compound.All,r=>r.name);
        internal static readonly string[] RubberCodes=Array.ConvertAll(Compound.All,r=>r.code);
        internal static readonly string[] TrackNames={"筑波赛车场","拉古纳塞卡赛道","铃鹿赛道","富士高速赛道","布兰兹哈奇大奖赛道","蒙扎国家赛车场","斯帕弗朗科尔尚赛道","红牛环赛道","伊莫拉赛车场","亚斯码头赛道","东京高速路·汐留","菲利普岛大奖赛赛道","戴通纳国际赛车场","纽博格林北环","纽博格林 GP","纽博格林 24h 联合环"};
        internal static readonly string[] Level={"入门","休闲","标准","进阶","专家"};
        internal static readonly string[] Skies={"晴天","晴天 · 黄昏","雨天","阵雨","雨转晴","暴雨","动态天气","多云"};
        internal static readonly string[] Hours={"清晨","早上","正午","黄昏","夜晚","昼夜循环"};
        internal static readonly string[] HourCode={"05:20","08:30","12:00","17:40","21:00","12 MIN"};
        internal static readonly string[] InvalidReason={"有效","四轮出界","碰撞护墙","赛道救援","维修区计时","发生碰撞","发车圈"};
        internal static readonly string[] EventNames={"冲刺赛","计时挑战","耐力赛","巡回锦标赛","自由模式"};
        internal static readonly string[] RadioLabel={"常规","追击","超车","防守","保胎省油","全力","进站"};
        internal static readonly string[] Stages={"关闭","低","标准","高"};
        internal static readonly string[] SlowingModes={"关闭","仅收油","轻制动","加强制动与跟车"};
        internal static readonly string[] Shift={"手动","自动"};
        internal static readonly int[] PredictionDelta={0,30,60,120};
        internal static readonly string[] PredictionLabels={"现在","+30 s","+60 s","+120 s"};
        internal static readonly float[] Ranges={2000,5000,10000};

        internal static string DriverMessage(Intention state,DriverOrder order)
        {
            switch(state){
                case Intention.Launch:return "起步阶段，保持发车线路";
                case Intention.Tow:return "跟紧前车，利用尾流加速";
                case Intention.Prepare:return "接近前车，准备变线";
                case Intention.PassLeft:return "向左变线，尝试超越";
                case Intention.PassRight:return "向右变线，尝试超越";
                case Intention.SideBySide:return "正在并排，保持线路";
                case Intention.CoverLeft:return "封住左侧，保留车距";
                case Intention.CoverRight:return "封住右侧，保留车距";
                case Intention.LeaveRoom:return "侧方有车，留出空间";
                case Intention.BackOut:return "收回进攻，重新找机会";
                case Intention.Conserve:return "控制滑移，提前收油";
                case Intention.Lift:return "抬油滑行，节约能量";
                case Intention.Pit:return "进入维修区，准备减速";
                case Intention.NoGap:return "没有安全空隙，暂时跟车";
                case Intention.Wet:return "湿地抓地不足，延后进攻";
                case Intention.BrakeZone:return "进入制动区，等出弯再进攻";
                case Intention.Return:return "安全返回比赛线路";
                case Intention.Finish:return "已冲线，驶离终点区";
            }
            return order==DriverOrder.Defend?"观察后车，守住比赛线路":
                order==DriverOrder.Attack?"寻找超车机会，缩短车距":
                order==DriverOrder.Hard?"全力争取圈速，缩小制动余量":
                order==DriverOrder.Push?"提高节奏，争取更快圈速":"保持节奏，按车距调整线路";
        }
        internal static string RaceReply(CallOutcome last)=>last switch{
            CallOutcome.Passed=>"已完成超越，恢复原节奏",
            CallOutcome.Clear=>"已拉开距离，恢复原节奏",
            CallOutcome.LostPlace=>"后车已通过，重新跟进",
            CallOutcome.Expired=>"本轮攻防结束，恢复原节奏",
            CallOutcome.TargetOut=>"已脱离对手，恢复原节奏",
            _=>null
        };
        internal static int DialMarks(Vehicle v)=>v.spec.model.Electric?10:(int)MathF.Ceiling((v.spec.limit+160)*.001f);
        internal static float DialReading(Vehicle v,float maximum){
            if(!v.spec.model.Electric)return MathF.Max(0,v.rpm);
            float output=v.battery.NetKW;
            return Math.Clamp(MathF.Abs(output)/(output<0?46+5.8f*v.spec.setup.intake:v.spec.hp*.7355f),0,1)*maximum;
        }
        internal static float ShiftFlash(Vehicle v,float revs,float clock)=>v.spec.model.Direct?0:
            Math.Clamp((revs/v.spec.limit-.934f)*43,0,1)*(.529f+.471f*MathF.Sin(clock*33));
        internal static bool ManualPedals(Session race)=>!race.ComputerDriver&&!race.player.Guided&&!race.player.done;
        internal static float SteeringInput(Vehicle v)=>Math.Clamp(v.steer/.423f,-1,1);
        internal static int LeastTread(Vehicle v){
            int least=100;
            for(int j=0;j<4;j++)
                least=Math.Min(least,(int)MathF.Round(100*Math.Clamp(1-v.wheels[j].wear,0,1)));
            return least;
        }
        internal static bool EchoDue(float time,float prior)=>MathF.Abs(time-prior)>=.22f||time<prior||prior<0;
        // Both displays sample the same moving fronts in world space. Texture
        // dimensions and the orientation of each drawing surface stay local.
        internal static bool SampleEcho(Sky sky,float time,float x,float z,float scale,int half,int grid,float[] rain){
            if(sky!=Sky.Dynamic&&sky!=Sky.Storm)return false;
            for(int j=0;j<grid;j++){
                float row=z+scale*(2*j-half+.5f);
                for(int i=0;i<grid;i++)
                    rain[j*grid+i]=Weather.Rate(sky,time,x+scale*(2*i-half+.5f),row);
            }
            return true;
        }
        internal static string NowCast(Weather w){
            if(w.rainfall>1.19f)return "Storm";
            if(w.rainfall>.37f)return "Rain";
            if(w.rainfall>.042f)return "Overcast";
            if(w.overcast>.584f||w.cloud>.47f)return "Cloud";
            if(w.night>.5f)return "Moon";
            if(w.evening>.6f)return "Sunset";
            return "Sun";
        }
    }
}
