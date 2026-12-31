using System;
using System.Runtime.InteropServices;
using SimGT;

// The game owns the draft, cost, history and commit. The native HUD receives a
// short list of display strings only when a button changes the workshop.
internal sealed unsafe class WorkshopMenu
{
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern void drive_sheet(byte* labels,int count,int selected,int active,int flags);
    enum Ask { None, Pay, Discard, Copy, Reset }
    readonly DriverBook book;
    readonly WorkshopSession bench;
    readonly string[] labels=new string[32];
    readonly string[] pages={"动力改装","轮胎与制动","悬挂","变速箱","差速器","空气动力",
                             "工程设定","减震与防倾杆","差速器微调","预设","车身与轮圈"};
    static readonly string[] Presets={"原厂设定","抓地力","极速","湿地"};
    Ask confirm;
    string status="";
    int page,row,count;
    internal WorkshopMenu(DriverBook owner,int slot=-1,Setup draft=null){
        book=owner;bench=owner.OpenWorkshop();
        if(slot>=0)bench?.Switch(slot);
        if(draft!=null&&bench!=null)bench.Set(draft.Copy());
    }
    internal bool Input(int key){
        if(bench==null){book.Show();return false;}
        status="";
        if(confirm!=Ask.None){
            if(key==12)confirm=Ask.None;
            else if(key==11){
                var yes=confirm;confirm=Ask.None;
                if(yes==Ask.Discard)return Close();
                if(yes==Ask.Copy)bench.Duplicate((bench.active+1)%3);
                if(yes==Ask.Reset)bench.Reset();
                if(yes==Ask.Pay && Save())return Close();
            }
        } else switch(key){
            case 1:row=(row+count-1)%count;break;
            case 2:row=(row+1)%count;break;
            case 3:case 4:
                var edit=bench.Edit.Copy();
                Fields(edit,key==4?1:-1);
                edit.NormaliseSpec();
                bench.Set(edit);
                break;
            case 5:case 6:page=(page+pages.Length+(key==6?1:-1))%pages.Length;row=0;break;
            case 7:bench.Switch((bench.active+1)%3);break;
            case 8:confirm=Ask.Copy;break;
            case 9:bench.Undo();break;
            case 10:confirm=Ask.Reset;break;
            case 11:
                if(bench.Price>book.Balance)status="余额不足";
                else if(bench.Price>0)confirm=Ask.Pay;
                else if(Save())return Close();
                break;
            case 12:
                if(!bench.Dirty)return Close();
                confirm=Ask.Discard;break;
        }
        Refresh();
        return true;
    }
    internal Setup Preview=>bench?.Edit;
    bool Save(){
        if(bench.Store())return true;
        status="保存失败，保留当前修改";
        return false;
    }
    bool Close(){
        drive_sheet(null,0,0,0,0);
        book.RefreshCar();
        return false;
    }
    void Fields(Setup t,int step){
        var m=Model.All[t.car];
        count=0;
        void Item(string name,string value){
            labels[10+2*count]=name;labels[11+2*count]=value;count++;
        }
        void Dial(string name,ref int n,string unit="",float factor=1,string fmt="0"){
            if(row==count && step!=0)n+=step;
            Item(name,(n*factor).ToString(fmt)+unit);
        }
        switch(page){
            case 0:
                Dial(m.Electric?"电机控制器":"ECU",ref t.ecu);
                Dial(m.Electric?"动能回收器":"进气",ref t.intake);
                Dial(m.Electric?"逆变器":"排气",ref t.exhaust);
                Dial(m.Electric?"驱动电机":"涡轮套件",ref t.turbo);
                Dial(m.Electric?"轻量转子":"飞轮",ref t.flywheel);
                Dial("车身减重",ref t.weight);
                Dial("制动套件",ref t.brakes);
                Dial("制动散热",ref t.cooling);
                break;
            case 1:
                if(row==0 && step!=0)t.tyre=(int)Compound.Next((Tyre)t.tyre,step);
                Item("轮胎",Compound.All[t.tyre].name+"   /   "+Compound.All[t.tyre].code);
                Dial("前轮冷胎压",ref t.pressureF," kPa");
                Dial("后轮冷胎压",ref t.pressureR," kPa");
                Dial("前轮制动力分配",ref t.bias,"%");
                Dial("刹车片",ref t.pads);
                Dial("手刹力度",ref t.handForce);
                break;
            case 2:
                Dial("车身高度",ref t.ride," mm");
                Dial("前弹簧刚度",ref t.springF,"%");
                Dial("后弹簧刚度",ref t.springR,"%");
                Dial("减震阻尼",ref t.damping,"%");
                Dial("前防倾分配",ref t.arb,"%");
                Dial("前外倾角",ref t.camberF,"°",-.1f,"0.0");
                Dial("后外倾角",ref t.camberR,"°",-.1f,"0.0");
                Dial("前束角",ref t.toeF,"°",.01f,"0.00");
                Dial("后束角",ref t.toeR,"°",.01f,"0.00");
                break;
            case 3:
                Dial("终传比",ref t.finalDrive,"",m.gearbox*.01f,"0.000");
                for(int j=1;j<=m.Gears;j++){
                    int gear=t.Gear(j);
                    float ratio=m.ratios[j-1];
                    Dial(m.Direct?"驱动电机减速比":j+" 挡齿比",ref gear,"",ratio*.01f,"0.000");
                    if(step!=0 && row==j){
                        if(j<m.Gears)gear=Math.Max(gear,(int)MathF.Ceiling(m.ratios[j]*t.Gear(j+1)/(.942f*ratio)));
                        t.SetGear(j,gear);
                    }
                }
                break;
            case 4:
                Dial("限滑差速器",ref t.lsd,"%");
                if(m.Electric||m.eCVT)Dial("松电门回收力度",ref t.response,"%");
                if(t.CanAngleKit){
                    Dial("限滑片",ref t.clutchLsd);
                    Dial("转向机",ref t.rack);
                }
                if(m.drive==SimGT.Drive.AWD){
                    if(row==count && step!=0)t.centre=1-t.centre;
                    Item(m.ElectricFront?"前轴电机":"四驱控制",t.centre==0?"动态":"固定");
                    if(t.centre==0)Dial("前轴介入强度",ref t.response,"%");
                    else Dial("前轴扭矩分配",ref t.driveSplit,"%");
                }
                break;
            case 5:
                Dial("前部套件",ref t.splitter);
                Dial("侧裙",ref t.skirts);
                Dial("扩散器",ref t.diffuser);
                Dial("尾翼",ref t.wing);
                if(t.wing!=0)Dial("尾翼角度设定",ref t.downforce,"%");
                if(t.FrontDevice)Dial("前下压力修正",ref t.frontAero);
                break;
            case 6:
                Dial("配重",ref t.ballast," kg");
                Dial("配重位置",ref t.ballastPosition);
                Dial("动力限制",ref t.powerCut,"%");
                if(!m.Electric)Dial("进气限制",ref t.restrictor,"%");
                if(t.TurboFitted){
                    Dial("增压特性",ref t.turboBand);
                    Dial("偏时点火",ref t.antiLag);
                }
                break;
            case 7:
                Dial("前压缩阻尼",ref t.bumpF);
                Dial("后压缩阻尼",ref t.bumpR);
                Dial("前回弹阻尼",ref t.reboundF);
                Dial("后回弹阻尼",ref t.reboundR);
                Dial("前防倾杆刚度",ref t.barF);
                Dial("后防倾杆刚度",ref t.barR);
                Dial("后轴高度调整",ref t.rearHeight," mm");
                break;
            case 8:
                Dial("预紧力",ref t.preload);
                Dial("加速锁止",ref t.driveLock);
                Dial("减速锁止",ref t.coastLock);
                if(m.drive==SimGT.Drive.AWD)Dial("前轴锁止修正",ref t.frontLock);
                break;
            case 10:
                if(row==0&&step!=0)t.rims=Math.Clamp(t.rims+step,0,WheelDesign.All.Length-1);
                Item("轮圈",t.Wheel.name);
                Dial("轮拱宽体",ref t.arches);
                Dial("悬挂支柱",ref t.strut);
                Dial("前轮加宽",ref t.sectionF," mm");
                Dial("后轮加宽",ref t.sectionR," mm");
                Dial("前轴轮圈偏移",ref t.seatF," mm");
                Dial("后轴轮圈偏移",ref t.seatR," mm");
                if(t.car==3)Dial("硬顶",ref t.roof);
                break;
            case 9:
                if(step!=0)t.Preset(row);
                foreach(string preset in Presets)Item(preset,"‹   应用   ›");
                break;
        }
    }

    void Refresh(){
        Setup t=bench.Edit;
        Fields(t,0);
        row=Math.Min(row,count-1);
        var spec=new Spec(t);
        var before=new Spec(bench.Original);
        labels[0]=$"{page+1:00} / {pages.Length}    {pages[page]}";
        labels[1]=$"{before.PP:0}    >    {spec.PP:0}";
        labels[2]=$"{before.hp:0}    >    {spec.hp:0}";
        labels[3]=$"{before.mass:0}    >    {spec.mass:0}";
        labels[4]=Compound.All[t.tyre].code+(((1<<t.tyre)&book.Tyres)!=0?"    已有":"    新购");
        labels[5]=bench.Price+" CR";
        labels[6]=confirm switch{
            Ask.Pay=>"购买轮胎并保存  "+bench.Price+" Cr.？",
            Ask.Discard=>"放弃未保存的修改？",
            Ask.Copy=>"复制设定 "+(char)('A'+bench.active)+" 到 "+(char)('A'+(bench.active+1)%3)+"？",
            Ask.Reset=>"恢复原厂设定 "+(char)('A'+bench.active)+"？",
            _=>status
        };
        labels[7]=bench.Dirty?"尚未保存":"已保存";
        labels[8]=book.Owned?$"VIN {book.Vin:0000}":"借用车";
        labels[9]=$"{book.Balance-bench.Price} CR";
        byte* text=stackalloc byte[32*48];
        for(int i=0;i<10+count*2;i++)Drive.Caption(text+i*48,48,labels[i]);
        drive_sheet(text,count,row,bench.active,(confirm!=Ask.None?1:0)|(bench.CanUndo?2:0)|(bench.Dirty?4:0));
    }
}
