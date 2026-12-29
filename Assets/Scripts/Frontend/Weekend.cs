using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        sealed class Miniature
        {
            public Texture2D white,sectors,outline;
            public Vector2[] p;
            public float aspect,metres;
            public V2 origin,axis;
            public Vector2 Where(float station,Rect r){
                float s=SMath.Wrap(station,p.Length);
                int j=(int)s%p.Length;
                var q=Vector2.Lerp(p[j],p[(j+1)%p.Length],s-j);
                return r.position+Vector2.Scale(q,r.size);
            }
        }
        readonly Miniature[] maps=new Miniature[Tracks.Count];
        readonly Texture2D[,] postcards=new Texture2D[Tracks.Count,Weather.Count];
        void CacheMaps(){
            for(int i=0;i<Tracks.Count;i++){
                var r=courses[i];var map=maps[i]=new Miniature();
                var min=new Vector2(9000,9000);var max=-min;
                map.p=new Vector2[r.length];
                // The Eifel survey is east/north. Use north up on both long
                // loops so Döttinger Höhe runs diagonally to the lower left.
                float angle=(i switch{0=>6,1=>8,2=>9,7=>-15,8=>-5,13 or 15=>0,14=>35,_=>-29})*Mathf.Deg2Rad;
                float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
                for(int k=0;k<r.length;k++){
                    var n=r.nodes[k];
                    Vector2 v=new Vector2(n.p.x*c-n.p.z*s,-n.p.z*c-n.p.x*s);
                    map.p[k]=v;min=Vector2.Min(min,v);max=Vector2.Max(max,v);
                }
                float high=-1000,low=1000;
                for(int j=0;j<r.length;j++){
                    high=Mathf.Max(high,r.nodes[j].height);low=Mathf.Min(low,r.nodes[j].height);
                }
                relief[i]=high-low;
                float pad=Mathf.Max(max.x-min.x,max.y-min.y)*.04f;
                min-=Vector2.one*pad;max+=Vector2.one*pad;
                map.aspect=(max.x-min.x)/(max.y-min.y);
                map.metres=max.x-min.x;map.axis=new V2(s,c);
                map.origin=map.axis.Right*((max.x+min.x)*.5f)-map.axis*((max.y+min.y)*.5f);
                for(int j=0;j<r.length;j++){
                    var p=map.p[j]-min;
                    map.p[j]=new Vector2(p.x/(max.x-min.x),p.y/(max.y-min.y));
                }
                foreach(bool big in new[]{false,true}){
                    int w=big?1120:624,h=Mathf.RoundToInt(w/map.aspect);
                    var img=new Texture2D(w,h,TextureFormat.RGBA32,true){filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
                    var px=new Color32[w*h];
                    int radius=big?10:8;
                    for(int j=0;j<r.length;j++){
                        var q=map.p[j];
                        int x=Mathf.RoundToInt(q.x*w),y=Mathf.RoundToInt((1-q.y)*h);
                        var color=big?j<r.sector1?acid:j<r.sector2?ice:frost:Color.white;
                        for(int l=-radius;l<=radius;l++)for(int k=-radius;k<=radius;k++){
                            int d=k*k+l*l;if(d>radius*radius)continue;
                            px[(y+k)*w+x+l]=color;
                        }
                    }
                    img.SetPixels32(px);img.Apply(true,true);
                    if(big)map.sectors=img;else map.white=img;
                }
                int ow=1092,oh=Mathf.RoundToInt(ow/map.aspect);
                var pixels=new Color32[ow*oh];
                float rad=Mathf.Clamp(3.1f*ow/Mathf.Min(814,311*map.aspect),3,8);
                int reach=Mathf.CeilToInt(rad+1);
                foreach(var q in map.p){
                    int x0=Mathf.RoundToInt(q.x*(ow-1)),y0=Mathf.RoundToInt((1-q.y)*(oh-1));
                    for(int y=-reach;y<=reach;y++)for(int x=-reach;x<=reach;x++){
                        int idx=(y0+y)*ow+x0+x;
                        if((uint)idx>=pixels.Length)continue;
                        byte a=(byte)(255*Mathf.Clamp01(rad+.51f-Mathf.Sqrt(x*x+y*y)));
                        if(a>pixels[idx].a)pixels[idx]=new Color32(255,255,255,a);
                    }
                }
                map.outline=new Texture2D(ow,oh,TextureFormat.RGBA32,true){filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
                map.outline.SetPixels32(pixels);map.outline.Apply(true,true);
                for(int j=0;j<Weather.Count;j++){
                    var tex=Resources.Load<Texture2D>("Travel/"+r.code+"-"+(Sky)j);
                    postcards[i,j]=tex?tex:postcards[i,Weather.Texture((Sky)j,DayPart.Noon)];
                }
            }
        }
        void ReleaseMaps(){foreach(var m in maps){VFX.Drop(m.sectors);VFX.Drop(m.white);VFX.Drop(m.outline);}}
        Rect Route(int venue,float x,float y,float w,float h,bool large=true){
            var map=maps[venue];
            float tw=Mathf.Min(w,h*map.aspect),th=tw/map.aspect;
            x+=(w-tw)*.5f;y+=(h-th)*.5f;
            Image(map.white,x,y+3,tw,th,Shade(.96f));
            if(large)Photo(map.sectors,x,y,tw,th,frost);
            else Image(map.white,x,y,tw,th,Snow(.793f));
            var r=new Rect(x,y,tw,th);
            var p=map.Where(0,r);
            if(large){
                Dot(p.x,p.y,16,ink);
                for(int i=0;i<3;i++)for(int j=0;j<3;j++)if((j+i)%2==0)Box(p.x-9+i*6,p.y-9+j*6,6,6,Color.white);
            }else{Dot(p.x,p.y,6,ink);Dot(p.x,p.y,4,acid);}
            return r;
        }
        static readonly string[] Venues={"Tsukuba Circuit","Laguna Seca","Suzuka Circuit","Fuji Speedway","Brands Hatch GP","Monza","Spa-Francorchamps","Red Bull Ring","Imola","Yas Marina Circuit","Tokyo  /  Shiodome","Phillip Island GP","Daytona Tri-Oval","Nordschleife","Nürburgring GP","Nürburgring 24h"};
        static readonly string[] Nations={"JP","US","JP","JP","GB","IT","BE","AT","IT","AE","JP","AU","US","DE","DE","DE"};
        static readonly string[] Modes={"Race","Clock","Repeat","Cups","Wheel"};
        // Serialized ids never change when adding a mode to the selector.
        static readonly Discipline[] EventTabs={Discipline.Sprint,Discipline.TimeTrial,Discipline.Endurance,Discipline.Free,Discipline.Cup};
        static int EventSlot(Discipline mode)=>mode==Discipline.Cup?0:Mathf.Max(0,Array.IndexOf(EventTabs,mode));
        readonly float[] relief=new float[Tracks.Count];
        DayPart recordPeriod;
        float changeStamp,modeStamp,modeLine,slideRate,cycleStamp;
        int lastCourse=-1,lastIcon=-1;
        // Additional lighting editions are loaded on demand. Keep one per
        // venue on a page so a full season can be visible at the same time.
        readonly Texture2D[] periodPhoto=new Texture2D[Tracks.Count];
        readonly int[] periodPhotoID=new int[Tracks.Count];
        Texture2D Programme(int venue,Sky sky,DayPart part){
            if(sky==Sky.Sunset||sky==Sky.Day&&part==DayPart.Dusk)return postcards[venue,1];
            if(part==DayPart.Noon)return postcards[venue,(int)sky];
            int id=1+(int)sky*Weather.Times+(int)part;
            if(periodPhotoID[venue]!=id||!periodPhoto[venue]){
                periodPhotoID[venue]=id;
                periodPhoto[venue]=Resources.Load<Texture2D>("Travel/"+courses[venue].code+"-"+Weather.CardKey(sky,part));
            }
            return periodPhoto[venue]?periodPhoto[venue]:postcards[venue,(int)sky];
        }
        void RestoreGraphics(){
            materialGlass.cartography=null;materialGlass.Backplate(null);
            rig.camera.cullingMask=VFX.AllMask;
            rig.film.processing=true;
        }
        bool ScheduleCamera(){
            var source=page==Page.Confirm?confirmFrom:page;
            if(source==Page.World||source==Page.Region)return AtlasCamera();
            int venue=-1;
            var t=ChartPlan;
            var sky=t.sky;var period=t.TimeOfDay;
            if(source==Page.Grid){venue=gridPlan.course;sky=gridPlan.sky;period=gridPlan.TimeOfDay;}
            else if(source==Page.Races||source==Page.Guides)venue=t.course;
#if SIMGT_ONLINE
            else if(source==Page.Lobby){
                venue=LobbyCourse;sky=LobbySky;period=LobbyHour;
            }
#endif
            else if(source==Page.Career){venue=CareerRace.venue;sky=CareerRace.weather;period=Weather.ClockFor(sky,CareerRace.hour);}
            else if(source==Page.Academy){
                var lesson=DrivingSchool.Lessons[lessonFocus];
                venue=lesson.course;sky=lesson.sky;period=Weather.ClockFor(sky,lesson.period);
            }
            else if(source==Page.Cup){
                var next=ScheduledCup();
                venue=next.course;sky=next.sky;period=next.TimeOfDay;
            }else if(source==Page.Archive){
                venue=recordCourse;sky=(Sky)recordSky;period=recordPeriod;
            }
            if(venue<0)return false;
            if(lastCourse!=venue){lastCourse=venue;changeStamp=interfaceClock;}
            int code=(int)sky+20*(int)period;
            if(lastIcon!=code){cycleStamp=interfaceClock;lastIcon=code;}
            var tex=Programme(venue,sky,period);
            if(!tex)return false;
            materialGlass.enabled=true;
            materialGlass.Backplate(tex);
            rig.camera.cullingMask=0;rig.film.processing=false;
            sound.Quiet(Volume);
            return true;
        }
        void Scrim(float split=1164,bool pane=true){
            Image(fadeRight,-edgeX,-edgeY,split+edgeX,1080+2*edgeY,Shade(.783f));
            Image(fadeDown,-edgeX,0,1920+2*edgeX,527,Shade(.653f));
            Image(fadeUp,-edgeX,274,1920+2*edgeX,807+edgeY,Shade(.895f));
            Image(fadeUp,-edgeX,568,1920+2*edgeX,513+edgeY,A(nightInk,.976f));
            Image(pool,-693,drawn==Page.Cup?-76:-103,2143,691,Shade(drawn==Page.Cup?.819f:.65f));
            float top=drawn==Page.Cup?185:100;
            if(pane)StudioPane(split,top,1886-split,964-top,36,0,.905f);
        }
        void Flag(string code,float x,float y,float size){
            var flag=Motif("Nation"+code);
            if(flag)Photo(flag,x,y,size*1.5f,size,porcelain);
        }
        void DrawRoute(int venue,float x,float y,float w,float h,float age,bool animated=true){
            var map=maps[venue];
            float tw=Mathf.Min(w,h*map.aspect),th=tw/map.aspect;
            x+=(w-tw)*.5f;y+=(h-th)*.5f;
            var rect=new Rect(x,y,tw,th);
            float a=EaseOut(age/.496f);
            float pen=EaseOut((age-.021f)/.963f);
            Image(map.outline,x,y+3,tw,th,A(Color.black,.915f*a));
            Image(map.outline,x,y,tw,th,Snow((.081f+.919f*Smooth01((pen-.933f)/.067f))*a));
            if(pen>.001f&&pen<1){
                int n=194;
                Vector2 start=map.Where(0,rect);
                for(int j=1;j<=n;j++){
                    float t=Mathf.Min(pen,(float)j/n);
                    var next=map.Where(t*map.p.Length,rect);
                    Line(start.x,start.y,next.x,next.y,4.89f,Snow(.976f*a*(1-Smooth01((pen-.94f)/.06f))));start=next;
                    if(t>=pen)break;
                }
            }
            var p=map.Where(0,rect);
            Dot(p.x,p.y,14,Shade(.887f*a));Stamp("Flag",p.x,p.y,23,Snow(a));
            if(!animated)return;
            float step=pen<1?pen:Mathf.Repeat((age-.984f)*.06753f,1);
            var q=map.Where(map.p.Length*step,rect);
            Image(pool,q.x-33,q.y-33,66,66,A(honey,.883f*a));
            Dot(q.x,q.y,7,A(honey,a));Dot(q.x,q.y,3.7f,Snow(a));
        }
        void CourseTitle(int which){
            float a=opacity,age=Mathf.Min(pageAge,interfaceClock-changeStamp);
            float k=EaseOut(age/.391f),x=78+(1-k)*51;
            opacity*=k;
            Flag(Nations[which],x+2,163,21);
            Timing(Area[which],x+53,151,643,43,18.5f,pearl);
            CourseName(Venues[which],x-5,188,991,119,87,porcelain);
            DisplayCN(TrackNames[which],x+3,307,426,48,23,porcelain);
            float ww=Measure(TrackNames[which],23,Face.CN)+x+34;
            Box(ww,324,1.07f,24,Snow(.42f));
            Timing((courses[which].length*.001f).ToString("0.000")+" km",ww+30,311,212,49,22,frost);
            Word("高低差  "+relief[which].ToString("F1")+" m",ww+193,322,18.5f,mistGrey);
            opacity=a;
            Image(pool,0,231,1063,618,Shade(.533f));
            DrawRoute(which,103,387,841,315,age);
        }
        void Forecast(Sky sky,int venue,float start,float x,float y,float width){
            const int count=36;
            var map=courses[venue];
            var origin=map.nodes[0].p;
            float bottom=y+75,dx=width/count;
            Word("未来 3 分钟",x,y,16,mistGrey,133);
            Box(x+width-134,y+5,8,10,ice);Word("降雨",x+width-120,y,16,ice,47);
            Box(x+width-61,y+9,13,2.15f,frost);Word("水膜",x+width-41,y,16,frost,47);
            Box(x,bottom,width,1,Snow(.3f));
            for(int j=0;j<=count;j+=12)Box(x+dx*j,bottom-41,1,41,Snow(.112f));
            float prev=bottom-Weather.Film(sky,start,origin.x,origin.z)*41;
            float age=Mathf.Min(pageAge,interfaceClock-cycleStamp);
            for(int j=0;j<count;j++){
                float t=start+j*5,u=x+dx*j;
                float h=Weather.Rate(sky,t+2.5f,origin.x,origin.z)*23;
                float a=EaseOut((age-.008f*j)/.264f);
                Box(u+1,bottom-h*a,dx-2,h*a,A(ice,.66f));
            }
            for(int j=0;j<count;j++){
                float next=bottom-Weather.Film(sky,start+(j+1)*5,origin.x,origin.z)*41;
                Line(x+dx*j,prev,x+dx*(j+1),next,1.97f,Snow(EaseOut((age-.008f*j)/.254f)));
                prev=next;
            }
        }
        void DisciplineTabs(WeekendPlan p){
            float x=450,step=205;
            if(p.mode==Discipline.Cup)p.mode=Discipline.Sprint;
            if(pageAge<=uiDt)modeLine=EventSlot(p.mode);
            if(inputEntry!=Time.frameCount&&(controls.prev||controls.next)){
                int slot=Roll(EventSlot(p.mode),controls.next?1:-1,EventTabs.Length);
                // Championship selection has its own page. Keep the prior
                // discipline and event settings so Back can restore them.
                MenuFocus(1+slot);
                if(EventTabs[slot]==Discipline.Cup){Change(Page.Cup);return;}
                p.mode=EventTabs[slot];
                modeStamp=interfaceClock;
            }
            Panel(x-7,10,step*EventTabs.Length+11,66,33,A(enamel,.69f));
            Rim(x-7,10,step*EventTabs.Length+11,66,33,Snow(.15f));
            Panel(x+modeLine*step-1,15,step+1,56,28,Snow(.935f));
            for(int slot=0;slot<EventTabs.Length;slot++){
                int i=(int)EventTabs[slot];
                float u=x+step*slot;
                bool tap=Hit(new Rect(u,3,step,84),out bool focus);
                float f=Hover(focus,tap),z=Held((int)p.mode==i);
                float k=1-Smooth01(Mathf.Abs(modeLine-slot));
                Color col=Color.Lerp(Color.Lerp(mistGrey,frost,f),carbon,k);
                if(f>.01f)Panel(u,15,step,56,28,Snow(.12f*f*(1-k)));
                float pad=(step-(i==3?143:i==1||i==4?125:107))*.5f;
                Stamp(Modes[i],u+pad+12,43,29+f*3,i==3?honey:col,i==2?f*interfaceClock*20:0);
                Type(EventNames[i],u+pad+39,16,step-45,52,21,col,z>.67f?Face.DisplayCN:Face.Medium);
                if(tap){
                    if(i==3){Change(Page.Cup);return;}
                    if(p.mode!=(Discipline)i)modeStamp=interfaceClock;
                    p.mode=(Discipline)i;
                }
            }
            modeLine=Mathf.SmoothDamp(modeLine,EventSlot(p.mode),ref slideRate,.121f,21,uiDt);

        }
        void WeatherChooser(float x,float y,float width,ref Sky sky,ref DayPart period){
            if(sky==Sky.Sunset){sky=Sky.Day;period=DayPart.Dusk;}
            int index=(int)period;
            int dt=Cycle(x,y,width,57,"比赛时段",Hours[index]+"     "+HourCode[index]);
            period=(DayPart)Roll(index,dt,Weather.Times);
            int i=Array.IndexOf(Weather.Options,sky);
            int d=Cycle(x,y+57,width,57,"天气",Skies[(int)sky]);
            sky=Weather.Options[Roll(Math.Max(i,0),d,Weather.Options.Length)];
            float k=EaseOut((interfaceClock-cycleStamp)/.296f);
            Stamp(period==DayPart.Cycle?"Repeat":period==DayPart.Night?"Moon":period==DayPart.Morning||period==DayPart.Noon?"Sun":"Sunset",x+width*.357f,y+29,27+6*k,honey,period==DayPart.Noon?interfaceClock*5:0);
            Stamp(WeatherIcon[(int)sky],x+width*.357f,y+86,27+6*k,sky==Sky.Day?honey:ice,sky==Sky.Dynamic?interfaceClock*41:0);
        }
        void WeatherPanel(WeekendPlan p,int compound,float x,float w){
            int which=p.course;
            Panel(x-5,586,w+29,112,21,A(aluminium,.054f));
            if(Weather.WetWeekend(p.sky))Forecast(p.sky,p.course,0,x+7,604,w+3);
            else{
                bool cloudy=p.sky==Sky.Cloudy;
                for(int i=0;i<4;i++){
                    float px=x+15+i*154;
                    float k=EaseOut((Mathf.Min(pageAge,interfaceClock-cycleStamp)-.032f*i)/.332f);
                    Letter(i==0?"START":"+"+i+" min",px,598,99,31,15,A(cloud,k));
                    var conditions=Weather.At(p.sky,i*60,courses[which].Temperate,p.period);
                    string icon=NowCast(conditions);
                    Stamp(icon,px+16,654,30*k,A(icon=="Sun"?honey:ice,k),icon=="Sun"?interfaceClock*7:0);
                    Type(cloudy?"多云":icon=="Moon"?"晴朗":icon=="Sunset"?(conditions.localHour>12?"黄昏":"晨光"):"晴天",px+41,636,77,36,18,Snow(k));
                    if(i<3)Box(px+119,604,1,60,Snow(.156f));
                }
            }
            if(Weather.WetWeekend(p.sky)){
                string effect=p.sky switch{
                    Sky.Dynamic=>"晴雨交替，留意雷达上的雨带",
                    Sky.Storm=>"能见度低，直道有水滑风险",
                    Sky.Clearing=>"雨停后路面逐渐变干",
                    Sky.Showers=>"起步后雨势增强，随后减弱",_=>"持续降雨，注意弯内积水"};
                Word(effect,x+8,712,18.4f,ice);
            }else Word("预计全程干燥",x+8,712,18.5f,mistGrey);
            Word("起步用胎    "+(Tyres[pilot.automaticWet?Weather.GridTyre(p.sky,compound):compound]),x+244,712,18.5f,pearl,350,Align.R);
        }
        void DriveScreen(){
            if(GridAction){sound.Cue(ClubCue.Confirm);StartDrive();return;}
            var p=drivePlan;
            Scrim();
            Chrome("免费试驾","DEALER    /    TEST DRIVE");
            if(page!=Page.Races)return;
            CourseTitle(p.course);
            AtlasAccess(p);if(page!=Page.Races)return;
            float x=1211,w=596;
            int id=catalogueCar.car;
            ModelPhoto(id,x+3,152,231,porcelain);
            Letter(Current.make+"   /   "+Current.year,x+257,133,303,44,18,pearl);
            Title(Current.name,x+256,176,329,55,FitLabel(Current.name,28,329,Face.Headline),frost);
            PPBadge(CardRating(true,id),x+257,240,true);
            if(InSalon)Type(offer.title,x+394,230,201,47,18,honey);
            else Letter(Colours[catalogueCar.paint],x+394,230,201,47,18,cloud);
            Box(x,308,w,1,Snow(.199f));
            WeatherChooser(x-5,325,w+25,ref p.sky,ref p.period);
            GuideOptions(x-5,443,w+25,58);
            Toggle(x-5,501,w+25,58,"仪表制动提示",ref pilot.braking);
            WeatherPanel(p,catalogueCar.tyre,x,w);
            Word("不限圈数，暂停后选择「结束试驾」返回展厅。",x+7,776,19,mistGrey);
            if(Button(x+4,851,w,73,"开始试驾",true,shortcut:LaunchKey))StartDrive();
            KeyHint(282,1013,controls.withPad?"LB RB":"Q  E","切换赛道",77);
            LaunchFoot("开始试驾");
        }
        void EventScreen(){
            if(drivePlan!=null){DriveScreen();return;}
            var p=pilot.plan;
            int which=p.course;
            Scrim();
            Chrome("赛事中心",null);
            CreditLine(1542,24);
            if(page!=Page.Races)return;
            DisciplineTabs(p);
            if(page!=Page.Races)return;
            if(GridAction){sound.Cue(ClubCue.Confirm);OpenGrid(true);return;}
            var solo=p.OpenLaps;
            bool free=p.mode==Discipline.Free;
            var endurance=p.mode==Discipline.Endurance;
            CourseTitle(which);
            AtlasAccess(p);
            if(page!=Page.Races)return;
            float x=1212,w=588;
            // Change car without losing the circuit, mode or weather setup.
            if(Hit(new Rect(x,110,w+35,111),out bool choose)){
                OpenEntryGarage();return;
            }
            float z=Hover(choose);
            if(z>.01f)Panel(x-5,116,w+36,101,24,Snow(.064f*z));
            GaragePortrait(pilot.Parked,x+5,126-z*2.8f,181,Snow(.864f+.136f*z));
            Letter(Current.make+"    /    "+Current.year,x+211,125,244,32,16,cloud);
            PPBadge(CardRating(false,pilot.Parked),x+85,181-z*2.8f,true,.99f);
            Title(Current.name,x+211,157,335,47,FitLabel(Current.name,25,333,Face.Headline),frost);
            Angle(x+w+15+z*6,162,20,1,choose?frost:cloud,2.23f);
            Box(x+7,220,w+4,1,Snow(.18f));
            var rec=pilot.Record(pilot.car,p.course,p.sky,p.TimeOfDay);
            Type("干净圈最佳",x+8,229,118,59,18.6f,mistGrey);
            Timing(Clock(rec.best),x+114,229,166,59,21,porcelain,Align.R);
            Box(x+300,245,1,25,Snow(.21f));
            Type("非标准圈最佳",x+318,229,129,59,18,mistGrey);
            Timing(Clock(rec.markedBest),x+435,229,157,59,21,pearl,Align.R);
            WeatherChooser(x-6,294,w+30,ref p.sky,ref p.period);
            var keep=opacity;var m=GUI.matrix;
            float u=EaseOut((interfaceClock-modeStamp)/.279f);
            opacity*=u;
            Push(0,14*(1-u));
            float y=408;
            if(free){
                if(Cycle(x-6,y,w+30,54,"起步位置",p.freeFly?"末弯带速":"起点前静止")!=0)p.freeFly=!p.freeFly;
                y+=54;
                Toggle(x-6,y,w+30,54,"燃料、电量与轮胎消耗",ref p.freeConsumption);y+=54;
                Toggle(x-6,y,w+30,54,"仪表制动提示",ref pilot.braking);
            }else if(solo){
                CycleGuide(x-6,y,w+30);y+=54;
                GuideOptions(x-6,y,w+30,54);y+=54;
                Toggle(x-6,y,w+30,54,"仪表制动提示",ref pilot.braking);
            }else{
                if(endurance)p.laps=Mathf.Max(4,p.laps);
                Range(x-6,y,w+30,54,"比赛圈数",ref p.laps,endurance?4:1,12," 圈");y+=54;
                Range(x-6,y,w+30,54,"参赛车辆",ref p.grid,2,8," 辆");y+=54;
                Select(x-6,y,w+30,54,"对手强度",ref p.level,Level);
            }
            opacity=keep;GUI.matrix=m;
            WeatherPanel(p,Tune.tyre,x,w);
            if(free){
                Word("单人自由驾驶，所有赛道可用，不限时间与圈数。",x+8,758,19,pearl);
                Word("越过起点后逐圈计时，随时可在暂停菜单结束。",x+8,801,17.8f,mistGrey);
            }else if(solo)Word("从末弯前带速起步，首次冲线后开始计时。",x+8,785,19,mistGrey);
            else{
                StartSelector(p,x-6,745,w+30,51);
                string note=endurance?"至少进站一次，未进站加罚 60 秒。最后一圈关闭入口。":
                    p.startMode!=0?"单列滚动，绿灯后接管车辆。距离为相邻车身中心间距。":
                    courses[which].GridLine>0?"首圈计入比赛，不计入个人最佳圈速。":"静止发车，按完赛时间与罚时结算名次。";
                Word(note,x+8,805,17.8f,mistGrey);
            }
            if(!solo&&Button(x+6,855,208,70,"观摩比赛",false,true,21))StartWeekend(true);
            if(free&&Button(x+6,855,208,70,"圈速档案",false,true,21)){OpenArchive();return;}
            if(!free&&solo&&Button(x+6,855,208,70,"幽灵挑战",false,true,21)){OpenGuides();return;}
            if(page==Page.Races)SchoolLink(848,1006,false);
            if(page!=Page.Races)return;
            if(Button(x+229,855,w-219,70,free?"自由驾驶设定":"发车设定",true))OpenGrid();
            KeyHint(282,1013,controls.withPad?"LB RB":"Q  E","切换赛事",77);
            LaunchFoot("直接发车");
        }

        void ChampionBadge(float x,float y,float size,float phase){
            float k=BackEase(phase/.585f);
            float lift=EaseOut(phase/.489f);
            Stamp("Laurel",x,y,size*(.59f+.41f*k),Snow(lift),(lift-1)*27,artwork:true);
            Stamp("Season",x,y+13*(1-lift),size*(.57f+.16f*k),Snow(lift));
            float sparkle=Mathf.Pow(Mathf.Max(0,Mathf.Cos(phase*1.71f-1.24f)),15);
            Stamp("Spark",x-size*.235f,y-size*.403f,size*.32f,Snow(sparkle*lift),phase*41);
        }
        void RecordScreen(){
            var s=(Sky)recordSky;
            var rec=pilot.Record(recordCar,recordCourse,s,recordPeriod);
            Scrim(1086);Chrome("圈速档案","RECORDS");
            if(page!=Page.Archive)return;
            Flag(Nations[recordCourse],78,159,19);
            Letter(Venues[recordCourse].ToUpperInvariant(),132,143,760,52,19.5f,honey);
            Word("干净圈最佳",79,233,23,pearl);
            CourseName(Clock(rec.best),68,267,896,116,98,frost);
            Word(rec.best>0?rec.date+"      "+Tyres[rec.tyre]:"尚未在此条件下完成干净圈",80,395,19,cloud);
            Box(80,436,711,1,Snow(.25f));
            Type("非标准圈最佳",80,446,202,50,19.3f,mistGrey);
            Timing(Clock(rec.markedBest),284,446,206,50,26,pearl);
            if(rec.markedBest>0)Type(rec.markedDate+"    "+Tyres[rec.markedTyre],472,446,323,50,18,cloud,Face.Medium,Align.R);
            DrawRoute(recordCourse,72,514,739,269,Mathf.Min(pageAge,interfaceClock-changeStamp));
            GalleryDatum(80,849,"有效圈",pilot.cleanLaps.ToString(),"",Reveal(.16f));
            GalleryDatum(340,849,"分站胜利",pilot.wins.ToString(),"",Reveal(.23f));
            GalleryDatum(598,849,"杯赛冠军",pilot.titles.ToString(),"",Reveal(.31f));
            float x=1146,w=676;
            int j=Cycle(x,160,w,59,"车辆",Model.All[recordCar].name);
            recordCar=Roll(recordCar,j,Model.All.Length);
            Select(x,219,w,59,"赛道",ref recordCourse,TrackNames);
            WeatherChooser(x,278,w,ref s,ref recordPeriod);recordSky=(int)s;
            Type("干净圈分段最佳",x+18,451,w,42,24,frost,Face.Medium);
            for(int i=0;i<3;i++){
                float y=518+i*61;
                float a=opacity;opacity*=Reveal(.057f+.063f*i);
                Box(x+17,y+22,18,2.6f,i==0?honey:i==1?ice:frost);
                Letter("SECTOR   0"+(i+1),x+58,y,242,47,17,pearl);
                Letter(Clock(i==0?rec.split1:i==1?rec.split2:rec.split3),x+338,y,320,47,25,frost,Align.R);
                opacity=a;
            }
            Box(x+14,718,w-32,1,Snow(.208f));
            Word("理论最佳",x+18,760,21,honey);
            Title(Clock(rec.split1>0&&rec.split2>0&&rec.split3>0?rec.split1+rec.split2+rec.split3:0),x+283,737,376,69,31,honey,Align.R);
            if(Button(x+15,855,w-32,70,"用所选车辆挑战此圈速",true)){
                if(pilot.car!=recordCar)ChangeCar(recordCar);
                pilot.plan.mode=Discipline.TimeTrial;pilot.plan.course=recordCourse;
                pilot.plan.sky=(Sky)recordSky;pilot.plan.period=recordPeriod;
                OpenGrid();
            }
            Foot();
        }
    }
}
