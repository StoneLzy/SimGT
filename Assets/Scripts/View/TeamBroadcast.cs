using UnityEngine;

namespace SimGT
{
    public sealed partial class Director
    {
        Vector4 airSource,airPost;
        int airDriver,airVista;
        uint airKey;

        // Called only from the live team view. Pick a post once per cut,
        // using the surveyed road and visible traffic, never future poses.
        Vector4 BroadcastAngle(Road road,Motion state,int id,float at,out Framing framing,out float phase,out int vista){
            var source=Locate(road,state,at,out var cover);
            uint key=TakeKey(road,state,id,source,out var reach,out phase);
            if(reset||source!=airSource||key!=airKey||id!=airDriver){
                ReadReplayPosts(road);
                replayPosts.TryGetValue(source,out var pair);
                System.Span<ReplayPost> choices=stackalloc ReplayPost[5];
                choices[0]=new ReplayPost(source);
                choices[1]=new ReplayPost(cover==source?default:cover);
                choices[2]=new ReplayPost(reach);
                choices[3]=new ReplayPost(pair.low);
                choices[4]=new ReplayPost(pair.stand);
                Mount run=key==0?default:mounts[interval[road.Index(Mathf.FloorToInt(state.station))]];
                int fuji=road.code=="FJ"?run.first:0;
                float height=rig.field[id].model.height*.51f;
                Vector3 centre=state.pose.center+Vector3.up*height;
                for(int i=0;i<choices.Length;i++){
                    ref var post=ref choices[i];
                    if(post.lens.w<=0)continue;
                    Vector3 location=post.lens;
                    var sight=centre-location;
                    bool blocked=false;
                    for(int j=0;j<rig.field.Length;j++){
                        if(j==id)continue;
                        var other=rig.field[j];
                        var off=other.pose.center+Vector3.up*(other.model.height*.48f)-location;
                        float u=Vector3.Dot(off,sight)/Mathf.Max(1,sight.sqrMagnitude);
                        if(u<=0||u>=1)continue;
                        var delta=off-sight*u;
                        if(Mathf.Abs(delta.y)<other.model.height*.42f&&delta.sqrMagnitude<1.14f){
                            blocked=true;break;
                        }
                    }
                    post.Observe(state.pose,centre,blocked);
                    if(run.span<=0)continue;
                    for(int k=0;k<=12;k++){
                        var node=road.nodes[road.Index(run.first+(run.span-1)*k/12)];
                        var point=node.Point(node.line).XYZ(node.Elevation(node.line)+height);
                        var sample=new CarPose{yaw=node.t.Angle,speed=state.pose.speed};
                        post.Observe(sample,point,false);
                    }
                }
                int selected=ChooseReplayPost(choices,key,fuji,pair.risk);
                airPost=choices[selected].lens;
                airVista=FujiVista(fuji,selected)?fuji:0;
                airKey=key;airSource=source;airDriver=id;
            }
            vista=airVista;
            framing=vista>0?Framing.Panorama:Pattern(key,airPost==reach);
            return airPost;
        }

        static float BroadcastGate(Shot shot,Framing framing,bool fuji,float phase){
            if(shot.vista>0)return ReplayGate(shot,fuji,phase,0,out _);
            float field=fuji?3.86f:3.25f;
            float blend=SMath.Smooth(phase);
            return framing switch{
                Framing.Approach=>Mathf.Lerp(field+1,field-.55f,blend),
                Framing.Departure=>Mathf.Lerp(field-.55f,field+1,blend),
                Framing.Portrait=>field-.46f*Mathf.Sin(Mathf.PI*phase),
                Framing.Panorama=>Mathf.Lerp(field+1.33f,field+.32f,blend),
                _=>field
            };
        }

        // Keep nearby challengers in the shot without switching the post
        // or snapping the optical axis when they swap order.
        void FrameField(int id,CarPose car,Vector3 eye,float aspect,ref Vector3 aim,ref float half){
            var line=(car.center-eye).normalized;
            float range=Vector3.Distance(eye,car.center);
            Vector3 shift=default;
            float sum=1.35f;
            System.Span<float> weights=stackalloc float[rig.field.Length];
            for(int i=0;i<weights.Length;i++){
                if(i==id)continue;
                var delta=rig.field[i].pose.center-car.center;
                float depth=Vector3.Dot(line,delta);
                var offset=delta-line*depth;
                float weight=SMath.Smooth((15-delta.magnitude)/9f)*
                    SMath.Smooth((10-offset.magnitude)/5f)*SMath.Smooth((range+depth-6)/6);
                weights[i]=weight;
                offset.y=Mathf.Clamp(offset.y,-.46f,.46f);
                shift+=offset*weight;sum+=weight;
            }
            aim+=Vector3.ClampMagnitude(shift/sum,1.62f);
            float original=half;
            for(int i=0;i<weights.Length;i++){
                if(i==id||weights[i]<=0)continue;
                var rival=rig.field[i];
                var bounds=rival.MotionBounds;
                float fit=FitBox(eye,rival.pose,aim,bounds.center,bounds.extents,aspect)*1.15f;
                float room=RoundMax(original,Mathf.Min(fit,original*1.72f),.115f*original);
                half=Mathf.Max(half,Mathf.Lerp(original,room,weights[i]));
            }
        }
    }
}
