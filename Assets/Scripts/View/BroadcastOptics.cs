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

        internal enum Framing:byte { Standard, Approach, Departure, Portrait, Panorama, Pair }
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

        // Track a particular opponent through the pass. Let the framing
        // return to the selected car as they separate, never snap to whoever
        // happens to be nearest on a single sample.
        static Vector3 PairAim(Replay tape,int rival,float time,float window,CarPose car,Vector3 eye){
            float radius=Mathf.Min(window,.204f);
            Vector3 p=tape.At(time,rival).pose.center;
            Vector3 a=tape.At(time-radius,rival).pose.center,b=tape.At(time+radius,rival).pose.center;
            Vector3 relative=p-car.center+(a+b-2*p)*.16f;
            float weight=SMath.Smooth((18f-relative.magnitude)/10.7f);
            var line=(car.center-eye).normalized;
            Vector3 offset=relative-Vector3.Dot(line,relative)*line;
            weight*=SMath.Smooth((8.52f-offset.magnitude)/4.41f);
            offset.y=Mathf.Clamp(offset.y,-.43f,.43f);
            return Vector3.ClampMagnitude(offset*.4f,1.31f)*weight;
        }
    }
}
