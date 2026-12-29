using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Rect TyreTile(int i){
            float spacing=671f/race.TyreOptions.Length;
            return i==0?new Rect(561,260,112,53):new Rect(686+spacing*(i-1),260,spacing-5,53);
        }
        static Rect SupplyTile(bool lane,int choice){
            float y=lane?331:269;
            return new Rect((lane?1014:974)+choice*174,y,166,53);
        }
        static Rect CutTile=>new Rect(1028,269,286,53);
        bool PitPoint(Rect r)=>!controls.withPad&&r.Contains(controls.pointer);
        bool PitClick(Rect r)=>controls.press&&PitPoint(r);
        void SupplyChoice(bool enable,bool full){
            if(!Player.CanChooseSupply)return;
            race.Supply(enable,full);
            sound.Cue(ClubCue.Pit);
        }
        void ChooseStop(){
            var e=Player;
            if(e.CanChooseTyres){
                if(controls.tyre||controls.next)NextTyre(1);
                else if(controls.tyreBack||controls.prev)NextTyre(-1);
                else if(controls.press){
                    for(int i=0;i<=race.TyreOptions.Length;i++){
                        if(!PitClick(TyreTile(i)))continue;
                        if(i==0){e.keepSet=true;e.manualTyres=true;}
                        else race.SelectTyre((Tyre)race.TyreOptions[i-1]);
                        sound.Cue(ClubCue.Radio);break;
                    }
                }
            }
            if(controls.box||controls.accept){PitRequest();return;}
            if(e.CanChooseSupply){
                if(PitClick(SupplyTile(e.CanChooseTyres,0)))SupplyChoice(true,true);
                if(PitClick(SupplyTile(e.CanChooseTyres,1)))SupplyChoice(false,false);
            }else if(e.Fuelling&&PitClick(CutTile))PitRequest();
        }
        void PitChip(Rect rect,string label,bool chosen,bool enabled,string shortcut=null){
            bool hot=enabled&&PitPoint(rect);
            float x=rect.x,y=rect.y,w=rect.width,h=rect.height;
            Panel(x,y,w,h,h*.5f,chosen?porcelain:Snow(hot?.23f:.083f));
            Rim(x,y,w,h,h*.5f,hot?ice:Snow(chosen?.34f:.12f),hot?2.4f:1.3f);
            ButtonCaption(x,y,w,h,label,20,chosen?carbon:frost,Face.Medium,chosen,false,shortcut);
        }
        void TyreChips(Entrant e){
            PitChip(TyreTile(0),"不换胎",e.keepSet,true);
            for(int i=0;i<race.TyreOptions.Length;i++){
                int index=race.TyreOptions[i];
                var compound=Compound.All[index];
                bool chosen=!e.keepSet&&index==(int)e.order;
                var r=TyreTile(i+1);
                bool hot=PitPoint(r);
                float x=r.x,y=r.y;
                int hardness=Array.IndexOf(Compound.Order,index)%3;
                Color ink=compound.rain?compound.intermediate?mint:ice:hardness==1?honey:hardness==2?ruby:pearl;
                Panel(x,y,r.width,53,15,chosen?porcelain:Snow(hot?.28f:.074f));
                Rim(x,y,r.width,53,15,hot?ice:Snow(.132f),hot?2.2f:1);
                Color band=chosen&&hardness==0&&!compound.rain?slate:ink;
                var fg=chosen?carbon:frost;
                if(r.width>135){
                    Rim(x+13,y+16,21,21,10.5f,band,3.6f);
                    Timing(compound.code,x+37,y,40,52,17.7f,fg,Align.C);
                    Type(compound.name,x+76,y,r.width-85,52,Mathf.Min(20,(r.width-85)/4),fg,Face.Medium,Align.C);
                }else{
                    Panel(x+r.width*.5f-12,y+7,24,4,2,band);
                    Timing(compound.code,x,y+8,r.width,41,19.5f,fg,Align.C);
                }
            }
        }
        void ServiceHUD(Entrant e){
            if(!e.Guided){
                int range=Mathf.RoundToInt(race.road.Wrap(race.road.entry-e.car.s));
                Banner("进站辅助    "+range+" m     /     "+StopLabel(e),ice,240);
                return;
            }
            var road=race.road;
            float station=e.car.s-e.station;
            int ToLine(float at)=>Mathf.Max(0,Mathf.CeilToInt(road.PitArc(at)-road.PitArc(station)));
            if(e.service==Service.Exit){
                string message=station<road.limitOut?
                    "限速 "+race.PitLabel+"    ·    距解除限速 "+ToLine(road.limitOut)+" m":
                    "已解除限速    ·    自动汇入赛道";
                Banner(message,ice,221);return;
            }
            bool entry=e.CanChooseTyres;
            bool electric=e.car.spec.model.Electric;
            string unit=electric?" %":" L";
            bool fill=e.Fuelling,cut=e.supplyStopped;
            string key=controls.withPad?"A":"P";
            string action=entry?"选择轮胎":cut?"结束补给":fill?electric?"正在补电":"正在加油":
                e.Inspecting?"碰撞检修":e.keepSet?"保留原胎":"正在换胎";
            string compound=e.keepSet?"保留原胎":Tyres[(int)e.order];
            float x=entry?539:579,w=entry?842:762,h=entry?201:151;
            float y=204;
            Panel(x,y,w,h,27,A(nightInk,.917f));
            Rim(x,y,w,h,27,Snow(.179f),1.4f);
            float left=x+25;
            Timing("PIT",left,y+7,64,44,19.5f,ice);
            Type(action,left+53,y+5,153,46,22.5f,frost,Face.Medium);
            Type(fill||cut?"+"+e.delivered.ToString("F1")+unit:compound,left+197,y+6,161,44,20.5f,pearl,Face.Medium);
            if(entry){
                string hint=controls.withPad?"方向键左右选胎":"Q / E 选胎";
                string info=station<road.limitIn?"距限速线 "+ToLine(road.limitIn)+" m":"距车位 "+ToLine(e.stall)+" m";
                string guide=hint+"    ·    "+info+"    ·    "+race.PitLabel;
                Type(guide,916,y+7,439,44,FitLabel(guide,18,432,Face.Medium),pearl,Face.Medium,Align.R);
                TyreChips(e);
                Box(562,322,795,1,Snow(.139f));
            }else{
                float leftTime=Mathf.Max(0,e.serviceTime-e.boxTime);
                Type("停车剩余",1022,y+7,158,44,18.4f,pearl,Face.Medium,Align.R);
                Timing(leftTime.ToString("F1")+" s",1187,y+7,125,44,23,frost,Align.R);
            }
            float line=entry?331:269;
            string level=e.car.Stored.ToString("F1")+" / "+e.car.Capacity+unit;
            Timing(level,left,line-2,208,55,19.4f,frost);
            if(race.demo||cut){
                Type(StopLabel(e),left+233,line,443,51,19.8f,pearl,Face.Medium,Align.R);
            }else if(fill){
                PitChip(CutTile,electric?"停止补电":"停止加油",false,true,key);
            }else{
                ButtonCaption(left+208,line-1,entry?214:140,55,"切换",18,pearl,Face.Medium,false,false,key);
                var r=SupplyTile(entry,0);
                PitChip(r,e.energyOrder>0&&e.energyOrder<e.car.Capacity&&!e.skipSupply?
                    FuelLabel(e):electric?"充满":"加满",e.PlannedEnergy>0,true);
                PitChip(SupplyTile(entry,1),electric?"不补电":"不加油",e.PlannedEnergy==0,true);
            }
            if(!entry){
                float t=fill?e.delivered/Mathf.Max(.001f,e.requested):e.boxTime/e.WheelService;
                Panel(left,334,w-50,4.5f,2.25f,Snow(.17f));
                Panel(left,334,(w-50)*Mathf.Clamp01(t),4.5f,2.25f,fill?mint:ice);
            }
        }
    }
}
