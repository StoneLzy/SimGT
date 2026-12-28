using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator OpeningMeter(){
            // Measure a separate pass. No capture, PNG encoding, logging or I/O
            // occurs between these samples. Report presentation and draw cadence
            // separately so a held video frame cannot pass as a fresh camera pose.
            var frames=new List<float>(1024);
            var poses=new List<float>(1024);
            int duplicate=0,over33=0,over50=0;
            double start=Time.realtimeSinceStartupAsDouble;
            OpenTitle();
            for(int i=0;i<1000&&opening&&!openingStopped&&(!openingHadFrame||openingTime<.115f);i++)yield return null;
            var clip=prologue;
            if(clip==null||clip.Draws<2){
                Verify(false,"title stage running for cadence check");
                ReleaseTitle();yield break;
            }
            double began=Time.realtimeSinceStartupAsDouble,prior=began;
            int count=clip.Draws;float pose=clip.LastPose;
            while(opening&&prologue!=null&&openingTime<PrologueRig.Finish&&frames.Count<1800){
                yield return null;
                double now=Time.realtimeSinceStartupAsDouble;
                float ms=(float)(1000*(now-prior));prior=now;
                if(ms>33.334f)over33++;
                if(ms>50.001f)over50++;
                if(clip.LastPose<=pose||clip.Draws<=count)duplicate++;
                count=clip.Draws;pose=clip.LastPose;
                frames.Add(ms);poses.Add(pose);
            }
            double end=prior;
            if(frames.Count==0){Verify(false,"no title samples");ReleaseTitle();yield break;}
            int resolution=clip.Width,samples=clip.Samples;
            var rows=new string[frames.Count+1];rows[0]="frame,wall_ms,pose_seconds";
            var inv=CultureInfo.InvariantCulture;
            for(int i=0;i<frames.Count;i++)rows[i+1]=(i+1)+","+frames[i].ToString("F3",inv)+","+poses[i].ToString("F6",inv);
            File.WriteAllLines(Path.Combine(inspectionOutput,"opening.csv"),rows);
            frames.Sort();
            float P(float q)=>frames[Mathf.Clamp(Mathf.CeilToInt(q*frames.Count)-1,0,frames.Count-1)];
            Debug.Log($"OVERTURE width={resolution} msaa={samples} triangles={clip.Triangles} cap={FramePacer.Rate} "+
                $"warmupIncluding115ms={(began-start)*1000:F1} actual={frames.Count/(end-began):F2} FPS "+
                $"count={frames.Count} repeated={duplicate} p50={P(.5f):F2} p95={P(.95f):F2} p99={P(.99f):F2} "+
                $"worst={P(1):F2} over33={over33} over50={over50}");
            Verify(!openingStopped&&duplicate==0&&frames.Count>30,"new 3D pose every measured frame");
            Verify(P(.95f)<43&&P(1)<120,"no sustained title judder or severe single-frame stalls");
            LeaveTitle();
            for(int i=0;i<280&&opening;i++)yield return null;
        }
        bool checkingTitleAudio;
        IEnumerator OpeningChecks(){
            if(!Pilot.Trial||page!=Page.Home)yield break;
            int original=place;
            OpenTitle();
            mixCapture=rig.camera.gameObject.AddComponent<MixCapture>();
            mixCapture.Begin(12);
            checkingTitleAudio=true;
            for(int i=0;i<1320&&opening&&openingTime<.18f;i++)yield return null;
            Verify(opening&&openingHadFrame&&prologue!=null&&prologue.Draws>0&&!openingPoster,"live 3D launch without poster");
            yield return Expose("SimGT-Detail",1);
            for(int i=0;i<1320&&opening&&openingTime<.52f;i++)yield return null;
            yield return Expose("SimGT-Approach",1);
            for(int i=0;i<1320&&opening&&openingTime<1.24f;i++)yield return null;
            yield return Expose("SimGT-Line",1);
            for(int i=0;i<1320&&opening&&openingTime<2.84f;i++)yield return null;
            Verify(!openingStopped&&opening&&Motif("SimGT")&&prologue!=null&&prologue.LastPose>=2.5f,"title settles with a live camera");
            Verify(!music.Audible&&openingBeat==3,"three title cues before the theme");
            yield return Expose("SimGT-Title",1);
            bool Home()=>!opening&&prologue==null&&!openingPoster&&page==Page.Home&&!travelling&&place==original;
            for(int i=0;i<2000&&opening&&openingTime<5.12f;i++)yield return null;
            Verify(opening&&openingTime>5&&openingTail<0&&!music.Audible,"title stays until fresh input");
            int poses=prologue?.Draws??-1;
            yield return WaitFrames(8);
            Verify(poses>0&&prologue?.Draws==poses,"settled title holds the last 3D frame");
            Verify(TitlePulse(2.32f)>.99f&&TitlePulse(3.22f)<.01f&&TitlePulse(4.12f)>.99f,
                "start text pulses smoothly and repeats");
            var letterKeys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            try{
                InputSystem.QueueStateEvent(letterKeys,new KeyboardState(Key.K));yield return null;
                InputSystem.QueueStateEvent(letterKeys,new KeyboardState());yield return null;
                for(int i=0;i<140&&opening;i++)yield return null;
                Verify(Home(),"a letter releases the title without starting an event");
            }finally{
                DropTrialDevice(letterKeys);controls.trialKeys=null;
            }
            yield return Expose("SimGT-Harbour",62);
            for(int i=0;i<160&&!music.Audible;i++)yield return null;
            Verify(music.Audible&&music.source.clip&&music.source.clip.name=="Theme","theme follows opening");
            Verify(mixCapture.Finish(inspectionOutput,"Opening"),"recorded title and theme");
            checkingTitleAudio=false;
            yield return OpeningMeter();
            Verify(Home(),"camera stage released after timed pass");
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            try{
                OpenTitle(true);
                for(int i=0;i<1320&&opening&&openingTime<2.54f;i++)yield return null;
                yield return Expose("SimGT-Poster",1);
                Verify(opening&&prologue==null&&openingPoster,"fallback does not require a video decoder");
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Enter));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
                for(int i=0;i<140&&opening;i++)yield return null;
                Verify(Home()&&openingTime<4,"Return dismisses the title without entering a race");
            }finally{
                DropTrialDevice(keys);controls.trialKeys=null;
            }
            var mouse=controls.trialMouse=TrialDevice<Mouse>("Mouse");
            try{
                OpenTitle(true);
                yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(210,200)});
                yield return WaitFrames(3);
                Verify(opening&&openingTail<0,"moving the cursor does not start");
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState());yield return null;
                for(int i=0;i<140&&opening;i++)yield return null;
                Verify(Home(),"click enters once without activating a menu");
            }finally{
                DropTrialDevice(mouse);controls.trialMouse=null;ReleaseTitle();
            }
            var pad=controls.trialPad=TrialDevice<Gamepad>("Gamepad");
            try{
                OpenTitle(false,true);
                yield return null;
                InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=new Vector2(.79f,0)});
                yield return WaitFrames(5);
                Verify(opening&&openingTail<0&&controls.withPad,"stick selects a pad prompt but cannot start");
                InputSystem.QueueStateEvent(pad,new GamepadState());yield return null;
                InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.South));
                yield return null;
                InputSystem.QueueStateEvent(pad,new GamepadState());yield return null;
                for(int i=0;i<140&&opening;i++)yield return null;
                yield return WaitFrames(2);
                Verify(Home()&&openingTime<2.5f,"pad can skip while loading without activating home");
            }finally{
                DropTrialDevice(pad);controls.trialPad=null;ReleaseTitle();
            }
        }
    }
}
