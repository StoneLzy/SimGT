using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] rendering={"写实","彩色漫画","黑白漫画"};
        static readonly string[] rainLabels={"轻薄","适中","标准","浓雾"};
        static readonly int[] widths={1280,1600,1920,2560,0};
        static readonly int[] rates={60,90,120,-1};
        static readonly string[] rateLabels={"60 FPS","90 FPS","120 FPS","不限帧率"};
        static readonly string[] displayLabels={"1280 × 720","1600 × 900","1920 × 1080","2560 × 1440","屏幕原生"};
        readonly string[] presetDetails={
            "基础阴影和环境反射，保留湿地与车轮水雾。",
            "双级阴影，湿地动态倒影。",
            "四级阴影，车身映出邻车。",
            "四级阴影，追踪车身自身与邻车反射。"
        };
        readonly string[] effectsSummary={
            "环境探针 128   ·   阴影 1024   ·   62 米",
            "环境探针 256   ·   阴影 2048   ·   98 米",
            "环境探针 256   ·   阴影 4096   ·   148 米",
            "环境探针 512   ·   阴影 4096   ·   208 米"
        };
        static readonly string[] edgeLabels={"跟随预设","关闭","仅多重采样","边缘平滑","时域抗锯齿"};
        void ApplySampling(){
            rig.film.edges.setting=pilot.antialiasing;
            rig.film.edges.Cut();
            int samples=EdgeResolve.Samples(pilot.antialiasing,rig.quality);
            if(QualitySettings.antiAliasing!=samples)QualitySettings.antiAliasing=samples;
            rig.camera.allowMSAA=samples>0;
        }
        string SamplingLabel(){
            int mode=EdgeResolve.Mode(pilot.antialiasing,pilot.quality,pilot.art);
            int count=EdgeResolve.Samples(pilot.antialiasing,pilot.quality);
            string hardware=count>0?count+"× MSAA":"";
            if(mode==EdgeResolve.Hardware)return hardware;
            return count>0?hardware+"  +  "+edgeLabels[mode]:edgeLabels[mode];
        }
        static readonly string[] rangeLabels={"自动匹配","标准 SDR","高亮 HDR"};
        static readonly string[] rangeUnavailable={"标准 SDR","标准 SDR","标准 SDR"};
        static bool RangeAvailable=>!Application.isEditor&&HDROutputSettings.main.available&&
            (SystemInfo.hdrDisplaySupportFlags&HDRDisplaySupportFlags.AutomaticTonemapping)!=0;
        static void RequestRange(bool hdr){
            if(Application.isEditor)return;
            var display=HDROutputSettings.main;
            if(display.available&&display.active!=hdr&&!display.HDRModeChangeRequested&&
                (SystemInfo.hdrDisplaySupportFlags&HDRDisplaySupportFlags.RuntimeSwitchable)!=0)
                display.RequestHDRModeChange(hdr);
        }
        int selectedResolution=-1;
        bool selectedFull;
        float fpsDuration;
        int fpsFrames;
        void SampleRate(){
            float dt=Time.unscaledDeltaTime;
            if(dt<=0)return;
            fpsDuration+=dt;
            fpsFrames++;
            if(fpsDuration>=.527f){
                fps=fpsFrames/fpsDuration;
                fpsDuration=0;fpsFrames=0;
            }
        }
        void ApplyDisplay(bool changeWindow){
            FramePacer.Set(rates[pilot.frameCap]);
            if(!changeWindow||Application.isEditor)return;
            RequestRange(RangeAvailable&&pilot.displayRange!=1);
            int index=pilot.resolution;
            bool full=pilot.fullscreen||index==4;
            if(index==selectedResolution&&full==selectedFull&&Screen.fullScreen==full)return;
            selectedResolution=index;selectedFull=full;
            var monitor=Screen.mainWindowDisplayInfo;
            int w=widths[index];
            int h=w*9/16;
            if(index==4){
                w=monitor.width;h=monitor.height;
                if(w<1||h<1){w=Screen.currentResolution.width;h=Screen.currentResolution.height;}
            }
            if(w==Screen.width&&h==Screen.height&&Screen.fullScreen==full)return;
            var mode=full?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed;
            Screen.SetResolution(w,h,mode);
        }
        bool calibrating;
        int previewPaper,previewHUD,previewPeak,calibrationEntry;
        bool ReadableHDR=>PanelOutput.UsesPQ&&pilot.displayRange!=1;
        int FocusPeak=>pilot.displayRange==2?pilot.hdrHighPeak:pilot.hdrAutoPeak;
        int MenuWhite=>calibrating?previewPaper:HdrLevels.White(pilot.hdrPaper,false);
        int HUDWhite=>calibrating?previewHUD:HdrLevels.White(pilot.hdrMeter,true);
        void PreviewWhite(bool defaults){
            previewPaper=HdrLevels.White(defaults?0:pilot.hdrPaper,false);
            previewHUD=HdrLevels.White(defaults?0:pilot.hdrMeter,true);
            previewPeak=HdrLevels.Peak(pilot.displayRange,defaults?0:FocusPeak);
        }
        void CalibrateHDR(){
            if(!ReadableHDR)return;
            calibrationEntry=selected;
            calibrating=true;
            PreviewWhite(false);
            ResetUI();Reorient();
        }
        void CloseCalibration(bool save){
            if(save&&ReadableHDR){
                // A zero keeps the saved setting adaptive across displays and
                // gives profiles created before calibration sensible defaults.
                pilot.hdrPaper=previewPaper==HdrLevels.DefaultWhite(false)?0:previewPaper;
                pilot.hdrMeter=previewHUD==HdrLevels.DefaultWhite(true)?0:previewHUD;
                int peak=previewPeak==HdrLevels.Peak(pilot.displayRange,0)?0:previewPeak;
                if(pilot.displayRange==2)pilot.hdrHighPeak=peak;
                else pilot.hdrAutoPeak=peak;
                Notice("已保存 HDR 亮度");
                ApplyOptions();
            }
            calibrating=false;
            ResetUI(calibrationEntry);Reorient();
        }
        void DrawCalibration(){
            GUI.matrix=Matrix4x4.identity;opacity=1;
            Box(-edgeX,-edgeY,1920+2*edgeX,1080+2*edgeY,nightInk);
            Chrome("HDR 亮度校准","HDR10",false);
            DisplayCN(rangeLabels[pilot.displayRange],92,128,650,55,38,porcelain);
            Word("按平常使用的屏幕亮度调整。右侧为实时预览，数值单位为尼特。",94,195,21,mistGrey,1200);
            Word("系统参考白    "+Mathf.RoundToInt(HdrLevels.SceneWhite)+" 尼特",1130,195,21,cloud,656,Align.R);
            for(int j=0;j<3;j++){
                float y=257+j*194;
                StudioPane(76,y,876,173,27,-1,.765f);
                StudioPane(986,y,854,173,27,-1,.75f);
            }
            const int min=HdrLevels.MinWhite,max=HdrLevels.MaxWhite,step=HdrLevels.WhiteStep;
            Range(96,279,836,69,"界面白点",ref previewPaper,min,max," 尼特",step);
            Word("看最右侧的白色。调到文字清晰、长时间阅读不刺眼。",115,366,20,cloud,817);
            Range(96,473,836,69,"比赛仪表",ref previewHUD,min,max," 尼特",step);
            Word("计时与转速要易读，同时让眼睛能看到周围的暗部。",115,560,20,cloud,817);
            Range(96,667,836,69,"赛道高光",ref previewPeak,HdrLevels.LowPeak,HdrLevels.HighPeak," 尼特",HdrLevels.PeakStep);
            Word("调到最右两格仍能分辨亮度差。仅影响写实模式的高光。",115,754,20,cloud,817);
            Word("菜单与展厅",1032,272,19,cloud,750);
            Box(1032,482,750,124,VFX.Hex(0x14191e));
            Letter("LAP",1064,496,110,29,17,cloud);
            Digits("1:43.862",1061,523,350,67,52,Color.white,Align.L);
            for(int j=0;j<21;j++)Box(1454+j*14,517,10,15,j<15?Color.white:j<18?honey:signal);
            Digits("164",1451,534,99,53,43,Color.white,Align.L);
            Letter("km/h",1551,550,80,27,18,sand);
            Digits("4",1683,534,59,54,44,frost,Align.R);
            Word("车灯与反光",1032,659,19,cloud,750);
            for(int i=0;i<5;i++){
                int pct=i switch{0=>25,1=>50,2=>75,3=>90,_=>100};
                Letter(pct+"%",1032+150*i,779,150,27,17,cloud,Align.C);
            }
            if(Button(76,864,423,70,"恢复默认",false,true,21))PreviewWhite(true);
            if(Button(522,864,430,70,"保存校准",true,true,21))CloseCalibration(true);
            if(Button(1450,864,390,70,"取消",false,true,21))CloseCalibration(false);
            KeyHint(82,1009,controls.withPad?"B":"ESC","取消",56);
            Foot();
        }

        // GUI tint vertices use 8-bit linear colour. 8 and 16 sRGB both
        // quantise to 1/255 there. Use distinct low-end steps on Metal.
        static readonly byte[] brightnessSteps={0,13,22,34,46,69,96,128,163,197,222,238,247,255};
        void DisplaySettings(float x,float y,float w){
            bool sdr=!HDROutputSettings.main.active;
            const float h=45.85f;
            Select(x,y,w,h,"渲染风格",ref pilot.art,rendering);y+=h;
            Select(x,y,w,h,"画质预设",ref pilot.quality,Quality);y+=h;
            Select(x,y,w,h,"抗锯齿",ref pilot.antialiasing,edgeLabels);y+=h;
            if(Select(x,y,w,h,"渲染分辨率",ref pilot.resolution,displayLabels)&&pilot.resolution==4)pilot.fullscreen=true;
            y+=h;
            if(Toggle(x,y,w,h,"全屏显示",ref pilot.fullscreen)&&!pilot.fullscreen&&pilot.resolution==4)pilot.resolution=2;
            y+=h;
            Select(x,y,w,h,"帧率上限",ref pilot.frameCap,rateLabels);y+=h;
            bool available=RangeAvailable;
            Select(x,y,w,h,"动态范围",ref pilot.displayRange,available?rangeLabels:rangeUnavailable,available);y+=h;
            if(sdr)Range(x,y,w,h,"SDR 全局亮度",ref pilot.sdrBrightness,Pilot.MinSdr,Pilot.MaxSdr,"%",2);
            else if(Button(x+5,y+2,w-10,h-4,"校准 HDR 亮度",false,ReadableHDR,20))CalibrateHDR();
            y+=h;
            Toggle(x,y,w,h,"速度模糊",ref pilot.speedBlur);y+=h;
            Toggle(x,y,w,h,"附加后视镜",ref pilot.mirror);y+=h;
            Select(x,y,w,h,"雨天雾气",ref pilot.rainMist,rainLabels);y+=h;
            Range(x,y,w,h,"比赛曝光",ref pilot.exposure,65,140,"%");y+=h;
            Range(x,y,w,h,"视野调整",ref pilot.fov,-12,15,"°");y+=h;
            Toggle(x,y,w,h,"显示帧率",ref pilot.showFrames);
            int grade=pilot.quality;
            Timing("PRESET   /   0"+(grade+1),1041,269,375,32,19,polar);
            DisplayCN(Quality[grade],1041,306,456,56,39,porcelain);
            for(int j=0;j<4;j++)Box(1043+j*108,381,100*EaseOut((interfaceClock-tabTime-.051f*j)/.281f),3,j<=grade?honey:Snow(.17f));
            Word(presetDetails[grade],1043,405,22,frost,770);
            Word("抗锯齿    "+SamplingLabel(),1043,443,21,sand,770);
            Word(effectsSummary[grade],1043,481,21,cloud,770);
            bool ink=pilot.art!=0&&pilot.antialiasing==EdgeResolve.Temporal;
            Word(ink?"漫画模式自动切换到边缘平滑，保留网点纹理。":
                "返回后应用，画质预设不会更改分辨率与帧率上限。",1043,520,20,cloud,770);
            Word("雨天雾气只影响能见度，雨量、积水和轮胎抓地力保持不变。",1043,560,19,cloud,770);
            Box(1043,596,735,1,Snow(.18f));
            Latin(SystemInfo.graphicsDeviceName+"    /    "+SystemInfo.graphicsDeviceType,1043,sdr?608:628,24,frost,710);
            string info=rig.HardwareRays?"Metal 硬件光线追踪可用":"使用着色器光线追踪";
            Word(info,1043,sdr?645:674,19,cloud,720);
            string range=sdr?"SDR":HDROutputSettings.main.displayColorGamut.ToString();
            Word($"当前输出    {Screen.width} × {Screen.height}     {range}     {fps:0} FPS",1043,sdr?678:714,20,sand,720);
            if(sdr){
                Word("全局亮度实时调整画面和界面。请让灰阶两端的相邻色块都能分辨。",1043,712,18,cloud,746);
                for(int i=0;i<brightnessSteps.Length;i++){
                    byte g=brightnessSteps[i];
                    Box(1043+37*i,750,37,30,new Color32(g,g,g,255));
                }
                if(Button(1580,742,197,46,"亮度恢复 100%",false,true,19))pilot.sdrBrightness=100;
            }else{
                string advice=pilot.displayRange==1?"应用设置后可调整 SDR 全局亮度。":
                    !ReadableHDR?"亮度校准需要 HDR10 输出。":
                    $"界面 {MenuWhite}    仪表 {HUDWhite}    赛道高光 {HdrLevels.Peak(pilot.displayRange,FocusPeak)} 尼特";
                Word(advice,1043,751,18,cloud,746);
            }
            if(Button(1043,803,348,68,"应用画面设置")){
                ApplyOptions();Notice("已应用画面设置");
            }
            if(Button(1419,803,358,68,"打开照片文件夹"))OpenFolder(storage);
        }
    }
}
