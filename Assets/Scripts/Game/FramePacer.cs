using System;
using UnityEngine;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
using UnityEngine.LowLevel;
using System.Runtime.InteropServices;
#endif

namespace SimGT
{
    // Use one deadline before input and the Unity time sample. Fixed-step
    // dynamics and audio still run at their own rates. No busy-wait and no
    // changes to system-wide timer resolution, power state or process QoS.
    static class FramePacer
    {
        // Timings are only requested by the in-player benchmark.
        internal static bool measuring;
        internal static double before,after;
        public static int NativeRate {get;private set;}
        public static int Rate=>NativeRate>0?NativeRate:Application.targetFrameRate;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        [DllImport("SimOptics")]static extern void SGPace(int rate);
        static bool installed,failed;
        static void Tick(){
            if(NativeRate<=0)return;
            if(measuring)before=Time.realtimeSinceStartupAsDouble;
            SGPace(NativeRate);
            if(measuring)after=Time.realtimeSinceStartupAsDouble;
        }
        static bool Install(){
            if(installed)return true;
            if(failed)return false;
            try {SGPace(0);}
            catch(Exception e) when(e is DllNotFoundException||e is EntryPointNotFoundException||e is BadImageFormatException){
                Debug.LogWarning("Platform timer unavailable. Using the engine limiter. "+e.Message);
                failed=true;return false;
            }
            var loop=PlayerLoop.GetCurrentPlayerLoop();
            var list=loop.subSystemList;
            int index=Array.FindIndex(list,s=>s.type==typeof(UnityEngine.PlayerLoop.TimeUpdate));
            if(index<0){failed=true;return false;}
            var next=new PlayerLoopSystem[list.Length+1];
            Array.Copy(list,0,next,0,index);
            next[index]=new PlayerLoopSystem{type=typeof(FramePacer),updateDelegate=Tick};
            Array.Copy(list,index,next,index+1,list.Length-index);
            loop.subSystemList=next;
            PlayerLoop.SetPlayerLoop(loop);
            installed=true;
            return true;
        }
#endif
        public static void Set(int rate,bool precise=true){
            QualitySettings.vSyncCount=0;
            NativeRate=0;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            if(precise&&rate>0&&Install())NativeRate=rate;
            if(installed)SGPace(0);
#endif
            Application.targetFrameRate=NativeRate>0?-1:rate;
        }
        public static void Release(){
            NativeRate=0;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            if(!installed)return;
            installed=false;
            var loop=PlayerLoop.GetCurrentPlayerLoop();
            loop.subSystemList=Array.FindAll(loop.subSystemList,s=>s.type!=typeof(FramePacer));
            PlayerLoop.SetPlayerLoop(loop);
            SGPace(0);
#endif
        }
    }
}
