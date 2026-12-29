using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Persist catalogue identifiers, never an index into a filtered list or
        // a live setup. A delivered car, its VIN and its tunes belong to Pilot.
        static int BookmarkModel(string file,int fallback){
            if(!string.IsNullOrEmpty(file))
                for(int i=0;i<Model.All.Length;i++)if(Model.All[i].file==file)return i;
            return fallback;
        }
        static string ShelfKey(StockShelf shelf){
            if(shelf==ShowroomCatalogue.all)return "";
            if(shelf.byClass)return "class:"+shelf.subtitle;
            return shelf==ShowroomCatalogue.brands[shelf.region][0]?"region:"+shelf.subtitle:"maker:"+shelf.title;
        }
        static StockShelf SavedShelf(string key){
            if(!string.IsNullOrEmpty(key)){
                foreach(var shelf in ShowroomCatalogue.classes)if(ShelfKey(shelf)==key)return shelf;
                foreach(var region in ShowroomCatalogue.brands)
                    foreach(var shelf in region)if(ShelfKey(shelf)==key)return shelf;
            }
            return ShowroomCatalogue.all;
        }
        void ResumeDealer(){
            directoryMode=0;
            showroomShelf=SavedShelf(pilot.dealerFilter);
            returnShelf=showroomShelf==ShowroomCatalogue.all?1:showroomShelf.byClass?3:2;
            int id=BookmarkModel(pilot.dealerModel,-1);
            bool resume=id>=0&&showroomShelf.Includes(id);
            if(!resume)id=showroomShelf.Includes(pilot.car)?pilot.car:showroomShelf.featured;
            directoryRegion=ShowroomCatalogue.RegionOf(id);
            var stockCar=Setup.Factory(id);
            if(resume&&Array.IndexOf(stockPalette,pilot.dealerPaint)>=0)stockCar.paint=pilot.dealerPaint;
            DisplayStock(stockCar);
        }
        void DisplayStock(Setup stockCar,int direction=0){
            Exchange(stockCar.car,direction);
            catalogueCar=stockCar;
            ShowPreview(stockCar);
            RotateStand();
            RememberStock();
        }
        void RememberStock(){
            pilot.dealerModel=Model.All[catalogueCar.car].file;
            pilot.dealerFilter=ShelfKey(showroomShelf);
            pilot.dealerPaint=catalogueCar.paint;
        }
        void ResumeSalon(){
            int id=BookmarkModel(pilot.salonModel,catalogueCar.car);
            int group=Array.IndexOf(Edition.Groups,pilot.salonGroup);
            if(group<0)group=Math.Max(0,Array.IndexOf(Edition.Groups,Coachbuilder.Collection(id)));
            EnterCollection(group,id);
        }
        void RestoreTestModel(){
            if(InSalon)ShowEdition(catalogueCar.car);
            else DisplayStock(catalogueCar);
        }

        // A race entry is a tentative row (including second and later VINs).
        // Browsing, examining the car and using the index must never select
        // that row in the player's garage. The regular garage remains instant.
        const int EntryRail=7; // Back, two tabs, overview, orbit, cancel, confirm
        int entryRow=-1,entryFocus,previousCollection;
        Page entryFrom;
        bool ChoosingEntry=>entryRow>=0;
        bool ChoosingCup=>ChoosingEntry&&entryFrom==Page.Cup;
        int GarageRow=>ChoosingEntry?entryRow:pilot.Parked;
        bool EligibleRow(int row){
            int id=pilot.ChassisOf(row);
            return (!Model.All[id].TunerOnly||pilot.Owned(row))&&(!ChoosingCup||pilot.tour.Group.Allows(id));
        }
        void OpenEntryGarage(){
            if(drivePlan!=null||page!=Page.Races&&page!=Page.Career&&(page!=Page.Cup||CupFixed))return;
            entryFrom=page;entryFocus=selected;previousCollection=collectionMode;
            entryRow=page==Page.Cup?pilot.Row(cupCar,cupVin):pilot.Parked;
            // Show the entire eligible field, including available loan cars.
            collectionMode=1;railStart=-1;displayIndex=entryRow;
            PreviewEntry(entryRow);
            Change(Page.Garage,EntryRail);
        }
        void PreviewEntry(int row){
            entryRow=row;
            ShowPreview(pilot.garage[row*3+pilot.slots[row]].Copy());
            RotateStand();
        }
        void CloseEntryGarage(bool use){
            if(!ChoosingEntry)return;
            if(use){
                int id=pilot.ChassisOf(entryRow),vin=pilot.Serial(entryRow);
                if(ChoosingCup){
                    if(CupFixed||!EligibleRow(entryRow)){Notice("当前车辆不符合参赛条件");return;}
                    // Championship registration stays provisional until the
                    // grid is accepted. Never change the everyday road car.
                    cupCar=id;cupVin=vin;cupBuild=null;entryStamp=interfaceClock;
                }else if(entryRow!=pilot.Parked){
                    int previous=pilot.car,serial=pilot.vin;
                    pilot.Select(id,vin);
                    if(!pilot.Save()){
                        pilot.Select(previous,serial);
                        Notice(Pilot.ProfileNotice??"选车未保存，请重试",4);return;
                    }
                }
            }
            entryRow=-1;railStart=displayIndex=-1;aheadStep=0;collectionMode=previousCollection;
            Refresh();
            Change(entryFrom,entryFocus);
        }
        bool EntryShortcut(){
            if(!ChoosingEntry||caseOpen||inputEntry==Time.frameCount)return false;
            if(!controls.pause&&!controls.spacePressed&&!(controls.accept&&RailFocus))return false;
            sound.Cue(ClubCue.Confirm);music?.Cue();
            CloseEntryGarage(true);
            return true;
        }
    }
}
