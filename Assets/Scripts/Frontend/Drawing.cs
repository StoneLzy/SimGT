using UnityEngine;
using System.Collections.Generic;
using System;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        enum Face { CN, Italic, Tall, Latin, Inter, Headline, Light, Medium, Instruments, Parade, Timing, DisplayCN, Grid }
        enum Align { L, C, R }
        static readonly Color acid=VFX.Hex(0x6ac4ff), frost=VFX.Hex(0xf7f9fc), cloud=VFX.Hex(0xc5d0da),
            slate=VFX.Hex(0x929eaa), ice=VFX.Hex(0x72d5ff), ruby=VFX.Hex(0xff5942),sun=VFX.Hex(0xffb653),
            mint=VFX.Hex(0x69f1b9),ink=VFX.Hex(0x0c1016),basalt=VFX.Hex(0x161b21),smoke=VFX.Hex(0x27303a),
            sand=VFX.Hex(0xe1e7eb);
        static Color A(Color c,float a){c.a*=a;return c;}
        static Color Shade(float a)=>A(ink,a);
        static Color Snow(float a)=>A(Color.white,a);
        static readonly string[] Tyres=Array.ConvertAll(Compound.All,r=>r.name);
        static readonly string[] RubberCodes=Array.ConvertAll(Compound.All,r=>r.code);
        static readonly string[] CameraNames={"远距追车","近距追车","引擎盖","驾驶位","前保险杠","赛道转播","副驾驶位","中央车载"};
        static readonly string[] TrackNames={"筑波赛车场","拉古纳塞卡赛道","铃鹿赛道","富士高速赛道","布兰兹哈奇大奖赛道","蒙扎国家赛车场","斯帕弗朗科尔尚赛道","红牛环赛道","伊莫拉赛车场","亚斯码头赛道","东京高速路·汐留","菲利普岛大奖赛赛道","戴通纳国际赛车场","纽博格林北环","纽博格林 GP","纽博格林 24h 联合环"};
        static readonly string[] TrackLatin={"TSUKUBA CIRCUIT","LAGUNA SECA","SUZUKA CIRCUIT","FUJI SPEEDWAY","BRANDS HATCH GP","MONZA","SPA-FRANCORCHAMPS","RED BULL RING","IMOLA","YAS MARINA CIRCUIT","TOKYO    /    SHIODOME","PHILLIP ISLAND   /   GRAND PRIX","DAYTONA    /    TRI-OVAL","NÜRBURGRING    /    NORDSCHLEIFE","NÜRBURGRING    /    GRAND PRIX","NÜRBURGRING    /    24H"};
        static readonly string[] Area={"JAPAN    /    IBARAKI","USA    /    CALIFORNIA","JAPAN    /    MIE","JAPAN    /    SHIZUOKA","UNITED KINGDOM    /    KENT","ITALY    /    LOMBARDY","BELGIUM    /    ARDENNES","AUSTRIA    /    SPIELBERG","ITALY    /    EMILIA-ROMAGNA","UAE    /    ABU DHABI","JAPAN    /    TOKYO","AUSTRALIA    /    VICTORIA","USA    /    FLORIDA","GERMANY    /    EIFEL","GERMANY    /    EIFEL","GERMANY    /    EIFEL"};
        static readonly string[] District={"日本   茨城","美国   加州","日本   三重","日本   静冈","英国   肯特","意大利   伦巴第","比利时   列日","奥地利   斯皮尔伯格","意大利   伊莫拉","阿联酋   阿布扎比","日本   东京都港区","澳大利亚   维多利亚州","美国   佛罗里达州","德国   艾费尔","德国   艾费尔","德国   艾费尔"};
        static readonly string[] Skies={"晴天","晴天 · 黄昏","雨天","阵雨","雨转晴","暴雨","动态天气","多云"};
        static readonly string[] Hours={"清晨","早上","正午","黄昏","夜晚","昼夜循环"};
        static readonly string[] HourCode={"05:20","08:30","12:00","17:40","21:00","12 MIN"};
        static readonly string[] WeatherIcon={"Sun","Sunset","Rain","Overcast","Cloud","Storm","Repeat","Cloud"};
        static readonly string[] Level={"入门","休闲","标准","进阶","专家"};
        static readonly string[] EventNames={"冲刺赛","计时挑战","耐力赛","巡回锦标赛","自由模式"};
        static readonly string[] EventEnglish={"SPRINT","TIME TRIAL","ENDURANCE","CHAMPIONSHIP","FREE MODE"};
        static readonly string[] InvalidReason={"有效","四轮出界","碰撞护墙","赛道救援","维修区计时","发生碰撞","发车圈"};
        static readonly string[] Titles={"RX-7","CIVIC","SKYLINE","458","911","GT-R"};
        static readonly string[] Editions={"TYPE RS","TYPE R","GT-R  V·SPEC II","SPIDER","TURBO  3.0","PREMIUM"};
        static readonly string[] Rail={"车库","改装工坊","赛事中心","圈速档案","设置"};
        static readonly string[] LatinRail={"GARAGE","TUNING","RACE","RECORDS","SETTINGS"};
        static readonly string[] Slots={"A","B","C"};
        readonly Font[] fonts=new Font[13];
        GUIStyle face;
        GUIContent caption=new GUIContent();
        Texture2D disc,fadeUp,fadeDown,fadeLeft,fadeRight,pool,dash;
        float unit,x0,y0,edgeX,edgeY;
        struct HotArea{
            public Rect rect;
            public bool selector;
        }
        readonly List<HotArea> elements=new List<HotArea>(128);
        readonly List<HotArea> old=new List<HotArea>(128);
        int selected,tweak,dragging=-1;
        bool keyboard,commit,clicked;
        Page drawn;
        void InitialiseUI(){
            string[] files={"KoyoSC","BarlowCondensed-BoldItalic","BarlowCondensed-SemiBold","Barlow-SemiBold","Interface","Headline","Display","NotoMedium","Instruments","Parade","Timing","KoyoTitle","SimGTGrid"};
            for(int j=0;j<files.Length;j++)fonts[j]=Resources.Load<Font>("Style/"+files[j]);
            menuGlyphs=MenuGlyphs.Load();
            face=new GUIStyle{wordWrap=false,richText=false,clipping=TextClipping.Overflow,stretchWidth=false,stretchHeight=false};
            face.normal.textColor=Color.white;
            disc=Pattern(128,128,(x,y)=>Mathf.Clamp01((.5f-Vector2.Distance(new Vector2(x,y),Vector2.one*.5f))*128));
            pool=Pattern(172,172,(x,y)=>Mathf.Pow(1-Mathf.Clamp01(2*Vector2.Distance(new Vector2(x,y),Vector2.one*.5f)),1.58f));
            fadeUp=Pattern(2,250,(x,y)=>1-y);fadeDown=Pattern(2,250,(x,y)=>y);
            fadeRight=Pattern(250,2,(x,y)=>1-x);fadeLeft=Pattern(250,2,(x,y)=>x);
            dash=Pattern(16,44,(x,y)=>Mathf.Clamp01(1-4*Mathf.Max(0,Mathf.Abs(x-(y-.5f)*.47f-.5f)-.16f)));
            CacheMaps();
        }
        Texture2D Pattern(int w,int h,Func<float,float,float> alpha){
            var t=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                pixels[y*w+x]=A(Color.white,Mathf.Clamp01(alpha((x+.5f)/w,(y+.5f)/h)));
            t.SetPixels32(pixels);t.Apply(false,true);return t;
        }
        void ReleaseUI(){
            if(menuGlyphs!=null){menuGlyphs.Dispose();menuGlyphs=null;}
            foreach(var t in new[]{disc,pool,fadeUp,fadeDown,fadeLeft,fadeRight,dash})VFX.Drop(t);
            if(transportTriangle)VFX.Drop(transportTriangle);
            if(hueRail)VFX.Drop(hueRail);
            VFX.Drop(panelTransfer);ReleasePanel();ReleaseMaps();ReleaseCurves();VFX.Drop(reliefPrint);
        }
        static string Clock(float t){
            if(t<=.000001f||float.IsNaN(t))return "-:--.---";
            int ms=Mathf.RoundToInt(t*1000);
            return $"{ms/60000}:{ms/1000%60:00}.{ms%1000:000}";
        }
        static string Delta(float d)=>d.ToString("+0.000;-0.000;±0.000",System.Globalization.CultureInfo.InvariantCulture);
        void Digits(string s,float x,float y,float w,float h,float size,Color c,Align a=Align.R)
            =>Type(s,x,y,w,h,size,c,Face.Instruments,a);
        Rect Pixels(Rect r)=>new Rect(x0+r.x*unit,y0+r.y*unit,r.width*unit,r.height*unit);
        void Image(Texture tex,float x,float y,float w,float h,Color c){
            if(w<=0||h<=0||c.a<=0)return;
            GUI.color=A(c,opacity).linear;GUI.DrawTexture(new Rect(x0+x*unit,y0+y*unit,w*unit,h*unit),tex);
        }
        void Box(float x,float y,float w,float h,Color c)=>Image(Texture2D.whiteTexture,x,y,w,h,c);
        void Border(float x,float y,float w,float h,Color c,float weight=1.5f){
            Box(x,y,w,weight,c);Box(x,y+h-weight,w,weight,c);
            Box(x,y,weight,h,c);Box(x+w-weight,y,weight,h,c);
        }
        void Dark(float opacity)=>Box(-edgeX,-edgeY,1920+2*edgeX,1080+2*edgeY,Shade(opacity));
        void Dot(float x,float y,float radius,Color c)=>Image(disc,x-radius,y-radius,2*radius,2*radius,c);
        void Line(float x,float y,float u,float v,float weight,Color c){
            var q=new Vector2(x0+x*unit,y0+y*unit);
            float dist=Mathf.Sqrt((u-x)*(u-x)+(v-y)*(v-y));
            if(dist<.01f)return;
            var m=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(v-y,u-x)*Mathf.Rad2Deg,q);
            Box(x-.35f*weight,y-.5f*weight,dist+.7f*weight,weight,c);
            GUI.matrix=m;
        }
        void Angle(float x,float y,float size,int dir,Color color,float thickness=2.46f){
            Line(x-dir*size*.25f,y-size*.5f,x+dir*size*.25f,y,thickness,color);
            Line(x+dir*size*.25f,y,x-dir*size*.25f,y+size*.5f,thickness,color);
        }
        void Forward(float x,float y,float size,Color color){
            Line(x-size*.55f,y,x+size*.46f,y,2.8f,color);Angle(x+size*.346f,y,size*.594f,1,color,2.97f);
        }
        // All text is rasterised at physical screen resolution, including
        // Retina displays. Fonts stay sharp at fractional interface scales.
        void Type(string s,float x,float y,float w,float h,float size,Color c,Face kind=Face.CN,Align align=Align.L,bool overScene=false){
            if(string.IsNullOrEmpty(s)||c.a<=0)return;
            int pixels=Mathf.Max(7,Mathf.RoundToInt(size*unit));
            var r=Pixels(new Rect(x,y,w,h));
            r.x=Mathf.Round(r.x);r.y=Mathf.Round(r.y);
            float stroke=(raceLettering||overScene)&&Mathf.Max(c.r,Mathf.Max(c.g,c.b))>.48f?
                Mathf.Max(1,unit*(size>=32?1.80f:1.35f)):0;
            if(overScene)stroke=Mathf.Max(1.15f,unit*1.66f);
            if(UseMenuGlyphs(kind)&&menuGlyphs.Layout(s,kind,pixels,out float width)){
                uiMeter?.Text(s.Length,false);
                // Roof tags also appear in replays. Keep their lower cast
                // independent of the short halo used by instruments.
                if(overScene){
                    var cast=r;
                    cast.y+=Mathf.Max(1.85f,unit*2.8f);
                    menuGlyphs.Draw(cast,s,width,kind,align,pixels,Shade(.92f*c.a*opacity),stroke,true);
                }
                menuGlyphs.Draw(r,s,width,kind,align,pixels,A(c,opacity),stroke,halo:stroke>0&&!overScene);
                return;
            }
            uiMeter?.Text(s.Length,true);
            face.font=fonts[(int)kind];face.fontSize=pixels;
            face.alignment=align==Align.C?TextAnchor.MiddleCenter:align==Align.L?TextAnchor.MiddleLeft:TextAnchor.MiddleRight;
            caption.text=s;
            if(stroke>0)InstrumentEdge(r,stroke,c.a,overScene,!nativeLayout&&kind!=Face.Grid);
            GUI.color=A(c,opacity);
            GUI.Label(r,caption,face);
        }
        void Word(string s,float x,float y,float size,Color c,float w=590,Align a=Align.L)=>Type(s,x,y,w,size*1.26f,size,c,Face.CN,a);
        void Latin(string s,float x,float y,float size,Color c,float w=570,Align a=Align.L)=>Type(s,x,y,w,size*1.2f,size,c,Face.Latin,a);
        void Big(string s,float x,float y,float size,Color c,float w=700,Align a=Align.L)=>Type(s,x,y,w,size*1.16f,size,c,Face.Italic,a);
        void Num(string s,float x,float y,float size,Color c,float w=480,Align a=Align.L)=>Type(s,x,y,w,size*1.16f,size,c,Face.Tall,a);
        void ResetUI(int focus=0){
            if(page==Page.Races&&drivePlan==null&&focus<=1)focus=1+EventSlot(pilot.plan.mode);
            if(page==Page.Cup&&focus<=1)focus=1+pilot.tour.cup;
            if(page==Page.Grid&&focus==0)focus=1+Mathf.Max(0,Array.IndexOf(Compound.Order,gridTyre));
            selected=focus;keyboard=true;dragging=-1;commit=false;tweak=0;
            old.Clear();
        }
        void Navigation(){
            unit=Actions.Scale;
            var origin=Actions.Origin;
            x0=origin.x;y0=origin.y;edgeX=origin.x/unit;edgeY=origin.y/unit;
            clicked=false;tweak=0;
            if(PresentingLicence){clicked=true;commit=false;return;}
            bool launchPage=LaunchPage;
            commit=inputEntry!=Time.frameCount&&(launchPage?
                !controls.quickStart&&(controls.accept||controls.spacePressed):controls.accept);
            if(controls.pointed&&!controls.withPad)keyboard=false;
            int u=controls.navX,v=controls.navY;
            if(u!=0||v!=0||commit)keyboard=true;
            if(controls.released||!controls.drag&&!controls.press)dragging=-1;
            int count=old.Count;
            if(count<1||inputEntry==Time.frameCount)return;
            selected=Mathf.Clamp(selected,0,count-1);
            if(controls.focusStep!=0){
                selected=Roll(selected,controls.focusStep,count);keyboard=true;sound.Cue(ClubCue.Move);return;
            }
            if(u==0&&v==0)return;
            if(page==Page.Home&&selected==CareerPlace&&v<0){
                // The pit wall and the cup terrace share the same island.
                // Profile is farther away and must not steal the upward move.
                MenuFocus(4);return;
            }
            if(RaceDirection(u,v))return;
#if SIMGT_ONLINE
            if(page==Page.Lobby&&LobbyDirection(v))return;
#endif
            if(page==Page.Setup&&!calibrating&&count>Options.Length+1){
                int first=Options.Length+1;
                if(v>0&&selected>=1&&selected<first){
                    selected=first;keyboard=true;sound.Cue(ClubCue.Move);return;
                }
                if(v<0&&selected==first){
                    selected=1+optionTab;keyboard=true;sound.Cue(ClubCue.Move);return;
                }
            }
            if(u!=0&&old[selected].selector){
                // On a horizontal strip the stick crosses columns. D-pad
                // nudges still edit values in place in a settings list.
                bool strip=page==Page.Playback;
                bool across=controls.stickNav&&controls.withPad&&!RailFocus&&page!=Page.Photo&&!launchPage&&!calibrating;
                if(!strip&&!across){tweak=u;return;}
            }
            var focus=old[selected].rect;
            float bestScore=float.MaxValue;
            int target=selected;
            bool rows=page is Page.Garage or Page.Dealer or Page.Profile or Page.Parts or Page.Academy
                or Page.Career or Page.Guides or Page.Archive or Page.Cup or Page.Pause or Page.Races or Page.Showcase;
            // Compare the gap between row extents before centre distance.
            // This makes navigation work across multi-column layouts.
            for(int i=0;i<count;i++){
                if(i==selected)continue;
                Rect b=old[i].rect;
                Vector2 delta=b.center-focus.center;
                float along=v!=0?delta.y*v:delta.x*u;
                float cross=v!=0?Mathf.Abs(delta.x):Mathf.Abs(delta.y);
                float ease=v!=0?(b.width+focus.width)*.43f:(b.height+focus.height)*.43f;
                float side=Mathf.Max(0,cross-ease);
                if(along<5)continue;
                if(rows){
                    // Unequal row widths can put the next row's centre
                    // nearer than an actual neighbour in this direction.
                    float extent=u!=0?focus.width+b.width:focus.height+b.height;
                    if(along<extent*.5f-5)continue;
                    if(u!=0&&old[selected].selector&&cross>(b.height+focus.height)*.47f)continue;
                }
                float score=along+cross*.312f+side*4.3f;
                if(score<bestScore){target=i;bestScore=score;}
            }
            if(target!=selected){selected=target;sound.Cue(ClubCue.Move);}
            else if(u!=0&&old[selected].selector&&page!=Page.Playback)tweak=u;
        }
        // Returns activation separately from focus. A press is consumed only
        // once, even if it opens another page during this repaint.
        bool Hit(Rect r,out bool warm,bool selector=false,bool available=true,bool linked=false){
            warm=false;
            if(!available)return false;
            int id=elements.Count;
            elements.Add(new HotArea{rect=r,selector=selector});
            if(PresentingLicence)return false;
            bool here=linked||r.Contains(controls.pointer);
            if(here&&(controls.pointed&&!controls.withPad||controls.press)&&dragging<0)selected=id;
            warm=keyboard?selected==id:here||dragging==id;
            bool ok=(controls.press&&here||commit&&id==selected)&&!clicked&&inputEntry!=Time.frameCount;
            if(ok){
                clicked=true;commit=false;selected=id;
                if(controls.press&&selector)dragging=id;
                sound.Cue(selector?ClubCue.Adjust:ClubCue.Confirm);music?.Cue();
            }
            return ok;
        }
        bool Button(float x,float y,float w,float h,string label,bool primary=false,bool enabled=true,int size=23,string shortcut=null){
            bool ok=Hit(new Rect(x,y,w,h),out bool focus,false,enabled);
            float u=enabled?Hover(focus,ok):0;
            bool large=w>=166&&h>=52;
            // Only true shortcuts are shown away from focus. Disabled
            // controls and tiny character keys should never suggest one.
            string key=enabled?shortcut??(focus&&FocusConfirmation&&w>=154&&h>=48?ConfirmKey:null):null;
            bool pointer=enabled&&primary&&large&&w>208&&(key==null||w>=286);
            float lift=u*(large?2.7f:1.38f);
            y-=lift;
            if(Lounge){MenuButton(x,y,w,h,label,size,primary,enabled,u,pointer,key);return enabled&&ok;}
            var paper=primary?porcelain:Color.Lerp(new Color(.121f,.148f,.183f,.921f),new Color(.26f,.334f,.419f,.968f),u);
            var title=primary?ink:porcelain;
            if(!enabled){paper=A(smoke,.661f);title=slate;}
            if(large){
                Panel(x,y+2+lift,w,h,4,Shade(enabled?.236f:.075f));
                if(primary&&enabled)Panel(x,y+3+lift,w,h,4,Shade(.209f));
            }
            Panel(x,y,w,h,large?4:3,paper);
            if(enabled){
                if(!primary)Box(x+3,y,w-6,1,Snow(.147f));
                if(u>.005f){
                    float start=(1-u)*w*.32f;
                    Box(x+start,y+h+4,w-start*2,2.15f,Snow(u));
                }
                if(pointer)Stamp("East",x+w-32+u*3.9f,y+h*.505f,26,ink);
            }
            ButtonCaption(x,y,w,h,label,size,title,primary||u>.69f?Face.Medium:Face.CN,primary,pointer,key);
            return ok;
        }
        void Panel(float x,float y,float w,float h,float radius,Color color){
            if(w<=0||h<=0||color.a<=0)return;
            GUI.color=Color.white;
            GUI.DrawTexture(Pixels(new Rect(x,y,w,h)),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,A(color,opacity).linear,0,unit*radius);
        }
        bool Tab(float x,float y,float w,float h,string label,bool chosen,int size=21){
            bool ok=Hit(new Rect(x,y,w,h),out bool warm);
            float u=Hover(warm,ok),z=Held(chosen);
            if(Lounge){MenuTab(x,y,w,h,label,chosen,size,u,z);return ok;}
            if(u>.01f)Image(fadeUp,x,y,w,h,Snow(.124f*u));
            Type(label,x,y-1,w,h,size,Color.Lerp(cloud,frost,Mathf.Max(u,z)),chosen?Face.Medium:Face.CN,Align.C);
            Box(x,y+h-1,w,1,Snow(.18f));
            Box(x+w*.5f*(1-z),y+h-3,w*z,3,Snow(z));
            return ok;
        }
        void KeyHint(float x,float y,string key,string task,float keyWidth=48){
            if(controls.withPad&&PadHint(x,y,key,task))return;
            bool asian=key[0]>255;
            float h=29,w=Mathf.Clamp(Measure(key,asian?16:15,asian?Face.CN:Face.Inter)+20,31,keyWidth);
            Panel(x,y+2,w,h,Lounge?9:5,Snow(.142f));
            if(Lounge)Rim(x,y+2,w,h,9,Snow(.16f));
            Type(key,x,y+1.3f,w,h,asian?16:15,frost,asian?Face.CN:Face.Inter,Align.C);
            Type(task,x+w+12,y,185,32,18,pearl);
        }
        int Cycle(float x,float y,float w,float h,string label,string value,bool allowed=true,bool cut=false,bool binary=false){
            bool ok=Hit(new Rect(x,y,w,h-1),out bool hot,true,allowed);
            int id=elements.Count-1;
            bool focused=selected==id&&keyboard&&allowed;
            float focus=allowed?Hover(hot,ok):0;
            if(Lounge)SoftRow(x,y,w,h,focus,cut);
            else if(focus>0){Box(x,y,w,h-1,Snow(.143f*focus));Box(x,y+(1-focus)*h*.5f,3,focus*(h-1),Snow(focus));}
            if(!Lounge&&!cut)Box(x,y+h-1,w,1.18f,Snow(.121f));
            Type(label,x+18,y,w*.46f,h,21,allowed?hot?frost:sand:slate);
            var col=allowed?hot?acid:frost:slate;
            float span=Mathf.Min(w*.55f,349);
            float left=x+w-span;
            if(binary&&Lounge){
                float progress=Slew(value=="开启"?1:0,23),px=left+span*.5f-61,cy=y+h*.5f;
                var fill=Color.Lerp(smoke,polar,progress);
                Panel(px,cy-14,58,28,14,fill);
                Rim(px,cy-14,58,28,14,Snow(hot?.766f:.248f));
                Dot(px+15+progress*28,cy,10.4f,Color.Lerp(mistGrey,enamel,progress));
                Type(value,px+73,y,94,h,20,Color.Lerp(slate,col,progress),Face.Medium);
            }else{
                Type(value,left+10,y,span-20,h,FitLabel(value,21,span-51,Face.CN),col,Face.CN,Align.C);
                if(allowed&&page==Page.Playback&&keyboard){
                    if(focused)InlineKey(ConfirmKey,left-41,y+h*.5f,false,26);
                }else if(allowed){Angle(left+12,y+h*.52f,13,-1,hot?acid:slate);Angle(x+w-17,y+h*.52f,13,1,hot?acid:slate);}
            }
            if(!allowed)return 0;
            if(focused&&tweak!=0){sound.Cue(ClubCue.Adjust);return tweak;}
            if(ok)return keyboard?1:controls.pointer.x<left+span*.5f?-1:1;
            if(hot&&Mathf.Abs(controls.wheel)>.21f){sound.Cue(ClubCue.Adjust);return Math.Sign(controls.wheel);}
            return 0;
        }
        static int Roll(int n,int change,int length)=>(n+change+length)%length;
        bool Toggle(float x,float y,float w,float h,string label,ref bool value){
            int dx=Cycle(x,y,w,h,label,value?"开启":"关闭",true,false,true);
            if(dx!=0)value=!value;
            return dx!=0;
        }
        bool Select(float x,float y,float w,float h,string label,ref int index,string[] options,bool allowed=true){
            int dx=Cycle(x,y,w,h,label,options[index],allowed);
            index=Roll(index,dx,options.Length);return dx!=0;
        }
        bool Range(float x,float y,float w,float h,string label,ref int value,int lo,int hi,string suffix="",int step=1,string display=null,bool enabled=true,bool fineDrag=false){
            bool ok=Hit(new Rect(x,y,w,h-1),out bool hot,true,enabled);
            int id=elements.Count-1;
            float focus=enabled?Hover(hot,ok):0;
            if(Lounge)SoftRow(x,y,w,h,focus);
            else if(focus>0){Box(x,y,w,h-1,Snow(.139f*focus));Box(x,y+(1-focus)*h*.5f,3,focus*(h-1),Snow(focus));}
            if(!Lounge)Box(x,y+h-1,w,1,Snow(.113f));
            float start=x+w*.337f,width=w*.329f,cy=y+h*.5f;
            var col=enabled?hot?acid:frost:slate;
            Type(label,x+18,y,w*.315f,h,21,enabled?sand:slate);
            Panel(start,cy-1.8f,width,3.6f,1.8f,Snow(.196f));
            if(fineDrag)for(int notch=0;notch<5;notch++)
                Dot(start+width*notch*.25f,cy,notch==2?4:3,Snow(notch==2?.82f:.49f));
            float v=width*(enabled?Slew(Mathf.InverseLerp(lo,hi,value),dragging==id?46:24):Mathf.InverseLerp(lo,hi,value));
            Panel(start,cy-1.8f,v,3.6f,1.8f,enabled?polar:slate);
            Dot(start+v,cy+1,9+2*focus,Shade(.52f));
            Dot(start+v,cy,6.4f+2*focus,col);
            if(enabled){Angle(start-15,cy,13,-1,hot?acid:slate);Angle(start+width+15,cy,13,1,hot?acid:slate);}
            Type(display??(value+suffix),start+width+22,y,w*.334f-36,h,21,col,Face.CN,Align.R);
            if(!enabled)return false;
            int was=value;
            int Increment(int old,int sign){
                if(!fineDrag)return old+sign*step;
                int n=old-lo;
                return lo+(sign>0?(n/step+1)*step:((n+step-1)/step-1)*step);
            }
            if(selected==id&&keyboard&&tweak!=0)value=Increment(value,tweak);
            if(hot&&Mathf.Abs(controls.wheel)>.23f)value=Increment(value,Math.Sign(controls.wheel));
            if(dragging==id&&!keyboard){
                float pos=(controls.pointer.x-start)/width;
                if(ok&&(pos<-.018f||pos>1.018f)){
                    value=Increment(value,pos<0?-1:1);
                    dragging=-1;
                }else{
                    int snap=fineDrag?1:step;
                    value=lo+Mathf.RoundToInt(Mathf.Clamp01(pos)*(hi-lo)/snap)*snap;
                }
            }
            value=Mathf.Clamp(value,lo,hi);
            if(was!=value)sound.Cue(ClubCue.Adjust);
            return was!=value;
        }
        PanelOutput panelCamera;
        Material panelTransfer;
        bool loggedPanel;
        void OnGUI(){
            if(pilot==null||leaving||Event.current.type!=EventType.Repaint||photoBusy&&!PanelOutput.UsesHDR)return;
            var stage=PanelOutput.latest;
            var display=HDROutputSettings.main;
            var signal=PanelOutput.Encoding;
            bool hdr=signal!=PanelOutput.Output.Standard;
            bool current=stage&&stage.frame==Time.frameCount&&stage.scene&&stage.signal==signal;
            if(hdr||current&&PanelOutput.NeedsSDR(pilot.sdrBrightness)){
                // During a mode transition the old camera may no longer
                // own the display. Never send linear ink into PQ storage.
                if(!current)return;
                var target=RenderTexture.active;
                if(!panelTransfer)panelTransfer=VFX.Paint("PanelOutput");
                bool chart=calibrating,oldWrite=GL.sRGBWrite;
                GL.PushMatrix();
                try{
                    RenderTexture.active=stage.scene;
                    GL.sRGBWrite=stage.scene.sRGB;
                    GL.LoadPixelMatrix(0,stage.scene.width,stage.scene.height,0);
                    if(!photoBusy)DrawInterface();
                }finally{
                    RenderTexture.active=target;
                    GL.sRGBWrite=oldWrite;
                    GL.PopMatrix();
                }
                if(!hdr){
                    // Composite first so the harbour, instruments, opening
                    // title, race and menus all use one display transfer.
                    float level=(pilot.sdrBrightness-100)*.01f;
                    float gain=Mathf.Pow(2,level*3),white=1+.5f*Mathf.Min(level,0);
                    // A raw swap chain gets one explicit sRGB transfer. A
                    // hardware sRGB target handles its own encoding instead.
                    bool encode=!target&&(PanelOutput.DirectOutput||Display.main.requiresSrgbBlitToBackbuffer);
                    panelTransfer.SetVector("_SdrRange",new Vector4(gain,gain/white-1,encode?1:0,0));
                    try{
                        GL.sRGBWrite=target?target.sRGB:!encode;
                        UnityEngine.Graphics.Blit(stage.scene,target,panelTransfer,3);
                    }finally{GL.sRGBWrite=oldWrite;}
                    return;
                }
                panelTransfer.SetFloat("_Paper",stage.paper);
                panelTransfer.SetFloat("_LinearScale",PanelOutput.LinearScale(signal,SystemInfo.graphicsDeviceType));
                if(chart){
                    panelTransfer.SetVector("_Calibration",new Vector4(previewHUD,previewPeak,previewScene,0));
                    panelTransfer.SetVector("_Viewport",new Vector4(x0,y0,unit,Screen.height));
                }
                try{
                    GL.sRGBWrite=false;
                    UnityEngine.Graphics.Blit(stage.scene,target,panelTransfer,chart?2:0);
                }finally{GL.sRGBWrite=oldWrite;}
                if(!loggedPanel){
                    loggedPanel=true;
                    Debug.Log($"SG PANEL {display.graphicsFormat} {display.displayColorGamut} {display.paperWhiteNits} scene={stage.scene.graphicsFormat} output={signal} auto={display.automaticHDRTonemapping} target={(target?target.graphicsFormat.ToString():"display")}");
                }
            }else DrawInterface();
        }
        void DrawInterface(){
            if(inspecting&&recordingReel&&suite!="reel-exhibit")return;
            uiMeter?.PaintStart();
            GUI.depth=-2;
            var prev=GUI.color;
            var prevMatrix=GUI.matrix;GUI.matrix=Matrix4x4.identity;
            drawn=page;elements.Clear();
            if(opening&&openingTail<0){
                DrawTitle();GUI.color=prev;GUI.matrix=prevMatrix;uiMeter?.PaintEnd(this);return;
            }
            bool chart=calibrating;
            Navigation();Entrance();
            if(!PresentingLicence||licenceAge<.18f||licenceExit>=0)switch(drawn){
                case Page.Home:HomeScreen();break;
                case Page.Profile:ProfileScreen();break;
                case Page.Garage:GarageScreen();break;
                case Page.Dealer:DealerScreen();break;
                case Page.Parts:TuningScreen();break;
                case Page.Showcase:StudioScreen();break;
                case Page.Setup:if(chart)DrawCalibration();else OptionsScreen();break;
                case Page.World:case Page.Region:RaceAtlas();break;
                case Page.Races:EventScreen();break;
                case Page.Academy:AcademyScreen();break;
                case Page.Career:CareerScreen();break;
                case Page.Guides:GuidesScreen();break;
                case Page.Assessment:AssessmentScreen();break;
                case Page.Cup:SeasonScreen();break;
                case Page.Grid:GridScreen();break;
                case Page.Archive:RecordScreen();break;
                case Page.Credits:CreditsScreen();break;
                case Page.Busy:LoadScreen();break;
                case Page.Run:DrivingHUD();
#if SIMGT_ONLINE
                    LanHUD();
#endif
                    break;
#if SIMGT_ONLINE
                case Page.Lobby:LobbyScreen();break;
#endif
                case Page.Pause:PauseScreen();break;
                case Page.Finish:if(resultBoard)StandingsScreen();else FinishDisplay();break;
                case Page.Photo:PictureScreen();break;
                case Page.Playback:ReviewScreen();break;
                case Page.Confirm:PromptScreen();break;
            }
            opacity=1;GUI.matrix=Matrix4x4.identity;
            if(drawn==page){
                if(PresentingLicence)LicenceReel();
                else if(!chart)MusicOverlay();
                old.Clear();if(chart==calibrating)old.AddRange(elements);
                if(transition<1&&page!=Page.Run&&page!=Page.Busy&&page!=Page.Home&&page!=Page.Confirm&&page!=Page.Playback&&page!=Page.Pause)Dark(Mathf.Pow(1-transition,2)*.53f);
                if(!hidden&&elapsedToast>0&&page!=Page.Busy&&page!=Page.Finish&&page!=Page.Pause)Toast();
                if(!hidden&&pilot.showFrames&&page!=Page.Photo){
                    Box(-edgeX,-edgeY,91,28,Shade(.79f));
                    Latin(Mathf.RoundToInt(fps)+" FPS",6-edgeX,2-edgeY,17,acid);
                }
            }
            if(swatches)CheckStrip();
            if(opening)DrawTitle();
            GUI.color=prev;GUI.matrix=prevMatrix;
            uiMeter?.PaintEnd(this);
        }
        void Toast(){
            if(page==Page.Run&&race!=null&&(Player.Guided||race.directing&&liveTiming))return;
            float y=page==Page.Run?201:101;
            if(page==Page.Run&&race!=null&&Player.lastSector!=0&&race.time-Player.lastSplitAt<3.5f)
                y=258;
            // A manual lamp or camera change during the start must not
            // cover the countdown, GO or the virtual mirror.
            if(page==Page.Run&&race!=null&&!race.OpenLaps)
                y+=142f*(started?1-Smooth01((race.time-1.18f)/.34f):1);
            float k=Mathf.Clamp01(elapsedToast*4);
            float width=Mathf.Max(265,toast.Length*21+105);
            Box(960-width*.5f,y,width,50,Shade(.9f*k));
            Box(960-width*.5f,y,4,50,A(acid,k));
            Type(toast,960-width*.5f,y,width,50,21,A(frost,k),Face.CN,Align.C);
        }
    }
}
