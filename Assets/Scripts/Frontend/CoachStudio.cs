using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] BodyStages={"原厂","小宽体","运动宽体","赛道宽体"};
        static readonly string[] RideStages={"原厂支柱","绞牙避震","短行程低趴"};
        static readonly string[] AxlePage={"车高","轮距","外倾"};
        int geometryPage;
        bool keepInk,keepTyre;
        static string Millis(float m)=>(1000*m).ToString("F0")+" mm";
        static string GainMM(float m)=>(1000*m).ToString("+0;-0;0")+" mm";
        void BodyPanel(Setup a){
            SectionTitle("轮拱与翼子板","WIDE BODY",236);
            int body=Choices(Bed-3,280,SpaceWork+6,49,BodyStages,a.arches,out int highlight);
            if(body>=0&&body!=a.arches)a.SelectArches(body);
            else if(highlight>=0&&highlight!=a.arches){
                suggestion=a.Copy();suggestion.SelectArches(highlight);
            }
            SectionTitle("悬挂套件","RIDE HEIGHT",344);
            int kit=Choices(Bed-3,389,SpaceWork+6,49,RideStages,a.strut,out int seen);
            if(kit>=0&&kit!=a.strut)a.SelectStrut(kit);
            else if(seen>=0&&seen!=a.strut){
                suggestion=a.Copy();suggestion.SelectStrut(seen);
            }
            for(int i=0;i<3;i++){
                if(Tab(Bed+i*201,450,200,50,AxlePage[i],i==geometryPage,19))geometryPage=i;
            }
            int y=514;
            if(geometryPage==0){
                Dial(ref a.ride,"前轴高度",y,a.MinRide,a.MaxRide," mm");
                int rear=a.RearRide;
                if(Dial(ref rear,"后轴高度",y+56,Math.Max(a.MinRide,a.ride-18),Math.Min(a.MaxRide,a.ride+18)," mm"))
                    a.rearHeight=rear-a.ride;
                var fit=new BodyFit(suggestion??a);
                GalleryDatum(Bed+2,647,"前压缩行程",(1000*fit.bumpF).ToString("F0"),"mm",1);
                GalleryDatum(Bed+213,647,"后压缩行程",(1000*fit.bumpR).ToString("F0"),"mm",1);
                GalleryDatum(Bed+423,647,"前后高差",((suggestion??a).RearRide-(suggestion??a).ride).ToString("+0;-0;0"),"mm",1);
                bool tight=Math.Min(fit.bumpF,fit.bumpR)<.035f;
                Word(tight?"行程偏短，重刹或碾过高路肩时更容易碰到缓冲块。":"降低车身能降低重心，也会减少压缩行程。前后高度联动。",Bed,754,17,tight?honey:cloud);
            }else if(geometryPage==1){
                Range(Bed-9,y,SpaceWork+17,49,"前胎宽度",ref a.sectionF,0,a.MaxSection(true)," mm",5,
                    Millis(Current.widthF+.001f*a.sectionF),a.arches>0);
                Range(Bed-9,y+50,SpaceWork+17,49,"后胎宽度",ref a.sectionR,0,a.MaxSection(false)," mm",5,
                    Millis(Current.widthR+.001f*a.sectionR),a.arches>0);
                Dial(ref a.seatF,"前轮外移微调",y+100,a.MinSeat(true),a.MaxSeat(true)," mm",null,a.arches>0,49);
                Dial(ref a.seatR,"后轮外移微调",y+150,a.MinSeat(false),a.MaxSeat(false)," mm",null,a.arches>0,49);
                Word(a.arches==0?"先选择宽体，轮距和可用胎宽会随翼子板一起更新。":"正值朝向轮眉。宽胎提高干地抓地力，积水时更容易滑水。",Bed,749,17.3f,cloud);
            }else{
                Dial(ref a.camberF,"前外倾角",y,0,a.MaxCamber,"",(-a.camberF*.1f).ToString("0.0")+"°");
                Dial(ref a.camberR,"后外倾角",y+54,0,a.MaxCamber,"",(-a.camberR*.1f).ToString("0.0")+"°");
                Dial(ref a.toeF,"前束角",y+108,-30,30,"",(a.toeF*.01f).ToString("+0.00;-0.00;0.00")+"°");
                Dial(ref a.toeR,"后束角",y+162,-30,30,"",(a.toeR*.01f).ToString("+0.00;-0.00;0.00")+"°");
                Word("过大的负外倾会减少直线接地，制动和出弯牵引也会受影响。",Bed,757,17.4f,cloud);
            }
            a.NormaliseBody();
            if(Button(Bed,819,279,51,"恢复原厂车身",false,true,19)){
                a.SelectArches(0);a.SelectStrut(0);suggestion=null;
            }
            if(Button(361,819,312,51,"查看悬挂调校",false,true,19))ChangePart(2);
        }
        void BodyData(Spec view,Spec saved){
            float x=780;
            var f=view.fit;
            void Pair(string label,float actual,float previous,int slot){
                float y=803+slot*48;
                Type(label,x,y,104,38,18,cloud);
                Timing(Millis(actual),x+118,y,157,38,23,frost);
                Timing(GainMM(actual-previous),x+272,y,137,38,20,actual>previous?ice:actual<previous?honey:slate,Align.R);
            }
            Pair("车身宽度",f.width,saved.fit.width,0);
            Pair("前轮距",f.trackF,saved.fit.trackF,1);
            Pair("后轮距",f.trackR,saved.fit.trackR,2);
        }
        int bookCar=-1,bookTyre=-1;
        bool bookPaint;
        Setup bookOriginal;
        readonly Spec[] recommendations=new Spec[2];
        void UpdateBook(Setup source){
            int tyre=keepTyre?source.tyre:-1;
            if(bookCar==source.car&&bookTyre==tyre&&bookPaint==keepInk&&(!keepInk||
                source.SameDesign(bookOriginal)&&source.paint==bookOriginal.paint&&source.accent==bookOriginal.accent&&
                source.number==bookOriginal.number&&source.finish==bookOriginal.finish&&source.stripes==bookOriginal.stripes&&
                source.rimPaint==bookOriginal.rimPaint))return;
            bookCar=source.car;bookTyre=tyre;bookPaint=keepInk;
            bookOriginal=source.Copy();
            var builds=BuildBook.For(Current.file);
            for(int i=0;i<2;i++){
                var target=(i==0?builds.one:builds.two).Assemble(source.car);
                if(keepInk)target.ApplyDesign(source);
                if(keepTyre)target.tyre=source.tyre;
                recommendations[i]=new Spec(target);
            }
        }
        void RecipeCard(int i,Suggestion idea,ref Setup source,float y){
            var candidate=recommendations[i];var a=candidate.setup;
            bool installed=WorkshopSession.Same(source,a);
            bool choose=Hit(new Rect(Bed,y,SpaceWork,181),out bool over);
            float k=Hover(over,choose);
            var paint=VFX.Hex(Finishes.RGB(a,0));
            var second=VFX.Hex(Finishes.RGB(a,1));
            Panel(Bed,y,SpaceWork,181,22,Color.Lerp(enamel,VFX.Hex(0x2c3d4d),k+.39f*(installed?1:0)));
            Rounded(fadeRight,Bed,y,SpaceWork,181,22,A(paint,.153f));
            Rim(Bed,y,SpaceWork,181,22,installed?honey:Snow(.147f+k*.43f),1.27f);
            float x=Bed+22;
            Letter((i==0?"01":"02")+"     /     "+idea.use.ToString().ToUpperInvariant(),x,y+12,330,22,15,honey);
            DisplayCN(idea.name,x,y+37,375,44,25,porcelain);
            Letter(candidate.PP.ToString("F2")+"   PP",x+351,y+34,203,45,24,frost,Align.R);
            Dot(Bed+SpaceWork-36,y+23,10,paint);Rim(Bed+SpaceWork-46,y+13,20,20,10,Snow(.56f));
            Dot(Bed+SpaceWork-59,y+23,8,second);
            Type(idea.description,x,y+80,555,33,FitLabel(idea.description,17,548,Face.CN),mistGrey,Face.CN);
            Box(x,y+122,555,1,Snow(.14f));
            string brief=candidate.hp.ToString("F0")+" PS   /   "+BodyStages[a.arches]+"   /   "+a.ride.ToString("+0;-0;0")+" mm   /   "+Tyres[a.tyre];
            Type(brief,x,y+131,448,36,FitLabel(brief,17,440,Face.CN),pearl,Face.CN);
            Type(installed?"已试装":"试装",x+453,y+131,101,36,18,installed?ice:honey,Face.CN,Align.R);
            if(choose&&!installed){
                source=a.Copy();suggestion=null;Notice("已试装「"+idea.name+"」  ·  可撤销",1.55f);
            }else if(over&&!installed)suggestion=a;
        }
        void RecipePanel(ref Setup edit){
            SectionTitle("建议改装","CLUB BUILDS",237);
            UpdateBook(edit);
            var ideas=BuildBook.For(Current.file);
            RecipeCard(0,ideas.one,ref edit,290);
            RecipeCard(1,ideas.two,ref edit,487);
            if(Button(Bed,693,295,49,keepInk?"保留当前涂装":"使用套件涂装",keepInk,true,18))keepInk=!keepInk;
            if(Button(379,693,294,49,keepTyre?"保留当前轮胎":"使用套件轮胎",keepTyre,true,18))keepTyre=!keepTyre;
            Word("从原厂配置开始试装。保存后生效，未购轮胎按车库定价。",Bed,762,17.4f,mistGrey);
            if(Button(Bed,819,293,51,"查看宽体与低趴",false,true,19))ChangePart(9);
            if(Button(378,819,295,51,"微调车身颜色",false,true,19)){ChangePart(6);OpenSwatches(0);}
        }
    }
}
