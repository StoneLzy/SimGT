using System;
using System.Linq;
using SimGT;
partial class Probe
{
    static void CheckCorners(){
        int total=0,kerbs=0;
        foreach(var code in Tracks.Code){
            var r=Course(code);
            var cues=CornerMap.Build(r);
            void Require(bool b,string name){if(!b)throw new Exception(code+" "+name);}
            Console.WriteLine($"{code} {cues.Count(q=>q.kind==CornerMap.Kind.Apex),2}/{cues.Length,3} "+string.Join(" ",cues.Select(q=>"IAO"[(int)q.kind]+q.s.ToString())));
            Require(cues.Length>=2,"missing corners");
            int last=cues[cues.Length-1].s-r.length;
            foreach(var q in cues){
                var p=r.nodes[q.s];
                Require(q.s-last>=23,"close "+q.s+" vs "+last);
                Require(Math.Abs(p.line)<p.width-.34f,"outside "+q.s);
                Require(q.kind!=CornerMap.Kind.Apex||p.k*p.line>0,"inside "+q.s);
                Require(cues[CornerMap.First(cues,q.s)].s==q.s,"lookup "+q.s);
                // Query the wheel contact model independently of visual placement.
                int side=Math.Sign(p.line);
                var patch=r.Ground(q.point,q.s,halfWidth:.025f,halfLength:.035f);
                Require(Math.Abs(r.Signed(patch.station-q.s))<.02f,"other branch "+q.s);
                Require((q.point-p.p).Dot(p.t.Right)*side>0,"wrong side "+q.s);
                Require(q.height>patch.h&&q.height-patch.h<.048f,"foot above surface "+q.s);
                Require(patch.type==Surface.Road&&patch.paint>.99f&&patch.kerb==0&&patch.edge<0,
                    "foot must be on the asphalt stripe "+q.s);
                float expected=r.Superspeedway?(side<0?.152f:.115f):.156f;
                Require(Math.Abs(patch.edge+expected)<.01f,"edge stripe centre "+q.s);
                if(r.HasKerb(q.s,side))kerbs++;
                last=q.s;
            }
            for(int s=0;s<r.length;s++){
                int i=CornerMap.First(cues,s);
                var next=r.Wrap(cues[i].s-s);
                var prev=r.Wrap(cues[(i+cues.Length-1)%cues.Length].s-s);
                Require(prev>next,"seam "+s);
            }
            int InRange(int start,int end,CornerMap.Kind kind)=>cues.Count(q=>q.s>=start&&q.s<=end&&q.kind==kind);
            if(code=="FJ"){
                Require(InRange(620,719,CornerMap.Kind.Turn)==1&&InRange(720,770,CornerMap.Kind.Apex)==1&&
                    InRange(771,844,CornerMap.Kind.Exit)==1,"T1 three cues");
                Require(cues.Any(q=>q.kind==CornerMap.Kind.Turn&&q.s==681)&&
                    cues.Any(q=>q.kind==CornerMap.Kind.Apex&&q.s==747)&&
                    cues.Any(q=>q.kind==CornerMap.Kind.Exit&&q.s==813),"T1 original turn timing");
            }
            if(code=="SZ"){
                Require(InRange(4890,5020,CornerMap.Kind.Apex)==1&&cues.Count(q=>q.s>=4740&&q.s<5130)==1,"130R single cue");
                Require(InRange(5360,5465,CornerMap.Kind.Apex)==2&&cues.Count(q=>q.s>=5360&&q.s<5465)==2,"chicane");
            }
            if(code=="DY"){
                Require(cues.Length==2&&cues.All(q=>q.kind==CornerMap.Kind.Apex),"oval edge");
                Require(Math.Abs(cues[0].s-1082)<5&&Math.Abs(cues[1].s-2941)<5,"bank centres");
            }
            total+=cues.Length;
        }
        Console.WriteLine($"PASS {Tracks.Count} layouts, {total} corner references, all on edge stripes, {kerbs} beside raised kerbs");
    }
}
