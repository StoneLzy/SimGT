using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        enum Desk{None,Mix,Layers,Add,Letters,Library,Code}
        Desk desk,libraryFrom;
        bool libraryFlat;
        static readonly string[] TintZone={"车身","辅助色","轮圈","卡钳","机盖","车顶"};
        static readonly string[] InkDisplay={"HSV","RGB"};
        int inkZone,inkSource=-1,hue,saturation,brightness,colourSpace;
        string typeBuffer="";
        Texture2D hueRail;
        Setup inkDraft;
        Vector2 paintReturnPoint;
        bool paintReturning;
        bool Mixing=>desk==Desk.Mix||desk==Desk.Code;
        bool MarkEdition=>desk==Desk.Add||desk==Desk.Layers||desk==Desk.Letters||
            (desk==Desk.Mix||desk==Desk.Code)&&inkZone==6;
        bool FocusCanvas=>page==Page.Parts&&MarkEdition&&flatSheet;
        void DeskChange(Desk target){
            if(Mixing&&target!=Desk.Mix&&target!=Desk.Code){
                // A swatch or a pad often sits over a different finish on
                // the parent page. Hover must resume with a new movement.
                paintReturning=true;paintReturnPoint=controls.pointer;
            }
            if(target==Desk.Library){
                libraryFrom=desk==Desk.Add||desk==Desk.Layers?desk:Desk.None;
                libraryFlat=flatSheet;flatSheet=false;
            }
            desk=target;inkSource=-1;lastPreview=suggestion=null;inputEntry=Time.frameCount;
            if(!Mixing)inkDraft=null;
            if(target==Desk.None)flatSheet=false;
            dragging=-1;workClock=interfaceClock;
            selected=Mixing?0:6+partTab;keyboard=controls.withPad;
        }
        // The canvas is one transaction. A drag, several colour zones and
        // an exact HEX edit become a single undo step only on Apply.
        void OpenSwatches(int zone){
            inkZone=zone;inkDraft=bench.Edit.Copy();DeskChange(Desk.Mix);
        }
        int PaintCode(Setup a)=>inkZone==6&&markIndex>=0&&markIndex<a.Layers?
            a.marks[markIndex].rgb:Finishes.RGB(a,Math.Min(inkZone,5));
        void InkHeader(){
            var from=PaintCode(bench.Edit);var dest=PaintCode(inkDraft);
            Word("调色预览",Bed,120,21,frost);
            Type(inkZone==6?"贴花 "+(markIndex+1):TintZone[inkZone],205,107,180,52,20,honey);
            Timing("PAINT  /  "+Slots[bench.active],416,107,253,52,16,cloud,Align.R);
            Panel(55,164,634,60,23,Shade(.48f));
            for(int j=0;j<2;j++){
                int rgb=j==0?from:dest;float x=75+304*j;
                Dot(x+17,194,16,VFX.Hex(rgb));
                Rim(x,177,34,34,17,Snow(.48f),1.5f);
                Word(j==0?"调色前":"当前色",x+49,182,18,cloud);
                Timing("#"+rgb.ToString("X6"),x+129,166,126,56,20,frost);
            }
            Box(357,177,1,34,Snow(.22f));
        }
        void EnterHex(char c){
            if(typeBuffer.Length>=6)typeBuffer="";
            typeBuffer+=c;
        }
        void PasteHex(){
            string s=(NameClipboard??"").Trim();
            if(s.StartsWith("#",StringComparison.Ordinal))s=s.Substring(1);
            if(s.Length==6&&int.TryParse(s,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out int number))
                typeBuffer=number.ToString("X6");
            else Notice("请输入六位色值，例如 #174051",1.57f);
        }
        void SetHex(){
            if(typeBuffer.Length!=6){Notice("请补齐六位色值",1.32f);return;}
            StoreMix(inkDraft,int.Parse(typeBuffer,NumberStyles.HexNumber,CultureInfo.InvariantCulture));
            BackDesk();
        }
        // The top row starts at 1, the numeric keypad at 0.
        static bool DigitDown(Keyboard k,int i)=>k[i==0?Key.Digit0:Key.Digit1+(i-1)].wasPressedThisFrame||
            k[Key.Numpad0+i].wasPressedThisFrame;
        void HexInput(){
            var k=NameDevice;if(k==null)return;
            if(NameCommand(k)){
                if(k.aKey.wasPressedThisFrame)typeBuffer="";
                if(k.vKey.wasPressedThisFrame)PasteHex();
            }else if(k.backspaceKey.wasPressedThisFrame||k.deleteKey.wasPressedThisFrame){
                if(typeBuffer.Length!=0)typeBuffer=typeBuffer.Substring(0,typeBuffer.Length-1);
                controls.back=false;
            }else if(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame){
                controls.accept=false;SetHex();
            }else if(k.anyKey.wasPressedThisFrame||k.anyKey.isPressed){
                for(int i=0;i<10;i++)if(DigitDown(k,i))EnterHex((char)('0'+i));
                for(int i=0;i<6;i++)if(k[Key.A+i].wasPressedThisFrame)EnterHex((char)('A'+i));
            }
            if(!controls.withPad){
                controls.next=controls.prev=controls.recover=controls.camera=controls.lights=false;
                if(k.aKey.isPressed||k.dKey.isPressed||k.sKey.isPressed||k.wKey.isPressed)controls.navX=controls.navY=0;
            }
        }
        void BackDesk(){
            if(desk==Desk.Code)DeskChange(Desk.Mix);
            else if(desk==Desk.Library){
                flatSheet=libraryFlat;
                DeskChange(libraryFrom==Desk.Layers&&bench.Edit.Layers==0?Desk.Add:libraryFrom);
            }
            // With an empty design there is no layer list to go back to.
            // The list itself opens Add immediately when it has no rows.
            else if((desk==Desk.Letters||desk==Desk.Add||desk==Desk.Mix&&inkZone==6)&&bench.Edit.Layers>0)
                DeskChange(Desk.Layers);
            else DeskChange(Desk.None);
        }
        static int WebColour(Color c){
            Color32 ui=c;
            return (ui.r<<16)|(ui.g<<8)|ui.b;
        }
        void ReadMix(int rgb){
            Color.RGBToHSV(VFX.Hex(rgb),out float h,out float s,out float v);
            if(s>.001f)hue=Mathf.RoundToInt(h*360);
            saturation=Mathf.RoundToInt(s*100);
            brightness=Mathf.RoundToInt(v*100);
            inkSource=rgb;
        }
        void StoreMix(Setup a,int rgb){
            if(inkZone==6){
                if((uint)markIndex>=a.Layers)return;
                a.marks[markIndex].rgb=rgb;
            }else a.Ink(inkZone,rgb+1);
            inkSource=rgb;
        }
        bool EditColourPad(float x,float y,float w,float h){
            if(!hueRail){
                hueRail=new Texture2D(360,1,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                for(int i=0;i<360;i++)hueRail.SetPixel(i,0,Color.HSVToRGB(i/359f,1,1));
                hueRail.Apply(false,true);
            }
            const float gap=18;
            Box(x,y,w,h,Color.HSVToRGB(hue/360f,1,1));
            Image(fadeRight,x,y,w,h,Color.white);
            Image(fadeUp,x,y,w,h,Color.black);
            Border(x,y,w,h,Snow(.245f));
            Photo(hueRail,x,y+h+gap,w,20,Color.white);
            bool change=false;
            var m=controls.pointer;
            if(!controls.withPad){
                bool sample=controls.press&&new Rect(x,y,w,h).Contains(m);
                if(sample&&!clicked){dragging=5601;clicked=true;}
                if(!clicked&&controls.press&&new Rect(x,y+h+gap-7,w,35).Contains(m)){dragging=5602;clicked=true;}
                if(dragging==5601){
                    saturation=Mathf.RoundToInt(Mathf.Clamp01((m.x-x)/w)*100);
                    brightness=Mathf.RoundToInt(Mathf.Clamp01(1-(m.y-y)/h)*100);change=true;
                }else if(dragging==5602){
                    hue=Mathf.RoundToInt(Mathf.Clamp01((m.x-x)/w)*360);change=true;
                }
            }
            float px=x+w*saturation*.01f,py=y+h*(1-brightness*.01f);
            Rim(px-11,py-11,22,22,11,Shade(.94f),3.6f);Rim(px-9,py-9,18,18,9,Snow(1),2.3f);
            float hx=x+w*hue/360;
            Rim(hx-5,y+h+gap-4,10,28,4,Shade(.94f),3.7f);Rim(hx-4,y+h+gap-3,8,26,3,Snow(1),2.4f);
            return change;
        }
        void MixPanel(Setup a){
            if(inkZone==6&&a.Layers==0){DeskChange(Desk.Layers);return;}
            if(inkZone==6){
                markIndex=Math.Min(markIndex,a.Layers-1);
                SectionTitle("贴花颜色   /   "+(markIndex+1).ToString("D2"),"VINYL INK",246);
            }else{
                int take=Choices(Bed-3,245,SpaceWork+6,44,TintZone,inkZone,out _);
                if(take>=0){inkZone=take;inkSource=-1;}
            }
            int rgb=inkZone==6?a.marks[markIndex].rgb:Finishes.RGB(a,inkZone);
            if(rgb!=inkSource)ReadMix(rgb);
            bool paint=EditColourPad(Bed+3,312,413,161);
            Panel(506,312,165,67,14,VFX.Hex(rgb));
            Rim(506,312,165,67,14,Snow(.26f));
            if(Button(506,388,165,48,"#"+rgb.ToString("X6"),false,true,18)){
                typeBuffer=rgb.ToString("X6");DeskChange(Desk.Code);return;
            }
            int space=Choices(503,448,171,44,InkDisplay,colourSpace,out _);
            if(space>=0)colourSpace=space;
            if(colourSpace==0){
                paint|=Dial(ref hue,"色相",522,0,360,"°",null,true,44);
                paint|=Dial(ref saturation,"饱和度",566,0,100,"%",null,true,44);
                paint|=Dial(ref brightness,"明度",610,0,100,"%",null,true,44);
            }else{
                int r=rgb>>16,g=(rgb>>8)&255,b=rgb&255;
                bool channels=Dial(ref r,"红",522,0,255,"",null,true,44);
                channels|=Dial(ref g,"绿",566,0,255,"",null,true,44);
                channels|=Dial(ref b,"蓝",610,0,255,"",null,true,44);
                if(channels){rgb=(r<<16)|(g<<8)|b;ReadMix(rgb);StoreMix(a,rgb);}
            }
            if(paint){rgb=WebColour(Color.HSVToRGB(hue/360f,saturation*.01f,brightness*.01f));StoreMix(a,rgb);}
            if(inkZone==0){
                Dial(ref a.flake,"金属颗粒",654,0,101,"",a.flake==0?"自动":(a.flake-1)+"%",true,43);
                Dial(ref a.clear,"漆面粗糙度",697,-35,35,"",a.clear.ToString("+0;-0;0"),true,43);
            }else if(inkZone==2){
                Word("轮圈表面",Bed+2,654,18,cloud);
                ChooseWheelFinish(a,687);
            }else{
                Word(inkZone==1?"辅助色也控制珠光的侧视色与基础条纹。":
                    inkZone==6?"颜色叠加在车漆上，透明度在图层内独立设定。":
                    inkZone==3?"保留刹车盘材质和热辉光，仅改变卡钳漆色。":
                    "仅对可喷涂的面板着色，保留玻璃、灯具和装饰件。",Bed+2,685,17.7f,cloud);
            }
            for(int i=0;i<10;i++){
                float x=Bed+30+i*60;
                int code=pilot.inkLibrary[i];
                bool pick=Hit(new Rect(x-25,749,50,48),out bool hot,false,code>0);
                Dot(x,773,18,code>0?VFX.Hex(code-1):Snow(.052f));
                Rim(x-19,754,38,38,19,Snow(hot?.84f:.231f),hot?2.7f:1);
                if(code==0){Box(x-6,772,12,1.5f,Snow(.24f));Box(x-.75f,767,1.5f,12,Snow(.24f));}
                if(pick){StoreMix(a,code-1);inkSource=-1;}
            }
            if(Button(Bed,819,188,51,"收藏颜色",false,true,19)){
                pilot.Remember(rgb);Save();Notice("颜色已加入车库色板",1.32f);
            }
            if(Button(269,819,192,51,"恢复默认",false,true,19)){
                if(inkZone==0)a.clear=a.flake=0;
                if(inkZone==2)a.rimFinish=0;
                if(inkZone<6)a.Ink(inkZone,0);else a.marks[markIndex].rgb=Finishes.RGB(a,1);
                inkSource=-1;
            }
            if(Button(471,819,201,51,"取消调色",false,true,19))BackDesk();
        }
        void TextPanel(Setup a){
            bool code=desk==Desk.Code;
            if(!code&&a.Layers==0){DeskChange(Desk.None);return;}
            if(!code)markIndex=Math.Min(markIndex,a.Layers-1);
            string keys=code?"0123456789ABCDEF":Mark.Alphabet;
            int length=code?6:Mark.Length;
            SectionTitle(code?"输入十六进制颜色":"输入车身文字",code?"HEX COLOUR":"LETTERING",242);
            Panel(Bed,307,SpaceWork,75,17,Shade(.403f));
            Type((code?"#":"")+typeBuffer+(Mathf.Sin(interfaceClock*6)>0?"│":""),Bed+19,309,553,69,26,porcelain,Face.Latin);
            int cols=code?4:9;
            float w=SpaceWork/cols,step=code?65:58;
            for(int i=0;i<keys.Length;i++){
                char ch=keys[i];
                if(Button(Bed+w*(i%cols),408+i/cols*step,w-5,step-6,ch==' '?"空格":ch.ToString(),false,true,ch==' '?16:20)){
                    if(code)EnterHex(ch);
                    else if(typeBuffer.Length<length)typeBuffer+=ch;
                }
            }
            if(Button(Bed,718,186,49,"清空",false,true,18))typeBuffer="";
            if(Button(269,718,189,49,"退格",false,typeBuffer.Length>0,18))typeBuffer=typeBuffer.Substring(0,typeBuffer.Length-1);
            if(Button(470,718,201,49,"粘贴",false,true,18)){
                if(code)PasteHex();else typeBuffer=Mark.Caption((NameClipboard??"").Trim());
            }
            if(code){
                if(controls.withPad)KeyHint(Bed,907,"A","输入字符或确定选项");
                else Word("支持键盘输入或粘贴六位色值，按回车预览",Bed,912,19,cloud);
                if(typeBuffer.Length==6)Panel(584,321,69,46,13,VFX.Hex(int.Parse(typeBuffer,NumberStyles.HexNumber,CultureInfo.InvariantCulture)));
            }
            if(Button(Bed,818,262,50,"取消",false,true,19,BackKey)){BackDesk();return;}
            if(Button(346,818,326,50,code?"预览颜色":"应用",true,code?typeBuffer.Length==6:!string.IsNullOrWhiteSpace(typeBuffer),19,
                code&&!controls.withPad?"ENTER":null)){
                if(code){SetHex();return;}
                else a.marks[markIndex].text=typeBuffer.Trim();
                BackDesk();
            }
        }
    }
}
