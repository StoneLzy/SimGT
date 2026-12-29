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
            internal bool telephoto;
            internal Framing framing;
            internal int partner,flank,vista;
            internal Vector3 fixedAim;
            internal Vector2 aperture;
            internal float enter,exit;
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
            if(BroadcastSeed!=0)ReadReplayPosts(road);
            System.Span<int> rivals=stackalloc int[tape.cars];
            System.Span<ReplayPost> posts=stackalloc ReplayPost[5];
            while(cursor<tape.written){
                int k=cursor%Replay.capacity*tape.cars;
                Motion lead=tape.samples[k+id];
                var lens=Locate(road,lead,cursor/(float)Replay.frames,out var alternate);
                uint key=TakeKey(road,lead,id,lens,out var reach,out float enter);
                int fujiStart=key!=0&&road.code=="FJ"?mounts[interval[road.Index(Mathf.FloorToInt(lead.station))]].first:0;
                bool raceShot=BroadcastSeed!=0&&!lead.serviceLane&&lead.pit<0;
                rivals.Clear();
                int start=cursor;
                bool service=lead.pit>=0;
                posts[0]=new ReplayPost(lens);
                posts[1]=new ReplayPost(alternate==lens?default:alternate);
                posts[2]=new ReplayPost(reach);
                int risk=0;
                if(raceShot){
                    replayPosts.TryGetValue(lens,out var pair);
                    risk=pair.risk;
                    posts[3]=new ReplayPost(pair.low);
                    posts[4]=new ReplayPost(pair.stand);
                }
                do{
                    if(!service&&cursor%4==0){
                        Vector3 target=lead.pose.center+Vector3.up*(rig.field[id].model.height*.56f);
                        for(int j=0;j<(raceShot?posts.Length:2);j++){
                            ref var post=ref posts[j];
                            if(post.lens.w>0)post.Observe(lead.pose,target,Blocked(tape,k,id,post.lens,target));
                        }
                        if(raceShot)ComparePositions(tape,k,id,lead.pose.center,rivals);
                    }
                    if(++cursor>=tape.written)break;
                    k=cursor%Replay.capacity*tape.cars;lead=tape.samples[k+id];
                }while((lead.pit>=0)==service&&Locate(road,lead,cursor/(float)Replay.frames,out _)==lens);
                int a=posts[0].hidden,b=posts[1].hidden;
                // Keep the original production intact for matched recordings.
                int chosen=raceShot?ChooseReplayPost(posts,key,fujiStart,risk):
                    posts[1].lens.w>0&&(a>=3&&b+1<a||b<=a+1&&posts[0].pan>1.9f&&posts[1].pan+.418f<posts[0].pan)?1:0;
                bool remote=chosen==2||chosen>=3&&posts[chosen].near>44;
                int best=posts[chosen].hidden;
                int vista=FujiVista(fujiStart,chosen)?fujiStart:0;
                Framing frame=vista>0?Framing.Panorama:Pattern(key,remote);
                int partner=-1,flank=-1;
                if(raceShot){
                    // Keep the same opponents through the whole take. A
                    // sustained overlap outweighs a brief crossing at speed.
                    int score=Mathf.Clamp((cursor-start)/15,5,13);
                    for(int n=0;n<rivals.Length;n++){
                        if(rivals[n]<=score)continue;
                        if(partner<0||rivals[n]>rivals[partner]){flank=partner;partner=n;}
                        else if(flank<0||rivals[n]>rivals[flank])flank=n;
                    }
                    if(partner>=0)frame=Framing.Pair;
                }
                float at=start/(float)Replay.frames;
                float exit=1;
                if(key!=0){
                    // A partial take at either end of the rolling buffer gets
                    // just its share of a zoom, not a seven-second move in .3 s.
                    var last=tape.samples[(cursor-1)%Replay.capacity*tape.cars+id];
                    TakeKey(road,last,id,lens,out _,out exit);
                }
                var take=new Shot{start=at,end=Mathf.Min(tape.End,cursor/(float)Replay.frames),
                    lens=posts[chosen].lens,high=chosen==1,blocked=a,hidden=best,
                    enter=enter,exit=exit,telephoto=remote,vista=vista,framing=frame,partner=partner,flank=flank};
                if(key!=0&&vista==0&&partner<0&&take.end-at>2.85f){
                    StagePass(ref take,tape,id,start,cursor,key);
                    // The regular post often has the approach and exit on
                    // opposite sides. A surveyed long lens can hold both
                    // without swinging, provided it has equal or better sight.
                    if(take.framing!=Framing.Tripod&&take.framing!=Framing.Pass){
                        for(int j=2;j<posts.Length;j++){
                            ref var post=ref posts[j];
                            if(j==chosen||post.lens.w<=0||post.hidden>best||post.pan>1.6f||
                               post.rise>0||post.peak>13||post.near<38)continue;
                            var still=take;
                            still.lens=post.lens;still.high=false;still.hidden=post.hidden;still.telephoto=true;
                            StagePass(ref still,tape,id,start,cursor,key);
                            if(still.framing==Framing.Tripod){take=still;break;}
                        }
                    }
                    if(shots.Count>0&&take.framing==shots[shots.Count-1].framing)
                        take.framing=take.framing==Framing.Portrait?Framing.Panorama:Framing.Portrait;
                }
                if(take.high)CoverShots++;
                PrimaryBlocks+=a;FinalBlocks+=take.hidden;
                shots.Add(take);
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
            return FitBox(eye,p,focus,new Vector3(0,model.height*.5f,model.BumperBias),
                new Vector3(model.width*.51f,model.height*.521f,model.length*.511f),aspect);
        }
        static float FitBox(Vector3 eye,CarPose p,Vector3 focus,Vector3 center,Vector3 size,float aspect){
            Quaternion inverse=Quaternion.Inverse(Quaternion.LookRotation(focus-eye));
            Quaternion car=inverse*p.Orientation;
            Vector3 middle=inverse*(p.center-eye)+car*center;
            Vector3 wide=car*Vector3.right*size.x;
            Vector3 tall=car*Vector3.up*size.y;
            Vector3 deep=car*Vector3.forward*size.z;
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
            out Vector3 eye,out Vector3 aim,out float fov,ref bool jump,bool broadcast=false){
            bool planned=tape!=null&&shots.Count!=0;
            bool onAir=broadcast&&tape==null&&BroadcastSeed!=0&&!state.serviceLane&&state.pit<0;
            var shot=planned?shots[ShotIndex(at)]:default;
            Framing framing=shot.framing;
            float phase=planned?Mathf.Lerp(shot.enter,shot.exit,Mathf.InverseLerp(shot.start,shot.end,at)):0;
            var lens=planned?shot.lens:onAir?BroadcastAngle(road,state,id,at,out framing,out phase,out shot.vista):
                LiveAngle(road,state,id,at,out framing,out phase);
            if(lastLens!=lens)jump=true;
            lastLens=lens;eye=lens;
            var p=state.pose;
            if(planned&&framing==Framing.Tripod){
                // Both axes were fitted to the complete take in StagePass.
                aim=shot.fixedAim;
                float gate=Mathf.Max(shot.aperture.x/aspect,shot.aperture.y);
                fov=Mathf.Clamp(2*Mathf.Atan(gate)*Mathf.Rad2Deg,1.72f/Mathf.Clamp(aspect,1.21f,2.4f),80);
                return;
            }
            Vector3 center=FollowPoint(p,model);
            float distance=Vector3.Distance(center,eye);
            bool replayPost=planned&&BroadcastSeed!=0&&!state.serviceLane&&state.pit<0;
            bool wide=framing is Framing.Pair or Framing.Panorama or Framing.Standard;
            float detail=0;
            float nominal=onAir?BroadcastGate(shot,framing,road.code=="FJ",phase):
                replayPost?ReplayGate(shot,road.code=="FJ",phase,at,out detail):
                Glass(framing,phase,lens.w,distance);
            float zoom=Coverage(eye,p,center,model,aspect,nominal);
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
                    sum+=Coverage(eye,past,point,model,aspect,nominal)*w;weights+=w;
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
            if(planned&&framing==Framing.Pair)
                FrameBattle(tape,shot,id,at,p,eye,aspect,ref aim,ref half);
            if(onAir)FrameField(id,p,eye,aspect,ref aim,ref half);
            if(planned&&framing==Framing.Pass){
                // Hold the physical lens through the pass. Ease into a
                // longer lens only on a distant approach or departure.
                float fixedHalf=shot.aperture.y;
                half=-RoundMax(-fixedHalf,-7.35f/Mathf.Max(1,distance),.14f*fixedHalf);
            }
            if(replayPost||onAir){
                // Leave space above the roof for the far side of the circuit.
                // Never tilt up on the approach to a crest.
                float lift=shot.vista>0?Mathf.Min(1.22f,half*distance*.21f):
                    wide?Mathf.Min(.62f,half*distance*.14f):Mathf.Min(.34f,half*distance*.09f);
                if(shot.vista==779){
                    // Give the car room to descend into the first bend.
                    // Keep the summit above the stands in the opening pan.
                    float leadIn=SMath.Smooth((.43f-phase)/.32f);
                    lift+=1.94f*leadIn;
                    aim+=p.Forward*(1.92f*leadIn);
                }
                aim.y=Mathf.Min(eye.y-.01f,aim.y+lift);
            }
            // The real upper extent includes the installed rear wing, hardtop
            // and antennas. Keep a border around those, including in a pan
            // on the far side of a banking. Do not change seed 0's old view.
            float guard=Fit(eye,p,aim,model,aspect)*1.204f;
            if(BroadcastSeed!=0&&rig.field!=null&&(uint)id<rig.field.Length&&rig.field[id]!=null){
                var body=rig.field[id].MotionBounds;
                float complete=FitBox(eye,p,aim,body.center,body.extents,aspect);
                guard=RoundMax(guard,complete*1.1f,.046f*half);
                if((replayPost||onAir)&&framing!=Framing.Pass){
                    // Measure about the car itself. Measuring about the pan
                    // centre would make a duel shrink as the rival pulls out.
                    float extent=FitBox(eye,p,p.center+p.Orientation*body.center,body.center,body.extents,aspect);
                    float limit=Mathf.Lerp(road.code=="FJ"?.397f:.424f,.565f,detail);
                    guard=RoundMax(guard,extent/limit,.1f*half);
                }
            }
            half=RoundMax(half,guard,.134f*half);
            // 36 mm horizontal gate. Limit a tight lens to about 1200 mm
            // on wide and narrow displays, without cropping the car.
            float minimum=framing==Framing.Standard?1.36f:1.72f/Mathf.Clamp(aspect,1.21f,2.4f);
            fov=Mathf.Clamp(2*Mathf.Atan(half)*Mathf.Rad2Deg,minimum,80f);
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
