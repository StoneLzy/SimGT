using UnityEngine;
using System;
using System.Collections.Generic;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] Stations={"Race","Garage","Dealer","Works","Cups","Photo","Livery","Archive","School","Salon"
#if SIMGT_ONLINE
            ,"Online"
#endif
            ,"Team"
        };
        static readonly string[] Places={"赛事中心","车库","汽车展厅","改装工坊","锦标赛","摄影棚","涂装中心","圈速档案","驾照学院","改装车商店"
#if SIMGT_ONLINE
            ,"联机大厅"
#endif
            ,"指挥生涯"};
        static readonly string[] Quarters={"WORLD CIRCUITS","GARAGE","MOTOR GALLERY","WORKS","CHAMPIONSHIPS","PHOTO STUDIO","LIVERY STUDIO","RECORDS","DRIVING ACADEMY","TUNER COLLECTION"
#if SIMGT_ONLINE
            ,"ONLINE LOBBY"
#endif
            ,"B-SPEC CAREER"};
        static readonly Vector2[] MapFlags={
            new Vector2(-116,-86),new Vector2(0,-81),new Vector2(2,-93),new Vector2(6,-85),
            new Vector2(0,-87),new Vector2(-57,59),new Vector2(-12,-90),new Vector2(-12,-86),
#if SIMGT_ONLINE
            new Vector2(122,-122),new Vector2(12,59),new Vector2(62,-86),
#else
            new Vector2(62,-86),new Vector2(12,59),
#endif
            new Vector2(16,56)};
        static int CareerPlace=>Stations.Length-1;
        static readonly Color azure=VFX.Hex(0x217bfd),lagoon=VFX.Hex(0x66c6ff),gold=VFX.Hex(0xffcd65),
            signal=VFX.Hex(0xf54637),midnight=VFX.Hex(0x071425),pearl=VFX.Hex(0xeaf2fc);
        readonly Dictionary<string,Texture2D> insignia=new Dictionary<string,Texture2D>(64);
        readonly float[] lift=new float[Stations.Length];
        readonly Vector2[] mapPositions=new Vector2[Stations.Length];
        int place,previousPlace;
        float visit,routeTime,titleTime,harbourTime;
        bool travelling,returning;
        Harbour harbour;
        Texture2D Motif(string key){
            if(!insignia.TryGetValue(key,out var t))
                insignia[key]=t=Resources.Load<Texture2D>("Insignia/"+key);
            return t;
        }
        void Stamp(string key,float x,float y,float size,Color colour,float angle=0,float aspect=1,bool artwork=false){
            if(colour.a<.003f||size<.01f)return;
            var tex=Motif(key);
            if(!tex)return;
            var m=GUI.matrix;
            if(Mathf.Abs(angle)>.001f)GUIUtility.RotateAroundPivot(angle,new Vector2(x0+x*unit,y0+y*unit));
            if(artwork)Photo(tex,x-size*aspect*.5f,y-size*.5f,size*aspect,size,colour);
            else Image(tex,x-size*aspect*.5f,y-size*.5f,size*aspect,size,colour);
            if(Mathf.Abs(angle)>.001f)GUI.matrix=m;
        }
        void Pill(float x,float y,float w,float h,Color c){
            if(h<=0||w<=0)return;
            float r=Mathf.Min(h,w)*.5f;
            GUI.color=Color.white;
            GUI.DrawTexture(Pixels(new Rect(x,y,w,h)),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,A(c,opacity).linear,0,unit*r);
        }
        static float Smooth01(float s)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(s));
        static float EaseOut(float s)=>1-Mathf.Pow(1-Mathf.Clamp01(s),3);
        static float BackEase(float s){
            s=Mathf.Clamp01(s)-1;
            return 1+s*s*(2.22f*s+1.22f);
        }
        void ReturnToMap(Page from){
            if(from==Page.Home)return;
            TravelReset();
            returning=from!=Page.Busy&&from!=Page.Setup;
            routeTime=returning?.51f:0;
            titleTime=0;
        }
        void TravelReset(){travelling=false;visit=0;routeTime=0;}
        // Called once when handing over from the opening film, including
        // a skipped film. Subsequent returns retain the last map location.
        void BeginHarbourReveal(){
            harbourTime=titleTime=pageAge=0;
            previousPlace=place;
            Array.Clear(lift,0,lift.Length);
            ResetUI(place);inputEntry=Time.frameCount;
        }
        void CancelTrip(){travelling=false;returning=true;routeTime=Mathf.Min(routeTime,.51f);controls.ResetNav();}
        void ChooseStation(int index){
            if(index==place||travelling)return;
            previousPlace=place;place=index;titleTime=0;
            if(!keyboard)sound.Cue(ClubCue.Move);
        }
        void Visit(int index){
            ClearClubCodes();
            ChooseStation(index);
            travelling=true;returning=false;
            routeTime=Mathf.Max(0,routeTime);
            controls.ResetNav();
        }
        void Arrive(){
            TravelReset();
            if(place==CareerPlace){OpenCareer();return;}
            switch(place){
                case 0:WorldOverview(true);break;
#if SIMGT_ONLINE
                case 10:OpenLobby();break;
#endif
                case 1:Change(Page.Garage,1);break;
                case 2:OpenDealer();break;
                case 3:case 6:ChangePart(place==3?0:7);Change(Page.Parts,1);break;
                case 4:Change(Page.Cup);break;
                case 5:ViewCar();break;
                case 7:OpenArchive();break;
                case 8:OpenAcademy();break;
                case 9:OpenSalonFromMap();break;
            }
        }
        bool MapCamera(float dt){
            bool visible=page==Page.Home||page==Page.Confirm&&confirmFrom==Page.Home;
            if(visible){
                if(harbour==null)harbour=new Harbour(transform);
                if(travelling){
                    routeTime+=dt;
                    if(routeTime>=.595f){Arrive();visible=false;}
                }else if(returning){
                    routeTime=Mathf.Max(0,routeTime-dt);
                    if(routeTime<=0)returning=false;
                }
            }
            if(rig.camera.enabled==visible)rig.camera.enabled=!visible;
            harbour?.Active(visible);
            if(!visible)return false;
            float step=Mathf.Min(.062f,dt);
            harbourTime+=step;titleTime+=step;
            for(int j=0;j<lift.Length;j++)
                lift[j]=Mathf.MoveTowards(lift[j],place==j?1:0,step*(place==j?4.65f:6.15f));
            visit=Smooth01(routeTime/.602f);
            bool still=inspecting&&uiMeter==null&&suite!="mapmotion"&&suite!="itinerary";
            if(still){lift[place]=1;titleTime=.97f;}
            harbour.Frame(Stations[place],step,still,visit,1-Smooth01(titleTime/.49f));
            sound.Quiet(Volume);
            return true;
        }
        static readonly Color stationInk=VFX.Hex(0x0a1938),stationRed=VFX.Hex(0xed3324);
        Texture2D stationSheet;
        // Each pictogram is split at its mechanical pivot. All layers share
        // a single trilinear sheet with gutters around the 48-unit artwork.
        void LocationGlyph(int tile,float x,float y,float size,Color tint,float angle=0,float width=1,float pivotX=0,float pivotY=0){
            if(size<1||tint.a<.002f||opacity<.001f)return;
            if(!stationSheet)stationSheet=Motif("Locations");
            if(!stationSheet)return;
            float scale=size/48f,w=56*scale*width,h=56*scale;
            var save=GUI.matrix;
            if(Mathf.Abs(angle)>.01f)GUIUtility.RotateAroundPivot(angle,new Vector2(x0+(x+pivotX*scale)*unit,y0+(y+pivotY*scale)*unit));
            GUI.color=A(tint,opacity).linear;
            var box=Pixels(new Rect(x-.5f*w,y-.5f*h,w,h));
            GUI.DrawTextureWithTexCoords(box,stationSheet,new Rect((tile%8)*.125f,1-(1+tile/8)/6f,.125f,1/6f));
            GUI.matrix=save;
        }
        void Pictogram(int j,float x,float y,float size,float focus,float beat,float strength){
            var ink=Color.Lerp(frost,stationInk,Smooth01((focus-.25f)/.46f));
            ink.a=strength;
            var accent=Color.Lerp(ink,stationRed,focus);
            accent.a=strength;
            float swing=Mathf.Sin(beat*Mathf.PI);
            float settle=Mathf.Sin(beat*2*Mathf.PI)*swing;
            if(j==CareerPlace){
                // Pit headset, with a live bar on either side of the earpiece.
                float s=size/48;
                y-=swing*size*.03f;
                for(int i=0;i<14;i++){
                    float t=i*Mathf.PI/14,b=(i+1)*Mathf.PI/14;
                    Line(x+17*s*Mathf.Cos(t),y-17*s*Mathf.Sin(t),x+17*s*Mathf.Cos(b),y-17*s*Mathf.Sin(b),3.7f*s,ink);
                }
                for(int i=-1;i<=1;i+=2)Pill(x+(16*i-4)*s,y-4*s,8*s,16*s,ink);
                Line(x+16*s,y+10*s,x+12*s,y+16*s,3*s,ink);
                Pill(x,y+14*s,13*s,3*s,ink);Pill(x-5*s,y+12*s,10*s,7*s,accent);
                for(int i=-1;i<=1;i+=2)Pill(x+5*i*s-s,y-(2+swing*2)*s,2*s,(6+swing*4)*s,accent);
                Pill(x-s,y-6*s,2*s,14*s,accent);
                return;
            }
            if(j!=2&&j!=3&&j!=8&&j!=9&&j!=10)LocationGlyph(j,x,y,size,ink);
            switch(j){
                case 0:{
                    float breadth=1-.16f*settle;
                    LocationGlyph(10,x-12*size/48f*(1-breadth),y,size,ink,5*settle,breadth,-12,-6);
                    break;
                }
                case 1:
                    LocationGlyph(11,x,y-swing*size*.057f,size,ink);
                    LocationGlyph(21,x,y,size,accent);break;
                case 2:
                    LocationGlyph(12,x-size*.19f*settle,y,size,ink);
                    LocationGlyph(22,x,y,size,accent);break;
                case 3:
                    LocationGlyph(13,x,y,size,ink,-133*(1-EaseOut(beat)),1f,-1);
                    LocationGlyph(23,x,y,size,accent);break;
                case 4:
                    LocationGlyph(14,x,y-swing*size*.045f,size,ink,8*settle,1,0,5);
                    LocationGlyph(24,x,y-swing*size*.045f,size,accent,8*settle,1,0,5);break;
                case 5:LocationGlyph(25,x,y,size,accent,312*(1-Smooth01(beat)),1,0,1);break;
                case 6:LocationGlyph(26,x+swing*size*.081f,y,size,A(accent,1-swing*.44f));break;
                case 7:LocationGlyph(27,x,y,size,accent,245*(EaseOut(beat)-1),1,0,2);break;
                case 8:
                    LocationGlyph(18,x,y,size,ink,50*settle);
                    LocationGlyph(28,x,y,size,accent,50*settle);break;
                case 10:
                    // Three busts, with the central driver raised on focus.
                    for(int i=-1;i<=1;i++){
                        float r=size*(i==0?.101f:.078f),px=x+i*size*.236f;
                        float py=y-size*(i==0?.171f+.036f*swing:.068f);
                        Color c=i==0?accent:ink;
                        Pill(px-r,py-r,2*r,2*r,c);
                        Pill(px-r*1.42f,py+1.42f*r,r*2.84f,r*1.86f,c);
                    }
                    break;
                case 9:
                    LocationGlyph(19,x,y+size*.042f*settle,size,ink);
                    LocationGlyph(29,x,y+size*.042f*settle,size,A(accent,1-.71f*swing));break;
            }
        }
        void Destination(int j,float alpha){
            float appear=EaseOut((harbourTime-.026f*j)/.53f);
            float amount=alpha*appear;
            if(amount<.002f)return;
            Vector2 point=mapPositions[j];
            float t=lift[j],a=Smooth01(t),arc=BackEase(t);
            float beat=j==place?Mathf.Clamp01(titleTime/.71f):1;
            float size=(71+18*arc)*(.90f+.1f*appear);
            float x=point.x,y=point.y-7*arc+(1-appear)*17;
            var title=Places[j];
            float top=y+size*.5f+7+3*a;
            float width=Mathf.Max(142,title.Length*23+36);
            Image(pool,x-95,y-64,190,179,Shade(.82f*amount));
            Image(pool,x-width*.73f,top-40,width*1.46f,114,A(midnight,.90f*amount));
            var paper=Color.Lerp(A(stationInk,.92f),frost,a);
            Dot(x,y+3.57f,size*.501f,A(midnight,.24f*amount));
            Dot(x,y,size*.5f,A(paper,amount));
            LocationGlyph(40,x,y,size*1.023f,Snow(.29f*(1-a)*amount));
            if(a>.003f){
                float w=(size+11)*1.044f;
                LocationGlyph(40,x,y,w,Snow(.94f*a*amount));
                LocationGlyph(41,x,y,w,A(stationRed,a*amount),-31-112*(1-EaseOut(beat)));
            }
            Pictogram(j,x,y,size*.627f,a,beat,amount);
            DropType(title,x-width*.5f,top,width,34,21.7f+.76f*a,Snow(amount),Face.Medium,Align.C);
        }
        void AccountBar(float alpha,bool nameHot){
            float top=-edgeY+10-18*(1-Reveal(.02f,.381f));
            float keep=opacity;opacity*=alpha*Reveal(0,.42f);
            Image(fadeDown,-edgeX,-edgeY,1920+edgeX*2,222,A(midnight,.881f));
            Brand(63,top+14,.911f);
            Box(235,top+18,1.23f,34,Snow(.29f));
            GaragePortrait(pilot.Parked,252,top+4,139,frost);
            Letter(Current.make,415,top+1,299,25,15.7f,pearl);
            Title(Current.name,414,top+22,302,38,FitLabel(Current.name,23,297,Face.Headline),frost);
            Box(731,top+19,1.1f,31,Snow(.27f));
            PPBadge(spec.PP.ToString("F2"),748,top+16,false,1.265f);
            Letter(spec.hp.ToString("F0")+" PS",905,top+14,115,42,18.4f,pearl);
            Letter(Current.drive.ToString(),1016,top+14,69,42,18.4f,pearl);
            float emphasis=Hover(nameHot,false);
            if(emphasis>.002f)Panel(1091,top+9,145,52,26,Snow(.177f*emphasis));
            LocationGlyph(30,1119,top+35,36,porcelain,emphasis*6);
            DriverLabel("车手资料",1145,top+10,85,50,18.2f,porcelain);
            LocationGlyph(4,1270,top+35,30,porcelain);
            LocationGlyph(14,1270,top+35,30,porcelain);
            Letter(pilot.wins.ToString("D2"),1294,top+12,80,46,22,frost);
            Box(1376,top+19,1.1f,31,Snow(.29f));
            Letter("Cr.",1403,top+12,59,47,19,pearl);
            Title(pilot.credits.ToString("N0"),1453,top+11,223,48,26,frost,Align.R);
            Box(1714,top+19,1.1f,31,Snow(.29f));
            opacity=keep;
        }
        string StudyProgress(){
            return "标准 "+BookPasses(0)+" / "+AcademyBookSize+"     ·     大师 "+BookPasses(1)+" / "+AcademyBookSize+
                "     ·     "+DrivingSchool.Code(Book.lesson)+"   "+DrivingSchool.Lessons[Book.lesson].title;
        }
        string MapDetail(int current){
            if(current==CareerPlace)return "车手 Lv. "+pilot.team.Level(0)+"     /     已完赛 "+pilot.career.Completed+" 站     /     目标 "+pilot.career.Points+" / 45";
            var w=pilot.plan;
            return current switch{
                0=>TrackNames[w.course]+"     /     "+EventNames[(int)w.mode],
                1=>"收藏 "+pilot.CollectionCount+" 辆     /     "+Current.code+"     "+Slots[pilot.Slot],
                2=>Model.All.Length+" 款车型     /     查看新车与试驾",
                3=>Current.code+"     /     动力、悬挂与车身套件",
                4=>pilot.tour.Active?"第 "+(pilot.tour.round+1)+" 站     /     "+TrackNames[pilot.tour.Plan().course]:"选择锦标赛与参赛车辆",
                5=>Current.code+"     /     全景赏车",
                6=>"车漆、拉花与轮圈配色",
                8=>StudyProgress(),
                10=>"好友同场     /     冲刺赛、自由练习、锦标赛",
                9=>Edition.Groups.Length+" 个系列     /     改装整车与专属套件",
                _=>"有效圈 "+pilot.cleanLaps+"     /     总里程 "+pilot.kilometres.ToString("N1")+" km"
            };
        }
        void PlaceLabel(int j,float opacity,float slide) {
            if(opacity<.002f)return;
            float x=77+slide,y=877+edgeY;
            Letter(Quarters[j],x+1,y-2,674,28,17.25f,A(pearl,opacity));
            Type(Places[j],x-2,y+26,518,71,49,Snow(opacity),Face.Medium);
            Word(MapDetail(j),x,y+112,20.5f,A(pearl,opacity));
        }
        void HomeScreen(){
            int go=-1;
            float show=1-Smooth01(routeTime/.34f);
            float nav=1-Smooth01((routeTime-.09f)/.359f);
            for(int i=0;i<Stations.Length;i++){
                var q=harbour.Point(Stations[i])+MapFlags[i];
                q.x=Mathf.Clamp(q.x,106-edgeX,1814+edgeX);
                q.y=Mathf.Clamp(q.y,203-edgeY,826+edgeY);
                mapPositions[i]=q;
                if(Hit(new Rect(q.x-74,q.y-61,148,145),out bool hot)&&!travelling)go=i;
            }
            bool settings=Hit(new Rect(1729,-edgeY,81,78),out bool tune);
            bool exit=Hit(new Rect(1810,-edgeY,74,78),out bool leave);
            bool profile=Hit(new Rect(1091,19-edgeY,145,52),out bool nameHot);
            if(!travelling&&(!returning||routeTime<.29f||go>=0||settings||exit||profile)){
                if(profile){OpenProfile();return;}
                if(go>=0)Visit(go);
                else if(settings)OpenSettings();
                else if(exit)Back();
                else if(selected>=0&&selected<Stations.Length)ChooseStation(selected);
            }
            Image(fadeUp,-edgeX,733+edgeY,1920+edgeX*2,348,Shade(.848f*show));
            Image(fadeUp,-edgeX,876+edgeY,1920+edgeX*2,205,A(midnight,.68f*show));
            AccountBar(nav,nameHot);
            for(int j=0;j<2;j++){
                float center=1767+j*78;
                bool over=j==0?tune:leave;
                if(over)Dot(center,43-edgeY,24,A(j==0?frost:signal,nav*.209f));
                LocationGlyph(j==0?31:32,center,43-edgeY,over?37:33,Snow(nav*Reveal(0,.42f)),j==0&&over?12:0);
            }
            for(int i=0;i<Stations.Length;i++)if(i!=place)Destination(i,show);
            Destination(place,1-Smooth01((routeTime-.075f)/.274f));
            float qx=EaseOut((titleTime-(previousPlace!=place?.086f:0))/.319f);
            if(previousPlace!=place)PlaceLabel(previousPlace,(1-Smooth01(titleTime/.086f))*show,-Mathf.Clamp01(titleTime/.086f)*18);
            PlaceLabel(place,qx*show,48*(1-qx));
            if(show>.01f){
                opacity=show;
                if(!travelling)MusicStrip(1190,875+edgeY,635);
                if(controls.withPad)KeyHint(961,998+edgeY,"MENU","设置",78);
                KeyHint(1174,998+edgeY,controls.withPad?"D-PAD":"W A S D","移动",89);
                KeyHint(1405,998+edgeY,controls.withPad?"A":"ENTER","进入",83);
                KeyHint(1633,998+edgeY,controls.withPad?"B":"ESC","退出",65);
                opacity=1;
            }
            if(routeTime>0)Dark(Smooth01((routeTime-.403f)/.178f)*.957f);
        }
    }
}
