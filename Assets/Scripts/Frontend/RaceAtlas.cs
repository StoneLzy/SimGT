using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // The game, its saves and its replays share the immutable course ids.
        // Geographic coordinates are independent of the movable label anchors.
        readonly struct CircuitLocation
        {
            public readonly Vector2 degrees;
            public readonly string city;
            public CircuitLocation(float longitude,float latitude,string city){
                degrees=new Vector2(longitude,latitude);this.city=city;
            }
        }
        static readonly CircuitLocation[] Locations={
            new CircuitLocation(139.92f,36.15f,"茨城 · 下妻"),new CircuitLocation(-121.753f,36.585f,"加利福尼亚 · 蒙特雷"),
            new CircuitLocation(136.5339f,34.8454f,"三重 · 铃鹿"),new CircuitLocation(138.9269f,35.3709f,"静冈 · 小山"),
            new CircuitLocation(.2732f,51.3579f,"肯特 · 布兰兹哈奇"),new CircuitLocation(9.2853f,45.6204f,"伦巴第 · 蒙扎"),
            new CircuitLocation(5.9711f,50.4357f,"瓦隆 · 弗朗科尔尚"),new CircuitLocation(14.7623f,47.2229f,"施蒂里亚 · 施皮尔贝格"),
            new CircuitLocation(11.711f,44.341f,"艾米利亚-罗马涅 · 伊莫拉"),
            new CircuitLocation(54.6033f,24.4718f,"阿布扎比 · 亚斯岛"),
            new CircuitLocation(139.758f,35.658f,"东京 · 港区"),
            new CircuitLocation(145.2327f,-38.5023f,"维多利亚 · 菲利普岛"),
            new CircuitLocation(-81.0695f,29.18556f,"佛罗里达 · 戴通纳比奇"),
            new CircuitLocation(6.95077f,50.33783f,"艾费尔 · 北环"),
            new CircuitLocation(6.94771f,50.33556f,"艾费尔 · 大奖赛道"),
            new CircuitLocation(6.94771f,50.33556f,"艾费尔 · GP + 北环")
        };
        internal static Vector2 SkySite(int course)=>Locations[course].degrees;
        sealed class CircuitGroup
        {
            internal readonly int region;
            internal readonly Vector2 anchor;
            internal readonly string country;
            internal readonly int[] venues;
            internal bool Nearby=>venues.Length>1;
            public CircuitGroup(string nation,int region,float x,float y,params int[] venues){
                country=nation;this.region=region;anchor=new Vector2(x,y);this.venues=venues;
            }
            internal Vector2 Centre {
                get{
                    Vector2 sum=Vector2.zero;
                    foreach(int i in venues)sum+=Locations[i].degrees;
                    return sum/venues.Length;
                }
            }
        }
        static readonly string[] RegionNames={"北美洲","欧洲","亚洲","南美洲","非洲","大洋洲"};
        static readonly string[] GlobeNames={"NORTH AMERICA","EUROPE","ASIA","SOUTH AMERICA","AFRICA","OCEANIA"};
        static readonly Vector2[] ContinentCaption={
            new Vector2(405,245),new Vector2(892,127),new Vector2(1381,245),
            new Vector2(608,573),new Vector2(1016,529),new Vector2(1651,564)};
        // Group only markers that would collide on the global print. A
        // single venue always opens directly, including in a large country.
        static readonly CircuitGroup[] Sites={
            new CircuitGroup("美国",0,286,433,1),
            new CircuitGroup("英国",1,706,212,4),
            new CircuitGroup("比利时",1,1047,160,6),
            new CircuitGroup("意大利",1,826,387,5,8),
            new CircuitGroup("奥地利",1,1191,314,7),
            new CircuitGroup("日本",2,1633,441,2,3,0,10),
            new CircuitGroup("阿联酋",2,1287,438,9),
            new CircuitGroup("澳大利亚",5,1368,672,11),
            new CircuitGroup("美国",0,583,293,12),
            new CircuitGroup("德国",1,1202,237,13,14,15)
        };
        static readonly Vector4 WholeWorld=new Vector4(11,-1.5f,5.03f,5.18f);
        readonly int[] recentRace=new int[Sites.Length];
        int atlasArea,onChart;
        float pinStamp,flightStamp;
        Material reliefPrint;
        Texture2D eifelSheet;
        Vector4 mapFrom=WholeWorld,mapTo=WholeWorld,mapView=WholeWorld,localSheet;
        Vector2 litPoint=new Vector2(960,540),entryPointer;
        bool worldEntry,stationary,fromDetail;
        static int GroupOf(int id){
            for(int i=0;i<Sites.Length;i++)if(Array.IndexOf(Sites[i].venues,id)>=0)return i;
            throw new ArgumentException("Unmapped course "+id);
        }
        void SetChartPage(Page target,int focus){
            entryPointer=controls.pointer;stationary=true;
            pinStamp=flightStamp=interfaceClock;
            Change(target,focus);
        }
        void WorldOverview(bool initial){
            if(initial){
                mapView=new Vector4(11,0,5.68f,5.91f);
                for(int i=0;i<Sites.Length;i++)recentRace[i]=Sites[i].venues[0];
                atlasArea=GroupOf(ChartPlan.course);
                onChart=recentRace[atlasArea]=ChartPlan.course;
            }
            mapFrom=mapView;mapTo=WholeWorld;worldEntry=initial;
            SetChartPage(Page.World,1+atlasArea);
        }
        void RegionForRace(bool back=false){
            atlasArea=GroupOf(ChartPlan.course);
            for(int i=0;i<Sites.Length;i++)
                if(Array.IndexOf(Sites[i].venues,recentRace[i])<0)recentRace[i]=Sites[i].venues[0];
            onChart=recentRace[atlasArea]=ChartPlan.course;
            if(Sites[atlasArea].Nearby&&(!back||fromDetail))OpenArea(atlasArea,false);
            else WorldOverview(true);
        }
        void OpenArea(int zone,bool animate=true){
            atlasArea=zone;
            var cluster=Sites[zone];
            if(!cluster.Nearby){EnterCourse(cluster.venues[0]);return;}
            bool japan=Nations[cluster.venues[0]]=="JP";
            localSheet=japan?new Vector4(138,35.6f,14,0):new Vector4(10.4f,45,15,1);
            Vector2 centre=japan?new Vector2(138.1f,35.50f):new Vector2(10.52f,45);
            float sy=japan?218:229;
            float sx=sy*Mathf.Cos(centre.y*Mathf.Deg2Rad);
            mapTo=new Vector4(centre.x,centre.y-126/sy,sx,sy);
            if(Tracks.Eifel(cluster.venues[0])){
                // A single venue, three layouts. Use the local survey grid
                // rather than three labels on top of one geodetic point.
                localSheet=new Vector4(6.9618f,50.3541f,.09f,2);
                mapTo=new Vector4(localSheet.x,localSheet.y-.0155f,5460,8580);
            }
            mapFrom=animate?mapView:mapTo;
            worldEntry=!animate;
            onChart=recentRace[zone];
            int index=Array.IndexOf(cluster.venues,onChart);
            SetChartPage(Page.Region,1+Mathf.Max(0,index));
        }
        void EnterCourse(int c){
            fromDetail=page==Page.Region;
            ChartPlan.course=c;
            atlasArea=GroupOf(c);
            recentRace[atlasArea]=onChart=c;
            changeStamp=cycleStamp=interfaceClock;
            Change(Page.Races,drivePlan!=null?1:1+EventSlot(pilot.plan.mode));
        }
        Vector2 PositionOnMap(Vector2 p)=>new Vector2(960+(p.x-mapView.x)*mapView.z,540-(p.y-mapView.y)*mapView.w);
        Vector2 Marker(int venue){
            if(page!=Page.Region||!Tracks.Eifel(venue))return PositionOnMap(Locations[venue].degrees);
            // Pin each silhouette to a distinct part of its active course.
            var p=courses[venue].nodes[venue==13?3898:venue==14?2432:22863].p;
            return PositionOnMap(new Vector2(localSheet.x+(p.x-1000)*.09f/6363.636f,
                localSheet.y+(p.z-2000)*.09f/10000));
        }
        Vector2 RegionMark(int zone)=>PositionOnMap(Sites[zone].Centre);
        bool AtlasCamera(){
            if(!reliefPrint){
                reliefPrint=VFX.Paint("Atlas",-1,Resources.Load<Texture2D>("Radiance/WorldRelief"));
                reliefPrint.SetTexture("_Detail",Resources.Load<Texture2D>("Radiance/CoastalRelief"));
            }
            if(localSheet.w==2){
                if(!eifelSheet)eifelSheet=Resources.Load<Texture2D>("Radiance/EifelRelief");
                reliefPrint.SetTexture("_Eifel",eifelSheet);
                reliefPrint.SetFloat("_Layout",(onChart-13));
            }
            float age=interfaceClock-flightStamp;
            float f=Smooth01(age/(worldEntry?.58f:.694f));
            // Interpolate inverse scale for translation and log scale for
            // magnification. Never let the focus fly off the display halfway.
            float zoom=Mathf.Exp(Mathf.Lerp(Mathf.Log(mapFrom.z),Mathf.Log(mapTo.z),f));
            float k=Mathf.Abs(mapFrom.z-mapTo.z)<.03f?f:
                Mathf.Clamp01((1/mapFrom.z-1/zoom)/(1/mapFrom.z-1/mapTo.z));
            mapView=Vector4.Lerp(mapFrom,mapTo,k);
            mapView.z=zoom;
            mapView.w=Mathf.Exp(Mathf.Lerp(Mathf.Log(mapFrom.w),Mathf.Log(mapTo.w),f));
            if(f>=1)mapView=mapTo;
            Vector2 target=page==Page.World?RegionMark(atlasArea):Marker(onChart);
            litPoint=Vector2.Lerp(litPoint,target,1-Mathf.Exp(-uiDt*12));
            float factor=Smooth01(Mathf.InverseLerp(12,38,mapView.z));
            float unitScale=Actions.Scale;
            reliefPrint.SetVector("_Chart",mapView);
            reliefPrint.SetVector("_Print",new Vector4(Screen.width/unitScale,Screen.height/unitScale,factor,interfaceClock));
            if(localSheet.z<=0)localSheet=new Vector4(138,35.6f,14,0);
            reliefPrint.SetVector("_Sheet",localSheet);
            reliefPrint.SetVector("_Beacon",new Vector4(litPoint.x,litPoint.y,1,worldEntry?Mathf.Lerp(.4f,1,Reveal()):1));
            materialGlass.enabled=true;materialGlass.cartography=reliefPrint;
            rig.camera.cullingMask=0;rig.film.processing=false;
            sound.Quiet(Volume);
            return true;
        }
        void Locator(Vector2 p,float strength,float size,bool pulse=false){
            if(p.x<-edgeX-65||p.x>1920+edgeX+65||p.y<-edgeY-65||p.y>1080+edgeY+65)return;
            var color=Color.Lerp(VFX.Hex(0xff7767),honey,strength);
            float r=size*(1+.33f*strength);
            if(pulse){
                float cycle=Mathf.Repeat((interfaceClock-pinStamp)*.56f,1);
                float wave=r*(1.28f+cycle*2.89f);
                Rim(p.x-wave,p.y-wave,wave*2,wave*2,wave,A(color,.7f*(1-cycle)*(1-cycle)),2.2f);
            }
            Image(pool,p.x-r*3,p.y-r*3,r*6,r*6,A(color,.39f+.35f*strength));
            Dot(p.x,p.y,r+1.4f,A(carbon,.8f));
            Rim(p.x-r,p.y-r,2*r,2*r,r,color,2.2f);
            Dot(p.x,p.y,r*.60f,color);
        }

        int MapItems=>page==Page.Region?Sites[atlasArea].venues.Length:Sites.Length;
        static Vector2 LocalCaption(int venue){
            return venue switch{
                2=>new Vector2(627,672),3=>new Vector2(1227,578),0=>new Vector2(1478,172),
                13=>new Vector2(477,309),14=>new Vector2(534,647),15=>new Vector2(1460,435),
                10=>new Vector2(1531,406),5=>new Vector2(531,224),8=>new Vector2(1397,644),
                _=>new Vector2(1531,406)};
        }
        int AtPin(int i)=>page==Page.Region?Sites[atlasArea].venues[i]:Sites[i].venues[0];
        string PinText(int i)=>page==Page.World&&Sites[i].Nearby?Sites[i].country:TrackNames[AtPin(i)];
        Rect PinBox(int i){
            bool world=page==Page.World;
            Vector2 pos=world?Sites[i].anchor:LocalCaption(AtPin(i));
            float width=world&&Sites[i].Nearby?289:Mathf.Max(172,Measure(PinText(i),23,Face.Medium)+94);
            return new Rect(pos.x-width*.5f,pos.y-29,width,58);
        }
        Vector2 PinSpot(int i)=>page==Page.Region?Marker(AtPin(i)):RegionMark(i);
        int NearestPin(){
            if(stationary||keyboard||pageAge<.39f)return -1;
            int nearest=-1;float best=31*31;
            for(int i=0;i<MapItems;i++){
                float d=(controls.pointer-PinSpot(i)).sqrMagnitude;
                if(page==Page.World&&Sites[i].Nearby){
                    foreach(int c in Sites[i].venues)d=Mathf.Min(d,(controls.pointer-Marker(c)).sqrMagnitude);
                }
                if(d<best){nearest=i;best=d;}
            }
            return nearest;
        }
        void FocusPin(int i){
            if(page==Page.World){
                if(i==atlasArea)return;
                atlasArea=i;onChart=recentRace[i];
            }else{
                int c=AtPin(i);
                if(c==onChart)return;
                onChart=recentRace[atlasArea]=c;
            }
            pinStamp=interfaceClock;
            if(!keyboard)sound.Cue(ClubCue.Move);
        }
        void RaceAtlas(){
            bool world=drawn==Page.World;
            if(world&&!Sites[atlasArea].Nearby){
                Image(fadeUp,-edgeX,655,1920+2*edgeX,425+edgeY,Shade(.89f));
                Image(fadeUp,-edgeX,697,1920+2*edgeX,383+edgeY,A(carbon,.92f));
            }else{
                Image(fadeUp,-edgeX,675,1920+2*edgeX,405+edgeY,A(carbon,.96f));
                Image(fadeUp,-edgeX,718,1920+2*edgeX,362+edgeY,A(carbon,.93f));
            }
            Chrome(drivePlan!=null?"免费试驾":"赛事中心");
            if(drawn!=page)return;
            if((controls.pointer-entryPointer).sqrMagnitude>6||controls.press)stationary=false;
            if(inputEntry!=Time.frameCount&&(controls.next||controls.prev)){
                int d=controls.next?1:-1;
                if(AtlasTray&&TrayCount>1)MenuFocus(1+MapItems+Roll(selected-1-MapItems,d,TrayCount));
                else{
                    int current=world?atlasArea:Array.IndexOf(Sites[atlasArea].venues,onChart);
                    MenuFocus(1+Roll(current,d,MapItems));
                }
            }
            if(keyboard&&inputEntry!=Time.frameCount){
                if(selected>=1&&selected<=MapItems)FocusPin(selected-1);
                else if(AtlasTray&&(!world||Sites[atlasArea].Nearby)){
                    int c=Sites[atlasArea].venues[selected-1-MapItems];
                    if(onChart!=c){onChart=recentRace[atlasArea]=c;pinStamp=interfaceClock;}
                }
            }
            // Snapshot the current car and rating, with no pause during zoom.
            string label=Current.make+"    "+Current.name;
            if(drivePlan!=null)ModelPhoto(catalogueCar.car,949,10,119,porcelain);
            else GaragePortrait(pilot.Parked,949,10,119,porcelain);
            Title(label,1088,17,353,54,FitLabel(label,21,350,Face.Headline),porcelain);
            Timing("PP  "+spec.PP.ToString("F2"),1440,21,139,45,20,honey,Align.R);
            Box(1614,30,1,25,Snow(.34f));CreditLine(1643,24,237);
            float keep=opacity;
            float t=Reveal(worldEntry?0:.18f,.395f);
            Image(pool,-332,-137,1012,587,A(carbon,.764f));
            DisplayCN(world?"世界赛道":Tracks.Eifel(onChart)?"纽博格林":Sites[atlasArea].country,74,104+10*(1-t),518,88,49,Snow(t));
            Letter(world?"WORLD CIRCUITS     /     "+Tracks.Count.ToString("D2"):"WORLD CIRCUITS     /     "+GlobeNames[Sites[atlasArea].region],
                77,185,519,41,17.2f,A(pearl,t));
            if(world){
                opacity*=t;
                for(int i=0;i<RegionNames.Length;i++){
                    Vector2 anchor=ContinentCaption[i];
                    Type(RegionNames[i],anchor.x-92,anchor.y-19,184,36,19,A(pearl,.78f),Face.Medium,Align.C);
                }
                opacity=keep;
            }
            float pinDelay=worldEntry?.055f:.349f;
            int nearest=NearestPin();
            int count=MapItems;
            // Leaders go underneath labels. They stop at the card edge and
            // never obscure the flags or intercept the pointer.
            for(int j=0;j<count;j++){
                bool hot=world?atlasArea==j:onChart==AtPin(j);
                float k=Reveal(pinDelay+.026f*j,.32f);
                if(k<=.001f)continue;
                opacity=keep*k;
                var box=PinBox(j);var spot=PinSpot(j);
                var end=box.center;
                Line(spot.x,spot.y,end.x,end.y,hot?1.95f:1.45f,hot?honey:Snow(.75f));
                if(world&&Sites[j].Nearby){
                    foreach(int c in Sites[j].venues)Locator(Marker(c),hot?1:0,5.2f,hot&&c==onChart);
                }else Locator(spot,hot?1:0,world?8.5f:12f,hot);
            }
            opacity=keep;
            for(int j=0;j<count;j++){
                var rect=PinBox(j);
                bool tap=Hit(rect,out bool warm,linked:nearest==j);
                if(warm&&(keyboard||!stationary)&&inputEntry!=Time.frameCount)FocusPin(j);
                bool active=world?j==atlasArea:AtPin(j)==onChart;
                float f=Hover(warm,tap),a=Held(active);
                float reveal=Reveal(pinDelay+.026f*j,.346f);
                opacity=keep*reveal;
                float x=rect.x-4*a,y=rect.y-3*a+(1-reveal)*13,w=rect.width+8*a,h=rect.height+6*a;
                var letters=Color.Lerp(porcelain,enamel,a);
                if(a>.001f)Image(pool,x-87,y-33,w+174,h+66,A(ice,.23f*a));
                Panel(x,y+5,w,h,19,Shade(.43f));
                Panel(x,y,w,h,19,Color.Lerp(A(nightInk,.86f),porcelain,a));
                Rim(x,y,w,h,19,Snow(.34f+.5f*f),1.45f);
                Rim(x-5,y-5,w+10,h+10,24,Snow(a*.96f),1.96f);
                Flag(Nations[AtPin(j)],x+17+a*2,y+h*.5f-10,20);
                Type(PinText(j),x+59+a*2,y,w-69,h,23,letters,Face.Medium);
                if(world&&Sites[j].Nearby){
                    Box(x+142,y+h*.5f-10,1,20,A(letters,.34f));
                    Type(Sites[j].venues.Length+(Tracks.Eifel(AtPin(j))?" 种布局":" 条赛道"),x+157,y,w-187,h,18.5f,letters,Face.Medium);
                    Stamp("Plus",x+w-26,y+h*.5f,17,letters);
                }
                opacity=keep;
                if(tap){
                    if(world)OpenArea(j);
                    else EnterCourse(AtPin(j));
                    return;
                }
            }
            if(!world||Sites[atlasArea].Nearby)NearbyDock();
            else EventDock();
            if(drawn!=page)return;
            if(drivePlan==null)SchoolLink(848,1006,false);
            bool tray=AtlasTray&&TrayCount>1;
            KeyHint(270,1013,controls.withPad?"LB RB":"Q  E",!world||tray&&Sites[atlasArea].Nearby?"切换赛道":tray?"切换赛事":"切换地点",81);
            Foot();
        }
        Rect ChoiceRect(int j){
            int n=Sites[atlasArea].venues.Length;
            float span=Mathf.Min(516,1760f/n);
            return new Rect(960+(j-n*.5f)*span+7,816,span-14,144);
        }
        void NearbyDock(){
            int[] nearby=Sites[atlasArea].venues;
            bool world=page==Page.World;
            float keep=opacity;
            float left=ChoiceRect(0).x;
            DisplayCN(Tracks.Eifel(onChart)?"纽博格林  /  选择布局":Sites[atlasArea].country+"的赛道",left+3,754,377,51,23,frost);
            if(world)Type("选择地图标记放大，或直接选择下方赛道",960,756,956-left,45,18,mistGrey,Face.CN,Align.R);
            for(int j=0;j<nearby.Length;j++){
                int c=nearby[j];
                var r=ChoiceRect(j);
                bool tap=Hit(r,out bool warm);
                if(warm&&(keyboard||!stationary)&&inputEntry!=Time.frameCount&&onChart!=c){
                    onChart=recentRace[atlasArea]=c;
                    if(!keyboard)sound.Cue(ClubCue.Move);
                }
                float f=Hover(warm,tap),a=Held(onChart==c);
                float e=Reveal(.106f+.053f*j,.348f);
                opacity=keep*e;
                float x=r.x,y=r.y+17*(1-e)-6*a,w=r.width,h=r.height;
                Panel(x,y+4,w,h,22,Shade(.35f));
                Panel(x,y,w,h,22,Color.Lerp(A(smokeBlue,.965f),A(porcelain,.995f),a));
                var col=Color.Lerp(porcelain,carbon,a);
                float tw=Mathf.Min(w*.405f,213);
                float th=tw*.5625f;
                Photo(postcards[c,0],x+12,y+(h-th)*.5f,tw,th,porcelain,14);
                float nx=x+tw+31;
                Type(Locations[c].city,nx,y+10,w-tw-42,38,16.8f,A(col,.767f),Face.CN);
                DisplayCN(TrackNames[c],nx-1,y+45,w-tw-38,48,23.5f,col);
                Timing((courses[c].length*.001f).ToString("F3")+" km",nx,y+97,180,33,18,A(col,.82f));
                Rim(x,y,w,h,22,Snow(.275f+.64f*f),1.44f);
                Rim(x-4,y-4,w+8,h+8,26,Snow(f),1.94f);
                Angle(x+w-27,y+111,15,1,col,1.9f);
                opacity=keep;
                if(tap){EnterCourse(c);return;}
            }
        }

        Rect EventRect(int slot)=>new Rect(909+slot*188,806,177,151);
        void EventDock(){
            int c=onChart;
            float a=Reveal(.094f,.446f),x=76,y=781;
            float keep=opacity;
            opacity*=a;
            Panel(x,y,807,184,23,A(smokeBlue,.83f));
            Photo(postcards[c,0],x+10,y+10,292,164,porcelain,16);
            Rect details=new Rect(x+326,y+13,438,152);
            Letter(Venues[c],details.x,details.y,431,42,18,ice);
            DisplayCN(TrackNames[c],details.x-1,details.y+43,463,49,28,frost);
            Type(Locations[c].city,details.x,details.y+94,294,46,18.2f,mistGrey);
            Timing((courses[c].length*.001f).ToString("F3")+" km",x+598,details.y+94,179,46,21,pearl,Align.R);
            var map=maps[c];
            float tw=Mathf.Min(95,56*map.aspect),th=tw/map.aspect;
            Image(map.outline,x+733-tw*.5f,y+66-th*.5f,tw,th,pearl);
            opacity=keep;
            if(drivePlan!=null){
                int model=catalogueCar.car;
                Panel(909,781,929,184,23,A(smokeBlue,.89f));
                ModelPhoto(model,934,822,237,porcelain);
                Letter(Current.make+"    /    "+Current.year,1207,828,319,31,18,pearl);
                Title(Current.name,1205,862,302,47,FitLabel(Current.name,25,302,Face.Headline),frost);
                if(Button(1540,841,256,67,"试驾设定",true))EnterCourse(c);
                return;
            }
            for(int slot=0;slot<EventTabs.Length;slot++){
                int i=(int)EventTabs[slot];
                var rect=EventRect(slot);
                bool tap=Hit(rect,out bool warm);
                float f=Hover(warm,tap),k=Reveal(.08f+slot*.042f,.31f);
                opacity=keep*k;
                float top=rect.y+19*(1-k)-f*9;
                Panel(rect.x,top,rect.width,rect.height,23,Color.Lerp(A(smokeBlue,.92f),porcelain,f));
                Rim(rect.x,top,rect.width,rect.height,23,Snow(.184f+.48f*f),1.37f);
                var col=Color.Lerp(porcelain,carbon,f);
                Stamp(Modes[i],rect.center.x,top+52,43+4*f,Color.Lerp(i==3?honey:ice,enamel,f),i==2?f*interfaceClock*28:0);
                Type(EventNames[i],rect.x,top+88,rect.width,45,22,col,Face.Medium,Align.C);
                opacity=keep;
                if(!tap)continue;
                if(i==3){Change(Page.Cup);return;}
                pilot.plan.mode=(Discipline)i;EnterCourse(c);return;
            }
        }

        void AtlasAccess(WeekendPlan p){
            int c=p.course,z=Sites[GroupOf(c)].region;
            float x=76,y=782;
            bool tap=Hit(new Rect(x,y,1021,153),out bool focus);
            float f=Hover(focus,tap);
            Panel(x,y,1021,153,24,Color.Lerp(A(smokeBlue,.86f),A(smokeBlue,.99f),f));
            Rim(x,y,1021,153,24,Snow(.22f+.703f*f),1.65f);
            Photo(postcards[c,0],x+8,y+8,244,137,porcelain,18);
            Letter("WORLD CIRCUITS     /     "+GlobeNames[z],x+281,y+22,428,44,17,polar);
            DisplayCN(RegionNames[z]+"    /    "+TrackNames[c],x+280,y+62,492,64,26,porcelain);
            Pill(x+774,y+44,215,65,Snow(.918f+.082f*f));
            Type("更换赛道",x+812,y+45,132,61,22,enamel,Face.Medium);
            Angle(x+954+4*f,y+76,17,1,carbon,2.21f);
            if(tap){RegionForRace();return;}
            if(drivePlan!=null&&(controls.next||controls.prev))p.course=Roll(p.course,controls.next?1:-1,Tracks.Count);
        }
    }
}

