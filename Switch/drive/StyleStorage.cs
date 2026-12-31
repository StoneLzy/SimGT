using System;
using System.IO;
using SimGT;

internal sealed unsafe partial class DriverBook {
    const uint StyleMagic=0x53323144; // D12S
    static void WriteStyleLibrary(BinaryWriter w,Pilot p){
        w.Write(StyleMagic);
        foreach(int color in p.inkLibrary)w.Write(color);
        foreach(var sheet in p.designs){
            bool used=sheet?.Filled==true;
            w.Write(used);if(!used)continue;
            var t=sheet.design;
            w.Write((ushort)sheet.model);w.Write((byte)t.paint);w.Write((byte)t.accent);w.Write((byte)t.rimPaint);
            w.Write((byte)t.rimFinish);w.Write((byte)t.stripes);w.Write((byte)t.finish);w.Write((byte)t.number);
            w.Write((byte)t.flake);w.Write((sbyte)t.clear);w.Write(t.Team69);
            for(int i=0;i<6;i++)w.Write(t.Ink(i));
            WriteLayers(w,t);
        }
    }
    static void ReadStyleLibrary(BinaryReader r,Pilot p){
        if(r.ReadUInt32()!=StyleMagic)throw new InvalidDataException("Style library signature");
        for(int i=0;i<p.inkLibrary.Length;i++){
            int c=r.ReadInt32();if(c<0||c>0x1000000)throw new InvalidDataException("Style ink");
            p.inkLibrary[i]=c;
        }
        for(int i=0;i<p.designs.Length;i++){
            int used=r.ReadByte();if(used>1)throw new InvalidDataException("Style filled");
            if(used==0)continue;
            int id=r.ReadUInt16();if(id>=Model.All.Length)throw new InvalidDataException("Style vehicle");
            var t=Setup.Factory(id);
            t.paint=r.ReadByte();t.accent=r.ReadByte();t.rimPaint=r.ReadByte();t.rimFinish=r.ReadByte();
            t.stripes=r.ReadByte();t.finish=r.ReadByte();t.number=r.ReadByte();
            t.flake=r.ReadByte();t.clear=r.ReadSByte();int team=r.ReadByte();t.team69=team==1;
            if(t.paint>23||t.accent>23||t.rimPaint>7||t.rimFinish>=Setup.RimFinishCount||t.stripes>6||t.finish>4||
                t.number>99||t.flake>101||t.clear< -35||t.clear>35||team>1||t.team69&&!t.SupportsTeam69)
                throw new InvalidDataException("Style parameters");
            for(int j=0;j<6;j++){int c=r.ReadInt32();if(c<0||c>0x1000000)throw new InvalidDataException("Style color");t.Ink(j,c);}
            ReadLayers(r,t);
            var sheet=new StyleSheet();sheet.Capture(t);p.designs[i]=sheet;
        }
    }
    internal StyleSheet Style(int index)=>(uint)index<(uint)pilot.designs.Length?pilot.designs[index]:null;
    internal bool StoreStyle(int index,Setup design){
        Checkpoint();if(State>=2||(uint)index>=(uint)pilot.designs.Length||design==null)return false;
        var before=pilot.designs[index];
        var sheet=new StyleSheet();sheet.Capture(design);pilot.designs[index]=sheet;
        dirty=true;Checkpoint();
        if(State<2)return true;
        pilot.designs[index]=before;dirty=false;return false;
    }
    internal bool SavePaint(WorkshopSession session){
        if(session==null)return false;
        if(!session.Dirty)return true;
        var old=(int[])pilot.inkLibrary.Clone();
        var t=session.Edit;
        for(int i=0;i<6;i++)if(t.Ink(i)>0)pilot.Remember(t.Ink(i)-1);
        if(session.Store())return true;
        pilot.inkLibrary=old;return false;
    }
}
