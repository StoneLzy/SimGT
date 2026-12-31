#if SIMGT_ONLINE
using System;
using System.IO;
using System.Net;
using static SimGT.SMath;

namespace SimGT
{
    internal enum RoomEvent : byte { Sprint, Free, Championship }

    internal sealed partial class LanRoom
    {
        // Decals travel only in the staging room. Each 24-layer piece
        // fits even when all the layers contain 18-character lettering.
        const int Chunk=24;
        sealed class DesignBuffer
        {
            internal ulong key;
            internal Mark[] marks;
            internal int pieces;
            internal bool Complete=>marks!=null&&pieces==(marks.Length>Chunk?3:1);
        }
        readonly DesignBuffer[] art={new DesignBuffer(),new DesignBuffer(),new DesignBuffer(),new DesignBuffer()};
        void SendArt(Person p,int index,IPEndPoint endpoint,ulong ticket){
            if(p.design==0)return;
            for(int start=0;start<p.tune.Layers;start+=Chunk){
                Begin(Kind.Art,ticket);
                writer.Write((byte)index);writer.Write(p.design);writer.Write((byte)p.tune.Layers);writer.Write((byte)start);
                for(int j=start;j<Math.Min(p.tune.Layers,start+Chunk);j++){
                    var m=p.tune.marks[j];
                    writer.Write((byte)m.side);writer.Write((byte)m.shape);
                    writer.Write((short)m.x);writer.Write((short)m.y);writer.Write((short)m.w);writer.Write((short)m.h);
                    writer.Write((short)m.angle);writer.Write(m.rgb);writer.Write((byte)m.alpha);
                    writer.Write((byte)((m.pair?1:0)|(m.reverse?2:0)|(m.hidden?4:0)));
                    string s=Mark.Caption(m.text);
                    writer.Write((byte)s.Length);
                    for(int k=0;k<s.Length;k++)writer.Write((byte)s[k]);
                }
                Send(endpoint);
            }
        }
        void ReadArt(int sender){
            int index=reader.ReadByte();ulong key=reader.ReadUInt64();
            int count=reader.ReadByte(),start=reader.ReadByte();
            if(index>=Seats||key==0||count==0||count>Setup.MaxMarks||start>=count||start%Chunk!=0)return;
            var b=art[Host?sender:index];
            if(b.key!=key||b.marks.Length!=count){b.key=key;b.marks=new Mark[count];b.pieces=0;}
            if((b.pieces&(1<<(start/Chunk)))!=0)return;
            for(int j=start;j<Math.Min(count,start+Chunk);j++){
                var m=new Mark{side=reader.ReadByte(),shape=reader.ReadByte(),x=reader.ReadInt16(),y=reader.ReadInt16(),
                    w=reader.ReadInt16(),h=reader.ReadInt16(),angle=reader.ReadInt16(),rgb=reader.ReadInt32(),alpha=reader.ReadByte()};
                int flags=reader.ReadByte(),n=reader.ReadByte();if(n>Mark.Length)return;
                m.pair=(flags&1)!=0;m.reverse=(flags&2)!=0;m.hidden=(flags&4)!=0;
                char[] chars=new char[n];for(int k=0;k<n;k++)chars[k]=(char)reader.ReadByte();
                m.text=new string(chars);m.Normalise();b.marks[j]=m;
            }
            if(input.Position==input.Length)b.pieces|=1<<(start/Chunk);
        }

        public RoomEvent Mode{get;private set;}
        public bool Garage{get;private set;}
        public int Cup{get;private set;}
        public int Round{get;private set;}
        public readonly int[] Points=new int[Seats+MaxBots];
        public bool Touring=>Mode==RoomEvent.Championship;
        public bool MoreRounds=>Touring&&Round<3;
        public bool Confirmed(int i)=>i>=0&&i<Count&&seats[i].confirmed;
        bool EveryoneReady{
            get{for(int i=0;i<Count;i++)if(!Confirmed(i))return false;return true;}
        }
        internal RoomRules Rules{get;private set;}
        internal bool Loan(int index)=>!Garage||index>=Count||seats[index].loan;
        internal bool Eligible(Setup t,bool loan)=>loan||!Garage?Rules.LoanAllowed(t.car,Cup):Rules.Allows(t,Cup);
        bool pickPending;
        public bool Choosing=>Connected&&!Host&&!Racing&&!Confirmed(Slot);
        public bool AwaitingPick=>Choosing&&pickPending;
        internal void Choose(Setup selection,Assists aids,bool loan=false){
            if(!Choosing||pickPending||!Eligible(selection,loan))return;
            me.loan=loan||!Garage;
            me.tune=me.loan?Setup.Factory(selection.car):selection.Copy();
            me.aids=aids.Copy();me.confirmed=true;
            me.design=me.tune.Layers==0?0:Fresh();
            pickPending=true;nextSend=0;
        }
        void ConfigureRound(){
            if(!Touring)return;
            var c=Championship.Get(Cup);
            Course=c.tracks[Round];Weather=c.weather[Round];Period=c.hours[Round];Laps=c.laps[Round];
        }
        void ResetRound(double now){
            Round++;ConfigureRound();
            opened=lastHeard=now;loaded=WaitingForHost=false;nextSend=nextRoster=0;head=-1;
            foreach(var f in frames)f.Clear();
            foreach(var f in assembling)f.Clear();
            prediction.Reset();
            for(int i=0;i<Count;i++){
                var p=seats[i];p.loaded=p.recover=p.shiftPending=false;p.cmd=default;
                p.inputs.Clear();p.shiftEdge=p.resetEdge=0;p.reset=0;
                p.seen=now;
            }
            me.cmd=default;me.shiftEdge=me.resetEdge=0;me.recover=false;
        }
        internal void NextRound(double now){
            if(Host&&Racing&&MoreRounds)ResetRound(now);
        }
    }
}
#endif
