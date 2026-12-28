#if SIMGT_ONLINE
using System;
namespace SimGT
{
    // Only public project identifiers and short-lived join codes go into
    // invitations. No endpoint URL, access token or allocation key is accepted.
    internal static class RoomInvitation
    {
        public const string Alphabet="6789BCDFGHJKLMNPQRTW";
        const string Prefix="SIMGT1:";
        public static string Project(string raw){
            if(string.IsNullOrWhiteSpace(raw)||raw.Length>64)return "";
            string s=raw.Trim();
            return (Guid.TryParseExact(s,"D",out var id)||Guid.TryParseExact(s,"N",out id))&&id!=Guid.Empty?
                id.ToString("D"):"";
        }
        public static string Code(string raw){
            if(string.IsNullOrWhiteSpace(raw)||raw.Length>32)return "";
            var value=raw.Trim().ToUpperInvariant();
            if(value.Length<6||value.Length>12)return "";
            foreach(char c in value)if(Alphabet.IndexOf(c)<0)return "";
            return value;
        }
        public static string Make(string project,string code){
            string p=Project(project),s=Code(code);
            return p.Length==0||s.Length==0?"":Prefix+p+":"+s;
        }
        public static bool Parse(string value,out string project,out string code){
            project=code="";
            if(string.IsNullOrWhiteSpace(value)||value.Length>96)return false;
            value=value.Trim();
            if(!value.StartsWith(Prefix,StringComparison.OrdinalIgnoreCase)){
                code=Code(value);
                return code.Length>0;
            }
            int split=value.IndexOf(':',Prefix.Length);
            if(split<0)return false;
            var id=Project(value.Substring(Prefix.Length,split-Prefix.Length));
            var key=Code(value.Substring(split+1));
            if(id.Length==0||key.Length==0)return false;
            project=id;code=key;
            return true;
        }
    }
}
#endif
