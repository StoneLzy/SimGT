using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Change physical primes in the middle of a paused slide. Input,
        // projection, target and return state are all the regular UI path.
        IEnumerator PhotoLensChecks(){
            if(!Pilot.Trial||!ReplayView)yield break;
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            int previousShortcut=pilot.photoShortcut;
            IEnumerator PressPhotoKey(params Key[] pressed){
                InputSystem.QueueStateEvent(keys,new KeyboardState(pressed));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;yield return null;
            }
            try{
                Scrub(3.59f);SetAngle(Viewpoint.Trackside);
                float saved=reelTime;
                pilot.photoShortcut=0;
                yield return PressPhotoKey(Key.F);
                Verify(page==Page.Playback,"plain F does not interrupt playback");
                pilot.photoShortcut=Actions.PhotoOff;
                yield return PressPhotoKey(Key.LeftCtrl,Key.F);
                Verify(page==Page.Playback,"disabled keyboard photo shortcut");
                pilot.photoShortcut=0;
                yield return PressPhotoKey(Key.RightCtrl,Key.F);
                Verify(page==Page.Photo,"Ctrl + F enters photo from paused replay");
                if(page!=Page.Photo)yield break;
                hidden=false;director.azimuth=169;director.elevation=6;director.zoom=1.23f;
                yield return Expose("Camera",32);
                yield return PressPhotoKey(Key.H);
                Verify(hidden,"photo panel can be hidden");
                yield return PressPhotoKey(Key.Q);yield return PressPhotoKey(Key.Q);
                var cam=rig.camera;
                float lastArm=-1,lastAngle=180;
                foreach(int focal in new[]{24,35,40,50,70,85,105,135,200}){
                    if(focal!=24)yield return PressPhotoKey(Key.E);
                    yield return WaitFrames(4);
                    var p=frame[0].pose;
                    var aim=p.center+p.Orientation*new Vector3(0,.661f,cars[0].model.BumperBias);
                    float range=Vector3.Distance(aim,cam.transform.position);
                    float mm=18f/(cam.aspect*Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad));
                    var centre=cam.WorldToViewportPoint(aim);
                    Verify(director.FocalMM==focal&&Mathf.Abs(mm-focal)<.01f&&range>lastArm&&
                        cam.fieldOfView<lastAngle&&centre.z>0&&Mathf.Abs(centre.x-.5f)<.003f&&
                        Mathf.Abs(centre.y-.5f)<.003f&&reelTime==saved,
                        $"photo {focal} mm, distance {range:F3} m, centre {centre}, FOV {cam.fieldOfView:F2}");
                    if(focal==24||focal==40||focal==85||focal==135||focal==200)
                        yield return Expose("Lens"+focal,7);
                    lastArm=range;lastAngle=cam.fieldOfView;
                }
                yield return PressPhotoKey(Key.E);Verify(director.FocalMM==200,"no wrap at longest lens");
                yield return PressPhotoKey(Key.C);
                Verify(director.FocalMM==40&&director.zoom==1&&director.offset==Vector2.zero,
                    "keyboard resets distance, pan and focal length");
                yield return PressPhotoKey(Key.Q);yield return PressPhotoKey(Key.Q);
                director.zoom=.46f;director.elevation=1.5f;
                bool clear=true;
                for(int j=0;j<48;j++){
                    director.azimuth=j*7.5f;
                    yield return null;
                    clear&=!cars[0].MotionBounds.Contains(cars[0].hull.InverseTransformPoint(cam.transform.position));
                }
                Verify(clear,"wide 24 mm lens stays outside the body during a complete orbit");
                yield return PressPhotoKey(Key.Escape);
                Verify(page==Page.Playback&&Lens==Viewpoint.Trackside&&!play&&reelTime==saved,
                    "photo returns to the same take and time");
                foreach(var key in new[]{Key.J,Key.K,Key.F8,Key.F}){
                    pilot.photoShortcut=System.Array.IndexOf(Actions.PhotoLabels,key.ToString());
                    yield return PressPhotoKey(key);
                    Verify(page==Page.Photo,"remapped photo key "+key);
                    if(page!=Page.Photo)yield break;
                    yield return PressPhotoKey(Key.Escape);
                }
            }finally{
                pilot.photoShortcut=previousShortcut;
                controls.trialKeys=null;DropTrialDevice(keys);
            }
        }
    }
}
