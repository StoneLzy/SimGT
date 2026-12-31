// Included in hud namespace, using the same Chinese glyph atlas and UI units.
void academyPanel(){
    const auto &t=academy.lines;
    rect(0,0,1280,720,vec4(.004,.013,.024,.83));
    rect(68,38,1144,642,vec4(.012,.034,.054,.98));rect(68,38,1144,5,teal);
    if(academy.view==3){
        text(t[10],124,149,53,academy.flags&1?teal:white,Headline);
        text(t[0],125,213,38,white,Medium);
        text(t[11],126,284,29,teal);text(t[12],126,347,24,white);
        text(t[13],126,417,30,white,Medium);text(t[14],126,459,22,ice);text(t[15],126,496,22,ice);
        text(t[9],126,549,21,ice);
        text("A   重新挑战      Y   示范      B   选课",126,636,21,white,Medium);
        if(academy.flags&4)right("X   下一课",1150,636,21,teal,Medium);
        return;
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
    text("↑ ↓   选课      L / R   级别      B   返回",115,636,19,ice);
    right(academy.flags&2?"Y   观看示范       A   挑战":"未解锁",1152,636,22,teal,Medium);
}
void academyDrive(const float* p,bool pause){
    const auto a=p+grid::school;if(!a[0]||pause)return;
    const bool waiting=a[1]!=0,watch=academy.flags&1;
    plate(320,23,640,85,12,dark);
    center(academy.lines[0],640,57,25,white,Medium);
    char s[112];
    if(waiting)strcpy(s,watch?"示范准备就绪    ·    A 开始    B 返回":"准备就绪    ·    A 开始    B 返回");
    else if(p[grid::countdown]>0)snprintf(s,sizeof s,"%s   ·   %.0f",watch?"示范":"起步",ceilf(p[grid::countdown]));
    else if(a[6]>0)snprintf(s,sizeof s,a[5]>0?"距停车框   %.1f m":"框内停稳    /    剩余 %.1f m",a[5]>0?a[5]:std::max(0.f,a[5]+a[6]));
    else if(int(a[4])<int(a[7]))snprintf(s,sizeof s,"蓝门   %d / %d    /    距下一道 %.0f m",int(a[4]),int(a[7]),a[5]);
    else snprintf(s,sizeof s,"距终点   %.0f m",a[5]);
    center(s,640,90,20,teal,Medium);
}
