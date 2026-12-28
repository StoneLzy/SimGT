using System;
using static SimGT.SMath;

namespace SimGT
{
    public readonly struct Targets
    {
        public readonly float skill,brakeAt,gold,silver,bronze;
        public Targets(float skill,float brakeAt,float gold,float silver,float bronze)
        {
            this.skill=skill;this.brakeAt=brakeAt;this.gold=gold;this.silver=silver;this.bronze=bronze;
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
        public Instructor Teacher(Vehicle v)=>new Instructor(v,skill,brakeAt);
    }
    public static partial class DrivingSchool
    {
        // Per-exercise witnesses, validated by Tests/School on the real
        // simulation. First two columns control the reference driver only.
        public static readonly Targets[] Marks={
            // Stage 1
            new Targets(1.00f,185.9f,13.75f,14.35f,16.65f),       // 01  FJ  Fit          13.488
            new Targets(1.00f,337.5f,12.15f,12.70f,14.75f),       // 02  MN  City         11.954
            new Targets(1.00f,347.6f,12.00f,12.55f,14.55f),       // 03  FJ  Civic        11.829
            new Targets(1.60f,-1.0f,19.50f,20.35f,23.60f),        // 04  TC  Roadster     19.341
            new Targets(1.85f,-1.0f,16.65f,17.40f,20.15f),        // 05  YM  Swift        16.471
            new Targets(1.85f,-1.0f,12.10f,12.75f,14.65f),        // 06  TC  Trueno       12.002
            new Targets(1.85f,-1.0f,15.20f,15.95f,18.40f),        // 07  LS  Cooper       15.041
            new Targets(1.85f,-1.0f,21.20f,22.15f,25.70f),        // 08  RB  Golf         21.017
            new Targets(1.40f,-1.0f,15.30f,16.00f,18.55f),        // 09  BH  Abarth       15.143
            new Targets(1.60f,-1.0f,24.25f,25.30f,29.35f),        // 10  FJ  Civic        24.039
            // Stage 2
            new Targets(1.85f,-1.0f,17.85f,19.10f,21.90f),        // 11  SZ  E36          17.724
            new Targets(1.85f,-1.0f,17.15f,18.05f,20.65f),        // 12  LS  MR2          17.013
            new Targets(1.21f,-1.0f,25.65f,26.75f,30.70f),        // 13  RB  Quattro      25.470
            new Targets(2.10f,-1.0f,12.00f,12.50f,14.35f),        // 14  BH  E30          11.888
            new Targets(2.10f,-1.0f,13.70f,14.80f,17.30f),        // 15  FJ  Elise        13.583
            new Targets(1.60f,-1.0f,21.70f,22.60f,25.95f),        // 16  TC  Savanna      21.519
            new Targets(1.85f,-1.0f,19.85f,20.75f,23.80f),        // 17  SZ  NSX          19.700
            new Targets(1.21f,-1.0f,23.65f,24.65f,28.30f),        // 18  YM  R34          23.484
            new Targets(1.40f,-1.0f,20.65f,21.50f,24.70f),        // 19  PI  Mustang      20.491
            new Targets(2.10f,-1.0f,26.25f,27.35f,31.40f),        // 20  MN  Turbo        26.056
            // Stage 3
            new Targets(2.20f,-1.0f,21.95f,23.50f,27.10f),        // 21  TC  FD           21.835
            new Targets(2.10f,-1.0f,29.90f,33.25f,38.65f),        // 22  SZ  Elise        29.717
            new Targets(2.20f,-1.0f,21.25f,23.15f,26.40f),        // 23  IM  E36          21.104
            new Targets(2.20f,-1.0f,20.25f,22.50f,25.65f),        // 24  MN  NSX          20.105
            new Targets(2.10f,-1.0f,25.55f,27.45f,31.20f),        // 25  LS  R34          25.414
            new Targets(1.60f,-1.0f,28.45f,30.15f,35.25f),        // 26  FJ  Carrera      28.278
            new Targets(1.85f,-1.0f,20.95f,22.60f,26.00f),        // 27  SP  R8           20.799
            new Targets(1.75f,-1.0f,19.55f,20.70f,23.55f),        // 28  SZ  R35          19.432
            new Targets(2.20f,-1.0f,23.20f,24.90f,28.20f),        // 29  RB  FD           23.061
            new Targets(2.20f,-1.0f,27.70f,29.60f,33.80f),        // 30  IM  Ferrari      27.537
            // Stage 4
            new Targets(1.00f,410.1f,13.35f,13.85f,15.60f),       // 31  FJ  R34          13.179
            new Targets(2.00f,-1.0f,30.00f,31.65f,35.80f),        // 32  BH  Trueno       29.865
            new Targets(1.21f,-1.0f,23.05f,23.95f,26.90f),        // 33  DY  LMS          22.910
            new Targets(1.85f,-1.0f,28.10f,30.00f,34.50f),        // 34  TK  R34          27.941
            new Targets(1.95f,-1.0f,37.05f,40.60f,48.10f),        // 35  PI  FordGT       36.856
            new Targets(2.30f,-1.0f,21.85f,22.70f,25.50f),        // 36  SP  EcoGT        21.758
            new Targets(2.30f,-1.0f,27.80f,31.15f,36.30f),        // 37  YM  LMS          27.679
            new Targets(2.30f,-1.0f,47.85f,52.60f,63.05f),        // 38  RB  R35          47.650
            new Targets(2.30f,-1.0f,27.65f,30.05f,35.05f),        // 39  SZ  GT1          27.497
            new Targets(2.30f,-1.0f,30.55f,33.55f,38.60f),        // 40  SP  Hybrid       30.411
            // Stage 5
            new Targets(1.85f,-1.0f,78.30f,81.65f,94.20f),        // 41  TC  Trueno       78.004
            new Targets(2.10f,-1.0f,113.85f,121.55f,138.30f),     // 42  LS  E30         113.432
            new Targets(2.30f,-1.0f,126.35f,136.70f,155.65f),     // 43  BH  Civic       125.883
            new Targets(2.20f,-1.0f,129.55f,137.05f,155.90f),     // 44  FJ  R34         129.095
            new Targets(1.60f,-1.0f,164.55f,173.15f,201.80f),     // 45  TK  R35         163.931
            new Targets(1.60f,-1.0f,124.50f,130.45f,150.15f),     // 46  IM  Ferrari     124.021
            new Targets(2.30f,-1.0f,129.50f,140.85f,164.35f),     // 47  YM  LMS         129.025
            new Targets(1.85f,-1.0f,142.05f,153.80f,183.80f),     // 48  PI  EcoGT       141.550
            new Targets(2.10f,-1.0f,131.10f,139.85f,161.75f),     // 49  SZ  LeMans      130.639
            new Targets(2.30f,-1.0f,142.35f,152.60f,174.40f),     // 50  SP  Hybrid      141.817
        };
    }
}
