using System;
using System.IO;
using SimGT;
internal static class TunerTest {
    static void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
    internal static int Run(Road road,int initial,string key){
        string dir=Environment.GetEnvironmentVariable("NX_DRIVER_DIR");
        Check(!string.IsNullOrWhiteSpace(dir)&&!Directory.Exists(dir),"Fresh isolated profile required");
        bool attack=key.EndsWith(":attack");string file=attack?key.Split(':')[0]:key;
        int id=Array.FindIndex(Model.All,m=>m.file==file);
        Check(id>=0,"Original model not found");
        var offer=Edition.For(id,!attack&&file!="Evo9Wide",attack);
        Check(offer!=null,"Original edition unavailable");
        var b=new DriverBook(initial);
        // Test-only allowance, not a change to actual game prices.
        typeof(DriverBook).GetProperty("Balance",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
            .GetSetMethod(true).Invoke(b,new object[]{500000L});
        long initialFunds=b.Balance;
        Check(!b.Licensed(offer)&&!b.CanKit(offer),"Fresh entitlement");
        int whole=b.Quote(offer,true),kit=b.Quote(offer,false);
        Check(whole==ShowroomStock.Price(id)+offer.kit&&kit==offer.kit,"Desktop quote");
        Check(!b.PurchaseEdition(offer,true,whole+1)&&b.Balance==initialFunds,"Stale quote");
        Check(!b.PurchaseEdition(offer,false,kit),"Kit without owned car");
        Check(b.PurchaseEdition(offer,true,whole)&&b.Balance==initialFunds-whole&&b.Selected==id&&b.Copies(id)==1&&
            b.Vin==0&&b.Slot==0&&b.Licensed(offer)&&WorkshopSession.Same(b.Tune,offer.build),"Prepared first delivery");
        var saved=new DriverBook(initial);
        Check(saved.Selected==id&&saved.Vin==0&&saved.Balance==b.Balance&&saved.Licensed(offer)&&
            saved.Tune.Layers==offer.build.Layers&&WorkshopSession.Same(saved.Tune,offer.build),"Full original tune/livery reload");
        Check((saved.Tyres&(1<<offer.build.tyre))!=0,"Edition tyre entitlement");
        var testRun=new Weekend(road,id,false,1,1,saved.Tune,saved.Tyres).Run;
        for(int i=0;i<240;i++)testRun.StepOnce(default);
        Check(testRun.ticks==240&&WorkshopSession.Same(testRun.player.car.spec.setup,offer.build),"Installed edition in 240Hz session");
        int stockOnly=saved.Quote(offer,true);Check(stockOnly==ShowroomStock.Price(id),"No repeat kit charge");
        var first=saved.Tune.Copy();
        Check(saved.PurchaseEdition(offer,true,stockOnly)&&saved.Vin==1&&saved.Copies(id)==2&&saved.Balance==initialFunds-whole-stockOnly,"Duplicate delivery");
        var second=saved.OpenWorkshop();var edit=second.Edit.Copy();edit.number=(edit.number+1)%100;
        var mark=Mark.New(0,Stencil.Type,edit.number,0x9ac4ff);mark.text="VIN2";Check(edit.AddMark(mark),"New mark");
        second.Set(edit);Check(second.Store(),"Independent second VIN edit");
        saved.Next(id);
        Check(saved.Vin==0&&WorkshopSession.Same(saved.Tune,first),"Original VIN/livery untouched");
        saved.Next(id);saved.Checkpoint();
        var again=new DriverBook(initial);
        Check(again.Vin==1&&WorkshopSession.Same(again.Tune,edit)&&again.Tune.marks[^1].text=="VIN2","Second VIN design reload");
        int curr=(int)typeof(DriverBook).GetField("current",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(again);
        string block=Path.Combine(dir,$"driver-{1-curr}.zst");
        bool existed=File.Exists(block);if(existed)File.Move(block,block+".old");Directory.CreateDirectory(block);
        long bank=again.Balance;var before=again.Tune.Copy();
        Check(!again.PurchaseEdition(offer,false,0)&&again.State==3&&again.Balance==bank&&WorkshopSession.Same(again.Tune,before),"Tuner journal rollback");
        Directory.Delete(block);if(existed)File.Move(block+".old",block);
        Check(again.PurchaseEdition(offer,false,0)&&again.Balance==bank&&WorkshopSession.Same(again.Tune,before),"Restore and kit-only no overwrite");
        Console.WriteLine($"TUNER {key} stock={stockOnly} kit={kit} PP={offer.spec.PP:F2} tyre={offer.build.tyre} marks={offer.build.Layers} VINs={again.Copies(id)}");
        return 0;
    }
}
