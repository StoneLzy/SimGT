using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        StockShelf showroomShelf=ShowroomCatalogue.all;
        int directoryMode,directoryRegion;
        float directoryStamp;
        bool DirectoryOpen=>page==Page.Dealer&&directoryMode!=0;
        void DirectoryPage(int mode,int zone=-1,bool tiles=false){
            directoryMode=mode;
            directoryRegion=zone>=0?zone:showroomShelf.region>=0?showroomShelf.region:
                ShowroomCatalogue.RegionOf(catalogueCar.car);
            var list=mode==2?ShowroomCatalogue.classes:ShowroomCatalogue.brands[directoryRegion];
            int position=Array.IndexOf(list,showroomShelf);
            int offset=mode==1?6:3;
            int focus=tiles?offset+Mathf.Max(0,position):mode==1?3+directoryRegion:
                offset+Mathf.Max(1,position);
            directoryStamp=interfaceClock;
            Change(Page.Dealer,mode==0?showroomShelf==ShowroomCatalogue.all?1:showroomShelf.byClass?3:2:focus);
            railStart=-1;
        }
        void ApplyShelf(StockShelf shelf){
            showroomShelf=shelf;
            if(!shelf.Includes(catalogueCar.car))PreviewStock(shelf.featured,1);
            DirectoryPage(0);
        }
        void NavigateDealer(){
            if(controls.recover){
                DirectoryPage(DirectoryOpen?0:showroomShelf.byClass?2:1);return;
            }
            if(!(controls.prev||controls.next))return;
            int d=controls.next?1:-1;
            if(directoryMode==1)DirectoryPage(1,Roll(directoryRegion,d,3),true);
            else if(directoryMode==2){
                selected=3+Roll(Math.Max(0,selected-3),d,ShowroomCatalogue.classes.Length);
                keyboard=true;sound.Cue(432);
            }else BrowseStock(d);
        }
        void ShelfSelector(){
            Panel(65,114,458,58,29,Shade(.462f));
            if(Tab(66,115,147,56,"全部车型",showroomShelf==ShowroomCatalogue.all,20)){
                if(showroomShelf!=ShowroomCatalogue.all)ApplyShelf(ShowroomCatalogue.all);
                return;
            }
            if(Tab(213,115,151,56,"按品牌",showroomShelf.region>=0,20)){
                DirectoryPage(1);return;
            }
            if(Tab(364,115,158,56,"按组别",showroomShelf.byClass,20)){
                DirectoryPage(2);return;
            }
            if(showroomShelf!=ShowroomCatalogue.all){
                Box(478,32,1.3f,24,Snow(.29f));
                string area=showroomShelf.byClass?"组别":ShowroomCatalogue.regions[showroomShelf.region];
                Type(area+"     /     "+showroomShelf.title,510,17,572,53,22,honey,Face.Medium);
            }
        }
        void DealerDirectory(){
            bool classMode=directoryMode==2;
            var list=classMode?ShowroomCatalogue.classes:ShowroomCatalogue.brands[directoryRegion];
            float age=interfaceClock-directoryStamp;
            float a=EaseOut(age/.242f);
            Dark(.43f+.2f*a);
            Image(fadeRight,-edgeX,-edgeY,1584+edgeX,1080+2*edgeY,A(nightInk,.969f));
            Image(fadeUp,-edgeX,472,1920+2*edgeX,608+edgeY,A(nightInk,.918f));
            Chrome("汽车展厅");
            if(!DirectoryOpen)return;
            CreditLine(1532,24);
            Pill(747,17,425,57,Shade(.45f));
            if(Tab(748,17,211,57,"经销商",!classMode,21)){
                if(classMode)DirectoryPage(1);return;
            }
            if(Tab(959,17,212,57,"车辆组别",classMode,21)){
                if(!classMode)DirectoryPage(2);return;
            }
            float x=81;
            Timing(classMode?"VEHICLE  CLASSES":"BRAND  DIRECTORY",x+2,137,411,40,18,honey);
            DisplayCN(classMode?"按组别选车":"按品牌选车",x-2,181,614,86,51,porcelain);
            if(classMode){
                Type("经典车收录 1999 年及以前的车型",x+3,267,760,45,20,mistGrey);
            }else{
                Type("可按地区或单个品牌查看在售车型",x+3,267,702,45,20,mistGrey);
                for(int i=0;i<3;i++){
                    float top=141;
                    float l=910+310*i;
                    var region=ShowroomCatalogue.brands[i];
                    bool tap=Hit(new Rect(l,top,296,122),out bool hot);
                    float u=Hover(hot,tap);
                    bool current=i==directoryRegion;
                    Panel(l,top,296,122,23,current?porcelain:Snow(.107f+.105f*u));
                    if(hot)Rim(l-3,top-3,302,128,25,honey,2.75f);
                    DisplayCN(ShowroomCatalogue.regions[i],l+26,top+13,142,58,30,current?carbon:frost);
                    Timing(ShowroomCatalogue.zone[i],l+147,top+24,122,36,16,current?slate:cloud,Align.R);
                    Type((region.Length-1)+" 个品牌     ·     "+region[0].cars.Length+" 款车型",l+27,top+67,246,35,18,current?enamel:pearl);
                    if(tap){
                        DirectoryPage(1,i,true);return;
                    }
                }
            }
            Box(82,332,1756,1.26f,Snow(.22f));
            int cols=classMode||list.Length<=3?3:4;
            float width=(1760f-18*(cols-1))/cols;
            float h=classMode||list.Length<=3?286:list.Length<=8?274:191;
            for(int i=0;i<list.Length;i++){
                StockShelf shelf=list[i];
                int row=i/cols,col=i%cols;
                float u=82+(width+18)*col,v=369+(h+16)*row;
                bool tap=Hit(new Rect(u,v,width,h),out bool hot);
                float focus=Hover(hot,tap);
                float k=EaseOut((age-.026f*row-.025f*col)/.304f);
                float keep=opacity;opacity*=k;
                float y=v+(1-k)*24-focus*4;
                Color chip=Color.Lerp(A(smokeBlue,.894f),VFX.Hex(0x385168),focus);
                Panel(u,y,width,h,26,chip);
                Rounded(fadeDown,u,y,width,h,26,Snow(.084f+.086f*focus));
                Rim(u,y,width,h,26,Snow(.137f+.827f*focus),1.52f+focus*.913f);
                bool wide=h>220;
                float tw=Mathf.Min(width*.72f,(wide?h-97:h-67)*2.47f)*(1+.074f*focus);
                float jy=y+(wide?62:42)-focus*6;
                ModelPhoto(shelf.featured,u+(width-tw)*.5f,jy,tw,Snow(.95f+.05f*focus));
                if(classMode||i==0){
                    DisplayCN(shelf.title,u+22,y+12,width-166,46,wide?26:23,frost);
                    Timing(shelf.subtitle,u+23,y+h-47,width-84,39,16.4f,ice);
                }else{
                    Title(shelf.title,u+23,y+10,width-155,46,FitLabel(shelf.title,wide?26:23,width-155,Face.Headline),frost);
                    Flag(shelf.country,u+24,y+h-35,17);
                    Word(shelf.subtitle,u+59,y+h-40,18,mistGrey);
                }
                Type(shelf.cars.Length+" 款",u+width-136,y+12,107,41,18.6f,mistGrey,Face.CN,Align.R);
                if(shelf==showroomShelf)Stamp("Tick",u+width-76,y+h-27,21,honey);
                Angle(u+width-33+focus*3,y+h-27,13,1,Color.Lerp(cloud,honey,focus),2.15f);
                opacity=keep;
                if(tap){ApplyShelf(shelf);return;}
            }
            KeyHint(291,1013,controls.withPad?"LB RB":"Q  E",classMode?"切换组别":"切换地区",82);
            Foot();
        }
    }
}
