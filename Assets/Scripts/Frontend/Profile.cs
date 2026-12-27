using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        DriverCard outfit;
        DriverStudio fittingRoom;
        Keyboard textDevice;
        string entry,composition;
        int apparel,portrait;
        bool EditingName=>entry!=null;
        static readonly string[] portraitViews={"全身","半身","头盔"};
        const string characterGrid="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.-";
        void DriverLabel(string text,float x,float y,float w,float h,float size,Color color){
            Type(text,x,y,w,h,Mathf.Min(size,FitLabel(text,Mathf.CeilToInt(size),w-3,Face.Medium)),color,Face.Medium);
        }
        void OpenProfile(){
            outfit=pilot.card.Copy();apparel=0;portrait=1;
            fittingRoom=new DriverStudio(transform);
            display.root.SetActive(false);
            rig.field=null;rig.FocusCar(null);
            Change(Page.Profile,1);
        }
        void CloseProfile(bool save){
            if(EditingName){FinishName(false);return;}
            if(save){
                outfit.Validate();
                var previous=pilot.card;pilot.card=outfit.Copy();
                if(!pilot.Save()){pilot.card=previous;Notice(Pilot.ProfileNotice??"无法保存，请检查磁盘空间",4);return;}
            }
            EndProfileInput();fittingRoom.Dispose();fittingRoom=null;
            display.root.SetActive(true);
            director.Arrival();
            Change(Page.Home);
            if(save)Notice("已保存车手资料");
        }
        void DrawPilot(float dt){
            if(fittingRoom==null)return;
            fittingRoom.Show(rig.camera,dt,interfaceClock,outfit);
            rig.film.focalDistance=rig.camera.transform.position.z;
            rig.film.exposure=.977f;rig.film.aperture=.44f;
            rig.film.motion=0;rig.film.rain=0;rig.seeBehind=false;
            rig.Capture(Vector3.zero,Vector3.up);
        }
        void ChoosePortrait(int pos){
            portrait=pos;fittingRoom.scale=pos==0?0:pos==1?.55f:1;
        }
        void Garment(int section){
            apparel=section;ChoosePortrait(section==0?2:0);
        }
        void ProfileInput(float dt){
            if(EditingName){
                // While text entry owns WASD, Q/E and Backspace, keep pad
                // focus independent and respect the IME's confirmation.
                var k=Keyboard.current;
                if(k!=textDevice)BindProfileInput(k);
                if(!controls.withPad){
                    controls.navX=controls.navY=0;controls.focusStep=0;
                    bool composing=!string.IsNullOrEmpty(composition);
                    if(k!=null&&k.backspaceKey.wasPressedThisFrame&&!composing)EraseName();
                    controls.back=false;
                    if(k!=null&&k.escapeKey.wasPressedThisFrame&&!composing)FinishName(false);
                    else if(controls.accept&&!composing)FinishName(true);
                    controls.accept=false;
                }
                return;
            }
            if(controls.prev||controls.next){Garment(1-apparel);ResetUI(4+apparel);}
            if(controls.recenter)fittingRoom.turn=24;
            float dx=controls.rotate.x*dt*165;
            if(controls.pointer.x<1010&&controls.pointer.y<910){
                if(controls.drag)dx+=controls.movement.x*.31f;
                if(controls.wheel!=0)ChoosePortrait(Mathf.Clamp(portrait+(controls.wheel>0?1:-1),0,2));
            }
            fittingRoom.turn=Mathf.Repeat(fittingRoom.turn+dx,360);
            if(Mathf.Abs(controls.push)>.032f){
                fittingRoom.scale=Mathf.Clamp01(fittingRoom.scale+controls.push*dt*.883f);
                portrait=fittingRoom.scale<.265f?0:fittingRoom.scale>.776f?2:1;
            }
        }
        void BindProfileInput(Keyboard k){
            EndProfileInput();textDevice=k;
            if(k==null)return;
            k.onTextInput+=AddLetter;
            k.onIMECompositionChange+=ComposeName;
            k.SetIMEEnabled(true);
            var pos=Pixels(new Rect(625,392,1,1));
            k.SetIMECursorPosition(new Vector2(pos.x,pos.y));
        }
        void AddLetter(char c){
            if(!EditingName||char.IsControl(c))return;
            entry=DriverCard.Filter(entry+c);
        }
        void ComposeName(IMECompositionString s){composition=s.ToString();}
        void EraseName(){if(entry.Length>0)entry=entry.Substring(0,entry.Length-1);}
        void EndProfileInput(){
            if(textDevice!=null){
                textDevice.onTextInput-=AddLetter;
                textDevice.onIMECompositionChange-=ComposeName;
                if(textDevice.added)textDevice.SetIMEEnabled(false);
                textDevice=null;
            }
            composition="";
        }
        void EditName(){
            entry=outfit.name=="DRIVER"?"":outfit.name;
            BindProfileInput(Keyboard.current);
            ResetUI();inputEntry=Time.frameCount;
        }
        void FinishName(bool use){
            if(use&&entry.Trim().Length>0)outfit.name=entry.Trim();
            EndProfileInput();entry=null;ResetUI(1);inputEntry=Time.frameCount;
        }
        void ProfileKeyboard(){
            Panel(-edgeX,-edgeY,1920+2*edgeX,1080+2*edgeY,0,Shade(.68f));
            StudioPane(488,153,944,779,38,0,.97f);
            Letter("DRIVER ID",548,195,483,40,20,honey);
            DriverLabel("编辑车手名",546,231,452,67,36,frost);
            Type("中文最多六字，英文最多十二个字符",881,238,484,59,19,cloud,Face.Medium,Align.R);
            Panel(545,314,830,85,23,Shade(.37f));
            DriverLabel(entry+composition+(Mathf.Sin(interfaceClock*5)>0?"│":""),574,314,768,85,32,frost);
            for(int i=0;i<characterGrid.Length;i++){
                float x=546+i%10*84,y=433+i/10*79;
                if(Button(x,y,75,67,characterGrid[i].ToString(),false,true,24))AddLetter(characterGrid[i]);
            }
            if(Button(1218,670,158,67,"空格",false,true,19))AddLetter(' ');
            if(Button(546,784,147,70,"取消",false,true,21)){FinishName(false);return;}
            if(Button(707,784,147,70,"清空",false,true,21))entry="";
            if(Button(868,784,147,70,"删除",false,true,21))EraseName();
            if(Button(1043,784,331,70,"确定",true,entry.Trim().Length>0,22))FinishName(true);
        }
        void ChooseDye(string title,float y,ref int channel){
            DriverLabel(title,1088,y,310,38,21,porcelain);
            Type(DriverCard.PaintNames[channel],1484,y,318,38,19,cloud,Face.Medium,Align.R);
            for(int i=0;i<DriverCard.Count;i++){
                float x=1109+44.75f*i;
                bool on=i==channel;
                bool tap=Hit(new Rect(x-22,y+45,44,50),out bool hot);
                float h=Hover(hot,tap);
                if(tap)channel=i;
                if(h>.01f||on)Dot(x,y+70,on?21:20,A(on?frost:honey,on?1:h));
                Dot(x,y+70,19,nightInk);
                Dot(x,y+70,16.6f+1.09f*h,DriverCard.Paint(i));
                Dot(x-4,y+65,7.7f,Snow(.12f));
            }
        }
        void ProfileScreen(){
            if(outfit==null||fittingRoom==null)return;
            if(EditingName){ProfileKeyboard();return;}
            Chrome("车手资料","DRIVER STUDIO");
            if(page!=Page.Profile)return;
            StudioPane(1028,95,838,872,38,0,.913f);
            Letter("DRIVER ID",1085,129,376,35,17,honey);
            Letter("RACE NO.",1536,129,272,35,17,honey);
            bool namePress=Hit(new Rect(1085,181,424,75),out bool nameFocus);
            float k=Hover(nameFocus,namePress);
            Panel(1085,181,424,75,22,Color.Lerp(new Color(.24f,.291f,.36f,.546f),new Color(.284f,.381f,.489f,.836f),k));
            Rim(1085,181,424,75,22,Snow(.095f+.35f*k));
            DriverLabel(outfit.name,1111,181,291,75,24,frost);
            Type("编辑",1414,181,73,75,17.5f,pearl,Face.Medium,Align.C);
            if(namePress){EditName();return;}
            if(Button(1534,181,72,75,"−",false,true,26))outfit.number=Roll(outfit.number,-1,100);
            Digits(outfit.number.ToString("D2"),1606,181,124,75,41,frost,Align.C);
            if(Button(1731,181,72,75,"+",false,true,25))outfit.number=Roll(outfit.number,1,100);
            if(Tab(1085,293,352,63,"头盔与面罩",apparel==0))Garment(0);
            if(Tab(1450,293,352,63,"赛车服与手套",apparel==1))Garment(1);
            if(apparel==0){
                int d=Cycle(1085,394,717,68,"头盔图案",DriverCard.Artwork[outfit.decoration]);
                if(d!=0)outfit.decoration=Roll(outfit.decoration,d,DriverCard.Artwork.Length);
                ChooseDye("主色",484,ref outfit.helmet);
                ChooseDye("图案配色",601,ref outfit.ink);
                d=Cycle(1085,727,717,68,"面罩镀膜",DriverCard.LensNames[outfit.visor]);
                if(d!=0)outfit.visor=Roll(outfit.visor,d,DriverCard.LensNames.Length);
            }else{
                ChooseDye("赛车服",390,ref outfit.overall);
                ChooseDye("接缝和包边",522,ref outfit.seams);
                ChooseDye("手套",655,ref outfit.gloves);
                Type("头盔图案配色也用于衣领、袖口和手套饰条",1088,775,718,42,18,cloud);
            }
            Box(1085,836,717,1,Snow(.152f));
            if(Button(1085,866,244,68,"撤销更改",false,!pilot.card.Same(outfit),21))outfit=pilot.card.Copy();
            if(Button(1345,866,458,68,"保存资料",true,true,22)){CloseProfile(true);return;}
            Image(fadeUp,-edgeX,764,1040+edgeX,310+edgeY,Shade(.72f));
            StudioPane(107,878,833,87,38,0,.807f);
            for(int i=0;i<3;i++)if(Tab(122+i*190,891,183,60,portraitViews[i],i==portrait,19))ChoosePortrait(i);
            bool rear=Mathf.Cos(fittingRoom.turn*Mathf.Deg2Rad)<0;
            if(Button(709,891,211,60,rear?"查看正面":"查看背面",false,true,19))fittingRoom.turn=rear?12:178;
            KeyHint(288,1013,controls.withPad?"RS":"拖动","旋转",72);
            KeyHint(542,1013,controls.withPad?"LT / RT":"滚轮","缩放",102);
            KeyHint(823,1013,controls.withPad?"LB / RB":"Q / E","切换分类",108);
        }
    }
}

