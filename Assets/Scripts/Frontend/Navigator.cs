using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] MapViews={"全图","放大全图","跟车地图","关闭"};
        float mapKeyStamp=-5,mapBearing,bigMap;
        Material navigator;
        RenderTexture chart;
        Mesh roadRibbon;
        Road chartSource;
        void ReleaseNavigator(){
            VFX.Drop(navigator);VFX.Drop(roadRibbon);
            VFX.Release(ref chart);chartSource=null;
        }
        void ChartTrack(Road road){
            chartSource=road;
            if(!navigator)navigator=VFX.Paint("Navigation");
            if(roadRibbon)VFX.Drop(roadRibbon);
            int pit=road.exit-road.entry;
            int count=road.length+pit+2;
            var pos=new Vector3[count*2];
            var dir=new Vector2[count*2];
            var uv=new Vector2[count*2];
            var indices=new int[(count-2)*6];
            int n=0,t=0;
            void Pair(V2 p,V2 normal,float width,float station,bool branch,bool start){
                for(int i=0;i<2;i++){
                    int side=i==0?-1:1;
                    pos[n]=new Vector3(p.x,p.z,station);
                    dir[n]=new Vector2(normal.x,normal.z)*side;
                    uv[n]=new Vector2(width*side,branch?1:0);
                    n++;
                }
                if(start)return;
                indices[t++]=n-4;indices[t++]=n-3;indices[t++]=n-2;
                indices[t++]=n-2;indices[t++]=n-3;indices[t++]=n-1;
            }
            // Pit lane is drawn behind the racing surface where they merge.
            for(int s=road.entry;s<=road.exit;s++){
                var q=road.At(s);
                var right=(road.At(s+1).Pit-road.At(s-1).Pit).Unit.Right;
                Pair(q.Pit,right,3.58f,s,true,s==road.entry);
            }
            for(int s=0;s<=road.length;s++){
                var q=road.nodes[s%road.length];
                Pair(q.p,q.t.Right,q.width,s,false,s==0);
            }
            roadRibbon=new Mesh{name="Circuit and pit lane",vertices=pos,uv=dir,uv2=uv,triangles=indices};
            roadRibbon.UploadMeshData(true);
            mapBearing=Machine.Forward.Angle;
        }
        void MapHUD(){
            int mode=pilot.mapView;
            float age=interfaceClock-mapKeyStamp;
            bool follow=mode==2;
            var v=Machine;var road=race.road;
            if(age<1.64f){
                float k=Smooth01((1.64f-age)*3.62f);
                Type((controls.withPad?"L3  +  方向键右":"N")+"     "+MapViews[mode],1578,652,275,43,18,Snow(k),Face.Medium,Align.C);
            }
            if(mode==3)return;
            if(chartSource!=road||!roadRibbon)ChartTrack(road);
            bigMap=Mathf.Lerp(bigMap,mode==1?1:0,1-Mathf.Exp(-uiDt*21));
            if(bigMap<.002f)bigMap=0;if(bigMap>.998f)bigMap=1;
            var map=maps[Venue];
            // The screen-space ribbon is independent of circuit length.
            // A 5.8 km course therefore retains the same stroke as Tsukuba.
            float w=390+180*bigMap,h=284+177*bigMap;
            float px=Mathf.Min(w,h*map.aspect)/map.metres;
            const float right=1867;
            float top=242+(Player.penalty>0||race.TimeTrial?33:0);
            if(follow){w=394;h=389;px=Mathf.Lerp(2.82f,1.41f,Mathf.InverseLerp(30,77,v.Speed));}
            else{
                w=Mathf.Clamp(Mathf.Min(w,h*map.aspect)+23,324,w);
                // Compact the two wide Eifel outlines. Keep the GP loop readable
                // on the combined map and preserve the full-size zoom endpoint.
                if(road.code=="NN" || road.code=="NE"){
                    float scale=Mathf.Lerp(road.code=="NN"?.84f:.90f,1f,bigMap);
                    w*=scale;h*=scale;px*=scale;
                }
            }
            float x=right-w,y=top-36*bigMap;
            if(mirrorSpace.xMax>x){
                float clear=ClearMirror(x,y,w,h,776-h);
                // Leave space for the best-lap rows when the mirror sits
                // immediately below the main clock.
                if(mirrorSpace.yMin<230)clear=Mathf.Max(clear,Mathf.Min(776-h,mirrorSpace.yMax+130));
                y=clear;
            }
            float cx=x+w*.5f,cy=y+h*.5f;
            var origin=map.origin;var axis=map.axis;
            float z=1+.147f*bigMap;
            // At this scale the wide stroke closes the small switchbacks.
            // Scale only the ink on the two Eifel overviews, never the icons.
            bool longLoop=!follow&&(road.code=="NN"||road.code=="NE");
            float inkWidth=longLoop?Mathf.Lerp(Mathf.Clamp(.43f/unit,.59f,.85f),1f,bigMap):1f;
            if(follow){
                float target=road.At(v.s+Mathf.Max(1.2f,v.Speed*.12f)).t.Angle;
                if(Player.wrongWay)target+=Mathf.PI;
                float diff=SMath.WrapAngle(target-mapBearing);
                mapBearing+=diff*(1-Mathf.Exp(-uiDt*17.1f));
                origin=v.Mid;axis=V2.Heading(mapBearing);
            }else mapBearing=v.Forward.Angle;
            int resolution=Mathf.Clamp(Mathf.CeilToInt(568*unit/16)*16,464,1024);
            if(chart&&chart.width!=resolution)VFX.Release(ref chart);
            if(!chart)chart=VFX.Target(resolution,(int)(resolution*.854f),0,"Race navigation",false);
            navigator.SetVector("_Pose",new Vector4(origin.x,origin.z,axis.x,axis.z));
            navigator.SetVector("_Page",new Vector4(w,h,px,follow?1:0));
            navigator.SetVector("_Focus",new Vector4(road.Wrap(v.s),road.length,follow?113:Mathf.Min(460,road.length*.127f),z*inkWidth));
            var prev=RenderTexture.active;
            RenderTexture.active=chart;
            GL.Clear(false,true,Color.clear);
            navigator.SetPass(inkWidth<1?1:0);
            UnityEngine.Graphics.DrawMeshNow(roadRibbon,Matrix4x4.identity);
            RenderTexture.active=prev;
            // Back the route itself instead of filling the map rectangle.
            // Keep at least a physical pixel of ink on low-resolution views.
            float stroke=Mathf.Max(1.4f*inkWidth,1.1f/unit);
            Color backing=Shade(.57f);
            Image(chart,x-stroke,y,w,h,backing);Image(chart,x+stroke,y,w,h,backing);
            Image(chart,x,y-stroke,w,h,backing);Image(chart,x,y+stroke,w,h,backing);
            Image(chart,x,y,w,h,Color.white);
            Vector2 Pixel(V2 p){
                var d=p-origin;
                return new Vector2(cx+px*d.Dot(axis.Right),cy+(follow?.148f*h:0)-px*d.Dot(axis));
            }
            float Mask(Vector2 point){
                if(!follow)return 1;
                float d=Mathf.Max(Mathf.Abs(point.x-cx)/w,Mathf.Abs(point.y-cy)/h);
                return Smooth01((.48f-d)*8.32f);
            }
            var finish=Pixel(road.nodes[0].p);
            float f=Mask(finish);
            Dot(finish.x,finish.y,12*z,Shade(.94f*f));
            Stamp("Flag",finish.x,finish.y,20*z,Snow(f));
            if(race.NeedsPit||Player.service==Service.Booked||follow){
                var p=Pixel(road.At(road.entry).Pit);
                float a=Mask(p);
                Panel(p.x-13,p.y-13,26,26,5,A(ice,a));
                Type("P",p.x-13,p.y-14,26,26,18,A(ink,a),Face.Headline,Align.C);
            }
            if(pilot.rivals)for(int i=race.field.Length-1;i>0;i--){
                var e=race.field[i];
                var q=Pixel(e.car.Mid);
                float a=Mask(q);
                if(a<=0)continue;
                float size=follow?9.24f:8.56f*z;
                Dot(q.x,q.y,size+2.21f,Shade(.963f*a));
                Dot(q.x,q.y,size,A(e.Guided?ice:frost,a));
                if(follow)Type(e.rank.ToString(),q.x-12,q.y-13,24,26,14,Shade(a),Face.Headline,Align.C);
            }
            var own=Pixel(v.Mid);
            var pointer=Pixel(v.Mid+v.Forward*10)-own;
            float phi=Mathf.Atan2(pointer.y,pointer.x)*Mathf.Rad2Deg-90;
            Image(pool,own.x-39,own.y-39,78,78,A(gold,.504f));
            Dot(own.x,own.y,15.4f*z,nightInk);
            Dot(own.x,own.y,13.2f*z,gold);
            Stamp("Caret",own.x,own.y,29*z,nightInk,phi);
            if(follow){
                float length=px*20;
                float u=x+w-51-length,b=y+h-42;
                Box(u-1,b-1,length+2,4,Shade(.84f));
                Box(u,b,length,2,pearl);Box(u,b-3,1.7f,6,pearl);Box(u+length,b-3,1.7f,6,pearl);
                Type("20 m",u-15,b-28,length+30,27,15,pearl,Face.Inter,Align.C);
            }
        }
    }
}
