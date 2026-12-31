using System;
using System.Globalization;
using System.Runtime.InteropServices;
using SimGT;

// Reversible editing on one original WorkshopSession slot. Preview is
// visual-only; the current mechanical setup stays unchanged until Save.
internal sealed unsafe class PaintMenu {
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern void drive_paint_menu(int open,int page,int row,int count,int flags,byte* captions,int* colors);
    [DllImport(Native)] static extern int drive_paint_text(int kind,byte* text,int capacity);
    readonly DriverBook book;
    readonly WorkshopSession bench;
    int page,row,layer,confirm;string note="";
    static readonly string[] Pages={"车身色彩","材质与号码","贴花层","车库涂装库"};
    static readonly string[] Zones={"车身","辅助色","轮圈","卡钳","机盖","车顶"};
    static readonly string[] Finish={"亮光","金属","哑光","双色珠光","电镀"};
    static readonly string[] Stripe={"纯色","双中线","肩线","偏心条纹","斜切竞速","三重折线","复古耐力"};
    static readonly string[] Rim={"自动","金属","缎光","哑光","抛光"};
    static readonly string[] Shapes={"长条","椭圆","三角","闪电","箭头","方格旗","圆环","星形","斜纹","菱形","盾形","圆弧","十字","渐变","文字","号码牌"};
    static readonly string[] Sides={"左侧","右侧","上方","车头","车尾"};
    internal Setup Preview=>bench?.Edit;
    internal PaintMenu(DriverBook owner){book=owner;bench=book.OpenWorkshop();}
    static int Roll(int v,int by,int n)=>(v+n+by)%n;
    int Rows=>page switch{0=>6,1=>7,2=>Preview.Layers>0?15:1,_=>6};
    static string Toggle(bool v)=>v?"开":"关";
    static int StepInk(int encoded,int zone,int delta){
        var colours=zone==2?PaintPalette.Rims:PaintPalette.Colors;
        int index=encoded==0?0:Array.IndexOf(colours,encoded-1)+1;
        if(encoded!=0&&index==0)index=delta>0?0:1;
        int next=Roll(index,delta,colours.Length+1);
        return next==0?0:colours[next-1]+1;
    }
    internal bool Input(int key){
        if(bench==null){book.Show();return false;}
        note="";
        if(confirm>0){
            if(key==12)confirm=0;
            else if(key==11){
                int yes=confirm;confirm=0;
                if(yes==1)return Close();
                if(yes==2){note=book.StoreStyle(row,Preview)?"样式已保存":"保存失败，保留原样式";}
            }
            Show();return true;
        }
        switch(key){
            case 1:case 2:row=Roll(row,key==1?-1:1,Rows);break;
            case 5:case 6:page=Roll(page,key==5?-1:1,Pages.Length);row=0;break;
            case 3:case 4:Change(key==3?-1:1);break;
            case 7:if(page==2&&Preview.Layers>0){var t=Preview.Copy();t.DeleteMark(layer);bench.Set(t);layer=Math.Max(0,Math.Min(layer,t.Layers-1));row=Math.Min(row,Rows-1);}break;
            case 8:bench.Undo();layer=Math.Max(0,Math.Min(layer,Preview.Layers-1));row=Math.Min(row,Rows-1);break;
            case 9:
                if(book.SavePaint(bench))return Close();
                note="保存失败，保留当前修改";break;
            case 10:
                if(page==2){var t=Preview.Copy();int color=PaintPalette.Rgb(t,1);if(color==PaintPalette.Rgb(t,0))color=0x25272a;
                    if(t.AddMark(Mark.New(t.Layers>0?t.marks[layer].side:0,Stencil.Band,t.number,color))){bench.Set(t);layer=t.Layers-1;row=1;}else note="贴花层已满";}
                else if(page==3){if(book.Style(row)?.Filled==true)confirm=2;else note=book.StoreStyle(row,Preview)?"样式已保存":"保存失败";}
                break;
            case 11:
                if(page==0)EditColor(row);
                else if(page==2&&Preview.Layers>0&&row==8)EditColor(6);
                else if(page==2&&Preview.Layers>0&&row==13)EditText();
                else if(page==3){var style=book.Style(row);if(style?.Filled==true){var t=Preview.Copy();t.ApplyDesign(style.design);bench.Set(t);note="已载入涂装草稿";}else note="空白样式";}
                break;
            case 12:if(bench.Dirty)confirm=1;else return Close();break;
        }
        Show();return true;
    }
    bool Close(){drive_paint_menu(0,0,0,0,0,null,null);book.RefreshCar();return false;}
    void Change(int delta){
        var t=Preview.Copy();
        if(page==0)t.Ink(row,StepInk(t.Ink(row),row,delta));
        else if(page==1){
            switch(row){
                case 0:t.finish=Roll(t.finish,delta,Finish.Length);break;
                case 1:t.stripes=Roll(t.stripes,delta,Stripe.Length);break;
                case 2:t.rimFinish=Roll(t.rimFinish,delta,Setup.RimFinishCount);break;
                case 3:t.number=Roll(t.number,delta,100);break;
                case 4:t.flake=SMath.Limit(t.flake+delta,0,101);break;
                case 5:t.clear=SMath.Limit(t.clear+delta,-35,35);break;
                case 6:if(t.SupportsTeam69)t.SelectTeamWrap(!t.Team69);break;
            }
        }else if(page==2){
            if(t.Layers==0)return;
            if(row==0){layer=Roll(layer,delta,t.Layers);return;}
            if(row==14){int to=SMath.Limit(layer+delta,0,t.Layers-1);if(t.MoveMark(layer,to)){bench.Set(t);layer=to;}return;}
            var d=t.marks[layer];
            switch(row){
                case 1:d.shape=Roll(d.shape,delta,Shapes.Length);break;
                case 2:d.side=Roll(d.side,delta,Sides.Length);break;
                case 3:d.x+=delta*10;break;
                case 4:d.y+=delta*10;break;
                case 5:d.w+=delta*10;break;
                case 6:d.h+=delta*10;break;
                case 7:d.angle+=delta*5;break;
                case 8:var code=StepInk(d.rgb+1,1,delta);d.rgb=code==0?PaintPalette.Rgb(t,1):code-1;break;
                case 9:d.alpha+=delta*5;break;
                case 10:d.pair=!d.pair;break;
                case 11:d.reverse=!d.reverse;break;
                case 12:d.hidden=!d.hidden;break;
            }
            d.Normalise();t.marks[layer]=d;
        }else return;
        t.NormaliseDesign();bench.Set(t);
    }
    string Keyboard(string value,int kind){
        byte* raw=stackalloc byte[128];new Span<byte>(raw,128).Clear();Drive.Caption(raw,128,value);
        int n=drive_paint_text(kind,raw,128);
        return n>=0&&n<128?System.Text.Encoding.UTF8.GetString(raw,n):null;
    }
    void EditColor(int zone){
        var t=Preview.Copy();int rgb=zone==6?t.marks[layer].rgb:PaintPalette.Rgb(t,zone);
        var answer=Keyboard(rgb.ToString("X6"),0)?.Trim().TrimStart('#');
        if(answer==null)return;
        if(answer.Length!=6||!int.TryParse(answer,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out int code)){note="请输入六位颜色代码";return;}
        if(zone==6){var d=t.marks[layer];d.rgb=code;t.marks[layer]=d;}else t.Ink(zone,code+1);
        bench.Set(t);
    }
    void EditText(){
        var t=Preview.Copy();var d=t.marks[layer];
        string s=Keyboard(d.text??"",1);if(s==null)return;
        d.text=Mark.Caption(s);if(!d.Lettering)d.shape=(int)Stencil.Type;
        d.Normalise();t.marks[layer]=d;bench.Set(t);
    }
    void Show(){
        var t=Preview;int start=row/8*8,count=Math.Min(8,Rows-start);
        byte* text=stackalloc byte[24*192];new Span<byte>(text,24*192).Clear();
        int* paint=stackalloc int[8];new Span<int>(paint,8).Fill(-1);
        void Line(int i,string x)=>Drive.Caption(text+192*i,192,x);
        var entries=new (string key,string value,int rgb)[Rows];
        if(page==0)for(int i=0;i<6;i++){int rgb=PaintPalette.Rgb(t,i);entries[i]=(Zones[i],t.Ink(i)==0?"原厂":rgb.ToString("X6"),rgb);}
        else if(page==1)entries=new[]{
            ("车身材质",Finish[t.finish],-1),("车身图案",Stripe[t.stripes],-1),("轮圈材质",Rim[t.rimFinish],-1),
            ("号码",t.number.ToString("D2"),-1),("金属颗粒",t.flake.ToString(),-1),("清漆",t.clear.ToString(),-1),("原厂 69 号",t.SupportsTeam69?Toggle(t.Team69):"—",-1)};
        else if(page==2){
            if(t.Layers==0)entries[0]=("R3 添加贴花","无",-1);
            else{
                var d=t.marks[layer];
                entries=new[]{("层", $"{layer+1} / {t.Layers}",-1),("图形",Shapes[d.shape],-1),("投射面",Sides[d.side],-1),
                    ("水平位置",d.x.ToString(),-1),("垂直位置",d.y.ToString(),-1),("宽度",d.w.ToString(),-1),("高度",d.h.ToString(),-1),
                    ("旋转",d.angle+"°",-1),("颜色",d.rgb.ToString("X6"),d.rgb),("不透明度",d.alpha+"%",-1),
                    ("对侧同步",Toggle(d.pair),-1),("水平翻转",Toggle(d.reverse),-1),("隐藏",Toggle(d.hidden),-1),("文字",d.text??"",-1),("层顺序","← → 调整",-1)};
            }
        }else for(int i=0;i<6;i++){var s=book.Style(i);entries[i]=("样式 "+(i+1),s?.Filled==true?Model.All[s.model].code+"  "+s.design.Layers+" 层":"空白",-1);}
        for(int i=0;i<count;i++){var e=entries[start+i];Line(i*2,e.key);Line(i*2+1,e.value);paint[i]=e.rgb;}
        Line(16,Pages[page]);Line(17,$"方案 {"ABC"[bench.active]}    {t.Layers} / {Setup.MaxMarks} 层");
        Line(18,note.Length>0?note:bench.Dirty?"未保存":"当前涂装");Line(19,confirm==1?"放弃未保存的涂装？":"覆盖已有样式？");
        Line(20,page==2?"R3 添加   L3 删除   A 输入":page==3?"R3 保存样式   A 载入":"A 输入颜色代码");
        drive_paint_menu(1,page,row-start,count,confirm,text,paint);
    }
}
