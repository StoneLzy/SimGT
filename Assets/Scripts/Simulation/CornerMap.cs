using System;
using System.Collections.Generic;
using static System.MathF;

namespace SimGT
{
    // Distances are measured along the survey. A reference never follows
    // the driver's speed, the braking model, or the choice of tyre.
    internal static class CornerMap
    {
        internal enum Kind { Turn, Apex, Exit }
        internal readonly struct Cue
        {
            public readonly int s;
            public readonly Kind kind;
            public readonly V2 point;
            public readonly float height;

            public Cue(Road road,int station,Kind type){
                s=station;kind=type;
                // Keep the steering marker's exact station. Project only
                // across its section, never along the road to a nearby kerb.
                ref var p=ref road.nodes[s];
                int side=Sign(p.line);
                bool eifel=road.code=="NN"||road.code=="NG"||road.code=="NE";
                // Centre of the edge stripe. Take the asphalt-side yellow
                // stripe at Daytona's double line, even on a bank transition.
                float inset=road.Superspeedway?(side<0?.152f:.115f):eifel?.154f:.156f;
                float d=side*(p.width-inset);
                point=p.Point(d);
                height=p.Elevation(d)+.024f;
            }
        }
        struct Bend {public int s,side;public float strength,lineK;}
        internal static Cue[] Build(Road road){
            int n=road.length;
            var nodes=road.nodes;
            // A long banked oval has no local clipping point. Tiny variations
            // in a survey would otherwise pick a spot on the approach. Use
            // the centre of each continuous high bank, clear of the tri-oval.
            if(road.Superspeedway){
                var banks=new List<Cue>();
                const float threshold=.4f; // bank stores the cross slope
                for(int i=0;i<n;i++){
                    if(Abs(nodes[i].bank)<threshold||Abs(nodes[road.Index(i-1)].bank)>=threshold)continue;
                    int count=1;
                    while(count<n&&Abs(nodes[road.Index(i+count)].bank)>=threshold)count++;
                    if(count>=200)banks.Add(new Cue(road,road.Index(i+count/2),Kind.Apex));
                }
                if(banks.Count>0){
                    banks.Sort((a,b)=>a.s.CompareTo(b.s));
                    return banks.ToArray();
                }
            }
            // Smooth small survey kinks before finding lobes. Work once
            // during scene construction, not every time the driver brakes.
            var curve=new float[n];
            float sum=0;
            for(int j=-8;j<=8;j++)sum+=nodes[road.Index(j)].k;
            for(int i=0;i<n;i++){
                curve[i]=sum/17;
                sum+=nodes[road.Index(i+9)].k-nodes[road.Index(i-8)].k;
            }
            var bends=new List<Bend>();
            // A flat top can contain several local maxima. Use the
            // combination of actual line offset and curvature to choose
            // the clipping point nearest the inside of this particular arc.
            for(int i=0;i<n;i++){
                float peak=Abs(curve[i]);
                if(peak<(road.Superspeedway?.0029f:.00326f)||
                    peak<=Abs(curve[road.Index(i-1)])||peak<Abs(curve[road.Index(i+1)]))continue;
                int side=Sign(curve[i]);
                float change=0;
                for(int j=-41;j<=41;j++)change+=Max(0,side*curve[road.Index(i+j)]);
                if(change<.234f)continue;
                float best=-100;int apex=i;
                for(int j=-34;j<=34;j++){
                    int idx=road.Index(i+j);
                    ref var pt=ref nodes[idx];
                    float k=curve[idx]*side;
                    if(k<peak*.33f)continue;
                    float score=side*pt.line/pt.width+.19f*Min(1,k/peak)-.00012f*j*j;
                    if(score>best){best=score;apex=idx;}
                }
                ref var a=ref nodes[apex];
                if(a.line*side<Min(.8f,a.width*.115f))continue;
                float bend=0;
                for(int j=-9;j<=9;j++)bend+=side*nodes[road.Index(apex+j)].lineK;
                bend/=19;
                if(bend<.00165f)continue;
                var next=new Bend{s=apex,side=side,strength=peak*(.65f+best),lineK=bend};
                bool shared=false;
                for(int j=bends.Count-1;j>=0;j--){
                    var old=bends[j];
                    int d=(int)road.Signed(apex-old.s);
                    int interval=Math.Abs(d);
                    if(interval>380)continue;
                    bool close=interval<(old.side==side?83:32);
                    if(!close&&old.side==side){
                        // Split a true double apex only if there is room to
                        // leave the inside line or unwind between the two.
                        close=true;
                        for(int k=1;k<interval;k+=4){
                            int idx=road.Index(old.s+k*Sign(d));
                            if(curve[idx]*side<.44f*Min(peak,Abs(curve[old.s]))||
                                nodes[idx].line*side<Min(nodes[old.s].line*side,a.line*side)-1.75f){
                                close=false;break;
                            }
                        }
                    }
                    if(!close)continue;
                    if(next.strength>old.strength)bends[j]=next;
                    shared=true;break;
                }
                if(!shared)bends.Add(next);
            }
            bends.Sort((a,b)=>a.s.CompareTo(b.s));
            var cues=new List<Cue>();
            for(int i=0;i<bends.Count;i++){
                var a=bends[i];
                cues.Add(new Cue(road,a.s,Kind.Apex));
                // Fast sweepers need a single sight point. Tight sequences
                // share one entry and one release instead of forcing the
                // driver to open the wheel between linked corners.
                if(a.lineK<.01025f)continue;
                void Shoulder(int dir,int index){
                    int gap=(int)road.Wrap((bends[index].s-a.s)*dir);
                    if(gap>0&&gap<131)return;
                    int reach=Math.Min(gap==0?125:(gap-29)/2,124);
                    float span=SMath.Clamp(26+3.6f/Sqrt(a.lineK),36,76);
                    float value=-100;int shoulder=-1;
                    for(int j=26;j<=reach;j++){
                        int s=road.Index(a.s+j*dir);
                        ref var hit=ref nodes[s];
                        float swing=-hit.line*a.side/hit.width;
                        if(swing<.155f)continue;
                        float score=swing-.29f*SMath.Sq((j-span)/span);
                        if(score>value){value=score;shoulder=s;}
                    }
                    if(shoulder>=0)cues.Add(new Cue(road,shoulder,dir<0?Kind.Turn:Kind.Exit));
                }
                Shoulder(-1,(i+bends.Count-1)%bends.Count);
                Shoulder(1,(i+1)%bends.Count);
            }
            cues.Sort((a,b)=>a.s.CompareTo(b.s));
            return cues.ToArray();
        }
        // Locate the first marker ahead, including the start/finish seam.
        internal static int First(Cue[] cues,float position){
            int lo=0,hi=cues.Length;
            while(lo<hi){
                int m=(lo+hi)/2;
                if(cues[m].s<position)lo=m+1;else hi=m;
            }
            return lo==cues.Length?0:lo;
        }
    }
}
