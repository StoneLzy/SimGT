#pragma once
// The desktop Dashboard, Cluster and WeatherStation use a 1920 x 1080
// design surface. Anchor to 1280 x 720, retaining legible small captions.
const vec4 amber(1,.818,.472,1),blue(.38,.835,1,1),ink(.064,.091,.14,1);
const vec4 slate(.089,.12,.178,.95),rule(.74,.81,.91,.32);
void disk(vec2 at,float r,vec4 color) {
    quad(at-vec2(r),at+vec2(r,-r),at+vec2(r),at+vec2(-r,r),color,{0,0},{1,1},998);
}
void plate(float x,float y,float w,float h,float r,vec4 c) {
    rect(x+r,y,w-2*r,h,c);
    rect(x,y+r,r,h-2*r,c);rect(x+w-r,y+r,r,h-2*r,c);
    for(int i=0;i<4;i++){
        vec2 q(x+(i&1?w-r:0),y+(i&2?h-r:0));
        vec2 st(i&1?.5f:0.f,i&2?.5f:0.f);
        quad(q,q+vec2(r,0),q+vec2(r),q+vec2(0,r),c,st,st+vec2(.5),998);
    }
}
void bar(float x,float y,float width,float fraction,vec4 c){
    rect(x,y-1,width,4,dark);
    rect(x,y,width*std::clamp(fraction,0.f,1.f),2,c);
}
void marker(vec2 pos,vec2 direction,float radius){
    disk(pos,radius+1.6f,ink);disk(pos,radius,amber);
    vec2 side(direction.y,-direction.x);
    vec2 tip=pos+direction*(radius*.46f),tail=pos-direction*(radius*.28f);
    for(float sign:{-1.f,1.f})line(tip,tail+side*(radius*.56f*sign),2,ink);
}
void displayClock(float secs,char* s){
    int ms=int(lrintf(std::clamp(secs,0.f,35999.f)*1000.f));
    snprintf(s,32,"%d:%02d.%03d",ms/60000,ms/1000%60,ms%1000);
}
void gapClock(float secs,char* s){
    int ms=int(lrintf(secs*1000.f));if(!ms)strcpy(s,"±0.000");
    else snprintf(s,32,"%c%d.%03d",ms<0?'-':'+',abs(ms)/1000,abs(ms)%1000);
}
void raceClock(const float* p){
    char s[64];
    int count=int(p[grid::count]),rank=int(p[grid::rank]),laps=int(p[grid::laps]);
    const auto d=p+grid::instruments;
    float lapX=43;
    if(count>1){
        snprintf(s,sizeof s,"%d",rank);text(s,42,70,51,white,Headline);
        text("排名",84,46,15,white,Medium);
        snprintf(s,sizeof s,"/  %d",count);text(s,84,69,19,white);
        rect(137,33,1,39,rule);lapX=156;
        int first=std::clamp(rank-1,1,std::max(count-2,1));
        for(int i=0;i<count;i++){
            auto q=p+grid::stride*i;
            int r=int(q[grid::rank]);
            if(r<first || r>=first+3)continue;
            float y=105+(r-first)*28;
            vec4 c=i?white:amber;
            snprintf(s,sizeof s,"%d",r);
            right(s,67,y,18,c,Headline);rect(79,y-14,1,15,rule);
            const char* name=i||!driverIdentity.driver[0]?models[i].names.driver:driverIdentity.driver;
            text(name,92,y,fitSize(name,94,17,Headline),c,Headline);
            if(q[grid::finish]>0)strcpy(s,"冲线");
            else if(p[grid::hud+24+i])strcpy(s,"进站");
            else if(i && fabsf(q[26]-p[26])>p[grid::track])strcpy(s,"相隔一圈");
            else if(i)snprintf(s,sizeof s,"%+.0f m",q[26]-p[26]);
            else snprintf(s,sizeof s,"%s",models[int(q[grid::model])].names.code);
            right(s,280,y,fitSize(s,84,16,Headline),c,Headline);
        }
    }
    snprintf(s,sizeof s,"%02d",laps?std::min(laps,int(p[13])+1):int(p[13])+1);
    text(s,lapX,69,fitSize(s,58,41,Headline),white,Headline);
    text("圈数",lapX+66,46,15,white,Medium);
    if(laps)snprintf(s,sizeof s,"/  %d",laps);
    else strcpy(s,d[36]?"计时挑战":"自由模式");
    text(s,lapX+66,69,18,white,Medium);
    const auto h=p+grid::hud;
    if(count==1){
        text(h[23]==1?"自由练习":"计时挑战",44,100,17,ice,Medium);
        text(circuits[venue].info.title,44,128,19,white,Italic);
        if(!d[32]){
            snprintf(s,sizeof s,"准备圈  ·  距计时线  %d m",int(ceilf(std::max(0.f,-p[26]))));text(s,44,158,16,amber,Medium);
        }else{
            float val=h[23]==1?d[29]:p[12];if(val>0){
                text(h[23]==1?"上一圈":"个人最佳",44,158,16,ice,Medium);displayClock(val,s);right(s,253,159,20,white,Instruments);}
        }
        if(h[12]>=2 && h[8]>0){
            const char* levels[]={"低阶参考","中阶参考","高阶参考"};text(levels[std::clamp(int(h[12])-2,0,2)],44,184,16,blue,Medium);
            displayClock(h[8],s);right(s,253,185,19,blue,Instruments);
        }
    }
    text("本圈用时",956,52,17,white,Medium);
    displayClock(h[11],s);
    right(s,1236,64,36,white,Instruments);
    rect(956,77,280,1,rule);
    for(int i=0;i<2;i++){
        float y=102+i*25;
        text(i?"非标准圈最佳":"干净圈最佳",956,y,16,white,Medium);
        clockText(i?d[28]:p[12],s);right(s,1236,y,20,i?ice:amber,Instruments);
    }
    if(h[9]){
        text(h[9]==1?"参考车时差":"个人最佳时差",956,154,16,white,Medium);gapClock(h[10],s);
        right(s,1236,155,20,h[10]<=0?teal:red,Instruments);
    }
    if(d[45]>0){
        snprintf(s,sizeof s,"罚时  +%.1f s",d[45]);right(s,1236,h[9]?181:155,17,red,Headline);
    }
}
// The route is shared; race-only records and rank are not.
void circuitMap(const float* p){
    const auto d=p+grid::instruments;
    const int count=int(p[grid::count]);
    auto mapPos=[&](vec2 q){return vec2(1146,248)+(q-mapCenter)*vec2(mapFactor,-mapFactor);};
    for(int pass=0;pass<2;++pass)
        for(size_t i=0;i<route.size();++i)
            line(mapPos(route[i]),mapPos(route[(i+1)%route.size()]),pass?4.3f:7.5f,pass?white:dark);
    for(int i=count-1;i>=0;--i){
        auto q=p+grid::stride*i;
        vec2 m=mapPos({q[0],q[2]});
        if(!i)marker(m,{d[34],-d[35]},10);
        else {disk(m,6.5f,ink);disk(m,5,white);}
    }
}
void driverTags(const float *p){
    char s[12];
    float nearDepth=0;
    vec2 prev(-500);
    for(int tag=0;tag<2;tag++){
        int chosen=-1;
        vec2 screen{};
        float depth=60;
        for(int i=1;i<int(p[grid::count]);i++){
            const float *q=p+grid::stride*i;
            vec4 clip=raceMatrix*vec4(q[0],q[1]+2.04f,q[2],1);
            if(clip.w<=std::max(nearDepth,5.f) || clip.w>=depth || clip.z>clip.w)continue;
            vec2 xy=vec2(640,360)+vec2(640,-360)*vec2(clip)/clip.w;
            if(xy.x<93 || xy.x>973 || xy.y<187 || xy.y>361)continue;
            if(std::abs(prev.x-xy.x)<148 && std::abs(prev.y-xy.y)<27)continue;
            chosen=i;screen=xy;depth=clip.w;
        }
        if(chosen<0)break;
        nearDepth=depth;prev=screen;
        auto q=p+grid::stride*chosen;
        auto driver=models[chosen].names.driver;
        float x=screen.x-(33+measure(driver,16,Headline))*.5f;
        snprintf(s,sizeof s,"%d",int(q[grid::rank]));
        plate(x,screen.y-17,24,22,4,white);
        outline=false;center(s,x+12,screen.y,16,ink,Headline);outline=true;
        text(driver,x+32,screen.y,16,white,Headline);
    }
}
void tachometer(const float* p){
    const auto d=p+grid::instruments;
    bool ev=p[grid::pit+5]>0;
    int marks=std::max(1,int(d[48]));
    float limit=ev?1.01f:d[16]/(marks*1000);
    float val=d[26];
    panelMotor={val,limit,marks,d[47]};
    panelPedal={d[43],d[44],std::clamp(d[17],-1.f,1.f),1};
    panelElectric=ev?(d[25]<0?-1:1):0;
    const float sc=2.f/3.f;
    for(int k=1;k>=0;--k){
        float y=528+k*1.5f,l=640-406*sc,r=640+406*sc;
        quad({l,y},{r,y},{r,y+243*sc},{l,y+243*sc},k?vec4(.02,.03,.03,.85):white,{0,0},{1,1},999);
    }
    char s[48];
    for(int i=0;i<=marks;i++){
        float angle=(float(i)/marks-.5f)*1.13f;
        snprintf(s,sizeof s,"%d",ev?10*i:i);
        center(s,640+sinf(angle)*622*sc,533+(642-cosf(angle)*622)*sc,14,i>limit*marks?red:white,Headline);
    }
    snprintf(s,sizeof s,"%d",int(std::abs(p[6])+.5f));
    right(s,611,647,51,white,Instruments);right("km/h",610,668,15,ice,Inter);
    rect(634,609,1,54,rule);
    if(p[8]<=.5f)strcpy(s,"R");
    else if(models[int(p[grid::model])].direct)strcpy(s,"D");
    else snprintf(s,sizeof s,"%d",int(p[8]));
    center(s,679,645,44,white,Headline);
    center(ev?"EV":d[27]?"e-CVT":p[grid::pit+15]?"AT":"MT",679,668,15,ice,Headline);
    snprintf(s,sizeof s,ev?"%.0f":"%04.0f",ev?std::abs(d[25]):p[7]);
    center(s,746,634,18,ev && d[25]<0?teal:white,Headline);
    center(ev?"kW":"rpm",746,654,14,ice);
    center("制动",484,683,14,d[43]>.03f?red:ice,Medium);
    center("油门",796,683,14,d[44]>.03f?teal:ice,Medium);
    const float x[]={410,448,833};
    const char* aid[]={"ABS","TCS","ESC"};
    for(int i=0;i<3;i++){
        bool on=int(d[23])&(1<<i);
        center(aid[i],x[i],651,13,d[20+i]?amber:on?white:ice);
        bar(x[i]-12,659,24,on?1:0,d[20+i]?amber:ice);
    }
    if(d[53]>=0){
        snprintf(s,sizeof s,"%.0f%%",100*d[53]);center(s,875,651,14,white);
        bar(859,659,32,d[53],blue);
    }
    if(d[33]>.05f)center("手刹",448,680,14,red,Medium);
}
void tyrePanel(const float *p){
    const auto d=p+grid::instruments,q=p+grid::pit;
    auto rubber=[&](int i){return i>=0 && i<fit.count?fit.titles[i]:"保留轮胎";};
    int id=int(q[7]);
    char s[48];
    text(fit.label(id),42,552,19,white,Headline);
    text(rubber(id),82,552,16,white,Medium);
    int least=int(d[49]);
    if(d[19])strcpy(s,"磨损关闭");else snprintf(s,sizeof s,"最低余量 %d%%",least);
    text(s,160,552,15,least<=10?red:least<=25?amber:white,Medium);
    rect(129,582,1,44,ice);
    for(int i=0;i<4;i++){
        auto wheel=d+4*i;
        float x=i%2?149:92,y=i<2?565:609;
        const vec4 mint(.41,.945,.725,1);
        float delta=wheel[0]-d[51];
        vec4 heat=wheel[0]<d[50]?mix(blue,mint,std::clamp(1.f+(wheel[0]-d[50])*.5f,0.f,1.f)):
                  delta<2?mix(mint,amber,std::max(0.f,delta*.5f)):
                  mix(amber,red,std::clamp((delta/d[52]-.30f)/.28f,0.f,1.f));
        if(i%2==0){disk({129,y+17},4,white);rect(110,y+17,39,1,ice);}
        else rect(129,y+17,20,1,ice);
        plate(x-1,y-1,20,37,4,ink);plate(x,y,18,35,4,white);
        for(int n=1;n<4;n++)rect(x+3,y+n*8.75f,12,1,vec4(.32,.36,.4,1));
        if(wheel[2]>0)rect(x,y,18,std::clamp(wheel[2],0.f,1.f)*35,red);
        snprintf(s,sizeof s,"%.0f°",wheel[0]);
        if(i%2)text(s,x+25,y+14,16,heat,Headline);else right(s,x-7,y+14,16,heat,Headline);
        snprintf(s,sizeof s,"%.0f kPa",wheel[1]);
        if(i%2)text(s,x+25,y+33,14,white);else right(s,x-7,y+33,14,white);
    }
    if(d[24]!=-1){
        for(int i=0;i<2;i++){
            float amount=i?1-d[24]:d[24];
            if(d[24]<0)snprintf(s,sizeof s,"%s    –",i?"后":"前");
            else snprintf(s,sizeof s,"%s    %.0f%%",i?"后":"前",100*amount);
            text(s,253,591+i*32,15,i?white:blue,Medium);
        }
        bar(253,600,66,d[24]<0?0:1,white);
        if(d[24]>0)rect(253,600,66*d[24],2,blue);
    }
    text(q[5]?"电量":"油量",42,673,16,ice,Medium);
    if(q[5])snprintf(s,sizeof s,"%.1f %%",100*d[18]);
    else snprintf(s,sizeof s,"%.1f / %.0f L",q[3],q[4]);
    right(s,241,673,17,d[18]<.147f?amber:white,Headline);
    bar(42,684,199,d[18],d[18]<.147f?amber:q[5]?teal:white);
    text("建议用胎",1070,669,15,ice,Medium);
    right(rubber(int(d[31])),1238,669,16,white,Medium);
}
void weatherPanel(const float* p){
    const auto d=p+grid::instruments,w=p+grid::weather;
    constexpr int half=grid::mapPoints/2;
    const float r=65,step=r/half;
    const vec2 at(984,608);
    disk(at,r+2,vec4(.043,.078,.138,.54));
    const auto radar=p+grid::radar;
    for(int y=-half;y<=half;y++)for(int x=-half;x<=half;x++){
        float value=radar[(half-y)*grid::mapPoints+x+half];
        if(value<=.012f || x*x+y*y>=half*half)continue;
        vec4 c=value>1.19f?red:value>.7f?amber:value>.37f?teal:blue;
        c.a=std::clamp(value*.59f,.19f,.77f);
        rect(at.x+(x-.5f)*step,at.y+(y-.5f)*step,step,step,c);
    }
    for(int i=0;i<2;i++){
        float size=i?r:r*.5f;
        auto point=[&](int j){float a=j*6.2831853f/64;return at+vec2(cosf(a),sinf(a))*size;};
        for(int j=0;j<64;j++)line(point(j),point(j+1),i?1.5f:1,i?vec4(.83,.9,1,.58):rule);
    }
    for(auto axis:{vec2(0,r),vec2(r,0)})line(at-axis,at+axis,1,rule);
    auto local=[&](vec2 q){return (q-vec2(p[0],p[2]))*vec2(r/2000,-r/2000);};
    for(size_t i=0;i<route.size();i++){
        vec2 a=local(route[i]),b=local(route[(i+1)%route.size()]);
        if(dot(a,a)<r*r && dot(b,b)<r*r)line(a+at,b+at,2.2f,white);
    }
    marker(at,{d[34],-d[35]},6);
    center("N",at.x,537,13,white,Headline);center("2 km",at.x,693,14,white);
    int minutes=int(w[2]*60+.0005f)%1440;
    char s[32];snprintf(s,sizeof s,"%02d:%02d",minutes/60,minutes%60);
    text("天气预报",1070,547,17,white,Medium);right(s,1238,547,17,white,Headline);
    rect(1070,557,168,1,rule);
    const char* sky[]={"晴","黄昏","夜","多云","阴","雨","暴雨"};
    for(int i=0;i<4;i++){
        float x=1086+i*43;
        center(sky[int(d[38+i])],x,585,16,d[38+i]>=4?blue:white,Medium);
        center(predictionLabels[i],x,605,13,ice);
    }
    text("路面积水",1070,632,15,ice,Medium);
    snprintf(s,sizeof s,"%.0f%%",100*d[30]);right(s,1238,632,16,white,Headline);
    bar(1070,641,168,d[30],blue);
    for(int i=0;i<6;i++)rect(1070+i*28,683,27,2,i<2?blue:i==2?teal:i<5?amber:red);
}
void instruments(const float* p,bool profile,bool study){
    outline=true;
    if(!study){raceClock(p);driverTags(p);}
    circuitMap(p);
    if(!directing || p[grid::hud+19])tachometer(p);
    tyrePanel(p);
    weatherPanel(p);
    const auto d=p+grid::instruments;
    const auto h=p+grid::hud;
    if(!profile && !study && d[37] && !h[19])right(invalidNames[int(d[37])],1060,72,14,amber,Medium);
    // The original SectorRibbon is shown for 3.5 s, not for short exercises, PIT or the formation.
    if(!h[19] && (!study||h[1]) && h[13]>0 && h[14]>=0 && h[14]<3.5f && p[grid::countdown]<=0){
        float y=64;
        char s[48];snprintf(s,sizeof s,"S%d",int(h[13]));text(s,489,y,20,ice,Headline);
        displayClock(h[15],s);center(s,613,y,24,white,Instruments);
        bool compare=h[17] && !h[18] && h[16]>0;float gap=h[15]-h[16];
        if(compare)gapClock(gap,s);else strcpy(s,h[18]?"发车圈":h[16]<=0?"首次计时":"分段用时");
        right(s,792,y,17,compare?(gap<=0?teal:red):ice,compare?Instruments:Medium);
        rect(487,y+8,306,2,compare?(gap<=0?teal:red):ice);
    }
    if(!profile && !study && !h[19] && (h[20]||h[21]||h[22])){
        char s[96];if(h[21])snprintf(s,sizeof s,"请驶回赛道  /  %d 秒后自动救援",int(h[21]));
        else if(h[20])strcpy(s,"行驶方向错误");else snprintf(s,sizeof s,"暂时关闭碰撞  %.1f s",h[22]);
        center(s,640,193,19,amber,Medium);
    }
    outline=false;
}
