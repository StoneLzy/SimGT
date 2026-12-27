using UnityEngine;
using System;
using System.Collections.Generic;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] Stations={"Race","Garage","Dealer","Works","Cups","Photo","Livery","Archive"};
        static readonly string[] Places={"赛事中心","车库","汽车展厅","改装工坊","锦标赛","摄影棚","涂装中心","圈速档案"};
        static readonly string[] Quarters={"WORLD CIRCUITS","GARAGE","MOTOR GALLERY","WORKS","CHAMPIONSHIPS","PHOTO STUDIO","LIVERY STUDIO","RECORDS"};
        static readonly Vector2[] MapFlags={
            new Vector2(18,-86),new Vector2(0,-81),new Vector2(2,-93),new Vector2(6,-85),
            new Vector2(0,-87),new Vector2(-57,59),new Vector2(-12,-90),new Vector2(-12,-86)};
        static readonly Color azure=VFX.Hex(0x217bfd),lagoon=VFX.Hex(0x66c6ff),gold=VFX.Hex(0xffcd65),
            signal=VFX.Hex(0xf54637),midnight=VFX.Hex(0x071425),pearl=VFX.Hex(0xeaf2fc);
        readonly Dictionary<string,Texture2D> insignia=new Dictionary<string,Texture2D>(64);
        readonly float[] lift=new float[8];
        readonly Vector2[] mapPositions=new Vector2[8];
        int place,previousPlace;
        float visit,routeTime,titleTime,harbourTime;
        bool travelling,returning;
        Harbour harbour;
        Texture2D Motif(string key){
            if(!insignia.TryGetValue(key,out var t))
                insignia[key]=t=Resources.Load<Texture2D>("Insignia/"+key);
            return t;
        }
        void Stamp(string key,float x,float y,float size,Color colour,float angle=0,float aspect=1){
            if(colour.a<.003f||size<.01f)return;
            var tex=Motif(key);
            if(!tex)return;
            var m=GUI.matrix;
            if(Mathf.Abs(angle)>.001f)GUIUtility.RotateAroundPivot(angle,new Vector2(x0+x*unit,y0+y*unit));
            Image(tex,x-size*aspect*.5f,y-size*.5f,size*aspect,size,colour);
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
        void CancelTrip(){travelling=false;returning=true;routeTime=Mathf.Min(routeTime,.51f);controls.ResetNav();}
        void ChooseStation(int index){
            if(index==place||travelling)return;
            previousPlace=place;place=index;titleTime=0;
            if(!keyboard)sound.Cue(461);
        }
        void Visit(int index){
            ChooseStation(index);
            travelling=true;returning=false;
            routeTime=Mathf.Max(0,routeTime);
            controls.ResetNav();
        }
        void Arrive(){
            TravelReset();
            switch(place){
                case 0:WorldOverview(true);break;
                case 1:Change(Page.Garage,1);break;
                case 2:OpenDealer();break;
                case 3:case 6:ChangePart(place==3?0:7);Change(Page.Parts,1);break;
                case 4:Change(Page.Cup);break;
                case 5:ViewCar();break;
                case 7:OpenArchive();break;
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
            bool still=inspecting&&suite!="mapmotion"&&suite!="itinerary";
            if(still){lift[place]=1;titleTime=.97f;}
            harbour.Frame(Stations[place],step,still,visit,1-Smooth01(titleTime/.49f));
            sound.Quiet(Volume);
            return true;
        }
        void Pictogram(int j,float x,float y,float size,float k,Color c){
            float phase=harbourTime*3.45f;
            float turn=j==0?Mathf.Sin(phase)*k*8:j==3?k*(-31+8*Mathf.Sin(phase)):j==2?k*4*Mathf.Sin(phase):0;
            float bob=j==4?Mathf.Sin(phase*1.11f)*k*size*.039f:0;
            float squash=j==0?1-.12f*k*(1+Mathf.Sin(phase*1.64f))*.5f:1;
            Stamp(Stations[j],x,y+bob,size,c,turn,squash);
            if(j==1)Stamp("GarageDoor",x,y+(1-k)*size*.066f,size*(.89f+.11f*k),c);
            if(j==6)Stamp("Atomise",x+k*3*Mathf.Sin(phase*2),y,size,A(c,.95f-k*(.33f+.27f*Mathf.Cos(phase*2))));
            if(j==7)Stamp("Hand",x,y+size*.0625f,size,c,42+k*harbourTime*53);
            if(j==5&&k>.1f)Stamp("Spark",x+.253f*size,y-.131f*size,.48f*size,A(c,k*Mathf.Pow(Mathf.Max(0,Mathf.Sin(phase)),8)),25);
            if(j==4&&k>.01f)Stamp("Spark",x+.165f*size,y-.206f*size,.32f*size,A(c,k*(.67f+.33f*Mathf.Cos(phase))),phase*17);
            if(j==2&&k>.01f){
                for(int s=-1;s<=1;s+=2)
                    Image(pool,x+.223f*size*s-.177f*size,y-size*.112f,.354f*size,.352f*size,A(ice,k*(.68f+.32f*Mathf.Sin(phase))));
            }
        }
        void Destination(int j,float opacity){
            Vector2 point=mapPositions[j];
            float t=lift[j],a=Smooth01(t),arc=BackEase(t);
            if(opacity<=.001f)return;
            float appear=EaseOut((harbourTime-.034f*j)/.54f);
            float enter=1-appear;
            opacity*=appear;
            float pulse=Mathf.Repeat(harbourTime*.71f,1);
            float size=(58+16*arc)*(.86f+.14f*appear);
            float x=point.x,y=point.y-12*arc+enter*21;
            var title=Places[j];
            float radius=84+arc*24;
            Image(pool,x-radius,y-radius+14,2*radius,2*radius,A(Color.black,.91f*opacity));
            Image(pool,x-radius*.85f,y-radius*.599f+17,1.7f*radius,1.36f*radius,Shade(.71f*opacity));
            if(a>.001f){
                Stamp("Hair",x,y,size*(1.23f+.71f*pulse),Snow(.472f*(1-pulse)*a*opacity));
                Stamp("Orbit",x,y,size*1.233f,Snow(.958f*a*opacity),harbourTime*32);
                Image(pool,x-size,y-size,size*2,size*2,A(j==4?honey:pearl,.19f*a*opacity));
            }
            Pictogram(j,x+1.38f,y+2.38f,size,a,A(Color.black,.889f*opacity));
            Pictogram(j,x,y-.6f,size,a,A(j==4?honey:Color.white,opacity));
            float top=y+size*.424f+14*a;
            float width=Mathf.Max(149,title.Length*29+61);
            Image(pool,x-width*.64f,top-52,width*1.28f,139,A(Color.black,.849f*opacity));
            if(a>.01f){
                float tip=y-size*.627f-18-4.8f*Mathf.Sin(harbourTime*5.53f);
                Stamp("Arrow",x,tip+2.7f,29,Shade(.84f*a*opacity));
                Stamp("Arrow",x,tip,29,A(honey,a*opacity));
            }
            DropType(title,x-width*.5f,top,width,39,22.4f+1.1f*a,Snow(opacity),Face.Medium,Align.C);
        }
        void AccountBar(float alpha,bool nameHot){
            float top=-edgeY-24*(1-Reveal(.02f,.381f));
            float keep=opacity;opacity*=alpha*Reveal(0,.42f);
            Image(fadeDown,-edgeX,top,1920+edgeX*2,182,Shade(.387f));
            StudioPane(27,top+3,1866,72,36,0,.832f);
            Brand(59,top+20,.893f);
            Box(231,top+23,1,30,Snow(.26f));
            ModelPhoto(pilot.car,252,top+9,147,frost);
            Letter(Current.make,423,top+7,297,25,14.8f,mistGrey);
            Title(Current.name,422,top+25,312,38,FitLabel(Current.name,23,307,Face.Headline),frost);
            Box(750,top+23,1,30,Snow(.161f));
            Letter("PP",775,top+19,35,42,16,cloud);
            Digits(spec.PP.ToString("F2"),805,top+15,106,46,24,frost,Align.L);
            Letter(spec.hp.ToString("F0")+" PS",931,top+16,150,46,18,pearl);
            Letter(Current.drive.ToString(),1022,top+16,150,46,18,pearl);
            float emphasis=Hover(nameHot,false);
            Panel(1092,top+13,137,50,25,Snow(.085f+.17f*emphasis));
            Dot(1118,top+38,14,DriverCard.Paint(pilot.card.helmet));
            Dot(1118,top+38,9,DriverCard.Paint(pilot.card.ink));
            DriverLabel("车手资料",1140,top+13,82,50,17,emphasis>.45f?honey:pearl);
            Stamp("Trophy",1255,top+38,34,honey);
            Letter(pilot.wins.ToString("D2"),1283,top+15,92,46,22,frost);
            Box(1372,top+23,1,30,Snow(.169f));
            Letter("Cr.",1420,top+17,70,47,18,honey);
            Title(pilot.credits.ToString("N0"),1470,top+14,208,48,26,frost,Align.R);
            Box(1715,top+23,1,30,Snow(.225f));
            opacity=keep;
        }
        string MapDetail(int current){
            var w=pilot.plan;
            return current switch{
                0=>TrackNames[w.course]+"     /     "+EventNames[(int)w.mode],
                1=>"收藏 "+pilot.CollectionCount+" 辆     /     "+Current.code+"     "+Slots[pilot.Slot],
                2=>Model.All.Length+" 款车型     /     查看新车与试驾",
                3=>Current.code+"     /     动力、悬挂与车身套件",
                4=>pilot.tour.Active?"第 "+(pilot.tour.round+1)+" 站     /     "+TrackNames[pilot.tour.Plan().course]:"选择锦标赛与参赛车辆",
                5=>Current.code+"     /     全景赏车",
                6=>"车漆、拉花与轮圈配色",
                _=>"有效圈 "+pilot.cleanLaps+"     /     总里程 "+pilot.kilometres.ToString("N1")+" km"
            };
        }
        void PlaceLabel(int j,float opacity,float slide) {
            if(opacity<.002f)return;
            float x=77+slide,y=889+edgeY;
            Letter(Quarters[j],x+1,y-2,674,28,17.25f,A(j==4?honey:cloud,opacity));
            Type(Places[j],x-2,y+26,518,64,42,Snow(opacity),Face.Medium);
            Word(MapDetail(j),x,y+101,20.5f,A(pearl,opacity));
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
                if(Hit(new Rect(q.x-71,q.y-64,142,143),out bool hot)&&!travelling)go=i;
            }
            bool settings=Hit(new Rect(1729,-edgeY,81,78),out bool tune);
            bool exit=Hit(new Rect(1810,-edgeY,74,78),out bool leave);
            bool profile=Hit(new Rect(1092,13-edgeY,137,50),out bool nameHot);
            if(!travelling&&(!returning||routeTime<.29f||go>=0||settings||exit||profile)){
                if(profile){OpenProfile();return;}
                if(go>=0)Visit(go);
                else if(settings)OpenSettings();
                else if(exit)Back();
                else if(selected>=0&&selected<8)ChooseStation(selected);
            }
            Image(fadeUp,-edgeX,773+edgeY,1920+edgeX*2,308,Shade(.96f*show));
            Image(fadeUp,-edgeX,876+edgeY,1920+edgeX*2,205,A(midnight,.68f*show));
            AccountBar(nav,nameHot);
            for(int j=0;j<2;j++){
                float center=1767+j*78;
                bool over=j==0?tune:leave;
                if(over)Dot(center,38-edgeY,24,A(j==0?frost:signal,nav*.209f));
                Stamp(j==0?"Cog":"Power",center,38-edgeY,over?39:34,Snow(nav),j==0&&over?harbourTime*26:0);
            }
            for(int i=0;i<8;i++)if(i!=place)Destination(i,show);
            Destination(place,1-Smooth01((routeTime-.075f)/.274f));
            float qx=EaseOut(titleTime/.302f);
            if(previousPlace!=place)PlaceLabel(previousPlace,(1-qx)*show,-qx*39);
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
