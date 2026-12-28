using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        struct RoofLabel
        {
            public string text;
            public Vector3 roof;
            public Rect rect;
            public float depth,priority,weight,width,scale,size,clear;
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
        int visibleRoofs=>LiveLabels&&Time.frameCount-roofTick<=1?roofCount:0;
        static float LabelRange(float speed)=>Mathf.Lerp(78,124,Mathf.InverseLerp(9,61,speed));
        static bool InLabelRange(float range,float distance,bool held)=>distance<(held?range:range-5);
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
            if(!LiveLabels||cars==null||cars.Length<=1)return;
            int tick=roofTick=Time.frameCount;
            var cam=rig.camera;var eye=cam.transform.position;
            float h=Screen.height/unit,w=Screen.width/unit;
            float lens=h*.5f/Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f);
            float range=Mathf.Min(cam.farClipPlane,LabelRange(Machine.Speed));
            bool sector=Player.lastSector!=0&&race.time-Player.lastSplitAt<3.5f&&
                        rig.seeBehind&&pilot.mirror&&rig.RearView&&!controls.reverse&&!Lens.InCar();
            int count=0;
            for(int i=1;i<cars.Length&&i<roofLabels.Length;i++){
                var car=cars[i];
                if(car==null||car.ghost||!car.hull.gameObject.activeInHierarchy||
                   race.field[i].Guided||race.field[i].done||race.field[i].rescueWait>0)continue;
                var name=OpponentTag(i);
                if(string.IsNullOrWhiteSpace(name))continue;
                var m=car.model;
                var roof=car.hull.TransformPoint(new Vector3(0,m.height,m.BumperBias));
                Vector3 at=cam.WorldToViewportPoint(roof);
                if(at.z<1.3f||at.z>=range||at.x<=0||at.x>=1||at.y<=0||at.y>=1)continue;
                ref var item=ref roofLabels[i];
                if(item.text!=name||item.scale!=unit){
                    item.text=name;item.scale=unit;
                    item.size=FitLabel(name,21,196,Face.Medium);
                    item.width=Mathf.Clamp(Measure(name,Mathf.RoundToInt(item.size),Face.Medium)+28,94,228);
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
                if(rect.xMin<24-edgeX||rect.xMax>1896+edgeX||y<190||rect.yMax>704||
                   sector&&y<242&&rect.xMin<1207&&rect.xMax>713||
                   rect.xMin<433&&(y<(scoreboard?702:375))||
                   rect.xMax>(pilot.mapView==3?1460:1450-180*bigMap)&&(pilot.mapView!=3||y<236))continue;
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
                float a=item.weight*Smooth01((range-item.depth)/26);
                Panel(r.x,r.y,r.width,r.height,9,Shade(.74f*a));
                Box(r.center.x-1,r.yMax,2,7,Snow(a*.78f));
                Type(item.text,r.x,r.y,r.width,r.height,item.size,Snow(a),Face.Medium,Align.C);
            }
        }
    }
}
