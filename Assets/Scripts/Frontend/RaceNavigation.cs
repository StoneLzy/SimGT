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
        // Match the registration order in GridScreen. The fuel slider
        // and start selector consume both horizontal directions. Their
        // neighbours therefore need a vertical route to the driver row.
        static int GridFuel=>1+Compound.Order.Length;
        bool GridOpponents=>gridPlan!=null&&!gridPlan.OpenLaps&&gridPlan.Count>1;
        static int GridRule=>GridFuel+1;
        int GridReset=>GridFuel+(GridOpponents?2:1);
        int GridLaunch=>GridReset+1;
        int GridManual=>GridLaunch+1;
        int GridTeam=>GridManual+1;
        int gridColumn;
        bool GridDirection(int u,int v){
            bool raceGrid=!gridPlan.OpenLaps;
            int driver=!raceGrid?0:CareerGridLocked?GridManual:gridPlan.directing?GridTeam:GridManual;
            if(selected==0){
                if(v<0)MenuFocus(raceGrid?driver:GridReset);
                else if(u>0)MenuFocus(GridReset);
            }else if(selected<GridFuel){
                int col=(selected-1)%3;
                if(u!=0){
                    if(col+u>=0&&col+u<3&&selected+u<GridFuel)MenuFocus(selected+u);
                    else if(u<0&&raceGrid)MenuFocus(driver);
                }else if(selected+v*3>=GridFuel){
                    gridColumn=col;MenuFocus(GridFuel);
                }else if(selected+v*3>0)MenuFocus(selected+v*3);
            }else if(selected==GridFuel){
                if(u!=0)tweak=u;
                else MenuFocus(v<0?GridFuel-3+gridColumn:GridOpponents?GridRule:GridLaunch);
            }else if(GridOpponents&&selected==GridRule){
                if(u!=0)tweak=u;
                else MenuFocus(v<0?GridFuel:GridLaunch);
            }else if(selected==GridReset||selected==GridLaunch){
                if(v<0)MenuFocus(GridOpponents?GridRule:GridFuel);
                else if(v>0)MenuFocus(selected==GridReset&&raceGrid?old.Count-1:driver);
                else if(u<0)MenuFocus(selected==GridLaunch?GridReset:driver);
                else MenuFocus(GridLaunch);
            }else if(selected==old.Count-1){
                if(u!=0)tweak=u;
                else MenuFocus(v<0?(CareerGridLocked?GridReset:selected-1):0);
            }else if(selected==GridTeam+1){
                // Leave left/right free for adjustment on both selectors.
                if(u!=0)tweak=u;
                else MenuFocus(v<0?GridReset:selected+1);
            }else if(v!=0)MenuFocus(v<0?GridFuel:0);
            else MenuFocus(Mathf.Max(GridManual,selected+u));
            return true;
        }
        bool CareerDirection(int u,int v){
            // Back, five chapter tabs, three calendar rows, then the
            // training, car and grid actions. The locked grid has no hit box.
            int c=pilot.career.selected/3,current=CareerFocus,last=old.Count-1;
            if(selected==0)MenuFocus(v<0?9:current);
            else if(selected<=5){
                if(u!=0)MenuFocus(1+Roll(selected-1,u,5));
                else MenuFocus(v>0?current:0);
            }else if(selected<=8){
                if(u>0)MenuFocus(10);
                else if(v!=0)MenuFocus(selected==6&&v<0?1+c:selected+v);
            }else if(selected==9){
                MenuFocus(u>0?10:v<0?8:0);
            }else if(selected<=last){
                if(v<0)MenuFocus(current);
                else if(v>0)MenuFocus(0);
                else MenuFocus(Mathf.Clamp(selected+u,9,last));
            }
            return true;
        }
        bool AcademyDirection(int u,int v){
            int lesson=AcademyRow(lessonFocus),header=AcademyTabs+AcademyPage;
            int tab=1+lessonFocus/DrivingSchool.PerStage%DrivingSchool.PageStages;
            int end=AcademyActions+(Book.Available(lessonFocus)?3:0);
            bool certificate=old.Count>end;
            if(selected==0){
                if(v<0||u>0)MenuFocus(lesson);
            }else if(selected<AcademyFirst){
                if(v<0)MenuFocus(header);
                else if(v>0)MenuFocus(lesson);
                else MenuFocus(Mathf.Clamp(selected+u,1,AcademyFirst-1));
            }else if(selected<AcademyTabs){
                if(u>0&&end>AcademyActions)MenuFocus(AcademyActions);
                else if(v<0)MenuFocus(selected==AcademyFirst?tab:selected-1);
                else if(v>0)MenuFocus(selected==AcademyTabs-1?0:selected+1);
            }else if(selected<AcademyActions){
                if(v>0)MenuFocus(tab);
                else if(u>0&&selected==AcademyActions-1&&certificate)MenuFocus(end);
                else MenuFocus(Mathf.Clamp(selected+u,AcademyTabs,AcademyActions-1));
            }else if(selected<end){
                // A toggles the ghost. The axes traverse the same strip
                // as the watch and challenge buttons without editing it.
                if(v!=0)MenuFocus(v<0?lesson:0);
                else MenuFocus(selected==AcademyActions&&u<0?lesson:Mathf.Min(end-1,selected+u));
            }else if(u<0)MenuFocus(AcademyActions-1);
            else if(v>0)MenuFocus(tab);
            return true;
        }
        bool RaceDirection(int u,int v){
            if(page==Page.World||page==Page.Region)return AtlasDirection(u,v);
            if(page==Page.Career&&!trainingOpen)return CareerDirection(u,v);
            if(page==Page.Grid)return GridDirection(u,v);
            if(page==Page.Academy)return AcademyDirection(u,v);
            if(page==Page.Races&&drivePlan==null){
                int tabs=EventTabs.Length,course=tabs+1,car=course+1;
                if(selected>=1&&selected<=tabs){
                    if(u!=0)MenuFocus(Mathf.Clamp(selected+u,1,tabs));
                    else if(v>0)MenuFocus(car);
                    return true;
                }
                if(selected==car&&(u!=0||v<0)){
                    if(u<0)MenuFocus(course);
                    if(v<0)MenuFocus(1+EventSlot(pilot.plan.mode));
                    return true;
                }
            }
            if(v>0&&(page==Page.Garage&&!InGarageIndex&&selected is 1 or 2||
                page==Page.Dealer&&!DirectoryOpen&&!InSalon&&selected>=5&&selected<5+stockPalette.Length)){
                // A wide vehicle rail has previous/next arrows on its
                // flanks. Land on the rail so the next step changes car.
                for(int i=0;i<old.Count;i++)if(old[i].selector&&old[i].rect.width>1520){
                    MenuFocus(i);return true;
                }
            }
            return false;
        }
        bool GridAction=>inputEntry!=Time.frameCount&&controls.quickStart&&!controls.back&&
            !controls.press&&!controls.pause;
        void LaunchFoot(string action){
            KeyHint(1110,1013,controls.withPad?"LS / D-PAD":"W A S D","选择或调整",116);
            KeyHint(1394,1013,ConfirmKey,"确定选项",81);
            KeyHint(1624,1013,LaunchKey,action,79);
        }
    }
}
