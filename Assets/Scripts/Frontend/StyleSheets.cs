using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void FileStyle(int id,Setup work){
            pilot.designs[id].Capture(work);Save();
            Notice("涂装已存入色卡 "+(id+1).ToString("D2"),1.5f);
        }
        void StyleLibrary(Setup a){
            SectionTitle("车库涂装库","SAVED STYLES",241);
            for(int j=0;j<6;j++){
                int slot=j;
                var style=pilot.designs[slot];
                float y=292+j*77;
                Panel(Bed,y,SpaceWork,69,17,Snow(.066f));
                Letter((j+1).ToString("D2"),Bed+15,y,36,69,17,honey);
                if(style.Filled){
                    var origin=Model.All[style.model];
                    int first=Finishes.RGB(style.design,0),second=Finishes.RGB(style.design,1);
                    Panel(Bed+56,y+14,63,41,11,VFX.Hex(first));
                    Panel(Bed+62,y+44,51,5,2,VFX.Hex(second));
                    Rim(Bed+56,y+14,63,41,11,Snow(.439f));
                    Type(origin.code,Bed+136,y+5,212,30,19,pearl);
                    Type(PaintFinishes[style.design.finish]+"   /   "+style.design.Layers+" 层",Bed+136,y+33,222,28,16,cloud);
                }else Type("空白色卡",Bed+56,y,266,69,18,slate);
                if(Button(422,y+12,111,45,style.Filled?"更新":"存入",false,true,18)){
                    if(style.Filled){
                        var record=a.Copy();
                        RequestConfirmation("更新车库涂装","色卡 "+(slot+1).ToString("D2")+" 上的涂装将被替换。","确认更新",
                            ()=>{FileStyle(slot,record);Change(Page.Parts);});
                        return;
                    }
                    FileStyle(slot,a);
                }
                if(Button(548,y+12,111,45,"应用",false,style.Filled,18)){
                    a.ApplyDesign(style.design);SelectMark(a,a.Layers-1);Notice("已试用色卡 "+(slot+1).ToString("D2"));return;
                }
            }
            Word("色卡独立保存。跨车型应用时，请检查图案位置和车身比例。",Bed,765,17.3f,mistGrey);
            if(Button(Bed,819,290,51,libraryFrom==Desk.None?"返回涂装":"返回贴花",false,true,18,BackKey))BackDesk();
            if(Button(376,819,296,51,"编辑贴花",true,true,18))OpenMarks(a);
        }
        void MarkBar(){
            if(Button(1631,135,212,49,flatSheet?"自由预览":"正面编辑",false,true,19)){
                flatSheet=!flatSheet;if(!flatSheet)FramePart();rig.film.edges.Cut();
            }
            if(flatSheet&&desk==Desk.Layers){
                Panel(1042,716,550,43,21,Shade(.62f));
                Type(controls.withPad?"方向键选择变换参数和图层":"拖动贴花移动     /     滚轮等比缩放     /     单击切换图层",
                    1048,716,538,43,16.8f,porcelain,Face.CN,Align.C);
            }
        }
        void WorkshopDesk(ref Setup edit){
            if(desk!=Desk.None){
                switch(desk){
                    case Desk.Add:AddPanel(edit);break;
                    case Desk.Layers:MarkLayerPanel(edit);break;
                    case Desk.Mix:MixPanel(inkDraft);break;
                    case Desk.Library:StyleLibrary(edit);break;
                    case Desk.Code:TextPanel(inkDraft);break;
                    case Desk.Letters:TextPanel(edit);break;
                }
                return;
            }
            switch(partTab){
                case 0:PowerPanel(edit);break;
                case 1:Footprint(edit);break;
                case 2:Suspension(edit);break;
                case 3:GearPanel(edit);break;
                case 4:AeroPanel(edit);break;
                case 5:WheelsPanel(edit);break;
                case 6:PaintPanel(edit);break;
                case 7:StripesPanel(edit);break;
                case 8:EngineeringPanel(edit);break;
                case 9:BodyPanel(edit);return;
                case 10:RecipePanel(ref edit);return;
            }
            if(partTab==5){
                if(Button(Bed,819,290,51,"轮圈调色",false,true,19))OpenSwatches(2);
                if(Button(376,819,296,51,"卡钳调色",false,true,19))OpenSwatches(3);
            }else if(partTab==6||partTab==7){
                if(Button(Bed,819,185,51,"涂装库",false,true,19))DeskChange(Desk.Library);
                if(Button(265,819,193,51,partTab==6?"编辑贴花":"辅助色",false,true,19)){
                    if(partTab==6)OpenMarks(edit);else OpenSwatches(1);
                }
                if(Button(467,819,205,51,partTab==6?"分区调色":"编辑贴花",true,true,19)){
                    if(partTab==6)OpenSwatches(0);else OpenMarks(edit);
                }
            }else{
                Word("底盘预设",Bed+1,833,19,mistGrey);
                for(int j=0;j<4;j++){
                    if(Button(191+122*j,819,116,51,Presets[j],false,true,19)){
                        edit.Preset(j);edit.strut=0;suggestion=null;Notice("已试装"+Presets[j]+"底盘",1.46f);
                    }
                }
            }
        }
    }
}
