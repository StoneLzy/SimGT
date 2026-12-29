// Device-free check of the production dispatch code. No Unity runtime,
// native symbols, controller discovery or actual motor writes.
using System;
using SimGT;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XInput;

namespace UnityEngine
{
    static class Application { public static bool isFocused=true; }
}
namespace UnityEngine.InputSystem
{
    class Gamepad
    {
        public bool native=true,added=true,enabled=true;
        public string displayName=>"USB test pad";
        public PadForces last;
        public int writes;
        public void SetMotorSpeeds(float low,float high){last=new PadForces(low,high,0,0);writes++;}
        public void ResetHaptics()=>SetMotorSpeeds(0,0);
    }
}
namespace UnityEngine.InputSystem.XInput
{
    class XInputController:Gamepad {}
    interface IXboxOneRumble { void SetMotorSpeeds(float low,float high,float lt,float rt); }
}
namespace SimGT
{
    static class Pilot { public static bool Trial; }
}
class Output
{
    sealed class Four:Gamepad,IXboxOneRumble
    {
        public void SetMotorSpeeds(float low,float high,float lt,float rt){
            last=new PadForces(low,high,lt,rt);writes++;
        }
    }
    static void Check(bool ok,string name){if(!ok)throw new Exception("Pad: "+name);}
    static void Main(){
        foreach(var pad in new Gamepad[]{new XInputController(),new Four()}){
            var output=new GamepadOutput();
            var force=new PadForces(.45f,.33f,.68f,.56f);
            void Send()=>output.Send(pad,force,.6f,1f/120);
            Pilot.Trial=true;Send();Pilot.Trial=false;
            Check(pad.writes==0,"inspection never plays");
            Send();
            Check(pad.last.Change(force.Output(.6f,pad is Four))==0,"routing");
            int initial=pad.writes;
            Send();Check(pad.writes==initial,"rate limit");
            output.Stop();output.Stop();
            Check(pad.writes==initial+1&&pad.last.Peak==0,"pause and replay");
            Send();pad.added=false;Send();
            Check(pad.last.Peak==0,"unplug clears motor cache");
            pad.added=true;output.Send(pad,default,.6f,1f/60);
            Check(pad.last.Peak==0,"reconnect without stale event");
            Send();pad.enabled=false;Send();pad.enabled=true;
            Check(pad.last.Peak==0,"disabled device");
            Send();Application.isFocused=false;Send();Application.isFocused=true;
            Check(pad.last.Peak==0,"focus lost");
            Send();output.Send(pad,force,0,0);
            Check(pad.last.Peak==0,"instant mute");
            Send();var swap=new Gamepad();
            output.Send(swap,force,1,0);
            Check(pad.last.Peak==0&&swap.last.Peak>0,"handoff");
            output.Send(swap,default,1,0);
            Check(swap.last.Peak==0,"zero bypasses throttle");
            int writes=swap.writes;
            for(int i=0;i<360;i++)output.Send(swap,default,1,1f/120);
            Check(swap.writes==writes,"quiet bus");
            Console.WriteLine($"Output {pad.GetType().Name} passed");
        }
    }
}
