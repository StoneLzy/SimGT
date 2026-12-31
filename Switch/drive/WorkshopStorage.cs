using System;
using System.IO;
using SimGT;

// The original record header stays at byte zero. Only a manual checkpoint
// serializes the workshop. Keep the full garage in memory while driving.
internal sealed unsafe partial class DriverBook
{
    // 438 possible VIN rows × 3 slots × 48 marks × ≤38 bytes, plus existing records.
    const int Limit=4*1024*1024;
    internal Setup Tune=>pilot.Tune;
    internal int Slot=>pilot.Slot;
    internal int Tyres=>pilot.Stock(pilot.Parked);
    internal bool Owned=>pilot.Owned(pilot.Parked);
    internal WorkshopSession OpenWorkshop(){
        // The desktop garage also offers the workshop for free test drives.
        if(readOnly)return null;
        Checkpoint();
        if(failed||readOnly)return null;
        pilot.credits=Balance;
        return new WorkshopSession(pilot);
    }

    bool StoreTuning(){
        long before=Balance;
        Balance=pilot.credits;
        dirty=true;
        Checkpoint();
        if(!failed&&!readOnly)return true;
        // StockTyres and WorkshopSession roll back the entitlement and drafts.
        Balance=before;
        dirty=false;
        Show();
        return false;
    }

    byte[] Pack(){
        var prefix=new byte[Words*4];
        Buffer.BlockCopy(data,0,prefix,0,prefix.Length);
        using var stream=new MemoryStream(prefix.Length+pilot.slots.Length*600);
        using var w=new BinaryWriter(stream);
        w.Write(prefix);
        w.Write(Model.All.Length);
        for(int row=0;row<pilot.slots.Length;row++){
            w.Write((byte)pilot.slots[row]);
            w.Write(pilot.tyreStock[row]);
            for(int j=0;j<3;j++){
                var t=pilot.garage[row*3+j];
                w.Write((byte)t.paint);w.Write((byte)t.finish);
                w.Write(t.enamel);w.Write(t.pearl);
                w.Write(t.team69);w.Write(t.forged3S);
                SetupBinary.WriteBuild(w,t);
            }
        }
        WriteSeasons(w);
        WriteTeam(w);
        WriteSchool(w);
        WriteGuideSettings(w);
        w.Write(0x39465247);w.Write((byte)FreeReference);
        WriteIdentity(w,pilot.card);
        WriteDesigns(w,pilot);
        WriteStyleLibrary(w,pilot);
        return stream.ToArray();
    }

    Pilot Unpack(int[] fields,byte[] raw,int length,int garageOffset=Words*4,int revision=0){
        int[] extra=new int[fields[Extras]];
        var owned=new bool[Model.All.Length];
        for(int i=0;i<owned.Length;i++)owned[i]=(fields[Stock+i]&4)!=0;
        for(int i=0;i<extra.Length;i++)extra[i]=fields[Extras+1+i]>>2;
        var result=new Pilot{
            wins=fields[Wins],credits=((long)fields[High]<<32)|(uint)fields[Low],
            WriteProfile=StoreTuning
        };
        result.RestoreNx(fields[Car],fields[Serial],owned,extra);
        result.school.Validate();result.card.Validate();result.RestoreDesigns();
        if(length==0)return result;
        using var stream=new MemoryStream(raw,0,length,false);
        stream.Position=garageOffset;
        using var r=new BinaryReader(stream);
        int baseCount=r.ReadInt32();
        if(baseCount<=0||baseCount>Model.All.Length)throw new InvalidDataException();
        for(int i=0;i<baseCount+extra.Length;i++){
            int row=i<baseCount?i:Model.All.Length+i-baseCount;
            int slot=r.ReadByte(),stock=r.ReadInt32();
            if(slot>=3||stock<=0||stock>=(1<<Compound.All.Length))throw new InvalidDataException();
            result.slots[row]=slot;
            result.tyreStock[row]=stock;
            for(int j=0;j<3;j++){
                var t=result.garage[row*3+j];
                t.paint=r.ReadByte();t.finish=r.ReadByte();
                t.enamel=r.ReadInt32();t.pearl=r.ReadInt32();
                t.team69=r.ReadBoolean();t.forged3S=r.ReadBoolean();
                SetupBinary.ReadBuild(r,t);
                if(!result.HasTyre(row,t.tyre))throw new InvalidDataException();
            }
        }
        if(revision>=5)ReadSeasons(r,result);
        if(revision>=6)ReadTeam(r,result);
        if(revision>=7)ReadSchool(r,result);
        if(revision>=8)ReadGuideSettings(r,result);
        if(revision>=9){
            if(r.ReadInt32()!=0x39465247)throw new InvalidDataException("Free trial options");
            int m=r.ReadByte();if(m>4)throw new InvalidDataException("Free trial reference");
            result.ghost=m!=0;result.school.reference=Math.Max(0,m-1);
        }
        if(revision>=10)result.card=ReadIdentity(r);
        if(revision>=11)ReadDesigns(r,result);
        if(revision>=12)ReadStyleLibrary(r,result);
        if(stream.Position!=length)throw new InvalidDataException();
        return result;
    }
    void LoadProfile(int initial){
        byte[] bytes=new byte[Limit];
        int[] fields=new int[Words];
        for(int slot=0;slot<2;slot++){
            int len;
            fixed(byte* p=bytes)len=drive_load(slot,p,bytes.Length);
            if(len==0)continue;
            if(len==-1){recovered=true;continue;}
            if(len<LegacyStock*4){readOnly=true;continue;}
            Array.Clear(fields);
            Buffer.BlockCopy(bytes,0,fields,0,LegacyStock*4);
            int garageOffset=Words*4;
            int revision=fields[1];
            bool old=fields[1]>=1 && fields[1]<=3;
            if(old && (uint)fields[Count]>128){readOnly=true;continue;}
            if(fields[1]==1 && len==LegacyStock*4){
                fields[Stock+initial]=4;
                len=0;
            } else if((fields[1]==2 && len==LegacyWords*4) || (fields[1]==3 && len>LegacyWords*4)){
                Buffer.BlockCopy(bytes,LegacyStock*4,fields,Stock*4,(LegacyWords-LegacyStock)*4);
                garageOffset=LegacyWords*4;
                if(fields[1]==2)len=0;
            } else if((revision>=4 && revision<=Version) && len>Words*4) {
                Buffer.BlockCopy(bytes,0,fields,0,Words*4);
            } else {readOnly=true;continue;}
            fields[1]=Version;
            if(!Valid(fields)){readOnly=true;continue;}
            if(fields[Generation]<=data[Generation])continue;
            try {
                Pilot restored=Unpack(fields,bytes,len,garageOffset,revision);
                Array.Copy(fields,data,Words);
                current=slot;pilot=restored;
            }
            catch(Exception e)when(e is EndOfStreamException||e is InvalidDataException) {
                readOnly=true;
            }
        }
        if(current<0&&recovered)readOnly=true;
        pilot??=Unpack(data,null,0);
    }
}
