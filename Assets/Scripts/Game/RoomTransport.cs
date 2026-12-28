#if SIMGT_ONLINE
using System;
using System.Net;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Collections;

namespace SimGT
{
    // One UTP connection per driver. Only the local room sees the virtual
    // endpoint IDs below. They never go to a socket or onto the clipboard.
    internal sealed class RoomTransport : IDisposable
    {
        readonly NetworkConnection[] peers=new NetworkConnection[LanRoom.Seats-1];
        readonly IPEndPoint[] addresses=new IPEndPoint[LanRoom.Seats-1];
        NetworkDriver driver;
        int serial;
        readonly bool host,relay;
        bool connected;
        internal bool Ready{get;private set;}
        internal string Failure{get;private set;}

        internal RoomTransport(bool owner,RelayServerData allocation){
            host=owner;relay=true;
            if(allocation.IsSecure==0)throw new ArgumentException("Secure Relay required");
            var settings=new NetworkSettings(Allocator.Temp);
            try{
                settings.WithNetworkConfigParameters(disconnectTimeoutMS:15000,heartbeatTimeoutMS:700);
                settings.WithRelayParameters(ref allocation);
                var socket=allocation.IsWebSocket!=0?
                    NetworkDriver.Create(new WebSocketNetworkInterface(),settings):NetworkDriver.Create(settings);
                Start(socket,allocation.Endpoint);
            }finally{settings.Dispose();}
        }

        // Local transport exercise for -simCheck. Never enabled by a room code.
        internal RoomTransport(bool owner,ushort port){
            host=owner;
            Start(NetworkDriver.Create(),NetworkEndpoint.LoopbackIpv4.WithPort(port));
        }

        void Start(NetworkDriver socket,NetworkEndpoint endpoint){
            driver=socket;
            try{
                if(host){
                    if(driver.Bind(relay?NetworkEndpoint.AnyIpv4:endpoint)!=0||driver.Listen()!=0)
                        throw new InvalidOperationException("Unable to listen");
                }else{
                    peers[0]=driver.Connect(endpoint);
                    if(!peers[0].IsCreated)throw new InvalidOperationException("Unable to connect");
                    addresses[0]=new IPEndPoint(IPAddress.Loopback,29640);
                }
            }catch{Dispose();throw;}
        }

        internal void Update(){
            driver.ScheduleUpdate().Complete();
            if(relay){
                var status=driver.GetRelayConnectionStatus();
                if(status==RelayConnectionStatus.AllocationInvalid||status==RelayConnectionStatus.NotUsingRelay){
                    Failure="中继连接已失效，请重新创建房间";return;
                }
                if(status!=RelayConnectionStatus.Established)return;
            }
            if(host){
                NetworkConnection incoming;
                while((incoming=driver.Accept()).IsCreated){
                    int free=-1;
                    for(int i=0;i<peers.Length;i++)if(!peers[i].IsCreated){free=i;break;}
                    if(free<0){driver.Disconnect(incoming);continue;}
                    peers[free]=incoming;
                    addresses[free]=new IPEndPoint(IPAddress.Loopback,30001+(serial++%34000));
                }
                Ready=true;
            }else if(!connected){
                var status=driver.GetConnectionState(peers[0]);
                if(status==NetworkConnection.State.Disconnected){Failure="未连上房主，请检查房间码或网络";return;}
                connected=Ready=status==NetworkConnection.State.Connected;
            }
        }

        internal bool HasPeer(IPEndPoint address)=>address!=null&&Array.IndexOf(addresses,address)>=0;
        internal int Receive(byte[] bytes,out IPEndPoint source){
            source=null;
            for(int i=0;i<64;i++){
                var evt=driver.PopEvent(out NetworkConnection peer,out DataStreamReader data);
                if(evt==NetworkEvent.Type.Empty)return -1;
                int j=Array.IndexOf(peers,peer);
                if(j<0)continue;
                if(evt==NetworkEvent.Type.Disconnect){
                    peers[j]=default;addresses[j]=null;
                    if(!host)Failure="房主已离开或中继连接中断";
                    continue;
                }
                if(evt!=NetworkEvent.Type.Data||data.Length<17||data.Length>LanRoom.MaxPacket||data.Length>bytes.Length)
                    continue;
                source=addresses[j];int length=data.Length;
                data.ReadBytes(new Span<byte>(bytes,0,length));
                return length;
            }
            return -1;
        }

        internal void Send(IPEndPoint destination,byte[] bytes,int length){
            if(!Ready||destination==null||length<1||length>LanRoom.MaxPacket)return;
            for(int j=0;j<peers.Length;j++){
                if(!peers[j].IsCreated||!destination.Equals(addresses[j]))continue;
                if(driver.BeginSend(peers[j],out DataStreamWriter writer,length)!=0)return;
                if(!writer.WriteBytes(new Span<byte>(bytes,0,length))){driver.AbortSend(writer);return;}
                driver.EndSend(writer);
                return;
            }
        }
        public void Dispose(){
            if(!driver.IsCreated)return;
            try{
                driver.ScheduleFlushSend().Complete();
                foreach(var peer in peers)if(peer.IsCreated)driver.Disconnect(peer);
                driver.ScheduleFlushSend().Complete();
            }finally{driver.Dispose();Ready=false;}
        }
    }
}
#endif
