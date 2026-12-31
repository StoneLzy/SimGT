// Included in hud namespace, using the same Chinese glyph atlas and UI units.
void academyPanel(){
    const auto &t=academy.lines;
    rect(0,0,1280,720,vec4(.004,.013,.024,.83));
    rect(68,38,1144,642,vec4(.012,.034,.054,.98));rect(68,38,1144,5,teal);
    if(academy.view==4){
        text(t[0],113,105,42,white,Headline);text(t[1],117,188,24,ice);
        for(int j=0;j<4;j++){
            float y=210+65*j;if(j==academy.row){rect(104,y,1054,59,vec4(.02,.20,.23,1));rect(104,y,4,59,teal);}
            text(t[10+j],125,y+40,28,j==academy.row?teal:white,Medium);
        }
        text(t[15],118,518,21,ice);text("↑ ↓   选项      ← →   修改      B   返回",115,636,19,ice);return;
    }
    if(academy.view==3){
        text(t[10],124,149,53,academy.flags&1?teal:white,Headline);
        text(t[0],125,213,38,white,Medium);
        text(t[11],126,284,29,teal);text(t[12],126,347,24,white);
        text(t[13],126,417,30,white,Medium);text(t[14],126,459,22,ice);text(t[15],126,496,22,ice);
        text(t[9],126,549,21,ice);
        text("A   重新挑战      Y   示范      B   选课",126,636,21,white,Medium);
        if(!(academy.flags&8) && (academy.flags&4))right("X   下一课",1150,636,21,teal,Medium);
        return;
    }
    if(academy.flags&8){
        text("赛道基准",113,105,42,white,Headline);right(t[1],1150,104,20,teal,Medium);
        text(t[0],117,188,fitSize(t[0],1010,35,Headline),white,Headline);text(t[2],118,242,22,teal);
        text(t[3],118,281,21,ice);text(t[9],760,281,21,white);text(t[4],118,324,20,ice);
        for(int j=0;j<3;j++){
            float y=351+j*69;if(j==academy.row){rect(103,y,1060,57,vec4(.02,.20,.23,1));rect(103,y,4,57,teal);}
            text(t[10+j],125,y+38,25,j==academy.row?teal:white,Medium);text(t[16+j],485,y+37,21,ice);
        }
        text("↑ ↓ 难度    L / R 赛道    − 设置    R3 自由计时    B 返回",115,636,19,ice);
        right("Y   观看示范       A   挑战",1152,636,22,teal,Medium);return;
    }
    text("驾照中心",113,105,42,white,Headline);right(t[1],1150,104,20,teal,Medium);
    rect(626,138,1,438,rule);
    for(int j=0;j<10;j++){
        float y=145+42*j;bool selected=j==academy.row;
        if(selected){rect(102,y,498,39,vec4(.02,.20,.23,1));rect(102,y,4,39,teal);}
        text(t[10+j],124,y+27,fitSize(t[10+j],460,21,Medium),selected?teal:white,Medium);
    }
    text(t[0],662,186,fitSize(t[0],482,35,Headline),white,Headline);
    text(t[2],663,234,fitSize(t[2],480,19),teal);
    text(t[3],663,283,fitSize(t[3],480,20),white);
    for(int j=0;j<4;j++)text(t[4+j],663,333+29*j,19,ice);
    text(t[8],663,486,fitSize(t[8],475,20,Medium),teal,Medium);
    text(t[9],663,531,fitSize(t[9],475,19),white);
    text("↑ ↓   选课      L / R   级别      X   赛道基准      −   设置      B   返回",115,636,19,ice);
    right(academy.flags&2?"Y   观看示范       A   挑战":"未解锁",1152,636,22,teal,Medium);
}
// Desktop AcademyTiming at 2/3 of its 1920x1080 design plane. The render
// target is still native to handheld/TV. The driving physics never sees this.
void academyDrive(const float* p,bool pause){
    const auto a=p+grid::school,h=p+grid::hud,ins=p+grid::instruments;
    if(!a[0]||pause)return;
    const bool watch=h[4]!=0,standard=a[0]<0,waiting=a[1]!=0;
    const char* ranks[]={"低阶基准","中阶基准","高阶基准"};
    const int level=std::clamp(int(h[5]),0,2);
    const vec4 mint(.41,.945,.725,1),accent=watch?ice:standard?(level==2?amber:level==1?ice:vec4(.93,.69,.46,1)):amber;
    const auto &t=academy.lines;
    char s[224];outline=true;
    if(waiting){
        snprintf(s,sizeof s,"%s     /     %s",t[21],watch?"观看示范":"准备挑战");
        center(s,640,70,19,accent,Medium);
        center(t[20],640,122,fitSize(t[20],900,40,DisplayCN),white,DisplayCN);
        snprintf(s,sizeof s,"%s     ·     %s",t[23],t[22]);center(s,640,162,19,white,Medium);
        outline=false;plate(515,575,250,49,24,white);
        center(watch?"A    开始示范":"A    开始挑战",640,608,22,ink,Medium);
        outline=true;text(standard?"B  返回挑战列表":"B  返回学院",50,673,18,white,Medium);
        if(watch)right("X  直接挑战",1230,673,18,white,Medium);outline=false;return;
    }
    text(t[21],46,46,16,accent,Medium);
    if(watch){float tag=46+std::max(115.f,measure(t[21],16,Medium)+20.f);
        plate(tag,27,66,24,12,ice);center("示范",tag+33,44,15,ink,Medium);}
    text(t[20],45,85,fitSize(t[20],394,28,DisplayCN),white,DisplayCN);
    if(a[7]>0){
        if(a[4]<a[7])snprintf(s,sizeof s,"蓝门  %d / %d    ·    距下一道  %d m",int(a[4]),int(a[7]),int(ceilf(std::max(0.f,a[5]))));
        else snprintf(s,sizeof s,"蓝门  %d / %d    ·    全部通过",int(a[4]),int(a[7]));
    }else if(h[7])snprintf(s,sizeof s,"滚动起步    ·    距计时线  %d m",int(ceilf(std::max(0.f,-p[26]))));
    else if(a[6]<=0)snprintf(s,sizeof s,"距终点  %d m",int(ceilf(std::max(0.f,h[6]))));
    else snprintf(s,sizeof s,"%s",t[22]);
    text(s,46,119,16,white,Medium);
    bar(46,137,260,h[2],accent);
    for(float m:academy.stations)disk({46+260*m,138},3.6f,m<h[2]?mint:ice);
    disk({46+260*h[2],138},4,white);
    // No standard-lap PB or mixed-lap table in a driving-school attempt.
    right("TIME",1037,47,15,white,Headline);
    displayClock(h[11],s);right(s,1236,65,39,white,Instruments);
    rect(971,79,265,1,rule);
    text(standard?ranks[level]:"金牌目标",971,105,16,accent,Medium);
    displayClock(h[0],s);right(s,1236,106,23,accent,Instruments);
    if(h[9]){
        text("参考车时差",971,134,15,ice,Medium);gapClock(h[10],s);
        right(s,1236,134,21,h[10]<=0?mint:red,Instruments);
    }else if(watch){
        text("制动",971,132,14,ice,Medium);bar(1007,125,84,ins[43],red);
        text("油门",1107,132,14,ice,Medium);bar(1145,125,90,ins[44],mint);
    }
    if(a[6]>0 && p[grid::countdown]<=0 && p[30]>=.44f){
        bool inside=h[6]<=0,brake=h[3]!=0;vec4 c=inside?mint:brake?red:ice;
        text(inside?"框内停稳":brake?"立即制动":"距停车框",61,197,18,c,Medium);
        if(inside)snprintf(s,sizeof s,"%.1f m",std::max(0.f,a[6]+h[6]));
        else snprintf(s,sizeof s,"%d m",int(ceilf(h[6])));
        right(s,285,197,23,white,Instruments);rect(61,207,224,2,c);
        if(inside)right("距红线",285,233,15,ice,Medium);
    }
    if(watch){text(standard?"B  返回挑战列表":"B  返回学院",48,485,16,ice,Medium);text("X  直接挑战",48,521,16,ice,Medium);}
    if(p[grid::countdown]>0){snprintf(s,sizeof s,"%d",int(ceilf(p[grid::countdown])));center(s,640,215,49,white,Headline);}
    outline=false;
}
