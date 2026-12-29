using System;
using System.IO;
using static SimGT.SMath;

namespace SimGT
{
    // Speeds in m/s, signed lateral offset in metres (right is positive),
    // seconds from the flying line, applied pedals rather than raw requests.
    public readonly struct GhostPoint
    {
        public readonly float speed,line,gas,brake,elapsed;
        public readonly int gear;
        public GhostPoint(float speed,float line,float gas,float brake,int gear,float elapsed)
        {
            this.speed=speed;this.line=line;this.gas=gas;this.brake=brake;this.gear=gear;this.elapsed=elapsed;
        }
        public static GhostPoint Mix(GhostPoint a,GhostPoint b,float t)=>new GhostPoint(
            Lerp(a.speed,b.speed,t),Lerp(a.line,b.line,t),Lerp(a.gas,b.gas,t),Lerp(a.brake,b.brake,t),
            t<.5f?a.gear:b.gear,Lerp(a.elapsed,b.elapsed,t));
    }

    public sealed partial class Road
    {
        // 2 m between samples, with one final sample on the line even for
        // odd-length tapes. Never interpolate across the roll-in discontinuity.
        public const int GhostFormat=0x31474753; // SGG1
        GhostPoint[][] guide;
        public float GhostTime(int level)=>guide==null||(uint)level>=3?0:guide[level][guide[level].Length-1].elapsed;
        public bool GhostPace(float station,int level,out GhostPoint point)
        {
            point=default;
            if(guide==null||(uint)level>=3||float.IsNaN(station)||float.IsInfinity(station))return false;
            var rows=guide[level];
            float at=Wrap(station);
            int i=Limit((int)(at*.5f),0,rows.Length-2);
            float t=Sat((at-2*i)/(length-2*i<2?1:2));
            point=GhostPoint.Mix(rows[i],rows[i+1],t);return true;
        }
        public bool LoadGhostPace(byte[] bytes)
        {
            int count=1+(length+1)/2;
            if(bytes==null||bytes.Length!=12+3*count*11)return false;
            using var r=new BinaryReader(new MemoryStream(bytes,false));
            if(r.ReadInt32()!=GhostFormat||r.ReadInt32()!=Array.IndexOf(Tracks.Code,code)||r.ReadInt32()!=length)return false;
            var levels=new GhostPoint[3][];
            for(int k=0;k<levels.Length;k++){
                var rows=levels[k]=new GhostPoint[count];
                for(int i=0;i<count;i++){
                    var p=new GhostPoint(r.ReadUInt16()/128f,r.ReadInt16()/1024f,
                        r.ReadByte()/255f,r.ReadByte()/255f,r.ReadByte(),r.ReadSingle());
                    if(p.gear<1||p.gear>8||p.speed>160||p.speed<=0||Math.Abs(p.line)>20||
                       !(p.elapsed>=0&&p.elapsed<Math.Max(600,Tracks.LapWindow(length)))||(i==0?p.elapsed!=0:p.elapsed<=rows[i-1].elapsed))return false;
                    rows[i]=p;
                }
                if(k>0&&rows[count-1].elapsed>=levels[k-1][count-1].elapsed)return false;
            }
            guide=levels;return true;
        }
    }
}
