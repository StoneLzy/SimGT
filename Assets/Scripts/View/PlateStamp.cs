using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
#if SIMGT_DRIVE
using System.Runtime.InteropServices;
using Color32=SimGT.PlateStampColor;
using Mathf=SimGT.NXReplayMath;
#else
using UnityEngine;
#endif

namespace SimGT
{
#if SIMGT_DRIVE
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    internal struct PlateStampColor {
        public byte r,g,b,a;
        public PlateStampColor(byte r,byte g,byte b,byte a){this.r=r;this.g=g;this.b=b;this.a=a;}
        public static PlateStampColor Lerp(PlateStampColor x,PlateStampColor y,float t){
            t=Math.Clamp(t,0,1);byte Blend(byte a,byte b)=>(byte)(a+(b-a)*t);
            return new PlateStampColor(Blend(x.r,y.r),Blend(x.g,y.g),Blend(x.b,y.b),Blend(x.a,y.a));
        }
    }
#endif
    // Printed on change only. No per-frame readback or per-vehicle camera.
    // UV guard texels prevent the black mounting edge bleeding into lettering.
    internal static class PlateStamp
    {
        const int Width=640,Height=192,Gw=72,Gh=96;
        static readonly Dictionary<char,int> offset=new Dictionary<char,int>();
        static byte[] glyphs;
        static void Font(){
            if(glyphs!=null)return;
#if SIMGT_DRIVE
            using var data=new MemoryStream(global::Drive.Data("RegistrationGlyphs"));
#else
            var source=Resources.Load<TextAsset>("FX/Registration");
            using var data=new MemoryStream(source.bytes);
#endif
            using var zip=new GZipStream(data,CompressionMode.Decompress);
            using var raw=new MemoryStream();
            zip.CopyTo(raw);glyphs=raw.ToArray();
            for(int i=0;i<glyphs.Length;i+=2+Gw*Gh)
                offset.Add((char)(glyphs[i]|glyphs[i+1]<<8),i+2);
        }
        static Color32 RGB(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        // Use the same licensed glyphs for the small mould stamps on tyres.
        // This buffer is independent of the registration plate being edited.
#if !SIMGT_DRIVE
        internal static Texture2D RubberLabel(string code){
            Font();
            const int w=512,h=128;
            var pixels=new byte[w*h];
            void Print(string word,int x,int y,int width,int height){
                for(int i=0;i<word.Length;i++){
                    if(!offset.TryGetValue(word[i],out int start))continue;
                    for(int row=0;row<height;row++){
                        int src=start+(Gh-1-(2*row+1)*Gh/(2*height))*Gw;
                        int dest=(y+row)*w+x+i*(width+3)+row/6;
                        for(int j=0;j<width;j++)pixels[dest+j]=glyphs[src+(2*j+1)*Gw/(2*width)];
                    }
                }
            }
            Print("SIMGT",15,24,56,79);
            Print(code,code.Length==1?391:353,13,66,100);
            var stamp=new Texture2D(w,h,TextureFormat.R8,true,true){
                name="Sidewall "+code,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            stamp.SetPixelData(pixels,0);stamp.Apply(true,true);return stamp;
        }
#endif
        static readonly Color32[] ink=new Color32[Width*Height];
        static void Box(int x,int y,int w,int h,Color32 value){
            int start=Math.Max(x,0),end=Math.Min(x+w,Width);
            for(int j=Math.Max(0,y);j<Math.Min(Height,y+h);j++)
                for(int i=start;i<end;i++)ink[j*Width+i]=value;
        }
        static void Frame(int inset,int thickness,Color32 col){
            int w=Width-2*inset,h=Height-2*inset;
            Box(inset,inset,w,thickness,col);Box(inset,Height-inset-thickness,w,thickness,col);
            Box(inset,inset,thickness,h,col);Box(Width-inset-thickness,inset,thickness,h,col);
        }
        static void Dot(int x,int y,int r,Color32 col){
            for(int j=-r;j<=r;j++){
                int half=(int)Math.Sqrt(r*r-j*j);Box(x-half,y+j,2*half+1,1,col);
            }
        }
        static void Letter(char c,int x,int y,int w,int h,Color32 col){
            if(!offset.TryGetValue(c,out int start)||w<1||h<1||c==' ')return;
            var shade=RGB(0x313539);
            for(int j=h-1;j>=0;j--){
                int row=(Gh-1-(2*j+1)*Gh/(2*h))*Gw+start;
                int line=(y+j)*Width+x;
                for(int i=0;i<w;i++){
                    int index=line+i;
                    byte a=glyphs[row+(2*i+1)*Gw/(2*w)];
                    if(a==0)continue;
                    // A slightly darker lower edge suggests stamped metal.
                    var c0=j==0?Color32.Lerp(col,shade,.35f):col;
                    ink[index]=a==255?c0:Color32.Lerp(ink[index],c0,a/255f);
                }
            }
        }
        static void Type(string label,int x,int y,int width,int height,Color32 col,int gap=12){
            var n=label.Length;
            if(n==0)return;
            int cell=(width+gap)/n,w=cell-gap;
            x+=(width+gap-n*cell)/2;
            for(int i=0;i<n;i++){
                var c=label[i];
                if(c=='-')Letter(c,x+3,y+height*9/20,w-6,height/9,col);
                else if(c=='·')Dot(x+w/2,y+height/2,height/13,col);
                else if(c=='1')Letter(c,x+w/6,y,w*2/3,height,col);
                else Letter(c,x,y,w,height,col);
                x+=cell;
            }
        }
        static void Stamp(Registration reg,float aspect){
            Font();
            bool compact=aspect<2.86f;
            int number=reg.style;
            var lettering=RGB(number switch{1=>0xe4bc70,2=>0xf1f3eb,3=>0x0d1d23,4=>0x115039,6=>0x183e6f,_=>0x1a242d});
            var paint=RGB(number switch{1=>0x202327,2=>0x144c9d,3=>0x62ce89,4=>0xf3f3ee,6=>0xf6f3ea,_=>0xe4e5de});
            if(number==3){
                var pearl=RGB(0xf0f5e8);
                for(int j=0;j<Height;j++)Box(0,j,Width,1,Color32.Lerp(paint,pearl,Mathf.SmoothStep(0,1,(float)j/Height)));
            }else Box(0,0,Width,Height,paint);
            if(number!=4&&number!=5)Frame(7,3,lettering);
            int h=compact?101:124;
            string id=reg.text??"";
            if(number==4){
                string digits=id.PadLeft(4,'·');
                string display=digits[0]=='·'?digits:digits.Insert(2,"-");
                Type(reg.Region+" 330",147,123,346,46,lettering,10);
                Letter("なさるたあすまわ"[reg.region%8],41,48,67,49,lettering);
                Type(display,136,14,459,93,lettering,13);
            }else if(reg.Mainland){
                int slot=compact?103:80;
                Letter(reg.Region[0],26,45,slot,104,lettering);
                if(id.Length>0)Letter(id[0],slot+37,39,60,115,lettering);
                Dot(slot+119,96,8,lettering);
                if(id.Length>1){
                    int width=(number==2?441:447)-(slot-80);
                    int left=slot+132;
                    width=Math.Min(width,Width-left-21);
                    int cols=number==2?5:6;
                    Type(id.Substring(1).PadRight(cols),left,39,width,115,lettering,14);
                }
            }else if(number==5){
                Box(0,0,62,Height,RGB(0x1b4590));
                var gold=RGB(0xf8d377);
                for(int i=0;i<10;i++)
                    Dot(31+(int)(17*Mathf.Cos(i*.2f*Mathf.PI)),132+(int)(17*Mathf.Sin(i*.2f*Mathf.PI)),2,gold);
                Type("SG",12,26,38,32,RGB(0xf5f7ff),5);
                int w=Math.Min(510,91*id.Length);
                Type(id,349-w/2,29,w,133,lettering);
            }else if(number==6){
                Type("SIMGT",203,144,234,30,RGB(0x9c2932),7);
                int w=Math.Min(543,id.Length*107);
                Type(id,320-w/2,39,w,88,lettering,16);
                Type("RACING CLUB",189,14,262,15,lettering,6);
            }else{
                // Keep stroke proportions across long European plinths and
                // tall Japanese pockets, including mixed sizes on one car.
                int gap=compact?17:13;
                int cell=Mathf.Clamp(Mathf.RoundToInt((h*Width*.635f/Height)/aspect)+gap,50,compact?93:79);
                int w=Math.Min(554,cell*id.Length);
                Type(id,320-w/2,(Height-h)/2,w,h,lettering,gap);
            }
            foreach(int x in new[]{91,549}){
                Dot(x,172,7,RGB(0x42474a));Dot(x,173,5,RGB(0x929690));
                Dot(x,175,3,RGB(0xe2e2db));Box(x-3,172,7,2,RGB(0x484950));
            }
        }
#if SIMGT_DRIVE
        internal static byte[] PrintNative(Registration reg,float aspect,float frontAspect){
            var buffer=new byte[Width*Height*4*(frontAspect>0?2:1)];
            Stamp(reg,aspect);MemoryMarshal.AsBytes(ink.AsSpan()).CopyTo(buffer);
            if(frontAspect>0){Stamp(reg,frontAspect);MemoryMarshal.AsBytes(ink.AsSpan()).CopyTo(buffer.AsSpan(Width*Height*4));}
            return buffer;
        }
#else
        internal static void Print(ref Texture2D tex,Registration reg,float aspect,float frontAspect=0){
            bool pair=frontAspect>0;
            int height=pair?2*Height:Height;
            if(tex&&tex.height!=height){VFX.Drop(tex);tex=null;}
            if(!tex)tex=new Texture2D(Width,height,TextureFormat.RGBA32,true,false){
                name="Stamped registration",anisoLevel=4,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
            Stamp(reg,aspect);tex.SetPixels32(0,0,Width,Height,ink);
            if(pair){Stamp(reg,frontAspect);tex.SetPixels32(0,Height,Width,Height,ink);}
            tex.Apply(true,false);
        }
#endif
    }
}
