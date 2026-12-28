using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // A course appears twice: as a callout on the chart and as a card
        // below. There is a single selection. Horizontal input follows the
        // printed card order; vertical input follows the actual map labels.
        int PinNeighbour(int from,int u,int v){
            var centre=PinBox(from).center;
            int next=from;
            float best=float.MaxValue;
            for(int i=0;i<MapItems;i++){
                if(i==from)continue;
                var d=PinBox(i).center-centre;
                float along=d.x*u+d.y*v,across=Mathf.Abs(d.x*v+d.y*u);
                if(along<1)continue;
                float score=along;
                if(page==Page.World){
                    // Countries occupy uneven rows. A pin directly up or
                    // alongside wins over the mode buttons below the chart.
                    if(u!=0){
                        if(along<45||across>265)continue;
                        score+=across*1.34f+Mathf.Max(0,across-77)*2.1f;
                    }else{
                        if(along<56||across>322)continue;
                        score+=across*1.01f+Mathf.Max(0,across-180)*2.1f;
                    }
                }
                if(score<best){next=i;best=score;}
            }
            return next;
        }
        void MenuFocus(int target){
            keyboard=true;
            if(target==selected)return;
            selected=target;sound.Cue(ClubCue.Move);
        }
        bool AtlasTray=>selected>=1+MapItems&&selected<1+MapItems+TrayCount;
        int TrayCount=>page==Page.Region||Sites[atlasArea].Nearby?Sites[atlasArea].venues.Length:
            drivePlan!=null?1:EventTabs.Length;
        int TrayCurrent=>page==Page.Region||Sites[atlasArea].Nearby?
            Mathf.Max(0,Array.IndexOf(Sites[atlasArea].venues,onChart)):drivePlan!=null?0:EventSlot(pilot.plan.mode);
        bool AtlasDirection(int u,int v){
            int first=1+MapItems,end=first+TrayCount;
            int tray=first+TrayCurrent;
            if(selected==0||selected==end){
                if(v<0)MenuFocus(tray);
                else if(selected==0&&u>0&&drivePlan==null)MenuFocus(end);
                else if(selected==end&&u<0)MenuFocus(0);
                return true;
            }
            if(selected<1||selected>=end)return false;
            bool row=selected>=first;
            if(row&&u!=0){
                MenuFocus(Mathf.Clamp(selected+u,first,end-1));return true;
            }
            if(page==Page.Region){
                int current=row?selected-first:selected-1;
                if(u!=0){
                    int next=Mathf.Clamp(current+u,0,MapItems-1);
                    if(next!=current)MenuFocus(first+next);
                }else{
                    int next=PinNeighbour(current,0,v);
                    if(next!=current)MenuFocus(1+next);
                    else if(v>0)MenuFocus(row?(drivePlan==null?end:0):first+current);
                }
            }else if(row){
                MenuFocus(v<0?1+atlasArea:drivePlan==null?end:0);
            }else{
                int current=selected-1;
                int next=v>0&&Sites[current].Nearby?current:PinNeighbour(current,u,v);
                if(next!=current)MenuFocus(1+next);
                else if(v>0)MenuFocus(tray);
            }
            return true;
        }
        bool RaceDirection(int u,int v){
            if(page==Page.World||page==Page.Region)return AtlasDirection(u,v);
            if(page==Page.Races&&drivePlan==null&&selected>=1&&selected<=EventTabs.Length&&u!=0){
                MenuFocus(Mathf.Clamp(selected+u,1,EventTabs.Length));return true;
            }
            if(page==Page.Grid&&selected>0&&selected<=Compound.Order.Length){
                int tyre=selected-1;
                if(u!=0){
                    int col=tyre%3;
                    if(col+u>=0&&col+u<3&&tyre+u<Compound.Order.Length)MenuFocus(selected+u);
                }else if(tyre+v*3>=0)MenuFocus(1+Mathf.Min(tyre+v*3,Compound.Order.Length));
                return true;
            }
            return false;
        }
        bool GridAction=>inputEntry!=Time.frameCount&&controls.quickStart&&!controls.back&&
            !controls.press&&!controls.pause;
        void LaunchFoot(string action){
            KeyHint(1123,1013,controls.withPad?"D-PAD":"W A S D","选择或调整",92);
            KeyHint(1394,1013,controls.withPad?"A":"SPACE","确定选项",81);
            KeyHint(1624,1013,controls.withPad?"X":"ENTER",action,79);
        }
    }
}
