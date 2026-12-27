using UnityEngine;
using System.Collections.Generic;

namespace SimGT
{
    public sealed partial class Director
    {
        public struct Shot
        {
            public float start,end;
            public Vector4 lens;
            public int blocked,hidden;
            public bool high;
        }
        public readonly List<Shot> shots=new List<Shot>(80);
        public float TakeStart{get;private set;}
        public int CoverShots{get;private set;}
        public int PrimaryBlocks{get;private set;}
        public int FinalBlocks{get;private set;}

        Vector4 Locate(Road road,Motion state,float clock,out Vector4 cover){
            int s=road.Index(Mathf.FloorToInt(state.station));
            cover=default;
            if(state.serviceLane&&lenses[s+road.length].w>0)return lenses[s+road.length];
            // The timing loop is not necessarily the pole position.
            int grid=Mathf.FloorToInt(state.station-road.GridLine)+80;
            if(!state.serviceLane&&rig.field?.Length>1&&clock<32f&&
                (uint)grid<(uint)startLenses.Length&&startLenses[grid].w>0)
                return startLenses[grid];
            cover=lenses[s+2*road.length];
            return lenses[s];
        }

        // Test an eye-to-waist ray against each rival's approximate body. One
        // decision per continuous take, never a mid-pan switch at an overtake.
        bool Blocked(Replay tape,int k,int id,Vector3 eye,Vector3 target){
            Vector3 sight=target-eye;
            float extent=sight.sqrMagnitude;
            if(extent<1)return false;
            float inv=1f/extent;
            for(int n=0;n<tape.cars;n++){
                if(n==id)continue;
                var vehicle=rig.field[n].model;
                var p=tape.samples[k+n].pose;
                Vector3 root=p.center+Vector3.up*(vehicle.height*.433f);
                if((root-target).sqrMagnitude>extent)continue;
                Vector3 f=p.Forward;
                root+=f*vehicle.BumperBias;
                float segment=vehicle.length*.5f-vehicle.width*.433f;
                // Closest approach to the centre segment, in the sight
                // plane. Keep the long axis of a rival aligned with its yaw.
                Vector3 off=root-eye;
                float d=Vector3.Dot(sight,f);
                float t=Vector3.Dot(sight,off);
                float num=t*d-extent*Vector3.Dot(off,f);
                float u=Mathf.Clamp(num/Mathf.Max(.0001f,extent-d*d),-segment,segment);
                float r=(t+u*d)*inv;
                if(r<=.001f||r>=.999f)continue;
                Vector3 delta=sight*r-off-u*f;
                if(Mathf.Abs(delta.y)>vehicle.height*.41f)continue;
                if(delta.x*delta.x+delta.z*delta.z<.218f*vehicle.width*vehicle.width)return true;
            }
            return false;
        }
        static float PanRisk(Vector3 eye,CarPose car,Vector3 point){
            Vector3 v=point-eye;
            float depth=Vector3.Dot(v,car.Forward);
            float cross=Mathf.Sqrt(Mathf.Max(0,v.sqrMagnitude-depth*depth));
            float horizontal=Mathf.Max(2,v.x*v.x+v.z*v.z);
            float yaw=car.speed*Mathf.Abs(v.x*car.Forward.z-v.z*car.Forward.x)/horizontal;
            return Mathf.Max(car.speed*cross/Mathf.Max(2,v.sqrMagnitude),yaw*.67f);
        }
        public void PlanShots(Road road,Replay tape,int id){
            Prepare(road);
            shots.Clear();CoverShots=PrimaryBlocks=FinalBlocks=0;
            TakeStart=Mathf.Max(tape.Start,tape.End-28);
            if(tape.written<2)return;
            int first=Mathf.Max(0,tape.written-Replay.capacity);
            int cursor=first;
            while(cursor<tape.written){
                int k=cursor%Replay.capacity*tape.cars;
                Motion lead=tape.samples[k+id];
                var lens=Locate(road,lead,cursor/(float)Replay.frames,out var alternate);
                bool hasOther=alternate.w>0&&alternate!=lens;
                int start=cursor,a=0,b=0;
                float riskA=0,riskB=0;
                bool service=lead.pit>=0;
                do{
                    if(!service&&cursor%4==0){
                        Vector3 target=lead.pose.center+Vector3.up*(rig.field[id].model.height*.56f);
                        if(Blocked(tape,k,id,lens,target))a++;
                        riskA=Mathf.Max(riskA,PanRisk(lens,lead.pose,target));
                        if(hasOther)riskB=Mathf.Max(riskB,PanRisk(alternate,lead.pose,target));
                        if(hasOther&&Blocked(tape,k,id,alternate,target))b++;
                    }
                    if(++cursor>=tape.written)break;
                    k=cursor%Replay.capacity*tape.cars;lead=tape.samples[k+id];
                }while((lead.pit>=0)==service&&Locate(road,lead,cursor/(float)Replay.frames,out _)==lens);
                bool high=hasOther&&(a>=3&&b+1<a||b<=a+1&&riskA>1.9f&&riskB+.418f<riskA);
                if(high)CoverShots++;
                PrimaryBlocks+=a;FinalBlocks+=high?b:a;
                float at=start/(float)Replay.frames;
                shots.Add(new Shot{start=at,end=Mathf.Min(tape.End,cursor/(float)Replay.frames),
                    lens=high?alternate:lens,high=high,blocked=a,hidden=high?b:a});
                // Avoid an accidental half-second shot at the beginning of an
                // instant replay. Start a little earlier if the camera has
                // only just changed, otherwise wait for the next full shot.
                if(at<=TakeStart&&TakeStart-at<2.05f)TakeStart=at;
                if(at>TakeStart&&at-TakeStart<2.75f&&tape.End-at>8)TakeStart=at;
            }
        }
        static Vector3 FollowPoint(CarPose p,Model model){
            return p.center+p.Orientation*new Vector3(0,model.height*.479f,model.BumperBias);
        }
        // Evaluate the physical bounding box in the actual lens plane. Near
        // a crane the car's *length* can fill most of the vertical field.
        static float Fit(Vector3 eye,CarPose p,Vector3 focus,Model model,float aspect){
            Quaternion inverse=Quaternion.Inverse(Quaternion.LookRotation(focus-eye));
            Quaternion car=inverse*p.Orientation;
            Vector3 middle=inverse*(p.center-eye)+car*new Vector3(0,model.height*.5f,model.BumperBias);
            Vector3 wide=car*Vector3.right*(model.width*.51f);
            Vector3 tall=car*Vector3.up*(model.height*.521f);
            Vector3 deep=car*Vector3.forward*(model.length*.511f);
            float tan=0;
            for(int j=0;j<8;j++){
                Vector3 corner=middle+((j&1)>0?wide:-wide)+((j&2)>0?tall:-tall)+((j&4)>0?deep:-deep);
                float edge=Mathf.Max(Mathf.Abs(corner.x)/aspect,Mathf.Abs(corner.y));
                tan=Mathf.Max(tan,edge/Mathf.Max(1,corner.z));
            }
            return tan;
        }
        static float RoundMax(float a,float b,float knee){
            float k=Mathf.Max(0,knee-Mathf.Abs(a-b));
            return Mathf.Max(a,b)+k*k/(4*knee);
        }
        static float Lead(float distance,float speed)=>Mathf.Min(.442f,distance*.012f)*SMath.Smooth((speed-1)/12);
        static float Coverage(Vector3 eye,CarPose p,Vector3 anchor,Model model,float aspect,float nominal){
            float distance=Mathf.Max(1,Vector3.Distance(anchor,eye));
            float room=Mathf.Clamp(.925f+distance*.0022f,.935f,1.263f);
            float basic=nominal*room/distance;
            float fit=Fit(eye,p,anchor+p.Forward*Lead(distance,p.speed),model,aspect);
            return RoundMax(basic,fit*1.34f,basic*.22f);
        }
        internal void Compose(Road road,Motion state,Model model,float aspect,Replay tape,int id,float at,
            out Vector3 eye,out Vector3 aim,out float fov,ref bool jump){
            bool planned=tape!=null&&shots.Count!=0;
            var shot=planned?shots[ShotIndex(at)]:default;
            var lens=planned?shot.lens:Locate(road,state,at,out _);
            if(lastLens!=lens)jump=true;
            lastLens=lens;eye=lens;
            var p=state.pose;
            Vector3 center=FollowPoint(p,model);
            float distance=Vector3.Distance(center,eye);
            float zoom=Coverage(eye,p,center,model,aspect,lens.w);
            float half=zoom;
            Vector3 target=center;
            Vector3 dir=p.Forward;
            if(planned){
                // Time-symmetric sampling avoids steering lag. Seeking to a
                // time, pausing, reverse playback and normal playback all
                // produce the same pose, subject scale and camera position.
                float limit=Mathf.Min(at-tape.Start,tape.End-at);
                float window=Mathf.Min(.31f,Mathf.Max(0,limit));
                float sum=zoom*4,weights=4;
                for(int j=-3;j<=3;j++){
                    if(j==0)continue;
                    var past=tape.At(at+window*(j/3f),id).pose;
                    var point=FollowPoint(past,model);
                    if((point-center).sqrMagnitude>1100)continue;
                    float w=4-Mathf.Abs(j);
                    sum+=Coverage(eye,past,point,model,aspect,lens.w)*w;weights+=w;
                    if(Mathf.Abs(j)==1){
                        target+=(point-center)*.203f;
                        dir+=(past.Forward-p.Forward)*.224f;
                    }
                }
                half=RoundMax(.891f*zoom,sum/weights,.135f*zoom);
            }
            float lead=Lead(distance,p.speed);
            Vector3 stable=Vector3.ClampMagnitude(target-center,.148f);
            aim=center+stable+dir*lead;
            half=RoundMax(half,Fit(eye,p,aim,model,aspect)*1.204f,.134f*half);
            fov=Mathf.Clamp(2*Mathf.Atan(half)*Mathf.Rad2Deg,1.36f,80f);
        }
        public int ShotIndex(float clock){
            int l=0,r=shots.Count;
            while(l+1<r){
                int m=(l+r)>>1;
                if(shots[m].start>clock)r=m;else l=m;
            }
            return l;
        }
    }
}
