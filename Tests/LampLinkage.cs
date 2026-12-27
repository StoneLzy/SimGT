using System;
using SimGT;
partial class Probe
{
    static void LampGeometry(){
        int n=0;
        for(int i=0;i<Model.All.Length;i++){
            if(!MotorPool.Retractable(i))continue;
            n++;float last=0,peak=0;
            for(int j=0;j<=240;j++){
                float travel=HeadlampLinkage.Angle(i,j/240f);
                Check(travel>=last&&travel<=1&&float.IsFinite(travel),"monotone");
                if(j==0||j==240)Check(travel==j/240f,"end stop");
                if(j==1||j==240)Check(travel-last<.001f,"gentle stop");
                peak=Math.Max(peak,travel-last);last=travel;
            }
            Check(peak<.011f,"no angular jump");
            float scale=i==0?31:MotorPool.Raise[i-MotorPool.First];
            Console.WriteLine($"{Model.All[i].file} {scale:F1} deg, {1/HeadlampLinkage.Speed(i):F3}s, travel at quarter phases {HeadlampLinkage.Angle(i,.25f):F3} {HeadlampLinkage.Angle(i,.5f):F3} {HeadlampLinkage.Angle(i,.75f):F3}");
        }
        Check(n==6,"six retractable units");
        Complete();
    }
}
