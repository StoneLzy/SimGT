using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator CoachChecks(){
            if(!Pilot.Trial)yield break;
            pilot.credits=2000000;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rotate=false;
            int test=Model.All.Length>40?40:2;
            ChangeCar(test);Change(Page.Parts);ChangePart(10);
            var origin=bench.Edit.Copy();
            var pair=BuildBook.For(Current.file);
            var first=pair.one.Assemble(test);var last=pair.two.Assemble(test);
            Verify(!WorkshopSession.Same(first,last),"two recipes");
            yield return Expose("Coach-00-club",63);
            bench.Set(first);
            yield return Expose("Coach-01-fitted",40);
            bench.Undo();Verify(WorkshopSession.Same(origin,bench.Edit),"recipe undo");
            ChangePart(9);geometryPage=0;
            yield return Expose("Coach-02-stock",46);
            var wide=first.Copy();wide.rims=2;wide.SelectArches(3);wide.SelectStrut(2);
            wide.camberF=31;wide.camberR=37;wide.ride=-64;wide.paint=18;wide.enamel=0;
            wide.finish=1;wide.bonnet=0;wide.stripes=0;
            wide.alloy=0xbb8f50+1;wide.caliper=0xa81009+1;
            wide.NormaliseBody();bench.Set(wide);
            yield return Expose("Coach-03-wide",22);
            geometryPage=1;yield return Expose("Coach-04-width",17);
            Verify(spec.fit.width>Current.width&&spec.fit.trackF>Current.trackF,"physical body kit");
            Verify(Mathf.Abs(Vector3.Distance(display.hubs[0].position,display.hubs[1].position)-spec.fit.trackF)<.002f,
                "visual and physical front track");
            geometryPage=2;yield return Expose("Coach-05-slant",17);
            director.azimuth=10;
            yield return Expose("Coach-06-nose",50);
            ChangePart(6);OpenSwatches(0);
            var custom=wide.Copy();custom.enamel=0x174051+1;custom.bonnet=0x232525+1;
            custom.canopy=0x101115+1;custom.flake=65;custom.clear=4;
            bench.Set(custom);
            yield return Expose("Coach-07-tint",55);
            Verify(Finishes.RGB(spec.setup,0)==0x174051,"sRGB override");
            ChangePart(7);OpenMarks(custom);
            yield return Expose("Coach-08-add",28);
            var band=Mark.New(0,Stencil.Band,37,0xf4bc57);band.w=940;band.h=61;band.y=-268;custom.AddMark(band);
            var line=Mark.New(0,Stencil.Band,37,0xe5e6ce);line.w=936;line.h=13;line.y=-223;custom.AddMark(line);
            var roof=Mark.New(2,Stencil.Band,37,0xf4bc57);roof.w=102;roof.h=977;roof.x=131;custom.AddMark(roof);
            var label=Mark.New(0,Stencil.Type,37,0xfff8c4);label.text="CLUB 27";label.y=-170;label.w=197;label.h=116;
            custom.AddMark(label);
            var plate=Mark.New(0,Stencil.Plate,37,0xecf2ed);plate.x=68;plate.y=-11;plate.h=219;plate.w=73;custom.AddMark(plate);
            bench.Set(custom);OpenMarks(custom);
            yield return Expose("Coach-09-port",31);
            Verify(bench.Edit.Layers==5&&spec.setup.Layers==5,"studio uses layer stack");
            var dupe=custom.Copy();dupe.marks[0].rgb=0x00ff00;
            Verify(custom.marks[0].rgb==0xf4bc57,"copy has independent layers");
            bench.Duplicate(1);bench.Set(dupe);bench.Undo();
            Verify(WorkshopSession.Same(bench.Edit,custom),"layer undo");
            bench.Switch(0);
            markTool=1;
            yield return Expose("Coach-10-stack",17);
            SelectMark(bench.Edit,2);
            yield return Expose("Coach-11-plan",29);
            DeskChange(Desk.None);director.azimuth=81;
            yield return Expose("Coach-12-right",56);
            director.azimuth=36;
            yield return Expose("Coach-13-beauty",55);
            FileStyle(0,custom);DeskChange(Desk.Library);
            yield return Expose("Coach-14-library",36);
            Verify(StoreWork(),"workshop save succeeded");
            var copy=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));copy.Validate();
            Verify(WorkshopSession.Same(copy.Tune,custom)&&copy.designs[0].design.SameDesign(custom),"layers persisted");
            CloseWorkshop();yield return WaitFrames(15);
            pilot.plan=new WeekendPlan{course=0,sky=Sky.Day,grid=3,laps=1};
            StartWeekend(true);yield return WaitPage(Page.Run);
            inspectionDt=.15f;while(!started||race.time<2.1f)yield return null;
            Verify(Machine.spec.setup.SameBody(custom)&&Machine.spec.setup.SameDesign(custom),"race uses body and livery");
            Verify(Mathf.Abs(Machine.wheels[0].width-Machine.spec.fit.widthF)<.0001f,"race front patch width");
            yield return Expose("Coach-15-track",3);
            Change(Page.Pause);yield return ReturnToClub();
        }
        IEnumerator AllCoachChecks(){
            if(!Pilot.Trial)yield break;
            pilot.credits=40000000;pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rotate=false;
            for(int i=0;i<Model.All.Length;i++){
                ChangeCar(i);Change(Page.Parts);ChangePart(10);
                var both=BuildBook.For(Current.file);
                for(int k=0;k<2;k++){
                    var t=(k==0?both.one:both.two).Assemble(i);
                    bench.Set(t);
                    var p=new Spec(t);
                    Verify(p.PP>0&&!float.IsInfinity(p.PP)&&!WorkshopSession.Same(Setup.Factory(i),t),"build "+i+"-"+k);
                    director.azimuth=k==0?45:128;
                    director.elevation=k==0?10:6;
                    director.Studio(display,.177f,0,false,false);
                    yield return Expose("Build-"+i.ToString("D2")+"-"+k,18);
                    Verify(spec.setup.SameBody(t)&&spec.setup.SameDesign(t),"gallery match "+i+"-"+k);
                }
                CloseWorkshop();yield return WaitFrames(2);
            }
        }
    }
}
