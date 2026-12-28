using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // A real 3D title stage. Keep the still image entirely off the normal
        // path, including when the player skips during asynchronous loading.
        const string Subtitle="Semi-realistic Driving Simulator";
        PrologueRig prologue;
        Texture2D openingPoster;
        bool opening,openingStopped,openingHadFrame;
        float introClock,openingTime,openingTail;
        int openingFrame,openingBeat;
        const float TitleReveal=1.04f;
        const float FadeDuration=.295f;
        const float TitlePulsePeriod=1.8f;
        static float TitlePulse(float t){
            float phase=Mathf.Max(0,t-2.32f)/TitlePulsePeriod;
            return .5f+.5f*Mathf.Cos(2*Mathf.PI*phase);
        }

        void OpenTitle(bool still=false,bool economy=false){
            if(opening)ReleaseTitle();
            opening=true;openingTime=introClock=0;openingTail=-1;
            openingStopped=openingHadFrame=false;
            openingBeat=0;
            openingFrame=Time.frameCount;
            Motif("SimGT");
            if(still||SystemInfo.graphicsShaderLevel<35){UseTitleStill();return;}
            prologue=new PrologueRig(economy||pilot.quality==0);
        }
        void UseTitleStill(){
            prologue?.Dispose();prologue=null;
            if(!openingPoster)openingPoster=Resources.Load<Texture2D>("Insignia/SimGTStart");
            sound.motor.StopTitle();
            openingTime=Mathf.Max(openingTime,1.05f);openingStopped=true;
        }
        void ReleaseTitle(){
            if(opening&&sound)sound.motor.StopTitle();
            opening=false;
            prologue?.Dispose();prologue=null;
            if(openingPoster){
                Resources.UnloadAsset(openingPoster);openingPoster=null;
            }
        }
        void LeaveTitle(){
            if(!opening||openingTail>=0)return;
            sound.motor.StopTitle();
            openingTail=0;
            controls.BlockButtons();controls.ResetNav();BeginHarbourReveal();
            inputEntry=Time.frameCount;
        }
        void AdvanceTitle(float dt){
            if(!inspecting&&!Application.isFocused)return;
            // The first visible frame is time zero. Loading the harbour, GPU
            // resources and title mesh never consumes part of the camera move.
            if(openingStopped){
                introClock+=dt;openingTime+=dt;
            }else if(prologue!=null){
                if(prologue.Failed)UseTitleStill();
                else if(openingHadFrame){
                    introClock+=dt;
                    openingTime+=Mathf.Min(.05f,dt);
                }else if(openingTail<0){
                    introClock+=dt;
                    if(prologue.Ready()){openingHadFrame=true;introClock=0;}
                    else if(introClock>1.45f)UseTitleStill();
                }
            }
            if(Time.frameCount!=openingFrame&&controls.titlePressed)LeaveTitle();
            // Gate each detail on the rendered pose clock. Loading or a
            // paused application must not advance the audio choreography.
            if(openingTail<0&&(openingHadFrame||openingStopped)){
                if(openingBeat==0){
                    if(!openingStopped)sound.Cue(ClubCue.Approach);
                    openingBeat=1;
                }
                if(openingBeat==1&&openingTime>=TitleReveal){
                    sound.Cue(ClubCue.Insignia);openingBeat=2;
                }
                if(openingBeat==2&&openingTime>=PrologueRig.Finish){
                    if(!openingStopped)sound.Cue(ClubCue.Settle);
                    openingBeat=3;
                }
            }
            if(openingTail>=0){
                openingTail+=dt;
                if(openingTail>=FadeDuration){
                    controls.ResetNav();inputEntry=Time.frameCount;
                    ReleaseTitle();
                }
            }
            MapCamera(openingTail>=0?dt:0);
        }
        void DrawTitle(){
            float k=openingTail>=0?1-Smooth01(openingTail/FadeDuration):1;
            if(k<=0)return;
            unit=Actions.Scale;
            var origin=Actions.Origin;
            x0=origin.x;y0=origin.y;edgeX=x0/unit;edgeY=y0/unit;
            var prev=GUI.color;float oldOpacity=opacity;opacity=1;
            var navy=VFX.Hex(0x07122c);
            float fade=Smooth01(introClock/.24f);
            Texture motion=openingHadFrame?prologue?.Draw(openingTime):null;
            Texture source=motion?motion:openingPoster;
            bool ready=motion||openingStopped;
            float imageAlpha=ready?fade:0;
            // Keep the harbour out of the opening fade. During the dissolve
            // only the letterbox needs a matte, so 16:10 and 16:9 fade alike.
            if(imageAlpha<1)Box(-edgeX,-edgeY,1920+2*edgeX,1080+2*edgeY,A(navy,k));
            else if(edgeY>0){
                Box(0,-edgeY,1920,edgeY,A(navy,k));Box(0,1080,1920,edgeY,A(navy,k));
            }else if(edgeX>0){
                Box(-edgeX,0,edgeX,1080,A(navy,k));Box(1920,0,edgeX,1080,A(navy,k));
            }
            if(source){
                // Never crop the type or the bodywork on 16:10 or ultrawide.
                Photo(source,0,0,1920,1080,Snow(k*imageAlpha));
            }
            float primary=EaseOut((openingTime-TitleReveal)/.83f);
            float subtitle=EaseOut((openingTime-1.25f)/.82f);
            float prompt=EaseOut((openingTime-1.65f)/.67f);
            if(primary>0){
                var title=Motif("SimGT");
                // Keep title and subtitle inside the blue curve even on
                // an ultrawide display. Never position them from the letterbox.
                const float width=712;
                if(title)Photo(title,157,265+17*(1-primary),width,width*96/380,Snow(primary*k));
                else Type("SimGT",157,262,730,186,149,Snow(primary*k),Face.Italic);
                Type(Subtitle,164,462+10*(1-subtitle),739,60,40,A(VFX.Hex(0xdfebff),.94f*k*subtitle),Face.Light);
                float pulse=TitlePulse(openingTime);
                float y=608+10*(1-prompt);
                float a=k*prompt;
                Pill(165,y+15,10,10,A(signal,a*Mathf.Lerp(.52f,1f,pulse)));
                Type(controls.withPad?"按 A 开始":"按任意键开始",191,y,470,40,22,
                    Snow(a*Mathf.Lerp(.35f,.98f,pulse)));
            }
            GUI.color=prev;opacity=oldOpacity;
        }
    }
}
