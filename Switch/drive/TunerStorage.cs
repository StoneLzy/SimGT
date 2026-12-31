using System;
using System.IO;
using System.Text;
using SimGT;

internal sealed unsafe partial class DriverBook {
    const uint DesignMagic=0x4c313144; // D11L
    static void WriteDesigns(BinaryWriter w,Pilot p){
        w.Write(DesignMagic);w.Write((ushort)Model.All.Length);
        for(int i=0;i<Model.All.Length;i++)w.Write((byte)p.tunerRights[i]);
        w.Write((ushort)p.garage.Length);
        foreach(var t in p.garage)WriteLayers(w,t);
    }
    static void WriteLayers(BinaryWriter w,Setup t){
        w.Write((byte)t.Layers);
        for(int i=0;i<t.Layers;i++){
            var m=t.marks[i];
            w.Write((byte)m.side);w.Write((byte)m.shape);
            w.Write((short)m.x);w.Write((short)m.y);w.Write((short)m.w);w.Write((short)m.h);w.Write((short)m.angle);
            w.Write(m.rgb);w.Write((byte)m.alpha);
            w.Write((byte)((m.pair?1:0)|(m.reverse?2:0)|(m.hidden?4:0)));
            var text=Encoding.ASCII.GetBytes(m.text??"");
            w.Write((byte)text.Length);w.Write(text);
        }
    }
    static void ReadDesigns(BinaryReader r,Pilot p){
        if(r.ReadUInt32()!=DesignMagic||r.ReadUInt16()!=Model.All.Length)throw new InvalidDataException("Tuner/livery signature");
        for(int i=0;i<Model.All.Length;i++){
            int rights=r.ReadByte(),allowed=1|(DriftGarage.Includes(i)?2:0)|(Coachbuilder.HasAttack(i)?4:0);
            if((rights&~allowed)!=0)throw new InvalidDataException("Tuner rights");p.tunerRights[i]=rights;
        }
        if(r.ReadUInt16()!=p.garage.Length)throw new InvalidDataException("Livery VIN count");
        foreach(var t in p.garage)ReadLayers(r,t);
    }
    static void ReadLayers(BinaryReader r,Setup t){
        int count=r.ReadByte();if(count>Setup.MaxMarks)throw new InvalidDataException("Livery layer count");
        t.marks=count==0?Array.Empty<Mark>():new Mark[count];
        for(int i=0;i<count;i++){
            var m=new Mark{side=r.ReadByte(),shape=r.ReadByte(),x=r.ReadInt16(),y=r.ReadInt16(),
                w=r.ReadInt16(),h=r.ReadInt16(),angle=r.ReadInt16(),rgb=r.ReadInt32(),alpha=r.ReadByte()};
            int flags=r.ReadByte(),n=r.ReadByte();if(flags>7||n>Mark.Length)throw new InvalidDataException("Livery flag/text");
            var bytes=r.ReadBytes(n);if(bytes.Length!=n)throw new EndOfStreamException();
            m.pair=(flags&1)!=0;m.reverse=(flags&2)!=0;m.hidden=(flags&4)!=0;
            m.text=Encoding.ASCII.GetString(bytes);
            var normalized=m;normalized.Normalise();
            if(!normalized.Equals(m))throw new InvalidDataException("Invalid livery layer");
            t.marks[i]=m;
        }
    }
    internal int Quote(Edition offer,bool whole)=>pilot.Quote(offer,whole);
    internal bool Licensed(Edition offer)=>pilot.Licensed(offer);
    internal bool CanKit(Edition offer)=>pilot.KitTarget(offer.car)>=0;
    internal int KitSlot(Edition offer){
        int target=pilot.KitTarget(offer.car);
        return target<0?-1:pilot.KitSlot(target);
    }
    // Exactly the desktop purchase: full prepared vehicle or install rights;
    // the latter opens an independent workshop draft rather than overwriting it.
    internal bool PurchaseEdition(Edition offer,bool whole,int quote){
        Checkpoint();if(State>=2||offer==null)return false;
        if(quote!=Quote(offer,whole)||Balance<quote||!whole&&!CanKit(offer))return false;
        var before=Pack();pilot.credits=Balance;
        if(!pilot.Purchase(offer,whole,quote))return false;
        if(pilot.deliveries.Length>MaxExtra){
            pilot=Unpack(data,before,before.Length,revision:Version);return false;
        }
        Balance=pilot.credits;data[Car]=pilot.car;data[Serial]=pilot.vin;
        for(int i=0;i<Model.All.Length;i++)
            data[Stock+i]=(data[Stock+i]&~4)|(pilot.registered[i]?4:0);
        data[Extras]=pilot.deliveries.Length;
        for(int i=0;i<pilot.deliveries.Length;i++)data[Extras+1+i]=(data[Extras+1+i]&3)|(pilot.deliveries[i]<<2);
        dirty=true;Checkpoint();
        if(State>=2){
            Buffer.BlockCopy(before,0,data,0,Words*4);dirty=false;
            pilot=Unpack(data,before,before.Length,revision:Version);Register();return false;
        }
        Register();return true;
    }
}
