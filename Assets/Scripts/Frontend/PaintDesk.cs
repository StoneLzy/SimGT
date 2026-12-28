using System;
using System.Globalization;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        enum Desk{None,Mix,Layers,Add,Letters,Library,Code}
        Desk desk;
        static readonly string[] TintZone={"车身","辅助色","轮圈","卡钳","机盖","车顶"};
        static readonly string[] InkDisplay={"HSV","RGB"};
        int inkZone,inkSource=-1,hue,saturation,brightness,colourSpace;
        string typeBuffer="";
        Texture2D hueRail;
        bool MarkEdition=>desk==Desk.Add||desk==Desk.Layers||desk==Desk.Letters||
            (desk==Desk.Mix||desk==Desk.Code)&&inkZone==6;
        bool FocusCanvas=>page==Page.Parts&&MarkEdition&&flatSheet;
        void DeskChange(Desk target){
            desk=target;inkSource=-1;lastPreview=suggestion=null;inputEntry=Time.frameCount;
            if(target==Desk.None)flatSheet=false;
            dragging=-1;workClock=interfaceClock;
            selected=6+partTab;keyboard=controls.withPad;
        }
        void OpenSwatches(int zone){inkZone=zone;DeskChange(Desk.Mix);}
        void BackDesk(){
            if(desk==Desk.Code)DeskChange(Desk.Mix);
            else if(desk==Desk.Letters||desk==Desk.Add||desk==Desk.Mix&&inkZone==6)DeskChange(Desk.Layers);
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
            Image(hueRail,x,y+h+gap,w,20,Color.white);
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
            }else{
                Word(inkZone==1?"辅助色也控制珠光的侧视色与基础条纹。":
                    inkZone==6?"颜色叠加在车漆上，透明度在图层内独立设定。":
                    inkZone==3?"保留刹车盘材质和热辉光，仅改变卡钳漆色。":
                    inkZone==2?"轮圈使用带有清漆高光的喷粉表面。":"仅对可喷涂的面板着色，保留玻璃、灯具和装饰件。",Bed+2,685,17.7f,cloud);
            }
            for(int i=0;i<10;i++){
                float x=Bed+30+i*60;
                int code=pilot.inkLibrary[i];
                bool pick=Hit(new Rect(x-25,749,50,48),out bool hot,false,code>0);
                Dot(x,773,18,code>0?VFX.Hex(code-1):Snow(.052f));
                Rim(x-19,754,38,38,19,Snow(hot?.84f:.231f),hot?2.7f:1);
                if(pick){StoreMix(a,code-1);inkSource=-1;}
            }
            if(Button(Bed,819,188,51,"收藏颜色",false,true,19)){
                pilot.Remember(rgb);Save();Notice("颜色已加入车库色板",1.32f);
            }
            if(Button(269,819,192,51,"恢复默认",false,true,19)){
                if(inkZone==0)a.clear=a.flake=0;
                if(inkZone<6)a.Ink(inkZone,0);else a.marks[markIndex].rgb=Finishes.RGB(a,1);
                inkSource=-1;
            }
            if(Button(471,819,201,51,"完成调色",true,true,19))BackDesk();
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
                    if(typeBuffer.Length<length)typeBuffer+=ch;
                    else if(code)typeBuffer=ch.ToString();
                }
            }
            if(Button(Bed,718,186,49,"清空",false,true,18))typeBuffer="";
            if(Button(269,718,189,49,"退格",false,typeBuffer.Length>0,18))typeBuffer=typeBuffer.Substring(0,typeBuffer.Length-1);
            if(Button(470,718,201,49,"粘贴",false,true,18)){
                string input=(GUIUtility.systemCopyBuffer??"").Trim();
                if(!code)typeBuffer=Mark.Caption(input);
                else if(input.TrimStart('#').Length==6&&int.TryParse(input.TrimStart('#'),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out int copy))typeBuffer=copy.ToString("X6");
                else Notice("请输入六位色值",1.3f);
            }
            if(Button(Bed,818,262,50,"取消",false,true,19))BackDesk();
            if(Button(346,818,326,50,"应用",true,code?typeBuffer.Length==6:!string.IsNullOrWhiteSpace(typeBuffer),19)){
                if(code)StoreMix(a,int.Parse(typeBuffer,NumberStyles.HexNumber,CultureInfo.InvariantCulture));
                else a.marks[markIndex].text=typeBuffer.Trim();
                BackDesk();
            }
        }
    }
}
