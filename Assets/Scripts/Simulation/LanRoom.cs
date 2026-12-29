#if SIMGT_ONLINE
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using static SimGT.SMath;

namespace SimGT
{
    // The host owns the same race on all transports. A relay maps its opaque
    // connection handles to local endpoint IDs and never exposes host IPs.
    internal interface IRoomLink : IDisposable
    {
        string Code{get;}
        string Progress{get;}
        bool Ready{get;}
        string Pump(double now);
        bool RetryJoin();
        bool HasPeer(IPEndPoint address);
        int Read(byte[] bytes,out IPEndPoint from);
        void Send(IPEndPoint peer,byte[] bytes,int length);
    }

    internal sealed partial class LanRoom : IDisposable
    {
        internal const int Seats=4, MaxBots=4, MaxPacket=1200;
        const uint Magic=0x06475453; // v6 carries host-owned contact rules in every roster.
        const byte GarageFlag=1,NoContactFlag=2;
        enum Kind:byte { Hello, Challenge, Join, Roster, Input, Frame, Bye, Full, Pick, Art }
        sealed class Person
        {
            internal IPEndPoint endpoint;
            internal ulong ticket,nonce,design;
            internal bool confirmed,loan;
            internal double seen;
            internal int sequence,firstTick,steps,consumed;
            internal string name;
            internal Setup tune;
            internal Assists aids;
            internal Command cmd;
            internal bool loaded,gone,lights,recover,shiftPending;
            internal byte shiftEdge,resetEdge;
            internal double reset;
        }
        readonly Person[] seats=new Person[Seats],scratch=new Person[Seats];
        readonly byte[] send=new byte[MaxPacket],receive=new byte[MaxPacket+1];
        readonly MemoryStream output,input;
        readonly BinaryReader reader;
        readonly BinaryWriter writer;
        readonly LanSnapshot[] frames=new LanSnapshot[8];
        readonly LanSnapshot[] assembling={new LanSnapshot(),new LanSnapshot(),new LanSnapshot(),new LanSnapshot()};
        internal readonly LanPrediction prediction=new LanPrediction();
        internal int LargestPacket{get;private set;}
        internal bool WaitingForHost{get;private set;}
        int head=-1,sequence,lastPacket,courseCount;
        Person me;
        readonly Person[] pending=new Person[Seats*2];
        Socket socket;
        IRoomLink link;
        IPEndPoint server;
        double lastHeard,nextSend,nextRoster,opened;
        bool loaded;
        public bool Host{get;private set;}
        public bool Active=>socket!=null||link!=null;
        public bool ViaRelay=>link!=null;
        public bool Connected=>Active&&Slot>=0&&(link==null||link.Ready);
        public bool Racing{get;private set;}
        public bool CanStart=>Connected&&Host&&!Racing&&Count>=2&&EveryoneReady;
        public int Count{get;private set;}
        public int Bots{get;private set;}
        public int Total=>Count+Bots;
        public int Difficulty{get;private set;}
        public bool NoContact{get;private set;}
        public int Seed{get;private set;}
        public int Slot{get;private set;}=-1;
        public int Port{get;private set;}
        public int Course{get;private set;}
        public int Laps{get;private set;}
        public Sky Weather{get;private set;}
        public DayPart Period{get;private set;}
        string addressText="",status="";
        public string Address=>link?.Code??addressText;
        public string Status{get=>link!=null&&!link.Ready?link.Progress:status;private set=>status=value;}
        public string Name(int i)=>(uint)i<Count?seats[i].name:null;
        public int Car(int i)=>(uint)i<Count?seats[i].tune.car:-1;
        internal int Index(int i)=>i==0?Slot:i==Slot?0:i;
        internal bool Gone(int i)=>i<0||i>=Total||i<Count&&seats[i].gone;
        // Read-only preview during staging. The race receives a deep copy.
        internal Setup Preview(int i)=>seats[i].tune;
        internal Setup Tune(int i)=>seats[i].tune.Copy();
        internal Assists Aid(int i)=>seats[i].aids.Copy();
        internal bool Running=>Racing&&loaded&&(Host?PeersLoaded:head>=0);
        internal bool PeersLoaded{
            get{for(int i=1;i<Count;i++)if(!seats[i].gone&&!seats[i].loaded)return false;return true;}
        }
        internal LanRoom(){
            output=new MemoryStream(send);writer=new BinaryWriter(output);
            input=new MemoryStream(receive);reader=new BinaryReader(input);
            for(int i=0;i<Seats;i++)scratch[i]=new Person();
            for(int i=0;i<frames.Length;i++)frames[i]=new LanSnapshot();
        }
        static ulong Fresh()=>BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(),0)|1UL;
        static string Driver(string s){
            var txt=new StringBuilder(16);
            foreach(var c in s??""){
                if(txt.Length==16)break;
                if(char.IsLetterOrDigit(c)||c==' '||c=='_'||c=='-'||c=='.')txt.Append(c);
            }
            string name=txt.ToString().Trim();
            return name.Length==0?"Driver":name;
        }
        internal void Open(string ip,int port,int tracks,int track,int laps,Sky weather,DayPart period,
            string name,Setup selected,Assists aids,double now,int bots=0,int difficulty=2,
            IRoomLink route=null,string local=null,RoomEvent mode=RoomEvent.Sprint,
            bool garage=false,int cup=0,bool chooseOnJoin=false,RoomRules rules=default,bool loan=false,bool noContact=false){
            Close("");
            link=route;
            Host=ip==null;
            NoContact=Host&&noContact;
            Mode=Host?mode:RoomEvent.Sprint;Garage=Host&&garage;Round=0;pickPending=false;
            Cup=Touring?Limit(cup,0,Championship.All.Length-1):0;Rules=Host?rules:default;
            Array.Clear(Points,0,Points.Length);
            foreach(var b in art){b.key=0;b.marks=null;b.pieces=0;}
            if(Host&&(!Rules.Valid||!Eligible(selected,loan)||Rules.Loans(Cup)==0)){
                Close("请检查车型组别、PP 范围和可借车辆",false);return;
            }
            if(port<1024||port>65535||tracks<1||tracks>255){Close("端口范围 1024 – 65535",false);return;}
            IPAddress address=IPAddress.Any;
            if(!Host&&(!DirectNetworks.Valid(ip)||!IPAddress.TryParse(ip,out address))){Close("请输入有效的 IPv4 地址",false);return;}
            IPAddress bind=IPAddress.Any;
            if(!string.IsNullOrEmpty(local)&&(!DirectNetworks.Valid(local)||!IPAddress.TryParse(local,out bind))){
                Close("网络地址已变化，请刷新",false);return;
            }
            try{
                if(link==null){
                    socket=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
                    socket.Blocking=false;
                    socket.Bind(new IPEndPoint(bind,Host?port:0));
                }
                server=new IPEndPoint(address,port);
                addressText=link!=null?"":Host?(local??LocalAddress()):address.ToString();Port=port;
                var t=Setup.Factory(selected.car);
                t.paint=Limit(selected.paint,0,23);t.finish=Limit(selected.finish,0,4);
                t.enamel=Limit(selected.enamel,0,0x1000000);t.pearl=Limit(selected.pearl,0,0x1000000);
                if(Garage&&!loan){t=selected.Copy();t.NormaliseSpec();}
                else if(loan)t=Setup.Factory(selected.car);
                me=new Person{name=Driver(name),nonce=Fresh(),tune=t,aids=aids.Copy(),
                    confirmed=Host||!chooseOnJoin,loan=Host&&(loan||!Garage),design=t.Layers==0?0:Fresh()};
                opened=lastHeard=now;nextSend=nextRoster=0;
                courseCount=tracks;sequence=lastPacket=0;head=-1;Array.Clear(pending,0,pending.Length);
                prediction.Reset();LargestPacket=0;WaitingForHost=false;
                foreach(var frame in frames)frame.Clear();
                foreach(var frame in assembling)frame.Clear();
                if(Host){
                    seats[0]=me;Slot=0;Count=1;
                    Bots=Limit(bots,0,MaxBots);Difficulty=Limit(difficulty,0,Session.Levels-1);
                    Seed=(int)(me.nonce&0x3fffffff)|1;
                    Course=Limit(track,0,tracks-1);Laps=Limit(laps,1,12);Weather=weather;Period=period;
                    ConfigureRound();Status="等待车手加入";
                }else Status="正在连接房主…";
            }catch(SocketException e){Close(e.SocketErrorCode==SocketError.AddressNotAvailable?
                "网卡已断开，请刷新地址":Host?"房主端口已占用，请关闭重复房间":"无法打开网络连接",false);}
        }
        static string LocalAddress(){
            var choices=DirectNetworks.Addresses(false);
            return choices.Length>0?choices[0]:"127.0.0.1";
        }
        internal void Start(double now){
            if(!CanStart)return;
            Racing=true;opened=now;nextRoster=0;Status="正在载入赛道…";
        }
        internal void Ready(double now){
            if(!Racing)return;
            loaded=true;nextSend=nextRoster=0;Status="等待全员就绪";
        }
        void Begin(Kind kind,ulong ticket,int serial=0){
            output.Position=0;
            writer.Write(Magic);writer.Write((byte)kind);writer.Write(ticket);
            writer.Write(serial>0?serial:++sequence);
        }
        void Send(IPEndPoint endpoint){
            if(endpoint==null)return;
            LargestPacket=Math.Max(LargestPacket,(int)output.Position);
            if(link!=null){link.Send(endpoint,send,(int)output.Position);return;}
            try{socket.SendTo(send,(int)output.Position,SocketFlags.None,endpoint);}
            catch(SocketException){} // UDP state is refreshed on the next tick.
        }
        internal void Close(string message,bool notify=true){
            if(Active){
                if(notify){
                    for(int i=0;i<Count;i++){
                        var p=seats[i];
                        if(Host?(i==0||p.gone):i!=Slot)continue;
                        Begin(Kind.Bye,Host?p.ticket:me.ticket);
                        Send(Host?p.endpoint:server);
                        Send(Host?p.endpoint:server);
                    }
                }
                socket?.Dispose();socket=null;
                link?.Dispose();link=null;
            }
            Host=Racing=loaded=NoContact=false;Slot=-1;Count=Bots=Seed=0;
            addressText="";
            Array.Clear(seats,0,Seats);Status=message;
        }
        public void Dispose()=>Close("");
        void WritePerson(Person person){
            string n=person.name;
            writer.Write((byte)n.Length);
            foreach(char c in n)writer.Write((ushort)c);
            var t=person.tune;
            writer.Write((byte)t.car);writer.Write((byte)t.paint);writer.Write((byte)t.finish);
            writer.Write(t.enamel);writer.Write(t.pearl);
            var a=person.aids;
            writer.Write((byte)a.tc);writer.Write((byte)a.stability);writer.Write((byte)a.steer);
            writer.Write(a.abs);writer.Write(a.automatic);
            // Old clients reject unknown seat flags. Never let them mistake
            // the strengthened engine for the standard engine in a race.
            writer.Write((byte)((person.confirmed?1:0)|(person.loan?2:0)|(t.Team69?4:0)|(t.Built3S?8:0)));
            writer.Write(person.design);
            WriteBuild(writer,t);
        }
        bool ReadPerson(Person p,int index=-1,bool keepBuild=false){
            int length=reader.ReadByte();
            if(length<1||length>16)return false;
            char[] n=new char[length];
            for(int i=0;i<length;i++)n[i]=(char)reader.ReadUInt16();
            int id=reader.ReadByte();if(id>=Model.All.Length)return false;
            var t=Setup.Factory(id);
            t.paint=reader.ReadByte();t.finish=reader.ReadByte();
            t.enamel=reader.ReadInt32();t.pearl=reader.ReadInt32();
            if(t.paint>23||t.finish>4||(uint)t.enamel>0x1000000||(uint)t.pearl>0x1000000)return false;
            var a=new Assists{tc=reader.ReadByte(),stability=reader.ReadByte(),steer=reader.ReadByte(),
                abs=reader.ReadBoolean(),automatic=reader.ReadBoolean()};
            if(a.tc>3||a.stability>3||a.steer>3)return false;
            int flags=reader.ReadByte();if(flags>15)return false;
            t.team69=(flags&4)!=0;t.forged3S=(flags&8)!=0;
            if(t.team69!=t.Team69||t.forged3S!=t.Built3S)return false;
            p.confirmed=(flags&1)!=0;p.loan=(flags&2)!=0;p.design=reader.ReadUInt64();
            ReadBuild(reader,t);
            if(p.design!=0){
                if(index<0||!keepBuild||p.loan||art[index].key!=p.design||!art[index].Complete)return false;
                t.marks=(Mark[])art[index].marks.Clone();
            }
            if(keepBuild&&p.loan)t=Setup.Factory(id);
            if(!keepBuild){
                var stock=Setup.Factory(id);
                stock.paint=t.paint;stock.finish=t.finish;stock.enamel=t.enamel;stock.pearl=t.pearl;
                stock.team69=t.Team69;
                t=stock;
            }
            p.name=Driver(new string(n));p.tune=t;p.aids=a;return true;
        }
        void Roster(int slot){
            var p=seats[slot];
            if(Garage)for(int i=0;i<Count;i++)SendArt(seats[i],i,p.endpoint,p.ticket);
            Begin(Kind.Roster,p.ticket);
            writer.Write((byte)slot);writer.Write((byte)Count);writer.Write(Racing);
            writer.Write((byte)Course);writer.Write((byte)Laps);writer.Write((byte)Weather);writer.Write((byte)Period);
            writer.Write((byte)Bots);writer.Write((byte)Difficulty);writer.Write(Seed);
            writer.Write((byte)Mode);writer.Write((byte)((Garage?GarageFlag:0)|(NoContact?NoContactFlag:0)));
            writer.Write((byte)Cup);writer.Write((byte)Round);writer.Write(Rules.Code);
            for(int i=0;i<Total;i++)writer.Write((byte)Points[i]);
            for(int i=0;i<Count;i++)WritePerson(seats[i]);
            Send(p.endpoint);
        }
        void Drop(int slot){
            if(seats[slot].gone)return;
            if(Racing){seats[slot].gone=true;seats[slot].cmd=default;}
            else{
                Count--;
                for(int j=slot;j<Count;j++)seats[j]=seats[j+1];
                seats[Count]=null;
            }
            nextRoster=0;
        }
        bool HasDriver(string name){
            for(int i=0;i<Count;i++)if(string.Equals(name,seats[i].name,StringComparison.OrdinalIgnoreCase))return true;
            return false;
        }
        void HostPacket(IPEndPoint source,Kind kind,ulong token,int serial,double now){
            if(kind==Kind.Hello&&token!=0&&input.Position==input.Length){
                // Three guests can send their hellos in the very same frame.
                // Each endpoint keeps a separate, short-lived return token.
                for(int i=1;i<Count;i++)if(source.Equals(seats[i].endpoint)){
                    if(seats[i].nonce==token){
                        Begin(Kind.Challenge,token);writer.Write(seats[i].ticket);Send(source);Roster(i);
                    }
                    return;
                }
                if(Racing||Count>=Seats){
                    Begin(Kind.Full,token);Send(source);return;
                }
                int index=-1;
                for(int i=0;i<pending.Length;i++){
                    var entry=pending[i];
                    if(entry==null||now-entry.seen>2)index=i;
                    else if(source.Equals(entry.endpoint)){index=i;break;}
                }
                if(index<0)return;
                var challenge=pending[index];
                if(challenge==null||!source.Equals(challenge.endpoint)||challenge.nonce!=token)
                    pending[index]=challenge=new Person{endpoint=source,ticket=Fresh(),nonce=token};
                challenge.seen=now;
                Begin(Kind.Challenge,token);writer.Write(challenge.ticket);Send(source);return;
            }
            int slot=1;
            for(;slot<Count;slot++)if(seats[slot].ticket==token&&source.Equals(seats[slot].endpoint))break;
            if(slot==Count){
                if(kind!=Kind.Join||Racing||Count>=Seats)return;
                int index=0;
                for(;index<pending.Length;index++){
                    var entry=pending[index];
                    if(entry!=null&&entry.ticket==token&&source.Equals(entry.endpoint)&&now-entry.seen<=2)break;
                }
                if(index==pending.Length||!ReadPerson(pending[index])||input.Position!=input.Length)return;
                var newcomer=pending[index];
                if(Garage||Touring||Rules.Code!=0)newcomer.confirmed=false;
                // Fresh profiles share a default name. Give each duplicate
                // an unambiguous race-only suffix without touching its save.
                string alias=newcomer.name;
                for(int suffix=2;HasDriver(alias);suffix++)
                    alias=newcomer.name.Substring(0,Math.Min(13,newcomer.name.Length))+" "+suffix;
                newcomer.name=alias;
                seats[Count++]=newcomer;pending[index]=null;nextRoster=0;
            }
            var p=seats[slot];
            if(p.gone||serial<=p.sequence)return;
            if(kind==Kind.Bye){Drop(slot);return;}
            if(kind==Kind.Art&&!Racing&&Garage&&!p.confirmed){ReadArt(slot);return;}
            if(kind==Kind.Pick&&!Racing){
                var pick=scratch[slot];
                // The host derives PP from the accepted parts. Borrowing never
                // grants a client the ability to modify an event-supplied car.
                if(p.confirmed||!ReadPerson(pick,slot,Garage)||input.Position!=input.Length||
                    !Eligible(pick.tune,pick.loan))return;
                p.loan=!Garage||pick.loan;
                p.tune=p.loan?Setup.Factory(pick.tune.car):pick.tune;
                p.aids=pick.aids;p.design=pick.design;p.confirmed=true;nextRoster=0;
            }else if(kind==Kind.Input){
                if(input.Length-input.Position!=12||reader.ReadByte()!=Round)return;
                float x=Clamp(reader.ReadSByte()/127f,-1,1),gas=reader.ReadByte()/255f,stop=reader.ReadByte()/255f;
                int flags=reader.ReadUInt16();
                int first=reader.ReadInt32();
                byte shift=reader.ReadByte(),reset=reader.ReadByte();
                if((flags&~1023)!=0||first<0||first>240*86400)return;
                // This number is only echoed to the owning driver. It never
                // advances the host's physics clock or changes a lap time.
                p.firstTick=first;p.steps=0;
                p.cmd=new Command{steer=x,throttle=gas,brake=stop,handbrake=(flags&1)!=0?1:0,
                    up=(flags&2)!=0,down=(flags&4)!=0,keyboard=(flags&8)!=0,analog=(flags&16)!=0,
                    directThrottle=(flags&32)!=0,directBrake=(flags&64)!=0};
                p.loaded=Racing&&(flags&128)!=0;p.lights=(flags&256)!=0;
                if(shift!=p.shiftEdge){
                    p.shiftEdge=shift;p.shiftPending=p.loaded;
                }
                if(reset!=p.resetEdge){
                    p.resetEdge=reset;
                    if(p.loaded&&now>p.reset){p.recover=true;p.reset=now+2;}
                }
            }else if(kind!=Kind.Join)return;
            p.seen=now;p.sequence=serial;
        }
        void ClientPacket(Kind kind,ulong token,int serial,double now){
            if(!Connected&&token==me.nonce){
                if(kind==Kind.Full){Close("房间已满或比赛已开始",false);return;}
                if(kind==Kind.Challenge&&input.Length-input.Position==8){
                    me.ticket=reader.ReadUInt64();nextSend=0;
                }
                return;
            }
            if(me.ticket==0||token!=me.ticket||serial<=lastPacket)return;
            if(kind==Kind.Bye){Close("房主已结束房间",false);return;}
            if(kind==Kind.Art&&!Racing){ReadArt(0);return;}
            if(kind==Kind.Roster){
                int slot=reader.ReadByte(),n=reader.ReadByte();bool play=reader.ReadBoolean();
                int track=reader.ReadByte(),laps=reader.ReadByte(),sky=reader.ReadByte(),period=reader.ReadByte();
                int bots=reader.ReadByte(),difficulty=reader.ReadByte(),seed=reader.ReadInt32();
                if(bots>MaxBots||difficulty>=Session.Levels||seed<=0)return;
                if(n<2||n>Seats||slot<1||slot>=n||track>=courseCount||laps<1||laps>12||sky>7||period>5)return;
                int mode=reader.ReadByte(),flags=reader.ReadByte();
                if((flags&~(GarageFlag|NoContactFlag))!=0)return;
                bool garage=(flags&GarageFlag)!=0,noContact=(flags&NoContactFlag)!=0;
                int cup=reader.ReadByte(),round=reader.ReadByte();
                if(!RoomRules.Decode(reader.ReadUInt32(),out var rules))return;
                if(Connected&&(Rules.Code!=rules.Code||Cup!=cup||Garage!=garage||NoContact!=noContact||mode!=(int)Mode))return;
                if(mode>(int)RoomEvent.Championship||cup>=Championship.All.Length||round>3||
                    mode!=(int)RoomEvent.Championship&&(round!=0||cup!=0))return;
                bool advance=Racing&&MoreRounds&&round==Round+1;
                if(Racing&&(!play||slot!=Slot||n!=Count||Bots!=bots||seed!=Seed||mode!=(int)Mode||
                    Cup!=cup||Garage!=garage||!advance&&(track!=Course||round!=Round)))return;
                if(!Racing||advance){
                    if(!Racing&&round!=0)return;
                    long points=input.Position;input.Position+=n+bots;
                    for(int i=0;i<n;i++){
                        if(!ReadPerson(scratch[i],i,garage)||play&&!scratch[i].confirmed)return;
                        if(scratch[i].confirmed&&!(garage&&!scratch[i].loan?
                            rules.Allows(scratch[i].tune,cup):rules.LoanAllowed(scratch[i].tune.car,cup)))return;
                    }
                    if(input.Position!=input.Length)return;
                    if(advance)ResetRound(now);
                    Mode=(RoomEvent)mode;Cup=cup;Garage=garage;NoContact=noContact;Round=round;Rules=rules;
                    input.Position=points;
                    for(int i=0;i<n+bots;i++)Points[i]=reader.ReadByte();
                    if(scratch[slot].confirmed)pickPending=false;
                    for(int i=0;i<n;i++){
                        var swap=seats[i];seats[i]=scratch[i];scratch[i]=swap??new Person();
                    }
                    Count=n;Slot=slot;Course=track;Laps=laps;Weather=(Sky)sky;Period=(DayPart)period;
                    Bots=bots;Difficulty=difficulty;Seed=seed;
                    Racing=play;Status=play?"准备发车":"已加入房间";nextSend=0;
                }
            }else if(kind==Kind.Frame&&Racing&&loaded){
                // Reordered or lost segments may never mix two different
                // podiums or put half a grid on the preceding physics tick.
                int lane=serial%assembling.Length;
                if(!assembling[lane].Read(reader,Total,Slot,serial,now))return;
                int next=(head+1)%frames.Length;
                var old=frames[next];frames[next]=assembling[lane];assembling[lane]=old;head=next;
                for(int i=1;i<Count;i++)seats[i].gone=(frames[next].gone&(1<<i))!=0;
            }else return;
            lastPacket=serial;lastHeard=now;
        }
        void ResetHandshake(double now){
            // A new encrypted connection has a new virtual endpoint and must
            // negotiate a fresh roster ticket before any driving input.
            me.ticket=0;me.nonce=Fresh();nextSend=0;lastPacket=0;
            opened=lastHeard=now;
        }
        internal void Poll(double now){
            if(!Active)return;
            if(link!=null){
                string error=link.Pump(now);
                if(!string.IsNullOrEmpty(error)){
                    if(!Host&&Slot<0&&link.RetryJoin()){ResetHandshake(now);return;}
                    Close(error,false);return;
                }
                if(!link.Ready){opened=lastHeard=now;return;}
            }
            for(int i=0;i<32&&Active;i++){
                try{
                    IPEndPoint address;
                    int size;
                    input.SetLength(receive.Length);
                    if(link!=null){
                        size=link.Read(receive,out address);
                        if(size<0)break;
                    }else{
                        if(!socket.Poll(0,SelectMode.SelectRead))break;
                        EndPoint packetFrom=new IPEndPoint(IPAddress.Any,0);
                        size=socket.ReceiveFrom(receive,ref packetFrom);
                        address=(IPEndPoint)packetFrom;
                    }
                    if(size<17||size>MaxPacket||!Host&&!server.Equals(address))continue;
                    input.SetLength(size);input.Position=0;
                    if(reader.ReadUInt32()!=Magic)continue;
                    var kind=(Kind)reader.ReadByte();ulong token=reader.ReadUInt64();int serial=reader.ReadInt32();
                    if(Host)HostPacket(address,kind,token,serial,now);
                    else ClientPacket(kind,token,serial,now);
                }catch(EndOfStreamException){}catch(SocketException){break;}
            }
            if(!Active)return;
            if(Host){
                for(int i=Count-1;i>=1;i--){
                    var p=seats[i];if(p.gone)continue;
                    if(link!=null&&!Racing&&!link.HasPeer(p.endpoint)){Drop(i);continue;}
                    bool loading=Racing&&!p.loaded;
                    if(now-p.seen>(loading?60:8)||loading&&now-opened>75){Drop(i);continue;}
                    if(now-p.seen>.35)p.cmd=new Command{brake=.57f,directBrake=true};
                    if(now>=nextRoster&&!Running)Roster(i);
                }
                if(now>=nextRoster)nextRoster=now+.32;
            }else{
                if(Slot<0&&link!=null&&now-lastHeard>5&&link.RetryJoin()){
                    ResetHandshake(now);return;
                }
                if(now-lastHeard>(Racing&&!Running?65:10)){
                    Close(Slot<0&&link!=null?"未收到参赛名单，请切换连接方式或让房主换线路":"房主连接超时",false);return;
                }
                if(!Connected&&now>=nextSend){
                    if(me.ticket==0||now-opened>1.5){
                        me.ticket=0;opened=now;Begin(Kind.Hello,me.nonce);
                    }else{Begin(Kind.Join,me.ticket);WritePerson(me);}
                    Send(server);nextSend=now+.31;
                }else if(AwaitingPick){
                    if(now>=nextSend){
                        SendArt(me,Slot,server,me.ticket);
                        Begin(Kind.Pick,me.ticket);WritePerson(me);Send(server);nextSend=now+.25;
                    }
                }else if(Connected&&!loaded)Submit(default,false,false,now);
            }
        }
        internal void Submit(Command c,bool lights,bool recover,double now){
            if(!Connected||Host)return;
            // Repeat edge IDs in subsequent inputs. Lost one-frame shifts or
            // recovery presses survive until the next packet, without firing
            // twice, and a release cannot erase a buffered shift in one Poll.
            bool shift=c.up&&!me.cmd.up||c.down&&!me.cmd.down;
            if(shift)me.shiftEdge=(byte)(((me.shiftEdge+2)&254)|(c.down?1:0));
            if(recover&&!me.recover)me.resetEdge=unchecked((byte)(me.resetEdge+1));
            me.cmd=c;me.recover=recover;
            if(now<nextSend&&!recover&&!shift&&lights==me.lights)return;
            me.lights=lights;
            Begin(Kind.Input,me.ticket);writer.Write((byte)Round);
            writer.Write((sbyte)Math.Round(Clamp(c.steer,-1,1)*127));writer.Write((byte)Math.Round(Sat(c.throttle)*255));
            writer.Write((byte)Math.Round(Sat(c.brake)*255));
            writer.Write((ushort)((c.handbrake>0?1:0)|(c.up?2:0)|(c.down?4:0)|(c.keyboard?8:0)|(c.analog?16:0)|
                (c.directThrottle?32:0)|(c.directBrake?64:0)|(loaded?128:0)|(lights?256:0)|(recover?512:0)));
            writer.Write(prediction.Ticks);
            writer.Write(me.shiftEdge);writer.Write(me.resetEdge);
            Send(server);nextSend=now+(loaded?.012:.27);
        }
        internal Command Remote(int i,Session race){
            var p=seats[i];var e=race.field[i];
            e.lowBeam=p.lights;
            if(race.ticks>0)p.consumed=p.firstTick+(++p.steps);
            if(p.recover){p.recover=false;if(!e.Guided&&race.ticks>0)race.Reposition(e);}
            if(p.shiftPending&&race.ticks>0){
                p.shiftPending=false;
                var c=p.cmd;c.up=(p.shiftEdge&1)==0;c.down=!c.up;
                return c;
            }
            return p.cmd;
        }
        internal void Publish(Session race,float seconds,double now){
            if(!Host||!Running||now<nextSend)return;
            int mask=0;for(int i=1;i<Count;i++)if(seats[i].gone)mask|=1<<i;
            int serial=++sequence;
            for(int i=1;i<Count;i++){
                if(seats[i].gone)continue;
                for(int first=0;first<Total;first+=LanSnapshot.Segment){
                    Begin(Kind.Frame,seats[i].ticket,serial);
                    LanSnapshot.Write(writer,race,seconds,mask,i,seats[i].consumed,first);
                    Send(seats[i].endpoint);
                }
            }
            nextSend=now+.024;
        }
        LanSnapshot Previous(int age)=>frames[(head+frames.Length-age)%frames.Length];
        // Offset from the newest complete frame. Adding a sub-frame offset
        // to a long race clock in float loses precision at high refresh rates.
        internal LanTraffic.Pose MotionAt(int slot,float offset){
            var end=frames[head];
            if(offset>=0){
                var last=Previous(1);
                return end.Pose(slot).Forward(last.Pose(slot),last.serial==0?0:end.time-last.time,offset);
            }
            for(int age=1;age<frames.Length;age++){
                var start=Previous(age);
                if(start.serial==0)break;
                float dt=end.time-start.time;
                offset+=dt;
                if(offset>=0&&dt>.0001f)
                    return LanTraffic.Pose.Between(start.Pose(slot),end.Pose(slot),dt,Sat(offset/dt));
                end=start;
            }
            return end.Pose(slot);
        }
        internal float Receive(Session race,double now,Command local=default,float dt=0){
            var b=frames[head];var a=Previous(1);
            WaitingForHost=now-b.arrived>.35;
            if(WaitingForHost)return b.countdown;
            if(a.serial==0)a=b;
            float gap=b.time-a.time;
            float f=gap<=0||gap>.15f?1:Sat((float)(now-b.arrived)/gap);
            if(dt>0)prediction.Drive(race,this,a,b,f,local,dt);
            else b.Apply(race,this,a,f);
            return b.countdown;
        }
    }
}
#endif
