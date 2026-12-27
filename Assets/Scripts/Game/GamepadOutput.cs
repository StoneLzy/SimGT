using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XInput;

namespace SimGT
{
    // Use GameController only when a unique physical Xbox can be matched.
    // Virtual pads used by the inspection suite never reach the hardware.
    sealed class GamepadOutput
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        [DllImport("SimOptics")]static extern int SGPadModes();
        [DllImport("SimOptics")]static extern int SGPadPlay(int count,float low,float high,float lt,float rt);
        [DllImport("SimOptics")]static extern void SGPadQuiet();
#endif
        public static bool Xbox(Gamepad p)=>p!=null&&(p is XInputController||
            (p.displayName?.IndexOf("Xbox",StringComparison.OrdinalIgnoreCase)??-1)>=0);
        public static int Probe(Gamepad p){
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            if(!Pilot.Trial&&p!=null&&p.native&&Xbox(p)&&p.added){
                try{return SGPadModes();}
                catch(DllNotFoundException){}
                catch(EntryPointNotFoundException){}
            }
#endif
            return 0;
        }
        Gamepad target;
        int channels;
        PadForces prior;
        float next,elapsed;
        public void Send(Gamepad p,PadForces f,float volume,float dt){
            if(Pilot.Trial||!Application.isFocused||p==null||!p.added||volume<=0){Stop();return;}
            if(target!=p){Stop();target=p;channels=Probe(p);}
            var wanted=f.Output(volume,channels==4);
            next-=dt;elapsed+=dt;
            if(wanted.Peak==0&&prior.Peak==0)return;
            if(wanted.Peak>0&&prior.Peak>0&&(next>0||elapsed<.066f&&prior.Change(wanted)<.008f))return;
            next=.0155f;elapsed=0;
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            if(channels>0){
                if(SGPadPlay(channels,wanted.low,wanted.high,wanted.lt,wanted.rt)>0){
                    prior=wanted;return;
                }
                SGPadQuiet();channels=0;wanted=f.Output(volume,false);
            }
#endif
            p.SetMotorSpeeds(wanted.low,wanted.high);
            prior=wanted;
        }
        public void Stop(){
            if(target==null)return;
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            if(channels>0)SGPadQuiet();
            else
#endif
            if(target.added&&prior.Peak>0)target.ResetHaptics();
            target=null;channels=0;prior=default;next=elapsed=0;
        }
    }
}
