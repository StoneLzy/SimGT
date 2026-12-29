using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        StockShelf showroomShelf=ShowroomCatalogue.all;
        int directoryMode,directoryRegion,returnShelf;
        float directoryStamp;
        Texture2D marqueSheet,ixBadge;
        // Photographed badges from our actual cars. Chevrolet and Ford use
        // the individual Corvette and Mustang fittings beside those cars.
        static int MarqueOf(string maker)=>maker switch{
            "HONDA"=>0,"LEXUS"=>1,"NISSAN"=>2,"SUZUKI"=>3,
            "TOYOTA"=>4,"AUDI"=>5,"MERCEDES-AMG"=>6,"LAMBORGHINI"=>7,
            "CHEVROLET"=>8,"FERRARI"=>9,"LOTUS"=>10,"ABARTH"=>11,
            "BMW"=>12,"PORSCHE"=>13,"FORD"=>14,"MASERATI"=>15,
            "MITSUBISHI"=>16,_=>-1
        };
        void CarBadge(int cell,float x,float y,float size,Color tint){
            if(cell<0||tint.a*opacity<.001f)return;
            Texture2D atlas;
            Rect uv;
            if(cell==16){
                // The three diamonds occupy the upper left of the IX MR
                // parts sheet. The mesh UVs reverse the vertical direction.
                if(!ixBadge)ixBadge=Resources.Load<Texture2D>("CarMaps/Evo9_17");
                atlas=ixBadge;
                uv=new Rect(2/512f,1-5/512f,410/512f,-360/512f);
            }else{
                if(!marqueSheet)marqueSheet=Motif("Marques");
                atlas=marqueSheet;
                uv=new Rect(cell%4*.25f,.75f-cell/4*.25f,.25f,.25f);
            }
            if(!atlas)return;
            float height=size*Mathf.Abs(uv.height/uv.width);
            Photo(atlas,x-.5f*size,y-.5f*height,size,height,tint,uv:uv);
        }
        bool DirectoryOpen=>page==Page.Dealer&&directoryMode!=0;
        void DirectoryPage(int mode,int zone=-1,bool tiles=false){
            if(mode>0&&directoryMode==0)returnShelf=mode==1?2:3;
            directoryMode=mode;
            directoryRegion=zone>=0?zone:showroomShelf.region>=0?showroomShelf.region:
                ShowroomCatalogue.RegionOf(catalogueCar.car);
            var list=mode==2?ShowroomCatalogue.classes:ShowroomCatalogue.brands[directoryRegion];
            int position=Array.IndexOf(list,showroomShelf);
            int offset=mode==1?6:3;
            int focus=tiles?offset+Mathf.Max(0,position):mode==1?3+directoryRegion:
                offset+Mathf.Max(1,position);
            directoryStamp=interfaceClock;
            Change(Page.Dealer,mode==0?Mathf.Max(1,returnShelf):focus);
            railStart=-1;
        }
        void ApplyShelf(StockShelf shelf){
            showroomShelf=shelf;
            returnShelf=shelf==ShowroomCatalogue.all?1:shelf.byClass?3:2;
            if(!shelf.Includes(catalogueCar.car))PreviewStock(shelf.featured,1);
            else RememberStock();
            DirectoryPage(0);
        }
        void NavigateDealer(){
            if(InSalon&&controls.recover){EnterCollection(tunerGroup+1);return;}
            if(controls.recover){
                DirectoryPage(DirectoryOpen?0:showroomShelf.byClass?2:1);return;
            }
            if(!(controls.prev||controls.next))return;
            int d=controls.next?1:-1;
            if(!DirectoryOpen&&RailFocus){BrowseStock(d);return;}
            sound.Cue(ClubCue.Move);
            if(InSalon){EnterCollection(tunerGroup+d);return;}
            if(DirectoryOpen){
                // Inside the catalogue its brand/class tabs remain accessible
                // while only the highlighted continent strip changes region.
                if(directoryMode==1&&selected>=3&&selected<=5){
                    DirectoryPage(1,Roll(directoryRegion,d,3));return;
                }
                DirectoryPage(directoryMode==1?2:1,directoryRegion);
                selected=directoryMode;return;
            }
            int tab=Roll(showroomShelf==ShowroomCatalogue.all?0:showroomShelf.byClass?2:1,d,3);
            if(tab==0){ApplyShelf(ShowroomCatalogue.all);return;}
            DirectoryPage(tab);
            selected=tab;
        }
        void ShelfSelector(){
            Panel(65,114,458,58,14,Snow(.066f));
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
                Type(area+"     /     "+showroomShelf.title,510,17,572,53,22,pearl,Face.Medium);
            }
        }
        void DealerDirectory(){
            bool classMode=directoryMode==2;
            var list=classMode?ShowroomCatalogue.classes:ShowroomCatalogue.brands[directoryRegion];
            float age=interfaceClock-directoryStamp;
            float a=EaseOut(age/.242f);
            Dark(.46f+.24f*a);
            Image(fadeRight,-edgeX,-edgeY,1584+edgeX,1080+2*edgeY,A(carbon,.923f));
            Image(fadeUp,-edgeX,472,1920+2*edgeX,608+edgeY,A(carbon,.977f));
            Chrome("汽车展厅");
            if(!DirectoryOpen)return;
            CreditLine(1532,24);
            Panel(747,17,425,57,14,Snow(.065f));
            if(Tab(748,17,211,57,"按品牌",!classMode,21)){
                if(classMode)DirectoryPage(1);return;
            }
            if(Tab(959,17,212,57,"按组别",classMode,21)){
                if(!classMode)DirectoryPage(2);return;
            }
            float x=81;
            Timing(classMode?"VEHICLE  CLASSES":"BRAND  DIRECTORY",x+2,137,411,40,18,cloud);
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
                    Panel(l,top,296,122,15,current?porcelain:Snow(.078f+.109f*u));
                    if(hot)Rim(l-3,top-3,302,128,18,Snow(.82f),2.05f);
                    DisplayCN(ShowroomCatalogue.regions[i],l+26,top+13,142,58,30,current?carbon:frost);
                    Timing(ShowroomCatalogue.zone[i],l+147,top+24,122,36,16,current?slate:cloud,Align.R);
                    Type((region.Length-1)+" 个品牌     ·     "+region[0].cars.Length+" 款车型",l+27,top+67,246,35,18,current?enamel:pearl);
                    if(tap){
                        DirectoryPage(1,i,true);return;
                    }
                }
            }
            Box(82,332,1756,1.26f,Snow(.22f));
            // Maximum three rows. The 13th European tile used to cover Back.
            int cols=classMode||list.Length<=3||list.Length==9?3:Mathf.Max(4,(list.Length+2)/3);
            int rows=(list.Length+cols-1)/cols;
            float width=(1760f-18*(cols-1))/cols;
            float h=rows==1?362:rows==2?286:191;
            for(int i=0;i<list.Length;i++){
                StockShelf shelf=list[i];
                int row=i/cols,col=i%cols;
                float u=82+(width+18)*col,v=369+(h+16)*row;
                bool tap=Hit(new Rect(u,v,width,h),out bool hot);
                float focus=Hover(hot,tap);
                float k=EaseOut((age-.026f*row-.025f*col)/.304f);
                float keep=opacity;opacity*=k;
                float y=v+(1-k)*24-focus*4;
                bool active=shelf==showroomShelf;
                float lit=active?1:focus;
                Color paper=Color.Lerp(A(enamel,.931f),porcelain,lit);
                Color dark=Color.Lerp(frost,carbon,lit),quiet=Color.Lerp(cloud,enamel,lit);
                Panel(u,y,width,h,16,paper);
                Rounded(fadeDown,u,y,width,h,16,Snow(.043f*(1-lit)));
                Rim(u,y,width,h,16,Snow(.113f+.62f*focus),1.35f);
                bool wide=h>220;
                int badge=classMode||i==0?-1:MarqueOf(shelf.title);
                float tw=Mathf.Min(width*(badge>=0?.578f:.748f),(h-71)*2.33f)*(1+.064f*focus);
                float jy=y+(h-tw*.395833f)*.51f-focus*4;
                if(badge>=0){
                    float side=Mathf.Min(width*.302f,h*.55f);
                    CarBadge(badge,u+width*.202f,y+h*.51f,side*(.93f+.07f*k),dark);
                }
                ModelPhoto(shelf.featured,u+width*(badge>=0?.645f:.5f)-tw*.5f,jy,tw,Snow(1));
                if(classMode||i==0){
                    DisplayCN(shelf.title,u+22,y+9,width-121,46,wide?26:22,dark);
                    Timing(shelf.subtitle,u+22,y+h-47,width-84,39,16.4f,quiet);
                }else{
                    Title(shelf.title,u+22,y+9,width-108,46,FitLabel(shelf.title,wide?26:22,width-110,Face.Headline),dark);
                    Flag(shelf.country,u+23,y+h-35,17);
                    Word(shelf.subtitle,u+58,y+h-40,18,quiet);
                }
                Type(shelf.cars.Length+" 款",u+width-113,y+11,90,41,18.5f,quiet,Face.CN,Align.R);
                if(active)LocationGlyph(44,u+width-66,y+h-28,23,stationRed);
                LocationGlyph(33,u+width-36+focus*3,y+h-28,24,quiet);
                opacity=keep;
                if(tap){ApplyShelf(shelf);return;}
            }
            KeyHint(291,1013,controls.withPad?"LB RB":"Q  E",!classMode&&selected>=3&&selected<=5?"切换地区":"切换筛选",82);
            KeyHint(530,1013,controls.withPad?"X":"R","返回展厅",52);
            Foot();
        }
    }
}
