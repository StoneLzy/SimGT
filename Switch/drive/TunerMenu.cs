using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SimGT;

internal sealed unsafe class TunerMenu {
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern void drive_tuner(int open,int selection,int n,int flags,byte* captions);
    internal enum Result { None, Close, Whole, Kit }
    readonly DriverBook book;
    readonly List<Edition>[] groups=new List<Edition>[Edition.Groups.Length];
    int group,row,confirm;string note="";
    internal Edition Offer=>groups[group][row];
    internal int DraftSlot=>book.KitSlot(Offer);
    internal TunerMenu(DriverBook b){
        book=b;
        for(int g=0;g<groups.Length;g++){
            groups[g]=new List<Edition>();
            if(g==groups.Length-1){
                foreach(var key in DriftGarage.Models){
                    int id=Array.FindIndex(Model.All,x=>x.file==key);var e=Edition.InGroup(id,g);if(e!=null)groups[g].Add(e);
                }
            }else for(int i=0;i<Model.All.Length;i++){var e=Edition.InGroup(i,g);if(e!=null)groups[g].Add(e);}
            if(groups[g].Count==0)throw new InvalidOperationException("Empty original tuner group");
        }
        Select(b.Selected);Show();
    }
    void Select(int id){row=groups[group].FindIndex(x=>x.car==id);if(row<0)row=0;}
    bool Allowed(bool whole)=>book.State<2&&book.Balance>=book.Quote(Offer,whole)&&(whole||book.CanKit(Offer));
    Result Close(Result reason){drive_tuner(0,0,0,reason==Result.Close?1:0,null);return reason;}
    internal Result Input(int key){
        note="";
        if(confirm!=0){
            if(key==12)confirm=0;
            else if(key==11){
                bool whole=confirm==1;confirm=0;int price=book.Quote(Offer,whole);
                if(Allowed(whole)&&book.PurchaseEdition(Offer,whole,price))return Close(whole?Result.Whole:Result.Kit);
                note="交付未保存，原车辆和积分已恢复";
            }
        }else switch(key){
            case 12:return Close(Result.Close);
            case 1:case 2:row=(row+groups[group].Count+(key==1?-1:1))%groups[group].Count;break;
            case 5:case 6:
                int id=Offer.car;group=(group+groups.Length+(key==5?-1:1))%groups.Length;Select(id);break;
            case 9:case 8:
                bool whole=key==9;
                if(Allowed(whole))confirm=whole?1:2;
                else note=book.State>=2?"存档只读":!whole&&!book.CanKit(Offer)?"需先收藏同款车辆":"余额不足";
                break;
        }
        Show();return Result.None;
    }
    void Show(){
        byte* lines=stackalloc byte[24*384];new Span<byte>(lines,24*384).Clear();
        void Set(int i,string s)=>Drive.Caption(lines+i*384,384,s);
        var e=Offer;
        int start=row/8*8;
        for(int i=0;i<8&&start+i<groups[group].Count;i++){
            var entry=groups[group][start+i];
            Set(i,Model.All[entry.car].code+"   "+entry.title);
        }
        Set(8,Edition.Groups[group]);Set(9,Model.All[e.car].name);Set(10,e.title);Set(11,e.detail);
        Set(12,$"{e.spec.PP:F2} PP    {e.spec.hp:F0} hp    {e.spec.mass:F0} kg");
        Set(13,$"{Compound.All[e.build.tyre].code}    {e.build.Layers} 层涂装");
        Set(14,book.Quote(e,true)+" CR");Set(15,book.Quote(e,false)+" CR");
        Set(16,book.Licensed(e)?"套件已解锁":note.Length>0?note:"选择购买方式");
        if(note.Length>0)Set(16,note);
        Set(17,$"{row+1:00} / {groups[group].Count:00}");
        Set(18,book.CanKit(e)?"方案 "+"ABC"[Math.Max(0,DraftSlot)]+" 草稿":"需先收藏同款车辆");
        Set(19,confirm==1?"确认购买改装整车":"确认购买改装套件");
        Set(20,confirm==1?"独立交付 · 套件、涂装、轮胎":"永久解锁套件 · 工坊保存后生效");
        Set(21,$"交付后余额    {book.Balance-book.Quote(e,confirm==1)} CR");
        Set(22,confirm==1?book.Quote(e,true)+" CR":book.Quote(e,false)+" CR");
        int flags=(Allowed(true)?1:0)|(Allowed(false)?2:0)|(confirm==1?4:confirm==2?8:0);
        drive_tuner(1,row-start,Math.Min(8,groups[group].Count-start),flags,lines);
    }
}
