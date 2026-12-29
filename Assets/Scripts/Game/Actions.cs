using UnityEngine;
using UnityEngine.InputSystem;

namespace SimGT
{
    // Sample controls once per presented frame. All 240 Hz steps in that frame
    // share the same command. The gearbox detects press edges separately.
    public sealed class Actions
    {
        // Persist the index. Keep existing choices in order for saved profiles.
        internal static readonly string[] PhotoLabels={"Ctrl + F","J","K","F8","F","关闭"};
        internal const int PhotoOff=5;
        static bool PhotoPressed(Keyboard keyboard,int binding){
            if(keyboard==null)return false;
            Key key=binding switch{
                0=>Key.F,1=>Key.J,2=>Key.K,3=>Key.F8,4=>Key.F,_=>Key.None
            };
            if(key==Key.None||!keyboard[key].wasPressedThisFrame)return false;
            return binding!=0||keyboard.leftCtrlKey.isPressed||keyboard.rightCtrlKey.isPressed;
        }
        public Command drive;
        public bool back,pause,up,down,left,right,accept,prev,next,tyre,tyreBack,box,recover,reverse,camera;
        public bool photo,hud,into,rank,playToggle,saveShot,drag,press,released,pointed,withPad;
        public bool seekL,seekR,guide,lights,radar,route;
        internal bool quickStart,spacePressed,titlePressed;
        public int navX,navY,seatKey,radioKey;
        internal bool teamHold,teamMenu;
        internal PitWallInput teamAction;
        public bool recenter,lookHeld;
        bool grabbedCabin;
        public float wheel,push;
        // Input System 1.20 already normalises a detent to 1, including
        // on Windows unless the project explicitly requests native units.
        internal static float ScrollSteps(float y,bool nativeWindows)=>
            Mathf.Clamp(nativeWindows?y/120f:y,-2,2);
        public Vector2 pointer,movement,rotate,pan;
        // Relative motion is independent of the UI pointer. This keeps the
        // full circle reachable at a screen edge, including on a trackpad.
        public Vector2 glance;
        int settling;
        bool relative;
        public void DrivePointer(bool active){
            if(relative==active&&(!active||Cursor.lockState==CursorLockMode.Locked))return;
            relative=active;settling=2;
            Cursor.lockState=active?CursorLockMode.Locked:CursorLockMode.None;
            glance=Vector2.zero;
        }
        public static float Scale=>Mathf.Min(Screen.width/1920f,Screen.height/1080f);
        public static Vector2 Origin=>new Vector2(Screen.width-1920*Scale,Screen.height-1080*Scale)*.5f;
        public Gamepad padDevice{get;private set;}
        public bool padLost{get;private set;}
        public bool stickNav;
        public bool isXbox=>GamepadOutput.Xbox(padDevice);
        public bool padActive{get;private set;}
        public float gas,stop,rawX,rawGas,rawStop;
        public int quickView,focusStep,transport;
        bool discChord;
        public int channels{get;private set;}
        readonly PadFeel feel=new PadFeel();
        readonly GamepadOutput output=new GamepadOutput();
        float repeat,stickHeld,refresh;
        int oldX,oldY;
        bool lockSouth,lockShift,lastThrottle,lastBrake,padHeld;
        public void BlockButtons(){lockSouth=lockShift=true;}
        public void ResetNav(){navX=navY=0;press=accept=released=false;repeat=.31f;}
        static bool PadButtonDown(Gamepad p)=>
                p.buttonSouth.wasPressedThisFrame||p.buttonEast.wasPressedThisFrame||
                p.buttonWest.wasPressedThisFrame||p.buttonNorth.wasPressedThisFrame||
                p.rightShoulder.wasPressedThisFrame||p.leftShoulder.wasPressedThisFrame||
                p.leftStickButton.wasPressedThisFrame||p.rightStickButton.wasPressedThisFrame||
                p.startButton.wasPressedThisFrame||p.selectButton.wasPressedThisFrame;
        static bool Active(Gamepad p){
            return p!=null&&p.added&&p.enabled&&(PadButtonDown(p)||
                p.dpad.ReadValue().sqrMagnitude>.16f||p.leftStick.ReadValue().sqrMagnitude>.04f||
                p.rightStick.ReadValue().sqrMagnitude>.04f||p.leftTrigger.ReadValue()>.055f||p.rightTrigger.ReadValue()>.055f);
        }
        Gamepad Choose(float dt,bool monitor,Gamepad current){
            var p=padDevice;
            bool lost=p!=null&&(!p.added||!p.enabled);
            padLost=lost&&padActive;
            if(lost){StopFeedback();padActive=withPad=false;p=null;}
            if(p==null||current!=p&&Active(current))p=current;
            if(p==null||!p.added||!p.enabled)p=null;
            if(p!=padDevice){
                StopFeedback();stickHeld=0;padDevice=p;refresh=0;channels=0;
                if(p!=null&&isXbox){withPad=true;padActive=true;}
            }
            refresh-=dt;
            if(monitor&&refresh<=0){channels=GamepadOutput.Probe(p);refresh=1;}
            return p;
        }
        // Only isolated input inspections supply devices here. Their
        // synthetic reports must never switch to a connected user's pad.
        internal Gamepad trialPad;
        internal Keyboard trialKeys;
        internal Mouse trialMouse;
        public void Read(float dt,PadTuning tune,bool monitor,bool replay,bool scripted=false,int photoShortcut=0,bool spaceBrake=false){
            // Background captures must not seek, rotate or pause when the
            // user works in another application. Still clear button edges
            // every frame so explicit inspection commands are single-shot.
            var k=scripted?trialKeys:Keyboard.current;
            var p=Choose(dt,monitor,scripted?trialPad:Gamepad.current);
            if(replay)StopFeedback();
            var m=scripted?trialMouse:Mouse.current;
            bool Hold(Key t)=>k!=null&&k[t].isPressed;
            bool Tap(Key t)=>k!=null&&k[t].wasPressedThisFrame;
            bool pad=p!=null;
            var pos=m!=null?m.position.ReadValue():Vector2.zero;
            Vector2 point=(new Vector2(pos.x,Screen.height-pos.y)-Origin)/Scale;
            movement=point-pointer;pointer=point;
            glance=Vector2.zero;
            if(settling>0){settling--;movement=Vector2.zero;}
            else if(relative&&m!=null){
                var delta=m.delta.ReadValue()/Mathf.Max(.5f,Scale);
                glance=new Vector2(delta.x,-delta.y);
            }
            press=m!=null&&m.leftButton.wasPressedThisFrame;
            // A fresh press is required. Device changes, analogue drift and
            // menu repeat events must never dismiss the idle title screen.
            bool keyPressed=k!=null&&k.anyKey.wasPressedThisFrame;
            bool padPressed=pad&&(PadButtonDown(p)||p.dpad.up.wasPressedThisFrame||p.dpad.down.wasPressedThisFrame||
                       p.dpad.left.wasPressedThisFrame||p.dpad.right.wasPressedThisFrame);
            titlePressed=press||keyPressed||padPressed;
            released=m!=null&&m.leftButton.wasReleasedThisFrame;
            drag=m!=null&&m.leftButton.isPressed&&!press;
            if(press)grabbedCabin=point.y<695;
            lookHeld=drag&&grabbedCabin;
            bool rs=pad&&p.rightStickButton.isPressed;
            recenter=Tap(Key.Z)||m!=null&&m.rightButton.wasPressedThisFrame||
                pad&&(replay?p.rightStickButton.wasPressedThisFrame:p.rightStickButton.wasReleasedThisFrame&&stickHeld<.19f);
            if(discChord)recenter=false;
            if(!rs)discChord=false;
            stickHeld=rs?stickHeld+dt:0;
            seatKey=Tap(Key.Digit1)?1:Tap(Key.Digit2)?2:Tap(Key.Digit3)?3:Tap(Key.Digit4)?4:0;
            radioKey=Tap(Key.Digit6)?6:Tap(Key.Digit5)?5:seatKey;
            teamMenu=Tap(Key.Space)||pad&&p.leftShoulder.wasPressedThisFrame;
            bool shoulder=pad&&p.rightShoulder.isPressed;
            teamHold=shoulder||Hold(Key.LeftShift)||Hold(Key.RightShift);
            teamAction=shoulder?new PitWallInput(p.buttonNorth.isPressed,p.buttonSouth.isPressed,
                p.rightTrigger.ReadValue(),p.leftTrigger.ReadValue(),p.dpad.left.isPressed?-1:p.dpad.right.isPressed?1:0)
                :teamHold?new PitWallInput(Hold(Key.E),Hold(Key.Q),Hold(Key.W)?1:0,Hold(Key.S)?1:0,
                    Hold(Key.A)||Hold(Key.LeftArrow)?-1:Hold(Key.D)||Hold(Key.RightArrow)?1:0):default;
            pointed=movement.sqrMagnitude>.05f||glance.sqrMagnitude>.05f||press||m!=null&&m.scroll.ReadValue().sqrMagnitude>.01f;
            bool native=(Application.platform==RuntimePlatform.WindowsPlayer||Application.platform==RuntimePlatform.WindowsEditor)
                &&InputSystem.settings.scrollDeltaBehavior==InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange;
            wheel=m==null?0:ScrollSteps(m.scroll.ReadValue().y,native);
            rotate=pad?p.rightStick.ReadValue():Vector2.zero;
            rotate.y=-rotate.y;
            pan=pad?p.leftStick.ReadValue():Vector2.zero;
            rawX=pad?Mathf.Clamp(p.leftStick.ReadUnprocessedValue().x,-1,1):0;
            float ax=PadTuning.Axis(rawX,tune.steeringDead);
            bool steerL=Hold(Key.A)||Hold(Key.LeftArrow),steerR=Hold(Key.D)||Hold(Key.RightArrow);
            bool keyGas=Hold(Key.W)||Hold(Key.UpArrow);
            // These bindings affect only the pedal channels. S must still
            // navigate down and Space must still operate photos and playback.
            bool sKey=Hold(Key.S),spaceKey=Hold(Key.Space),downKey=Hold(Key.DownArrow);
            bool keyBrake=downKey||(spaceBrake?spaceKey:sKey);
            bool keyHandbrake=spaceBrake?sKey:spaceKey;
            int digital=(steerR?1:0)-(steerL?1:0);
            rawGas=pad?Mathf.Clamp01(p.rightTrigger.ReadValue()):0;
            rawStop=pad?Mathf.Clamp01(p.leftTrigger.ReadValue()):0;
            float rt=gas=tune.Pedal(rawGas),lt=stop=tune.Pedal(rawStop);
            bool activity=Active(p);
            bool driveKeys=steerL||steerR||keyGas||keyBrake||keyHandbrake||Hold(Key.Q)||Hold(Key.E);
            if(activity)padActive=true;
            else if(driveKeys)padActive=false;
            // The prompt follows fresh input, independently of pedal
            // ownership. A held trigger must not steal keyboard labels
            // back on the frame immediately after a key press.
            if(padPressed||replay&&activity)withPad=true;
            else if(keyPressed||press||wheel!=0)withPad=false;
            else if(activity&&!padHeld)withPad=true;
            else if(!activity&&(pointed||driveKeys))withPad=false;
            padHeld=activity;
            if(!pad||!p.buttonSouth.isPressed)lockSouth=false;
            if(!pad||!p.rightShoulder.isPressed&&!p.leftShoulder.isPressed)lockShift=false;
            bool throttleAxis=pad&&!keyGas&&(rt>0||padActive||lastThrottle);
            bool brakeAxis=pad&&!keyBrake&&(lt>0||padActive||lastBrake);
            drive=new Command{
                keyboard=k!=null,
                steer=digital!=0?digital:ax,
                throttle=keyGas?1:rt,brake=keyBrake?1:lt,
                directThrottle=throttleAxis,directBrake=brakeAxis,
                up=Hold(Key.E)||pad&&!lockShift&&p.rightShoulder.isPressed,
                down=Hold(Key.Q)||pad&&!lockShift&&p.leftShoulder.isPressed,
                analog=pad&&digital==0&&(padActive||ax!=0),
                handbrake=keyHandbrake||pad&&!lockSouth&&p.buttonSouth.isPressed?1:0};
            lastThrottle=!keyGas&&rt>0;lastBrake=!keyBrake&&lt>0;
            push=rt-lt;
            pause=pad&&p.startButton.wasPressedThisFrame;
            back=Tap(Key.Escape)||Tap(Key.Backspace)||pad&&p.buttonEast.wasPressedThisFrame;
            bool enter=Tap(Key.Enter)||Tap(Key.NumpadEnter);
            accept=enter||pad&&p.buttonSouth.wasPressedThisFrame;
            quickStart=enter||pad&&p.buttonWest.wasPressedThisFrame;
            spacePressed=Tap(Key.Space);
            prev=Tap(Key.Q)||pad&&p.leftShoulder.wasPressedThisFrame;
            next=Tap(Key.E)||pad&&p.rightShoulder.wasPressedThisFrame;
            bool ls=pad&&p.leftStickButton.isPressed;
            focusStep=ls&&p.rightShoulder.wasPressedThisFrame?1:ls&&p.leftShoulder.wasPressedThisFrame?-1:0;
            if(focusStep!=0)prev=next=false;
            bool north=pad&&p.dpad.up.wasPressedThisFrame,south=pad&&p.dpad.down.wasPressedThisFrame;
            bool west=pad&&p.dpad.left.wasPressedThisFrame,east=pad&&p.dpad.right.wasPressedThisFrame;
            transport=Tap(Key.U)?ClubMusic.Previous:Tap(Key.I)?ClubMusic.Toggle:Tap(Key.O)?ClubMusic.Next:0;
            if(rs&&!ls){
                if(west||north||east){
                    transport=west?ClubMusic.Previous:east?ClubMusic.Next:ClubMusic.Toggle;
                    discChord=true;
                }
                north=west=east=false;
            }
            if(discChord||rs&&!replay)rotate=Vector2.zero;
            quickView=ls?(north?1:west?2:east?3:south?4:0):0;
            if(replay&&quickView>0)seatKey=quickView;
            route=Tap(Key.N)||!replay&&ls&&east;
            tyre=Tap(Key.T)||!ls&&east;
            tyreBack=!ls&&west;
            box=Tap(Key.P)||!ls&&north;
            guide=Tap(Key.G)||!ls&&west;
            recover=Tap(Key.R)||pad&&p.buttonWest.wasPressedThisFrame;
            reverse=Hold(Key.V)||Hold(Key.LeftShift)||rs&&!discChord&&stickHeld>=.19f;
            lights=Tap(Key.L)||pad&&p.leftStickButton.isPressed&&p.buttonNorth.wasPressedThisFrame;
            camera=Tap(Key.C)||pad&&p.buttonNorth.wasPressedThisFrame&&!p.leftStickButton.isPressed;
            photo=PhotoPressed(k,photoShortcut)||pad&&p.selectButton.wasPressedThisFrame;
            radar=Tap(Key.M)||pad&&p.leftStickButton.isPressed&&p.dpad.down.wasPressedThisFrame;
            hud=Tap(Key.H)||pad&&!p.leftStickButton.isPressed&&p.dpad.down.wasPressedThisFrame;
            rank=Hold(Key.Tab)||pad&&p.leftStickButton.isPressed;
            playToggle=spacePressed||pause;
            saveShot=Tap(Key.Space)||Tap(Key.F12)||pad&&p.buttonWest.wasPressedThisFrame;
            seekL=Hold(Key.LeftArrow)||pad&&p.leftTrigger.isPressed;
            seekR=Hold(Key.RightArrow)||pad&&p.rightTrigger.isPressed;
            int dx=pad&&!discChord?(p.dpad.right.isPressed?1:0)-(p.dpad.left.isPressed?1:0):0;
            int dy=pad&&!discChord?(p.dpad.down.isPressed?1:0)-(p.dpad.up.isPressed?1:0):0;
            int x=digital!=0?digital:dx,y=keyGas?-1:sKey||downKey?1:dy;
            stickNav=x==0&&y==0&&pad;
            if(stickNav){
                // Hysteresis keeps a deflected stick on one axis at diagonals.
                float mx=Mathf.Abs(pan.x),my=Mathf.Abs(pan.y);
                if(mx+(oldX!=0?.136f:0)>my+(oldY!=0?.136f:0)){
                    if(mx>(oldX==0?.53f:.32f))x=pan.x>0?1:-1;
                }else if(my>(oldY==0?.53f:.32f))y=pan.y>0?-1:1;
            }
            if(x!=0&&y!=0){if(oldX==x)y=0;else x=0;}
            if(replay&&ls)x=y=0;
            up=y<0;down=y>0;left=x<0;right=x>0;
            navX=navY=0;
            repeat-=dt;
            if((x!=0||y!=0)&&(x!=oldX||y!=oldY||repeat<=0)){
                navX=x;navY=y;
                if(stickNav&&!keyPressed&&!press&&(x!=oldX||y!=oldY))withPad=true;
                repeat=x!=oldX||y!=oldY?.345f:.086f;
            }
            oldX=x;oldY=y;
        }
        public bool CanFeel(Pilot pilot)=>padActive&&pilot.feedback&&pilot.padStrength>0&&GamepadOutput.Ready(padDevice);
        public void Sense(Vehicle v,PadTuning tune,int ticks=1)=>feel.Sample(v,tune,ticks);
        public void Feedback(Pilot pilot,float dt){
            if(!CanFeel(pilot)){StopFeedback();return;}
            output.Send(padDevice,feel.Current,pilot.padStrength*.01f,dt);
        }
        public void StopFeedback(){output.Stop();feel.Reset();}
    }
}
