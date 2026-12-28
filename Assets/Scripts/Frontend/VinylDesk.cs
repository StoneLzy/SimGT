using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] StampZone={"左侧","右侧","上方","车头","车尾"};
        static readonly string[] StampName={"长条","椭圆","三角","闪电","箭头","方格旗","圆环","星形",
            "斜纹","菱形","盾形","圆弧","十字","渐变","文字","号码牌"};
        static readonly string[] MarkTools={"变换","图层","颜色"};
        int markIndex,stampFace,markTool;
        bool flatSheet,wasFlat;
        float sheetPixels;
        Vector2 moveAnchor;
        int sheetFace=-1,sheetMask;
        CameraClearFlags sheetClear;
        Color sheetBackground;
        const float SheetX=1318,SheetY=470;
        void SelectMark(Setup a,int i){
            if(a.Layers==0){markIndex=0;return;}
            markIndex=SMath.Limit(i,0,a.Layers-1);
            stampFace=a.marks[markIndex].side;
        }
        void OpenMarks(Setup a){
            DeskChange(a.Layers==0?Desk.Add:Desk.Layers);
            markTool=0;flatSheet=true;stampFace=0;
            SelectMark(a,a.Layers-1);
        }
        void LeaveProjection(){
            if(!wasFlat)return;
            wasFlat=false;sheetFace=-1;
            rig.camera.orthographic=false;rig.camera.ResetProjectionMatrix();
            rig.camera.cullingMask=sheetMask;rig.camera.clearFlags=sheetClear;rig.camera.backgroundColor=sheetBackground;
            rig.film.edges.Cut();
        }
        void ProjectMarks(){
            var cam=rig.camera;
            // Only the vehicle is projected. Fixtures, ceiling and the studio
            // floor remain in the reflection probes but cannot occlude it.
            if(!wasFlat){
                sheetMask=cam.cullingMask;sheetClear=cam.clearFlags;sheetBackground=cam.backgroundColor;
            }
            cam.cullingMask=VFX.CarMask;cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=VFX.Hex(0x405166);
            var plane=new PlanarView(Current,stampFace);
            float fit=Mathf.Min(994f/plane.size.x,491f/plane.size.y);
            var orient=display.hull.rotation;
            var aim=display.hull.TransformPoint(plane.centre);
            var facing=orient*plane.normal;
            var up=orient*plane.up;
            cam.transform.SetPositionAndRotation(aim+facing*5.9f,Quaternion.LookRotation(-facing,up));
            sheetPixels=fit;
            float scale=Actions.Scale*fit,half=Screen.height/(2*scale);
            float cx=(Actions.Origin.x+SheetX*Actions.Scale)/scale,cy=(Actions.Origin.y+SheetY*Actions.Scale)/scale;
            cam.orthographic=true;cam.orthographicSize=half;
            cam.projectionMatrix=Matrix4x4.Ortho(-cx,Screen.width/scale-cx,cy-Screen.height/scale,cy,
                cam.nearClipPlane,cam.farClipPlane);
            rig.film.aperture=0;rig.film.exposure=1.17f;
            if(sheetFace!=stampFace)rig.film.edges.Cut();
            sheetFace=stampFace;wasFlat=true;
        }
        Vector2 MarkCentre(Mark p,Vector2 span)=>new Vector2(SheetX+p.x*span.x*.001f,SheetY-p.y*span.y*.001f);
        void DrawMarkGuide(Setup a){
            if(!flatSheet||desk!=Desk.Layers||a.Layers==0||sheetPixels<=0||
                sheetFace!=stampFace||compareSetup||inputEntry==Time.frameCount)return;
            var plane=new PlanarView(Current,stampFace);
            var span=plane.size*sheetPixels;
            var mouse=controls.pointer;
            bool over=new Rect(752,198,1129,550).Contains(mouse);
            if(over&&controls.press&&!clicked&&dragging<0){
                int chosen=-1;
                for(int i=a.Layers-1;i>=0;i--){
                    var d=a.marks[i];
                    if(d.side!=stampFace||d.hidden)continue;
                    var diff=mouse-MarkCentre(d,span);
                    float rot=d.angle*Mathf.Deg2Rad,cs=Mathf.Cos(rot),sn=Mathf.Sin(rot);
                    if(Mathf.Abs(diff.x*cs-diff.y*sn)<d.w*span.x*.0005f+5&&
                       Mathf.Abs(diff.x*sn+diff.y*cs)<d.h*span.y*.0005f+5){chosen=i;break;}
                }
                if(chosen>=0)SelectMark(a,chosen);
                moveAnchor=chosen>=0?mouse-MarkCentre(a.marks[markIndex],span):Vector2.zero;
                clicked=true;dragging=5603;keyboard=false;
            }
            ref Mark layer=ref a.marks[markIndex];
            if(dragging==5603){
                layer.x=Mathf.Clamp(Mathf.RoundToInt(1000*(mouse.x-moveAnchor.x-SheetX)/span.x),-550,550);
                layer.y=Mathf.Clamp(Mathf.RoundToInt(1000*(SheetY+moveAnchor.y-mouse.y)/span.y),-550,550);
            }else if(over&&Mathf.Abs(controls.wheel)>.02f){
                float gain=Mathf.Pow(1.084f,Mathf.Clamp(controls.wheel,-5,5));
                layer.w=Mathf.Clamp(Mathf.RoundToInt(layer.w*gain),5,1800);
                layer.h=Mathf.Clamp(Mathf.RoundToInt(layer.h*gain),5,1800);
            }
            Vector2 centre=MarkCentre(layer,span);
            float rad=layer.angle*Mathf.Deg2Rad;
            Vector2 u=new Vector2(Mathf.Cos(rad),-Mathf.Sin(rad))*(layer.w*span.x*.0005f);
            Vector2 v=new Vector2(Mathf.Sin(rad),Mathf.Cos(rad))*(layer.h*span.y*.0005f);
            if(layer.hidden)return;
            if(dragging==5603){
                Box(SheetX-214,SheetY,428,1,Snow(.36f));Box(SheetX,SheetY-192,1,384,Snow(.36f));
            }
            // Only draw the corner ticks within the working area. The
            // actual stencil may deliberately extend outside the vehicle.
            for(int j=0;j<4;j++){
                Vector2 p=(j<2?1:-1)*u,q=((j&1)==0?1:-1)*v;
                var corner=centre+p+q;
                if(!new Rect(765,207,1104,520).Contains(corner))continue;
                void Tick(Vector2 end){
                    Line(corner.x,corner.y,end.x,end.y,3.5f,Shade(.73f));
                    Line(corner.x,corner.y,end.x,end.y,1.7f,frost);
                }
                Tick(corner-Vector2.ClampMagnitude(p,13));Tick(corner-Vector2.ClampMagnitude(q,13));
            }
        }
        void StampSelector(Setup a){
            int target=Choices(Bed-3,245,SpaceWork+6,46,StampZone,stampFace,out _);
            if(target>=0&&target!=stampFace){
                if(desk==Desk.Layers&&a.Layers>0){
                    ref Mark d=ref a.marks[markIndex];
                    var old=new PlanarView(Current,d.side);var next=new PlanarView(Current,target);
                    d.w=SMath.Limit(Mathf.RoundToInt(d.w*old.size.x/next.size.x),5,1800);
                    d.h=SMath.Limit(Mathf.RoundToInt(d.h*old.size.y/next.size.y),5,1800);
                    d.side=target;d.pair=d.pair&&target<2;
                }
                stampFace=target;flatSheet=true;
            }
        }
        void AddPanel(Setup a){
            StampSelector(a);
            SectionTitle("添加贴花",a.Layers.ToString("D2")+"  /  "+Setup.MaxMarks+"    LAYERS",318);
            for(int i=0;i<StampName.Length;i++){
                int j=i;
                float x=Bed+(i%4)*152,y=388+(i/4)*80;
                if(Button(x,y,145,67,StampName[i],i==14||i==15,a.Layers<Setup.MaxMarks,19)){
                    int shade=Finishes.RGB(a,1);
                    if(shade==Finishes.RGB(a,0))shade=0x25272a;
                    Mark added=Mark.New(stampFace,(Stencil)j,a.number,shade);
                    if(a.AddMark(added)){
                        SelectMark(a,a.Layers-1);markTool=0;flatSheet=true;DeskChange(Desk.Layers);return;
                    }
                }
            }
            Word("选定投射面后添加图形。左右侧默认同步，文字保持正向。",Bed+1,736,17.1f,mistGrey);
            if(Button(Bed,819,290,51,"返回",false,true,19))DeskChange(a.Layers>0?Desk.Layers:Desk.None);
            if(Button(376,819,296,51,"车库涂装库",false,true,19)){flatSheet=false;DeskChange(Desk.Library);}
        }
        void MarkLayerPanel(Setup a){
            if(a.Layers==0){DeskChange(Desk.Add);return;}
            markIndex=SMath.Limit(markIndex,0,a.Layers-1);
            stampFace=a.marks[markIndex].side;
            StampSelector(a);
            if(Button(Bed,311,69,50,"‹",false,true,27))SelectMark(a,Roll(markIndex,-1,a.Layers));
            if(Button(599,311,74,50,"›",false,true,27))SelectMark(a,Roll(markIndex,1,a.Layers));
            ref Mark d=ref a.marks[markIndex];
            string layer=(markIndex+1).ToString("D2")+"   /   "+a.Layers.ToString("D2")+"     "+StampName[d.shape]+
                (d.hidden?"   ·  隐藏":"")+(d.pair?"   ·  双侧":"");
            Type(layer,145,312,449,49,19,pearl,Face.CN,Align.C);
            for(int j=0;j<3;j++){
                if(Tab(Bed+201*j,377,200,45,MarkTools[j],markTool==j,19)){
                    if(j==2){OpenSwatches(6);return;}
                    markTool=j;
                }
            }
            if(markTool==0){
                const int h=47;
                Dial(ref d.x,"水平位置",436,-550,550,"",(d.x*.1f).ToString("0.0")+"%",true,h);
                Dial(ref d.y,"垂直位置",483,-550,550,"",(d.y*.1f).ToString("0.0")+"%",true,h);
                Dial(ref d.w,"宽度",530,5,1800,"",(d.w*.1f).ToString("0.0")+"%",true,h);
                Dial(ref d.h,"高度",577,5,1800,"",(d.h*.1f).ToString("0.0")+"%",true,h);
                Dial(ref d.angle,"旋转",624,-180,180,"°",null,true,h);
                Dial(ref d.alpha,"不透明度",671,0,100,"%",null,true,h);
                if(d.Lettering){
                    if(Button(Bed,736,278,48,"编辑文字",false,true,18)){typeBuffer=d.text;DeskChange(Desk.Letters);return;}
                }else if(Button(Bed,736,278,48,"居中",false,true,18)){d.x=d.y=0;}
                if(Button(361,736,311,48,d.pair?"双侧同步   开":"双侧同步   关",false,d.side<=1,18))d.pair=!d.pair;
            }else{
                if(Button(Bed,448,290,53,d.hidden?"显示图层":"隐藏图层",false,true,19))d.hidden=!d.hidden;
                if(Button(377,448,295,53,d.reverse?"还原方向":"水平翻转",false,true,19))d.reverse=!d.reverse;
                if(Button(Bed,517,290,53,"上移一层",false,markIndex<a.Layers-1,19)){
                    a.MoveMark(markIndex,markIndex+1);SelectMark(a,markIndex+1);return;
                }
                if(Button(377,517,295,53,"下移一层",false,markIndex>0,19)){
                    a.MoveMark(markIndex,markIndex-1);SelectMark(a,markIndex-1);return;
                }
                if(Button(Bed,586,290,53,"复制图层",false,a.Layers<Setup.MaxMarks,19)){
                    Mark clone=d;clone.y=Mathf.Clamp(clone.y+35,-550,550);clone.hidden=false;
                    a.AddMark(clone);SelectMark(a,a.Layers-1);return;
                }
                if(Button(377,586,295,53,"删除图层",false,true,19)){
                    a.DeleteMark(markIndex);SelectMark(a,markIndex);
                    if(a.Layers==0)DeskChange(Desk.Add);return;
                }
                if(Button(Bed,655,290,53,"置于顶层",false,markIndex<a.Layers-1,19)){
                    a.MoveMark(markIndex,a.Layers-1);SelectMark(a,a.Layers-1);return;
                }
                if(Button(377,655,295,53,"置于底层",false,markIndex>0,19)){
                    a.MoveMark(markIndex,0);SelectMark(a,0);return;
                }
                Word("编号越大的图层越靠上。选择车身上的贴花可切换图层。",Bed,746,17.3f,cloud);
            }
            DrawMarkGuide(a);
            if(Button(Bed,819,188,51,"添加图层",false,a.Layers<Setup.MaxMarks,18))DeskChange(Desk.Add);
            if(Button(269,819,192,51,"涂装库",false,true,18)){flatSheet=false;DeskChange(Desk.Library);}
            if(Button(471,819,201,51,"完成贴花",true,true,18))DeskChange(Desk.None);
        }
    }
}
