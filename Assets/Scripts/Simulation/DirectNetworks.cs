#if SIMGT_ONLINE
using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace SimGT
{
    // Local interface inventory only. Call from room creation / manual refresh,
    // never from the simulation tick. There is no login check or remote probe.
    internal static class DirectNetworks
    {
        // IPAddress.TryParse alone accepts octal, hexadecimal and short forms.
        static bool Parse(string ip,out uint value){
            value=0;
            if(ip==null||ip.Length<7||ip.Length>15)return false;
            int parts=0,digits=0,n=0;
            for(int i=0;i<=ip.Length;i++){
                char c=i==ip.Length?'.':ip[i];
                if(c=='.'){
                    if(digits==0||++parts>4)return false;
                    value=(value<<8)|(uint)n;
                    digits=n=0;
                }else{
                    if(c<'0'||c>'9'||digits==3||digits!=0&&n==0)return false;
                    n=n*10+c-'0';
                    if(n>255)return false;
                    digits++;
                }
            }
            return parts==4&&(value>>24)>0&&(value>>24)<224;
        }
        internal static bool Valid(string ip)=>Parse(ip,out _);
        // RFC 6598 also serves carrier networks. This is a range check,
        // not evidence that a machine is running or signed into Tailscale.
        static bool Shared(uint ip)=>(ip&0xffc00000u)==0x64400000u;
        internal static bool IsOverlay(string ip)=>Parse(ip,out uint value)&&Shared(value);
        static bool Private(uint a)=>(a>>24)==10||(a>>20)==0xac1||(a>>16)==0xc0a8||(a>>16)==0xa9fe;
        internal static bool IsLocal(string ip)=>Parse(ip,out uint a)&&Private(a);
        internal sealed class Candidates
        {
            readonly bool overlay;
            readonly Dictionary<string,int> ranks=new Dictionary<string,int>(StringComparer.Ordinal);
            internal Candidates(bool overlay){this.overlay=overlay;}
            internal void Add(string ip,string name,string info,NetworkInterfaceType kind){
                if(kind==NetworkInterfaceType.Loopback||!Parse(ip,out uint a)||(a>>24)==127||Shared(a)!=overlay)return;
                var tag=(name+" "+info).ToLowerInvariant();
                bool branded=tag.Contains("tailscale");
                bool tunnel=kind==NetworkInterfaceType.Tunnel||kind==NetworkInterfaceType.Ppp||
                    tag.StartsWith("utun",StringComparison.Ordinal)||tag.StartsWith("tun",StringComparison.Ordinal)||
                    tag.Contains("wireguard")||tag.Contains("wintun");
                int rank;
                if(overlay){
                    rank=branded?0:tunnel?1:2;
                }else{
                    bool local=(a>>16)==0xa9fe;
                    if(!Private(a))return;
                    bool virtualAdapter=tunnel||branded||tag.Contains("virtual")||tag.Contains("vmnet")||
                        tag.Contains("vbox")||tag.Contains("docker")||tag.Contains("vethernet")||
                        tag.Contains("hyper-v")||tag.Contains("bridge")||tag.Contains("vpn")||tag.Contains("vmware");
                    rank=virtualAdapter?3:kind==NetworkInterfaceType.Ethernet||kind==NetworkInterfaceType.Wireless80211?0:1;
                    if(local)rank+=5;
                }
                if(!ranks.TryGetValue(ip,out int previous)||rank<previous)ranks[ip]=rank;
            }
            internal string[] Sorted(){
                var list=new List<string>(ranks.Keys);
                list.Sort((a,b)=>ranks[a]!=ranks[b]?ranks[a].CompareTo(ranks[b]):StringComparer.Ordinal.Compare(a,b));
                return list.ToArray();
            }
        }
        static bool Unavailable(Exception ex)=>ex is NetworkInformationException||ex is SocketException||
            ex is NotSupportedException||ex is NotImplementedException||ex is InvalidOperationException||
            ex is UnauthorizedAccessException||ex is System.Security.SecurityException;
        internal static string[] Addresses(bool overlay){
            var candidates=new Candidates(overlay);
            NetworkInterface[] interfaces;
            try{interfaces=NetworkInterface.GetAllNetworkInterfaces();}
            catch(Exception ex)when(Unavailable(ex)){return Array.Empty<string>();}
            foreach(var nic in interfaces){
                try{
                    if(nic.OperationalStatus!=OperationalStatus.Up||nic.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                    foreach(var addr in nic.GetIPProperties().UnicastAddresses){
                        if(addr.Address.AddressFamily==AddressFamily.InterNetwork)
                            candidates.Add(addr.Address.ToString(),nic.Name,nic.Description,nic.NetworkInterfaceType);
                    }
                }catch(Exception ex)when(Unavailable(ex)){
                    // A VPN can disappear while inspecting it. Keep other NICs.
                }
            }
            return candidates.Sorted();
        }
    }
}
#endif
