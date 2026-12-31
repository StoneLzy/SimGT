using System;
using System.IO;
using SimGT;

// Following the v6 team tail, in the SAME verified, alternating write. An
// old NX profile had no licence data; its other fields remain untouched.
internal sealed unsafe partial class DriverBook
{
    const int SchoolMagic=0x37414353;
    internal SchoolBook School=>pilot.school;
    internal void RememberLesson(int id){
        if(!School.Available(id)||School.lesson==id)return;
        School.lesson=id;dirty=true;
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
