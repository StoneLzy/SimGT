using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator AtlasPadChecks(){
            if(!Pilot.Trial)yield break;
            injectCursor=false;FramePacer.Set(60);
            var pad=controls.trialPad=TrialDevice<Gamepad>("XboxGamepadMacOSNative");
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            const ushort a=16,b=32,x=64,up=256,down=512,left=1024,right=2048,lb=4096,rb=8192;
            IEnumerator HitPad(ushort buttons,short sx=0,short sy=0){
                InputSystem.QueueStateEvent(pad,new PadWire{buttons=buttons,x=sx,y=sy});yield return null;
                InputSystem.QueueStateEvent(pad,new PadWire());yield return null;yield return null;
            }
            IEnumerator TypeKey(Key key){
                InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;yield return null;
            }
            IEnumerator Step(int device,ushort button){
                if(device==0)yield return HitPad(button);
                else if(device==1){
                    short sx=(short)(button==right?25800:button==left?-25800:0);
                    short sy=(short)(button==up?25800:button==down?-25800:0);
                    yield return HitPad(0,sx,sy);
                }else if(device==2)yield return TypeKey(button==left?Key.LeftArrow:button==right?Key.RightArrow:button==up?Key.UpArrow:Key.DownArrow);
                else yield return TypeKey(button==left?Key.A:button==right?Key.D:button==up?Key.W:Key.S);
            }
            try{
                ChangeCar(5);
                pilot.plan=new WeekendPlan{mode=Discipline.Sprint,course=2,sky=Sky.Day,period=DayPart.Morning,grid=3,laps=1};
                WorldOverview(true);yield return WaitFrames(31);
                int mask=0,groups=0;
                for(int k=0;k<Sites.Length;k++){
                    int site=(GroupOf(2)+k)%Sites.Length;
                    if(k!=0)yield return HitPad(rb);
                    Verify(page==Page.World&&selected==1+site&&atlasArea==site,"world focus "+site);
                    if(page!=Page.World)yield break;
                    var g=Sites[site];
                    if(g.Nearby){
                        // Traverse the dock without entering a different world marker.
                        yield return HitPad(down);
                        for(int r=1;r<g.venues.Length;r++){
                            yield return HitPad(right);
                            Verify(page==Page.World&&atlasArea==site&&onChart==g.venues[r],"world card "+g.venues[r]);
                        }
                        for(int r=g.venues.Length-1;r>0;r--)yield return HitPad(left);
                        yield return HitPad(up);
                        Verify(selected==1+site&&atlasArea==site,"return to matching world marker "+site);
                    }
                    yield return HitPad(a);yield return WaitFrames(6);
                    if(g.Nearby){
                        Verify(page==Page.Region,"open regional map "+site);
                        if(page!=Page.Region)yield break;
                        groups++;
                        int[] fromTop=site==GroupOf(2)?new[]{0,10,3,2}:new[]{5,8};
                        for(int device=0;device<4;device++){
                            bool pass=onChart==g.venues[0];
                            for(int j=1;j<g.venues.Length;j++){
                                yield return Step(device,right);
                                pass&=onChart==g.venues[j]&&selected==1+MapItems+j;
                            }
                            yield return Step(device,right);pass&=onChart==g.venues[^1];
                            for(int j=g.venues.Length-2;j>=0;j--){
                                yield return Step(device,left);pass&=onChart==g.venues[j];
                            }
                            if(device==0)yield return Expose("Cards-"+site,19);
                            bool japan=site==GroupOf(2);
                            for(int j=1;j<fromTop.Length;j++){
                                yield return Step(device,japan?up:down);
                                pass&=onChart==fromTop[japan?fromTop.Length-1-j:j];
                            }
                            for(int j=fromTop.Length-2;j>=0;j--){
                                yield return Step(device,japan?down:up);
                                pass&=onChart==fromTop[japan?fromTop.Length-1-j:j];
                            }
                            Verify(pass&&controls.withPad==(device<2),"every card and pin, site "+site+" input "+device);
                        }
                    }
                    for(int j=0;j<g.venues.Length;j++){
                        if(g.Nearby){
                            if(j>0)yield return HitPad(right);
                            yield return HitPad(a);
                        }
                        int c=g.venues[j];
                        Verify(page==Page.Races&&pilot.plan.course==c&&pilot.plan.TimeOfDay==DayPart.Morning,"open course "+c);
                        if(page!=Page.Races)yield break;
                        mask|=1<<pilot.plan.course;
                        yield return HitPad(b);yield return WaitFrames(3);
                        Verify(page==(g.Nearby?Page.Region:Page.World)&&onChart==c,"return to same course "+c);
                    }
                    if(g.Nearby)yield return HitPad(b);
                }
                Verify(groups==2&&mask==(1<<Tracks.Count)-1,"all locations, no skipped tracks");
                WorldOverview(true);yield return WaitFrames(6);
                // Across the world, the entire printed map is reachable
                // without shoulders or re-entering from the Home page.
                int reachable=1;
                for(int i=0;i<Sites.Length;i++)for(int j=0;j<Sites.Length;j++)if((reachable&(1<<j))!=0)
                    foreach(var direction in new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down})
                        if(direction.y!=1||!Sites[j].Nearby)reachable|=1<<PinNeighbour(j,direction.x,direction.y);
                Verify(reachable==(1<<Sites.Length)-1,"all world markers reachable by axes");
                EnterCourse(3);yield return WaitFrames(18);
                yield return HitPad(rb);
                Verify(pilot.plan.mode==Discipline.TimeTrial&&pilot.plan.course==3,"RB time trial, same course");
                yield return Expose("Modes-Pad",20);
                yield return TypeKey(Key.E);
                Verify(pilot.plan.mode==Discipline.Endurance&&pilot.plan.course==3&&!controls.withPad,"E endurance, keyboard labels");
                yield return TypeKey(Key.E);
                Verify(pilot.plan.mode==Discipline.Free&&pilot.plan.course==3,"E free drive");
                yield return Expose("Modes-Keys",20);
                yield return HitPad(rb);
                Verify(page==Page.Cup&&cupFrom==Page.Races,"RB championship entry");
                yield return HitPad(b);
                Verify(page==Page.Races&&pilot.plan.mode==Discipline.Free&&pilot.plan.course==3&&selected==4,"championship returns to free tab");
                yield return TypeKey(Key.Q);yield return HitPad(lb);yield return HitPad(lb);
                Verify(page==Page.Races&&pilot.plan.mode==Discipline.Sprint&&selected==1,"Q and LB return to sprint");
                yield return HitPad(lb);yield return TypeKey(Key.Escape);
                Verify(page==Page.Races&&pilot.plan.mode==Discipline.Sprint&&selected==1,"wrap from sprint into cup and back");
                yield return WaitFrames(14);
                selected=old.Count-1;yield return TypeKey(Key.Space);
                Verify(page==Page.Grid,"Space chooses launch setup");
                if(page!=Page.Grid)yield break;
                yield return Expose("Grid-Keys",21);
                int original=gridTyre;long credits=pilot.credits;
                int missing=Array.FindIndex(Compound.Order,n=>!pilot.HasTyre(GridRow,n));
                if(missing>=0){
                    selected=1+missing;yield return HitPad(a);
                    Verify(page==Page.Confirm&&gridTyre==original,"A requests tyre purchase");
                    yield return HitPad(x);
                    Verify(page==Page.Confirm&&pilot.credits==credits,"X cannot bypass purchase");
                    yield return HitPad(b);yield return WaitFrames(5);
                    Verify(page==Page.Grid&&pilot.credits==credits,"cancel returns unchanged");
                }
                gridEnergy=24;
                yield return Expose("Grid-Pad",16);
                yield return HitPad(x);yield return WaitPage(Page.Run,1450);
                if(page!=Page.Run)yield break;
                Verify(plan.course==3&&entryEnergy==24&&submitted.tyre==original&&pilot.credits==credits,"X launches configured tyre and fuel");
                Change(Page.Pause);yield return ReturnToClub();
                pilot.plan.course=3;pilot.plan.mode=Discipline.TimeTrial;
                pilot.plan.sky=Sky.Storm;pilot.automaticWet=true;
                int auto=pilot.StartingTyre(pilot.Parked,pilot.plan.sky,Tune.tyre);
                Change(Page.Races);yield return WaitFrames(15);
                yield return TypeKey(Key.Enter);yield return WaitPage(Page.Run,1450);
                if(page!=Page.Run)yield break;
                Verify(plan.mode==Discipline.TimeTrial&&submitted.tyre==auto&&entryEnergy==Model.All[submitted.car].EnergyCapacity,"Enter from setup uses the grid defaults");
                Change(Page.Pause);yield return ReturnToClub();
            }finally{
                DropTrialDevice(keys);controls.trialKeys=null;
                DropTrialDevice(pad);controls.trialPad=null;
            }
        }
    }
}
