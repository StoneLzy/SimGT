using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        const float FlagClip=2.82f,AwardLength=7.95f;
        static readonly int[] FinishRates={1,4,16,64};
        int liveSubject,finishSpeed;
        float awardStart,topAtFlag,resultStamp,heldSubject;
        bool resultBoard,showClosing,flagFilm,paradeMounted;
        Replay ownFlag,lateTape;
        bool Parade=>page==Page.Finish&&scored&&interfaceClock>=awardStart;
        float AwardAge=>Mathf.Max(0,interfaceClock-awardStart);
        float FlagClock=>Mathf.Clamp(race.FlagStamp-(FlagClip-(interfaceClock-finishStamp))*.47f,tape.Start,tape.End);
        static Rect FinishButton=>new Rect(1550,929,292,77);
        static Rect AwardButton=>new Rect(1550,962,292,76);
        static Rect SwapButton=>new Rect(1217,929,310,77);
        void CrossedLine()
        {
            finishStamp=interfaceClock;
            awardStart=float.PositiveInfinity;
            topAtFlag=Machine.topSpeed;
            flagFilm=true;resultBoard=showClosing=paradeMounted=false;
            liveSubject=finishSpeed=0;heldSubject=-30;
            ownFlag=lateTape=null;
            director.ResetHead();director.Cut();
            Change(Page.Finish);
            ClassifyRace();
        }
        void CycleFinishRate()
        {
            finishSpeed=Roll(finishSpeed,1,FinishRates.Length);
            sound.Cue(ClubCue.Adjust);
        }
        void TrackFinisher(int step=0)
        {
            int next=race.NextFinisher();
            if(step!=0){
                for(int i=1;i<=race.field.Length;i++){
                    int k=Roll(liveSubject,i*step,race.field.Length);
                    if(!race.field[k].done){next=k;break;}
                }
            }
            if(next<0||liveSubject==next)return;
            liveSubject=next;heldSubject=interfaceClock;
            director.Cut();
        }
        void FinishUpdate(float dt)
        {
            if(resultBoard)return;
            bool ok=Time.frameCount!=inputEntry&&(controls.accept||controls.playToggle||PitClick(Parade?AwardButton:FinishButton));
            if(scored){
                if(ok||AwardAge>AwardLength){OpenStandings();return;}
            }else{
                if(ok)CycleFinishRate();
                if(!flagFilm){
                    if(controls.next||PitClick(SwapButton))TrackFinisher(1);
                    else if(controls.prev)TrackFinisher(-1);
                }
                // The wall clock is allowed to run faster, never the solver.
                // Bound work on a slow machine rather than dropping AI steps.
                float actual=inspecting&&inspectionDt>0?inspectionDt:dt;
                accumulator+=actual*FinishRates[finishSpeed];
                int n=Mathf.Min(590,(int)(accumulator/SMath.Step));
                double deadline=Time.realtimeSinceStartupAsDouble+.011;
                while(n>0&&!race.Classified){
                    int count=Mathf.Min(n,60);
                    for(int i=0;i<count&&!race.Classified;i++){
                        if(i+1==count)Snapshot(last);
                        accumulator-=SMath.Step;
                        race.StepOnce(default);tape.Record(race);
                        if(race.ticks%(240/Replay.frames)==0)effects.Record();
                    }
                    Snapshot(now);n-=count;
                    if(!inspecting&&finishSpeed>0&&Time.realtimeSinceStartupAsDouble>=deadline)break;
                }
                if(accumulator>SMath.Step)accumulator%=SMath.Step;
                if(ownFlag==null&&race.time-race.FlagStamp>180)ownFlag=tape.Protect();
                if(race.Classified){
                    // Ensure interpolation cannot show a car short of the line.
                    System.Array.Copy(now,last,now.Length);accumulator=0;
                    ClassifyRace();
                }
            }
            if(flagFilm&&interfaceClock-finishStamp>=FlagClip){
                flagFilm=false;director.Cut();
                if(!scored)TrackFinisher();
            }
            if(!flagFilm&&!scored){
                if(race.field[liveSubject].done)TrackFinisher();
                else if(interfaceClock-heldSubject>=7)TrackFinisher();
            }
        }
        void OpenStandings()
        {
            if(!scored)return;
            sound.EndPrize();RetirePrize();
            resultBoard=true;resultStamp=interfaceClock;flagFilm=false;
            awardStart=Mathf.Min(awardStart,interfaceClock-AwardLength);
            inputEntry=Time.frameCount;Reorient();ResetUI(0);controls.ResetNav();
        }
        void Encore()
        {
            if(!scored)return;
            tape=lateTape;flagFilm=resultBoard=false;
            awardStart=interfaceClock;inputEntry=Time.frameCount;
            Reorient();ResetUI(0);
        }
    }
}

