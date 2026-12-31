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
    readonly string[] pages={"POWER","TYRES AND BRAKES","SUSPENSION","TRANSMISSION","DIFFERENTIAL","AERODYNAMICS",
                             "ENGINEERING","DAMPERS AND BARS","FINE ADJUSTMENTS","PRESETS"};
    static readonly string[] TyreNames={"COMFORT MEDIUM","SPORT MEDIUM","RACING SOFT","RACING HARD","WET",
        "COMFORT HARD","COMFORT SOFT","SPORT HARD","SPORT SOFT","RACING MEDIUM","INTERMEDIATE","DRIFT"};
    static readonly string[] Presets={"STOCK SETTINGS","GRIP","TOP SPEED","WET"};
    Ask confirm;
    string status="";
    int page,row,count;
    internal WorkshopMenu(DriverBook owner,int slot=-1){
        book=owner;bench=owner.OpenWorkshop();
        if(slot>=0)bench?.Switch(slot);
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
                if(bench.Price>book.Balance)status="INSUFFICIENT CREDIT";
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
    bool Save(){
        if(bench.Store())return true;
        status="SAVE FAILED   /   DRAFT HELD";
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
                Dial(m.Electric?"MOTOR CONTROL":"ECU",ref t.ecu);
                Dial(m.Electric?"REGENERATION":"INTAKE",ref t.intake);
                Dial(m.Electric?"INVERTER":"EXHAUST",ref t.exhaust);
                Dial(m.Electric?"MOTOR":"TURBO",ref t.turbo);
                Dial(m.Electric?"LIGHT ROTOR":"FLYWHEEL",ref t.flywheel);
                Dial("WEIGHT REDUCTION",ref t.weight);
                Dial("BRAKE KIT",ref t.brakes);
                Dial("BRAKE COOLING",ref t.cooling);
                break;
            case 1:
                if(row==0 && step!=0)t.tyre=(int)Compound.Next((Tyre)t.tyre,step);
                Item("COMPOUND",TyreNames[t.tyre]+"   /   "+Compound.All[t.tyre].code);
                Dial("FRONT PRESSURE",ref t.pressureF," kPa");
                Dial("REAR PRESSURE",ref t.pressureR," kPa");
                Dial("FRONT BRAKE BIAS",ref t.bias,"%");
                Dial("BRAKE PADS",ref t.pads);
                Dial("HANDBRAKE OFFSET",ref t.handForce);
                break;
            case 2:
                Dial("RIDE HEIGHT",ref t.ride," mm");
                Dial("FRONT SPRINGS",ref t.springF,"%");
                Dial("REAR SPRINGS",ref t.springR,"%");
                Dial("DAMPING",ref t.damping,"%");
                Dial("FRONT ROLL BALANCE",ref t.arb,"%");
                Dial("FRONT CAMBER",ref t.camberF," DEG",-.1f,"0.0");
                Dial("REAR CAMBER",ref t.camberR," DEG",-.1f,"0.0");
                Dial("FRONT TOE",ref t.toeF," DEG",.01f,"0.00");
                Dial("REAR TOE",ref t.toeR," DEG",.01f,"0.00");
                break;
            case 3:
                Dial("FINAL DRIVE",ref t.finalDrive,"",m.gearbox*.01f,"0.000");
                for(int j=1;j<=m.Gears;j++){
                    int gear=t.Gear(j);
                    float ratio=m.ratios[j-1];
                    Dial(m.Direct?"REDUCTION":"GEAR "+j,ref gear,"",ratio*.01f,"0.000");
                    if(step!=0 && row==j){
                        if(j<m.Gears)gear=Math.Max(gear,(int)MathF.Ceiling(m.ratios[j]*t.Gear(j+1)/(.942f*ratio)));
                        t.SetGear(j,gear);
                    }
                }
                break;
            case 4:
                Dial("LIMITED SLIP",ref t.lsd,"%");
                if(m.Electric||m.eCVT)Dial("LIFT OFF REGEN",ref t.response,"%");
                if(t.CanAngleKit){
                    Dial("CLUTCH PLATES",ref t.clutchLsd);
                    Dial("STEERING RACK",ref t.rack);
                }
                if(m.drive==SimGT.Drive.AWD){
                    if(row==count && step!=0)t.centre=1-t.centre;
                    Item(m.ElectricFront?"FRONT MOTOR":"AWD CONTROL",t.centre==0?"DYNAMIC":"FIXED");
                    if(t.centre==0)Dial("FRONT RESPONSE",ref t.response,"%");
                    else Dial("FRONT SHARE",ref t.driveSplit,"%");
                }
                break;
            case 5:
                Dial("SPLITTER",ref t.splitter);
                Dial("SIDE SKIRTS",ref t.skirts);
                Dial("DIFFUSER",ref t.diffuser);
                Dial("REAR WING",ref t.wing);
                if(t.wing!=0)Dial("REAR DOWNFORCE",ref t.downforce,"%");
                if(t.FrontDevice)Dial("FRONT AERO OFFSET",ref t.frontAero);
                break;
            case 6:
                Dial("BALLAST",ref t.ballast," KG");
                Dial("BALLAST POSITION",ref t.ballastPosition);
                Dial("POWER CUT",ref t.powerCut,"%");
                if(!m.Electric)Dial("RESTRICTOR",ref t.restrictor,"%");
                if(t.TurboFitted){
                    Dial("TURBO BAND",ref t.turboBand);
                    Dial("ANTI LAG",ref t.antiLag);
                }
                break;
            case 7:
                Dial("FRONT BUMP",ref t.bumpF);
                Dial("REAR BUMP",ref t.bumpR);
                Dial("FRONT REBOUND",ref t.reboundF);
                Dial("REAR REBOUND",ref t.reboundR);
                Dial("FRONT ROLL BAR",ref t.barF);
                Dial("REAR ROLL BAR",ref t.barR);
                Dial("REAR RIDE OFFSET",ref t.rearHeight," MM");
                break;
            case 8:
                Dial("PRELOAD OFFSET",ref t.preload);
                Dial("DRIVE LOCK OFFSET",ref t.driveLock);
                Dial("COAST LOCK OFFSET",ref t.coastLock);
                if(m.drive==SimGT.Drive.AWD)Dial("FRONT LOCK OFFSET",ref t.frontLock);
                break;
            case 9:
                if(step!=0)t.Preset(row);
                foreach(string preset in Presets)Item(preset,"<   APPLY   >");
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
        labels[4]=Compound.All[t.tyre].code+(((1<<t.tyre)&book.Tyres)!=0?"    OWNED":"    NEW");
        labels[5]=bench.Price+" CR";
        labels[6]=confirm switch{
            Ask.Pay=>"BUY TYRES AND SAVE FOR "+bench.Price+" CR?",
            Ask.Discard=>"DISCARD ALL UNSAVED CHANGES?",
            Ask.Copy=>"COPY "+(char)('A'+bench.active)+" ONTO "+(char)('A'+(bench.active+1)%3)+"?",
            Ask.Reset=>"RESTORE FACTORY SETUP IN "+(char)('A'+bench.active)+"?",
            _=>status
        };
        labels[7]=bench.Dirty?"UNSAVED CHANGES":"SAVED";
        labels[8]=book.Owned?$"VIN {book.Vin:0000}":"LOAN CAR";
        labels[9]=$"{book.Balance-bench.Price} CR";
        byte* text=stackalloc byte[32*48];
        for(int i=0;i<10+count*2;i++)Drive.Label(text+i*48,48,labels[i]);
        drive_sheet(text,count,row,bench.active,(confirm!=Ask.None?1:0)|(bench.CanUndo?2:0)|(bench.Dirty?4:0));
    }
}
