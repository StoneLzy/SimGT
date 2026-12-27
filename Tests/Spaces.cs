using System;
using System.IO;
using System.Linq;
using static System.MathF;
using static SimGT.SMath;
using SimGT;
partial class Probe
{
    static void SoundFieldTests(string[] args)
    {
        string dir=Path.Combine(".work/qa/music",args.Length>1?Path.GetFileName(args[1]):"space");
        Directory.CreateDirectory(dir);
        foreach(var code in Tracks.Code){
            var route=Course(code);
            int count=0;float side=0,roof=0;
            foreach(bool service in new[]{false,true}){
                int start=service?route.entry:0,end=service?route.exit:route.length;
                for(int j=start;j<=end;j++){
                    float s=j+(j==end?0:.32f);
                    var line=route.At(s);
                    var pos=service?route.ServicePoint(s,route.FastLane(s,line.lane)):line.p;
                    var f=route.Space(s,pos,service);
                    bool valid=f.left>0&&f.left<65&&f.right>0&&f.right<65&&f.height>=1.1f&&f.height<33
                        &&f.diffuse>=0&&f.diffuse<=1&&f.enclosure>=0&&f.enclosure<=1.001f&&Abs(f.axis.Sq-1)<.038f;
                    Check(valid,$"{code} map {service} {s} [{f.left},{f.right},{f.height},{f.axis.Sq}]");
                    side+=.5f*(f.leftGain+f.rightGain);roof+=f.enclosure;count++;
                }
            }
            Check(side/count>.10f,code+" nonempty reflection map");
            Console.WriteLine($"{code} {count} probes, mean sides {side/count:F3}, equivalent enclosure {roof:F0} m");
        }
        var tk=Course("TK");var ym=Course("YM");
        var bore=tk.Space(4720,tk.At(4720).p);
        var ramp=ym.Space(420,ym.ServicePoint(420,ym.At(420).lane),true);
        Check(bore.topGain>.9f&&bore.left>7&&bore.left<8.5f&&bore.enclosure>.98f,"park bore");
        Check(ramp.right<3.5f&&ramp.left<3.5f&&ramp.enclosure>.98f&&ym.Space(420,ym.At(420).p).enclosure<.1f,"underpass isolated from track");
        var ear=new V2(1,0);
        var wall=new AcousticSpace{axis=ear,left=2.85f,leftGain=.94f};
        var stand=new AcousticSpace{axis=ear,left=9,leftGain=.88f,right=12,rightGain=.34f,diffuse=.59f};
        float[] Impulse(in AcousticSpace room,int hz,bool reverse=false,float amount=0){
            var f=new Reflections();
            f.Locate(room,default,0,reverse?-ear:ear);
            f.Begin(hz,amount);
            var result=new float[4*hz];
            for(int i=-hz/2;i<2*hz;i++){
                float m=0,s=0;
                f.Mix(i==0?1:0,1f/hz,ref m,ref s);
                if(i>=0){result[i*2]=m+s;result[i*2+1]=m-s;}
            }
            return result;
        }
        foreach(int hz in new[]{8000,44100,48000,96000,192000}){
            var near=Impulse(wall,hz);
            int n=Array.FindIndex(near,x=>Abs(x)>1e-6f)/2;
            float L=near.Where((x,i)=>i%2==0).Sum(x=>x*x),R=near.Where((x,i)=>i%2==1).Sum(x=>x*x);
            Check(Abs(n-2*wall.left*hz/343)<1.01f&&L>R*10&&R>.000001f,"wall timing and separation");
            var flipped=Impulse(wall,hz,true);
            Check(flipped.Select((v,i)=>v==near[i^1]).All(x=>x),"listener heading mirrors return");
            var tunnel=Impulse(bore,hz);var seats=Impulse(stand,hz);
            var open=Impulse(default,hz);
            float Power(float[] trace,float start,float end){
                double sum=0;
                for(int k=(int)(start*hz)*2;k<(int)(end*hz)*2;k++)sum+=trace[k]*trace[k];
                return 10*Log10((float)sum+1e-30f);
            }
            float late=Power(tunnel,.25f,.5f),residual=Power(tunnel,1.75f,2);
            float slope=(late-Power(tunnel,.75f,1.0f))*2;
            Check(open.All(q=>q==0)&&late>Power(seats,.25f,.5f)+12&&residual<late-50&&slope>34&&slope<67,"controlled diffuse decay "+hz);
            Console.WriteLine($"{hz} Hz, L/R {10*Log10(L/R):F2} dB, echo {1000*n/(float)hz:F3} ms, tunnel decay {slope:F2} dB/s, tail {late:F1} to {residual:F1} dB");
            var reset=new Reflections();
            reset.Locate(ramp,default,0,ear);reset.Begin(hz,0);
            for(int i=0;i<hz/5;i++){
                float m=0,s=0;reset.Mix(.57f*Sin(i*.039f),1f/hz,ref m,ref s);
            }
            reset.cut++;reset.Locate(default,default,0,ear);reset.Begin(hz,1);
            float peak=0;
            for(int i=0;i<hz;i++){
                float m=0,s=0;reset.Mix(0,1f/hz,ref m,ref s);
                if(i>hz/6)peak=Max(peak,Abs(m)+Abs(s));
            }
            Check(peak<1e-9f,"no stale delay after a cut");
        }
        SoundScenes(dir,bore,stand);
        Complete();
    }
}
