using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        struct RoofLabel
        {
            public string text,number;
            public int rank;
            public Vector3 roof;
            public Rect rect;
            public float depth,priority,weight,width,scale,size,clear,edgeFade;
            public int shown,seen;
        }
        // Reuse the standings capacity. No extra cameras, depth copy or GPU readback.
        readonly RoofLabel[] roofLabels=new RoofLabel[32];
        readonly int[] roofOrder=new int[32];
        int roofCount,roofTick;
        // HUD, photo and replay pages can skip this drawer entirely.
        bool LiveLabels=>page==Page.Run&&hud&&!hidden&&started&&race!=null&&
            !InStudy&&!observe&&!Player.Guided&&!race.Ended&&!race.Classified&&
            race.GreenClock>=1.19f&&ShowDriverNames;
        bool TapeLabels=>page==Page.Playback&&!hidden&&pilot.replayNameplates&&
            !InStudy&&race!=null&&reelTime-race.StartDelay>=1.19f;
        int visibleRoofs=>(LiveLabels||TapeLabels)&&Time.frameCount-roofTick<=1?roofCount:0;
        static float LabelRange(float speed)=>Mathf.Lerp(78,124,Mathf.InverseLerp(9,61,speed));
        static bool InLabelRange(float range,float distance,bool held)=>distance<(held?range:range-5);
        // Distance into the free part of the HUD, in 1920-wide UI units.
        // Fade near a boundary from the clear side only. Occlusion by a
        // car or scenery still removes the tag immediately.
        float RoofClearance(Rect r,bool replay,bool sector){
            float dx=Mathf.Min(r.xMin-(24-edgeX),1896+edgeX-r.xMax);
            float dy=Mathf.Min(r.yMin-(replay?118:190),704-r.yMax);
            float space=Mathf.Min(dx,dy);
            if(replay)return space;
            if(sector)space=Mathf.Min(space,Mathf.Max(r.yMin-242,Mathf.Max(r.xMin-1207,713-r.xMax)));
            space=Mathf.Min(space,Mathf.Max(r.xMin-433,r.yMin-(scoreboard?702:375)));
            float map=pilot.mapView==3?Mathf.Max(1460-r.xMax,r.yMin-236):1450-180*bigMap-r.xMax;
            return Mathf.Min(space,map);
        }
        bool ShowDriverNames{
            get{
#if SIMGT_ONLINE
                if(OnlineRace)return !pilot.hideOnlineNameplates;
#endif
                return pilot.soloNameplates;
            }
        }
        string OpponentTag(int slot){
#if SIMGT_ONLINE
            // Empty network slots must never acquire their stand-in's AI name.
            if(OnlineRace)return OnlineDriverName(slot);
#endif
            return race.field[slot].name;
        }
        // Follow the local road branch back from the car. An elevation crest,
        // solid verge or intervening body can hide a roof within label range.
        bool RoofInSight(int slot,Vector3 eye,Vector3 roof){
            Vector3 line=eye-roof;
            float distance=line.magnitude;
            if(distance<1)return false;
            int n=Mathf.CeilToInt(distance*.26f);
            float station=frame[slot].station;
            for(int i=1;i<n;i++){
                Vector3 p=roof+line*((float)i/n);
                station=race.road.Project(new V2(p.x,p.z),station,out float off,out var section);
                float edge=Mathf.Clamp(off,-section.left,section.right);
                float above=p.y-section.Elevation(edge);
                if(above<.12f||Mathf.Abs(off-edge)>.22f&&above<1.48f)return false;
            }
            for(int i=0;i<cars.Length;i++){
                if(i==slot)continue;
                var car=cars[i];
                if(car==null||car.ghost||!car.hull.gameObject.activeInHierarchy)continue;
                var inverse=car.hull.worldToLocalMatrix;
                var origin=inverse.MultiplyPoint3x4(eye);
                if(origin.sqrMagnitude>(distance+3)*(distance+3))continue;
                var m=car.model;
                var body=new Bounds(new Vector3(0,m.height*.51f,m.BumperBias),
                    new Vector3(m.width*.88f,m.height*.94f,m.length*.82f));
                if(body.Contains(origin))continue;
                var ray=new Ray(origin,inverse.MultiplyVector(-line));
                if(body.IntersectRay(ray,out float hit)&&hit<distance-.12f)return false;
            }
            return true;
        }
        void DriverNameplates(){
            roofCount=0;
            bool replay=TapeLabels;
            if((!replay&&!LiveLabels)||cars==null||cars.Length<=1)return;
            int tick=roofTick=Time.frameCount;
            var cam=rig.camera;var eye=cam.transform.position;
            float h=Screen.height/unit,w=Screen.width/unit;
            float lens=h*.5f/Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f);
            float range=Mathf.Min(cam.farClipPlane,LabelRange(replay?frame[subject].pose.speed:Machine.Speed));
            bool sector=Player.lastSector!=0&&race.time-Player.lastSplitAt<3.5f&&ShowRearFeed;
            int count=0;
            for(int i=0;i<cars.Length&&i<roofLabels.Length;i++){
                if(replay?i==subject:i==0)continue;
                var car=cars[i];
                if(car==null||car.ghost||!car.hull.gameObject.activeInHierarchy)continue;
                var entry=race.field[i];
                if(replay?frame[i].serviceLane:entry.Guided||entry.done||entry.rescueWait>0)continue;
                int rank=replay?frame[i].rank:entry.rank;
                if(rank<1||rank>race.field.Length)continue;
                var name=OpponentTag(i);
                if(string.IsNullOrWhiteSpace(name))continue;
                var m=car.model;
                var roof=car.hull.TransformPoint(new Vector3(0,m.height,m.BumperBias));
                Vector3 at=cam.WorldToViewportPoint(roof);
                if(at.z<1.3f||at.z>=range||at.x<=0||at.x>=1||at.y<=0||at.y>=1)continue;
                ref var item=ref roofLabels[i];
                if(item.rank!=rank){item.rank=rank;item.number=rank.ToString();}
                if(item.text!=name||item.scale!=unit){
                    item.text=name;item.scale=unit;
                    // Keep the original rejection envelope for adjacent
                    // roofs. Spend its spare inset on type before growing
                    // a label into a second car's reserved space.
                    float baseSize=FitLabel(name,21,196,Face.Medium);
                    item.width=Mathf.Clamp(Measure(name,Mathf.RoundToInt(baseSize),Face.Medium)+61,116,260);
                    item.size=FitLabel(name,23,item.width-48,Face.Medium);
                    item.shown=item.seen=-1;
                }
                bool held=item.shown==tick-1&&!director.CutThisFrame;
                float distance=(eye-roof).magnitude;
                if(!InLabelRange(range,distance,held))continue;
                // A raised camera sees the near shoulder of the roof above
                // its centre. Leave a small constant gap above that silhouette.
                Vector3 up=car.hull.InverseTransformDirection(cam.transform.up);
                float rise=(Mathf.Abs(up.x)*m.width*.37f+Mathf.Abs(up.z)*m.length*.23f)*lens/at.z;
                float x=at.x*w-edgeX,y=(1-at.y)*h-edgeY-rise-50;
                var rect=new Rect(x-item.width*.5f,y,item.width,35);
                float clearance=RoofClearance(rect,replay,sector);
                if(clearance<=0)continue;
                item.edgeFade=Smooth01(clearance/14);
                item.rect=rect;item.depth=distance;item.roof=roof;
                // Keep the incumbent on nearly level passes. A genuinely
                // nearer car still takes the slot, even in a dense field.
                item.priority=distance-(held?1.75f:0);
                int j=count++;
                while(j>0&&roofLabels[roofOrder[j-1]].priority>item.priority){roofOrder[j]=roofOrder[j-1];j--;}
                roofOrder[j]=i;
            }
            for(int j=0;j<count&&roofCount<4;j++){
                int id=roofOrder[j];
                ref var item=ref roofLabels[id];var r=item.rect;
                bool held=item.shown==tick-1&&!director.CutThisFrame;
                float gap=held?5:11;
                var safe=new Rect(r.x-gap,r.y-gap-7,r.width+gap*2,r.height+gap*2+7);
                bool clear=true;
                for(int i=0;i<roofCount;i++)
                    if(safe.Overlaps(roofLabels[roofOrder[i]].rect)){clear=false;break;}
                if(!clear||!RoofInSight(id,eye,item.roof))continue;
                // Never keep painting through a blocker. Require a short
                // clear sightline before a previously hidden tag fades in.
                if(item.seen!=tick-1||director.CutThisFrame)item.clear=0;
                item.seen=tick;item.clear+=uiDt;
                if(item.clear<.042f)continue;
                roofOrder[roofCount++]=id;
                if(!held)item.weight=0;
                item.shown=tick;
                item.weight=Mathf.Min(1,item.weight+uiDt*9);
            }
            for(int i=0;i<roofCount;i++){
                ref var item=ref roofLabels[roofOrder[i]];var r=item.rect;
                float a=item.weight*item.edgeFade*Smooth01((range-item.depth)/26);
                Box(r.center.x-2,r.yMax-1,4,9,Shade(.69f*a));
                Box(r.center.x-1,r.yMax,2,7,Snow(a*.78f));
                // Follow the number tile only. A white wall must not erase
                // the tile and there is no dark panel behind the name.
                float x=r.x+4,y=r.y+3;
                Panel(x-2.4f,y+1.0f,36.8f,33.8f,7.4f,Shade(.23f*a));
                Panel(x-1.5f,y+.6f,35,32,6.5f,Shade(.42f*a));
                Rim(x-1.4f,y-1.4f,34.8f,31.8f,6.4f,Shade(.89f*a),1.65f);
                Panel(x,y,32,29,5,Snow(.977f*a));
                Type(item.number,x,y-1,32,30,21,A(carbon,a),Face.Headline,Align.C);
                // Replays draw nameplates outside the driving HUD.
                Type(item.text,r.x+39,r.y,r.width-42,r.height,item.size,Snow(a),Face.Medium,Align.C,overScene:true);
            }
        }
    }
}
