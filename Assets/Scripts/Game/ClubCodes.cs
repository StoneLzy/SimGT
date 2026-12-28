using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        const string CashCode="C32C32",CollectionCode="SSHHZZ";
        const long CreditGift=10000000;
        readonly char[] codeKeys=new char[CashCode.Length];
        bool clubListening,collectionPending;
        string giftNotice;
        int cashPending,codeLength,codeStation;

        void OnEnable()=>ListenForClubCodes(page==Page.Home);
        void OnDisable()=>ListenForClubCodes(false);
        void ListenForClubCodes(bool enable){
            if(clubListening==enable)return;
            if(!enable&&toast==giftNotice)elapsedToast=0;
            giftNotice=null;
            ClearClubCodes();
            clubListening=enable;
            if(enable)InputSystem.onEvent+=ReadClubKeys;
            else InputSystem.onEvent-=ReadClubKeys;
        }
        void ClearClubCodes(){
            codeLength=cashPending=0;collectionPending=false;
        }
        bool CanEnterCode=>pilot!=null&&page==Page.Home&&!opening&&!travelling&&!leaving&&
            (inspecting?suite=="codes":Application.isFocused);

        // One press per physical key edge, in event order even at low FPS.
        // This also works with Caps Lock, Shift and an active Chinese IME.
        void ReadClubKeys(InputEventPtr input,InputDevice device){
            if(!(device is Keyboard keys)||!CanEnterCode||inspecting&&keys!=controls.trialKeys)return;
            if(input.type!=StateEvent.Type&&input.type!=DeltaStateEvent.Type)return;
            if(keys.ctrlKey.isPressed||keys.altKey.isPressed||keys.leftMetaKey.isPressed||keys.rightMetaKey.isPressed){
                codeLength=0;return;
            }
            foreach(var control in input.EnumerateChangedControls(keys,.5f)){
                if(!(control is KeyControl key))continue;
                if(key.keyCode is Key.LeftShift or Key.RightShift or Key.CapsLock)continue;
                char next=key.keyCode switch{
                    Key.C=>'C', Key.S=>'S', Key.H=>'H', Key.Z=>'Z',
                    Key.Digit3 or Key.Numpad3=>'3', Key.Digit2 or Key.Numpad2=>'2', _=>'\0'
                };
                if(next=='\0'){codeLength=0;continue;}
                if(next=='S'&&(codeLength==0||codeKeys[codeLength-1]!='S'))codeStation=place;
                if(codeLength==codeKeys.Length){
                    Array.Copy(codeKeys,1,codeKeys,0,codeLength-1);codeLength--;
                }
                codeKeys[codeLength++]=next;
                if(codeLength<codeKeys.Length)continue;
                if(Matches(CashCode)){cashPending++;codeLength=0;}
                else if(Matches(CollectionCode)){collectionPending=true;codeLength=0;}
            }
        }
        bool Matches(string code){
            for(int i=0;i<code.Length;i++)if(codeKeys[i]!=code[i])return false;
            return true;
        }
        void ClubGift(string message){
            sound.Cue(ClubCue.Purchase);giftNotice=message;Notice(message,3.1f);Save();
        }
        void ApplyClubCodes(){
            if(!CanEnterCode){ClearClubCodes();return;}
            if(cashPending>0){
                long amount=Math.Min(CreditGift*cashPending,long.MaxValue-pilot.credits);
                cashPending=0;
                if(amount>0){pilot.credits+=amount;ClubGift($"已获得 {amount:N0} Cr.");}
                else Notice("余额已达上限");
            }
            if(!collectionPending)return;
            collectionPending=false;
            // S also navigates the map. Return to the starting destination
            // without interfering with an ordinary navigation key press.
            selected=place=codeStation;
            controls.navY=0;
            int added=pilot.UnlockMissingModels();
            if(added>0){ClubGift($"已解锁 {added} 款新车，全部 {Model.All.Length} 款已入库");return;}
            int model=pilot.car;
            var current=Model.All[model];
            elapsedToast=0;
            RequestConfirmation("已集齐全部车型",$"再送你一辆原厂 {current.make} {current.name}，要领取吗？","领取新车",()=>{
                pilot.ReceiveExtraCar(model);
                Change(Page.Home);
                ClubGift("新车已入库，当前座驾和改装已保留");
            });
        }
    }
}
