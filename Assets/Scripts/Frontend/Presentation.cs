using System;
using UnityEngine;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        const int MAX_UI=320;
        struct Attention {
            public float hovered,chosen,click,fill;
            public bool ready;
        }
        readonly Attention[] attention=new Attention[MAX_UI];
        float opacity=1,interfaceClock,pageAge,uiDt;
        LensGlass materialGlass;
        static readonly Color nightInk=VFX.Hex(0x0d1119),porcelain=VFX.Hex(0xfafaf8),honey=VFX.Hex(0xf6d395),
            smokeBlue=VFX.Hex(0x1b2533),mistGrey=VFX.Hex(0xd1d8df);
        static bool LightMenu(Page p)=>p==Page.Run||p==Page.Busy||p==Page.Playback||p==Page.Photo;
        void Reorient(){
            Array.Clear(attention,0,attention.Length);
            pageAge=0;
        }
        void PresentationClock(float delta){
            uiDt=Mathf.Min(.062f,delta);
            pageAge+=uiDt;interfaceClock+=uiDt;
            if(!materialGlass){
                materialGlass=rig.camera.gameObject.AddComponent<LensGlass>();
                materialGlass.enabled=false;
                panelCamera=rig.camera.gameObject.AddComponent<PanelOutput>();
            }
            PanelOutput.PrepareSignal();
            bool hdr=PanelOutput.UsesHDR;
            bool composite=hdr||PanelOutput.NeedsSDR(pilot.sdrBrightness);
            panelCamera.enabled=composite;
            if(calibrating&&(!hdr||page!=Page.Setup))CloseCalibration(false);
            int menuPaper=hdr?MenuWhite:100;
            harbour?.Range(composite,menuPaper);
            if(hdr){
                if(!panelTransfer)panelTransfer=VFX.Paint("PanelOutput");
                panelCamera.transfer=panelTransfer;panelCamera.lens=rig.film;
                bool hud=page==Page.Run||page==Page.Playback||page==Page.Finish&&!resultBoard;
                panelCamera.paper=hud?HUDWhite:menuPaper;
                rig.film.preferredScene=rig.film.displayRange==2?pilot.hdrHighScene:pilot.hdrAutoScene;
                rig.film.preferredPeak=rig.film.displayRange==2?pilot.hdrHighPeak:pilot.hdrAutoPeak;
            }else rig.film.preferredPeak=0;
            bool show=!LightMenu(page)&&!(page==Page.Finish&&!resultBoard)&&page!=Page.Home&&!(page==Page.Confirm&&confirmFrom==Page.Home);
            bool frame=page==Page.Garage||page==Page.Dealer||page==Page.Parts||page==Page.Showcase;
            materialGlass.enabled=show;
            materialGlass.frames=frame||page==Page.Confirm&&!InEvent;
            materialGlass.dim=page==Page.Confirm?.897f*EaseOut(pageAge/.23f):page==Page.Pause?.38f*EaseOut(pageAge/.29f):0;
            if(show)materialGlass.Step(uiDt);
        }
        float Reveal(float delay=0,float duration=.355f)=>EaseOut((pageAge-delay)/duration);
        float Glide(float delay=0,float duration=.355f)=>Smooth01((pageAge-delay)/duration);
        void Entrance(){
            opacity=1;
            if(page==Page.Home||page==Page.Busy||page==Page.Run||page==Page.Photo)return;
            float k=1-Reveal(0,.336f);
            opacity=Reveal(0,.227f);
            bool prompt=page==Page.Confirm;
            float dy=page==Page.Playback?39:page==Page.Pause?15:prompt?29:0;
            float dx=page==Page.Dealer||page==Page.Garage||page==Page.Parts||page==Page.Setup?-26:0;
            var pivot=new Vector2(Screen.width*.5f,Screen.height*.5f);
            if(prompt)GUIUtility.ScaleAroundPivot(Vector2.one*(1-.047f*k),pivot);
            GUI.matrix=Matrix4x4.Translate(new Vector3(unit*dx*k,unit*dy*k,0))*GUI.matrix;
        }
        void Push(float dx,float dy=0)=>GUI.matrix=Matrix4x4.Translate(new Vector3(unit*dx,unit*dy,0))*GUI.matrix;
        float Hover(bool on,bool tapped=false){
            int i=elements.Count-1;
            if(i<0||i>=MAX_UI)return on?1:0;
            ref var t=ref attention[i];
            t.hovered=Mathf.MoveTowards(t.hovered,on?1:0,uiDt*(on?8.41f:6.73f));
            t.click=tapped?1:Mathf.Max(0,t.click-uiDt*8);
            return Smooth01(t.hovered);
        }
        float Held(bool on){
            int i=elements.Count-1;
            if(i<0||i>=MAX_UI)return on?1:0;
            ref var t=ref attention[i];
            t.chosen=Mathf.MoveTowards(t.chosen,on?1:0,uiDt*5.91f);
            return Smooth01(t.chosen);
        }
        float Slew(float value,float speed=18.5f){
            int i=elements.Count-1;
            if(i<0||i>=MAX_UI)return value;
            ref var t=ref attention[i];
            if(!t.ready){t.ready=true;t.fill=value;return value;}
            t.fill=Mathf.Lerp(t.fill,value,1-Mathf.Exp(-uiDt*speed));
            return t.fill;
        }
        void Frost(float x,float y,float w,float h,Color tint,float clarity=.881f){
            var texture=drawn==Page.Home||drawn==Page.Confirm&&confirmFrom==Page.Home?harbour?.Glass.Blur:materialGlass?.Blur;
            if(texture&&clarity>.001f&&w>0&&h>0){
                var r=Pixels(new Rect(x,y,w,h));
                var uv=new Rect(r.x/Screen.width,1-r.yMax/Screen.height,r.width/Screen.width,r.height/Screen.height);
                GUI.color=new Color(.238f,.301f,.389f,clarity*opacity);
                GUI.DrawTextureWithTexCoords(r,texture,uv);
            }
            Box(x,y,w,h,tint);
        }
        void Letter(string s,float x,float y,float w,float h,float size,Color c,Align align=Align.L)
            =>Type(s,x,y,w,h,size,c,Face.Inter,align);
        void Title(string s,float x,float y,float w,float h,float size,Color c,Align align=Align.L)
            =>Type(s,x,y,w,h,size,c,Face.Headline,align);
        void LightType(string s,float x,float y,float w,float h,float size,Color c,Align align=Align.L)
            =>Type(s,x,y,w,h,size,c,Face.Light,align);
        void DropType(string s,float x,float y,float w,float h,float size,Color col,Face f=Face.CN,Align a=Align.L){
            Type(s,x,y+2,w,h,size,A(Color.black,.96f*col.a),f,a);
            Type(s,x,y,w,h,size,col,f,a);
        }
        float Measure(string label,int size,Face f=Face.Inter){
            int pixels=Mathf.Max(7,Mathf.RoundToInt(size*unit));
            if(UseMenuGlyphs(f)&&menuGlyphs.Layout(label,f,pixels,out float width))return width/unit;
            face.font=fonts[(int)f];face.fontSize=pixels;
            caption.text=label;
            return face.CalcSize(caption).x/unit;
        }
        float FitLabel(string label,int size,float space,Face f=Face.Inter)
            =>Mathf.Min(1,space/Mathf.Max(1,Measure(label,size,f)))*size;
        void Swatch(int key,float x,float y,float radius,float focus,float active,Color c){
            float r=radius+focus*1.7f;
            Image(pool,x-r*1.34f,y-r*1.1f,2.68f*r,2.7f*r,Shade(.87f));
            Dot(x,y,r,c);
            Stamp("Finish",x,y,r*2,frost);
            Stamp("Hair",x,y,2.035f*r,Snow(.286f));
            if(active+focus>.001f){
                Stamp("Circle",x,y,2*r+9,Snow(Mathf.Max(active,.777f*focus)));
                Stamp("Sweep",x,y,2*r+18,Snow(active),interfaceClock*66);
            }
        }
    }
}
