using System;
using System.IO;
using SimGT;

// Following the v6 team tail, in the SAME verified, alternating write. An
// old NX profile had no licence data; its other fields remain untouched.
internal sealed unsafe partial class DriverBook
{
#if !SWITCH_NX
    internal byte[] ExportFixture()=>Pack();
#endif
    [System.Runtime.InteropServices.DllImport(Native)] static extern int drive_test_fixture(byte* src,int bytes);
    // Called solely after the native scratch directory has been established.
    internal static bool ImportTestRecord(byte[] raw){
        if(raw==null||raw.Length<Words*4||raw.Length>Limit)return false;
        fixed(byte* src=raw)return drive_test_fixture(src,raw.Length)==1;
    }
    const int SchoolMagic=0x37414353;
    internal SchoolBook School=>pilot.school;
    internal void RememberLesson(int id){
        if(!School.Available(id)||School.lesson==id)return;
        School.lesson=id;dirty=true;
    }
    const int GuideMagic=0x38475553;
    internal int FreeReference=>pilot.ghost?School.reference+1:0;
    internal bool SetGuideSettings(bool follow,int advance,bool resync,int free=-1){
        if(readOnly)return false;
        var b=School;var old=(b.follow,b.advance,b.resetAtSector,pilot.ghost,b.reference);
        b.follow=follow;b.advance=Math.Clamp(advance,0,20);b.resetAtSector=resync;
        if(free>=0){pilot.ghost=free!=0;if(pilot.ghost)b.reference=free-1;}
        dirty=true;Checkpoint();
        if(State<2)return true;(b.follow,b.advance,b.resetAtSector,pilot.ghost,b.reference)=old;dirty=false;return false;
    }
    void WriteGuideSettings(BinaryWriter w){
        w.Write(GuideMagic);w.Write((byte)School.advance);w.Write(School.follow);w.Write(School.resetAtSector);
    }
    static void ReadGuideSettings(BinaryReader r,Pilot pilot){
        if(r.ReadInt32()!=GuideMagic)throw new InvalidDataException("Guide options");
        var b=pilot.school;var a=r.ReadByte();var f=r.ReadByte();var s=r.ReadByte();
        if(a>20||f>1||s>1)throw new InvalidDataException("Guide options range");
        b.advance=a;b.follow=f!=0;b.resetAtSector=s!=0;
    }
    void WriteSchool(BinaryWriter w){
        var b=School;
        w.Write(SchoolMagic);w.Write(b.syllabus);w.Write(b.lesson);w.Write(b.acquired);
        w.Write(b.times.Length);
        for(int i=0;i<b.times.Length;i++){w.Write(b.times[i]);w.Write((byte)b.medals[i]);}
        w.Write(b.standard.Length);foreach(float t in b.standard)w.Write(t);
    }
    static void ReadSchool(BinaryReader r,Pilot p){
        if(r.ReadInt32()!=SchoolMagic)throw new InvalidDataException("Licence header");
        var b=p.school;b.syllabus=r.ReadInt32();b.lesson=r.ReadInt32();b.acquired=r.ReadInt32();
        if(b.syllabus!=2||(uint)b.lesson>=DrivingSchool.Count||((uint)b.acquired>>(2*DrivingSchool.Stages))!=0||
           r.ReadInt32()!=DrivingSchool.Count)throw new InvalidDataException("Licence edition");
        for(int i=0;i<b.times.Length;i++){
            float t=r.ReadSingle();int m=r.ReadByte();
            if(!float.IsFinite(t)||t<0||t>DrivingSchool.Marks[i].Timeout||m>3||t==0&&m!=0)
                throw new InvalidDataException("Licence result");
            b.times[i]=t;b.medals[i]=m;
        }
        if(r.ReadInt32()!=b.standard.Length)throw new InvalidDataException("Benchmark venues");
        for(int i=0;i<b.standard.Length;i++){
            float t=r.ReadSingle();if(!float.IsFinite(t)||t<0)throw new InvalidDataException("Benchmark time");b.standard[i]=t;
        }
        b.Validate();
    }

    internal bool SettleStandard(int course,LessonRun run,Road road,out ResultSlip slip){
        slip=new ResultSlip(0,0,false);
        if(readOnly||run?.Valid!=true||!run.job.Lap||run.job.course!=course||run.job.car!=DrivingSchool.ReferenceCar||
            run.job.sky!=Sky.Day||run.job.period!=DayPart.Noon)return false;
        Checkpoint();if(State>=2)return false;
        float old=School.standard[course];slip=School.Standard(course,run,road);
        if(!slip.improved)return true;
        dirty=true;Checkpoint();
        if(State<2)return true;
        School.standard[course]=old;dirty=false;slip=new ResultSlip(0,0,false);Show();return false;
    }
    // Returning false means the UI must NOT say the reward was paid.
    internal bool SettleSchool(int id,LessonRun run,out ResultSlip slip){
        slip=new ResultSlip(0,0,false);
        if(run==null||!run.Valid||!School.Available(id)||run.job!=DrivingSchool.Lessons[id]||readOnly)return false;
        Checkpoint();if(State>=2)return false;
        byte[] before=Pack();
        pilot.credits=Balance;
        slip=pilot.LessonResult(id,run); // desktop pays only medal improvements; restores previous VIN
        bool room=pilot.deliveries.Length<=MaxExtra;
        if(room){
            Balance=pilot.credits;
            for(int m=0;m<pilot.registered.Length;m++)if(pilot.registered[m])data[Stock+m]|=4;
            for(int j=data[Extras];j<pilot.deliveries.Length;j++)data[Extras+1+j]=pilot.deliveries[j]<<2;
            data[Extras]=pilot.deliveries.Length;
            dirty=slip.improved||slip.paid!=0||slip.gift>=0||slip.goldGift>=0;
            Checkpoint();
            if(State<2){
                if(slip.gift>=0)drive_offer(slip.gift,ShowroomStock.Price(slip.gift),Copies(slip.gift));
                if(slip.goldGift>=0)drive_offer(slip.goldGift,ShowroomStock.Price(slip.goldGift),Copies(slip.goldGift));
                Show();return true;
            }
        }
        Buffer.BlockCopy(before,0,data,0,Words*4);
        pilot=Unpack(data,before,before.Length,revision:Version);dirty=false;
        slip=new ResultSlip(0,0,false);Show();return false;
    }
}
