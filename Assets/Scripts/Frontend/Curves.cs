using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // The driving instruments stay on their own layout and type styles.
        bool Lounge=>drawn!=Page.Run&&drawn!=Page.Playback&&drawn!=Page.Photo;
        static readonly Color enamel=VFX.Hex(0x101c34),aluminium=VFX.Hex(0x91b8d6),
            polar=VFX.Hex(0xc3e9ff),carbon=VFX.Hex(0x080f20);
        readonly RenderTexture[] panelSamples=new RenderTexture[2];

        void Rounded(Texture image,float x,float y,float w,float h,float r,Color col,float stroke=0){
            if(image==null||col.a<=.001f||w<=0||h<=0)return;
            GUI.color=Color.white;
            GUI.DrawTexture(Pixels(new Rect(x,y,w,h)),image,ScaleMode.StretchToFill,true,0,
                A(col,opacity).linear,stroke>0?Mathf.Max(1,stroke*unit):0,Mathf.Min(Mathf.Min(w,h)*.5f,r)*unit);
        }
        void Rim(float x,float y,float w,float h,float radius,Color color,float weight=1)
            =>Rounded(Texture2D.whiteTexture,x,y,w,h,radius,color,weight);
        void ReleaseCurves(){
            RetirePrize();VFX.Drop(galleryMask);
            for(int j=0;j<panelSamples.Length;j++)VFX.Release(ref panelSamples[j]);
        }
        // Crop a small region of the already diffused scene. IMGUI's rounded
        // texture overload cannot take UVs. Two small persistent targets cover
        // the main panel and the optional tuning data strip without readback.
        void StudioPane(float x,float y,float w,float h,float r=32,int lens=0,float strength=.87f){
            if(w<=0||h<=0)return;
            var source=drawn==Page.Home||drawn==Page.Confirm&&confirmFrom==Page.Home?harbour?.Glass.Blur:materialGlass?.Blur;
            r=Mathf.Min(r,h<=90?14:20);
            Panel(x-2,y+4,w+4,h+2,r+2,A(Color.black,.142f));
            if(lens>=0&&source){
                var rect=Pixels(new Rect(x,y,w,h));
                ref RenderTexture t=ref panelSamples[lens];
                if(!t)t=VFX.Target(lens==0?392:321,lens==0?202:68,0,"Menu diffusion",true);
                var saved=RenderTexture.active;
                UnityEngine.Graphics.Blit(source,t,new Vector2(rect.width/Screen.width,rect.height/Screen.height),
                    new Vector2(rect.x/Screen.width,1-rect.yMax/Screen.height));
                RenderTexture.active=saved;
                Rounded(t,x,y,w,h,r,new Color(.46f,.533f,.654f,.998f));
            }
            Panel(x,y,w,h,r,A(carbon,strength));
            Rounded(fadeDown,x,y,w,h,r,Snow(.037f));
            Rim(x,y,w,h,r,Snow(.126f));
        }
        void SoftRow(float x,float y,float w,float h,float focus,bool cut=false){
            if(focus>.001f){
                float r=Mathf.Min(12,h*.214f);
                Panel(x,y+2,w,h-4,r,Snow(.141f*focus));
                Rim(x,y+2,w,h-4,r,Snow(.49f*focus));
            }
            if(!cut)Box(x+19,y+h-.6f,w-38,1,Snow(.092f*(1-focus)));
        }
        void MenuButton(float x,float y,float w,float h,string label,int size,bool primary,bool enabled,float hover,bool pointer,string key){
            float r=Mathf.Min(14,h*.226f);
            if(primary&&enabled){
                Panel(x,y+3,w,h,r,Shade(.28f));
                Panel(x,y,w,h,r,Color.Lerp(porcelain,Color.white,hover));
                Rim(x-4,y-4,w+8,h+8,r+4,Snow(.71f*hover),1.5f);
            }else{
                Panel(x,y,w,h,r,enabled?Color.Lerp(A(enamel,.925f),VFX.Hex(0x263858),hover):A(smoke,.522f));
                Rim(x,y,w,h,r,Snow(enabled?.208f+.555f*hover:.044f));
            }
            var text=enabled?primary?enamel:porcelain:slate;
            if(pointer){
                float arrow=Mathf.Min(h*.51f,33);
                LocationGlyph(33,x+w-h*.55f+hover*3,y+h*.5f,arrow,Color.Lerp(text,stationRed,hover));
            }
            ButtonCaption(x,y,w,h,label,size,text,primary?Face.DisplayCN:Face.Medium,primary,pointer,key);
        }
        void MenuTab(float x,float y,float w,float h,string label,bool chosen,int size,float u,float z){
            float gap=w>170?5:2,m=h>=68?6:5;
            x+=gap;w-=gap*2;y+=m;h-=2*m;
            float r=Mathf.Min(11,h*.24f);
            if(u>.001f)Panel(x,y,w,h,r,Snow(.139f*u));
            if(z>.001f)Panel(x,y,w,h,r,A(porcelain,z));
            if(u>.001f)Rim(x,y,w,h,r,Snow(.63f*u));
            Type(label,x,y-.5f,w,h,size,Color.Lerp(Color.Lerp(mistGrey,frost,u),enamel,z),chosen?Face.DisplayCN:Face.Medium,Align.C);
        }
        void CourseName(string label,float x,float y,float w,float h,int size,Color colour){
            float scale=FitLabel(label,size,w-9,Face.Light);
            LightType(label,x+1,y+2,w,h,scale,Shade(.51f));
            LightType(label,x,y,w,h,scale,colour);
        }
        void Timing(string s,float x,float y,float w,float h,float size,Color c,Align align=Align.L)
            =>Type(s,x,y,w,h,size,c,Face.Timing,align);
        void DisplayCN(string s,float x,float y,float w,float h,float size,Color c,Align align=Align.L)
            =>Type(s,x,y,w,h,size,c,Face.DisplayCN,align);
    }
}
