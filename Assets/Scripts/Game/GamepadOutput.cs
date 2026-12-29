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
        public static bool Ready(Gamepad p)=>!Pilot.Trial&&Application.isFocused&&p!=null&&p.added&&p.enabled;
        public static int Probe(Gamepad p){
            if(!Ready(p)||!p.native)return 0;
            if(p is IXboxOneRumble)return 4;
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            if(Xbox(p)){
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
            if(!Ready(p)||volume<=0){Stop();return;}
            if(target!=p){Stop();target=p;channels=Probe(p);}
            var wanted=f.Output(volume,channels==4);
            next-=dt;elapsed+=dt;
            if(wanted.Peak==0&&prior.Peak==0)return;
            if(wanted.Peak>0&&prior.Peak>0&&(next>0||elapsed<.066f&&prior.Change(wanted)<.008f))return;
            next=.0155f;elapsed=0;
            if(channels==4&&p is IXboxOneRumble extended){
                extended.SetMotorSpeeds(wanted.low,wanted.high,wanted.lt,wanted.rt);
                prior=wanted;return;
            }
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
            if(channels>0&&!(target is IXboxOneRumble))SGPadQuiet();
            else
#endif
            if(prior.Peak>0){
                // Input System can reuse a disconnected device. Clear its
                // cached motor values too so reconnect cannot resume a hit.
                if(channels==4&&target is IXboxOneRumble extended)extended.SetMotorSpeeds(0,0,0,0);
                else target.ResetHaptics();
            }
            target=null;channels=0;prior=default;next=elapsed=0;
        }
    }
}
