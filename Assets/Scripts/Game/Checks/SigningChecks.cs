using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Exercise the actual home hit targets, its directional selector and
        // the two shortcut histories. The suite uses the inspection profile.
        IEnumerator SigningChecks()
        {
            yield return Expose("Map-Overview",35);
            int count=Stations.Length;
            Verify(page==Page.Home&&count==(System.Array.IndexOf(Stations,"Online")>=0?12:11)&&old.Count>=count+3&&stationSheet&&Motif("SimGT"),
                "live locations, account controls and wordmark loaded");
            if(old.Count<count+3||page!=Page.Home)yield break;
            bool clear=true;
            for(int i=0;i<count;i++){
                Rect r=old[i].rect;
                clear&=r.Contains(mapPositions[i])&&r.yMin>80-edgeY&&r.yMax<885+edgeY;
                for(int j=0;j<i;j++)clear&=!r.Overlaps(old[j].rect);
            }
            Verify(clear,"non-overlapping map buttons inside the menu safe area");
            // Traverse the real nav graph. The button extents and ordering
            // vary with the aspect ratio. Include the account controls.
            int n=old.Count;
            bool[,] link=new bool[n,n];
            int origin=selected;
            for(int i=0;i<n;i++){
                link[i,i]=true;
                foreach(var dir in new[]{Vector2Int.left,Vector2Int.up,Vector2Int.right,Vector2Int.down}){
                    controls.navX=dir.x;controls.navY=dir.y;selected=i;
                    Navigation();link[i,selected]=true;
                }
            }
            controls.navX=controls.navY=0;selected=origin;
            for(int k=0;k<n;k++)for(int i=0;i<n;i++)for(int j=0;j<n;j++)
                link[i,j]|=link[i,k]&&link[k,j];
            for(int j=0;j<count+3;j++)
                Verify(link[0,j]&&link[j,0],"directional path to and from map item "+j);
            foreach(int i in new[]{8,9,CareerPlace}){
                Vector2 q=mapPositions[i];
                TestPoint(q.x,q.y);
                yield return Expose("Map-"+Stations[i],43);
                Verify(place==i&&selected==i,"map focus "+Places[i]);
                q=mapPositions[i];
                TestPoint(q.x,q.y,true);
                yield return null;yield return null;
                TestPoint(20,304);
                Page dest=i==8?Page.Academy:i==CareerPlace?Page.Career:Page.Dealer;
                yield return WaitPage(dest);
                if(page!=dest)yield break;
                Verify(i==8?academyFrom==Page.Home:i==CareerPlace?!trainingOpen:
                    InSalon&&offer!=null&&showroomReturn==null&&catalogueFrom==Page.Home,
                    "direct map arrival "+Places[i]);
                yield return Expose("Entry-"+Stations[i],37);
                Back();
                yield return WaitFrames(8);
                Verify(page==Page.Home&&selected==i&&place==i&&!InSalon,
                    "direct Back restores map focus "+Places[i]);
                if(page!=Page.Home)yield break;
                while(returning)yield return null;
            }
            injectCursor=false;
            OpenDealer();yield return WaitFrames(12);
            PreviewStock(5);
            int preview=catalogueCar.car;
            OpenSalon();yield return WaitFrames(12);
            Verify(InSalon&&showroomReturn!=null,"dealer opens tuner collection");
            Back();yield return WaitFrames(6);
            Verify(page==Page.Dealer&&!InSalon&&catalogueCar.car==preview&&Current==Model.All[preview],
                "return to the original dealer preview");
            Back();yield return WaitFrames(4);
            Change(Page.Races);yield return WaitFrames(6);
            int backIndex=selected;
            OpenAcademy();yield return WaitFrames(6);
            Back();yield return WaitFrames(5);
            Verify(page==Page.Races&&selected==backIndex,"race menu shortcut retains its origin");
        }
    }
}
