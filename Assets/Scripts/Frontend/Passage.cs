using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Texture2D portPhoto,travelPhoto;
        Material passage;
        float indicated,loadingTime;
        int preparedCars;
        void ShowPassage(bool back){
            loading=back?"SIM GT":TrackNames[Venue];
            preparedCars=0;loadAmount=.034f;indicated=.012f;
            Change(Page.Busy);
            // The world is rebuilt behind an opaque still. Do not shade a
            // half-built venue or render incomplete cars into the mirrors.
            rig.camera.cullingMask=0;
            rig.film.processing=false;
            if(!passage)passage=VFX.Paint("Passage");
            if(back&&!portPhoto)portPhoto=Resources.Load<Texture2D>("Travel/Afternoon");
            travelPhoto=back?portPhoto:Programme(Venue,plan.sky,plan.TimeOfDay);
            loadingTime=Time.realtimeSinceStartup;
        }
        void EndPassage(){
            rig.camera.cullingMask=VFX.AllMask;
            rig.film.processing=true;
            travelPhoto=null;
            director.Cut();
        }
        void RouteDial(int id,float amount,float a){
            var map=maps[id];
            float width=Mathf.Min(398,307*map.aspect),height=width/map.aspect;
            Rect frame=new Rect(1485-width*.5f,494-height*.5f,width,height);
            Image(map.outline,frame.x,frame.y,frame.width,frame.height,Snow(.265f*a));
            Vector2 now=map.Where(0,frame);
            const int segments=143;
            // Station is continuous on the one-metre timing spline, so the
            // pulse also travels smoothly through a tight hairpin.
            float end=amount*map.p.Length;
            for(int j=1;j<=segments;j++){
                float s=Mathf.Min(end,map.p.Length*(float)j/segments);
                var next=map.Where(s,frame);
                Line(now.x,now.y,next.x,next.y,3.7f,Snow(a));
                now=next;
                if(s>=end)break;
            }
            var road=courses[id];
            for(int k=0;k<3;k++){
                int metre=k==0?0:k==1?road.sector1:road.sector2;
                var at=map.Where(metre,frame);
                Dot(at.x,at.y,8,A(carbon,a));
                Dot(at.x,at.y,4.31f,metre<=end?A(honey,a):Snow(.71f*a));
            }
            Image(pool,now.x-42,now.y-42,84,84,A(honey,.94f*a));
            Dot(now.x,now.y,5.2f,Snow(a));
            Timing((road.length*.001f).ToString("0.000")+" km",1273,681,424,43,23,A(porcelain,a),Align.C);
        }
        void LoadScreen(){
            bool back=loading=="SIM GT";
            float time=Mathf.Max(0,Time.realtimeSinceStartup-loadingTime);
            float a=EaseOut(time/.394f);
            indicated=Mathf.MoveTowards(indicated,loadAmount,Mathf.Max(.013f,uiDt*3.76f));
            if(loadAmount>=1)indicated=1;
            if(travelPhoto&&passage){
                passage.SetVector("_Canvas",new Vector4(1920+2*edgeX,1080+2*edgeY,(float)travelPhoto.width/travelPhoto.height,unit));
                passage.SetVector("_Elapsed",new Vector4(time,a,indicated,back?1:0));
                GUI.color=Color.white;
                UnityEngine.Graphics.DrawTexture(new Rect(0,0,Screen.width,Screen.height),travelPhoto,passage);
            }else Dark(1);
            Brand(89,57,1.21f);
            string eventTitle=back?factoryRun?"MOTOR GALLERY":"KOYO BAY":factoryRun?"TEST DRIVE":EventEnglish[(int)plan.mode];
            Letter(eventTitle,1267,54,554,52,21,pearl,Align.R);
            float left=94-22*(1-a);
            var keep=opacity;opacity*=.61f+.39f*a;
            if(!back){
                Flag(Nations[Venue],left+3,385,23);
                Timing(Area[Venue],left+58,373,777,48,19,porcelain);
            }else Timing("SIM GT     /     v"+ReleaseVersion,left+3,373,681,48,19,porcelain);
            string label=back?factoryRun?"Motor Gallery":"Koyo Bay":Venues[Venue];
            float size=FitLabel(label,108,1032,Face.Headline);
            Title(label,left-4,412,1057,147,size,frost);
            string name=back?factoryRun?"返回汽车展厅":"返回首页":loading;
            DisplayCN(name,left,556,560,58,32,porcelain);
            if(!back){
                float x=left+Measure(name,32,Face.Medium)+35;
                Box(x,570,1,29,Snow(.38f));
                Word(factoryRun?"免费试驾":EventNames[(int)plan.mode],x+30,569,23,honey);
                int part=(int)plan.TimeOfDay;
                Stamp(WeatherIcon[(int)plan.sky],left+17,712,39,porcelain);
                string weather=Skies[(int)plan.sky]+"     /     "+Hours[part]+"    "+HourCode[part];
                Type(weather,left+53,685,693,54,22,pearl);
                RouteDial(Venue,indicated,a);
            }else{
                int id=factoryRun?catalogueCar.car:pilot.car;
                if(a>.002f){
                    if(factoryRun)ModelPhoto(id,1276+45*(1-a),418,418,Snow(a));
                    else GaragePortrait(pilot.Parked,1276+45*(1-a),418,418,Snow(a));
                }
                Letter(Model.All[id].make,1290,623,391,47,21,Snow(.9f*a),Align.C);
            }
            opacity=keep;
            string status=back?loadAmount<.4f?"保存进度":loadAmount<.75f?"整理赛事数据":(factoryRun?"准备展厅":"准备首页"):
                loadAmount<.177f?"读取赛道":loadAmount<.388f?"布置赛道":loadAmount<.86f?"车辆准备":"准备发车";
            Word(status,left+2,928,21,porcelain);
            if(!back&&preparedCars>0&&preparedCars<plan.Count)
                Timing(preparedCars.ToString("00")+"   /   "+plan.Count.ToString("00"),left+132,918,189,48,18,mistGrey);
            string percent=Mathf.FloorToInt(100*indicated).ToString("00");
            Timing(percent,1613,886,176,74,46,porcelain,Align.R);
            Timing("%",1798,909,56,54,22,honey);
            Box(96,974,1726,2,Snow(.224f));
            Box(96,973.5f,1726*indicated,3,honey);
            Image(pool,96+1726*indicated-72,940,144,70,A(honey,.92f));
        }
    }
}
