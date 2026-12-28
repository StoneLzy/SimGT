#if SIMGT_ONLINE
using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using SimGT;

static partial class Loopback
{
    static void NetworkChecks(){
        int count=0;
        void Expect(bool ok){
            if(!ok)throw new Exception("Direct network check #"+(count+1));
            count++;
        }
        foreach(var ip in new[]{null,"","10.1","1.2.3.4.","1..3.4","01.2.3.4","1.2.00.4","1.2.3.004",
            "1.256.3.4","999.2.3.4","0.0.0.0","224.0.0.1","255.255.255.255","::1","::ffff:127.0.0.1",
            "0xA.0.0.1","10.0.0.1:29640","10.0.0.1 "," 10.0.0.1","10.０.0.1","1.2.3.4\0","1.2.-3.4"})
            Expect(!DirectNetworks.Valid(ip)&&!DirectNetworks.IsOverlay(ip));
        foreach(var ip in new[]{"127.0.0.1","10.0.0.1","172.31.0.255","192.168.255.1","100.63.255.255","100.128.0.0"})
            Expect(DirectNetworks.Valid(ip)&&!DirectNetworks.IsOverlay(ip));
        for(int b=0;b<256;b++)foreach(string tail in new[]{".0.0",".255.255"})
            Expect(DirectNetworks.IsOverlay("100."+b+tail)==(b>=64&&b<=127));
        foreach(var ip in new[]{"10.0.0.1","172.16.1.1","172.31.255.255","192.168.0.1","169.254.1.2"})
            Expect(DirectNetworks.IsLocal(ip)&&!DirectNetworks.IsOverlay(ip));
        foreach(var ip in new[]{"127.0.0.1","100.64.0.1","172.32.2.2","192.167.0.1","198.51.100.1","1.2.3.4"})
            Expect(!DirectNetworks.IsLocal(ip));
        const string project="22adff20-c260-4df1-b79d-0aa1b87f6234",code="6FT8JB";
        string invite=RoomInvitation.Make(project.Replace("-",""),code.ToLowerInvariant());
        Expect(RoomInvitation.Parse(invite,out var id,out var parsed)&&id==project&&parsed==code);
        Expect(RoomInvitation.Parse("  6ft8jb ",out id,out parsed)&&id==""&&parsed==code);
        Expect(RoomInvitation.Make(project,"abcd")=="");
        Expect(RoomInvitation.Make(Guid.Empty.ToString(),code)=="");
        foreach(var bad in new[]{null,"","6FT8J0","6FT8J_",code+":443",invite+":123","https://"+code,
            "SimGT1:"+project+":"+code+"?token=foo","SIMGT1::"+code,code+code+"W",invite+"!","SIMGT1:127.0.0.1:"+code})
            Expect(!RoomInvitation.Parse(bad,out id,out parsed)&&id==""&&parsed=="");
        var lan=new DirectNetworks.Candidates(false);
        var vpn=new DirectNetworks.Candidates(true);
        Expect(lan.Sorted().Length==0&&vpn.Sorted().Length==0);
        void Add(string ip,string name,string info="",NetworkInterfaceType kind=NetworkInterfaceType.Ethernet){
            lan.Add(ip,name,info,kind);vpn.Add(ip,name,info,kind);
        }
        Add("127.0.0.1","en0");Add("10.4.4.4","lo","",NetworkInterfaceType.Loopback);
        Add("203.0.113.8","wan");Add("172.32.0.1","wan");Add("172.15.255.255","wan");
        Add("10.0.0.3","vEthernet (Hyper-V)");Add("172.16.1.1","docker0");
        Add("192.168.1.8","en0","",NetworkInterfaceType.Wireless80211);
        Add("169.254.1.2","eth1");Add("172.16.1.1","eth2");
        Add("100.64.0.5","wan");Add("100.92.4.3","utun7");
        Add("100.123.3.1","adapter","Tailscale Tunnel");Add("100.123.3.1","tun1");
        Expect(string.Join(",",lan.Sorted())=="172.16.1.1,192.168.1.8,10.0.0.3,169.254.1.2");
        Expect(string.Join(",",vpn.Sorted())=="100.123.3.1,100.92.4.3,100.64.0.5");
        foreach(bool overlay in new[]{false,true}){
            var unique=new HashSet<string>();
            foreach(string ip in DirectNetworks.Addresses(overlay))
                Expect(unique.Add(ip)&&!ip.StartsWith("127.")&&DirectNetworks.Valid(ip)&&DirectNetworks.IsOverlay(ip)==overlay);
        }
        Console.WriteLine("Direct networks "+count+" checks passed");
    }
}
#endif
