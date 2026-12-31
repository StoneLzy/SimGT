void paintDesk(){
    const auto& d=paintPanel;auto s=d.lines;
    // Left half remains the actual car preview in the existing scene;
    // no duplicate vehicle and no extra physics session.
    rect(0,0,1280,720,vec4(.007,.019,.028,.12));
    rect(716,39,492,642,vec4(.012,.036,.055,.98));rect(716,39,492,4,teal);
    text("涂装中心",742,109,34,white,Headline);
    right(s[16],1181,105,20,teal,Medium);
    text(s[17],744,148,19,ice);
    for(int i=0;i<d.count;i++){
        float y=170+50*i;bool on=i==d.row;
        if(on){rect(740,y,443,48,vec4(.018,.193,.215,1));rect(740,y,4,48,teal);}
        text(s[2*i],756,y+31,20,on?teal:ice,Medium);
        if(d.colors[i]>=0){int rgb=d.colors[i];vec4 c(((rgb>>16)&255)/255.f,((rgb>>8)&255)/255.f,(rgb&255)/255.f,1);rect(987,y+12,25,25,c);}
        right(s[2*i+1],1168,y+32,fitSize(s[2*i+1],145,21,Medium),white,Medium);
        rect(744,y+49,434,1,rule);
    }
    text(s[18],746,598,19,teal,Medium);
    text(s[20],746,627,18,ice);
    text("L/R 换页   X 保存   Y 撤销   B 返回",746,655,18,white);
    rect(65,626,615,48,vec4(.012,.036,.055,.92));text("摇杆 旋转     ZL/ZR 缩放     ← → 修改",83,659,20,ice);
    if(d.flags){
        rect(0,0,1280,720,vec4(.003,.011,.02,.74));rect(320,236,640,249,vec4(.014,.04,.06,1));rect(320,236,640,4,teal);
        text(s[19],356,316,29,white,Medium);text("A 确认      B 取消",356,430,24,teal,Medium);
    }
}
