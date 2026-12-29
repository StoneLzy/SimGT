using System;
using SimGT;
using static System.MathF;

partial class Probe
{
    static void CheckFollow()
    {
        void Require(bool q,string msg){if(!q)throw new Exception(msg);}
        for(int mode=0;mode<=3;mode++){
            float previous=0;
            foreach(int hz in new[]{240,144,120,90,60,50,30,24}){
                RideResponse ride=default;
                float total=0,maxRoll=0,maxPitch=0;
                for(int f=0;f<=hz*2;f++){
                    float t=(float)f/hz;
                    float s=.027f*Sin(2*PI*4*t);
                    ride.Advance(t,false,mode,37+4*t,s,s*.24f,-s*.4f,s,0);
                    maxPitch=Max(maxPitch,Abs(ride.Pitch));
                    maxRoll=Max(maxRoll,Abs(ride.Roll));
                    float before=ride.Lift;
                    ride.Advance(t,false,mode,100,1,1,1,1,40);
                    Require(ride.Lift==before,"paused movement");
                    total+=before*before;
                }
                float rms=Sqrt(total/(2*hz+1));
                if(mode==3){
                    Require(!ride.Active&&rms==0&&ride.Width==0,"disabled motion");
                    continue;
                }
                if(hz==240)previous=rms;
                Require(Abs(rms-previous)<.00049f,"frame dependent travel "+rms+" "+hz);
                Require(maxRoll>0&&maxRoll<1&&maxPitch>0&&maxPitch<1,"bounded rotation");
                if(hz==60)Console.WriteLine($"ride {mode}: RMS {rms*1000:F2} mm, roll {maxRoll:F3}, pitch {maxPitch:F3}");
                ride.Advance(.1f,false,mode,30,1,-1,-1,1,50);
                Require(ride.Lift==0&&ride.Fore==0&&ride.Roll==0,"rewind");
                ride.Advance(.13f,true,mode,30,.04f,.04f,.04f,.04f,0);
                for(int j=1;j<=hz*2;j++){
                    ride.Advance(.13f+j/(float)hz,false,mode,30,.04f,.04f,.04f,.04f,0);
                    Require(ride.Lift==0&&ride.Fore==0&&ride.Pitch==0&&ride.Roll==0,"smooth road");
                }
                ride.Advance(2.15f,false,mode,29.8f,.04f,.04f,.04f,.04f,9);
                Require(ride.Pitch>0&&ride.Fore>0,"impact");
                ride.Advance(3,false,mode,100,0,0,0,0,0);
                Require(ride.Lift==0&&ride.Fore==0&&ride.Width>.8&&ride.Width<3.5f,"hitch");
            }
        }
        float Arc(int hz,float level,int motion=0){
            float error=0;
            for(int f=0;f<hz;f++)
                error=ChaseResponse.Offset(error,60f/hz,1f/hz,36f,level);
            if(motion>0)for(int f=0;f<hz/2;f++)
                error=ChaseResponse.Offset(error,motion==2?-60f/hz:0,1f/hz,36f,level);
            return error;
        }
        float last=-1,peak=0;
        for(int j=0;j<=100;j++){
            float amount=j*.01f,offset=Arc(60,amount);
            if(offset<=last||offset>29||!float.IsFinite(offset))throw new Exception("chase order "+j);
            last=offset;
            for(int m=0;m<=2;m++)foreach(int freq in new[]{24,30,50,60,90,120,144}){
                float v=Arc(freq,amount,m);
                float e=Abs(v-Arc(240,amount,m));
                if(e>.39f)throw new Exception($"chase dt {amount} {freq} {m} {e}");
                peak=Max(peak,e);
            }
            if(Arc(60,amount,1)>1.9f||Arc(60,amount,2)>-1)throw new Exception("settling "+j);
            if(j%25==0)Console.WriteLine($"{j}% 60 deg/s yaw {offset:F2} deg, 0.5 s straight {Arc(60,amount,1):F2} deg, 0.5 s opposite {Arc(60,amount,2):F2} deg");
        }
        if(ChaseResponse.Offset(22,90,.6f,50,1)!=0)throw new Exception("hitch");
        Console.WriteLine($"101 settings passed, max spread from 240 Hz = {peak:F4} deg");
    }
}
