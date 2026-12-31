using System;
using System.Runtime.InteropServices;
using SimGT;

// Calendar, entry restrictions, classified points and ties come from Series.
// The menu owns a draft only. An abandoned round never replaces the saved cup.
internal unsafe sealed class CupMenu
{
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern void drive_cups(int view,int cursor,int round,int flags,byte* lines);
    [DllImport(Native)] static extern int drive_round(int course,int paint,int redline);
    readonly DriverBook book;
    int model,serial,difficulty,position,start,row,view=1;
    bool directing,confirm,fresh;
    string note="";
    int stage;
    internal Series Entry{get;private set;}
    internal WeekendPlan Contract{get;private set;}
    Series current=>book.Tour;
    bool results=>current.round==4 && !fresh;
    bool locked=>current.Active||results;
    int slot=>locked?current.slot:book.EntrySlot(model,serial);
    int count=>locked?current.Count:current.Group.RegisteredCount(model,0);
    internal int Slot=>slot;
    internal CupMenu(DriverBook data,int level,int grid,int place,bool team){
        book=data;difficulty=level;start=grid;position=place;directing=team;
        Focus(current.cup);
    }
    void Focus(int cup,bool restart=false){
        book.SelectCup(cup);
        fresh=restart;confirm=false;view=1;row=0;
        model=locked?current.car:current.Group.Allows(book.Selected)?book.Selected:current.Group.models[0];
        serial=locked?current.vin:model==book.Selected?book.Vin:0;
        if(locked){difficulty=current.level;start=current.startMode;position=current.startPosition;directing=current.directing;}
        position=Math.Min(position,count);
    }
    internal void Resume(){
        book.RefreshCar();
        if(view==4)stage=book.Career.selected;
        else Focus(current.cup,fresh && Entry==null);
        note=book.State>=2?"SAVE FAILED   /   CHECK STORAGE":"";
        Show();
    }
    internal Series Prepare(){
        var t=new Series{cup=current.cup,car=model,vin=serial,slot=slot,level=difficulty,
                         startMode=start,startPosition=position,directing=directing};
        if(current.Active){
            t.round=current.round;t.registered=current.registered;t.legacy=current.legacy;
            Array.Copy(current.points,t.points,8);Array.Copy(current.history,t.history,4);
        }
        return t;
    }
    static int Roll(int v,int step,int n)=>(v+step+n)%n;
    void Change(int dir){
        if(row==0&&!locked){
            var g=current.Group;
            model=g.Open?Roll(model,dir,Model.All.Length):
                g.models[Roll(Array.IndexOf(g.models,model),dir,g.models.Length)];
            serial=model==book.Selected?book.Vin:0;
            position=Math.Min(position,count);
        }
        if(row==1)directing=!directing;
        if(row==2&&!locked)difficulty=Roll(difficulty,dir,Session.Levels);
        if(row==3)start=Roll(start,dir,4);
        if(row==4)position=Roll(position,dir,count+1);
    }
    internal enum Result { Stay, Back, Start, Workshop }
    // The command season always uses the selected garage vehicle. Open
    // stages and promotion goals come from TeamCareer, never from the menu.
    internal void CareerPage(){
        view=4;stage=book.Career.selected;confirm=false;Contract=null;Entry=null;
    }
    Result CareerInput(int key){
        int chapter=stage/3;
        var career=book.Career;
        if(key==1||key==2)stage=chapter*3+Roll(stage%3,key==1?-1:1,3);
        if(key>=3 && key<=6){
            chapter=Roll(chapter,key==3||key==5?-1:1,TeamRound.Chapters);
            stage=career.Next/3==chapter?career.Next:chapter*3;
        }
        if(key==8)stage=career.Next;
        if(key==11){
            if(!career.Open(stage))note="LOCKED   /   COMPLETE PRIOR GOALS";
            else if(book.State>=2)note="CHECK STORAGE BEFORE START";
            else{
                Contract=WeekendPlan.ForCommand(stage);
                Entry=null;
                if(drive_round(Contract.course,book.Paint,(int)new Spec(book.Tune).limit)==0)
                    throw new InvalidOperationException("Cannot load command round");
                Hide();return Result.Start;
            }
        }
        Show();return Result.Stay;
    }
    internal Result Input(int key){
        note="";
        if(key==14){CareerPage();Show();return Result.Stay;}
        if(confirm){
            if(key==12)confirm=false;
            if(key==11){
                if(book.ResetCup())Focus(current.cup);
                else note="COULD NOT RESET   /   CHECK STORAGE";
                confirm=false;
            }
        } else if(key==12){
            if(view!=1){view=1;row=0;}
            else {Hide();return Result.Back;}
        } else if(key==7){
            if(view==3)CareerPage();
            else {view=view%4+1;row=0;}
        } else if(view==4)return CareerInput(key);
        else if(key==5||key==6){
            Focus(Roll(current.cup,key==6?1:-1,Championship.All.Length));
        } else if(view==3){
            if(key==1||key==2)row=Roll(row,key==2?1:-1,3);
            if(key==11)note=book.Train(row)?"TRAINING SAVED":book.State>=2?"CHECK STORAGE":"NO POINT AVAILABLE";
        } else if(view==1){
            if(key==1||key==2)row=Roll(row,key==2?1:-1,5);
            if(key==3||key==4)Change(key==4?1:-1);
            if(key==8)directing=!directing;
            if(key==9 && book.State<2){
                book.ChooseEntry(model,serial);
                Hide();return Result.Workshop;
            }
            if(key==10&&current.Active)confirm=true;
            if(key==11){
                if(results)Focus(current.cup,true);
                else if(book.State>=2)note="CHECK STORAGE BEFORE STARTING A SEASON";
                else {
                    Contract=null;Entry=Prepare();
                    int venue=Entry.Plan().course;
                    var spec=new Spec(book.Prepared(Entry));
                    if(drive_round(venue,book.EntryPaint(model,serial),(int)spec.limit)==0)
                        throw new InvalidOperationException("Cannot load cup round");
                    Hide();return Result.Start;
                }
            }
        }
        Show();return Result.Stay;
    }
    static readonly string[] levels={"BEGINNER","CASUAL","STANDARD","ADVANCED","EXPERT"};
    static readonly string[] starts={"STANDING","ROLLING 12 M","ROLLING 16 M","ROLLING 22 M"};
    static readonly string[] hours={"DAWN","MORNING","NOON","DUSK","NIGHT","CYCLE"};
    static readonly string[] skies={"CLEAR","CLEAR","RAIN","SHOWERS","CLEARING","STORM","DYNAMIC","CLOUDY"};
    static void Hide()=>drive_cups(0,0,0,0,null);
    static readonly string[] chapters={"ROOKIE","REGIONAL","INTERNATIONAL","PROFESSIONAL","WORLD FINALS"};
    static readonly string[] tasks={"PUSH TIME   /   SEC","CLEAN PASSES","CLEAN LAPS","SAVE TIME   /   SEC","SUCCESSFUL CALLS","PIT AND CLEAN LAP","RACE WIN","SAFE LAPS"};
    void ShowCareer(){
        int chapter=stage/3;
        var c=book.Career;
        var r=TeamRound.Calendar[stage];
        var t=new string[32];
        t[0]="B-SPEC    /    "+chapters[chapter];
        t[1]=$"{chapter+1} / {TeamRound.Chapters}";
        t[2]=Model.All[book.Selected].name;
        t[3]=c.Champion?"CHAMPION":$"GRADE {c.Grade}    /    {c.Points} OF {3*c.marks.Length} GOALS";
        t[4]=$"CHAPTER     {c.ChapterScore(chapter)} / {TeamCareer.Required(chapter)} GOALS    +    ALL 3 FINISHES";
        t[5]=tasks[(int)r.task]+"    "+r.goal;
        t[6]=$"FINISH P{r.target} OR HIGHER";
        t[7]=$"{r.laps} LAP{(r.laps==1?"":"S")}   /   {r.grid} CARS   /   {skies[(int)r.weather]}   /   {hours[(int)r.hour]}";
        t[8]=$"{TeamCareer.Bonus(stage)} CR PER NEW GOAL";
        t[9]=note!=""?note:c.Open(stage)?$"{book.Balance} CR":"LOCKED";
        for(int i=0;i<3;i++){
            int n=chapter*3+i;
            var next=TeamRound.Calendar[n];
            t[10+i]=$"{n+1:00}    {Tracks.Venues[next.venue]}";
            t[14+i]=!c.Open(n)?"LOCKED":c.best[n]==0?"READY":$"BEST P{c.best[n]}    /    {TeamCareer.Count(c.marks[n])} OF 3";
        }
        t[17]=r.Mode==Discipline.Endurance?"FINISH   /   PIT REQUIRED":"FINISH THE RACE";
        t[18]=$"LV {book.Team.Level(0)}    /    {book.Team.Available} TRAINING PTS";
        Publish(t,stage%3,stage,c.marks[stage]|(c.Open(stage)?8:0));
    }
    void Show(){
        if(view==4){ShowCareer();return;}
        var s=locked?current:Prepare();
        var car=Model.All[model];
        var spec=new Spec(book.Prepared(s));
        var team=book.Team;
        string[] text=new string[32];
        text[0]=s.Group.category;
        text[1]=$"{s.cup+1:00} / {Championship.All.Length:00}";
        text[2]=car.name;text[3]=directing?"B-SPEC":"DRIVE";
        text[4]=levels[difficulty];text[5]=starts[start];
        text[6]=position>0?"P"+position:"AUTO";
        string source=book.Copies(model)>0?$"VIN {serial:0000}":"LOAN";
        text[7]=$"{source}    /    SETUP {(char)('A'+slot)}    /    {MathF.Round(spec.PP)} PP";
        text[8]=$"{count} CARS    /    {book.Balance} CR";
        text[9]=note!=""?note:results?$"FINAL P{s.Position(0)}     /     {s.points[0]} PTS":
            current.Active?$"ROUND {s.round+1}    /    P{s.Position(0)}     /     {s.points[0]} PTS":
            book.Trophy>0?$"BEST P{book.Trophy}     /     {book.Titles} TITLES":"NEW SEASON";
        for(int i=0;i<4;i++){
            var p=s.Round(i);
            text[10+i]=Tracks.Venues[p.course];
            text[14+i]=$"{p.Length} LAPS    /    {skies[(int)p.sky]}    /    {hours[(int)p.TimeOfDay]}";
            if(i<s.round)text[14+i]+=$"    /    P{s.history[i]}";
        }
        for(int i=0;i<s.Count;i++){
            int place=s.Position(i);
            text[17+place]=$"{place:00}    {Session.DriverName(i)}     /     {s.points[i]} PTS";
        }
        int level=team.Level(0,out int xp,out int target);
        text[26]=$"LV {level}     /     {xp} / {target} XP     /     {team.Available} FREE";
        string[] branches={"LINE","BATTLE","STINT"};
        for(int i=0;i<3;i++)text[27+i]=$"{branches[i]}     {team.training[i]} / {TeamBook.MaxTraining}";
        text[30]=$"{team.drivers[0].starts} STARTS    /    {team.drivers[0].podiums} PODIUMS";
        text[31]=results?"A   NEW SEASON":s.Active?"A   CONTINUE":"A   START";
        Publish(text,row,s.round,(confirm?1:0)|(locked?2:0)|(results?4:0));
    }
    void Publish(string[] text,int cursor,int round,int flags){
        byte* lines=stackalloc byte[32*64];
        new Span<byte>(lines,32*64).Clear();
        for(int i=0;i<text.Length;i++)Drive.Label(lines+i*64,64,text[i]??"");
        drive_cups(view,cursor,round,flags,lines);
    }
}
