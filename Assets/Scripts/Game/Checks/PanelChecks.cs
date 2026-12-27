using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        bool swatches;
        void CheckStrip(){
            for(int i=0;i<8;i++){
                var c=i switch{0=>Color.black,1=>ink,2=>slate,3=>honey,4=>azure,5=>signal,6=>pearl,_=>Color.white};
                Box(416+i*136,422,136,100,c);
                Box(416+i*136,522,136,100,Color.white);
                Box(416+i*136,522,136,100,A(c,.5f));
            }
        }
        IEnumerator LightCalibrationChecks(){
            if(!Pilot.Trial)yield break;
            var display=HDROutputSettings.main;
            if(!PanelOutput.UsesPQ){
                OpenSettings();optionTab=1;
                yield return Expose("CalibrationSDR",45);
                CalibrateHDR();
                Verify(!calibrating,"SDR cannot present an HDR calibration target");
                Back();
                if(!display.available)yield break;
                RequestRange(true);yield return WaitFrames(38);
            }
            Verify(PanelOutput.UsesPQ,"PQ calibration on a real HDR output");
            if(!PanelOutput.UsesPQ)yield break;
            var legacy=JsonUtility.FromJson<Pilot>("{\"version\":9,\"exposure\":127,\"quality\":2,\"displayRange\":2}");
            legacy.Validate();
            Verify(legacy.exposure==127&&legacy.quality==2&&legacy.displayRange==2&&
                legacy.hdrPaper==0&&legacy.hdrMeter==0&&legacy.hdrHighPeak==0,"existing settings and adaptive defaults");
            Debug.Log($"HDR LEVELS {HdrLevels.SceneWhite} {MenuWhite} {HUDWhite} {HdrLevels.Peak(0,0)} {HdrLevels.Peak(2,0)}");
            const int press=16,cancel=32,down=512,left=1024,right=2048;
            var pad=UnityEngine.InputSystem.InputSystem.AddDevice("XboxGamepadMacOSNative") as UnityEngine.InputSystem.Gamepad;
            if(pad==null){Verify(false,"calibration pad layout");yield break;}
            IEnumerator Tap(int direction){
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new PadWire{buttons=(ushort)direction});
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new PadWire{buttons=0});
                yield return null;yield return null;
            }
            // This inspection runs with live input isolated. Deliver the
            // queued reports to the same input slot used by the launch tests.
            controls.trialPad=pad;
            try{
                pilot.displayRange=0;
                yield return WaitFrames(10);
                yield return Tap(4);yield return Tap(8192);
                yield return WaitFrames(38);
                Verify(page==Page.Setup&&optionTab==1,"Xbox opens display settings");
                for(int i=0;i<7;i++)yield return Tap(down);
                yield return Tap(left);yield return Tap(down);
                yield return Expose("BrightOptions",9);
                Verify(pilot.displayRange==2,"Xbox selects high brightness HDR");
                yield return Tap(press);
                yield return Expose("Calibration",22);
                Verify(calibrating&&old.Count==6,"Xbox opens calibration");
                if(!calibrating)yield break;
                int paper=previewPaper,meter=previewHUD,peak=previewPeak;
                yield return Tap(left);yield return Tap(down);yield return Tap(right);
                yield return Tap(down);yield return Tap(left);
                Verify(previewPaper==paper-5&&previewHUD==meter+5&&previewPeak==peak-20,"Xbox controls all three targets");
                yield return Tap(cancel);yield return WaitFrames(18);
                Verify(!calibrating&&pilot.hdrPaper==0&&pilot.hdrMeter==0&&pilot.hdrHighPeak==0&&page==Page.Setup,"B cancels pending values");
                yield return Tap(press);yield return WaitFrames(12);
                if(!calibrating){Verify(false,"return to calibration button");yield break;}
                previewPaper=80;previewHUD=150;previewPeak=400;
                yield return Expose("Custom",14);
                yield return Tap(down);yield return Tap(down);yield return Tap(down);
                // The nearest action is reset. Move to save explicitly.
                if(selected==3)yield return Tap(right);
                yield return Tap(press);yield return WaitFrames(16);
                var copy=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));copy.Validate();
                Verify(!calibrating&&copy.hdrPaper==80&&copy.hdrMeter==150&&copy.hdrHighPeak==400&&copy.hdrAutoPeak==0,
                    "Xbox saves independent paper, instruments and upper range");
                if(calibrating)yield break;
                yield return Tap(press);yield return WaitFrames(12);
                yield return Tap(down);yield return Tap(down);yield return Tap(down);
                if(selected==4)yield return Tap(left);
                yield return Tap(press);yield return WaitFrames(6);
                Verify(calibrating&&previewPaper==paper&&previewHUD==meter&&previewPeak==peak,"restore adaptive defaults");
                if(selected==3)yield return Tap(right);
                yield return Tap(press);yield return WaitFrames(10);
                Verify(!calibrating&&pilot.hdrPaper==0&&pilot.hdrMeter==0&&pilot.hdrHighPeak==0,"default calibration persists");
                yield return Tap(cancel);yield return WaitFrames(19);
            }finally{
                controls.trialPad=null;
                if(pad.added)UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
            }
            Verify(page==Page.Home&&rig.film.displayRange==2,"high brightness HDR applied");
            if(page!=Page.Home)yield break;
            yield return Expose("BrightHome",34);
            pilot.plan=new WeekendPlan{course=2,mode=Discipline.TimeTrial};
            ChangeCar(5);StartWeekend();yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            inspectionDt=.09f;
            while(!started||race.time<1)yield return null;
            inspectionDt=1/60f;
            yield return Expose("HighTrack",12);
            var film=rig.film;
            Verify(Mathf.Abs(film.Headroom*HdrLevels.SceneWhite-HdrLevels.Peak(2,0))<.2f,"race highlights use high target");
            pilot.hdrHighPeak=400;
            yield return Expose("Limit400",8);
            Verify(Mathf.Abs(film.Headroom*HdrLevels.SceneWhite-400)<.2f,"manual peak drives track tone mapping");
            var plate=new Texture2D(4,1,TextureFormat.RGBAHalf,false,true){filterMode=FilterMode.Point};
            for(int i=0;i<4;i++)plate.SetPixel(i,0,Color.white*(i==0?.18f:i==1?1:i==2?2:4));
            plate.Apply();
            try{
                film.referenceChart=plate;swatches=true;
                pilot.hdrMeter=80;yield return Expose("HUD80",5);
                pilot.hdrMeter=180;yield return Expose("HUD180",5);
                pilot.hdrMeter=0;
            }finally{swatches=false;film.referenceChart=null;VFX.Drop(plate);}
        }

        IEnumerator PanelChecks(){
            FramePacer.Set(-1);inspectionDt=1f/30;
            var display=HDROutputSettings.main;
            Debug.Log($"PANEL CHECK {display.active} {display.graphicsFormat} {display.displayColorGamut} {display.paperWhiteNits}");
            if(display.active)Verify(PanelOutput.UsesPQ&&PanelOutput.latest&&panelTransfer,"HDR10 interface transfer");
            ChangeCar(0);
            yield return Expose("Home",42);
            if(!display.active){photoBusy=true;yield return Expose("Art-Harbour",3);photoBusy=false;}
            swatches=true;
            yield return Expose("Swatches",3);
            swatches=false;
            OpenSettings();
            for(int j=0;j<6;j++){
                optionTab=j;yield return Expose("Options"+j,24);
            }
            Back();
            yield return Expose("Return",35);
            Change(Page.Garage,pilot.car+1);yield return Expose("Garage",23);
            if(!display.active){photoBusy=true;yield return Expose("Art-Garage",3);photoBusy=false;}
            Change(Page.Parts);yield return Expose("Workshop",23);
            if(display.available){
                bool was=display.active;
                foreach(bool mode in new[]{!was,was}){
                    RequestRange(mode);
                    yield return WaitFrames(30);
                    Verify(display.active==mode&&(!mode||PanelOutput.UsesPQ&&PanelOutput.latest),"interface mode switch "+mode);
                    swatches=true;
                    yield return Expose(mode?"SwitchHDR":"SwitchSDR",5);
                    swatches=false;
                }
            }
        }
    }
}
