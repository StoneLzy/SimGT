using UnityEngine;
using UnityEngine.InputSystem;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        bool plateOpen,plateNose,plateNew;
        float plateAngle,plateZoom;
        Keyboard plateKeys;
        Registration plateDraft;
        int typedAt;
        const string PlateCharacters="1234567890ABCDEFGHIJKLMNOPQRSTUVWXYZ-";

        void BindPlate(Keyboard keyboard){
            if(plateKeys==keyboard)return;
            if(plateKeys!=null)plateKeys.onTextInput-=TypePlate;
            plateKeys=keyboard;
            if(plateKeys!=null)plateKeys.onTextInput+=TypePlate;
        }
        void TypePlate(char c){
            if(!plateOpen||char.IsControl(c)||NameCommand(plateKeys))return;
            SetPlateText(c.ToString());
        }
        void SetPlateText(string append){
            if(plateDraft.style==Registration.Factory)return;
            string s=plateDraft.Normalize((plateNew?"":plateDraft.text)+append);
            if(s.Length==0)return;
            plateDraft.text=s;plateNew=false;typedAt=Time.frameCount;
        }
        void ErasePlate(bool all){
            if(plateDraft.text.Length>0)plateDraft.text=all||plateNew?"":plateDraft.text.Substring(0,plateDraft.text.Length-1);
            plateNew=false;
        }
        void NextRegistration(int step){
            plateDraft.style=Roll(plateDraft.style,step,Registration.Options.Length);
            plateDraft.region=0;plateDraft.text=plateDraft.Normalize(plateDraft.text);
            if(!plateDraft.CanUse)plateDraft.text=plateDraft.NumberOnly?outfit.number.ToString("D4"):
                plateDraft.Mainland?(plateDraft.style==3?"AD":"A")+outfit.number.ToString("D5"):"SIM-GT";
            plateDraft.Validate();plateNew=true;
        }
        void BeginPlate(){
            plateOpen=true;plateNose=false;plateNew=true;plateAngle=9f;plateZoom=1;
            plateDraft=outfit.plate;plateDraft.Validate();typedAt=-1;
            BindPlate(NameDevice);
            fittingRoom.Visible(false);display.root.SetActive(true);
            rig.FocusCar(display);
            ResetUI();inputEntry=Time.frameCount;
        }
        void FinishPlate(bool save){
            if(save&&!plateDraft.CanUse)return;
            if(save){plateDraft.Validate();outfit.plate=plateDraft;}
            BindPlate(null);plateOpen=false;
            display.Register(outfit.plate);
            rig.FocusCar(null);fittingRoom.Visible(true);display.root.SetActive(false);
            ResetUI();inputEntry=Time.frameCount;
        }
        void PlateInput(float dt){
            var k=NameDevice;BindPlate(k);
            if(k!=null){
                if(NameCommand(k)){
                    if(k.aKey.wasPressedThisFrame)plateNew=true;
                    if(k.vKey.wasPressedThisFrame)SetPlateText(NameClipboard);
                }else if(k.backspaceKey.wasPressedThisFrame||k.deleteKey.wasPressedThisFrame){
                    ErasePlate(false);controls.back=false;
                }else if(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame){
                    controls.accept=false;FinishPlate(true);return;
                }
            }
            if(typedAt==Time.frameCount){
                controls.navX=controls.navY=0;controls.accept=false;
            }
            bool pointer=controls.pointer.x<1010&&controls.pointer.y<900;
            float dx=pointer&&controls.drag?controls.movement.x*.16f:0;
            plateAngle=Mathf.Clamp(plateAngle+dx+controls.rotate.x*dt*66,-52,52);
            plateZoom=Mathf.Clamp(plateZoom-controls.push*dt*.78f-(pointer?controls.wheel*.12f:0),.56f,1.53f);
        }
        void PlateView(){
            display.Register(plateDraft);
            var mounts=RoadCar.PlateSites(display.model.file);
            var mount=plateNose&&mounts.nose.w>0?mounts.nose:mounts.tail;
            var cam=rig.camera;
            Vector3 focus=display.hull.TransformPoint(mount.centre);
            var axis=Vector3.ProjectOnPlane(mount.normal,Vector3.up).normalized;
            var direction=Quaternion.AngleAxis(plateAngle,Vector3.up)*axis+Vector3.up*.127f;
            float distance=Mathf.Clamp(7.25f*mount.w,1.79f,3.86f)*plateZoom;
            if(mounts.tail.w<=0){
                // Numbered prototypes have no registration plane. Show the
                // race livery in the left pane while editing the driver tag.
                focus=display.hull.TransformPoint(0,display.model.height*.52f,display.model.BumperBias);
                direction=Quaternion.AngleAxis(plateAngle+21,Vector3.up)*Vector3.back+Vector3.up*.188f;
                distance=display.model.length*2.85f*plateZoom;
            }
            cam.transform.position=focus+display.hull.TransformDirection(direction.normalized)*distance;
            cam.transform.LookAt(focus);
            cam.fieldOfView=24*Mathf.Max(1,1.77f/cam.aspect);
            cam.nearClipPlane=.052f;cam.ResetProjectionMatrix();
            var projection=cam.projectionMatrix;
            projection.m02=.443f*Mathf.Min(1,1.7778f/cam.aspect);
            cam.projectionMatrix=projection;
            rig.film.focalDistance=distance;rig.film.exposure=1.015f;rig.film.aperture=.58f;
            rig.film.motion=0;rig.film.rain=0;rig.seeBehind=false;
            rig.Capture(Vector3.zero,Vector3.up);
        }
        void RegistrationPanel(){
            Chrome("车牌定制","REGISTRATION");
            if(!plateOpen||page!=Page.Profile)return;
            StudioPane(1028,95,838,872,38,0,.94f);
            Letter("DRIVER  /  REGISTRATION",1086,128,591,31,16,honey);
            DisplayCN("我的车牌",1083,166,590,53,33,frost);
            int d=Cycle(1082,233,724,63,"样式",Registration.Options[plateDraft.style]);
            if(d!=0)NextRegistration(d);
            if(plateDraft.Regions>0){
                d=Cycle(1082,306,724,60,plateDraft.Mainland?"省份简称":"地区",plateDraft.Region);
                if(d!=0)plateDraft.region=Roll(plateDraft.region,d,plateDraft.Regions);
            }else Type("个人车牌会随你切换车辆，保留原车可恢复出厂外观。",1091,303,720,63,18.5f,cloud);
            bool edit=plateDraft.style!=Registration.Factory;
            if(edit){
                if(Button(1087,386,496,70,(plateDraft.Mainland?plateDraft.Region+"  ":"")+
                    (plateDraft.text.Length==0?"请输入号码":plateDraft.text),plateNew,true,27))plateNew=true;
                if(Button(1596,386,98,70,"删除",false,true,19))ErasePlate(false);
                if(Button(1706,386,98,70,"清空",false,true,19))ErasePlate(true);
                for(int i=0;i<PlateCharacters.Length;i++){
                    char ch=PlateCharacters[i];
                    bool number=ch>='0'&&ch<='9';
                    bool enabled=plateDraft.NumberOnly?number:!plateDraft.Mainland||ch!='-'&&(!number||!plateNew&&plateDraft.text.Length>0);
                    if(Button(1086+i%10*72,482+i/10*65,65,57,ch.ToString(),false,enabled,22))
                        SetPlateText(ch.ToString());
                }
                if(Button(1589,677,214,57,"粘贴",false,true,18))SetPlateText(NameClipboard);
                string note=plateDraft.Mainland?"首位为字母，后接 "+(plateDraft.Capacity-1)+" 位字母或数字":
                    plateDraft.NumberOnly?"输入 1 至 4 位数字":"使用英文字母、数字和短横线";
                Word(note,1090,770,18,plateDraft.CanUse?cloud:honey);
                Timing(plateDraft.text.Length+" / "+plateDraft.Capacity,1623,760,176,38,18,cloud,Align.R);
            }else{
                DisplayCN("使用原装牌照或安装位",1087,474,704,63,25,pearl);
                Word("保留车模的原始外观，不添加个人号码。",1090,557,19,cloud);
            }
            Box(1085,827,717,1,Snow(.14f));
            if(Button(1086,859,242,71,"取消",false,true,21,BackKey)){FinishPlate(false);return;}
            if(Button(1342,859,462,71,"应用到资料",true,plateDraft.CanUse,21,controls.withPad?null:"ENTER")){FinishPlate(true);return;}
            Image(fadeUp,-edgeX,764,1035+edgeX,310+edgeY,Shade(.72f));
            StudioPane(110,865,821,97,34,0,.85f);
            Type(display.model.make+"   /   "+display.model.code,146,876,421,75,24,frost,Face.Medium);
            var sites=RoadCar.PlateSites(display.model.file);
            if(sites.tail.w<=0){
                Word("保留赛车编号",722,911,19,honey);
                Type("此车保留原车编号。个人车牌会应用到有牌照安装位的车辆。",121,788,864,57,20,frost);
            }else if(Tab(595,879,151,68,"后牌",!plateNose,20))plateNose=false;
            if(sites.nose.w>0){
                if(Tab(759,879,151,68,"前牌",plateNose,20))plateNose=true;
            }
            KeyHint(235,1012,controls.withPad?"RS":"拖动","旋转",72);
            KeyHint(473,1012,controls.withPad?"LT RT":"滚轮","缩放",105);
            Word("应用后请保存车手资料",692,1010,18,cloud);
            if(controls.withPad)Foot();
        }
    }
}
