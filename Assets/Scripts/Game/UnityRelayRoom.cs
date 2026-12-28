#if SIMGT_ONLINE
using System;
using System.Net;
using System.Text;
using Unity.Networking.Transport.Relay;
using UnityEngine;
using UnityEngine.Networking;

namespace SimGT
{
    // Use Unity's public player APIs so that a guest can use a friend's
    // project for just this visit. The invitation never supplies a URL.
    internal sealed class UnityRelayRoom : IRoomLink
    {
        const string Auth="https://player-auth.services.api.unity.com/v1/authentication/anonymous";
        const string Api="https://relay-allocations.services.api.unity.com/v1/";
        enum Phase { Start,SignIn,Allocate,Bind,MakeCode,Playing,Closed }
#pragma warning disable 0649
        [Serializable] sealed class Identity { public string idToken;public int expiresIn; }
        [Serializable] sealed class Response { public Payload data; }
        [Serializable] sealed class Payload { public Allocation allocation;public string joinCode; }
        [Serializable] sealed class Allocation {
            public string allocationId,allocationIdBytes,key,connectionData,hostConnectionData,region;
            public Endpoint[] serverEndpoints;
        }
        [Serializable] sealed class Endpoint {
            public string connectionType,host;
            public bool secure;
            public int port;
        }
#pragma warning restore 0649
        static string cachedProject,cachedToken;
        static double expires;
        readonly bool host;
        readonly string project;
        readonly int region,mode;
        Allocation pending;
        bool web;
        internal string Route {get;private set;}="";
        static string Area(string id)=>id switch {
            "asia-northeast1"=>"东京","asia-southeast1"=>"新加坡","asia-south1"=>"孟买",
            "australia-southeast1"=>"悉尼","europe-west4"=>"荷兰","europe-north1"=>"芬兰",
            "europe-central2"=>"波兰","southamerica-east1"=>"圣保罗","us-west1"=>"美国西部",
            "us-central1"=>"美国中部","us-east1"=>"美国东部",_=>"自动分配"
        };
        string token,allocationId,code;
        Phase phase;
        double deadline;
        UnityWebRequest request;
        RoomTransport transport;

        public bool Ready=>phase==Phase.Playing&&transport!=null&&transport.Ready;
        public string Code=>Ready?code:"";
        public string Progress=>phase switch {
            Phase.Allocate=>host?"正在申请中继房间…":"正在查找房间…",
            Phase.Bind=>web?"正在连接兼容线路（WSS）…":"正在连接低延迟线路（UDP）…",
            Phase.MakeCode=>"正在生成房间码…",
            _=>"正在连接 Unity 联机服务…"
        };

        internal UnityRelayRoom(string id,string joinCode=null,int area=0,int protocol=0){
            region=area;mode=protocol;
            host=joinCode==null;
            project=RoomInvitation.Project(id);
            code=RoomInvitation.Code(joinCode);
        }

        // Local Unity Transport integration check. Never selected by a user invite.
        internal UnityRelayRoom(bool owner,ushort port){
            if(!Pilot.Trial)throw new InvalidOperationException();
            host=owner;
            transport=new RoomTransport(owner,port);
            phase=Phase.Bind;deadline=Time.realtimeSinceStartupAsDouble+10;
        }

        void Post(Phase next,string path,string body,double now){
            phase=next;deadline=now+16;
            request=new UnityWebRequest(next==Phase.SignIn?Auth:Api+path,"POST");
            request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            request.downloadHandler=new DownloadHandlerBuffer();
            request.redirectLimit=0;request.timeout=12;
            request.SetRequestHeader("Content-Type","application/json");
            if(next==Phase.SignIn){
                request.SetRequestHeader("ProjectId",project);
                request.SetRequestHeader("UnityEnvironment","production");
            }else request.SetRequestHeader("Authorization","Bearer "+token);
            request.SendWebRequest();
        }
        void Find(double now){
            if(host){
                string preferred=region==1?",\"region\":\"asia-northeast1\"":region==2?",\"region\":\"asia-southeast1\"":"";
                Post(Phase.Allocate,"allocate","{\"maxConnections\":"+(LanRoom.Seats-1)+preferred+"}",now);
            }
            else Post(Phase.Allocate,"join","{\"joinCode\":\""+code+"\"}",now);
        }
        string Failure(long status){
            if(status==401){cachedToken=null;expires=0;return "匿名身份已过期，请重试";}
            if(status==429)return "服务暂时限流，请稍后重试";
            if(status==402||status==403)return "项目暂不可用，请检查 Unity 云服务权限或配额";
            if(status==0)return "无法访问 Unity 联机服务，请检查网络或改用直连";
            if(phase==Phase.SignIn)return "无法连接云项目，请核对项目 ID 及匿名认证设置";
            if(!host&&(status==404||status==400||status==410))return "找不到房间，请检查邀请或让房主重新开房";
            if(status==409||status==422)return "暂时无法加入，房间可能已满或已开赛";
            return "中继服务暂不可用，请稍后重试（"+status+"）";
        }

        static RelayServerData Decode(Allocation value,bool owner,bool useWeb,out string id){
            id=RoomInvitation.Project(value?.allocationId);
            if(id.Length==0||value.serverEndpoints==null)throw new FormatException();
            var server=Array.Find(value.serverEndpoints,e=>e!=null&&e.secure&&e.connectionType==(useWeb?"wss":"dtls")&&
                e.port>0&&e.port<=65535&&!string.IsNullOrWhiteSpace(e.host));
            if(server==null)throw new FormatException();
            var key=Convert.FromBase64String(value.key);
            var bytes=Convert.FromBase64String(value.allocationIdBytes);
            var local=Convert.FromBase64String(value.connectionData);
            var remote=owner?local:Convert.FromBase64String(value.hostConnectionData);
            if(bytes.Length!=16||key.Length!=64||local.Length<1||local.Length>255||remote.Length<1||remote.Length>255)
                throw new FormatException();
            return new RelayServerData(server.host,(ushort)server.port,bytes,local,remote,key,true,useWeb);
        }
        void Bind(double now,bool socket){
            transport?.Dispose();transport=null;
            web=socket;
            var allocation=Decode(pending,host,web,out allocationId);
            transport=new RoomTransport(host,allocation);
            phase=Phase.Bind;deadline=now+(web||mode!=0?15:4.5);
            Route=Area(pending.region)+(web?"    /    WSS":"    /    UDP");
            if(Pilot.Trial)Debug.Log("SIMGT RELAY "+Route);
        }
        string Complete(double now){
            using var done=request;request=null;
            if(done.result!=UnityWebRequest.Result.Success)return Failure(done.responseCode);
            if(done.downloadedBytes>65536)return "中继服务响应异常";
            var json=done.downloadHandler.text;
            if(phase==Phase.SignIn){
                var identity=JsonUtility.FromJson<Identity>(json);
                if(string.IsNullOrEmpty(identity?.idToken))return "匿名连接失败，请检查项目设置";
                token=cachedToken=identity.idToken;cachedProject=project;
                expires=now+Math.Max(0,identity.expiresIn-90);
                Find(now);
            }else{
                var data=JsonUtility.FromJson<Response>(json)?.data;
                if(phase==Phase.MakeCode){
                    code=RoomInvitation.Code(data?.joinCode);
                    if(code.Length==0)return "房间码无效，请重新创建房间";
                    phase=Phase.Playing;token=null;
                }else{
                    pending=data?.allocation;
                    try{Bind(now,web||mode==2);}
                    catch(Exception)when(mode==0&&!web&&pending!=null){Bind(now,true);}
                }
            }
            return null;
        }
        public string Pump(double now){
            try{
                if(phase==Phase.Closed)return "房间已关闭";
                if(phase==Phase.Start){
                    if(project.Length==0||!host&&code.Length==0)return "请核对房间邀请";
                    if(cachedProject==project&&now<expires&&!string.IsNullOrEmpty(cachedToken)){
                        token=cachedToken;Find(now);
                    }else Post(Phase.SignIn,null,"{}",now);
                }
                if(transport!=null){
                    transport.Update();
                    if(phase==Phase.Bind&&mode==0&&!web&&pending!=null&&!transport.Ready&&
                        (transport.Failure!=null||now>=deadline)){
                        // Try the same allocation over encrypted TCP before its
                        // initial bind expires. Never switch mid-race.
                        Bind(now,true);return null;
                    }
                    if(transport.Failure!=null)return transport.Failure;
                    if(phase==Phase.Bind&&transport.Ready){
                        pending=null;
                        if(host&&project!=null)Post(Phase.MakeCode,"joincode","{\"allocationId\":\""+allocationId+"\"}",now);
                        else {phase=Phase.Playing;token=null;}
                    }
                }
                if(request!=null&&request.isDone)return Complete(now);
                if(phase!=Phase.Playing&&now>deadline)return "联机超时，请检查网络或选择其他连接方式";
                return null;
            }catch(FormatException){return "中继未返回有效的加密连接信息";}
            catch(Exception){return "联机服务连接失败，请重试或改用直连";}
        }
        public bool HasPeer(IPEndPoint address)=>transport!=null&&transport.HasPeer(address);
        public bool RetryJoin(){
            // A Relay bind can succeed even when the host's game messages
            // never arrive. Only before the first roster, try one fresh join.
            if(host||web||mode!=0||project==null||phase!=Phase.Playing)return false;
            transport?.Dispose();transport=null;
            phase=Phase.Start;web=true;Route="";
            if(Pilot.Trial)Debug.Log("SIMGT RELAY retrying unconfirmed guest over WSS");
            return true;
        }
        public int Read(byte[] bytes,out IPEndPoint peer)=>transport.Receive(bytes,out peer);
        public void Send(IPEndPoint peer,byte[] bytes,int length)=>transport?.Send(peer,bytes,length);
        public void Dispose(){
            phase=Phase.Closed;
            if(request!=null){if(!request.isDone)request.Abort();request.Dispose();request=null;}
            transport?.Dispose();transport=null;
            pending=null;token=allocationId=code=null;
        }
    }
}
#endif
