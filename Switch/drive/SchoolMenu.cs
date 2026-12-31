using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SimGT;

internal sealed unsafe class SchoolMenu
{
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern void drive_school(int view,int row,int flags,byte* lines);
    [DllImport(Native)] static extern int drive_school_scene(int course,int redline,int watch);
    [DllImport(Native)] static extern void drive_school_marks(float* vertices,int count);
    const int Width=384,Lines=24;
    readonly DriverBook book;
    internal int Id{get;private set;}
    internal int ReturnCourse{get;private set;}
    internal bool Watching{get;private set;}
    internal int View{get;private set;} // 1 board, 2 driving, 3 report
    internal ResultSlip Result{get;private set;}
    internal bool Saved{get;private set;}
    internal Lesson Job=>DrivingSchool.Lessons[Id];
    static string Medal(int value)=>value switch {3=>"金牌",2=>"银牌",1=>"铜牌",_=>"未获奖牌"};
    static string Seconds(float t)=>t>0?t.ToString("F3")+" 秒":"暂无成绩";
    static string Why(Verdict v)=>v switch {
        Verdict.Clean=>"有效成绩",Verdict.Overshoot=>"越过了停车框末端",Verdict.Limits=>"四轮越出赛道",
        Verdict.Wall=>"碰撞护栏或车辆",Verdict.Pit=>"进入了维修通道",Verdict.Reverse=>"车辆逆向行驶",
        Verdict.Gate=>"未通过规定的蓝门",Verdict.Time=>"超过考核时限",Verdict.Reset=>"重置车辆",_=>"考核中"};
    internal SchoolMenu(DriverBook b){book=b;Id=b.School.lesson;}
    internal enum Action { None,Start,FinishRun,Close,Release }
    internal Action Input(int key,Weekend current){
        if(View==0){View=1;Show();return Action.None;}
        if(View==2){
            if(key==12)return Return();
            if(key==16)return Action.Release;
            if(key==17)return Launch(Watching); // paused retry / recover
            if(key==18 && Watching)return Launch(false);
            return Action.None;
        }
        if(View==3){
            if(key==12)return Return();
            if(key==11)return Launch(false);
            if(key==8)return Launch(true);
            if(key==9){
                int next=book.School.Next(Id);
                if(next>=0){Id=next;return Return();}
            }
            return Action.None;
        }
        if(key==12){View=0;drive_school(0,0,0,null);return Action.Close;}
        if(key==11||key==8)return Launch(key==8);
        int grade=Id/DrivingSchool.PerStage,row=Id%DrivingSchool.PerStage;
        if(key==1||key==2)row=(row+(key==1?9:1))%10;
        if(key==3||key==4||key==5||key==6)grade=(grade+(key==3||key==5?9:1))%10;
        Id=grade*10+row;Show();return Action.None;
    }
    Action Return(){
        View=1;Watching=false;Result=default;
        ReturnCourse=drive_school_scene(-1,0,0)-1;
        if(ReturnCourse<0)throw new InvalidOperationException("Returning to garage circuit failed");
        book.RefreshCar();Show();return Action.FinishRun;
    }
    Action Launch(bool watch){
        if(!book.School.Available(Id)){Show();return Action.None;}
        var job=Job;
        if(drive_school_scene(job.course,(int)new Spec(job.Loan()).limit,watch?1:0)==0)
            throw new InvalidOperationException("Cannot load lesson circuit");
        Watching=watch;book.RememberLesson(Id);
        View=2;Result=default;Saved=false;Show();return Action.Start;
    }
    internal void Assess(Weekend game){
        if(View!=2||game.SchoolId!=Id||!game.Attempt.Done)return;
        var a=game.Attempt;
        Result=new ResultSlip(0,0,false);Saved=false;
        if(!Watching&&a.Valid){Saved=book.SettleSchool(Id,a,out var r);Result=r;}
        View=3;Show(a);
    }
    void Show(LessonRun a=null){
        byte* p=stackalloc byte[Width*Lines];
        new Span<byte>(p,Width*Lines).Clear();
        void Line(int n,string s)=>Drive.Caption(p+n*Width,Width,s);
        var b=book.School;var j=Job;var target=DrivingSchool.Marks[Id];
        int grade=Id/10;
        Line(0,DrivingSchool.Code(Id)+"  "+j.title);
        Line(1,(grade<5?"标准课程":"大师课程")+"    /    "+DrivingSchool.Grades[grade]+"    /    "+DrivingSchool.Themes[grade]);
        Line(2,ClubGame.TrackNames[j.course]+"    /    "+Model.All[j.car].name+"    /    "+ClubGame.RubberCodes[(int)j.Rubber]);
        Line(3,j.focus);
        // Split prose at characters, without shrinking extended instructions
        // into a single illegible line on handheld. Current curriculum is CJK.
        for(int k=0;k<4 && k*23<j.tip.Length;k++)Line(4+k,j.tip.Substring(k*23,Math.Min(23,j.tip.Length-k*23)));
        Line(8,$"金  {target.gold:F3}       银  {target.silver:F3}       铜  {target.bronze:F3}  秒");
        Line(9,"个人最佳   "+Seconds(b.times[Id])+"    /    "+Medal(b.medals[Id]));
        if(View==1){
            for(int k=0;k<10;k++){
                int n=grade*10+k;
                Line(10+k,$"{k+1:00}    {DrivingSchool.Lessons[n].title}    {(b.medals[n]>0?Medal(b.medals[n]):b.Available(n)?"":"未解锁")}");
            }
        } else if(a!=null){
            int rank=a.Valid?target.Medal(a.seconds):0;
            Line(10,Watching?"示范结束":a.Valid?Medal(rank):"本次未通过");
            Line(11,Why(a.reason)+"    /    "+Seconds(a.seconds));
            Line(12,Watching?"示范不写成绩，也不发奖励":!a.Valid?"没有记录本次成绩":!Saved?"成绩未保存":Result.paid>0?$"首次奖牌奖励    +{Result.paid:N0} CR":Result.improved?"刷新个人最佳":"没有重复发奖");
            if(Saved && (Result.gift>=0||Result.goldGift>=0)){
                Line(13,"取得 "+DrivingSchool.Codes[grade]+" 驾照");
                if(Result.gift>=0)Line(14,"完成课程赠车   "+Model.All[Result.gift].name);
                if(Result.goldGift>=0)Line(15,"全金赠车   "+Model.All[Result.goldGift].name);
            }
        }
        drive_school(View,Id%10,(Watching?1:0)|(b.Available(Id)?2:0)|(b.Next(Id)>=0?4:0),p);
    }

    // Emit road-conforming visual bars from the same station, width and gate
    // centres as LessonRun; no mesh collider can affect the physical score.
    internal void MarkRoad(Road road){
        var mesh=new List<float>();var task=Job;
        void Pt(float s,float d,float up,int colour){
            var n=road.At(s);var pos=n.Point(d);
            mesh.Add(pos.x);mesh.Add(n.Elevation(d)+.075f+up);mesh.Add(pos.z);mesh.Add(colour);
        }
        void Bar(float s,float l,float r,float depth,int colour){
            Pt(s,l,0,colour);Pt(s,r,0,colour);Pt(s+depth,r,0,colour);
            Pt(s,l,0,colour);Pt(s+depth,r,0,colour);Pt(s+depth,l,0,colour);
        }
        void Flag(float s,float d,int side,int c){
            Pt(s,d,0,c);Pt(s,d+.18f*side,0,c);Pt(s,d+.18f*side,1.4f,c);
            Pt(s,d,0,c);Pt(s,d+.18f*side,1.4f,c);Pt(s,d,1.4f,c);
            Pt(s,d,.92f,c);Pt(s,d+.64f*side,1.28f,c);Pt(s,d,1.4f,c);
        }
        for(int i=0;i<task.gates.Length;i++){
            int s=task.gates[i];float d=task.GateCentre(road,i),w=task.HalfWindow;
            Bar(s-.19f,d-w,d+w,.38f,0);Flag(s,d-w,-1,0);Flag(s,d+w,1,0);
        }
        if(!task.Lap){
            int e=task.finish;float w=road.At(e).width-(task.Stop?.35f:.23f);
            if(task.Stop){
                for(int j=0;j<task.box;j++){
                    Bar(e+j,-w,w,1,3);Bar(e+j,-w-.16f,-w,1,1);Bar(e+j,w,w+.16f,1,1);
                }
                Bar(e,-w,w,.38f,1);Bar(e+task.box-.38f,-w,w,.38f,2);
                Flag(e+task.box,-w,-1,2);Flag(e+task.box,w,1,2);
            }else{
                const int cells=24;
                for(int row=0;row<2;row++)for(int col=0;col<cells;col++)
                    Bar(e+(row-1)*2*w/cells,(2f*col/cells-1)*w,(2f*(col+1)/cells-1)*w,2*w/cells,(row+col)%2==0?4:5);
            }
            Flag(e,-w,-1,1);Flag(e,w,1,1);
        }
        var data=mesh.ToArray();
        fixed(float* v=data)drive_school_marks(v,data.Length/4);
    }
}
