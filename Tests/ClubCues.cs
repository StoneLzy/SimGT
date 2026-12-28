using System;
using System.IO;
using System.Linq;
using SimGT;

partial class Probe
{
    static void ClubSounds(){
        passed=failed=0;
        const string folder=".work/qa/Signals";
        Directory.CreateDirectory(folder);
        var data=File.ReadAllBytes("Assets/Resources/Audio/ClubCues.bytes");
        var set=new ClubBank(data);
        var dir=Path.Combine(folder,"Levels.csv");
        using var rows=new StreamWriter(dir);
        rows.WriteLine("cue,rate,peak,rms,stereo,maxStep");
        void Reject(byte[] stream){
            try{new ClubBank(stream);Check(false,"reject incomplete bank");}catch(IOException){Check(true,"checked length");}catch(InvalidDataException){Check(true,"checked layout");}
        }
        Reject(data.Take(18).ToArray());Reject(data.Take(data.Length-5).ToArray());
        foreach(int rate in new[]{44100,48000,96000}){
            var d=new MotorDSP{Signals=set,level=0,cueLevel=.7f,alertMix=.8f,musicMix=.6f};
            float[] block=new float[958];
            foreach(ClubCue cue in Enum.GetValues(typeof(ClubCue))){
                if(cue==ClubCue.None||cue==ClubCue.StopAward)continue;
                d.Process(block,2,rate);
                Check(d.Play(cue),"queue "+cue);
                int frames=0;
                double energy=0,side=0;
                float peak=0,delta=0,prev=0;
                int target=(int)Math.Ceiling((double)set.clips[(int)cue].Length*.5*rate/set.rate);
                while(frames<target+2000){
                    d.Process(block,2,rate);
                    for(int i=0;i<block.Length;i+=2){
                        float l=block[i],r=block[i+1];
                        peak=Math.Max(peak,Math.Max(Math.Abs(l),Math.Abs(r)));
                        delta=Math.Max(delta,Math.Abs(l-prev));prev=l;
                        energy+=l*l+r*r;side+=Math.Abs(l-r);
                        frames++;
                    }
                }
                rows.WriteLine(FormattableString.Invariant($"{cue},{rate},{peak:F5},{Math.Sqrt(energy/(2*frames)):F6},{side/frames:F6},{delta:F6}"));
                Check(peak>.017f&&peak<.49f&&energy>1e-4&&side>.002&&prev==0&&delta<.18f,"play and tail "+rate+" "+cue);
            }
            d.alertMix=d.musicMix=0;
            d.Process(block,2,rate);
            d.Play(ClubCue.Move);d.Play(ClubCue.Bronze);
            d.Process(block,2,rate);
            Check(block.All(x=>x==0),"zero buses "+rate);
            d.Play(ClubCue.StopAward);d.alertMix=.8f;d.musicMix=.7f;
            for(int i=0;i<rate/479;i++)d.Process(block,2,rate);
            d.Play(ClubCue.Laurel);d.Play(ClubCue.Trophies);
            for(int i=0;i<rate/479;i++)d.Process(block,2,rate);
            Check(block.Any(x=>x!=0),"award present");
            d.Play(ClubCue.StopAward);
            for(int i=0;i<rate/479/4;i++)d.Process(block,2,rate);
            Check(block.All(x=>x==0),"skip award stops within 250ms");
            // The loader can finish or be dismissed between audio callbacks.
            // Reject stale voices, retain the next button and let overlapping
            // title heads decay well inside the 295 ms visual dissolve.
            var title=new MotorDSP{Signals=set,cueLevel=.7f,alertMix=.8f,musicMix=0};
            title.Process(block,2,rate);
            title.Play(ClubCue.Approach);title.Play(ClubCue.Insignia);title.StopTitle();
            title.Process(block,2,rate);
            Check(block.All(x=>x==0),"dismiss while waiting for callback "+rate);
            title.Play(ClubCue.Approach);
            for(int j=0;j<rate/479/3;j++)title.Process(block,2,rate);
            Check(block.Any(x=>x!=0),"title uses effects, independent of music "+rate);
            title.Play(ClubCue.Insignia);title.Process(block,2,rate);
            title.StopTitle();
            title.Process(block,2,rate);
            Check(block.Any(x=>x!=0),"title fades instead of hard cut "+rate);
            for(int j=0;j<rate/479/6;j++)title.Process(block,2,rate);
            Check(block.All(x=>x==0),"both title voices clear before home "+rate);
            title.Play(ClubCue.Settle);title.StopTitle();title.Play(ClubCue.Relay);
            title.Process(block,2,rate);
            Check(block.Any(x=>x!=0),"skip preserves following switch "+rate);
            var silent=new MotorDSP{Signals=set,cueLevel=.7f,alertMix=0,musicMix=1};
            silent.Play(ClubCue.Approach);silent.Play(ClubCue.Insignia);silent.Play(ClubCue.Settle);
            silent.Process(block,2,rate);
            Check(block.All(x=>x==0),"title respects muted effects "+rate);
            GC.Collect();
            long start=GC.GetAllocatedBytesForCurrentThread();
            for(int j=0;j<2400;j++){
                if(j%5==0)d.Play(j%10==0?ClubCue.Move:ClubCue.Confirm);
                d.Process(block,2,rate);
            }
            long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
            Console.WriteLine($"Voice callback {rate} Hz, 2400 mixed blocks, allocated {bytes} bytes");
            Check(bytes==0,"steady-state callback");
        }
        // Audio exported by the production mixer at default page volumes.
        var dsp=new MotorDSP{Signals=set,cueLevel=.7f,alertMix=.8f,musicMix=.6f};
        float[] reel=new float[2*48000*24];
        int cursor=0;
        void Clip(float length,params ClubCue[] events){
            foreach(var c in events)dsp.Play(c);
            float[] samples=new float[(int)Math.Round(48000*length)*2];
            dsp.Process(samples,2,48000);
            samples.CopyTo(reel,cursor);cursor+=samples.Length;
        }
        Clip(.2f);
        Clip(.22f,ClubCue.Move);Clip(.26f,ClubCue.Move);Clip(.55f,ClubCue.Confirm);
        Clip(.67f,ClubCue.Back);Clip(.99f,ClubCue.Purchase);
        Clip(1,ClubCue.Three);Clip(1,ClubCue.Two);Clip(1,ClubCue.One);Clip(1,ClubCue.Go);
        Clip(3.86f,ClubCue.Gold,ClubCue.Medal);
        Clip(8.12f,ClubCue.Laurel,ClubCue.Trophies);
        WritePcm(Path.Combine(folder,"ClubReel.wav"),reel.Take(cursor).ToArray());
        Complete();
    }
}
