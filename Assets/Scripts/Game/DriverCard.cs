using System;
using System.Text;
#if SIMGT_DRIVE
using Mathf=SimGT.NXReplayMath;
#else
using UnityEngine;
#endif

namespace SimGT
{
    // Local-only profile. Workshop car numbers and the driver's helmet
    // number are deliberately independent.
    [Serializable]
    public sealed class DriverCard
    {
        public const int Count=16;
        public string name="DRIVER";
        public int number=7;
        public Registration plate;
        public int helmet=0,decoration=1,ink=5,visor=0,overall=3,seams=0,gloves=2;
        public static readonly string[] PaintNames={
            "瓷白","冷银","石墨黑","深海蓝","钴蓝","热焰红","樱桃红","蜜橙",
            "琥珀金","柠檬黄","青柠绿","墨绿","薄荷绿","冰蓝","鸢尾紫","珊瑚粉"};
        static readonly int[] Colors={
            0xe8e9e6,0xbcc7cc,0x20232a,0x243247,0x174ca4,0xe6322b,0x9c1231,0xff671e,
            0xedb953,0xffdd47,0xc9ec2c,0x125749,0x4aceaf,0x73c9f1,0x643c9c,0xef7b9c};
        public static readonly string[] Artwork={"纯色","双纵纹","流线","折线","棋格","环带"};
        public static readonly string[] LensNames={"烟蓝","钛银","琥珀金","暮光紫","翡翠绿"};
        static readonly int[] Lenses={0x14283b,0x59626c,0x835021,0x49305a,0x144840};
        public static int PaintRGB(int n)=>Colors[n];
        public int LensRGB=>Lenses[visor];
#if !SIMGT_DRIVE
        public static Color Paint(int n)=>VFX.Hex(PaintRGB(n));
        public Color Lens=>VFX.Hex(LensRGB);
#endif
        public DriverCard Copy()=>(DriverCard)MemberwiseClone();
        public bool Same(DriverCard other)=>other!=null&&other.name==name&&other.plate.Equals(plate)&&other.number==number&&other.helmet==helmet&&
            other.decoration==decoration&&other.ink==ink&&other.visor==visor&&other.overall==overall&&other.seams==seams&&other.gloves==gloves;
        public const int MaxWidth=12;
        internal static int Width(string s){
            int used=0;
            foreach(char c in s)used+=c<128?1:2;
            return used;
        }
        public static string Filter(string s,int limit=MaxWidth){
            var line=new StringBuilder(12);
            int width=0;
            foreach(char source in s??""){
                // Chinese IMEs can commit Latin characters, digits and
                // spaces in full width mode. Preserve their intended text.
                char c=source=='\u3000'?' ':source>='\uff01'&&source<='\uff5e'?(char)(source-0xfee0):source;
                bool ascii=c<128&&(char.IsLetterOrDigit(c)||" .-_".IndexOf(c)>=0);
                bool glyph=c>=0x3400&&c<=0x9fff||c>=0x3040&&c<=0x30ff||c>=192&&c<=687&&char.IsLetter(c)||c=='·'||c=='々';
                if(!ascii&&!glyph||c==' '&&(line.Length==0||line[line.Length-1]==' '))continue;
                width+=ascii?1:2;
                if(width>limit)break;
                line.Append(c);
            }
            return line.ToString();
        }
        public void Validate(){
            plate.Validate();
            name=Filter(name).Trim();
            if(name.Length==0)name="DRIVER";
            number=Mathf.Clamp(number,0,99);helmet=Mathf.Clamp(helmet,0,Count-1);
            decoration=Mathf.Clamp(decoration,0,Artwork.Length-1);
            ink=Mathf.Clamp(ink,0,Count-1);visor=Mathf.Clamp(visor,0,Lenses.Length-1);
            overall=Mathf.Clamp(overall,0,Count-1);seams=Mathf.Clamp(seams,0,Count-1);gloves=Mathf.Clamp(gloves,0,Count-1);
        }
    }
}
