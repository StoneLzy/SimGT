using System;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Pilot
    {
        // Keep the previous active slot readable for pre-2.6 saves. Each
        // championship can now be paused without resetting another trophy.
        public Series tour=new Series();
        public Series[] seasons;
        public int[] finishes;
        public void SelectCup(int index){
            if(seasons==null)RestoreSeasons();
            seasons[tour.cup]=tour;tour=seasons[index];
        }
        public void StoreCup(Series s){
            if(seasons==null)RestoreSeasons();
            tour=seasons[s.cup]=s;
            if(s.round==4){
                int rank=s.Position(0);
                if(finishes[s.cup]<=0||rank<finishes[s.cup])finishes[s.cup]=rank;
            }
        }
        void RestoreSeasons(){
            int n=Championship.All.Length;
            if(seasons==null||seasons.Length!=n)Array.Resize(ref seasons,n);
            if(finishes==null||finishes.Length!=n)Array.Resize(ref finishes,n);
            int focused=tour==null?0:Limit(tour.cup,0,n-1);
            if(tour!=null)seasons[focused]=tour;
            for(int i=0;i<n;i++){
                var entry=seasons[i]??new Series();
                entry.cup=i;
                if(entry.points==null||entry.points.Length!=8||entry.history==null||entry.history.Length!=4||
                    entry.round>0&&!entry.Group.Allows(entry.car))entry=new Series{cup=i};
                Restrict(ref entry.round,0,4);Restrict(ref entry.car,0,Model.All.Length-1);
                Restrict(ref entry.slot,0,2);Restrict(ref entry.level,0,Session.Levels-1);Restrict(ref entry.startMode);Restrict(ref entry.startPosition,0,8);
                if(i!=0)entry.legacy=false;
                entry.registered=entry.round>0&&entry.Group.Invitation?entry.Count:0;
                entry.vin=Serial(Row(entry.car,entry.vin));
                if(entry.round==4&&finishes[i]==0)finishes[i]=entry.Position(0);
                seasons[i]=entry;
            }
            tour=seasons[focused];
        }
    }
}
