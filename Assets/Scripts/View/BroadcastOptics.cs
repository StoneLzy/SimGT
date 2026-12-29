using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace SimGT
{
    public sealed partial class Director
    {
        // 0 is the previous broadcast, for matched recordings. Positive
        // seeds are reproducible across runs. In normal play one identity
        // belongs to the same field from grid to replay, even after a seek.
        internal const int AutoBroadcast=-1;
        internal int BroadcastSeed { get; set; } = Pilot.Trial ? 0x3167 : AutoBroadcast;
        readonly int programmeSalt=Environment.TickCount;
        internal int ProgrammeSeed=>BroadcastSeed>=0?BroadcastSeed:
            rig.field==null?1:(programmeSalt^RuntimeHelpers.GetHashCode(rig.field))&int.MaxValue|1;

        internal enum Framing:byte { Standard, Approach, Departure, Portrait, Panorama, Pair, Tripod, Pass }
        struct Mount
        {
            public int first,span;
            public Vector4 reach;
        }
        Mount[] mounts;
        byte[] interval;
        string surveyCode;
        static Vector4[] catalogue;

        void ReadMounts(Road road){
            if(surveyCode==road.code)return;
            surveyCode=road.code;
            int n=road.length;
            // Compact intervals are indexed by metre. Cross the timing line
            // without changing the take's identity, even when driving backwards.
            int first=0,count=0;
            for(int s=0;s<n;s++){
                if(lenses[s]==lenses[s==0?n-1:s-1])continue;
                if(count==0)first=s;
                count++;
            }
            if(count==0||count>255){interval=null;mounts=null;return;}
            mounts=new Mount[count];interval=new byte[n];
            int begin=first;
            for(int i=0;i<count;i++){
                int end=begin+1;
                while(end<first+n&&lenses[end%n]==lenses[begin])end++;
                mounts[i]=new Mount{first=begin,span=end-begin};
                for(int station=begin;station<end;station++)interval[station%n]=(byte)i;
                begin=end;
            }
            if(catalogue==null){
                var data=Resources.Load<TextAsset>("Courses/TVLong");
                catalogue=!data||data.dataSize%48!=0?System.Array.Empty<Vector4>():
                    System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Vector4>(data.bytes.AsSpan()).ToArray();
            }
            int key=road.code[0]*256+road.code[1];
            for(int i=0;i<catalogue.Length;i+=3){
                var run=catalogue[i];
                if(run.x!=key||run.y!=n||(uint)(int)run.z>=n)continue;
                ref var mount=ref mounts[interval[(int)run.z]];
                // An altered cut or a re-surveyed main lens invalidates this
                // row. The two original mounts remain usable independently.
                if(mount.first!=run.z||mount.first+mount.span!=run.w||
                    lenses[mount.first]!=catalogue[i+1])continue;
                mount.reach=catalogue[i+2];
            }
        }

        static uint Scramble(uint x){
            unchecked{
                x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;
                return x^(x>>16);
            }
        }

        uint TakeKey(Road road,Motion state,int id,Vector4 normal,out Vector4 reach,out float phase){
            reach=default;phase=0;
            if(BroadcastSeed==0||state.serviceLane||state.pit>=0)return 0;
            ReadMounts(road);
            if(interval==null)return 0;
            int at=Mathf.FloorToInt(state.station),s=road.Index(at);
            // Grid and pit cranes retain their original sight lines and timing.
            if(lenses[s]!=normal)return 0;
            var m=mounts[interval[s]];
            int offset=road.Index(s-m.first);
            phase=Mathf.Clamp01((offset+state.station-at)/m.span);
            reach=m.reach;
            unchecked{
                return Scramble((uint)ProgrammeSeed^(uint)(at-offset)*0x9e3779b9u^
                    (uint)id*0x51ed270bu^(uint)road.length*0x1b873593u)|1;
            }
        }

        static Framing Pattern(uint key,bool remote){
            if(key==0)return Framing.Standard;
            return ((key>>16)%5) switch{
                0=>Framing.Approach,
                1=>Framing.Departure,
                2=>remote?Framing.Portrait:Framing.Panorama,
                3=>Framing.Portrait,
                _=>remote?Framing.Approach:Framing.Standard
            };
        }

        // A live director cannot inspect a future pass. Only use validated
        // mounts and keep the decision independent of each frame's traffic.
        Vector4 LiveAngle(Road road,Motion state,int id,float clock,out Framing framing,out float phase){
            var lens=Locate(road,state,clock,out var cover);
            uint key=TakeKey(road,state,id,lens,out var reach,out phase);
            bool remote=reach.w>0&&(key&255)<93;
            framing=Pattern(key,remote);
            if(remote)return reach;
            if(key!=0&&cover.w>0&&((key>>8)&255)<54)return cover;
            return lens;
        }

        // Effective target at the car in metres. Reframe slowly over the
        // full take. The physical eight-corner fit still wins near the eye.
        static float Glass(Framing framing,float phase,float nominal,float distance){
            if(framing==Framing.Standard)return nominal;
            float blend=SMath.Smooth(phase);
            float outer=distance<61?SMath.Smooth((distance-17)/44):1f;
            float tight=Mathf.Min(1.23f,nominal*.741f);
            float open=Mathf.Max(2.38f,nominal*1.132f);
            float size=framing switch {
                Framing.Portrait=>tight+.104f,
                Framing.Approach=>Mathf.Lerp(open,tight,blend),
                Framing.Departure=>Mathf.Lerp(tight,open,blend),
                Framing.Panorama=>Mathf.Lerp(3.14f,2.21f,blend),
                Framing.Pair=>2.43f,
                _=>nominal
            };
            return Mathf.Lerp(nominal,size,outer);
        }

        static void ComparePositions(Replay tape,int frame,int id,Vector3 target,System.Span<int> rivals){
            for(int n=0;n<rivals.Length;n++){
                if(n==id)continue;
                float distance=(tape.samples[frame+n].pose.center-target).sqrMagnitude;
                if(distance<12*12)rivals[n]+=distance<6*6?2:1;
            }
        }

        // Look down the actual racing line before committing to a fixed lens.
        // A straight approach can use a locked head; a crossing needs a pan.
        // In either case the car grows in the frame as it comes towards us.
        void StagePass(ref Shot shot,Replay tape,int id,int first,int stop,uint key){
            if(shots.Count>0&&shots[shots.Count-1].framing is Framing.Tripod or Framing.Pass)return;
            var car=rig.field[id];
            var box=car.MotionBounds;
            Vector3 eye=shot.lens;
            Vector3 Point(int i)=>FollowPoint(tape.samples[i%Replay.capacity*tape.cars+id].pose,car.model)-eye;
            Vector3 initial=Point(first),final=Point(stop-1);
            float near=Mathf.Min(initial.magnitude,final.magnitude);
            Vector3 extreme=initial.normalized;
            float dot=1;
            for(int k=first;k<stop;k+=4){
                var v=Point(k);
                near=Mathf.Min(near,v.magnitude);
                float cosine=Vector3.Dot(v.normalized,initial.normalized);
                if(cosine<dot){dot=cosine;extreme=v.normalized;}
            }
            if(near<6||Mathf.Max(initial.magnitude,final.magnitude)<1.42f*near)return;
            // Bound the complete pass in both axes so a resize or a narrow
            // display doesn't turn a static shot into a compensating zoom.
            var axis=(initial.normalized+extreme).normalized;
            if(dot>.48f&&axis.y<=0){
                var inverse=Quaternion.Inverse(Quaternion.LookRotation(axis));
                Vector2 limits=default;
                float smallest=float.MaxValue;
                int last=Mathf.Min(stop,tape.written-1);
                for(int k=first;k<=last+1;k+=2){
                    var p=tape.samples[Mathf.Min(k,last)%Replay.capacity*tape.cars+id].pose;
                    var center=inverse*(p.center+p.Orientation*box.center-eye);
                    var q=inverse*p.Orientation;
                    var a=q*Vector3.right*box.extents.x;
                    var b=q*Vector3.up*box.extents.y;
                    var c=q*Vector3.forward*box.extents.z;
                    var margin=new Vector3(Mathf.Abs(a.x)+Mathf.Abs(b.x)+Mathf.Abs(c.x),
                        Mathf.Abs(a.y)+Mathf.Abs(b.y)+Mathf.Abs(c.y),Mathf.Abs(a.z)+Mathf.Abs(b.z)+Mathf.Abs(c.z));
                    float depth=Mathf.Max(.1f,center.z-margin.z);
                    float span=Mathf.Max(margin.x,margin.y*1.78f);
                    smallest=Mathf.Min(smallest,span/Mathf.Max(.1f,center.z+margin.z));
                    limits=Vector2.Max(limits,new Vector2(Mathf.Abs(center.x)+margin.x,Mathf.Abs(center.y)+margin.y)/depth);
                }
                limits*=1.16f;
                float width=Mathf.Max(limits.x,limits.y*1.78f);
                // A head that holds the entire straight can turn the car
                // into a speck for several seconds. Pan those takes instead.
                if(limits.x<.94f&&limits.y<.67f&&width*near<13.8f&&smallest>=.06f*width){
                    shot.framing=Framing.Tripod;shot.fixedAim=eye+axis*near;
                    shot.aperture=limits;
                    return;
                }
            }
            if(initial.magnitude<1.68f*near||initial.magnitude>near*13||
               final.magnitude<near*1.2f||near>52||((key>>23)&255)>150)return;
            shot.framing=Framing.Pass;
            shot.aperture.y=(box.extents.magnitude+.4f)/near;
        }

        // Sample relative positions symmetrically. A rival dropping back,
        // a seek and a reverse pass all produce the same pan and lens.
        void FrameBattle(Replay tape,Shot shot,int id,float at,CarPose car,Vector3 eye,float aspect,
                         ref Vector3 aim,ref float half){
            float radius=Mathf.Min(.32f,Mathf.Max(0,Mathf.Min(at-tape.Start,tape.End-at)));
            Vector3 Average(int i)=>(tape.At(at-radius,i).pose.center+tape.At(at+radius,i).pose.center)*.5f;
            var leader=Average(id);
            Vector3 line=(car.center-eye).normalized;
            float distance=Vector3.Distance(car.center,eye);
            Vector3 shift=default;
            float total=1.12f;
            Span<float> weights=stackalloc float[2];
            Span<CarPose> rivals=stackalloc CarPose[2];
            int n=shot.flank>=0?2:1;
            for(int j=0;j<n;j++){
                int slot=j==0?shot.partner:shot.flank;
                rivals[j]=tape.At(at,slot).pose;
                var relative=rivals[j].center-car.center;
                relative+=Vector3.ClampMagnitude(Average(slot)-leader-relative,.65f)*.36f;
                rivals[j].center=car.center+relative;
                float depth=Vector3.Dot(line,relative);
                var offset=relative-line*depth;
                float weight=SMath.Smooth((15-relative.magnitude)/8f)*
                    SMath.Smooth((10-offset.magnitude)/5f)*SMath.Smooth((distance+depth-5)/6f);
                weights[j]=weight;
                offset.y=Mathf.Clamp(offset.y,-.48f,.48f);
                shift+=offset*weight;total+=weight;
            }
            float activity=SMath.Smooth((distance-5)/9f);
            aim+=Vector3.ClampMagnitude(shift/total,2.05f)*activity;
            float baseHalf=half;
            for(int j=0;j<n;j++){
                if(weights[j]<=0)continue;
                int slot=j==0?shot.partner:shot.flank;
                var body=rig.field[slot].MotionBounds;
                float fit=FitBox(eye,rivals[j],aim,body.center,body.extents,aspect)*1.17f;
                float need=Mathf.Min(baseHalf*1.97f,fit);
                float wide=RoundMax(baseHalf,need,.13f*baseHalf);
                half=Mathf.Max(half,Mathf.Lerp(baseHalf,wide,weights[j]*activity));
            }
        }
    }
}
