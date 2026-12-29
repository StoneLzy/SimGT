using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        bool PadHint(float x,float y,string key,string task){
            bool faceButton=key=="A"||key=="B"||key=="X"||key=="Y";
            bool pair=key=="LT RT"||key=="LB RB";
            if(!faceButton&&!pair)return false;
            if(faceButton){
                Color c=key=="A"?new Color(.41f,.92f,.61f):key=="B"?new Color(1,.431f,.393f):
                        key=="X"?new Color(.333f,.744f,1):new Color(1,.814f,.267f);
                Dot(x+16,y+17,16.7f,Shade(.83f));Dot(x+16,y+15.7f,15.6f,c);
                Dot(x+16,y+15.7f,13.6f,nightInk);
                Type(key,x,y-.6f,32,32,18,c,Face.Inter,Align.C);
            }else{
                bool shoulder=key=="LB RB";
                for(int i=0;i<2;i++){
                    float l=x+39*i;
                    Panel(l,y+2,36,27,8,Snow(.174f));Rim(l,y+2,36,27,8,Snow(.36f));
                    Type(i==0?shoulder?"LB":"LT":shoulder?"RB":"RT",l,y+1,36,27,14,frost,Face.Inter,Align.C);
                }
            }
            Type(task,x+(pair?87:44),y,192,32,18,pearl);
            return true;
        }
        void PadSetup(){
            var tune=pilot.pad;
            const float x=89,w=850,h=62;
            float y=264;
            StudioPane(70,246,889,679,33,-1,.714f);
            StudioPane(993,246,857,679,33,-1,.634f);
            Range(x,y,w,h,"转向中心死区",ref tune.steeringDead,0,30," %");y+=h;
            Range(x,y,w,h,"扳机起始死区",ref tune.pedalDead,0,15," %");y+=h;
            Toggle(x,y,w,h,"振动反馈",ref pilot.feedback);y+=h;
            void Channel(string name,ref int level){
                Range(x,y,w,h,name,ref level,0,100," %",5,null,pilot.feedback);y+=h;
            }
            string strength=pilot.padStrength switch{
                PadTuning.Light=>"轻柔    30 %",PadTuning.Standard=>"标准    60 %",
                PadTuning.Strong=>"强劲    85 %",_=>"自定义"
            };
            int step=Cycle(x,y,w,h,"振动档位",strength,pilot.feedback);y+=h;
            if(step!=0)pilot.padStrength=PadTuning.StepStrength(pilot.padStrength,step);
            Range(x,y,w,h,"总强度微调",ref pilot.padStrength,0,100," %",5,null,pilot.feedback,true);y+=h;
            Channel("路肩和路面",ref tune.surface);
            Channel("轮胎抓地力",ref tune.grip);
            Channel("换挡和冲击",ref tune.shock);
            Channel("扳机反馈",ref tune.triggers);
            if(Button(106,y+13,805,63,"恢复手柄默认设置",false,true,20)){
                pilot.pad=new PadTuning();pilot.feedback=true;pilot.padStrength=PadTuning.Standard;
                Notice("已恢复手柄默认设置");
            }
            bool live=controls.padDevice!=null;
            string label=!live?"等待连接手柄":controls.isXbox?"Xbox 无线或有线手柄":"兼容手柄";
            var active=live?mint:mistGrey;
            Dot(1057,309,7,active);
            DisplayCN(label,1082,277,527,64,29,frost);
            string channel=!live?"OFFLINE":controls.channels==4?"4 CHANNEL":controls.channels==2?"STEREO":
                controls.channels==1?"MONO":"GAMEPAD";
            Letter(channel,1586,281,210,55,17,active,Align.R);
            Box(1045,360,752,1,Snow(.124f));
            void Meter(float y0,string name,float val,float raw,Color tint,bool bi=false){
                float valPct=val*100;
                Type(name,1048,y0,411,36,20,sand,Face.Medium);
                Digits(Mathf.RoundToInt(valPct).ToString()+" %",1605,y0-2,190,39,24,live?tint:slate,Align.R);
                const float x0=1049,w0=744;
                float left=bi?x0+w0*.5f:x0,extent=bi?w0*.5f:w0,at=val*extent;
                float cy=y0+54;
                Panel(x0,cy-4,w0,8,4,Snow(.135f));
                if(Mathf.Abs(at)>.4f)Panel(left+Mathf.Min(0,at),cy-4,Mathf.Abs(at),8,4,tint);
                if(bi)Box(left-1,cy-10,2,20,Snow(.74f));
                if(live){
                    Box(left+raw*extent-1,cy-9,2,18,Snow(.63f));
                    Dot(left+at,cy,6.75f,tint);
                }
            }
            Meter(382,"左摇杆    转向",PadTuning.Axis(controls.rawX,tune.steeringDead),controls.rawX,ice,true);
            Meter(472,"LT    制动",controls.stop,controls.rawStop,ruby);
            Meter(562,"RT    油门",controls.gas,controls.rawGas,mint);
            Box(1045,660,752,1,Snow(.133f));
            Word(live?"细线表示硬件行程，圆点表示输入。":"连接后按任意手柄键，在这里检查实际行程。",1049,692,20,sand);
            Word("档位只调总强度，方向键可微调，分项设置会保留。",1049,739,20,sand);
            Word("LT 提示防抱死制动，RT 提示驱动轮打滑。",1049,786,20,sand);
            Word(controls.channels==4?"已识别左右握把和两个独立扳机。":
                "独立扳机需要设备支持，兼容模式会将反馈合入握把。",1049,833,20,active,748);
        }
    }
}
