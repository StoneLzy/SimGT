using System;
using static SimGT.SMath;

namespace SimGT
{
    public readonly struct Targets
    {
        public readonly float skill,brakeAt,gold,silver,bronze;
        readonly int lesson;
        readonly float route,lateral,braking,pickup;
        internal Targets(float gold,float silver,float bronze,int lesson=-1,float route=-1,
            float lateral=1,float braking=1,float pickup=1,float skill=1,float brakeAt=-1)
        {
            this.gold=gold;this.silver=silver;this.bronze=bronze;
            this.lesson=lesson;this.route=route;this.lateral=lateral;this.braking=braking;
            this.pickup=pickup;this.skill=skill;this.brakeAt=brakeAt;
        }
        public float At(int medal)=>medal>=3?gold:medal==2?silver:bronze;
        public int Medal(float value)
        {
            if(!(value>0))return 0;
            // Judge on the same millisecond displayed on the result card.
            float ms=MathF.Round(value*1000);
            return ms<=MathF.Round(gold*1000)?3:ms<=MathF.Round(silver*1000)?2:ms<=MathF.Round(bronze*1000)?1:0;
        }
        public float Timeout=>bronze*1.4f+7;
        public Instructor Teacher(Vehicle v)=>lesson<0?new Instructor(v,skill,brakeAt):
            new Instructor(v,skill,brakeAt,-1,new Coaching(DrivingSchool.Lessons[lesson],route,lateral,braking,pickup));
    }
    public static partial class DrivingSchool
    {
        // Gold, silver, bronze, then the instructor's strategy. The last
        // number in each comment is a physical run in the player runtime.
        // Validate both books along with the actual ghost via Tests/School/run verify.
        // Corners: lesson index / pro-line mix / lateral & braking budgets /
        // throttle pickup. An explicit skill uses the original marked path.
        // Advanced gold marks use the slower of the CoreCLR and player-math
        // witnesses, plus 0.28 / 0.21 / 0.165 percent for I / A / S
        // (minimum 48 ms, rounded up to the next centisecond).
        public static readonly Targets[] Marks=Both(StandardMarks(),MasterMarks());
        static Targets[] StandardMarks()=>new Targets[]{
            // Stage 1
            new Targets(13.65f,14.30f,16.65f, brakeAt:184.2f),                                     // 01  FJ  Fit          13.446
            new Targets(11.98f,12.60f,14.75f, brakeAt:335.2f),                                     // 02  MN  City         11.900
            new Targets(15.35f,16.15f,18.80f, 2, 0.500f, 1.176f, 1.387f, 1.366f),                 // 03  TC  15.252
            new Targets(18.99f,19.95f,23.65f, 3, 0.945f,1.190f,1.391f,1.959f),                     // 04  TC  Roadster     18.867
            new Targets(15.90f,16.70f,20.20f, 4, pickup:1.960f,skill:2.237f),                      // 05  YM  Swift        15.798
            new Targets(11.50f,12.10f,14.70f, 5, 0.730f,1.445f,1.121f,2.650f),                     // 06  TC  Trueno       11.400
            new Targets(14.76f,15.50f,18.40f, 6, 1.047f,1.269f,1.033f,1.706f),                     // 07  LS  Cooper       14.658
            new Targets(19.69f,20.65f,25.80f, 7, 0.897f,1.349f,1.403f,1.412f),                     // 08  RB  Golf         19.566
            new Targets(14.83f,15.55f,18.55f, 8, 1.031f,1.122f,1.404f,1.465f),                     // 09  BH  Abarth       14.724
            new Targets(23.38f,24.55f,29.40f, 9, 0.651f,1.030f,1.385f,2.147f),                     // 10  FJ  Civic        23.237
            // Stage 2
            new Targets(17.75f,18.65f,21.95f, 10, 0.336f,1.238f,1.216f,2.130f),                    // 11  SZ  E36          17.661
            new Targets(16.20f,17.00f,20.70f, 11, 0.583f,1.244f,1.284f,2.413f),                    // 12  LS  MR2          16.110
            new Targets(24.30f,25.50f,30.90f, 12, 1.038f,1.188f,1.350f,1.695f),                    // 13  RB  Quattro      24.187
            new Targets(19.34f,20.30f,24.50f, 13, 0.157f, 1.284f, 1.119f, 2.111f),                // 14  TK  19.247
            new Targets(16.36f,17.20f,20.70f, 14, 0.210f, 1.106f, 1.226f, 2.680f),                // 15  FJ  16.271
            new Targets(18.57f,19.50f,23.50f, 15, 0.696f, 1.391f, 1.324f, 1.684f),                // 16  NG  18.477
            new Targets(19.21f,20.15f,23.90f, 16, 0.750f,1.210f,1.296f,1.000f),                    // 17  SZ  NSX          19.121
            new Targets(23.20f,24.35f,29.35f, 17, 0.851f, 1.094f, 1.241f, 1.765f),                // 18  YM  23.085
            new Targets(22.31f,23.45f,28.25f, 18, pickup:1.900f, skill:2.230f),                   // 19  RB  22.196
            new Targets(39.53f,41.50f,50.05f, 19, 0.493f, 1.038f, 1.389f, 2.420f),                // 20  NG  39.331
            // Stage 3
            new Targets(38.54f,40.35f,48.95f, 20, 0.373f,1.191f,1.477f,1.793f),                    // 21  TC  FD           38.428
            new Targets(35.20f,36.85f,46.90f, 21, 0.261f,1.268f,1.273f,2.461f),                    // 22  FJ  GRSupra      35.096
            new Targets(41.72f,43.65f,55.35f, 22, 0.949f,1.238f,1.489f,1.678f),                    // 23  MN  Altezza      41.595
            new Targets(35.91f,37.60f,48.45f, 23, 0.281f,1.217f,1.175f,2.650f),                    // 24  SZ  Elise        35.805
            new Targets(32.48f,34.00f,41.25f, 24, pickup:2.619f,skill:1.841f),                     // 25  LS  R34          32.373
            new Targets(29.56f,31.05f,37.40f, 25, pickup:2.112f, skill:1.334f),                   // 26  TK  29.468
            new Targets(39.31f,41.15f,50.70f, 26, 0.771f,1.173f,1.336f,1.997f),                    // 27  SP  R8           39.192
            new Targets(36.45f,38.25f,46.15f, 27, 0.695f, 1.116f, 1.042f, 1.540f),                // 28  SZ  36.339
            new Targets(32.93f,34.45f,41.85f, 28, 0.419f,1.432f,1.021f,2.606f),                    // 29  PI  GRYaris      32.837
            new Targets(57.28f,59.95f,72.75f, 29, 0.804f,1.255f,1.129f,2.511f),                    // 30  FJ  Evo3         57.115
            // Stage 4
            new Targets(45.80f,47.70f,57.25f, 30, 0.667f,1.216f,1.472f,2.222f),                    // 31  MN  AMGGT        45.703
            new Targets(50.16f,52.25f,62.70f, 31, 0.802f,1.272f,1.425f,2.453f),                    // 32  BH  MR2          50.047
            new Targets(25.11f,26.15f,31.40f, 32, 0.591f,1.172f,1.285f,1.978f),                    // 33  DY  SVJ          25.054
            new Targets(51.38f,53.50f,65.05f, 33, 0.545f,1.265f,0.950f,2.650f),                    // 34  TK  Evo9         51.270
            new Targets(48.29f,50.30f,63.50f, 34, 0.132f,1.238f,1.038f,1.832f),                    // 35  PI  FordGT       48.183
            new Targets(18.05f,18.80f,22.70f, 35, 0.304f,1.397f,1.476f,2.237f),                    // 36  SP  EcoGT        18.000
            new Targets(52.33f,54.50f,72.35f, 36, 0.710f,1.434f,1.318f,2.415f),                    // 37  YM  M4GT3        52.217
            new Targets(50.06f,52.15f,69.05f, 37, 0.403f,1.418f,1.410f,1.853f),                    // 38  RB  R35          49.946
            new Targets(48.34f,50.35f,65.90f, 38, 0.374f,1.264f,1.440f,1.974f),                    // 39  SZ  GT1          48.230
            new Targets(69.15f,72.00f,87.50f, 39, 0.341f, 1.109f, 1.410f, 1.552f),                // 40  NN  68.996
            // Stage 5
            new Targets(73.69f,76.50f,94.35f, 40, 0.991f,1.206f,1.425f,1.679f),                    // 41  TC  Trueno       73.560
            new Targets(110.40f,114.60f,138.55f, 41, 1.042f,1.245f,0.950f,2.628f),                 // 42  LS  E30         110.207
            new Targets(122.28f,126.95f,155.80f, 42, 0.481f,1.219f,1.474f,2.648f),                 // 43  BH  Civic       122.069
            new Targets(125.10f,129.90f,156.20f, 43, 0.640f,1.140f,1.080f,1.700f),                 // 44  FJ  EvoX        124.888
            new Targets(160.82f,166.95f,201.80f, 44, 1.020f,1.095f,0.967f,1.569f),                 // 45  TK  R35         160.546
            new Targets(118.20f,122.70f,150.95f, 45, 0.479f,1.359f,1.043f,1.418f),                 // 46  IM  GT3RS       118.002
            new Targets(123.68f,128.40f,164.35f, 46, 0.899f,1.274f,1.446f,2.295f),                 // 47  YM  AMGGT3      123.470
            new Targets(124.84f,129.60f,184.60f, 47, 0.779f,1.409f,1.417f,2.350f),                 // 48  PI  EcoGT       124.570
            new Targets(122.63f,127.30f,161.75f, 48, 0.303f,1.197f,1.469f,2.497f),                 // 49  SZ  LeMans      122.415
            new Targets(164.16f,170.90f,212.60f, 49, 0.524f, 1.388f, 1.160f, 1.675f),             // 50  SP  163.621
        };
    }
}
