using UnityEngine;

namespace SimGT
{
    public sealed partial class TrackEffects
    {
        readonly CornerMap.Cue[] references;
        readonly Strip pins;
        internal int VisibleCues{get;private set;}
        internal int VisibleApexes{get;private set;}
        public void Corners(Camera camera,int setting,bool driving,float station){
            VisibleApexes=VisibleCues=0;
            var v=race.player.car;
            if(!driving||setting==2||race.Forming||race.Ended||race.player.wrongWay||
                race.player.cooldown>0||v.GroundSpeed<1.2f||references.Length==0){
                pins.renderer.enabled=false;return;
            }
            var road=race.road;
            var cameraPose=camera.transform;
            Vector3 eye=cameraPose.position,right=cameraPose.right,forward=cameraPose.forward;
            float speed=v.Speed;
            float range=Mathf.Clamp(46+speed*3.3f,83,207);
            float ready=SMath.Smooth((race.GreenClock-.67f)/1.18f)*SMath.Smooth((speed-1.2f)/5);
            float metresPerFrame=2*Mathf.Tan(camera.fieldOfView*(Mathf.Deg2Rad*.5f));
            int index=CornerMap.First(references,road.Wrap(station));
            for(int j=0;j<references.Length&&pins.count<4;j++){
                var cue=references[index];
                if(++index>=references.Length)index=0;
                float gap=road.Wrap(cue.s-station);
                if(gap>range)break;
                bool apex=cue.kind==CornerMap.Kind.Apex;
                if(!apex&&setting==1)continue;
                var root=cue.point.XYZ(cue.height);
                float depth=Vector3.Dot(forward,root-eye);
                if(depth<2)continue;
                float open=SMath.Smooth((gap-3.5f)/10f)*SMath.Smooth((range-gap)/(.30f*range));
                float alpha=ready*open*(apex?1f:.92f);
                if(alpha<.008f)continue;
                float cone=metresPerFrame*depth;
                // Keep a readable gold stroke and a dark rim in perspective,
                // with a little extra size for the single apex in fast turns.
                float width=cone*Mathf.Min(.044f,.024f+.91f/(cone+12f))*(apex?1:.86f);
                var edge=right*(width*.5f);
                var top=root+Vector3.up*(width*1.50f);
                var tint=new Color(apex?1:.65f,0,0,alpha);
                // CornerCue's point is at p.y = -.925. Crop the transparent
                // margin there so scaling the pin never lifts it off its stripe.
                const float foot=(.99f-.925f)/1.74f;
                pins.Add(root-edge,root+edge,top+edge,top-edge,tint,tint,foot,foot+1.5f/1.74f);
                VisibleCues++;if(apex)VisibleApexes++;
            }
            pins.Flush();
        }
    }
}
