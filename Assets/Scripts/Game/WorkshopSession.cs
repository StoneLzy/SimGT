using System;
using System.Collections.Generic;

namespace SimGT
{
    // Changes are staged off-profile, including copies between A/B/C.
    // Autosave on focus loss must never make a hovered part permanent.
    public sealed class WorkshopSession
    {
        readonly Pilot pilot;
        readonly int parked;
        readonly Setup[] drafts=new Setup[3];
        readonly List<(int index,Setup value,int active)> undo=new List<(int,Setup,int)>(24);
        public int active{get;private set;}
        public Setup Edit=>drafts[active];
        int TyreSet=>(1<<drafts[0].tyre)|(1<<drafts[1].tyre)|(1<<drafts[2].tyre);
        public int Price=>pilot.TyreCost(parked,TyreSet);
        public Setup Original=>pilot.garage[parked*3+active];
        public bool Changed=>!Same(drafts[0],pilot.garage[parked*3])||
            !Same(drafts[1],pilot.garage[parked*3+1])||!Same(drafts[2],pilot.garage[parked*3+2]);
        public bool Dirty=>Changed||active!=pilot.slots[parked];
        public bool Current=>pilot.Parked==parked;
        public bool CanUndo=>undo.Count>0;
        public WorkshopSession(Pilot owner){
            pilot=owner;parked=pilot.Parked;active=pilot.Slot;
            for(int j=0;j<3;j++)drafts[j]=pilot.garage[parked*3+j].Copy();
        }
        public void Switch(int slot)=>active=Math.Clamp(slot,0,2);
        public void Set(Setup part,bool group=false)=>Write(active,part,group);
        public void Reset()=>Set(Setup.Factory(pilot.car));
        public void Duplicate(int slot)=>Write(slot,Edit);
        void Write(int slot,Setup part,bool group=false){
            if(!Current||(uint)slot>=3||part.car!=pilot.car)throw new InvalidOperationException("Incompatible vehicle setup");
            if(!Same(drafts[slot],part)){
                if(!group||undo.Count==0||undo[undo.Count-1].index!=slot){
                    if(undo.Count>=80)undo.RemoveAt(0);
                    undo.Add((slot,drafts[slot].Copy(),active));
                }
                var replacement=part.Copy();replacement.NormaliseGears();replacement.NormaliseEngineering();replacement.NormaliseDesign();
                drafts[slot]=replacement;
            }
            active=slot;
        }
        public void Undo(){
            if(undo.Count==0)return;
            var step=undo[undo.Count-1];undo.RemoveAt(undo.Count-1);
            drafts[step.index]=step.value;active=step.active;
        }
        public bool Store(){
            if(!Current)return false;
            if(!Dirty)return true;
            if(Price>pilot.credits)return false;
            int previous=pilot.Slot,first=parked*3;
            var saved=new Setup[3];
            Array.Copy(pilot.garage,first,saved,0,3);
            for(int j=0;j<3;j++)pilot.garage[first+j]=drafts[j].Copy();
            pilot.slots[parked]=active;
            if(pilot.StockTyres(parked,TyreSet)){
                undo.Clear();
                return true;
            }
            Array.Copy(saved,0,pilot.garage,first,3);
            pilot.slots[parked]=previous;
            return false;
        }
        public static bool Same(Setup a,Setup b){
            if(ReferenceEquals(a,b))return true;
            if(a==null||b==null)return false;
            return a.car==b.car&&a.ecu==b.ecu&&a.intake==b.intake&&a.exhaust==b.exhaust&&a.turbo==b.turbo&&
                a.weight==b.weight&&a.brakes==b.brakes&&a.flywheel==b.flywheel&&a.cooling==b.cooling&&
                a.tyre==b.tyre&&a.wing==b.wing&&a.rims==b.rims&&a.paint==b.paint&&a.finish==b.finish&&
                a.stripes==b.stripes&&a.accent==b.accent&&a.rimPaint==b.rimPaint&&a.number==b.number&&
                a.splitter==b.splitter&&a.roof==b.roof&&a.pressureF==b.pressureF&&a.pressureR==b.pressureR&&
                a.springF==b.springF&&a.springR==b.springR&&a.damping==b.damping&&a.arb==b.arb&&a.ride==b.ride&&
                a.camberF==b.camberF&&a.camberR==b.camberR&&a.toeF==b.toeF&&a.toeR==b.toeR&&
                a.bias==b.bias&&a.lsd==b.lsd&&a.finalDrive==b.finalDrive&&a.downforce==b.downforce&&
                a.driveSplit==b.driveSplit&&a.centre==b.centre&&a.response==b.response&&
                a.gear1==b.gear1&&a.gear2==b.gear2&&a.gear3==b.gear3&&a.gear4==b.gear4&&
                a.gear5==b.gear5&&a.gear6==b.gear6&&a.gear7==b.gear7&&a.gear8==b.gear8&&a.gear9==b.gear9&&a.gear10==b.gear10&&
                a.SameEngineering(b)&&a.SameBody(b)&&a.SameDesign(b);
        }
    }
}
