using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Keep steward decisions separate from the single lap/camera toast.
        // A new decision extends the display, preserving the individual
        // amounts of all other decisions still on screen.
        const float PenaltyHold=3.8f;
        const float PenaltyWidth=466;
        Entrant penaltyOwner;
        TimePenalties penaltySeen,penaltyStart;
        float penaltyStamp;
        string penaltyNow,penaltyTotal,penaltyDetails;

        static string PenaltyText(TimePenalties p){
            string text="";
            void Add(string why,float seconds,int count){
                if(count==0)return;
                if(text.Length>0)text+="    ";
                text+=why+" +"+seconds.ToString("0.##")+" s";
                if(count>1)text+=" ×"+count;
            }
            Add("赛道救援",TimePenalties.Recovery,p.recoveries);
            Add("四轮越界",TimePenalties.Limits,p.excursions);
            Add("未按规定进站",TimePenalties.MissedStop,p.missedStops);
            if(p.other>0)Add("赛事判罚",p.other,1);
            return text;
        }

        void ReadPenalties(){
            var e=Player;
            if(penaltyOwner!=e||e.penalty<penaltySeen.Seconds){
                penaltyOwner=e;penaltySeen=penaltyStart=default;
                penaltyStamp=-100;
                penaltyNow=penaltyTotal=penaltyDetails=null;
            }
            if(e.penalty<=penaltySeen.Seconds)return;
            if(interfaceClock-penaltyStamp>=PenaltyHold)penaltyStart=penaltySeen;
            penaltyStamp=interfaceClock;
            penaltySeen=e.penalties;
            penaltyNow=PenaltyText(penaltySeen-penaltyStart);
            penaltyDetails=PenaltyText(penaltySeen);
            penaltyTotal="累计 +"+e.penalty.ToString("0.##")+" s";
        }

        void PenaltyStrip(float right,float y,bool compact=false){
            if(penaltySeen.Seconds<=0)return;
            float age=interfaceClock-penaltyStamp;
            if(age>=PenaltyHold){
                if(!compact)Type("罚时"+penaltyTotal,right-376,y,376,36,19,sun,Face.Medium,Align.R);
                return;
            }
            var current=penaltySeen-penaltyStart;
            bool multiple=penaltyStart.Seconds>0||current.excursions+current.recoveries+current.missedStops+(current.other>0?1:0)>1;
            float h=40,maxWidth=page==Page.Finish?660:PenaltyWidth;
            float duration=Smooth01((PenaltyHold-age)/.26f);
            float tail=multiple?108:0;
            float width=Mathf.Min(maxWidth,87+tail+Measure(penaltyNow,21,Face.Medium));
            float x=right-width;
            float saved=opacity;opacity*=duration;
            if(page==Page.Finish){
                Box(x,y,width,h,Shade(.89f));Box(x,y,4,h,sun);
            }else{
                Box(x,y+6,3,h-12,sun);
            }
            Type("罚时",x+13,y,48,h,19,sun,Face.Medium);
            Box(x+62,y+10,1,h-20,Snow(.36f));
            float room=width-82-tail;
            Type(penaltyNow,x+73,y,room,h,FitLabel(penaltyNow,21,room,Face.Medium),frost,Face.Medium);
            if(multiple)Type(penaltyTotal,right-tail,y,tail-10,h,
                FitLabel(penaltyTotal,18,(int)tail-10,Face.Medium),sun,Face.Medium,Align.R);
            opacity=saved;
        }
    }
}
