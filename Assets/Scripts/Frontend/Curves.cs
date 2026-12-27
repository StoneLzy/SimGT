using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // The driving instruments stay on their own layout and type styles.
        bool Lounge=>drawn!=Page.Run&&drawn!=Page.Playback&&drawn!=Page.Photo;
        static readonly Color enamel=VFX.Hex(0x101924),aluminium=VFX.Hex(0x91b8d6),
            polar=VFX.Hex(0xc3e9ff),carbon=VFX.Hex(0x0a111c);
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
            for(int j=0;j<panelSamples.Length;j++)VFX.Release(ref panelSamples[j]);
        }
        // Crop a small region of the already diffused scene. IMGUI's rounded
        // texture overload cannot take UVs. Two small persistent targets cover
        // the main panel and the optional tuning data strip without readback.
        void StudioPane(float x,float y,float w,float h,float r=32,int lens=0,float strength=.87f){
            if(w<=0||h<=0)return;
            var source=drawn==Page.Home||drawn==Page.Confirm&&confirmFrom==Page.Home?harbour?.Glass.Blur:materialGlass?.Blur;
            for(int i=1;i<=4;i++){
                float d=i*i*.93f;
                Panel(x-d*.55f,y+d*.28f,w+d*1.1f,h+d*.86f,r+d*.54f,A(Color.black,.103f-.013f*i));
            }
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
            Rounded(fadeDown,x,y,w,h,r,A(aluminium,.043f));
            Rounded(fadeRight,x,y,w,h,r,A(smokeBlue,.089f));
            Rounded(fadeDown,x,y,w,h,r,Snow(.177f),1.12f);
            Rim(x,y,w,h,r,Snow(.049f));
        }
        void SoftRow(float x,float y,float w,float h,float focus,bool cut=false){
            if(focus>.001f){
                Panel(x,y+2,w,h-4,Mathf.Min(19,h*.37f),A(aluminium,.161f*focus));
                Rim(x,y+2,w,h-4,Mathf.Min(19,h*.37f),A(polar,.31f*focus));
            }
            if(!cut)Box(x+19,y+h-.6f,w-38,1,Snow(.092f*(1-focus)));
        }
        void MenuButton(float x,float y,float w,float h,string label,int size,bool primary,bool enabled,float hover,bool pointer){
            float r=h*(h<50?.362f:.48f);
            if(primary&&enabled){
                Panel(x,y+5,w,h,r,Shade(.49f));
                Panel(x,y,w,h,r,Color.Lerp(VFX.Hex(0xe6eff7),porcelain,hover));
                Rounded(fadeDown,x,y,w,h,r,Snow(.739f));
                Rim(x-4,y-4,w+8,h+8,r+4,Snow(.52f*hover),1.44f);
            }else{
                Panel(x,y+2,w,h,r,Shade(.24f));
                Panel(x,y,w,h,r,enabled?Color.Lerp(A(smokeBlue,.94f),VFX.Hex(0x405569),hover):A(smoke,.52f));
                Rounded(fadeDown,x,y,w,h,r,A(aluminium,enabled?.079f:.036f));
                Rim(x,y,w,h,r,Snow(enabled?.117f+.365f*hover:.046f));
            }
            var text=enabled?primary?enamel:porcelain:slate;
            if(pointer){
                float rad=Mathf.Min(h*.306f,22),u=x+w-h*.526f;
                Dot(u,y+h*.5f,rad,primary&&enabled?A(smokeBlue,.088f+.096f*hover):Snow(.066f));
                Stamp("East",u+hover*2,y+h*.5f,rad*1.23f,text);
            }
            Type(label,x-(pointer?12:0),y-.8f,w,h,size,text,primary?Face.DisplayCN:Face.Medium,Align.C);
        }
        void MenuTab(float x,float y,float w,float h,string label,bool chosen,int size,float u,float z){
            float gap=w>170?6:1.7f,m=h>=68?6:5;
            x+=gap;w-=gap*2;y+=m;h-=2*m;
            float r=h*.5f;
            Panel(x,y,w,h,r,A(aluminium,.108f*u));
            if(z>.001f){
                Panel(x,y+2,w,h,r,Shade(.183f*z));
                Panel(x,y,w,h,r,A(porcelain,z));
            }
            Rim(x,y,w,h,r,Snow(.178f*u+.19f*z));
            Type(label,x,y-.5f,w,h,size,Color.Lerp(Color.Lerp(mistGrey,frost,u),enamel,z),chosen?Face.DisplayCN:Face.Medium,Align.C);
        }
        void CourseName(string label,float x,float y,float w,float h,int size,Color colour){
            float scale=FitLabel(label,size,w-9,Face.Parade);
            Type(label,x+1,y+3,w,h,scale,Shade(.55f),Face.Parade);
            Type(label,x,y,w,h,scale,colour,Face.Parade);
        }
        void Timing(string s,float x,float y,float w,float h,float size,Color c,Align align=Align.L)
            =>Type(s,x,y,w,h,size,c,Face.Timing,align);
        void DisplayCN(string s,float x,float y,float w,float h,float size,Color c,Align align=Align.L)
            =>Type(s,x,y,w,h,size,c,Face.DisplayCN,align);
    }
}
