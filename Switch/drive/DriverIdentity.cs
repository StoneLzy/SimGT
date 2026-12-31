using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using SimGT;

internal sealed unsafe partial class DriverBook {
    internal DriverCard Card=>pilot.card;
    const int CardMagic=0x41303144; // D10A
    static void WriteIdentity(BinaryWriter w,DriverCard c){
        w.Write(CardMagic);
        // Fixed 1-byte UTF8 length avoids allocations controlled by a corrupt save.
        void Text(string s){var bits=Encoding.UTF8.GetBytes(s);w.Write((byte)bits.Length);w.Write(bits);}
        Text(c.name);w.Write((byte)c.number);w.Write((byte)c.helmet);w.Write((byte)c.decoration);w.Write((byte)c.ink);
        w.Write((byte)c.visor);w.Write((byte)c.overall);w.Write((byte)c.seams);w.Write((byte)c.gloves);
        w.Write((byte)c.plate.style);w.Write((byte)c.plate.region);Text(c.plate.text);
    }
    static DriverCard ReadIdentity(BinaryReader r){
        if(r.ReadInt32()!=CardMagic)throw new InvalidDataException("Driver ID signature");
        string Text(int cap){int n=r.ReadByte();if(n>cap)throw new InvalidDataException("Driver ID text length");
            var raw=r.ReadBytes(n);if(raw.Length!=n)throw new EndOfStreamException();return Encoding.UTF8.GetString(raw);}
        var c=new DriverCard{name=Text(36),number=r.ReadByte(),helmet=r.ReadByte(),decoration=r.ReadByte(),ink=r.ReadByte(),
            visor=r.ReadByte(),overall=r.ReadByte(),seams=r.ReadByte(),gloves=r.ReadByte(),
            plate=new Registration{style=r.ReadByte(),region=r.ReadByte(),text=Text(12)}};
        var v=c.Copy();v.Validate();
        if(!c.Same(v))throw new InvalidDataException("Invalid driver ID or plate");
        return c;
    }
    internal bool SaveCard(DriverCard incoming){
        Checkpoint();if(State>=2)return false;
        var old=Card;var next=incoming.Copy();next.Validate();
        if(old.Same(next))return true;
        pilot.card=next;dirty=true;Checkpoint();
        if(State<2)return true;
        pilot.card=old;dirty=false;return false;
    }
}
internal sealed unsafe class DriverMenu {
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern void drive_identity(int page,int row,int n,byte* lines,int* codes);
    [DllImport(Native)] static extern int drive_card_text(int field,byte* value,int cap);
    [DllImport(Native)] static extern void drive_identity_name(byte* name);
    [DllImport(Native)] static extern int drive_identity_gear(byte* data,int length);
    [DllImport(Native)] static extern int drive_identity_numbers(byte* data,int length);
    [DllImport(Native)] static extern void drive_identity_number(int number);
    [DllImport(Native)] static extern int drive_identity_text(byte* name);
    [DllImport(Native)] static extern int drive_identity_font(byte* data,int length);
    static bool gearUploaded,fontUploaded;
    static bool EnsureName(string s){
        byte* text=stackalloc byte[64];Drive.Caption(text,64,s);
        if(drive_identity_text(text)==1)return true;
        if(!fontUploaded){
            var data=Drive.Data("IdentityFont");fixed(byte* p=data)fontUploaded=drive_identity_font(p,data.Length)==1;
        }
        return fontUploaded&&drive_identity_text(text)==1;
    }
    readonly DriverBook book;DriverCard draft;int page,row;string note="";
    static readonly string[][] Labels={new[]{"车手名","车手号码","车牌样式","地区","车牌号码"},
        new[]{"头盔颜色","头盔图案","图案颜色","镜片颜色","赛车服","缝线","手套"}};
    internal DriverMenu(DriverBook b){
        book=b;draft=b.Card.Copy();
        if(!gearUploaded){
            var numbers=Drive.Data("IdentityNumbers");fixed(byte* p=numbers)gearUploaded=drive_identity_numbers(p,numbers.Length)==1;
            if(gearUploaded){var data=Drive.Data("Overalls");fixed(byte* p=data)gearUploaded=drive_identity_gear(p,data.Length)==1;}
            if(!gearUploaded)note="服饰模型未载入";
        }
        Show();
    }
    internal Registration PreviewPlate=>draft.plate;
    internal static void Name(DriverBook b){EnsureName(b.Card.name);byte* t=stackalloc byte[64];Drive.Caption(t,64,b.Card.name);drive_identity_name(t);}
    // The native UI and the Mac test driver use precisely the same command path.
    internal bool Handle(int key){
        note="";
        if(key==12){drive_identity(0,0,0,null,null);return false;}
        if(key==9){
            if(book.SaveCard(draft)){Name(book);drive_identity(0,0,0,null,null);return false;}
            note="保存失败，未更改原记录";Show();return true;
        }
        if(key==5||key==6){page=1-page;row=0;}
        if(key==1||key==2)row=Roll(row,key==1?-1:1,Labels[page].Length);
        if(key==8){draft=book.Card.Copy();note="已撤销更改";}
        if(key==3||key==4||key==11){
            int d=key==3?-1:1;
            if(page==0){
                switch(row){
                    case 0:if(key==11)Edit(false);break;
                    case 1:draft.number=Roll(draft.number,d,100);break;
                    case 2:draft.plate.style=Roll(draft.plate.style,d,Registration.Options.Length);draft.plate.Validate();break;
                    case 3:if(draft.plate.Regions>0)draft.plate.region=Roll(draft.plate.region,d,draft.plate.Regions);break;
                    case 4:if(key==11&&draft.plate.style!=Registration.Factory)Edit(true);break;
                }
            }else switch(row){
                case 0:draft.helmet=Roll(draft.helmet,d,16);break;
                case 1:draft.decoration=Roll(draft.decoration,d,DriverCard.Artwork.Length);break;
                case 2:draft.ink=Roll(draft.ink,d,16);break;
                case 3:draft.visor=Roll(draft.visor,d,DriverCard.LensNames.Length);break;
                case 4:draft.overall=Roll(draft.overall,d,16);break;
                case 5:draft.seams=Roll(draft.seams,d,16);break;
                case 6:draft.gloves=Roll(draft.gloves,d,16);break;
            }
        }
        Show();return true;
    }
    static int Roll(int x,int d,int n)=>(x+d+n)%n;
    void Edit(bool plate){
        byte* input=stackalloc byte[192];new Span<byte>(input,192).Clear();
        Drive.Caption(input,192,plate?draft.plate.text:draft.name);
        int n=drive_card_text(plate?1:0,input,192);if(n<0||n>=192)return;
        string s=Encoding.UTF8.GetString(input,n);
        if(plate){var edit=draft.plate;edit.text=edit.Normalize(s);if(edit.CanUse)draft.plate=edit;else note="车牌号码无效，保留原号码";}
        else {string v=DriverCard.Filter(s).Trim();if(v.Length==0)note="车手名不能为空";else if(EnsureName(v))draft.name=v;else note="当前字形不支持，保留原车手名";}
    }
    void Show(){
        byte* lines=stackalloc byte[128*24];new Span<byte>(lines,128*24).Clear();
        void Line(int at,string s)=>Drive.Caption(lines+at*128,128,s);
        string[] vals=page==0?new[]{draft.name,draft.number.ToString("D2"),Registration.Options[draft.plate.style],draft.plate.Regions>0?draft.plate.Region:"—",draft.plate.style==Registration.Factory?"保留原车":draft.plate.text}:
            new[]{DriverCard.PaintNames[draft.helmet],DriverCard.Artwork[draft.decoration],DriverCard.PaintNames[draft.ink],DriverCard.LensNames[draft.visor],
                  DriverCard.PaintNames[draft.overall],DriverCard.PaintNames[draft.seams],DriverCard.PaintNames[draft.gloves]};
        for(int i=0;i<vals.Length;i++){Line(i*2,Labels[page][i]);Line(i*2+1,vals[i]);}
        Line(16,draft.name);Line(17,draft.number.ToString("D2"));Line(18,draft.plate.style==Registration.Factory?"保留原车":draft.plate.Region+"  "+draft.plate.text);
        Line(19,note.Length>0?note:draft.Same(book.Card)?"当前资料":"未保存");
        Line(20,$"胜场 {book.Victories}  /  参赛 {book.Races}");Line(21,$"有效圈 {book.CleanLaps}");
        int* colors=stackalloc int[]{DriverCard.PaintRGB(draft.helmet),DriverCard.PaintRGB(draft.ink),draft.LensRGB,
            DriverCard.PaintRGB(draft.overall),DriverCard.PaintRGB(draft.seams),DriverCard.PaintRGB(draft.gloves),draft.decoration,draft.plate.style};
        drive_identity_number(draft.number);
        drive_identity(page+1,row,vals.Length,lines,colors);
    }
}
