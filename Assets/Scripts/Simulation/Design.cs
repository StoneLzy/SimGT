using System;
using static SimGT.SMath;

namespace SimGT
{
    // Panel coordinates are per mille of each projection's bounding box,
    // positive right and up as seen from outside. Angles are in degrees.
    public enum PlaneSide { Left, Right, Upper, Nose, Tail }
    public enum Stencil
    {
        Band, Ellipse, Wedge, Flash, Chevron, Grid, Ring, Star,
        Bars, Diamond, Shield, Arc, Cross, Gradient, Type, Plate
    }
    [Serializable]
    public struct Mark : IEquatable<Mark>
    {
        public int side,shape,x,y,w,h,angle,rgb,alpha;
        public bool pair,reverse,hidden;
        public string text;
        public bool Lettering=>shape==(int)Stencil.Type||shape==(int)Stencil.Plate;
        public static readonly string Alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .+-_/#&!";
        public const int Length=18;
        public static string Caption(string raw){
            if(string.IsNullOrEmpty(raw))return "";
            int count=Math.Min(Length,raw.Length);
            for(int i=0;i<count;i++)if(Alphabet.IndexOf(raw[i])<0){
                char[] s=raw.Substring(0,count).ToUpperInvariant().ToCharArray();
                for(int j=0;j<count;j++)if(Alphabet.IndexOf(s[j])<0)s[j]=' ';
                return new string(s);
            }
            return count==raw.Length?raw:raw.Substring(0,count);
        }
        public void Normalise(){
            side=Limit(side,0,(int)PlaneSide.Tail);shape=Limit(shape,0,(int)Stencil.Plate);
            if(side>1)pair=false;
            x=Limit(x,-550,550);y=Limit(y,-550,550);
            w=Limit(w,5,1800);h=Limit(h,5,1800);
            angle=Limit(angle,-180,180);rgb=Limit(rgb,0,0xffffff);
            alpha=Limit(alpha,0,100);text=Caption(text);
        }
        public static Mark New(int panel,Stencil form,int number,int ink){
            bool lateral=panel<=1;
            bool label=form==Stencil.Type;
            bool plate=form==Stencil.Plate;
            int dim=lateral?105:panel==2?245:225;
            return new Mark{side=panel,shape=(int)form,y=lateral?-77:0,
                w=label?dim*3:form==Stencil.Band?dim*5:dim,h=label?90:form==Stencil.Band?54:panel==2?100:320,
                text=plate?number.ToString("D2"):"SIMGT",pair=lateral,alpha=100,rgb=ink};
        }
        public bool Equals(Mark b)=>shape==b.shape&&side==b.side&&x==b.x&&y==b.y&&w==b.w&&h==b.h&&
            alpha==b.alpha&&rgb==b.rgb&&angle==b.angle&&pair==b.pair&&reverse==b.reverse&&
            hidden==b.hidden&&(text??"")== (b.text??"");
    }

    public sealed partial class Setup
    {
        // Zero means factory palette. 1 + sRGB24 also represents pure black.
        public int enamel,pearl,alloy,caliper,bonnet,canopy,flake,clear;
        // Saved independently of spoke design and colour. 0 preserves the
        // original material recipe on pre-existing cars and style sheets.
        public int rimFinish;
        public bool team69;
        public bool SupportsTeam69=>(uint)car<(uint)Model.All.Length&&Model.All[car].file=="FerrariGT3";
        public bool Team69=>team69&&SupportsTeam69;
        public void SelectTeamWrap(bool use69){
            if(!SupportsTeam69||team69==use69)return;
            team69=use69;
            // The printed race number is part of the wrap. Reset conflicting
            // base paint/stripes only when choosing a different base skin.
            // Independent decal layers and the wheel finish are preserved.
            paint=MotorPool.Paint[car-MotorPool.First];
            enamel=bonnet=canopy=stripes=0;
            number=use69?69:MotorPool.Number[car-MotorPool.First];
        }
        public const int RimFinishCount=5;
        public const int MaxMarks=48;
        public Mark[] marks=Array.Empty<Mark>();
        public int Layers=>marks?.Length??0;
        public int Ink(int zone)=>zone switch{0=>enamel,1=>pearl,2=>alloy,3=>caliper,4=>bonnet,5=>canopy,_=>0};
        public void Ink(int zone,int code){
            int value=Limit(code,0,0x1000000);
            switch(zone){
                case 0:enamel=value;break;case 1:pearl=value;break;case 2:alloy=value;break;
                case 3:caliper=value;break;case 4:bonnet=value;break;case 5:canopy=value;break;
            }
        }
        public void NormaliseDesign(){
            team69=Team69;
            for(int i=0;i<6;i++)Ink(i,Ink(i));
            if((uint)rimFinish>=RimFinishCount)rimFinish=0;
            flake=Limit(flake,0,101);clear=Limit(clear,-35,35);
            if(marks==null)marks=Array.Empty<Mark>();
            if(marks.Length>MaxMarks)Array.Resize(ref marks,MaxMarks);
            for(int i=0;i<marks.Length;i++)marks[i].Normalise();
        }
        public bool SameMarks(Setup b){
            if(Layers!=b.Layers)return false;
            for(int i=0;i<Layers;i++)if(!marks[i].Equals(b.marks[i]))return false;
            return true;
        }
        public bool SameDesign(Setup b)=>team69==b.team69&&enamel==b.enamel&&pearl==b.pearl&&alloy==b.alloy&&rimFinish==b.rimFinish&&
            caliper==b.caliper&&bonnet==b.bonnet&&canopy==b.canopy&&flake==b.flake&&clear==b.clear&&SameMarks(b);
        public void ApplyDesign(Setup src){
            team69=src.Team69&&SupportsTeam69;
            paint=src.paint;accent=src.accent;rimPaint=src.rimPaint;rimFinish=src.rimFinish;stripes=src.stripes;
            finish=src.finish;number=src.number;flake=src.flake;clear=src.clear;
            for(int i=0;i<6;i++)Ink(i,src.Ink(i));
            marks=src.Layers>0?(Mark[])src.marks.Clone():Array.Empty<Mark>();
            NormaliseDesign();
        }
        public bool AddMark(Mark mark){
            if(Layers>=MaxMarks)return false;
            mark.Normalise();
            Array.Resize(ref marks,Layers+1);marks[marks.Length-1]=mark;
            return true;
        }
        public void DeleteMark(int i){
            if((uint)i>=Layers)return;
            Array.Copy(marks,i+1,marks,i,Layers-i-1);Array.Resize(ref marks,Layers-1);
        }
        public bool MoveMark(int from,int to){
            if((uint)from>=Layers||(uint)to>=Layers)return false;
            Mark selected=marks[from];
            if(from<to)Array.Copy(marks,from+1,marks,from,to-from);
            else if(from>to)Array.Copy(marks,to,marks,to+1,from-to);
            marks[to]=selected;
            return true;
        }
    }
}
