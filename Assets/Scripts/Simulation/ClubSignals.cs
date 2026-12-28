using System;
using System.IO;
using System.Text;
using static System.MathF;

namespace SimGT
{
    public enum ClubCue
    {
        None,Move,Adjust,Confirm,Relay,Rack,Transport,Shutter,Back,Save,Purchase,Radio,Pit,Ready,
        Split,Record,Finish,Retry,Three,Two,One,Go,Approach,Insignia,Settle,
        Laurel,Trophies,Medal,Bronze,Silver,Gold,
        StopAward
    }

    // Decode just once on the main thread. The live mix and a frame-accurate
    // film render have independent heads reading the same immutable samples.
    public sealed class ClubBank
    {
        internal readonly short[][] clips=new short[(int)ClubCue.StopAward][];
        public readonly int rate;
        public ClubBank(byte[] data){
            using var stream=new MemoryStream(data,false);
            using var file=new BinaryReader(stream);
            if(file.ReadUInt32()!=0x31544753)throw new InvalidDataException("Club cues version");
            rate=file.ReadInt32();
            if(rate<16000||rate>96000||file.ReadInt32()!=clips.Length-1)throw new InvalidDataException("Club cues layout");
            for(int i=1;i<clips.Length;i++){
                string name=Encoding.ASCII.GetString(file.ReadBytes(16)).TrimEnd('\0');
                if(!Enum.TryParse(name,out ClubCue id)||(int)id!=i)throw new InvalidDataException("Missing cue "+(ClubCue)i);
                int count=file.ReadInt32();
                if(count<=1||count>rate*12||count*4>stream.Length-stream.Position)throw new InvalidDataException("Bad cue "+name);
                var samples=new short[2*count];
                if(BitConverter.IsLittleEndian){
                    Buffer.BlockCopy(data,(int)stream.Position,samples,0,count*4);
                    stream.Position+=count*4;
                }else for(int k=0;k<samples.Length;k++)samples[k]=file.ReadInt16();
                clips[i]=samples;
            }
            if(stream.Position!=stream.Length)throw new InvalidDataException("Trailing cue samples");
        }
    }

    public sealed partial class MotorDSP
    {
        public ClubBank Signals{set=>signals=value;}
        ClubBank signals;
        public volatile float musicMix=1;
        public volatile ClubCue LastCue;
        public static ClubCue Digit(int n)=>n>=3?ClubCue.Three:n==2?ClubCue.Two:n==1?ClubCue.One:ClubCue.Go;

        // One producer (main thread), one consumer (audio callback). Publish
        // after the slot has been filled. Do not block a driving input if
        // an audio device has been suspended.
        const int Mask=31;
        readonly ClubCue[] calls=new ClubCue[Mask+1];
        // Stamp only title calls. A late audio-device restart must not play a
        // queued drive-by after a skip, nor kill a new intro or a navigation cue.
        readonly int[] stamp=new int[Mask+1];
        volatile int titleGeneration=1;
        public void StopTitle()=>titleGeneration=unchecked(titleGeneration+1);
        volatile int writeHead,readHead;
        public bool Play(ClubCue cue){
            if(cue<=ClubCue.None||cue>ClubCue.StopAward||signals==null)return false;
            int next=(writeHead+1)&Mask;
            if(next==readHead)return false;
            stamp[writeHead]=cue>=ClubCue.Approach&&cue<=ClubCue.Settle?titleGeneration:0;
            calls[writeHead]=cue;
            writeHead=next;
            if(cue!=ClubCue.StopAward){beepId++;LastCue=cue;}
            return true;
        }
        struct SoundHead
        {
            public short[] samples;
            public double at;
            public float envelope;
            public bool closing,music,ceremony;
            public int title;
        }
        // Reserved music and trophy channels keep rapid menu actions from
        // stealing a prize cue. Fade current heads before an encore.
        readonly SoundHead[] heads=new SoundHead[12];
        int active,ordinary;
        float musicGain;
        void ReceiveCues(){
            int end=writeHead;
            int generation=titleGeneration;
            for(int j=0;j<active;j++)
                if(heads[j].title!=0&&heads[j].title!=generation)heads[j].closing=true;
            while(readHead!=end){
                int title=stamp[readHead];
                var cue=calls[readHead];
                readHead=(readHead+1)&Mask;
                if(title!=0&&title!=generation)continue;
                if(cue==ClubCue.StopAward){
                    for(int j=0;j<active;j++)if(heads[j].ceremony)heads[j].closing=true;
                    continue;
                }
                bool ceremony=cue>=ClubCue.Laurel;
                bool song=cue==ClubCue.Laurel||cue>=ClubCue.Bronze;
                if(ceremony){
                    for(int j=0;j<active;j++)if(heads[j].ceremony&&heads[j].music==song)heads[j].closing=true;
                }
                int k=active;
                if(!ceremony&&ordinary>=7||active==heads.Length){
                    k=-1;
                    for(int j=0;j<active;j++){
                        if(!ceremony&&heads[j].ceremony)continue;
                        if(k<0||heads[j].at>heads[k].at)k=j;
                    }
                    if(k<0)continue;
                    if(!heads[k].ceremony)ordinary--;
                }else active++;
                heads[k]=new SoundHead{title=title,samples=signals.clips[(int)cue],music=song,ceremony=ceremony,envelope=1};
                if(!ceremony)ordinary++;
            }
        }
        void SignalMix(float dt,float increment,ref float center,ref float width){
            for(int k=active-1;k>=0;k--){
                ref var h=ref heads[k];
                var pcm=h.samples;
                int frame=(int)h.at,j=frame*2;
                if(h.closing)h.envelope=Max(0,h.envelope-8f*dt);
                if(j+3>=pcm.Length||h.envelope<=0){
                    if(!h.ceremony)ordinary--;
                    heads[k]=heads[--active];heads[active]=default;
                    continue;
                }
                float u=(float)(h.at-frame);
                float l=pcm[j]+u*(pcm[j+2]-pcm[j]),r=pcm[j+1]+u*(pcm[j+3]-pcm[j+1]);
                float scale=h.envelope*(h.music?musicGain:alerts)*(1f/65536f);
                center+=(l+r)*scale;width+=(l-r)*scale;
                h.at+=increment;
            }
        }
    }
}
