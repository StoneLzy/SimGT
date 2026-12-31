// Original 3D gear portrait and live driver identity / registration editor.
void identityPanel(){
    const auto& d=driverIdentity;auto rgb=[](int c){return vec4(((c>>16)&255)/255.f,((c>>8)&255)/255.f,(c&255)/255.f,1);};
    rect(0,0,1280,720,vec4(.004,.014,.025,.86));rect(69,38,1140,638,vec4(.013,.039,.058,.98));
    rect(69,38,1140,4,teal);text("车手资料",112,109,43,white,Headline);
    right(d.page==1?"01   /   DRIVER ID":"02   /   RACE GEAR",1154,107,21,teal,Italic);
    rect(111,142,423,432,vec4(.027,.072,.098,1));
    text(d.text[16],136,193,29,white,Medium);
    flush();
    bool rendered=driverStudio::show();
    if(!rendered){
    auto overall=rgb(d.colors[3]),seam=rgb(d.colors[4]),glove=rgb(d.colors[5]);
    quad({210,386},{278,350},{364,350},{440,386},overall);
    quad({210,386},{248,392},{211,458},{179,444},overall);
    quad({397,392},{440,386},{469,444},{437,458},overall);
    quad({179,444},{210,455},{201,478},{169,466},glove);
    quad({440,454},{469,443},{481,466},{448,477},glove);
    quad({255,367},{390,367},{401,478},{244,478},overall);
    rect(319,363,4,114,seam);quad({261,378},{267,374},{293,416},{286,421},seam);
    quad({378,376},{383,381},{358,421},{352,416},seam);
    auto head=rgb(d.colors[0]),ink=rgb(d.colors[1]),lens=rgb(d.colors[2]);
    auto oval=[&](float cx,float cy,float rx,float ry,vec4 color){for(int i=0;i<28;i++){
        float a=i*.22439948f,b=(i+1)*.22439948f;vec2 c(cx,cy);
        quad(c,c+vec2(cosf(a)*rx,sinf(a)*ry),c+vec2(cosf(b)*rx,sinf(b)*ry),c,color);}};
    oval(322,291,65,70,head);
    switch(d.colors[6]){
        case 1:rect(308,225,8,101,ink);rect(327,225,8,101,ink);break;
        case 2:quad({272,258},{286,246},{371,297},{368,306},ink);break;
        case 3:quad({272,257},{285,245},{324,273},{313,281},ink);quad({313,281},{324,273},{374,249},{380,258},ink);break;
        case 4:for(int j=0;j<3;j++)for(int i=0;i<5;i++)if((i+j)%2==0)rect(286+14*i,240+10*j,14,10,ink);break;
        case 5:quad({261,280},{383,280},{386,296},{258,296},ink);break;
    }
    quad({263,278},{381,278},{374,311},{272,311},lens);rect(275,282,75,3,vec4(.75,.91,.94,.8));
    }
    right(d.text[17],505,482,20,white,Tall);
    const int style=d.colors[7];
    // Original plate style palette from PlateStamp.Stamp; the physical
    // per-model plate mounts are a separate garage/appearance task.
    const int face[]={0xe4e5de,0x202327,0x144c9d,0x62ce89,0xf3f3ee,0xe4e5de,0xf6f3ea,0x24313a};
    const int ink[]={0x1a242d,0xe4bc70,0xf1f3eb,0x0d1d23,0x115039,0x1a242d,0x183e6f,0xf3f3ee};
    const vec4 fill=rgb(face[style]),letters=rgb(ink[style]);
    rect(149,497,347,49,fill);
    if(style==3)for(int i=0;i<12;i++)rect(149,497+float(i)*49/12,347,49.f/12+1,mix(rgb(0xf0f5e8),fill,smoothstep(0.f,11.f,float(i))));
    if(style<7 && style!=4 && style!=5){
        rect(153,500,339,1,letters);rect(153,542,339,1,letters);rect(153,500,1,43,letters);rect(491,500,1,43,letters);
    }
    center(d.text[18],322,529,22,letters,Medium);
    center("RS  旋转     ZL / ZR  缩放",322,566,15,ice);
    text(d.text[20],113,608,17,ice);text(d.text[21],351,608,17,ice);
    for(int i=0;i<d.n;i++){const bool on=i==d.row;float y=149+58*i;
        if(on){rect(564,y,590,53,vec4(.02,.20,.23,1));rect(564,y,4,53,teal);}
        text(d.text[2*i],581,y+35,21,on?teal:ice);
        right(d.text[2*i+1],1133,y+36,22,on?white:ice,Medium);
        rect(576,y+53,558,1,vec4(.15,.24,.28,1));}
    text(d.text[19],578,600,20,teal);
    text("L / R 换页   ↑ ↓ 选择   ← → 修改   A 输入   Y 撤销   X 保存   B 返回",113,650,18,white);
}
