using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Material photoPrint;
        // Photographs, pre-rendered cars and video are authored in display
        // colour. Keep them separate from GUI masks and text. Use the same
        // linear pass on the ordinary back buffer and the HDR paper layer.
        void Photo(Texture tex,float x,float y,float w,float h,Color tint,float radius=0,Rect uv=default){
            if(!tex||w<=0||h<=0||tint.a*opacity<=0)return;
            if(!photoPrint)photoPrint=VFX.Paint("Photograph");
            var box=Pixels(new Rect(x,y,w,h));
            var oldTint=GUI.color;GUI.color=Color.white;
            photoPrint.SetVector("_Ink",A(tint,opacity).linear);
            photoPrint.SetVector("_Card",new Vector4(box.width,box.height,unit*radius,0));
            if(uv.width==0)UnityEngine.Graphics.DrawTexture(box,tex,photoPrint);
            else UnityEngine.Graphics.DrawTexture(box,tex,uv,0,0,0,0,Color.white,photoPrint);
            GUI.color=oldTint;
        }
    }
}
