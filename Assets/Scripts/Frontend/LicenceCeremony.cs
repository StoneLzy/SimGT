using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        LicencePress licencePress;
        int licenceGrade=-1,licenceFocus;
        float licenceAge,licenceExit;
        bool licenceSound,licenceSettled;
        int passReward=-1,goldReward=-1;
        float handoverAge=-1;
        bool HasDelivery=>passReward>=0||goldReward>=0;
        bool PresentingLicence=>licenceGrade>=0;
        bool HasLicence(int grade)=>grade>=0&&grade<DrivingSchool.Stages&&
            Book.CountAt(grade,1)==DrivingSchool.PerStage;
        void ShowLicence(int grade,bool earned){
            if(!HasLicence(grade)||PresentingLicence)return;
            licenceGrade=grade;
            licenceFocus=earned&&Book.Next(lessonIndex)>=0?1:selected;
            licenceAge=earned?-1.54f:-.31f;licenceExit=-1;
            licenceSound=licenceSettled=false;
            // Only a fresh, committed result can request a handover. An
            // archived licence may still have an old result on the page.
            bool grant=earned&&InLesson&&!observe&&response.rank>0;
            passReward=grant?response.gift:-1;
            goldReward=grant?response.goldGift:-1;
            handoverAge=-1;
            controls.ResetNav();elapsedToast=0;
        }
        void RetireLicence(){
            if(!PresentingLicence)return;
            licencePress?.Release();licencePress=null;licenceGrade=-1;
            passReward=goldReward=-1;handoverAge=-1;
            if(licenceSound)sound.EndPrize();
        }
        void BeginHandover(){
            handoverAge=licenceAge<.1f?.42f:0;
            licenceAge=Mathf.Max(licenceAge,0);
            controls.ResetNav();inputEntry=Time.frameCount;
            sound.Cue(ClubCue.Settle);
        }
        void LicenceInput(){
            // Use the UI clock, including during a paused assessment.
            licenceAge+=uiDt;
            if(licenceExit>=0){
                licenceExit+=uiDt;
                if(licenceExit>.302f){
                    RetireLicence();ResetUI(licenceFocus);
                    controls.ResetNav();inputEntry=Time.frameCount;
                }
                return;
            }
            bool advance=controls.back||controls.pause||controls.accept||controls.quickStart||controls.press||controls.spacePressed;
            if(handoverAge>=0){
                handoverAge+=uiDt;
                // A skip may reveal the cars early. A second, distinct
                // action closes the receipt once both names are legible.
                if(advance&&inputEntry!=Time.frameCount&&handoverAge>=1.02f)licenceExit=0;
                return;
            }
            if(HasDelivery&&(licenceAge>=3.85f||advance&&inputEntry!=Time.frameCount)){
                BeginHandover();return;
            }
            if(!licenceSound&&licenceAge>.48f){
                licenceSound=true;
                sound.EndPrize();
                sound.Cue(ClubCue.Insignia);
            }
            if(!licenceSettled&&licenceAge>1.56f){
                licenceSettled=true;
                sound.Prize(Book.CountAt(licenceGrade,3)==DrivingSchool.PerStage?3:2);
            }
            if(inputEntry==Time.frameCount)return;
            bool again=!HasDelivery&&licenceAge>2.3f&&(controls.camera||controls.press&&new Rect(657,967,304,90).Contains(controls.pointer));
            if(again){
                sound.EndPrize();licenceSound=licenceSettled=false;licenceAge=0;
            }else if(advance){
                licenceExit=0;
            }
        }
        void LicenceReel(){
            if(licenceAge<-.38f)return;
            float t=Mathf.Max(0,licenceAge);
            licencePress??=new LicencePress(this,licenceGrade);
            var p=licencePress;
            float rise=Smooth01((licenceAge+.38f)/.54f);
            float curtain=licenceExit>=0?1-Smooth01(licenceExit/.302f):1;
            float strength=rise*curtain;
            var tex=p.View(t,1920+edgeX*2,1080+edgeY*2,unit,handoverAge);
            opacity=strength;
            Photo(tex,-edgeX,-edgeY,1920+edgeX*2,1080+edgeY*2,Color.white);
            float title=Smooth01((t-1.42f)/.69f),caption=Smooth01((t-2.12f)/.48f);
            Color accent=p.accent;
            float fade=Smooth01((t-.05f)/.32f);
            if(handoverAge>=0)fade=title=1;
            opacity=fade*strength;
            Letter("S I M G T     /     D R I V I N G    A C A D E M Y",555,65-8*title,810,36,18,accent,Align.C);
            float rule=126*title;
            Box(701-rule,74,rule,1,A(accent,.55f));Box(1219,74,rule,1,A(accent,.55f));
            if(handoverAge>=.2f){
                HandoverReel(strength,accent);opacity=1;return;
            }
            strength*=1-Smooth01(handoverAge/.20f);
            opacity=title*strength;
            string headline=LicenceLabel(licenceGrade)+(p.Honours?"   ·   全金达成":"已取得");
            DisplayCN(headline,350,98+19*(1-title),1220,79,51,frost,Align.C);
            opacity=strength*caption;
            float baseY=871+18*(1-caption);
            for(int i=0;i<3;i++){
                float q=Smooth01((t-2.21f-.08f*i)/.38f);
                float x=757+i*195;
                int rank=3-i;int count=i==0?p.gold:i==1?p.silver:p.bronze;
                opacity=strength*q*(count>0?1:.51f);
                MedalSeal(rank,x-36,baseY+19,20,4*q*(1-q));
                Word(Medals[rank],x,baseY+4,21,pearl,77);
                Timing(count.ToString("00"),x+63,baseY-4,60,47,26,MedalInk(rank));
            }
            opacity=strength*caption;
            int next=licenceGrade+1;
            string line=next==DrivingSchool.Stages?"标准驾照与大师驾照全部取得":
                next==DrivingSchool.PageStages?"标准驾照全部取得，已解锁大师驾照":
                p.Honours?"本级十项挑战全部获得金牌":
                "已解锁   "+LicenceLabel(next)+"    /    "+DrivingSchool.Themes[next];
            Word(line,410,922,20,pearl,1100,Align.C);
            opacity=strength*Smooth01((t-2.45f)/.48f);
            if(HasDelivery)KeyHint(862,996,ConfirmKey,"查看奖励车",79);
            else{
                KeyHint(766,996,DriverKey,"重新播放",55);
                KeyHint(1014,996,ConfirmKey,"继续",79);
            }
            if(t<2.45f){
                opacity=strength*.74f;
                KeyHint(1668,1002,BackKey,HasDelivery?"跳至交车":"跳过",68);
            }
            opacity=1;
        }
        void HandoverReel(float strength,Color accent){
            bool pair=passReward>=0&&goldReward>=0;
            float title=Smooth01((handoverAge-.20f)/.32f);
            opacity=strength*title;
            DisplayCN(LicenceLabel(licenceGrade)+"   ·   奖励车",310,98+14*(1-title),1300,79,51,frost,Align.C);
            if(passReward>=0)HandoverCar(passReward,pair?510:960,pair,false,handoverAge,strength,pair?ice:accent);
            if(goldReward>=0)HandoverCar(goldReward,pair?1410:960,pair,true,handoverAge-(pair?.10f:0),strength,accent);
            float seal=Smooth01((handoverAge-.75f)/.30f);
            opacity=strength*seal;
            float y=902+12*(1-seal);
            string receipt=pair?"两辆奖励车均已入库":"奖励车已入库";
            float width=Measure(receipt,25,Face.Medium);
            Stamp("Tick",939-width*.5f,y,28*seal,accent);
            Type(receipt,978-width*.5f,y-24,width+10,48,25,pearl,Face.Medium);
            opacity=strength*Smooth01((handoverAge-1.01f)/.16f);
            KeyHint(controls.withPad?917:892,996,ConfirmKey,"继续",79);
        }
        void HandoverCar(int id,float x,bool pair,bool gold,float age,float strength,Color foil){
            var model=Model.All[id];
            float light=Smooth01((age-.28f)/.36f);
            float glide=EaseOut((age-.32f)/.74f);
            float width=(pair?895:1100)*(.93f+.07f*glide);
            float centre=x-75*(1-glide);
            float ground=695;
            opacity=strength*light;
            float line=122*light;
            Image(fadeRight,x-96-line,243,line,1.5f,A(foil,.65f));
            Image(fadeLeft,x+96,243,line,1.5f,A(foil,.65f));
            DisplayCN(gold?"全金达成":"全级通过",x-182,218,364,51,29,foil,Align.C);
            Image(pool,x-width*.65f,ground-width*.54f,width*1.3f,width*.64f,A(foil,.165f));
            Image(pool,x-width*.62f,ground-68,width*1.24f,116,A(foil,.22f));
            // The three-quarter portraits are shot on a diagonal. Follow
            // the sill with the cast shadow and seat both tyres on the floor.
            float baseline=ground-width*.019f;
            var matrix=GUI.matrix;
            GUIUtility.RotateAroundPivot(7.5f,new Vector2(x0+centre*unit,y0+baseline*unit));
            Image(pool,centre-width*.58f,baseline-width*.08f,width*1.19f,width*.137f,Shade(.98f));
            Image(pool,centre-width*.43f,baseline-width*.02f,width*.31f,width*.042f,Shade(.92f));
            Image(pool,centre-width*.017f,baseline-width*.02f,width*.34f,width*.044f,Shade(.97f));
            GUI.matrix=matrix;
            float contact=model.Competition?.344f:.367f;
            Photo(Profile(id),centre-width*.5f,ground-width*contact,width,width*(304f/768),Color.white);
            float text=Smooth01((age-.52f)/.32f);
            opacity=strength*text;
            float y=729+19*(1-text);
            Letter(model.make+"     /     "+model.year,x-395,y,790,42,21,foil,Align.C);
            Title(model.name,x-417,y+37,834,79,FitLabel(model.name,pair?45:51,804,Face.Headline),frost,Align.C);
        }
    }
}
