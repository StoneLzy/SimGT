using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void VisibleDialog(string title,Page from,bool draft=false){
            Verify(page==Page.Confirm&&confirmFrom==from&&HasConfirmation&&question==title&&
                (discard!=null)==draft&&old.Count==(draft?3:2),"dialog fields "+title+" from "+from);
            if(!HasConfirmation)return;
            bool Label(string s,Face f){
                var font=fonts[(int)f];
                foreach(char c in s)if(!char.IsWhiteSpace(c)&&!font.HasCharacter(c))return false;
                return true;
            }
            Verify(Label(question,Face.Medium)&&Label(details,Face.CN)&&Label(yesText,Face.Medium)&&
                Label(draft?"继续改装放弃更改":"取消",Face.Medium),"dialog glyphs "+title+" "+details);
            Verify(FitLabel(details,22,draft?834:744,Face.CN)>15.9f,"dialog readable "+title);
        }
        IEnumerator DialogClick(float x,float y,int wait=20){
            TestPoint(x,y,true);yield return null;yield return null;
            TestPoint(26,1029);yield return WaitFrames(wait);
        }
        void ClearedDialog(Page expected){
            Verify(page==expected&&!HasConfirmation&&agreement==null&&discard==null&&
                question==null&&yesText==null&&details==null,"dialog actions released on "+expected);
        }
        IEnumerator DialogChecks(){
            if(!Pilot.Trial)yield break;
            FramePacer.Set(60);
            yield return WaitFrames(18);
            TestPoint(22,1050);
            Back();yield return Expose("Exit",29);
            VisibleDialog("退出游戏",Page.Home);
            if(suite=="quitdialog"){
                Verify(fails==0,"isolated final exit through confirmation");
                yield return DialogClick(1145,628,10);
                Verify(false,"exit button must shut down QA player");
                yield break;
            }
            yield return DialogClick(682,625);
            ClearedDialog(Page.Home);
            OpenSettings();yield return WaitFrames(15);
            Back();yield return WaitFrames(21);ClearedDialog(Page.Home);
            Change(Page.Parts,1);yield return WaitFrames(25);
            var original=pilot.Tune.Copy();
            var pending=original.Copy();pending.paint=(pending.paint+1)%12;
            bench.Set(pending);
            yield return DialogClick(453,130);
            VisibleDialog("复制调校方案",Page.Parts);yield return Expose("Copy");
            Back();yield return WaitFrames(25);ClearedDialog(Page.Parts);
            Verify(bench.active==pilot.Slot,"cancel copy kept source");
            yield return DialogClick(453,130);
            yield return DialogClick(1134,630);
            ClearedDialog(Page.Parts);
            Verify(bench.active==(pilot.Slot+1)%3&&bench.Edit.paint==pending.paint,"copy destination");
            yield return DialogClick(607,130);
            VisibleDialog("恢复原装",Page.Parts);yield return Expose("Stock");
            yield return DialogClick(722,622);
            Verify(bench.Edit.paint==pending.paint,"cancel reset kept draft");
            yield return DialogClick(607,130);
            yield return DialogClick(1143,624);
            ClearedDialog(Page.Parts);
            Verify(WorkshopSession.Same(bench.Edit,Setup.Factory(Tune.car)),"reset active slot");
            bench.Set(pending);Back();yield return Expose("Draft",26);
            VisibleDialog("保存改装方案？",Page.Parts,true);
            yield return DialogClick(913,638,34);
            ClearedDialog(Page.Home);
            Verify(WorkshopSession.Same(pilot.Tune,original),"discard no mutation");
            OpenDealer();yield return WaitFrames(14);
            float max=0;int longest=0;long credits=pilot.credits;
            for(int j=0;j<Model.All.Length;j++){
                PreviewStock(j);BuyCurrent();yield return WaitFrames(3);
                VisibleDialog("确认购车",Page.Dealer);
                float size=Measure(details,22,Face.CN);
                if(size>max){longest=j;max=size;}
                Back();yield return WaitFrames(2);
                if(page!=Page.Dealer)yield break;
            }
            Verify(credits==pilot.credits,"all dealer cancels held the balance");
            PreviewStock(longest);BuyCurrent();yield return Expose("Purchase",28);
            yield return DialogClick(688,629);ClearedDialog(Page.Dealer);
            PreviewStock(2);BuyCurrent();yield return WaitFrames(24);
            var count=pilot.Copies(2);
            pilot.credits=ShowroomStock.Price(2)+135000;
            yield return DialogClick(1120,625);
            ClearedDialog(Page.Garage);
            Verify(pilot.credits==135000&&pilot.Copies(2)==count+1,"single delivery and charge in QA only");
            Back();yield return WaitFrames(35);
            Change(Page.Cup);yield return WaitFrames(19);
            for(int i=0;i<Championship.All.Length;i++){
                FocusCup(i,true);
                var series=PrepareSeason();series.round=1;series.points[0]=12;
                pilot.StoreCup(series);FocusCup(i);
                yield return WaitFrames(21);
                yield return DialogClick(899,904,18);
                if(page!=Page.Confirm){Verify(false,"reset prompt for "+i);yield break;}
                VisibleDialog("重置"+series.Group.title,Page.Cup);
                if(i==1)yield return Expose("Reset");
                Back();yield return WaitFrames(2);
                ClearedDialog(Page.Cup);
                Verify(pilot.tour.round==1&&pilot.tour.points[0]==12,"cancel season reset "+i);
            }
            yield return WaitFrames(22);
            yield return DialogClick(899,904,16);yield return DialogClick(1141,629,21);
            ClearedDialog(Page.Cup);
            Verify(pilot.tour.round==0&&pilot.seasons[0].points[0]==12,"reset only requested trophy");
            Back();yield return WaitFrames(34);
            pilot.plan=new WeekendPlan{mode=Discipline.Sprint,grid=3,sky=Sky.Day,laps=2};
            StartWeekend();yield return WaitPage(Page.Run);
            if(page!=Page.Run)yield break;
            var first=race;
            Change(Page.Pause);yield return WaitFrames(34);
            yield return DialogClick(273,528);
            VisibleDialog("重新开始",Page.Pause);yield return Expose("Restart");
            yield return DialogClick(707,631,29);
            ClearedDialog(Page.Pause);
            Verify(first==race,"cancel restart kept current session");
            yield return DialogClick(273,528);
            yield return DialogClick(1130,630,3);
            yield return WaitPage(Page.Run);
            Verify(first!=race,"restart created a new session");
            first=race;
            Change(Page.Pause);yield return WaitFrames(32);
            yield return DialogClick(273,863);
            VisibleDialog("退出本场比赛",Page.Pause);yield return Expose("Leave");
            Back();yield return WaitFrames(26);ClearedDialog(Page.Pause);
            Verify(first==race,"cancel exit kept current race");
            yield return DialogClick(273,863);
            yield return DialogClick(1130,630,3);
            yield return WaitPage(Page.Home);
            ClearedDialog(Page.Home);
            Verify(race==null,"left event and released session");
        }
    }
}
