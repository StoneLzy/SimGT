using SimGT;
using System;
using static System.MathF;

partial class Probe
{
    // Reconstruct the atmosphere independently for a second peer, a seek
    // back through a weather front, a camera cut and a different frame rate.
    static void CheckOutlook()
    {
        int calls=0,points=0;
        void Expect(bool ok,string why){calls++;if(!ok)throw new Exception("Sky "+why);}
        bool Equal(Weather a,Weather b)=>a.cloud==b.cloud&&a.haze==b.haze&&a.overcast==b.overcast&&
            a.ceiling==b.ceiling&&a.thickness==b.thickness&&a.skyWarmth==b.skyWarmth&&a.deckShade==b.deckShade&&
            a.windX==b.windX&&a.windZ==b.windZ&&a.altitude==b.altitude&&a.azimuth==b.azimuth&&a.airMass==b.airMass&&
            a.rainMove.x==b.rainMove.x&&a.rainMove.z==b.rainMove.z&&a.rainDrift.x==b.rainDrift.x&&a.rainDrift.z==b.rainDrift.z;
        Expect(SkyVariation.Next(int.MaxValue)==1&&SkyVariation.Next(-5)==1&&SkyVariation.Next(41)==42,"serial");
        foreach(var seed in new[]{int.MinValue,-3745123,0,1234,int.MaxValue})
            for(int round=0;round<32;round++)
                Expect(SkyVariation.Online(seed,round)>0&&SkyVariation.Online(seed,round)!=SkyVariation.Online(seed,round+1),"peer serial");
        float drift=0,maxCloudDelta=0,smallestSweep=2;
        var samples=new[]{0,5,15,31,50,67,88,146,191,239,279,322,354,697,720,924,2511,3600,9181};
        for(int course=0;course<Tracks.Count;course++)foreach(Sky sky in Enum.GetValues(typeof(Sky)))
        foreach(DayPart part in Enum.GetValues(typeof(DayPart))){
            float low=2,high=-2;
            for(int n=0;n<11;n++){
                int serial=n==10?SkyVariation.Online(int.MaxValue,course):n;
                var view=new SkyVariation(course,serial);
                foreach(var tick in samples){
                    float time=tick+.217f,x=course*419-2017,z=-1131+course*176;
                    Weather At(float t)=>Weather.At(sky,t,Tracks.Japan(course),part,x,z);
                    var orig=At(time);var w=orig;
                    view.Apply(sky,ref w);points++;
                    Expect(w.rainfall==orig.rainfall&&w.water==orig.water&&w.heavy==orig.heavy&&w.flood==orig.flood&&
                        w.shower==orig.shower&&w.night==orig.night&&w.localHour==orig.localHour,"preserve road, tyre and wetness");
                    if(serial==0){Expect(Equal(orig,w),"reference");continue;}
                    if(tick==31&&n<9){high=Max(high,w.deckShade);low=Min(low,w.deckShade);}
                    Expect(w.haze>=0&&w.haze<=1&&w.cloud>=0&&w.cloud<=1&&w.overcast>=0&&w.overcast<=1&&w.thickness>0&&
                        w.ceiling>=354&&w.altitude>=1.57f&&w.altitude<=61.5f&&Abs(w.deckShade)<=1&&Abs(w.skyWarmth)<=1.01f&&
                        Abs(w.airMass)<=1.01f,"bounded atmosphere");
                    var cache=orig;view.Solar(ref cache);
                    Expect(cache.altitude==w.altitude&&cache.azimuth==w.azimuth,"solar cache");
                    var later=At(time+47);view.Apply(sky,ref later);
                    var peer=orig;new SkyVariation(Tracks.Eifel(course)?13:course,serial).Apply(sky,ref peer);
                    Expect(Equal(peer,w),"seek or peer mismatch");
                    const float dt=.125f;
                    var p=At(time-dt);var q=At(time+dt);view.Apply(sky,ref p);view.Apply(sky,ref q);
                    drift=Max(drift,Max(Abs((q.rainMove.x-p.rainMove.x)/(2*dt)-w.rainDrift.x),
                        Abs((q.rainMove.z-p.rainMove.z)/(2*dt)-w.rainDrift.z)));
                    var next=At(time+1f/60);view.Apply(sky,ref next);
                    maxCloudDelta=Max(maxCloudDelta,Abs(next.cloud-w.cloud));
                }
            }
            smallestSweep=Min(smallestSweep,high-low);
        }
        Console.WriteLine($"Max 60Hz cloud step {maxCloudDelta:F6}, wind error {drift:F6} m/s, minimum deck range {smallestSweep:F3}.");
        Expect(smallestSweep>.53f,"insufficient variation");Expect(drift<.012f,"streak direction");Expect(maxCloudDelta<.004f,"cloud pop");
        Console.WriteLine($"PASS {calls} checks / {points} reconstructed skies across {Tracks.Count} venues.");
    }
}
