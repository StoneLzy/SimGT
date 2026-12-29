using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void Brand(float x,float y,float scale=1){
            Image(Motif("SimGT"),x,y+scale,151*scale,38.14737f*scale,Color.white);
        }
        void Chrome(string title=null,string section=null,bool close=true){
            bool shop=page==Page.World||page==Page.Region||page==Page.Profile||page==Page.Grid||page==Page.Dealer||page==Page.Garage||page==Page.Parts||page==Page.Races||page==Page.Archive||page==Page.Cup||page==Page.Setup||page==Page.Credits;
            shop|=page==Page.Career||page==Page.Academy||page==Page.Guides;
            float left=-edgeX,top=-edgeY,width=1920+edgeX*2;
            Image(fadeDown,left,top,width,shop?153+edgeY:174+edgeY,A(carbon,shop?.89f:.76f));
            Image(fadeUp,left,938,width,142+edgeY,A(carbon,.805f));
            float v=shop?43:57;
            Brand(71,v-20,.93f);
            if(title!=null){
                Box(246,v-13,1.14f,26,Snow(.272f));
                DisplayCN(title,277,v-25,373,50,25.5f,frost);
            }
            if(section!=null)Timing(section,668,v-23,1181,46,17.6f,Snow(.87f),Align.R);

            if(close){

                bool tap=Hit(new Rect(64,997,166,64),out bool hot);
                float k=Hover(hot,tap);
                if(k>0)Panel(64,1006,130,47,11,Snow(.126f*k));
                KeyHint(76,1013,controls.withPad?"B":"ESC","返回",53);
                if(tap)Back();
            }
        }
        void Foot(bool orbit=false){
            if(orbit){
                KeyHint(1161,1013,controls.withPad?"RS":"拖动","旋转车辆",60);
                KeyHint(1395,1013,controls.withPad?"LT RT":"滚轮","镜头缩放",76);
                KeyHint(1629,1013,controls.withPad?"Y":"C",rotate?"暂停旋转":"自动旋转",51);
            }else{
                KeyHint(1377,1013,controls.withPad?"D-PAD":"W A S D","选择或调整",94);
                KeyHint(1654,1013,controls.withPad?"A":"ENTER","确认",85);
            }
        }
        void Backdrop(float span=820){
            Image(fadeRight,-edgeX,-edgeY,span+edgeX,1080+edgeY*2,Shade(.97f));
            Image(fadeRight,-edgeX,-edgeY,span*1.19f+edgeX,1080+edgeY*2,Shade(.73f));
            Image(fadeUp,-edgeX,637,1920+edgeX*2,443+edgeY,Shade(.525f));
        }
        void BrandCar(Model m,float x,float y){
            Box(x,y+5,31,5,acid);
            Latin(m.make+"    /    "+m.year,x+49,y-6,22,frost);
        }
        void TileStat(float x,float y,string name,string number,string suffix,float width=154){
            Word(name,x,y,18,cloud);
            Type(number,x,y+23,width-49,54,43,frost,Face.Tall);
            float n=number.Length;
            float u=suffix=="kg"&&n>=4?87:suffix=="PS"?70:68;
            Latin(suffix,x+u,y+48,17,slate);
        }
        void Icon(int index,float x,float y,Color c,float s=1){
            void L(float a,float b,float d,float e)=>Line(x+a*s,y+b*s,x+d*s,y+e*s,2.72f*s,c);
            if(index==0){
                L(0,13,19,2);L(19,2,38,13);L(3,15,3,35);L(35,15,35,35);
                for(int j=0;j<3;j++)L(10,17+j*7,28,17+j*7);
            }else if(index==1){
                for(int j=0;j<3;j++){
                    int t=j==1?24:9+j*2,b=6+j*12;
                    L(1,b,t-4,b);L(t+5,b,36,b);Border(x+(t-3)*s,y+(b-3)*s,s*7,s*7,c,2*s);
                }
            }else if(index==2){
                L(2,36,8,2);L(8,2,39,2);L(4,20,35,20);L(35,20,39,2);
                for(int j=0;j<4;j++)for(int k=0;k<2;k++)if((j+k)%2==0)Box(x+(7+j*7.4f-1.8f*k)*s,y+(3+k*8.5f)*s,7.4f*s,8.5f*s,c);
            }else if(index==3){
                for(int j=0;j<3;j++){
                    float h=new[]{14,30,21}[j];
                    Border(x+j*13*s,y+(34-h)*s,8*s,h*s,c,2.57f*s);
                }
            }else{
                for(int j=0;j<8;j++){
                    float t=j*.785398f,a=Mathf.Sin(t),b=Mathf.Cos(t);
                    L(19+12*a,18+12*b,19+17*a,18+17*b);
                    float u=t+.785398f;L(19+12*a,18+12*b,19+12*Mathf.Sin(u),18+12*Mathf.Cos(u));
                }
                Dot(x+19*s,y+18*s,4.87f*s,c);
            }
        }
        bool darkRoom,priorLampState;
        void SetDarkRoom(bool dark){
            if(darkRoom==dark)return;
            darkRoom=dark;
            if(dark)priorLampState=display.LowBeam;
            if(display.LowBeam!=(dark||priorLampState))display.ToggleLights();
            if(!dark)rig.RoomLights(false);
        }
        void ToggleDisplayLamps(){
            display.ToggleLights();sound.Cue(ClubCue.Relay);
        }
        void StudioScreen(){
            if(hidden)return;
            Chrome("全景赏车",Current.make+"     "+Current.name.ToUpperInvariant()+"    /    "+Current.year);
            KeyHint(295,1013,controls.withPad?"↓":"H","隐藏界面",50);
            KeyHint(508,1013,controls.withPad?"X":"R","展厅照明",49);
            KeyHint(726,1013,controls.withPad?"L3 + Y":"L","近光灯",controls.withPad?88:49);
            if(Button(1024,893,198,58,darkRoom?"恢复展厅灯":"关灯赏车",darkRoom,shortcut:controls.withPad?"X":"R"))SetDarkRoom(!darkRoom);
            if(Button(1242,893,198,58,display.LowBeam?"关闭近光灯":"开启近光灯",shortcut:controls.withPad?"L3 + Y":"L"))ToggleDisplayLamps();
            if(Button(1460,893,173,58,"前方视角")){
                director.azimuth=37;director.elevation=9.5f;director.radius=7.46f;rotate=false;
            }
            if(Button(1653,893,179,58,"后方视角")){
                director.azimuth=143;director.elevation=11.8f;director.radius=7.69f;rotate=false;
            }
            Foot(true);
        }
        void PromptScreen(){
            if(discard!=null){LeavePanel();return;}
            Box(-edgeX-110,-edgeY-121,2140+edgeX*2,1337+edgeY*2,Shade(.679f));
            float x=529,y=365,w=862,h=350;
            Image(pool,x-176,y-140,w+352,h+280,Shade(.84f));
            StudioPane(x,y,w,h,35,0,.93f);
            // Dynamic cup names may include characters outside the subset
            // used by large menu headings. Use the complete medium face.
            Type(question,x+58,y+44,w-116,62,FitLabel(question,34,w-118,Face.Medium),frost,Face.Medium);
            Type(details,x+58,y+115,w-116,54,FitLabel(details,22,w-118,Face.CN),mistGrey);
            Box(x+58,y+199,(w-116)*Reveal(.024f,.287f),1,Snow(.15f));
            if(Button(x+58,y+234,359,66,"取消",shortcut:BackKey)){Back();return;}
            if(Button(x+442,y+234,362,66,yesText,true))agreement?.Invoke();
        }
    }
}
