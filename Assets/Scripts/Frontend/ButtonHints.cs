using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Enter starts the session on event setup pages. It must never be
        // advertised as confirmation for a purchase or an option there.
        bool LaunchPage=>page==Page.Races||page==Page.Grid||page==Page.Career&&!trainingOpen;
        string ConfirmKey=>controls.withPad?"A":LaunchPage?"SPACE":"ENTER";
        string LaunchKey=>controls.withPad?"X":"ENTER";
        string DriverKey=>controls.withPad?"Y":"C";
        string BackKey=>controls.withPad?"B":"ESC";
        string PhotoKey=>controls.withPad?"VIEW":pilot.photoShortcut>=0&&pilot.photoShortcut<Actions.PhotoOff?
            Actions.PhotoLabels[pilot.photoShortcut]:null;
        // Text-entry screens handle Enter themselves, even while a
        // different key on the on-screen keyboard has controller focus.
        bool FocusConfirmation=>keyboard&&(controls.withPad||
            !(page==Page.Profile&&(EditingName||plateOpen)||page==Page.Parts&&desk==Desk.Code));
        bool FaceKey(string key)=>controls.withPad&&(key=="A"||key=="B"||key=="X"||key=="Y");
        float InlineKeyWidth(string key,float height=30){
            if(string.IsNullOrEmpty(key))return 0;
            if(FaceKey(key))return height;
            return Mathf.Max(height,Measure(key,Mathf.RoundToInt(height*.48f))+height*.53f);
        }
        void InlineKey(string key,float cx,float cy,bool light,float height=30){
            if(string.IsNullOrEmpty(key))return;
            float radius=height*.5f;
            if(FaceKey(key)){
                var tint=key=="A"?mint:key=="X"?ice:key=="B"?ruby:honey;
                Dot(cx,cy+1,radius+.7f,Shade(.68f));
                Dot(cx,cy,radius,tint);
                Dot(cx,cy,radius-1.9f,nightInk);
                Type(key,cx-radius,cy-radius-.4f,height,height,.58f*height,tint,Face.Inter,Align.C);
                return;
            }
            float w=InlineKeyWidth(key,height),x=cx-w*.5f,y=cy-radius,r=.22f*height;
            Panel(x,y+1.3f,w,height,r,light?A(enamel,.27f):Shade(.58f));
            Panel(x,y,w,height,r,light?enamel:VFX.Hex(0x30425b));
            Rim(x,y,w,height,r,Snow(light?.1f:.45f));
            Type(key,x,y-.25f,w,height,Mathf.RoundToInt(height*.48f),frost,Face.Inter,Align.C);
        }
        // Keep the whole caption centred. The badge has no hit area, so
        // it cannot steal focus or dispatch a second click.
        void ButtonCaption(float x,float y,float w,float h,string label,int size,Color tint,Face font,
            bool light,bool pointer,string key){
            if(!string.IsNullOrEmpty(key)){
                float height=Mathf.Clamp(h*.48f,23,34);
                float width=InlineKeyWidth(key,height),gap=h>=60?13:9;
                float room=w-width-gap-(pointer?h*.96f:20);
                float length=Measure(label,size,font);
                if(length*.83f<=room){
                    float fit=Mathf.Min(1,room/Mathf.Max(1,length));
                    float left=x+(w-width-gap-length*fit)*.5f-(pointer?h*.28f:0);
                    InlineKey(key,left+width*.5f,y+h*.5f,light,height);
                    Type(label,left+width+gap,y-.75f,length*fit,h,size*fit,tint,font,Align.C);
                    return;
                }
            }
            Type(label,x-(pointer?12:0),y-.75f,w,h,size,tint,font,Align.C);
        }
    }
}
