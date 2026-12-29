using System;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    public sealed partial class Director
    {
        // A pair of additional sight lines per take, surveyed against the
        // circuit, surroundings, barriers and tree hulls by replaylens.py.
        // Used by planned replays and the live team broadcast.
        readonly Dictionary<Vector4,(Vector4 low,Vector4 stand,int risk)> replayPosts=new();
        string replayCourse;

        void ReadReplayPosts(Road road){
            if(replayCourse==road.code)return;
            replayCourse=road.code;
            replayPosts.Clear();
            var data=Resources.Load<TextAsset>("Courses/TVLow");
            if(!data||data.dataSize%64!=0)return;
            ReadMounts(road);
            var rows=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Vector4>(data.bytes.AsSpan());
            int key=road.code[0]*256+road.code[1];
            for(int i=0;i<rows.Length;i+=4){
                var run=rows[i];
                // The upper bits flag the original main and cover lenses
                // when the outer scenery intersects their line of sight.
                int code=(int)run.x;
                if((code&65535)!=key||Mathf.Abs(run.y)!=road.length)continue;
                int start=(int)run.z,span=(int)run.w-start;
                var lens=rows[i+1];
                // Check the source lens and both cuts before accepting a row.
                // Negative track lengths mark the separate standing start cuts.
                if(run.y<0){
                    int first=start-(int)road.GridLine+80,last=first+span;
                    if(first<0||span<1||last>startLenses.Length||
                       startLenses[first]!=lens||startLenses[last-1]!=lens||
                       first>0&&startLenses[first-1]==lens||last<startLenses.Length&&startLenses[last]==lens)continue;
                }else{
                    if(interval==null||(uint)start>=road.length||lenses[start]!=lens)continue;
                    var mount=mounts[interval[start]];
                    if(mount.first!=start||mount.span!=span)continue;
                }
                replayPosts[lens]=(rows[i+2],rows[i+3],code>>16);
            }
        }

        struct ReplayPost
        {
            internal Vector4 lens;
            internal int hidden,samples;
            internal float pan,peak,pitchSum,dropSum,rise,near;
            internal ReplayPost(Vector4 eye):this(){lens=eye;near=float.MaxValue;}

            internal void Observe(CarPose car,Vector3 target,bool blocked){
                if(blocked)hidden++;
                pan=Mathf.Max(pan,PanRisk(lens,car,target));
                float range=Mathf.Max(.1f,Vector3.Distance(lens,target));
                float pitch=Mathf.Asin((lens.y-target.y)/range)*Mathf.Rad2Deg;
                near=Mathf.Min(near,range);
                rise=Mathf.Max(rise,target.y+.14f-lens.y);
                peak=Mathf.Max(peak,pitch);
                pitchSum+=pitch;dropSum+=lens.y-target.y;samples++;
            }

            // Use the actual vertical angle over the whole take. A post only
            // two metres off the verge can still look down a steep hillside.
            internal float Cost(float angle,bool longLens){
                float count=Mathf.Max(1,samples);
                float slope=Mathf.Abs(pitchSum/count-angle);
                // With a long lens, even a shallow angle can show only
                // asphalt. Prefer a post close to roof height for low takes.
                float drop=angle<2?Mathf.Clamp(dropSum/count-1.6f,0,7):0;
                return slope*.78f+drop*.64f+Mathf.Max(0,peak-10)*.34f+Mathf.Max(0,peak-22)*.6f+
                    Mathf.Max(0,pan-1.43f)*4.8f+Mathf.Max(0,10-near)*2+
                    rise*11+hidden*3.6f+(longLens&&near<43?1.68f:0);
            }
        }

        static int ChooseReplayPost(Span<ReplayPost> posts,uint key,int fujiStart,int risk){
            // Most shots are low trackside pans. Retain occasional raised
            // views for the shape of a corner and separation in heavy traffic.
            uint style=(key>>8)&255;
            float pitch=key==0?2.9f:style<164?1.25f:style<226?3.8f:7.1f;
            bool longLens=key!=0&&(key&255)<119;
            int best=0;
            float cost=(risk&1)!=0?float.MaxValue:posts[0].Cost(pitch,longLens)-(FujiVista(fujiStart,0)?3f:0);
            for(int j=1;j<posts.Length;j++){
                ref var trial=ref posts[j];
                if(trial.lens.w<=0||(risk&(1<<j))!=0||trial.hidden>posts[0].hidden)continue;
                float next=trial.Cost(pitch,longLens)-(FujiVista(fujiStart,j)?3f:0);
                if(next<cost){cost=next;best=j;}
            }
            return best;
        }

        // At Fuji these surveyed positions look towards the summit through
        // gaps in the trees. Keep the wider gate during the actual crossing,
        // including when the field is bunched on its first lap.
        static bool FujiVista(int start,int post)=>start switch{
            779=>post==3||post==4,
            2055=>post==0,
            3252=>post==3,
            _=>false
        };

        // Half the vertical field at the car, in metres. A slow push can
        // end with a brief close pass. Bound that detail by seconds, not
        // by a fraction of a long straight or a slow hairpin.
        static float ReplayGate(Shot shot,bool fuji,float phase,float at,out float detail){
            float normal=fuji?3.78f:3.13f;
            float open=fuji?5.02f:4.08f;
            float blend=SMath.Smooth(phase);
            detail=0;
            if(shot.vista==779)return Mathf.Lerp(10.44f,normal,SMath.Smooth((phase-.11f)/.36f));
            if(shot.vista>0)return shot.vista==2055?7.65f:8.85f;
            float span=shot.end-shot.start;
            float inShot=at-shot.start;
            float size=normal;
            switch(shot.framing){
                case Framing.Approach:
                    size=Mathf.Lerp(open,normal,blend);
                    detail=SMath.Smooth(1-(shot.end-at)/2.38f);break;
                case Framing.Departure:
                    size=Mathf.Lerp(normal,open,blend);
                    detail=SMath.Smooth(1-inShot/2.38f);break;
                case Framing.Portrait:
                    size=normal-.24f;
                    detail=SMath.Smooth(1-Mathf.Abs(inShot-.52f*span)/1.94f);break;
                case Framing.Panorama:
                    size=Mathf.Lerp(open+.67f,normal+.24f,blend);break;
                case Framing.Pair:
                    size=normal+.27f;break;
            }
            detail*=SMath.Smooth((span-1.6f)/2);
            return Mathf.Lerp(size,fuji?1.85f:1.58f,detail);
        }
    }
}
