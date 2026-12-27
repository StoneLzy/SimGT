using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace SimGT
{
    // QA only. App-local, post-mix listener tap. It cannot see system
    // playback, playlists or microphone input. Do not play tests out loud.
    public sealed class MixCapture:MonoBehaviour
    {
        readonly float[] pcm=new float[48000*2*24];
        volatile int offset,channels,limit;
        int rate;
        public void Begin(float seconds){
            rate=AudioSettings.outputSampleRate;
            offset=0;channels=0;limit=Math.Min(pcm.Length,(int)(seconds*2*rate));
        }
        readonly float[] filmFrame=new float[1600];
        public void FilmStart(){limit=offset=0;channels=2;rate=48000;}
        public void Print(MotorDSP motor){
            motor.Process(filmFrame,2,48000);
            if(offset+filmFrame.Length>pcm.Length)throw new InvalidOperationException("Longer than the print buffer");
            Array.Copy(filmFrame,0,pcm,offset,filmFrame.Length);
            offset+=filmFrame.Length;
        }
        public bool Done=>offset>=limit;
        public int Count=>offset;
        void OnAudioFilterRead(float[] data,int width){
            int n=Math.Min(limit-offset,data.Length);
            if(n>0){
                channels=width;
                Array.Copy(data,0,pcm,offset,n);
                offset+=n;
            }
            Array.Clear(data,0,data.Length);
        }
        public bool Finish(string directory,string name){
            limit=0;
            int size=offset;
            if(size==0||channels==0)return false;
            float peak=0;
            int count=channels;
            using var stream=new BinaryWriter(File.Create(Path.Combine(directory,name+".wav")));
            void Label(string label)=>stream.Write(Encoding.ASCII.GetBytes(label));
            Label("RIFF");stream.Write(36+size*2);Label("WAVE");Label("fmt ");stream.Write(16);
            stream.Write((short)1);stream.Write((short)count);stream.Write(rate);stream.Write(rate*2*count);
            stream.Write((short)(count*2));stream.Write((short)16);Label("data");stream.Write(size*2);
            for(int j=0;j<size;j++){
                if(!float.IsFinite(pcm[j]))return false;
                peak=Mathf.Max(peak,Mathf.Abs(pcm[j]));
                stream.Write((short)Mathf.RoundToInt(Mathf.Clamp(pcm[j],-1,1)*32767));
            }
            Debug.Log($"MIX {name} {count} x {rate} Hz   {size/(float)(count*rate):F2}s peak {peak:F4}");
            return peak>.002f&&peak<.98f;
        }
    }
}
