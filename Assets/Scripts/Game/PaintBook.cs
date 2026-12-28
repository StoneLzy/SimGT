using System;
using static SimGT.SMath;

namespace SimGT
{
    // Garage-wide reference colours and style sheets are separate from
    // the three mechanical setup sheets of each specific car.
    [Serializable]
    public sealed class StyleSheet
    {
        public int model;
        public Setup design;
        public bool Filled=>design!=null&&loaded;
        public bool loaded;
        public void Capture(Setup src){
            model=src.car;design=Setup.Factory(model);design.ApplyDesign(src);loaded=true;
        }
        public void Validate(){
            if(design==null||model<0||model>=Model.All.Length){loaded=false;design=null;model=0;return;}
            design.car=model;
            design.paint=Limit(design.paint,0,23);design.accent=Limit(design.accent,0,23);
            design.stripes=Limit(design.stripes,0,6);design.rimPaint=Limit(design.rimPaint,0,7);
            design.finish=Limit(design.finish,0,4);design.number=Limit(design.number,0,99);
            design.NormaliseDesign();
        }
    }
    public sealed partial class Pilot
    {
        public int[] inkLibrary=new int[10];
        public StyleSheet[] designs=new StyleSheet[6];
        public void RestoreDesigns(){
            if(inkLibrary==null||inkLibrary.Length!=10)Array.Resize(ref inkLibrary,10);
            for(int i=0;i<inkLibrary.Length;i++)inkLibrary[i]=Limit(inkLibrary[i],0,0x1000000);
            if(designs==null||designs.Length!=6)Array.Resize(ref designs,6);
            for(int i=0;i<designs.Length;i++)(designs[i]??=new StyleSheet()).Validate();
        }
        public void Remember(int rgb){
            int code=Limit(rgb,0,0xffffff)+1;
            int slot=Array.IndexOf(inkLibrary,code);
            if(slot<0)slot=inkLibrary.Length-1;
            Array.Copy(inkLibrary,0,inkLibrary,1,slot);
            inkLibrary[0]=code;
        }
    }
}
